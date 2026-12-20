using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
namespace StickKeyboard
{
    internal static class AppLog
    {
        public static string PathName;
        private static readonly object gate=new object();
        public static void Write(string kind, string message)
        {
            string line = DateTime.UtcNow.ToString("o") + " " + kind + " " + message + Environment.NewLine;
            if (PathName != null)lock(gate)File.AppendAllText(PathName, line);
        }
    }
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            bool testing=Array.Exists(args,delegate(string a){return a.EndsWith("-test",StringComparison.Ordinal)||a=="--self-test"||a=="--render-preview"||a=="--test-target";});
            string logDirectory=testing?Path.Combine(root,"artifacts"):Path.Combine(AppManifest.UserDirectory,"logs");
            Directory.CreateDirectory(logDirectory);
            AppLog.PathName = Path.Combine(logDirectory,"session-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log");
            bool nonInteractive = Array.IndexOf(args,"--enable-autostart")>=0 || Array.IndexOf(args,"--connection-smoke-test")>=0 || Array.IndexOf(args, "--self-test") >= 0 || Array.IndexOf(args,"--texture-smoke-test")>=0 || Array.IndexOf(args, "--render-preview") >= 0 || Array.IndexOf(args, "--vr-smoke-test") >= 0 || Array.IndexOf(args, "--desktop-smoke-test") >= 0 || Array.IndexOf(args,"--foreground-smoke-test")>=0 || Array.IndexOf(args,"--test-target")>=0 || Array.IndexOf(args,"--osc-smoke-test")>=0 || Array.IndexOf(args,"--send-osc-test")>=0 || Array.IndexOf(args,"--capture-chatbox-template")>=0 || Array.IndexOf(args,"--summon")>=0;
            try
            {
                if(Array.IndexOf(args,"--enable-autostart")>=0)return SteamVr.EnableAutostart();
                if(Array.IndexOf(args,"--connection-smoke-test")>=0)return SelfTests.ConnectionSmoke(root);
                int summonArg=Array.IndexOf(args,"--summon");
                if(summonArg>=0)
                {
                    Console.WriteLine(SummonPipe.Request(args[summonArg+1]));
                    return 0;
                }
                if (Array.IndexOf(args, "--self-test") >= 0) return SelfTests.Run(root);
                if (Array.IndexOf(args,"--texture-smoke-test")>=0)return SelfTests.TextureSmoke(root);
                if (Array.IndexOf(args, "--render-preview") >= 0)
                {
                    SelfTests.Previews(root);
                    return 0;
                }
                if (Array.IndexOf(args, "--vr-smoke-test") >= 0) return SelfTests.RuntimeSmoke(root);
                if (Array.IndexOf(args, "--osc-smoke-test") >= 0) return SelfTests.OscSmoke(root);
                if (Array.IndexOf(args, "--send-osc-test") >= 0) return SelfTests.SendOscTest(root);
                if (Array.IndexOf(args, "--capture-chatbox-template") >= 0) return SelfTests.CaptureChatboxTemplate(root);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (Array.IndexOf(args, "--desktop-smoke-test") >= 0) return SelfTests.DesktopSmoke(root);
                if (Array.IndexOf(args, "--foreground-smoke-test") >= 0) return SelfTests.ForegroundSmoke(root);
                int targetArg = Array.IndexOf(args, "--test-target");
                if (targetArg >= 0) return SelfTests.TestTarget(args[targetArg+1],UInt32.Parse(args[targetArg+2]));
                bool desktop = Array.IndexOf(args, "--desktop") >= 0;
#if DESKTOP_BUILD
                desktop = true;
#endif
                if(desktop)Application.Run(new MainForm(true));
                else
                {
                    bool owns;
                    string sid=System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
                    using(Mutex instance=new Mutex(true,(BuildInfo.AppName=="VR GODAN"?"Local\\MeltypeVR.StickKeyboard.":"Local\\VRStickKeyboards.")+sid,out owns))
                    {
                        if(!owns)
                        {
                            if(Array.IndexOf(args,"--start-hidden")<0)SummonPipe.Request("Show");
                            return 0;
                        }
                        Application.Run(new MainForm(false,true,true,Array.IndexOf(args,"--start-hidden")>=0));
                    }
                }
                return 0;
            }
            catch (Exception error)
            {
                AppLog.Write("fatal", error.ToString());
                if (!nonInteractive) MessageBox.Show(error.Message + "\n\nLog: " + AppLog.PathName, BuildInfo.AppName);
                return 1;
            }
        }
    }
    internal sealed class StartupRetry
    {
        private readonly double deadline,delay;
        private double next=-1;
        public StartupRetry(double startupWindow,double delay)
        {
            deadline=startupWindow;
            this.delay=delay;
        }
        public bool Scheduled { get { return next>=0; } }
        public void Failed(double now)
        {
            next=now+delay<=deadline?now+delay:-1;
        }
        public bool Due(double now)
        {
            if(next<0||now<next)return false;
            next=-1;
            return true;
        }
        public void Connected(){next=-1;}
    }
    internal sealed class MainForm : Form
    {
        private readonly Keyboard keyboard = new Keyboard();
        private readonly bool desktop;
        private readonly HashSet<Keys> keys = new HashSet<Keys>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private InputPump inputPump;
        private readonly PictureBox preview = new PictureBox();
        private readonly Button toggle = new Button();
        private readonly Button connect = new Button();
        private readonly Button settingsButton = new Button();
        private readonly ForegroundSession output = new ForegroundSession();
        private readonly VisibilityChord desktopVisibility=new VisibilityChord();
        private readonly Button resetPlacement = new Button();
        private readonly ComboBox themeChoice=new ComboBox(),commaChoice=new ComboBox(),periodChoice=new ComboBox(),sendTargetChoice=new ComboBox(),idleChoice=new ComboBox();
        private readonly CheckBox chatboxCheck=new CheckBox();
        private readonly FlowLayoutPanel preferencesBar=new FlowLayoutPanel();
        private readonly OscChatbox osc=new OscChatbox();
        private ChatboxWatch chatboxWatch;
        private IntPtr chatWindow,previousChatForeground;
        private bool chatFocusSession;
        private uint previousChatProcess;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint source,uint target,bool attach);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr window);
        private string detectedSendTarget;
        private double vrchatStarted, vrchatLastInput;
        private double lastActivity;
        private bool pollActivity;
        private PrototypeSettings settings;
        private bool saveSettings;
        private double nextThemeCheck;
        private SummonPipe summon;
        private SteamVr vr;
        private bool shown = true;
        private string status;
        private int lastTextLength;
        private double nextRender;
        private double nextRefresh;
        private bool dirty = true;
        private bool renderPending;
        private Keyboard lastRender;
        private string lastCaption;
        private bool lastShown;
        private int frameSequence;
        private readonly StartupRetry startupRetry;
        private bool sawVrServer;
        private double nextVrServerCheck;
        private string RenderCaption(){return !desktop&&shown&&(vr==null||!vr.CaptureActive)?(vr==null?"未接続":"入力待機中"):null;}
        internal static readonly int[] IdleValues={0,5,10,20,30,60,120};
        internal int InputTicks {get;private set;}
        internal int PresentedFrames {get;private set;}
        internal int CompletedRenderFrames {get;private set;}
        internal Keyboard State
        {
            get
            {
                return keyboard;
            }
        }
        internal bool KeyboardShown
        {
            get
            {
                return shown;
            }
        }
        internal Bitmap DrawToBitmapForTest()
        {
            Bitmap image=new Bitmap(Width,Height);
            DrawToBitmap(image,new Rectangle(0,0,Width,Height));
            return image;
        }
        protected override bool ShowWithoutActivation
        {
            get
            {
                return !desktop;
            }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p=base.CreateParams;
                if(!desktop)p.ExStyle|=0x08000000;
                return p;
            }
        }
        protected override void WndProc(ref Message message)
        {
            if(message.Msg==InputPump.Message)
            {
                if(inputPump!=null&&!IsDisposed){inputPump.Acknowledge();Tick();}
                return;
            }
            if(!desktop&&message.Msg==0x21)
            {
                message.Result=new IntPtr(3);
                return;
            }
            base.WndProc(ref message);
        }
        public MainForm(bool desktop,bool connectOnShow=true,bool useSavedSettings=true,bool startHidden=false)
        {
            this.desktop = desktop;
            shown=!startHidden;
            if(!desktop&&startHidden)startupRetry=new StartupRetry(30,2);
            saveSettings=useSavedSettings;
#if !COMBINED
            if(useSavedSettings)PrototypeSettings.ImportLegacy(PrototypeSettings.LegacyDirectory,AppManifest.UserDirectory);
#endif
            settings=useSavedSettings?PrototypeSettings.Load(PrototypeSettings.UserPath):new PrototypeSettings();
            keyboard.Preferences=settings;
            VisualStyle.Theme=settings.Theme;VisualStyle.RefreshSystemTheme();
            keyboard.CopyText = delegate(string value)
            {
                Clipboard.SetText(value);
            }
            ;
            keyboard.PasteText = delegate
            {
                return Clipboard.ContainsText() ? Clipboard.GetText() : "";
            }
            ;
            keyboard.CommitText = delegate(string value)
            {
                try
                {
                    osc.FillEntry(KanaConvert.ToKana(value));
                    keyboard.Text="";
                    // After sending, hide right away so the controllers go back to the
                    // game — but keep the keyboard while the chatbox is still open
                    // (detected during the last hidden tick) for consecutive chats.
                    keyboard.RequestHide();
                }
                catch(Exception error)
                {
                    AppLog.Write("osc_error", error.GetType().Name+": "+error.Message);
                    status="VRChatへ送信できませんでした";
                }
                dirty=true;
            }
            ;
            Text = desktop?BuildInfo.AppName+" — PC試作":BuildInfo.AppName;
            ClientSize = new Size(1008+Renderer.LeftExtension, desktop?650:560);
            MinimumSize = new Size(800, desktop?540:460);
            KeyPreview = true;
            BackColor = VisualStyle.Page;
            ForeColor = VisualStyle.Ink;
            FlowLayoutPanel toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 48, Padding = new Padding(8),WrapContents=false
            }
            ;
            toggle.Text = "非表示";
            toggle.AutoSize = true;
            toggle.Height = 30;
            toggle.TabStop = false;
            toggle.Click += delegate
            {
                Toggle();
            }
            ;
            connect.Text = "SteamVRに接続";
            connect.AutoSize = true;
            connect.Height = 30;
            connect.TabStop = false;
            connect.Visible = !desktop;
            connect.Click += delegate
            {
                Connect();
            }
            ;
            settingsButton.Text="設定";settingsButton.AutoSize=true;settingsButton.TabStop=false;
            settingsButton.Click+=delegate{preferencesBar.Visible=!preferencesBar.Visible;};
            resetPlacement.Text="手前に戻す";resetPlacement.AutoSize=true;resetPlacement.TabStop=false;resetPlacement.Visible=!desktop;
            resetPlacement.Click+=delegate{if(vr!=null){vr.ResetPlacement();dirty=true;}};
            foreach(Button b in new[]
            {
                toggle,connect,resetPlacement,settingsButton
            }
            )
            {
                b.FlatStyle=FlatStyle.Flat;
                b.BackColor=VisualStyle.Function;
                b.ForeColor=VisualStyle.Ink;
                b.FlatAppearance.BorderColor=VisualStyle.Stroke;
            }
            toolbar.BackColor=VisualStyle.Keyboard;
            toolbar.Controls.Add(toggle);
            toolbar.Controls.Add(connect);
            toolbar.Controls.Add(resetPlacement);
            toolbar.Controls.Add(settingsButton);
            preview.Dock = DockStyle.Fill;
            preview.SizeMode = PictureBoxSizeMode.Zoom;
            preview.BackColor = BackColor;
            preview.MouseDown+=delegate(object sender,MouseEventArgs e)
            {
                if(keyboard.Menu.Open||!desktop||!shown||e.Button!=MouseButtons.Left)return;
                int imageHeight=Renderer.Height+(desktop?Renderer.EditorHeight:0);
                float scale=Math.Min(preview.ClientSize.Width/(float)Renderer.Width,preview.ClientSize.Height/(float)imageHeight);
                float x=(e.X-(preview.ClientSize.Width-Renderer.Width*scale)/2)/scale;
                float y=(e.Y-(preview.ClientSize.Height-imageHeight*scale)/2)/scale;
                int index=Renderer.HitTestCanvas(keyboard,x,y,desktop);
                ActiveControl=null;Focus();
                if(index>=0)
                {
                    keys.Clear();
                    keyboard.Click(index);
                    dirty=true;
                }
            }
            ;
            Controls.Add(preview);
            preferencesBar.Dock=DockStyle.Top;preferencesBar.Height=40;preferencesBar.Padding=new Padding(8,3,8,3);
#if COMBINED
            preferencesBar.Height=80;
            layoutChoice.Items.AddRange(new[]{"GODAN","RowQWERTY"});
            layoutChoice.SelectedIndex=settings.UseRow?1:0;
            holdChoice.Items.AddRange(Array.ConvertAll(PrototypeSettings.HoldOptions,v=>v+" ms"));
            holdChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.HoldOptions,settings.HoldMs);
            foreach(var choice in new[]{layoutChoice,holdChoice})
            {
                choice.DropDownStyle=ComboBoxStyle.DropDownList;
                choice.SelectedIndexChanged+=PreferencesChanged;
                preferencesBar.Controls.Add(new Label{Text=choice==layoutChoice?"配列":"記号切替の長押し",AutoSize=true});
                preferencesBar.Controls.Add(choice);
            }
#endif
            themeChoice.Items.AddRange(new object[]{"システムに合わせる","ライト","ダーク"});
            commaChoice.Items.AddRange(PrototypeSettings.Commas);periodChoice.Items.AddRange(PrototypeSettings.Periods);sendTargetChoice.Items.AddRange(PrototypeSettings.SendTargets);
            idleChoice.Items.AddRange(new object[]{"オフ","5秒","10秒","20秒","30秒","60秒","2分"});
            // Set every initial selection while no PreferencesChanged handler is wired yet:
            // an event firing here would overwrite settings from still-uninitialized controls
            // (chatboxCheck reads false before its own assignment) and persist that.
            themeChoice.SelectedIndex=(int)settings.Theme;commaChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.Commas,settings.Comma);periodChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.Periods,settings.Period);sendTargetChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.SendTargets,settings.SendTarget);
            idleChoice.SelectedIndex=Math.Max(0,Array.IndexOf(IdleValues,settings.IdleHideSeconds));
            chatboxCheck.Text="チャットボックス検出で自動表示";chatboxCheck.AutoSize=true;chatboxCheck.TabStop=false;
            chatboxCheck.Checked=settings.AutoShowChatbox;
            ComboBox[] choices={themeChoice,commaChoice,periodChoice,sendTargetChoice,idleChoice};string[] captions={"テーマ","読点","句点","送信先","無操作で隠す"};
            for(int i=0;i<choices.Length;i++){
                preferencesBar.Controls.Add(new Label{Text=captions[i],AutoSize=true,Margin=new Padding(8,5,4,0)});
                ComboBox choice=choices[i];choice.DropDownStyle=ComboBoxStyle.DropDownList;choice.Width=i==0?158:i==3?176:65;choice.TabStop=false;
                preferencesBar.Controls.Add(choice);choice.SelectedIndexChanged+=PreferencesChanged;
                choice.DropDownClosed+=delegate{if(desktop){ActiveControl=null;Focus();}};
            }
            chatboxCheck.CheckedChanged+=PreferencesChanged;
            preferencesBar.Controls.Add(chatboxCheck);
            Controls.Add(preferencesBar);
            preferencesBar.Visible=false;
            Controls.Add(toolbar);
            ApplyAppearance();
            Shown += delegate
            {
                if (!desktop)
                {
                    if(connectOnShow)Connect();
                    ApplyChatboxWatch();
                    summon=new SummonPipe(DispatchSummon,delegate
                    {
                        return shown;
                    }
                    );
                }
                inputPump=new InputPump(Handle);
                Draw();
            }
            ;
            Deactivate += delegate
            {
                if (desktop)
                {
                    keys.Clear();
                    keyboard.Suspend();
                }
            }
            ;
            FormClosed += delegate
            {
                PipelineTrace.Save();
                if(inputPump!=null){inputPump.Dispose();inputPump=null;}
                if (vr != null) vr.Dispose();
                if(summon!=null)summon.Dispose();
                osc.Dispose();
                if(chatboxWatch!=null)chatboxWatch.Dispose();
                output.Stop("Closed");
                if (preview.Image != null) preview.Image.Dispose();
                AppLog.Write("closed", "moves=" + keyboard.Moves + "; insertions=" + keyboard.Insertions + "; deletions=" + keyboard.Deletions);
            }
            ;
            status = desktop ? "Desktop simulation - release Q / P, then press to type" : "Not connected to SteamVR";
        }
#if COMBINED
        private readonly ComboBox layoutChoice=new ComboBox(),holdChoice=new ComboBox();
#endif
        private bool syncing;
        private void SyncMenu()
        {
            keyboard.Menu.Changed=false;
            syncing=true;
            try
            {
#if COMBINED
                layoutChoice.SelectedIndex=settings.UseRow?1:0;
                holdChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.HoldOptions,settings.HoldMs);
#endif
                themeChoice.SelectedIndex=(int)settings.Theme;
                commaChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.Commas,settings.Comma);
                periodChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.Periods,settings.Period);
                sendTargetChoice.SelectedIndex=Array.IndexOf(PrototypeSettings.SendTargets,settings.SendTarget);
                idleChoice.SelectedIndex=Math.Max(0,Array.IndexOf(IdleValues,settings.IdleHideSeconds));
                chatboxCheck.Checked=settings.AutoShowChatbox;

            }
            finally{syncing=false;}
            detectedSendTarget=null;
            RewireOutput();
            SavePreferences();
        }
        private void PreferencesChanged(object sender,EventArgs e){
            if(syncing)return;
            if(themeChoice.SelectedIndex<0||commaChoice.SelectedIndex<0||periodChoice.SelectedIndex<0||sendTargetChoice.SelectedIndex<0||idleChoice.SelectedIndex<0)return;
#if COMBINED
            settings.UseRow=layoutChoice.SelectedIndex==1;
            settings.HoldMs=PrototypeSettings.HoldOptions[holdChoice.SelectedIndex];
#endif
            string previousSendTarget=settings.SendTarget;
            output.Stop("Foreground input");keyboard.Suspend();keys.Clear();
            settings.Theme=(KeyboardTheme)themeChoice.SelectedIndex;settings.Comma=PrototypeSettings.Commas[commaChoice.SelectedIndex];settings.Period=PrototypeSettings.Periods[periodChoice.SelectedIndex];settings.SendTarget=PrototypeSettings.SendTargets[sendTargetChoice.SelectedIndex];
            settings.IdleHideSeconds=IdleValues[idleChoice.SelectedIndex];settings.AutoShowChatbox=chatboxCheck.Checked;
            if(!settings.AutoShowChatbox||previousSendTarget!=settings.SendTarget)detectedSendTarget=null;
            RewireOutput();
            if(previousSendTarget!=settings.SendTarget)keyboard.Text="";
            SavePreferences();
        }
        private void SavePreferences()
        {
            VisualStyle.Theme=settings.Theme;VisualStyle.RefreshSystemTheme();ApplyAppearance();dirty=true;
            try{if(saveSettings)settings.Save(PrototypeSettings.UserPath);}catch(IOException error){status="設定を保存できません: "+error.Message;AppLog.Write("settings_error",error.GetType().Name);}
        }
        internal static string ResolveSendTarget(string manual,string detected)
        {
            return detected ?? manual;
        }
        private void RewireOutput()
        {
            if(desktop||vr==null){keyboard.ExternalOutput=null;keyboard.OscMode=false;ApplyChatboxWatch();return;}
            if(!settings.AutoShowChatbox&&ResolveSendTarget(settings.SendTarget,detectedSendTarget)=="Vrchat")
            {
                if(!keyboard.OscMode)vrchatStarted=vrchatLastInput=clock.Elapsed.TotalSeconds;
                keyboard.ExternalOutput=null;
                keyboard.OscMode=true;
            }
            else{keyboard.ExternalOutput=SendWindowsKey;keyboard.OscMode=false;}
            ApplyChatboxWatch();
        }
        internal static bool AllowWindowsKey(bool chatOpen,string value)
        {
            return !chatOpen||value!="Enter";
        }
        private bool SendWindowsKey(Emission emission)
        {
            bool chatOpen=chatFocusSession;
            return (!chatOpen||(chatWindow!=IntPtr.Zero&&ForegroundSession.GetForegroundWindow()==chatWindow))
                &&AllowWindowsKey(chatOpen,emission.Value)
                &&output.SendCurrent(emission,keyboard.StartField);
        }
        private int focusAttempts;
        private double nextFocusAttempt;
        internal static bool RetryFocus(int attempts,double due,double now,bool open,bool sameForeground)
        {
            return attempts>0&&attempts<4&&now>=due&&open&&sameForeground;
        }
        private void FocusChatWindow()
        {
            if(chatFocusSession)return;
            chatFocusSession=true;
            previousChatForeground=ForegroundSession.GetForegroundWindow();
            GetWindowThreadProcessId(previousChatForeground,out previousChatProcess);
            AttemptFocus();
        }
        private void AttemptFocus()
        {
            focusAttempts++;
            nextFocusAttempt=clock.Elapsed.TotalSeconds+.25;
            chatWindow=ChatboxWatch.FindVrchatWindow();
            if(chatWindow==IntPtr.Zero)return;
            if(chatWindow==previousChatForeground||TrySwitchForeground(chatWindow))
            {
                focusAttempts=0;
                AppLog.Write("chat_focus","VRChat focused");
            }
            else AppLog.Write("chat_focus","VRChat foreground request not applied");
        }
        private static bool TrySwitchForeground(IntPtr window)
        {
            if(window==IntPtr.Zero)return false;
            SetForegroundWindow(window);
            IntPtr foreground=ForegroundSession.GetForegroundWindow();
            if(foreground==window)return true;

            uint process;
            uint foregroundThread=GetWindowThreadProcessId(foreground,out process);
            uint currentThread=GetCurrentThreadId();
            if(foregroundThread==0||foregroundThread==currentThread
                ||!AttachThreadInput(currentThread,foregroundThread,true))return false;
            try
            {
                BringWindowToTop(window);
                SetForegroundWindow(window);
            }
            finally
            {
                AttachThreadInput(currentThread,foregroundThread,false);
            }
            return ForegroundSession.GetForegroundWindow()==window;
        }
        private void RestoreChatForeground()
        {
            uint process;
            if(previousChatForeground!=IntPtr.Zero&&ForegroundSession.GetForegroundWindow()==chatWindow
                &&GetWindowThreadProcessId(previousChatForeground,out process)!=0&&process==previousChatProcess)
                AppLog.Write("chat_focus",TrySwitchForeground(previousChatForeground)
                    ?"previous window restored":"previous window foreground request not applied");
            chatWindow=previousChatForeground=IntPtr.Zero;
            focusAttempts=0;
            chatFocusSession=false;
            previousChatProcess=0;
        }
        private void ApplyChatboxWatch()
        {
            bool wanted=!desktop&&vr!=null&&settings.AutoShowChatbox;
            if(wanted&&chatboxWatch==null)
            {
                chatboxWatch=new ChatboxWatch(500);
                chatboxWatch.Changed+=ChatboxDetected;
                chatboxWatch.Start();
                dirty=true;
            }
            else if(!wanted&&chatboxWatch!=null)
            {
                RestoreChatForeground();
                chatboxWatch.Dispose();
                chatboxWatch=null;
                dirty=true;
            }
        }
        private void ChatboxDetected(bool open)
        {
            if(IsDisposed||!IsHandleCreated)return;
            try
            {
                BeginInvoke((Action)delegate
                {
                    if(IsDisposed||chatboxWatch==null||chatboxWatch.ChatboxOpen!=open)return;
                    if(open)
                    {
                        FocusChatWindow();
                        if(!shown)Toggle();
                    }
                });
            }
            catch(InvalidOperationException)
            {
            }
        }
        private void SetDetectedSendTarget(string target)
        {
            string previous=ResolveSendTarget(settings.SendTarget,detectedSendTarget);
            detectedSendTarget=target;
            if(previous==target)return;
            output.Stop("Foreground input");
            keyboard.Text="";
            RewireOutput();
            keyboard.Suspend();
            keys.Clear();
            dirty=true;
            AppLog.Write("send_target",previous+" -> "+target);
        }
        private void ApplyAppearance(){
            BackColor=preview.BackColor=VisualStyle.Page;ForeColor=VisualStyle.Ink;
            preferencesBar.BackColor=VisualStyle.Keyboard;preferencesBar.ForeColor=VisualStyle.Ink;
            foreach(Control control in preferencesBar.Controls){control.BackColor=VisualStyle.Keyboard;control.ForeColor=VisualStyle.Ink;}
            foreach(Button b in new[]{toggle,connect,resetPlacement,settingsButton}){b.BackColor=VisualStyle.Function;b.ForeColor=VisualStyle.Ink;b.FlatAppearance.BorderColor=VisualStyle.Stroke;}
        }
        internal void SetPreferencesForTest(int theme,int comma,int period){themeChoice.SelectedIndex=theme;commaChoice.SelectedIndex=comma;periodChoice.SelectedIndex=period;}
        private bool DispatchSummon(string command)
        {
            if(IsDisposed||!IsHandleCreated)return false;
            int cancelled=0;
            bool applied=false;
            using(ManualResetEvent done=new ManualResetEvent(false))
            {
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if(Interlocked.CompareExchange(ref cancelled,0,0)!=0)return;
                        bool requested=command=="Show";
                        // Showing arms no key; normal foreground output remains connected.
                        output.Stop("Foreground input");RewireOutput();keyboard.Suspend();
                        if(shown!=requested)Toggle();applied=true;
                        try
                        {
                            done.Set();
                        }
                        catch(ObjectDisposedException)
                        {
                        }
                    }
                    );
                }
                catch(InvalidOperationException)
                {
                    return false;
                }
                if(!done.WaitOne(1000))
                {
                    Interlocked.Exchange(ref cancelled,1);
                    return false;
                }
                return applied;
            }
        }
        private void Connect()
        {
            if (vr != null) return;
            try
            {
                vr = new SteamVr(shown);
                if(startupRetry!=null)startupRetry.Connected();
                RewireOutput();
                status = "SteamVR connected";
                connect.Enabled = false;
                connect.Visible=false;
            }
            catch (Exception error)
            {
                double now=clock.Elapsed.TotalSeconds;
                if(startupRetry!=null)
                {
                    startupRetry.Failed(now);
                    status=startupRetry.Scheduled?"SteamVRの起動待機中":"SteamVRへの接続に失敗しました";
                }
                else status = error.Message;
                AppLog.Write("connect_failed", error.ToString());
            }
            dirty = true;
        }
        private void Toggle()
        {
            if(shown)output.Stop("Local text");
            shown = !shown;
            if(desktop&&!shown)keyboard.ResetSymbolPanel();
            lastActivity=clock.Elapsed.TotalSeconds;
            keyboard.Suspend();
            keys.Clear();
            RewireOutput();
            try
            {
                if (vr != null) vr.SetVisible(shown, keyboard);
            }
            catch (Exception error)
            {
                FailVr(error);
            }
            toggle.Text = shown ? "非表示" : "表示";
            dirty = true;
        }
        private void FailVr(Exception error)
        {
            AppLog.Write("vr_error", error.ToString());
            if (vr != null)
            {
                vr.Dispose();
                vr = null;
            }
            keyboard.Suspend();
            status = error.Message;
            connect.Enabled = true;
            connect.Visible=!desktop;
            dirty = true;
            output.Stop("External input stopped: SteamVR error");
            RewireOutput();
        }
        internal static bool VrchatInputExpired(double elapsed,double idle)
        {
            return elapsed>=600||idle>=60;
        }
        private void Tick()
        {
            string previousText=keyboard.Text;
            bool previouslyShown=shown;
            InputTicks++;
            double now = clock.Elapsed.TotalSeconds;
            if(!desktop&&now>=nextVrServerCheck)
            {
                nextVrServerCheck=now+1;
                Process[] servers=Process.GetProcessesByName("vrserver");
                bool running=servers.Length>0;
                foreach(Process server in servers)server.Dispose();
                if(sawVrServer&&!running)
                {
                    AppLog.Write("steamvr_exit","vrserver stopped");
                    Close();
                    return;
                }
                sawVrServer|=running;
            }
            if(!desktop&&vr==null&&startupRetry!=null&&startupRetry.Due(now))Connect();
            if(now>=nextThemeCheck){nextThemeCheck=now+1;if(VisualStyle.Theme==KeyboardTheme.System&&VisualStyle.RefreshSystemTheme()){ApplyAppearance();dirty=true;}}
            if(output.Active&&!output.HasForegroundTarget())
            {
                output.Stop("External input stopped: foreground changed");
                keyboard.ResetPunctuation();
                dirty=true;
            }
            if (desktop)
            {
                HandInput left = new HandInput(Axis(Keys.A, Keys.D), Axis(Keys.S, Keys.W), keys.Contains(Keys.Q), keys.Contains(Keys.E), keys.Contains(Keys.R));
                HandInput right = new HandInput(Axis(Keys.Left, Keys.Right), Axis(Keys.Down, Keys.Up), keys.Contains(Keys.P), keys.Contains(Keys.O), keys.Contains(Keys.I));
                left.Button1=keys.Contains(Keys.Z);
                left.Button2=keys.Contains(Keys.X);
                right.Button1=keys.Contains(Keys.C);
                right.Button2=keys.Contains(Keys.V);
                if(desktopVisibility.Update(left.StickClick,right.StickClick,true))Toggle();
                else if(shown){keyboard.Update(left,right,now);if(keyboard.TakeHideRequest())Toggle();}
            }
            else if (vr != null)
            {
                try
                {
                    PipelineTrace.Record(0,0,keyboard.Left.Index,keyboard.Right.Index);
                    // While the SteamVR dashboard is open the user is interacting with the
                    // dashboard, not the keyboard: treat that as activity so the idle
                    // timer does not hide the keyboard before the dashboard closes.
                    // While the keyboard is visible its own overlay breaks the chatbox
                    // match, so detection only runs while hidden.
                    pollActivity = vr.Poll(keyboard, now) || vr.DashboardOpen;
                    if(pollActivity)lastActivity=now;
                    status = vr.Status;
                    if(output.Active&&!vr.CaptureActive)
                    {
                        output.Stop("External input stopped: capture released");
                        keyboard.Suspend();
                    }
                    shown = vr.Visible;
                    toggle.Text = shown ? "非表示" : "表示";
                    if (vr.QuitRequested)
                    {
                        Close();
                        return;
                    }
                }
                catch (Exception error)
                {
                    lastActivity=now;
                    FailVr(error);
                }
            }
            else lastActivity=now;
            if(keyboard.Menu.Changed)SyncMenu();
            if(keyboard.Menu.Open){lastActivity=now;vrchatLastInput=now;}
            if(!desktop&&vr!=null&&settings.IdleHideSeconds>0&&shown&&now-lastActivity>=settings.IdleHideSeconds)
            {
                // No input for a while: hide so the controllers belong to the game again.
                lastActivity=now;
                Toggle();
            }
            if (desktop) status = shown ? "Desktop simulation - WASD / arrows move; Q / P type" : "Hidden - press Esc or Show to continue";
            if(!shown&&chatFocusSession)RestoreChatForeground();
            if(focusAttempts>0)
            {
                bool open=shown&&chatboxWatch!=null&&chatboxWatch.ChatboxOpen;
                bool same=ForegroundSession.GetForegroundWindow()==previousChatForeground;
                if(RetryFocus(focusAttempts,nextFocusAttempt,now,open,same))AttemptFocus();
                else if(!same||!open||focusAttempts>=4)focusAttempts=0;
            }
            if(previouslyShown&&!shown)PipelineTrace.Save();
            if(!desktop&&keyboard.OscMode)
            {
                if(keyboard.Text!=previousText)vrchatLastInput=now;
                if(!keyboard.Menu.Open&&VrchatInputExpired(now-vrchatStarted,now-vrchatLastInput))
                {
                    AppLog.Write("send_target_timeout","VRChat input timed out");
                    SetDetectedSendTarget("Windows");
                }
            }
            if (keyboard.Text.Length != lastTextLength)
            {
                lastTextLength = keyboard.Text.Length;
                AppLog.Write("text_count", "length=" + lastTextLength + "; insertions=" + keyboard.Insertions + "; deletions=" + keyboard.Deletions);
            }
            dirty |= !keyboard.SameVisual(lastRender)||shown!=lastShown||RenderCaption()!=lastCaption;
            bool refresh=!desktop&&shown&&now>=nextRefresh;
            if (!renderPending && (dirty&&now>=nextRender||refresh))
            {
                Draw(dirty);
                nextRender = now + 1.0 / 90;
                nextRefresh = now + 1.0 / 30;
            }
            string watchStatus=chatboxWatch!=null?chatboxWatch.Status:null;
            string title=(desktop?BuildInfo.AppName+" — PC試作":BuildInfo.AppName)+(watchStatus!=null?"  |  "+watchStatus:"");
            if(Text!=title)Text=title;
        }
        private float Axis(Keys minus, Keys plus)
        {
            return (keys.Contains(plus) ? 1 : 0) - (keys.Contains(minus) ? 1 : 0);
        }
        private void Draw(bool present=true)
        {
            if(renderPending)return;
            renderPending=true;dirty=false;
            Keyboard snapshot=keyboard.RenderSnapshot();bool visible=shown;
            int frame=++frameSequence;PipelineTrace.Record(2,frame,snapshot.Left.Index,snapshot.Right.Index);
            string caption=RenderCaption();
            lastRender=snapshot;lastCaption=caption;lastShown=visible;
            SteamVr surface=vr;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap image=null;Exception failure=null;
                try
                {
                    PipelineTrace.Record(3,frame,snapshot.Left.Index,snapshot.Right.Index);
                    image=Renderer.Draw(snapshot,caption,visible,desktop);
                    PipelineTrace.Record(4,frame,snapshot.Left.Index,snapshot.Right.Index);
                    if(surface!=null&&visible)surface.Upload(image);
                    PipelineTrace.Record(5,frame,snapshot.Left.Index,snapshot.Right.Index);
                }
                catch(Exception error){failure=error;}
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        PipelineTrace.Record(6,frame,snapshot.Left.Index,snapshot.Right.Index);
                        renderPending=false;
                        if(IsDisposed){if(image!=null)image.Dispose();return;}
                        if(failure!=null){if(image!=null)image.Dispose();FailVr(failure);return;}
                        CompletedRenderFrames++;
                        if(present)Present(image);else if(image!=null)image.Dispose();
                    });
                }
                catch(InvalidOperationException){if(image!=null)image.Dispose();}
            });
        }
        private void Present(Bitmap image)
        {
            PresentedFrames++;
            Image old = preview.Image;
            preview.Image = image;
            if (old != null) old.Dispose();
        }
        private static bool SimulationKey(Keys key)
        {
            return key == Keys.W || key == Keys.A || key == Keys.S || key == Keys.D || key == Keys.Q || key == Keys.P || key == Keys.E || key == Keys.R || key == Keys.O || key == Keys.I || key == Keys.Z || key == Keys.X || key == Keys.C || key == Keys.V || key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down;
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if(themeChoice.Focused||commaChoice.Focused||periodChoice.Focused||sendTargetChoice.Focused)return base.ProcessCmdKey(ref msg,keyData);
            if (key == Keys.Escape)
            {
                if (!keys.Contains(key))
                {
                    Toggle();
                    keys.Add(key);
                }
                return true;
            }
            if (desktop && SimulationKey(key))
            {
                if(keys.Add(key))Tick();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            bool released=keys.Remove(e.KeyCode);
            if(desktop&&released&&SimulationKey(e.KeyCode))Tick();
            base.OnKeyUp(e);
        }
    }
}
