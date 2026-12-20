using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace StickKeyboard
{
    internal static class Renderer
    {
        public const int LeftExtension=192,Width=992+LeftExtension,Height=494,EditorHeight=88;
        private const int OriginX=64-LeftExtension,OriginY=192;
        public static Color LeftColour {get{return VisualStyle.Dark?Color.FromArgb(63,214,255):Color.FromArgb(0,125,175);}}
        public static Color RightColour {get{return VisualStyle.Dark?Color.FromArgb(255,175,76):Color.FromArgb(205,112,8);}}
        private static void Text(Graphics g,string text,float size,Color colour,RectangleF box,bool centre)
        {
            using(Font f=new Font("Yu Gothic UI",size,FontStyle.Regular,GraphicsUnit.Pixel))using(Brush b=new SolidBrush(colour))using(StringFormat s=new StringFormat
            {
                Alignment=centre?StringAlignment.Center:StringAlignment.Near,LineAlignment=centre?StringAlignment.Center:StringAlignment.Near,Trimming=StringTrimming.EllipsisCharacter
            }
            )g.DrawString(text,f,b,box,s);
        }
        internal static bool LargeNumpad(Keyboard state){return state.Layout.Keys[state.Left.Index].Board==Board.Numpad;}
        internal static RectangleF Bounds(Keyboard state,Key key){
            if(!LargeNumpad(state))return key.Bounds;
            if(key.Board==Board.Numpad)return new RectangleF(key.Bounds.X-LeftExtension,key.Bounds.Y,key.Bounds.Width,key.Bounds.Height);
            return key.Bounds;
        }
        internal static RectangleF PanelBounds(Keyboard state,Key key)
        {
            return new RectangleF(464+key.Column*128,240+key.Row*107.5f,128,107.5f);
        }
        internal static bool Visible(Keyboard state,Key key)
        {
            Board left=state.Layout.Keys[state.Left.Index].Board,right=state.Layout.Keys[state.Right.Index].Board;
            if(key.Board==Board.Commands){
                if(key.Value=="CapsLock")return right==Board.Commands;
                return right==Board.Commands;
            }
            if(key.Board==Board.SideLeft)return !LargeNumpad(state);
            if(key.Board==Board.SideRight)return right!=Board.Commands&&right!=Board.Symbols;
            return key.Board==Board.Vowels&&!LargeNumpad(state)||key.Board==Board.Consonants&&right==Board.SideRight||key.Board==left||key.Board==right;
        }
        internal static int HitTest(Keyboard state,float x,float y)
        {
            Board right=state.Layout.Keys[state.Right.Index].Board;
            if(right==Board.Commands)for(int i=0;i<state.Layout.Keys.Count;i++)
            {
                Key k=state.Layout.Keys[i];
                if(k.Board==Board.Commands&&PanelBounds(state,k).Contains(x,y))return i;
            }
            for(int i=0;i<state.Layout.Keys.Count;i++)
            {
                Key k=state.Layout.Keys[i];
                if(k.Board==Board.Commands)continue; // Already tested at the visible panel position above.
                if(!Visible(state,k)||right==Board.Commands&&k.Board==Board.Consonants)continue;
                if(Bounds(state,k).Contains(x,y))return i;
            }
            return -1;
        }
        internal static int HitTestCanvas(Keyboard state,float x,float y,bool editor)
        {
#if COMBINED
            if(state.Preferences.UseRow)return RowRenderer.HitTestCanvas(state,x-LeftExtension,y-(Height-RowRenderer.Height)/2,editor);
#endif
            return HitTest(state,x+OriginX,y+OriginY-(editor?EditorHeight:0));
        }
        private static void Cap(Graphics g,Keyboard state,Key key,RectangleF box,bool selected,bool left,bool panel)
        {
            bool function=key.Board==Board.SideLeft||key.Board==Board.SideRight||key.Value=="Esc"||key.Board==Board.Commands&&key.Value!="CapsLock";
            Color fill=state.ModifierActive(key)?(VisualStyle.Dark?VisualStyle.Popup:VisualStyle.Flick):function?VisualStyle.Function:VisualStyle.Key;
            using(Brush face=new SolidBrush(fill))g.FillRectangle(face,box);
            if(selected&&state.Right.FlickMode&&!left&&state.Right.Candidate!=Direction.None)
            {
                Direction d=state.Right.Candidate;
                PointF center=new PointF(box.X+box.Width/2,box.Y+box.Height/2);
                PointF p=d==Direction.Up||d==Direction.Left?new PointF(box.Left,box.Top):new PointF(box.Right,box.Bottom);
                PointF q=d==Direction.Up?new PointF(box.Right,box.Top):d==Direction.Down?new PointF(box.Left,box.Bottom):d==Direction.Left?new PointF(box.Left,box.Bottom):new PointF(box.Right,box.Top);
                if(Layout.Flick(key.Value,d)!=null)using(Brush shade=new SolidBrush(VisualStyle.Flick))g.FillPolygon(shade,new[]
                {
                    center,p,q
                }
                );
            }
            using(Pen border=new Pen(VisualStyle.Stroke,1))g.DrawRectangle(border,box.X,box.Y,box.Width,box.Height);
            if(selected)using(Pen p=new Pen(left?LeftColour:RightColour,3))g.DrawRectangle(p,box.X+2,box.Y+2,box.Width-4,box.Height-4);
            string value=key.Value.StartsWith("symbol",StringComparison.Ordinal)?state.Resolve(key.Value):key.Value.Length==1?state.Character(key).ToUpperInvariant():key.Value=="Backspace"?"⌫":key.Value=="Enter"?"↵":key.Value=="Space"?"空白":key.Value=="Symbols"?"記号":key.Value=="Shift"?"⇧":key.Value=="CapsLock"?"Caps":key.Value=="Undo"?"戻す":key.Value=="Left"?"←":key.Value=="Right"?"→":key.Label;
            if(key.Value=="ImeToggle")value="半／全";
            if(key.Value=="Symbols"&&(state.Layout.Keys[state.Right.Index].Board==Board.Symbols||state.Layout.Keys[state.Right.Index].Board==Board.Commands))value="英字";
            if(key.Value=="Undo")value="元に戻す";
            if(key.Value=="Next")value=(state.SymbolPage+1)+"/6 ›";
            if(selected&&!left&&state.Right.FlickMode&&state.Right.Candidate!=Direction.None)
            {
                string candidate=Layout.Flick(key.Value,state.Right.Candidate);
                if(candidate!=null)value=state.Resolve(candidate).ToUpperInvariant();
            }
            Text(g,value,key.Value=="CapsLock"?23:value.Length>5?20:function&&value.Length>1?23:36,VisualStyle.Ink,box,true);
            if(key.Board==Board.Consonants&&!panel&&key.Value.Length==1)
            {
                Direction[] dirs=
                {
                    Direction.Up,Direction.Left,Direction.Right,Direction.Down
                }
                ;
                foreach(Direction d in dirs)
                {
                    string f=Layout.Flick(key.Value,d);
                    if(f==null)continue;
                    bool chosen=selected&&state.Right.FlickMode&&state.Right.Candidate==d;
                    RectangleF at=d==Direction.Up?new RectangleF(box.X+box.Width/2-30,box.Y+2,60,20):d==Direction.Down?new RectangleF(box.X+box.Width/2-30,box.Bottom-24,60,20):d==Direction.Left?new RectangleF(box.X+8,box.Y+30,44,24):new RectangleF(box.Right-52,box.Y+30,44,24);
                    Text(g,state.Resolve(f).ToUpperInvariant(),chosen?22:17,chosen?Color.FromArgb(35,42,51):VisualStyle.Muted,at,true);
                }
            }
        }
        private static readonly object cacheGate=new object();
        private static Bitmap cachedGrid;
        private static string cachedSignature;
        public static Bitmap Draw(Keyboard state,string status,bool shown,bool editor=false)
        {
            if(state.Menu.Open)return state.Menu.Draw(state.Preferences,editor);
#if COMBINED
            if(state.Preferences.UseRow)
            {
                var result=new Bitmap(Width,Height+(editor?EditorHeight:0));
                using(var g=Graphics.FromImage(result))
                using(var strip=RowRenderer.Draw(state,status,shown,editor))
                    g.DrawImageUnscaled(strip,LeftExtension,(Height-RowRenderer.Height)/2);
                return result;
            }
#endif
            if(state.Right.FlickMode&&state.Right.Candidate!=Direction.None)return DrawUncached(state,status,shown,editor);
            Board right=state.Layout.Keys[state.Right.Index].Board;
            if(right==Board.SideRight)right=Board.Consonants;
            string signature=VisualStyle.Dark+"|"+LargeNumpad(state)+"|"+right+"|"+state.SymbolPage+"|"+state.ShiftActive+"|"+state.CtrlActive+"|"+state.AltActive+"|"+state.CapsLock+"|"+state.Preferences.Comma+"|"+state.Preferences.Period+"|"+shown+"|"+status+"|"+editor+"|"+(editor?state.Caret+":"+state.AllSelected+":"+state.Text:"")+"|"+state.OscMode+(state.OscMode?":"+state.Text:"");
            Bitmap image;
            lock(cacheGate)
            {
                if(cachedGrid==null||signature!=cachedSignature)
                {
                    if(cachedGrid!=null)cachedGrid.Dispose();
                    cachedGrid=DrawGrid(state,status,shown,editor,false);cachedSignature=signature;
                }
                image=(Bitmap)cachedGrid.Clone();
            }
            DrawCursors(image,state,editor);
            return image;
        }
        private static void DrawCursors(Bitmap image,Keyboard state,bool editor)
        {
            using(Graphics g=Graphics.FromImage(image))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(-OriginX,-OriginY+(editor?EditorHeight:0));
                foreach(bool left in new[]{true,false})
                {
                    Key key=state.Layout.Keys[left?state.Left.Index:state.Right.Index];
                    RectangleF box=key.Board==Board.Commands?PanelBounds(state,key):Bounds(state,key);
                    using(Pen p=new Pen(left?LeftColour:RightColour,3))g.DrawRectangle(p,box.X+2,box.Y+2,box.Width-4,box.Height-4);
                }
            }
        }
        internal static Bitmap DrawUncached(Keyboard state,string status,bool shown,bool editor=false)
        {
            if(state.Menu.Open)return state.Menu.Draw(state.Preferences,editor);
            bool flick=state.Right.FlickMode&&state.Right.Candidate!=Direction.None;
            Bitmap image=DrawGrid(state,status,shown,editor,flick);
            if(!flick)DrawCursors(image,state,editor);
            return image;
        }
        // VRChat kana chat mode shows the pending romaji buffer on the notice line.
        private static string OscNotice(Keyboard state)
        {
            string t=state.Text;
            if(t.Length==0)return null;
            string tail=t.Length>40?"…"+t.Substring(t.Length-40):t;
            return tail+"  "+t.Length+"/"+Keyboard.ChatboxLimit;
        }
        private static Bitmap DrawGrid(Keyboard state,string status,bool shown,bool editor,bool selection)
        {
            int editorOffset=editor?EditorHeight:0;
            Bitmap image=new Bitmap(Width,Height+editorOffset,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using(Graphics g=Graphics.FromImage(image))
            {
                g.Clear(Color.Transparent);
                int backgroundLeft=LargeNumpad(state)?0:LeftExtension;
                using(Brush page=new SolidBrush(VisualStyle.Page))g.FillRectangle(page,backgroundLeft,0,Width-backgroundLeft,Height+editorOffset);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                string mods=(state.ShiftActive?"SHIFT ":"")+(state.CtrlActive?"CTRL ":"")+(state.AltActive?"ALT ":"")+(state.CapsLock?"CAPS":"");
                if(editor)
                {
                    using(Brush b=new SolidBrush(state.AllSelected?Color.FromArgb(38,72,112):VisualStyle.Field))g.FillRectangle(b,16+LeftExtension,16,960,72);
                    string marked=state.Text.Insert(Math.Min(state.Caret,state.Text.Length),"|");
                    string visible=marked.Length>105?"..."+marked.Substring(marked.Length-105):marked;
                    Text(g,visible,28,VisualStyle.Ink,new RectangleF(28+LeftExtension,24,936,56),false);
                }
                string notice=!shown?"非表示":state.OscMode?OscNotice(state):mods.Length>0?mods.Trim():status;
                if(!String.IsNullOrEmpty(notice))Text(g,notice,18,VisualStyle.Muted,new RectangleF(16+LeftExtension,12+editorOffset,960,24),true);
                if(LargeNumpad(state)&&(state.CapsLock||state.ShiftActive))
                {
                    RectangleF badge=new RectangleF(16,6+editorOffset,100,36);
                    using(Brush active=new SolidBrush(VisualStyle.Dark?VisualStyle.Popup:VisualStyle.Flick))
                        g.FillRectangle(active,badge);
                    Text(g,"⇧",24,VisualStyle.Ink,badge,true);
                }
                g.TranslateTransform(-OriginX,-OriginY+editorOffset);
                using(Brush b=new SolidBrush(VisualStyle.Keyboard))g.FillRectangle(b,80,240,960,430);
                Board right=state.Layout.Keys[state.Right.Index].Board;
                if(LargeNumpad(state))foreach(Key key in state.Layout.Keys)if(key.Board==Board.Numpad)
                    Cap(g,state,key,Bounds(state,key),selection&&key==state.Layout.Keys[state.Left.Index],true,false);
                foreach(Key key in state.Layout.Keys)
                {
                    if(key.Board==Board.Numpad)continue;
                    if(!Visible(state,key)||right==Board.Commands&&key.Board==Board.Consonants)continue;
                    bool l=key==state.Layout.Keys[state.Left.Index],r=key==state.Layout.Keys[state.Right.Index];
                    // Normal side columns give way to the large numpad.
                    if(key.Board==Board.Commands)
                    {
                        if(key.Value!="CapsLock"||right!=Board.Consonants&&right!=Board.SideRight)continue;
                        Cap(g,state,key,Bounds(state,key),false,false,false);
                    }
                    else Cap(g,state,key,Bounds(state,key),selection&&(l||r),l,false);
                }
                if(right==Board.Commands)foreach(Key key in state.Layout.Keys)if(key.Board==Board.Commands)Cap(g,state,key,PanelBounds(state,key),selection&&key==state.Layout.Keys[state.Right.Index],false,true);
            }
            return image;
        }
    }
}



