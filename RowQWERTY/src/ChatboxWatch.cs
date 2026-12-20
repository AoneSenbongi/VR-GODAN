using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
namespace StickKeyboard
{
    // Experimental chatbox detection: watches the SteamVR "VRビュー" mirror window and
    // looks for the chatbox entry UI by shape. The UI always looks the same, so the
    // template (a crop of the entry UI) is matched against the frame, anchored on its
    // teal-green send button: each teal cluster in the capture becomes a candidate
    // position, and the best template match score decides. Pure color-count detection
    // misfired on worlds with similar greens; shape matching separates them (calibrated
    // on live captures: open 0.767, a lime-video world 0.477, closed = no anchor).
    // VRChat exposes no chatbox state over OSC (chatbox/typing is write-only), so this
    // is the only autonomous route. The template is a user-cropped PNG; regenerate it
    // with --capture-chatbox-template when the UI scale or placement changes.
    internal sealed class ChatboxWatch : IDisposable
    {
        private Thread thread;
        private volatile bool stopped;
        private readonly int intervalMs;
        private volatile bool open;
        private int closeStreak;
        private int openingBaseline;
        private IntPtr lastCaptureWindow;
        private bool hasPublishedState;
        private byte[] templateGray;
        private int templateWidth,templateHeight;
        private double templateGreenX,templateGreenY;
        public bool TemplateLoaded
        {
            get
            {
                return templateGray!=null;
            }
        }
        public string Status
        {
            get;
            private set;
        }
        public event Action<bool> Changed;
        public ChatboxWatch(int intervalMs)
        {
            this.intervalMs=Math.Max(200,intervalMs);
        }
        public static string TemplatePath
        {
            get
            {
                return Path.Combine(Path.GetDirectoryName(PrototypeSettings.UserPath),"chatbox-template.png");
            }
        }
        public void Start()
        {
            if(thread!=null)return;
            if(TemplatePath==null||!File.Exists(TemplatePath))
            {
                Status="チャットボックス検出: テンプレートなし("+TemplatePath+")";
                return;
            }
            try
            {
                using(Bitmap image=new Bitmap(TemplatePath))
                {
                    templateWidth=image.Width;templateHeight=image.Height;
                    templateGray=LuminanceArray(image);
                    double greenX,greenY;int tealCount;
                    TealCentroid(image,out greenX,out greenY,out tealCount);
                    if(tealCount<20){Status="チャットボックス検出: テンプレートに緑のボタンが見つかりません";templateGray=null;return;}
                    templateGreenX=greenX;templateGreenY=greenY;
                }
            }
            catch(Exception error)
            {
                Status="チャットボックス検出: テンプレートを読めません("+error.Message+")";
                templateGray=null;
                return;
            }
            Status="チャットボックス検出: 監視中";
            stopped=false;
            thread=new Thread(Loop);
            thread.IsBackground=true;
            thread.Start();
        }
        public void Dispose()
        {
            stopped=true;
            if(thread!=null){thread.Join(500);thread=null;}
        }
        private void Loop()
        {
            while(!stopped)
            {
                Thread.Sleep(intervalMs);
                try
                {
                    Tick();
                }
                catch(Exception)
                {
                }
            }
        }
        public bool ChatboxOpen
        {
            get
            {
                return open;
            }
        }
        private void Tick()
        {
            string source;
            IntPtr hwnd=FindCaptureWindow(out source);
            if(hwnd!=lastCaptureWindow)
            {
                lastCaptureWindow=hwnd;
                openingBaseline=openStreak=closeStreak=0;
                if(hwnd!=IntPtr.Zero)SetOpen(false,"チャットボックス検出: 取得先が変わりました");
            }
            if(hwnd==IntPtr.Zero)
            {
                openStreak=closeStreak=0;
                Status="チャットボックス検出: 取得先のウィンドウが見つかりません";
                return;
            }
            using(Bitmap capture=CaptureWindow(hwnd))
            {
                if(capture==null)
                {
                    if(openingBaseline<3)openingBaseline=0;
                    openStreak=closeStreak=0;
                    return;
                }
                byte[] captureGray=LuminanceArray(capture);
                double bestScore=0;int anchorCount=0;
                List<double[]> clusters=TealClusters(capture,16);
                for(int i=0;i<clusters.Count;i++)
                {
                    double cx=clusters[i][0],cy=clusters[i][1],size=clusters[i][2];
                    // The send button is a small rectangle; a world sign covering a huge
                    // area is not a candidate.
                    if(size>MaxGreenClusterPixels)continue;
                    int x=(int)Math.Round(cx-templateGreenX),y=(int)Math.Round(cy-templateGreenY);
                    if(x<0||y<0||x+templateWidth>capture.Width||y+templateHeight>capture.Height)continue;
                    double score=TemplateMatchScore(captureGray,capture.Width,capture.Height,templateGray,templateWidth,templateHeight,x,y);
                    if(score>bestScore)bestScore=score;
                    anchorCount++;
                }
                // Hysteresis: the open state needs a clearly lower score to release.
                bool armed=ArmOpening(bestScore,ref openingBaseline);
                bool detected=armed&&(open?bestScore>=MatchOn-MatchHysteresis:bestScore>=MatchOn);
                if(detected)openStreak++;else openStreak=0;
                bool applied=KeepOpenAfterSample(open,detected,ref closeStreak)
                    || detected&&openStreak>=OpenConfirmTicks;
                // Keep the match score in the session log for threshold tuning. Log on
                // state changes, near the threshold, and otherwise at most every five
                // seconds so a long hidden stretch does not flood the log.
                long nowMs=Environment.TickCount;
                if(detected!=open||applied!=open||nowMs-lastScoreLogMs>=5000||(bestScore>=MatchOn-MatchHysteresis&&bestScore<=MatchOn+0.10))
                {
                    AppLog.Write("chatbox_detect",source+" score="+bestScore.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" anchors="+anchorCount+" detected="+detected+" applied="+applied);
                    lastScoreLogMs=nowMs;
                }
                // Opening requires two consecutive ticks, so a brief camera swing that
                // reveals a similar shape does not summon the keyboard.
                SetOpen(applied,"チャットボックス検出["+source+"]: "+(!armed?"閉じた画面を確認待ち":applied?"チャットボックスが開いています":"監視中")+" 一致"+bestScore.ToString("0.00")+"("+anchorCount+"箇所)");
            }
        }
        internal static bool ArmOpening(double score,ref int baseline)
        {
            if(baseline>=3)return true;
            baseline=score<MatchOn-MatchHysteresis?baseline+1:0;
            return baseline>=3;
        }
        internal static bool KeepOpenAfterSample(bool wasOpen,bool matched,ref int misses)
        {
            misses=wasOpen&&!matched?misses+1:0;
            return wasOpen&&misses<3;
        }
        private void SetOpen(bool value,string statusText)
        {
            Status=statusText;
            if(hasPublishedState&&open==value)return;
            hasPublishedState=true;
            open=value;
            Action<bool> handler=Changed;
            if(handler!=null)handler(open);
        }
        internal const double MatchOn=0.86;
        internal const double MatchHysteresis=0.05;
        internal const int OpenConfirmTicks=2;      // two consecutive hits before opening
        internal const int MaxGreenClusterPixels=2500; // send button is ~400 px in the mirror; huge world greens are not anchors
        private int openStreak;
        private long lastScoreLogMs;
        // The VRChat desktop view renders the in-world camera only: UI shown to the HMD
        // (chatbox entry UI, game keyboard) never appears there. The SteamVR "VRビュー"
        // mirror window (vrmonitor) carries the composited headset frame, which does
        // include it, so it is the primary target; the VRChat window stays as a
        // desktop-mode fallback. The window is opened from the SteamVR status window
        // menu (SteamVR 2.18.4 → VRビューを表示, persisted as steamvr.showMirrorView).
        internal static IntPtr FindCaptureWindow(out string source)
        {
            return FindWindow(false,out source);
        }
        internal static IntPtr FindVrchatWindow()
        {
            string source;
            return FindWindow(true,out source);
        }
        private static IntPtr FindWindow(bool vrchatOnly,out string source)
        {
            IntPtr mirror=IntPtr.Zero,vrchat=IntPtr.Zero;
            EnumWindows(delegate(IntPtr hwnd,IntPtr lp)
            {
                if(!IsWindowVisible(hwnd))return true;
                StringBuilder title=new StringBuilder(128);
                GetWindowText(hwnd,title,128);
                string windowTitle=title.ToString();
                if(!vrchatOnly&&mirror==IntPtr.Zero&&(windowTitle=="VRビュー"||windowTitle=="VR View"))
                {
                    uint pid;
                    GetWindowThreadProcessId(hwnd,out pid);
                    try
                    {
                        using(System.Diagnostics.Process process=System.Diagnostics.Process.GetProcessById((int)pid))
                            if(process!=null&&process.ProcessName=="vrmonitor")mirror=hwnd;
                    }
                    catch(Exception)
                    {
                    }
                }
                if(vrchat==IntPtr.Zero&&windowTitle.IndexOf("VRChat",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    uint pid;
                    GetWindowThreadProcessId(hwnd,out pid);
                    try
                    {
                        using(System.Diagnostics.Process process=System.Diagnostics.Process.GetProcessById((int)pid))
                            if(process!=null&&process.ProcessName=="VRChat")vrchat=hwnd;
                    }
                    catch(Exception)
                    {
                    }
                }
                return vrchatOnly?vrchat==IntPtr.Zero:mirror==IntPtr.Zero;
            }
            ,IntPtr.Zero);
            if(mirror!=IntPtr.Zero){source="HMDミラー";return mirror;}
            if(vrchat!=IntPtr.Zero){source="VRChat";return vrchat;}
            source=null;
            return IntPtr.Zero;
        }
        internal static Bitmap CaptureWindow(IntPtr hwnd)
        {
            RECT rect;
            if(!GetClientRect(hwnd,out rect)||rect.Right<=0||rect.Bottom<=0)return null;
            Bitmap capture=new Bitmap(rect.Right,rect.Bottom,PixelFormat.Format24bppRgb);
            bool captured;
            using(Graphics g=Graphics.FromImage(capture))
            {
                IntPtr hdc=g.GetHdc();
                try
                {
                    captured=PrintWindow(hwnd,hdc,PW_RENDERFULLCONTENT);
                }
                finally
                {
                    try{g.ReleaseHdc(hdc);}catch{}
                }
            }
            if(captured)return capture;
            capture.Dispose();
            return null;
        }
        internal static byte[] LuminanceArray(Bitmap source)
        {
            int width=source.Width,height=source.Height;
            byte[] gray=new byte[width*height];
            BitmapData data=source.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            try
            {
                byte[] pixels=new byte[data.Stride*height];
                Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                for(int y=0;y<height;y++)
                {
                    int rowOffset=y*data.Stride,outOffset=y*width;
                    for(int x=0;x<width;x++)
                    {
                        int offset=rowOffset+x*3;
                        gray[outOffset+x]=(byte)((pixels[offset]+pixels[offset+1]+pixels[offset+2])/3);
                    }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }
            return gray;
        }
        // Mean absolute difference score in 0..1 (1 = identical). Compares the template
        // over the capture at (x,y) using every template pixel.
        internal static double TemplateMatchScore(byte[] captureGray,int captureWidth,int captureHeight,byte[] templateGray,int templateWidth,int templateHeight,int x,int y)
        {
            long total=0;
            int count=templateWidth*templateHeight;
            if(count==0)return 0;
            for(int ty=0;ty<templateHeight;ty++)
            {
                int captureRow=(y+ty)*captureWidth+x,templateRow=ty*templateWidth;
                for(int tx=0;tx<templateWidth;tx++)
                {
                    int difference=captureGray[captureRow+tx]-templateGray[templateRow+tx];
                    if(difference<0)difference=-difference;
                    total+=difference;
                }
            }
            return 1-(double)total/count/128; // 128 = half of the byte range
        }
        // Teal-green clusters in the capture; each cluster centre is a candidate anchor
        // for placing the template. Returns centre x, centre y, pixel count per cluster.
        internal static List<double[]> TealClusters(Bitmap source,int minimumPixels)
        {
            List<double[]> clusters=new List<double[]>();
            int width=source.Width,height=source.Height;
            if(width<=0||height<=0)return clusters;
            BitmapData data=source.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            List<Point> teal=new List<Point>();
            try
            {
                byte[] pixels=new byte[data.Stride*height];
                Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                for(int y=0;y<height;y++)
                {
                    int rowOffset=y*data.Stride;
                    for(int x=0;x<width;x++)
                    {
                        int offset=rowOffset+x*3;
                        int b=pixels[offset],g=pixels[offset+1],r=pixels[offset+2];
                        // Chatbox teal green: deep green-vs-red gap and a blue tint. World
                        // greens (lime, foliage) carry far more red or almost no blue.
                        if(g>110&&g-r>120&&b>g-100)teal.Add(new Point(x,y));
                    }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }
            if(teal.Count==0)return clusters;
            // Union teal pixels through a 10px cell grid so the scan stays cheap.
            Dictionary<int,Dictionary<int,List<Point>>> cells=new Dictionary<int,Dictionary<int,List<Point>>>();
            foreach(Point point in teal)
            {
                int cx=point.X/10,cy=point.Y/10;
                Dictionary<int,List<Point>> column;
                if(!cells.TryGetValue(cx,out column))column=cells[cx]=new Dictionary<int,List<Point>>();
                List<Point> bucket;
                if(!column.TryGetValue(cy,out bucket))bucket=column[cy]=new List<Point>();
                bucket.Add(point);
            }
            HashSet<string> used=new HashSet<string>();
            foreach(int cx in new List<int>(cells.Keys))foreach(int cy in new List<int>(cells[cx].Keys))
            {
                string key=cx+"/"+cy;
                if(used.Contains(key))continue;
                List<Point> merged=new List<Point>();
                Stack<Point> stack=new Stack<Point>();
                stack.Push(new Point(cx*10+5,cy*10+5));used.Add(key);
                Dictionary<int,List<Point>> column=cells[cx];
                MergeCells(cells,column[cy],used,stack,merged);
                if(merged.Count>=minimumPixels)
                {
                    double sumX=0,sumY=0;
                    foreach(Point point in merged){sumX+=point.X;sumY+=point.Y;}
                    clusters.Add(new double[]{sumX/merged.Count,sumY/merged.Count,merged.Count});
                }
            }
            return clusters;
        }
        private static void MergeCells(Dictionary<int,Dictionary<int,List<Point>>> cells,List<Point> seed,HashSet<string> used,Stack<Point> stack,List<Point> merged)
        {
            merged.AddRange(seed);
            while(stack.Count>0)
            {
                Point anchor=stack.Pop();
                int cx=anchor.X/10,cy=anchor.Y/10;
                for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                {
                    int nx=cx+dx,ny=cy+dy;
                    Dictionary<int,List<Point>> column;
                    if(!cells.TryGetValue(nx,out column))continue;
                    List<Point> bucket;
                    if(!column.TryGetValue(ny,out bucket))continue;
                    string key=nx+"/"+ny;
                    if(used.Contains(key))continue;
                    used.Add(key);
                    merged.AddRange(bucket);
                    stack.Push(new Point(nx*10+5,ny*10+5));
                }
            }
        }
        internal static void TealCentroid(Bitmap template,out double greenX,out double greenY,out int tealCount)
        {
            greenX=greenY=0;tealCount=0;
            int width=template.Width,height=template.Height;
            BitmapData data=template.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            try
            {
                byte[] pixels=new byte[data.Stride*height];
                Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                long sumX=0,sumY=0;
                for(int y=0;y<height;y++)
                {
                    int rowOffset=y*data.Stride;
                    for(int x=0;x<width;x++)
                    {
                        int offset=rowOffset+x*3;
                        int b=pixels[offset],g=pixels[offset+1],r=pixels[offset+2];
                        if(g>110&&g-r>120&&b>g-100){sumX+=x;sumY+=y;tealCount++;}
                    }
                }
                if(tealCount>0){greenX=(double)sumX/tealCount;greenY=(double)sumY/tealCount;}
            }
            finally
            {
                template.UnlockBits(data);
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left,Top,Right,Bottom;
        }
        private delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr lp);
        [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindowsProc callback,IntPtr lp);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int count);
        [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")]private static extern bool GetClientRect(IntPtr hwnd,out RECT rect);
        [DllImport("user32.dll")]private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
        private const uint PW_RENDERFULLCONTENT=2;
    }
}
