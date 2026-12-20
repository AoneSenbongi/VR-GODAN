using System;
using System.Drawing;
using System.Drawing.Text;
namespace StickKeyboard
{
    internal sealed class VrSettings
    {
        private static readonly string[] Names={"テーマ","自動非表示","振動","読点","句点","送信先","チャット検出","フリック感度","連続移動速度","左手の上下判定"};
        private static readonly string[][] Choices={
            new[]{"システム","ライト","ダーク"},new[]{"オフ","5秒","10秒","20秒","30秒","60秒","2分"},
            new[]{"オフ","弱","中","強"},PrototypeSettings.Commas,PrototypeSettings.Periods,
            new[]{"Windows","VRChat"},new[]{"オフ","オン"},new[]{"低","標準","高"},
            new[]{"遅い","標準","速い"},new[]{"狭い","標準","広い"}
        };
        private int index,choice;
        private bool ready,leaving,blocked;
        private double since=-1;
        internal bool Open {get;private set;}
        internal bool Changed;
        internal int View {get{return Open?index*100+choice:-1;}}
        internal VrSettings Snapshot(){return (VrSettings)MemberwiseClone();}
        internal void Reset(){since=-1;ready=leaving=Open=blocked=false;}
        private static int Selection(int item,PrototypeSettings p)
        {
            switch(item)
            {
                case 0:return (int)p.Theme;
                case 1:return Math.Max(0,Array.IndexOf(MainForm.IdleValues,p.IdleHideSeconds));
                case 2:return p.Haptics;
                case 3:return Array.IndexOf(PrototypeSettings.Commas,p.Comma);
                case 4:return Array.IndexOf(PrototypeSettings.Periods,p.Period);
                case 5:return Array.IndexOf(PrototypeSettings.SendTargets,p.SendTarget);
                case 6:return p.AutoShowChatbox?1:0;
                case 7:return p.Flick;
                case 8:return p.Speed;
                default:return p.Vertical;
            }
        }
        private void Commit(PrototypeSettings p)
        {
            switch(index)
            {
                case 0:p.Theme=(KeyboardTheme)choice;break;
                case 1:p.IdleHideSeconds=MainForm.IdleValues[choice];break;
                case 2:p.Haptics=choice;break;
                case 3:p.Comma=PrototypeSettings.Commas[choice];break;
                case 4:p.Period=PrototypeSettings.Periods[choice];break;
                case 5:p.SendTarget=PrototypeSettings.SendTargets[choice];break;
                case 6:p.AutoShowChatbox=choice==1;break;
                case 7:p.Flick=choice;break;
                case 8:p.Speed=choice;break;
                case 9:p.Vertical=choice;break;
            }
            Changed=true;
        }
        private static bool Rest(HandInput h)
        {
            return !h.Select&&!h.StickClick&&!h.Button1&&!h.Button2&&Math.Max(Math.Abs(h.X),Math.Abs(h.Y))<.30f;
        }
        internal bool Handle(HandInput l,HandInput r,double now,PrototypeSettings p)
        {
            bool rest=Rest(l)&&Rest(r),released=!l.Grip&&!r.Grip;
            if(leaving){if(rest&&released)leaving=false;return true;}
            if(!Open)
            {
                if(!l.Grip||!r.Grip){since=-1;blocked=false;return false;}
                if(!rest)blocked=true;
                if(blocked)return false;
                if(since<0)since=now;
                if(now-since>=.5)
                {
                    Open=true;ready=false;since=-1;index=0;choice=Selection(index,p);
                }
                return true;
            }
            if(rest&&released){ready=true;return true;}
            if(!ready)return true;
            if(!released){Open=false;leaving=true;}
            else if(l.Select||r.Select)Commit(p);
            else
            {
                float x=Math.Abs(l.X)>Math.Abs(r.X)?l.X:r.X;
                float y=Math.Abs(l.Y)>Math.Abs(r.Y)?l.Y:r.Y;
                if(Math.Max(Math.Abs(x),Math.Abs(y))<.55f)return true;
                if(Math.Abs(y)>Math.Abs(x))
                {
                    index=(index+Names.Length+(y>0?-1:1))%Names.Length;
                    choice=Selection(index,p);
                }
                else
                {
                    int count=Choices[index].Length;
                    choice=(choice+count+(x>0?1:-1))%count;
                }
            }
            ready=false;
            return true;
        }

        internal Bitmap Draw(PrototypeSettings p,bool editor)
        {
            int width=Renderer.Width-Renderer.LeftExtension;
            int height=Renderer.Height;
            var image=new Bitmap(Renderer.Width,height+(editor?Renderer.EditorHeight:0));
            using(var g=Graphics.FromImage(image))
            using(var font=new Font("Yu Gothic UI",24,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var small=new Font("Yu Gothic UI",18,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var ink=new SolidBrush(VisualStyle.Ink))
            using(var muted=new SolidBrush(VisualStyle.Muted))
            using(var active=new SolidBrush(VisualStyle.Dark?VisualStyle.Popup:VisualStyle.Function))
            using(var border=new Pen(VisualStyle.Dark?Color.FromArgb(63,214,255):Color.FromArgb(0,125,175),2))
            using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            {
                g.TranslateTransform(Renderer.LeftExtension,editor?Renderer.EditorHeight:0);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                using(var bg=new SolidBrush(VisualStyle.Page))g.FillRectangle(bg,0,0,width,height);
                int rows=height<300?3:9;
                int first=Math.Max(0,Math.Min(index-rows/2,Names.Length-rows));
                int h=(height-36)/rows;
                for(int i=first;i<first+rows;i++)
                {
                    int y=4+(i-first)*h;
                    bool selected=i==index;
                    int current=Selection(i,p);
                    string label=Choices[i][selected?choice:current];
                    if(selected)
                    {
                        g.FillRectangle(active,16,y,width-32,h);
                        g.DrawRectangle(border,16,y,width-32,h);
                        label="◀    "+label+"    ▶"+(current==choice?"":"  *");
                    }
                    g.DrawString(Names[i],font,selected?ink:muted,new RectangleF(30,y,410,h),center);
                    g.DrawString(label,font,selected?ink:muted,new RectangleF(460,y,490,h),center);
                }
                g.DrawString((index+1)+" / "+Names.Length+"      ↑↓ 項目     ←→ 変更     トリガーで保存     グリップで戻る",small,muted,new RectangleF(0,height-31,width,30),center);
            }
            return image;
        }
    }
}
