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
        public int Layer;
        public readonly RowCursor Left,Right;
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
        public int Insertions,Deletions,Moves;
        public Action<string> CopyText;
        public Func<string> PasteText;
        // A session assigns this callback. Local and external output are mutually exclusive.
        public Func<Emission,bool> ExternalOutput;
        public Keyboard()
        {
            Left=new RowCursor(3);
            Right=new RowCursor(7);
        }
        // Immutable-for-render copy: never feed input into this snapshot.
        private Keyboard(Keyboard source)
        {
            Layer=source.Layer;Left=source.Left.RenderSnapshot();Right=source.Right.RenderSnapshot();
            text=source.text;Caret=source.Caret;AllSelected=source.AllSelected;
            heldShift=source.heldShift;latchedShift=source.latchedShift;
            heldCtrl=source.heldCtrl;latchedCtrl=source.latchedCtrl;AltActive=source.AltActive;CapsLock=source.CapsLock;
            ExternalOutput=source.ExternalOutput;OscMode=source.OscMode;
            Preferences=source.Preferences.Copy();Menu=source.Menu.Snapshot();
        }
        internal Keyboard RenderSnapshot(){return new Keyboard(this);}
        internal bool SameVisual(Keyboard other)
        {
            return other!=null&&Menu.View==other.Menu.View&&text==other.text&&Caret==other.Caret&&AllSelected==other.AllSelected&&OscMode==other.OscMode&&
                ShiftActive==other.ShiftActive&&CtrlActive==other.CtrlActive&&AltActive==other.AltActive&&CapsLock==other.CapsLock&&
                Layer==other.Layer&&Preferences.Comma==other.Preferences.Comma&&Preferences.Period==other.Preferences.Period&&
                Left.Index==other.Left.Index&&Right.Index==other.Right.Index&&
                Left.Band==other.Left.Band&&Right.Band==other.Right.Band;
        }
        public void Suspend()
        {
            Menu.Reset();
            ClearShiftTap();
            heldShift=heldCtrl=faceDeleteHeld=false;
            leftShift.Reset();rightShift.Reset();rightCtrl.Reset();
            ResetPunctuation();
            Layer=0;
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
            return value;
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
        internal static bool BracketPair(string value)
        {
            return Array.IndexOf(Row.Pairs,value)>=0;
        }
        public void Click(int index)
        {
            if(index>=0&&index<3*Row.Columns)Apply(Row.At(Layer,index%Row.Columns,index/Row.Columns));
        }
        public void ResetSymbolPanel(){Layer=0;}
        public void Apply(string value)
        {
            if(value==null)return;
            if(value=="Commands"||value=="Symbols")
            {
                Layer=value=="Commands"?2:1;
                return;
            }
            if(value=="Win"&&(OscMode||ExternalOutput==null))return;
            if(value!="Shift")ClearShiftTap();
            if(value.Length>1&&!value.StartsWith("symbol",StringComparison.Ordinal))ResetPunctuation();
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
            if(Menu.Handle(left,right,now,Preferences,Left.Pending||Right.Pending))
            {
                if(wasOpen!=Menu.Open)
                {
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
            if(operation!=null)
            {
                Left.Suspend();
                Right.Suspend();
                if(operation=="Backspace"||operation=="Space")LeftPulse=true;else RightPulse=true;
                Apply(operation);
                return true;
            }
            string l=Left.Update(left,now,Layer,Preferences);
            string r=Right.Update(right,now,Layer,Preferences);
            if(Left.Toggle||Right.Toggle)
            {
                Layer=Layer==0?1:0;
                LeftPulse=Left.Toggle;RightPulse=Right.Toggle;
                Left.Suspend();Right.Suspend();
                ResetPunctuation();ClearShiftTap();
                return true;
            }
            if(Left.Moved)Moves++;
            if(Right.Moved)Moves++;
            LeftPulse=l!=null;
            RightPulse=r!=null;
            Apply(l);
            Apply(r);
            return true;
        }
    }
}
