using System;
using System.Drawing;
using System.Drawing.Text;
namespace StickKeyboard
{
    internal sealed class VrSettings
    {
        private static readonly string[] Names={"テーマ","自動非表示","振動","読点","句点","送信先","チャット検出","フリック感度","連続移動速度","左手の上下判定"
#if COMBINED
            ,"記号切替の長押し","配列"
#endif
        };
        private static readonly string[][] Choices={
            new[]{"システム","ライト","ダーク"},new[]{"オフ","5秒","10秒","20秒","30秒","60秒","2分"},
            new[]{"オフ","弱","中","強"},PrototypeSettings.Commas,PrototypeSettings.Periods,
            new[]{"Windows","VRChat"},new[]{"オフ","オン"},new[]{"低","標準","高"},
            new[]{"遅い","標準","速い"},new[]{"狭い","標準","広い"}
#if COMBINED
            ,Array.ConvertAll(PrototypeSettings.HoldOptions,v=>v+" ms"),new[]{"GODAN","RowQWERTY"}
#endif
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
#if COMBINED
                case 10:return Array.IndexOf(PrototypeSettings.HoldOptions,p.HoldMs);
                case 11:return p.UseRow?1:0;
#endif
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
#if COMBINED
                case 10:p.HoldMs=PrototypeSettings.HoldOptions[choice];break;
                case 11:p.UseRow=choice==1;break;
#endif
            }
            Changed=true;
        }
        private static bool Rest(HandInput h)
        {
            return !h.Select&&!h.StickClick&&!h.Button1&&!h.Button2&&Math.Max(Math.Abs(h.X),Math.Abs(h.Y))<.30f;
        }
        internal bool Handle(HandInput l,HandInput r,double now,PrototypeSettings p,bool pending)
        {
            bool rest=Rest(l)&&Rest(r),released=!l.Grip&&!r.Grip;
            if(leaving){if(rest&&released)leaving=false;return true;}
            if(!Open)
            {
                if(!l.Grip||!r.Grip){since=-1;blocked=false;return false;}
                if(!rest||pending)blocked=true;
                if(blocked)return false;
                if(since<0)since=now;
                if(now-since>=.5)
                {
                    Open=true;ready=false;since=-1;index=0;
#if COMBINED
                    index=11;
#endif
                    choice=Selection(index,p);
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

        private static Color Gray(int dark,int light)
         {
             int v=VisualStyle.Dark?dark:light;
             return Color.FromArgb(v,v,v);
         }
         internal Bitmap Draw(PrototypeSettings p,bool editor)
        {
            int width=Renderer.Width-Renderer.LeftExtension;
            int height=Renderer.Height;
            var image=new Bitmap(Renderer.Width,height+(editor?Renderer.EditorHeight:0));
            using(var g=Graphics.FromImage(image))
            using(var font=new Font("Yu Gothic UI",24,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var small=new Font("Yu Gothic UI",18,FontStyle.Regular,GraphicsUnit.Pixel))
             using(var ink=new SolidBrush(Gray(244,26)))
             using(var muted=new SolidBrush(Gray(194,76)))
             using(var key=new SolidBrush(Gray(64,224)))
             using(var panel=new SolidBrush(Gray(35,249)))
             using(var accent=new SolidBrush(Gray(255,10)))
             using(var line=new Pen(Gray(54,219)))
             using(var left=new StringFormat{LineAlignment=StringAlignment.Center})
             using(var right=new StringFormat{Alignment=StringAlignment.Far,LineAlignment=StringAlignment.Center})
             {
                 g.TranslateTransform(Renderer.LeftExtension,editor?Renderer.EditorHeight:0);
                 g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                 using(var bg=new SolidBrush(Gray(36,239)))g.FillRectangle(bg,0,0,width,height);
                 int rows=height<300?3:Names.Length;
                 int first=Math.Max(0,Math.Min(index-rows/2,Names.Length-rows));
                 int h=(height-16)/rows;
                 int x=248,w=width-x-16;
                 if(VisualStyle.Dark)g.DrawLine(line,x-6,16,x-6,height-16);
                else g.FillRectangle(panel,16,8,x-28,h*rows);
                 int mid=8+h*rows/2;
                 g.DrawString("設定",font,ink,new RectangleF(36,mid-75,104,40),left);
                 g.DrawString((index+1)+" / "+Names.Length,small,muted,new RectangleF(132,mid-75,80,40),right);
                 g.DrawLine(line,36,mid-28,212,mid-28);
                 g.DrawString("上下で選択  左右で変更",small,muted,new RectangleF(30,mid-22,202,30),left);
                 g.DrawString("トリガーで保存",small,muted,new RectangleF(36,mid+8,184,30),left);
                 g.DrawString("グリップで戻る",small,muted,new RectangleF(36,mid+38,184,30),left);
                 for(int i=first;i<first+rows;i++)
                 {
                     int y=8+(i-first)*h;
                     bool selected=i==index;
                     int current=Selection(i,p);
                     string label=Choices[i][selected?choice:current];
                    if(selected&&current!=choice)label+=" *";
                     if(!VisualStyle.Dark)g.FillRectangle(selected?key:panel,x,y,w,h);
                     if(i!=first)g.DrawLine(line,x+(VisualStyle.Dark?24:0),y,x+w,y);
                     if(selected)
                     {
                         if(VisualStyle.Dark)g.FillEllipse(accent,x+4,y+h/2-4,8,8);
                        else g.FillRectangle(accent,x,y,4,h);
                         g.DrawString("‹",font,accent,new RectangleF(x+w-242,y,28,h),left);
                         g.DrawString("›",font,accent,new RectangleF(x+w-48,y,28,h),right);
                     }
                     g.DrawString(Names[i],font,selected?ink:muted,new RectangleF(x+24,y,360,h),left);
                     g.DrawString(label,font,selected?accent:VisualStyle.Dark?muted:ink,new RectangleF(x+w-222,y,166,h),right);
                 }
             }
             return image;
         }
     }
 }
