using System;
namespace StickKeyboard
{
    internal static class Row
    {
        internal const int Columns=12;
        internal static readonly string[] Pairs={"()","[]","{}","「」","『』","（）","\"\"","''"};
        private static readonly string[][] Map={
            "q w e r t y u i o p [] \\".Split(),
            "a s d f g h j k l ; '' Enter".Split(),
            "z x c v b n m , . / Shift Backspace".Split(),
            "! @ # $ % ^ & * () [] _ +".Split(),
            "1 2 3 4 5 6 7 8 9 0 - =".Split(),
            "Commands = {} 「」 『』 （） \"\" '' \\ \x60 | ~".Split(),
            "~ _ + | : < > ? 、 。 「」 『』".Split(),
            "Esc Tab Ctrl Alt Win ImeToggle Left Right Undo … Backspace Enter".Split(),
            "Symbols Backspace Space Enter / - = , . ‥ () []".Split()
        };
        internal static string At(int layer,int column,int band){return Map[layer*3+band][column];}
    }

    internal sealed class RowCursor
    {
        public int Index,Band=1;
        public bool Moved;
        private bool blocked=true,wasDown;
        private int horizontal;
        private double repeat,started;
        private string pending;
        private bool vertical;
        public bool Toggle;
        public bool Pending {get{return pending!=null;}}
        public RowCursor(int index){Index=index;}
        internal RowCursor RenderSnapshot(){return (RowCursor)MemberwiseClone();}
        internal int DiagnosticFlags{get{return Band|(blocked?4:0);}}
        public void Suspend(){pending=null;vertical=false;Toggle=false;blocked=true;horizontal=0;Band=1;Moved=false;}
        public string Update(HandInput hand,double now,int layer,PrototypeSettings options)
        {
            Moved=Toggle=false;
            float x=Math.Abs(hand.X),y=Math.Abs(hand.Y);
            bool neutral=Math.Max(x,y)<.30f;
            bool press=hand.Select&&!wasDown;
            wasDown=hand.Select;
            if(blocked)
            {
                if(neutral&&!hand.Select)blocked=false;
                return null;
            }
            if(pending!=null)
            {
                if((now-started)*1000+1e-6>=options.HoldMs)
                {
                    Toggle=true;
                    pending=null;
                }
                else if(!hand.Grip||!hand.Select)
                {
                    string value=pending;
                    pending=null;
                    return value;
                }
                return null;
            }
            if(neutral){horizontal=0;Band=1;vertical=false;}
            if(press&&hand.Grip&&Band==1)
            {
                pending=Row.At(layer,Index,1);
                started=now;
                return null;
            }
            float threshold=options.Flick==0?.68f:options.Flick==2?.4f:.53f;
            if(horizontal==0&&!vertical&&y>x&&y>=threshold)
            {
                vertical=true;
                if(hand.Grip&&!hand.Select)
                {
                    Band=hand.Y>0?0:2;
                    return Row.At(layer,Index,Band);
                }
            }
            else if(horizontal==0&&!vertical&&x>=y&&x>=.53f)
            {
                horizontal=hand.X>0?1:-1;
                repeat=now+.32;
                Moved=true;
            }
            else if(horizontal!=0&&hand.X*horizontal>=.48f&&now>=repeat)
            {
                repeat=now+options.RepeatSeconds;
                Moved=true;
            }
            if(Moved)Index=(Index+horizontal+Row.Columns)%Row.Columns;
            return press&&Band==1?Row.At(layer,Index,1):null;
        }
    }
}
