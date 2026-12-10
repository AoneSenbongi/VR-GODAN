using System;
using System.Collections.Generic;
using System.Drawing;
namespace StickKeyboard
{
    internal enum Direction
    {
        None, Left, Right, Up, Down
    }
    internal enum Board
    {
        Vowels, Consonants, Numpad, Commands, Symbols, SideLeft, SideRight
    }
    internal sealed class Key
    {
        public string Value;
        public Board Board;
        public int Row, Column, Span=1;
        public RectangleF Bounds;
        public string Label
        {
            get
            {
                return Value=="CapsLock"?"Caps":Value=="Next"?"Next >":Value;
            }
        }
        public string ShiftedValue
        {
            get
            {
                return Value;
            }
        }
    }
    internal sealed class Layout
    {
        public readonly List<Key> Keys=new List<Key>();
        public const string Symbols="!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";
        private void Add(Board b,string v,int row,int col,int span)
        {
            float x,y,w,h;
            if(b==Board.SideLeft||b==Board.SideRight)
            {
                x=b==Board.SideLeft?80:848;y=240+row*86;w=192;
                h=b==Board.SideRight&&row==3?172:86;
            }
            else if(b==Board.Commands)
            {
                string[] side=
                {
                    "Undo","Left","Symbols","Shift","Backspace","Right","Space","Enter"
                }
                ;
                int slot=Array.IndexOf(side,v);
                if(v=="CapsLock")
                {
                    x=464;
                    y=584;
                    w=192;
                    h=86;
                }
                else if(slot>=0)
                {
                    bool right=slot>=4;
                    int sideRow=slot%4;
                    x=right?848:80;
                    y=240+sideRow*86;
                    w=192;
                    h=right&&sideRow==3?172:86;
                }
                else
                {
                    x=-1000;
                    y=-1000;
                    w=192;
                    h=86;
                }
            }
            else if(b==Board.Numpad)
            {
                x=80+col*192;
                y=240+row*107.5f;
                w=192*span;
                h=107.5f;
            }
            else if(b==Board.Symbols)
            {
                x=464+col*128;
                y=240+row*(430f/3);
                w=128;
                h=430f/3;
            }
            else
            {
                x=(b==Board.Vowels?272:464)+col*192;
                y=240+row*86;
                w=192;
                h=86;
            }
            Keys.Add(new Key
            {
                Board=b,Value=v,Row=row,Column=col,Span=span,Bounds=new RectangleF(x,y,w,h)
            }
            );
        }
        public Layout()
        {
            for(int i=0;i<5;i++) Add(Board.Vowels,"aiueo"[i].ToString(),i,0,1);
            string[] rows=
            {
                "kh","sm","ty","nr"," w"
            }
            ;
            for(int r=0;r<5;r++)for(int c=0;c<2;c++)if(rows[r][c]!=' ')Add(Board.Consonants,rows[r][c].ToString(),r,c,1);
            Add(Board.Consonants,"Esc",4,0,1);
            string[] nums=
            {
                "789","456","123"
            }
            ;
            for(int r=0;r<3;r++)for(int c=0;c<3;c++)Add(Board.Numpad,nums[r][c].ToString(),r,c,1);
            Add(Board.Numpad,"0",3,0,2);
            Add(Board.Numpad,".",3,2,1);
            string[] commands=
            {
                "Shift","Ctrl","Alt","Win","Tab","Esc","Space","Enter","Backspace","Undo","Left","Right"
            }
            ;
            for(int i=0;i<12;i++)Add(Board.Commands,commands[i],i/3,i%3,1);
            string[] ls={"Ctrl","Left","Symbols","Shift","ImeToggle"},rs={"Backspace","Right","Space","Enter"};
            for(int i=0;i<5;i++)Add(Board.SideLeft,ls[i],i,0,1);
            for(int i=0;i<4;i++)Add(Board.SideRight,rs[i],i,0,1);
            for(int i=0;i<8;i++)Add(Board.Symbols,"symbol"+i,i/3,i%3,1);
            Add(Board.Symbols,"Next",2,2,1);
        }
        public int Find(string value)
        {
            for(int i=0;i<Keys.Count;i++)if(Keys[i].Value==value)return i;
            throw new ArgumentException(value);
        }
        public int At(Board b,int row,int column)
        {
            for(int i=0;i<Keys.Count;i++)
            {
                Key k=Keys[i];
                if(k.Board==b&&k.Row==row&&column>=k.Column&&column<k.Column+k.Span)return i;
            }
            return -1;
        }
        private int DomainAt(Board board,int row,int column)
        {
            if(board==Board.Vowels)return At(column==0?Board.SideLeft:Board.Vowels,row,0);
            if(board==Board.Consonants)return column==2?At(Board.SideRight,Math.Min(row,3),0):At(Board.Consonants,row,column);
            return At(board,row,column);
        }
        public int Move(int index,Direction d,ref int column,bool sideKeys=true)
        {
            if(d==Direction.None)return index;
            Key key=Keys[index];
            Board domain=key.Board==Board.SideLeft?Board.Vowels:key.Board==Board.SideRight?Board.Consonants:key.Board;
            int rows=domain==Board.Vowels||domain==Board.Consonants?5:domain==Board.Symbols?3:4;
            int cols=domain==Board.Vowels||domain==Board.Consonants&&!sideKeys?2:3;
            int row=key.Board==Board.SideRight?column:key.Row;
            int col=key.Board==Board.SideLeft?0:key.Board==Board.Vowels?1:key.Board==Board.SideRight?2:column;
            bool horizontal=d==Direction.Left||d==Direction.Right;
            int step=d==Direction.Left||d==Direction.Up?-1:1;
            if(horizontal)
            {
                if(domain==Board.Numpad)col=d==Direction.Left?key.Column-1:key.Column+key.Span;
                else col+=step;
            }
            else row+=step;
            for(int i=0;i<(horizontal?cols:rows);i++)
            {
                row=(row+rows)%rows;col=(col+cols)%cols;
                int next=DomainAt(domain,row,col);
                if(next>=0&&next!=index)
                {
                    Board board=Keys[next].Board;
                    column=board==Board.SideLeft||board==Board.SideRight?row:board==Board.Vowels?0:col;
                    return next;
                }
                if(horizontal)col+=step;else row+=step;
            }
            return index;
        }
        public static string Flick(string key,Direction d)
        {
            string[] ids=
            {
                "k","h","s","m","t","y","n","r","w"
            }
            ;
            // Columns: up, left, right, down. No numeric flicks.
            string[,] v=
            {
                {
                    "q",null,"g",null
                }
                ,
                {
                    "f","p","b",null
                }
                ,
                {
                    "j",null,"z",null
                }
                ,
                {
                    "l",null,"-",null
                }
                ,
                {
                    "c",null,"d",null
                }
                ,
                {
                    "x","()",null,null
                }
                ,
                {
                    null,null,null,null
                }
                ,
                {
                    "?","。","!","、"
                }
                ,
                {
                    "v","「」",null,null
                }
            }
            ;
            int c=d==Direction.Up?0:d==Direction.Left?1:d==Direction.Right?2:d==Direction.Down?3:-1;
            for(int i=0;i<ids.Length;i++)if(key==ids[i]&&c>=0)return v[i,c];
            return null;
        }
    }
}


