using System;
using System.Collections.Generic;
namespace StickKeyboard
{
    internal struct HandInput
    {
        public float X,Y;
        public float NativeAge;
        public bool Select,Grip,StickClick,Available,Button1,Button2;
        public HandInput(float x,float y,bool select,bool grip=false,bool click=false)
        {
            X=x;
            NativeAge=0;
            Y=y;
            Select=select;
            Grip=grip;
            StickClick=click;
            Available=true;
            Button1=Button2=false;
        }
    }
    internal sealed class Cursor
    {
        public int Index,Column;
        public bool Moved,Committed;
        public Direction Candidate
        {
            get;
            private set;
        }
        public int FlickBase
        {
            get;
            private set;
        }
        public bool FlickMode
        {
            get;
            private set;
        }
        private readonly Dictionary<Board,int> saved=new Dictionary<Board,int>();
        private readonly Dictionary<Board,int> columns=new Dictionary<Board,int>();
        private bool blocked=true,armed,previousGrip;
        private Direction direction;
        private double repeat;
        private bool deleteHeld;
        private double nextDelete;
        public Cursor(int index)
        {
            Index=index;
        }
        internal Cursor RenderSnapshot(){return (Cursor)MemberwiseClone();}
        internal int DiagnosticFlags{get{return (blocked?1:0)|(armed?2:0)|(FlickMode?4:0)|((int)direction<<3)|((int)Candidate<<6);}}
        public void Suspend()
        {
            deleteHeld=false;
            blocked=true;
            armed=false;
            Candidate=direction=Direction.None;
            FlickMode=previousGrip=false;
            Moved=Committed=false;
        }
        public void Cancel()
        {
            deleteHeld=false;
            blocked=true;
            armed=false;
            Candidate=direction=Direction.None;
        }
        public void CancelInput()
        {
            deleteHeld=false;armed=false;Candidate=Direction.None;
            if(FlickMode)blocked=true;
        }
        public void Switch(Layout layout,Board board)
        {
            Key old=layout.Keys[Index];
            if(old.Board==board)return;
            saved[old.Board]=Index;
            columns[old.Board]=Column;
            Index=saved.ContainsKey(board)?saved[board]:layout.Find(board==Board.Vowels?"a":board==Board.Consonants?"k":board==Board.Numpad?"5":board==Board.Commands?"Shift":"symbol0");
            Column=columns.ContainsKey(board)?columns[board]:layout.Keys[Index].Column;
            Cancel();
        }
        public static Direction Axis(float x,float y,Direction prior,bool preferVertical=false,float bias=1.4f)
        {
            float ax=Math.Abs(x),ay=Math.Abs(y);
            if(Math.Max(ax,ay)<.30f)return Direction.None;
            if(Math.Max(ax,ay)<.55f)return prior;
            bool horizontal=ax>=(preferVertical?bias:1f)*ay;
            if(Math.Abs(ax-ay)<.12f&&prior!=Direction.None)horizontal=prior==Direction.Left||prior==Direction.Right;
            return horizontal?(x<0?Direction.Left:Direction.Right):(y<0?Direction.Down:Direction.Up);
        }
        private static Direction FlickAxis(float x,float y,Direction prior,int sensitivity)
        {
            float ax=Math.Abs(x),ay=Math.Abs(y);
            if(Math.Max(ax,ay)<.30f)return Direction.None;
            if(Math.Max(ax,ay)<(sensitivity==0?.5f:sensitivity==2?.31f:.35f))return prior;
            bool horizontal=ax>=ay;
            if(Math.Abs(ax-ay)<.08f&&prior!=Direction.None)horizontal=prior==Direction.Left||prior==Direction.Right;
            return horizontal?(x<0?Direction.Left:Direction.Right):(y<0?Direction.Down:Direction.Up);
        }
        public string Update(Layout layout,HandInput input,double now,bool flick,bool allowClick=false,bool sideKeys=true,bool preferVertical=false,PrototypeSettings options=null)
        {
            Moved=Committed=false;
            bool neutral=Math.Max(Math.Abs(input.X),Math.Abs(input.Y))<.30f;
            if(flick!=previousGrip)
            {
                bool ready=!blocked&&!input.Select;
                previousGrip=flick;
                FlickMode=flick;
                FlickBase=Index;
                Cancel();
                if(flick&&ready){blocked=false;armed=true;}
            }
            if(input.StickClick&&!allowClick)
            {
                Cancel();
                return null;
            }
            if(blocked)
            {
                if(neutral&&!input.Select)
                {
                    blocked=false;
                    armed=true;
                }
                return null;
            }
            bool pressed=input.Select&&armed;
            armed=!input.Select;
            if(flick)
            {
                Direction next=FlickAxis(input.X,input.Y,Candidate,options==null?1:options.Flick);
                if(neutral&&Candidate!=Direction.None)
                {
                    string value=Layout.Flick(layout.Keys[FlickBase].Value,Candidate);
                    Candidate=Direction.None;
                    if(value!=null)
                    {
                        Committed=true;
                        return value;
                    }
                    return null;
                }
                Candidate=next;
                if(Candidate!=Direction.None)return null;
                return pressed&&neutral?layout.Keys[FlickBase].Value:null;
            }
            int previousIndex=Index;
            Direction d=Axis(input.X,input.Y,direction,preferVertical,options==null?1.4f:1f+.4f*options.Vertical);
            if(direction!=Direction.None&&d!=Direction.None)d=direction;
            if(d==Direction.None)
            {
                direction=Direction.None;
            }
            else if(d!=direction||now>=repeat)
            {
                int next=layout.Move(Index,d,ref Column,sideKeys);
                Moved=next!=Index;
                Index=next;
                repeat=now+(d!=direction?.320:options==null?.110:options.RepeatSeconds);
                direction=d;
            }
            string current=layout.Keys[Index].Value;
            if(!input.Select||Index!=previousIndex)deleteHeld=false;
            if(pressed){deleteHeld=current=="Backspace";nextDelete=now+.450;return current;}
            if(deleteHeld&&input.Select&&current=="Backspace"&&now>=nextDelete){nextDelete=now+.080;return current;}
            return null;
        }
    }
    internal sealed class Emission
    {
        public string Value;
        public string OriginalValue;
        public int DeleteBefore;
        public bool Shift,Ctrl,Alt,Caps;
    }
    internal sealed class TapHoldModifier
    {
        private bool armed,down,used;
        private double started;
        public bool Active{get{return down;}}
        public bool LongHeld(double now){return down&&now-started>=.300;}
        public bool Update(bool pressed,double now)
        {
            if(!pressed&&!down){armed=true;return false;}
            if(pressed&&!down&&armed){down=true;used=false;started=now;return false;}
            if(!pressed&&down){bool tap=!used&&now-started<.300;down=false;return tap;}
            return false;
        }
        public void Consume(){if(down)used=true;}
        public void Reset(){armed=down=used=false;}
    }
    internal sealed class Keyboard
    {
#if COMBINED
        internal RowCursor RowLeft=new RowCursor(3),RowRight=new RowCursor(7);
        internal int Layer;
#endif
        public readonly Layout Layout;
        public readonly Cursor Left,Right;
        public const int MaxLength=240;
        public const int ChatboxLimit=144;
        // VRChat kana chat mode: keys accumulate into the local text buffer and
        // Enter commits it to the chatbox instead of emitting IME key events.
        public bool OscMode
        {
            get;
            set;
        }
        public Action<string> CommitText;
        private int Limit
        {
            get
            {
                return OscMode?ChatboxLimit:MaxLength;
            }
        }
        private string text="";
        public PrototypeSettings Preferences=new PrototypeSettings();
        internal VrSettings Menu=new VrSettings();
        private string repeatedPunctuation;
        private int punctuationCount;
        public void StartField(string value)
        {
            ResetPunctuation();
            if(value!=null&&value.Length==1&&"、。，．,.".IndexOf(value[0])>=0&&!CtrlActive&&!AltActive)
            {
                repeatedPunctuation=value;
                punctuationCount=1;
            }
        }
        public void ResetPunctuation(){repeatedPunctuation=null;punctuationCount=0;}
        private bool clicksArmed;
        private bool heldShift,heldCtrl,latchedCtrl,latchedShift,faceDeleteHeld;
        private readonly TapHoldModifier leftShift=new TapHoldModifier(),rightShift=new TapHoldModifier(),rightCtrl=new TapHoldModifier();
        private double nextFaceDelete;
        private double inputTime,shiftTapTime=double.NegativeInfinity;
        private int shiftTapSource=-1;
        private void ClearShiftTap(){shiftTapSource=-1;shiftTapTime=double.NegativeInfinity;}
        private void ShiftTap(int source,double now)
        {
            if(CapsLock){CapsLock=false;latchedShift=false;ClearShiftTap();return;}
            if(shiftTapSource==source&&now>=shiftTapTime&&now-shiftTapTime<=.350)
            {
                CapsLock=!CapsLock;latchedShift=false;ClearShiftTap();
            }
            else{latchedShift=!latchedShift;shiftTapSource=source;shiftTapTime=now;}
        }
        private int restoreLeft=-1,restoreColumn;
        private bool commandsGripActive;
        private readonly bool[] faces=new bool[3],faceArmed=new bool[3];
        public string Text
        {
            get
            {
                return text;
            }
            set
            {
                text=value??"";
                Caret=text.Length;
                AllSelected=false;
                history.Clear();
                ResetPunctuation();
            }
        }
        public int Caret
        {
            get;
            private set;
        }
        private readonly List<Tuple<string,int,bool>> history=new List<Tuple<string,int,bool>>();
        public bool AllSelected
        {
            get;
            private set;
        }
        public bool ShiftActive
        {
            get{return latchedShift||heldShift;}
            private set{latchedShift=value;}
        }
        public bool CtrlActive
        {
            get{return latchedCtrl||heldCtrl;}
            private set{latchedCtrl=value;}
        }
        public bool AltActive
        {
            get;
            private set;
        }
        public bool CapsLock
        {
            get;
            private set;
        }
        public bool HideRequested
        {
            get;
            private set;
        }
        public bool LeftPulse,RightPulse;
        public string LastShortcut
        {
            get;
            private set;
        }
        public int Insertions,Deletions,Moves,SymbolPage;
        public Action<string> CopyText;
        public Func<string> PasteText;
        // A session assigns this callback. Local and external output are mutually exclusive.
        public Func<Emission,bool> ExternalOutput;
        public Keyboard()
        {
            Layout=new Layout();
            Left=new Cursor(Layout.Find("a"));
            Right=new Cursor(Layout.Find("k"));
        }
        // Immutable-for-render copy: never feed input into this snapshot.
        private Keyboard(Keyboard source)
        {
#if COMBINED
            RowLeft=source.RowLeft.RenderSnapshot();RowRight=source.RowRight.RenderSnapshot();Layer=source.Layer;
#endif
            Layout=source.Layout;Left=source.Left.RenderSnapshot();Right=source.Right.RenderSnapshot();
            text=source.text;Caret=source.Caret;AllSelected=source.AllSelected;
            heldShift=source.heldShift;latchedShift=source.latchedShift;
            heldCtrl=source.heldCtrl;latchedCtrl=source.latchedCtrl;AltActive=source.AltActive;CapsLock=source.CapsLock;
            ExternalOutput=source.ExternalOutput;SymbolPage=source.SymbolPage;OscMode=source.OscMode;
            Preferences=source.Preferences.Copy();Menu=source.Menu.Snapshot();
        }
        internal Keyboard RenderSnapshot(){return new Keyboard(this);}
        internal bool SameVisual(Keyboard other)
        {
#if COMBINED
            if(other==null||other.Preferences.UseRow!=Preferences.UseRow||Layer!=other.Layer||
                RowLeft.Index!=other.RowLeft.Index||RowRight.Index!=other.RowRight.Index||
                RowLeft.Band!=other.RowLeft.Band||RowRight.Band!=other.RowRight.Band)return false;
#endif
            return other!=null&&Menu.View==other.Menu.View&&text==other.text&&Caret==other.Caret&&AllSelected==other.AllSelected&&OscMode==other.OscMode&&
                ShiftActive==other.ShiftActive&&CtrlActive==other.CtrlActive&&AltActive==other.AltActive&&CapsLock==other.CapsLock&&
                SymbolPage==other.SymbolPage&&Preferences.Comma==other.Preferences.Comma&&Preferences.Period==other.Preferences.Period&&
                Left.Index==other.Left.Index&&Right.Index==other.Right.Index&&Right.FlickMode==other.Right.FlickMode&&
                Right.Candidate==other.Right.Candidate&&Right.FlickBase==other.Right.FlickBase;
        }
        public void Suspend()
        {
#if COMBINED
            RowLeft.Suspend();RowRight.Suspend();Layer=0;
#endif
            Menu.Reset();
            ClearShiftTap();
            heldShift=heldCtrl=faceDeleteHeld=false;
            leftShift.Reset();rightShift.Reset();rightCtrl.Reset();
            ResetPunctuation();
            Left.Suspend();
            Right.Suspend();
            clicksArmed=false;
            ShiftActive=CtrlActive=AltActive=false;
            HideRequested=false;
            LeftPulse=RightPulse=false;
            Array.Clear(faceArmed,0,faceArmed.Length);
            Array.Clear(faces,0,faces.Length);
        }
        public bool TakeHideRequest()
        {
            bool v=HideRequested;
            HideRequested=false;
            return v;
        }
        // Outside callers (e.g. the VRChat commit callback) request a hide through this.
        public void RequestHide()
        {
            HideRequested=true;
        }
        public string Resolve(string value)
        {
            if(value=="、")return Preferences.Comma;
            if(value=="。")return Preferences.Period;
            if(value.StartsWith("symbol",StringComparison.Ordinal)){
                int i=Int32.Parse(value.Substring(6));
                if(SymbolPage==4)return new[]{Preferences.Comma,Preferences.Period,"，","．","、","。","…","‥"}[i];
                return Layout.Symbols[SymbolPage*8+i].ToString();
            }
            return value;
        }
        public string Character(Key k)
        {
            string v=Resolve(k.Value);
            return v.Length==1&&Char.IsLetter(v[0])&&(ShiftActive^CapsLock)?v.ToUpperInvariant():v;
        }
        public bool ModifierActive(Key k)
        {
            return k.Value=="Shift"&&(ShiftActive||CapsLock)||k.Value=="Ctrl"&&CtrlActive||k.Value=="Alt"&&AltActive||k.Value=="CapsLock"&&CapsLock;
        }
        private void Remember()
        {
            if(history.Count>=100)history.RemoveAt(0);
            history.Add(Tuple.Create(text,Caret,AllSelected));
        }
        private void Undo()
        {
            if(history.Count==0)return;
            Tuple<string,int,bool> previous=history[history.Count-1];
            history.RemoveAt(history.Count-1);
            text=previous.Item1;
            Caret=previous.Item2;
            AllSelected=previous.Item3;
        }
        private bool Append(string value,int deleteBefore=0)
        {
            int available=Limit-(AllSelected?0:text.Length-deleteBefore);
            if(value.Length>available)value=value.Substring(0,available);
            if(value.Length==0)return false;
            Remember();
            if(AllSelected)
            {
                Deletions+=text.Length;
                text="";
                Caret=0;
                AllSelected=false;
                deleteBefore=0;
            }
            if(deleteBefore>0){text=text.Remove(Caret-deleteBefore,deleteBefore);Caret-=deleteBefore;Deletions+=deleteBefore;}
            text=text.Insert(Caret,value);
            Caret+=value.Length;
            Insertions+=value.Length;
            return true;
        }
        public void Insert(int index)
        {
            Apply(Layout.Keys[index].Value);
        }
        internal static bool BracketPair(string value)
        {
#if COMBINED
            return Array.IndexOf(Row.Pairs,value)>=0;
#else
            return value=="()"||value=="「」";
#endif
        }
        public void Click(int index)
        {
#if COMBINED
            if(Preferences.UseRow)
            {
                if(index>=0&&index<3*Row.Columns)Apply(Row.At(Layer,index%Row.Columns,index/Row.Columns));
                return;
            }
#endif
            if(index<0||index>=Layout.Keys.Count)return;
            Left.Cancel();
            Right.Cancel();
            Key key=Layout.Keys[index];
            if(key.Board==Layout.Keys[Left.Index].Board)
            {
                Left.Index=index;
                Left.Column=key.Board==Board.SideLeft?key.Row:key.Column;
            }
            else if(key.Board==Layout.Keys[Right.Index].Board&&key.Board!=Board.Commands)
            {
                Right.Index=index;
                Right.Column=key.Board==Board.SideRight?key.Row:key.Column;
            }
            Apply(key.Value);
        }
        public void ResetSymbolPanel()
        {
            Board board=Layout.Keys[Right.Index].Board;
            if(board==Board.Symbols||board==Board.Commands)Right.Switch(Layout,Board.Consonants);
            commandsGripActive=false;
            SymbolPage=0;
        }
        public void Apply(string value)
        {
            if(value==null)return;
            if(value=="Win"&&(OscMode||ExternalOutput==null))return;
            if(value!="Shift")ClearShiftTap();
            if(value.Length>1&&!value.StartsWith("symbol",StringComparison.Ordinal))ResetPunctuation();
#if COMBINED
            if(Preferences.UseRow&&(value=="Commands"||value=="Symbols"))
            {
                Layer=value=="Commands"?2:1;
                return;
            }
#endif
            if(value=="Symbols")
            {
                if(Layout.Keys[Right.Index].Board==Board.Symbols||Layout.Keys[Right.Index].Board==Board.Commands){Right.Switch(Layout,Board.Consonants);return;}
                SymbolPage=0;
                Right.Switch(Layout,Board.Symbols);
                return;
            }
            if(value=="Next")
            {
                SymbolPage=(SymbolPage+1)%5;
                return;
            }
            if(value=="Shift"||value=="Ctrl"||value=="Alt")
            {
                if(value=="Shift")ShiftTap(2,inputTime);
                if(value=="Ctrl")CtrlActive=!CtrlActive;
                if(value=="Alt")AltActive=!AltActive;
                return;
            }
            if(value=="CapsLock")
            {
                CapsLock=!CapsLock;
                return;
            }
            value=Resolve(value);
            string original=value;
            bool punctuation=value.Length==1&&"、。，．,.".IndexOf(value[0])>=0&&!CtrlActive&&!AltActive;
            int deleteBefore=0;
            if(punctuation){
                punctuationCount=repeatedPunctuation==value?punctuationCount+1:1;repeatedPunctuation=value;
                if(punctuationCount==3){
                    bool ownsPrevious=ExternalOutput!=null||!AllSelected&&Caret>=2&&text.Substring(Caret-2,2)==value+value;
                    if(ownsPrevious){value="…";deleteBefore=2;}ResetPunctuation();
                }
            }else ResetPunctuation();
            LastShortcut="";
            try
            {
                if(ExternalOutput!=null)
                {
                    if(!ExternalOutput(new Emission
                    {
                        Value=value,OriginalValue=original,DeleteBefore=deleteBefore,Shift=ShiftActive,Ctrl=CtrlActive,Alt=AltActive,Caps=CapsLock
                    }
                    ))Suspend();
                    return;
                }
                if(value=="Undo")
                {
                    Undo();
                    return;
                }
                if(value=="ImeToggle")return; // No composition engine here; VRChat mode sends kana directly.
                if(value=="Esc"){AllSelected=false;return;}
                if(value=="Left"||value=="Right")
                {
                    Caret=AllSelected?(value=="Left"?0:text.Length):Math.Max(0,Math.Min(text.Length,Caret+(value=="Left"?-1:1)));
                    AllSelected=false;
                    return;
                }
                if(CtrlActive||AltActive)
                {
                    LastShortcut=(CtrlActive?"Ctrl+":"")+(AltActive?"Alt+":"")+(ShiftActive?"Shift+":"")+value.ToUpperInvariant();
                    if(CtrlActive&&!AltActive)
                    {
                        if(value=="a")AllSelected=true;
                        else if(value=="z")Undo();
                        else if((value=="c"||value=="x")&&AllSelected&&text.Length>0)
                        {
                            if(CopyText!=null)CopyText(text);
                            if(value=="x")
                            {
                                Remember();
                                Deletions+=text.Length;
                                text="";
                                Caret=0;
                                AllSelected=false;
                            }
                        }
                        else if(value=="v"&&PasteText!=null)Append(PasteText()??"");
                    }
                    return;
                }
                if(BracketPair(value))
                {
                    if(Limit-(AllSelected?0:text.Length)>=2&&Append(value))Caret--;
                    return;
                }
                if(value=="Backspace")
                {
                    if(AllSelected)
                    {
                        Remember();
                        Deletions+=text.Length;
                        text="";
                        Caret=0;
                        AllSelected=false;
                    }
                    else if(Caret>0)
                    {
                        Remember();
                        text=text.Remove(Caret-1,1);
                        Caret--;
                        Deletions++;
                    }
                }
                else if(OscMode&&value=="Enter")
                {
                    if(text.Length>0&&CommitText!=null)CommitText(text);
                }
                else if(!Append(value=="Space"?" ":value=="Enter"?"\n":value=="Tab"?"\t":value.Length==1&&Char.IsLetter(value[0])&&(ShiftActive^CapsLock)?value.ToUpperInvariant():value,deleteBefore))ResetPunctuation();
            }
            finally
            {
                leftShift.Consume();rightShift.Consume();rightCtrl.Consume();
                ShiftActive=CtrlActive=AltActive=false;
            }
        }
        private static bool Operation(string value)
        {
            return value!=null&&value.Length>1&&!value.StartsWith("symbol",StringComparison.Ordinal);
        }
        public bool Update(HandInput left,HandInput right,double now)
        {
            inputTime=now;
            LeftPulse=RightPulse=false;
            if(!left.Available||!right.Available)
            {
                Suspend();
                return true;
            }
            if(!left.StickClick&&!right.StickClick)clicksArmed=true;
            if(left.StickClick&&right.StickClick)
            {
                bool toggle=clicksArmed;
                Suspend();
                HideRequested=toggle;
                return true;
            }
            bool wasOpen=Menu.Open;
            bool pending=false;
#if COMBINED
            pending=RowLeft.Pending||RowRight.Pending;
#endif
            if(Menu.Handle(left,right,now,Preferences,pending))
            {
                if(wasOpen!=Menu.Open)
                 {
                     if(Menu.Open&&restoreLeft>=0)
                     {
                         Left.Switch(Layout,Board.Vowels);
                         Left.Index=restoreLeft;Left.Column=restoreColumn;restoreLeft=-1;
                     }
                     if(Menu.Open&&commandsGripActive)
                     {
                         Right.Switch(Layout,Board.Symbols);
                         commandsGripActive=false;
                     }
#if COMBINED
                    RowLeft.Suspend();RowRight.Suspend();
#endif
                    Left.Suspend();Right.Suspend();
                    ResetPunctuation();ClearShiftTap();
                    faceDeleteHeld=heldShift=heldCtrl=false;
                    leftShift.Reset();rightShift.Reset();rightCtrl.Reset();
                    Array.Clear(faceArmed,0,faceArmed.Length);
                    LeftPulse=RightPulse=true;
                }
                return true;
            }
            bool[] raw=
            {
                left.Button1,left.Button2,right.Button1
            }
            ;
            string operation=null;
            string[] names=
            {
                "Backspace","Space","Enter"
            }
            ;
            for(int i=0;i<3;i++)
            {
                if(!raw[i])faceArmed[i]=true;
                if(raw[i]&&faceArmed[i]&&!faces[i])
                {
                    if(operation==null)operation=names[i];
                    faceArmed[i]=false;
                }
                faces[i]=raw[i];
            }
            if(left.Grip||right.Grip||right.Button2)ClearShiftTap();
            if(leftShift.LongHeld(now)||rightShift.LongHeld(now))ClearShiftTap();
            if(leftShift.Update(left.StickClick,now))ShiftTap(0,now);
            if(rightShift.Update(right.StickClick,now))ShiftTap(1,now);
            if(rightCtrl.Update(right.Button2,now)){latchedCtrl=!latchedCtrl;ClearShiftTap();}
            heldShift=leftShift.Active||rightShift.Active;heldCtrl=rightCtrl.Active;
            if(!raw[0])faceDeleteHeld=false;
            if(operation=="Backspace"){faceDeleteHeld=true;nextFaceDelete=now+.450;}
            else if(faceDeleteHeld&&raw[0]&&now>=nextFaceDelete){operation="Backspace";nextFaceDelete=now+.080;}
#if COMBINED
            if(Preferences.UseRow)
            {
                if(operation!=null)
                {
                    RowLeft.Suspend();
                    RowRight.Suspend();
                    if(operation=="Backspace"||operation=="Space")LeftPulse=true;else RightPulse=true;
                    Apply(operation);
                    return true;
                }
                string rowL=RowLeft.Update(left,now,Layer,Preferences);
                string rowR=RowRight.Update(right,now,Layer,Preferences);
                if(RowLeft.Toggle||RowRight.Toggle)
                {
                    Layer=Layer==0?1:0;
                    LeftPulse=RowLeft.Toggle;RightPulse=RowRight.Toggle;
                    RowLeft.Suspend();RowRight.Suspend();
                    ResetPunctuation();ClearShiftTap();
                    return true;
                }
                if(RowLeft.Moved)Moves++;
                if(RowRight.Moved)Moves++;
                LeftPulse=rowL!=null;
                RightPulse=rowR!=null;
                Apply(rowL);
                Apply(rowR);
                return true;
            }
#endif
            if(left.Grip&&Layout.Keys[Left.Index].Board!=Board.Numpad)
            {
                restoreLeft=Left.Index;restoreColumn=Left.Column;Left.Switch(Layout,Board.Numpad);
            }
            else if(!left.Grip&&Layout.Keys[Left.Index].Board==Board.Numpad)
            {
                Left.Switch(Layout,Board.Vowels);
                if(restoreLeft>=0){Left.Index=restoreLeft;Left.Column=restoreColumn;restoreLeft=-1;}
            }
            Board rightBoard=Layout.Keys[Right.Index].Board;
            if(right.Grip&&rightBoard==Board.Symbols)
            {
                Right.Switch(Layout,Board.Commands);
                commandsGripActive=true;
                Right.CancelInput();
            }
            else if(commandsGripActive&&(!right.Grip||rightBoard!=Board.Commands))
            {
                commandsGripActive=false;
                if(rightBoard==Board.Commands)
                {
                    Right.Switch(Layout,Board.Symbols);
                    Right.CancelInput();
                }
            }
            if(operation!=null)
            {
                Left.CancelInput();
                Right.CancelInput();
                if(operation=="Backspace"||operation=="Space")LeftPulse=true;else RightPulse=true;
                Apply(operation);
                return true;
            }
            string r=Right.Update(Layout,right,now,right.Grip&&Layout.Keys[Right.Index].Board==Board.Consonants&&Layout.Keys[Right.Index].Value.Length==1,true,options:Preferences);
            string l=Left.Update(Layout,left,now,false,true,preferVertical:true,options:Preferences);
            if(Left.Moved)
            {
                Moves++;
            }
            if(Right.Moved)
            {
                Moves++;
            }
            RightPulse=r!=null;LeftPulse=l!=null;
            if(Operation(r))
            {
                LeftPulse=false;
                Left.CancelInput();
                if(r!="Backspace")Right.CancelInput();
                Apply(r);
            }
            else if(Operation(l))
            {
                RightPulse=false;
                Right.CancelInput();
                if(l!="Backspace")Left.CancelInput();
                Apply(l);
            }
            else
            {
                Apply(r);
                Apply(l);
            }
            // Candidate changes and mode changes need rendering even without text changes.
            return true;
        }
    }
}

