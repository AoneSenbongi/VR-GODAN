using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace StickKeyboard
{
#if COMBINED
    internal static class RowRenderer
#else
    internal static class Renderer
#endif
    {
        public const int LeftExtension=0,Width=992,Height=Top+FaceHeight+16,EditorHeight=80;
        private const int Top=40,Start=16,Pitch=(Width-2*Start)/Row.Columns,FaceHeight=120;
        private static void Label(Graphics g,string s,Font font,Color color,Rectangle box)
        {
            using(var b=new SolidBrush(color))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(s,font,b,box,format);
        }
        internal static int HitTestCanvas(Keyboard k,float x,float y,bool editor)
        {
            x-=Start;y-=Top+(editor?EditorHeight:0);
            if(x<0||x>=Pitch*Row.Columns||y<0||y>=FaceHeight)return -1;
            return (int)x/Pitch+(y<35?0:y<85?Row.Columns:2*Row.Columns);
        }
        private static string Caption(string value)
        {
            switch(value)
            {
                case "''":return "'";
                case "\\":return "＼";
                case "Commands":return "操作";
                case "Symbols":return "記号";
                case "ImeToggle":return "半／全";
                case "Enter":return "↵";
                case "Shift":return "⇧";
                case "Ctrl":case "Win":case "Alt":case "Tab":case "Esc":return value;
                case "Backspace":return "⌫";
                case "Left":return "←";
                case "Right":return "→";
                case "Undo":return "戻す";
                case "Space":return "空白";
                default:return value.ToUpperInvariant();
            }
        }
        public static Bitmap Draw(Keyboard k,string status,bool shown,bool editor=false)
        {
            if(k.Menu.Open)return k.Menu.Draw(k.Preferences,editor);
#if COMBINED
            var lc=k.RowLeft;var rc=k.RowRight;
#else
            var lc=k.Left;var rc=k.Right;
#endif
            int offset=editor?EditorHeight:0;
            var image=new Bitmap(Width,Height+offset);
            using(var g=Graphics.FromImage(image))
            using(var main=new Font("Yu Gothic UI",36,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var hint=new Font("Yu Gothic UI",19,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var small=new Font("Yu Gothic UI",21,FontStyle.Regular,GraphicsUnit.Pixel))
            {
                g.Clear(VisualStyle.Page);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Color left=VisualStyle.Dark?Color.FromArgb(63,214,255):Color.FromArgb(0,125,175);
                Color right=VisualStyle.Dark?Color.FromArgb(255,175,76):Color.FromArgb(205,112,8);
                if(editor)
                {
                    string text=k.Text.Insert(k.Caret,"│");
                    Label(g,text.Substring(Math.Max(0,text.Length-55)),hint,VisualStyle.Ink,new Rectangle(8,6,976,66));
                }
                g.TranslateTransform(0,offset);
                string mods=(k.ShiftActive?"SHIFT ":"")+(k.CtrlActive?"CTRL ":"")+(k.AltActive?"ALT ":"")+(k.CapsLock?"CAPS":"");
                string notice=!shown?"非表示":k.OscMode?k.Text:mods.Length>0?mods.Trim():status;
                if(!String.IsNullOrEmpty(notice))
                    Label(g,notice,hint,VisualStyle.Muted,new Rectangle(Start,0,Width-2*Start,Top));
                for(int i=0;i<Row.Columns;i++)
                {
                    int x=Start+i*Pitch;
                    bool l=i==lc.Index,r=i==rc.Index;
                    string key=Row.At(k.Layer,i,1);
                    bool active=key=="Ctrl"&&k.CtrlActive||key=="Alt"&&k.AltActive;
                    Color face=active?(VisualStyle.Dark?VisualStyle.Popup:VisualStyle.Flick):
                        key.Length>2?VisualStyle.Function:VisualStyle.Key;
                    using(var b=new SolidBrush(face))g.FillRectangle(b,x,Top,Pitch,FaceHeight);
                    using(var pen=new Pen(VisualStyle.Stroke))g.DrawRectangle(pen,x,Top,Pitch,FaceHeight);
                    for(int chosen=0;chosen<=2;chosen+=2)
                    if((l&&lc.Band==chosen)||(r&&rc.Band==chosen))
                    {
                        int edge=Top+(chosen==0?0:FaceHeight);
                        using(var brush=new SolidBrush(VisualStyle.Flick))
                            g.FillPolygon(brush,new[]{new Point(x,edge),new Point(x+Pitch,edge),new Point(x+Pitch/2,Top+(chosen==0?40:FaceHeight-40))});
                    }
                    for(int j=0;j<3;j++)
                    {
                        string value=Caption(k.Resolve(Row.At(k.Layer,i,j)));
                        Color ink=j==1?VisualStyle.Ink:(l&&lc.Band==j||r&&rc.Band==j)?Color.FromArgb(35,42,51):VisualStyle.Muted;
                        Font font=j==1?(value.Length>1?small:main):hint;
                        Label(g,value,font,ink,new Rectangle(x,Top-11+j*43,Pitch,56));
                    }
                    if(l||r)using(var pen=new Pen(l?left:right,3))
                        g.DrawRectangle(pen,x+2,Top+2,Pitch-4,FaceHeight-4);
                    if(l&&r)using(var pen=new Pen(right,3))
                    {
                        g.DrawLines(pen,new[]{new Point(x+Pitch/2,Top+2),new Point(x+Pitch-2,Top+2),
                            new Point(x+Pitch-2,Top+FaceHeight-2),new Point(x+Pitch/2,Top+FaceHeight-2)});
                    }
                }
            }
            return image;
        }
    }
}
