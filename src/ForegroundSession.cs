using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace StickKeyboard
{
    internal sealed class ForegroundSession
    {
        [StructLayout(LayoutKind.Sequential)]private struct RECT
        {
            public int L,T,R,B;
        }
        [StructLayout(LayoutKind.Sequential)]private struct GUI
        {
            public uint size,flags;
            public IntPtr active,focus,capture,menu,move,caret;
            public RECT rect;
        }
        [StructLayout(LayoutKind.Sequential)]private struct KEY
        {
            public ushort vk,scan;
            public uint flags,time;
            public IntPtr extra;
        }
        [StructLayout(LayoutKind.Explicit,Size=40)]private struct INPUT
        {
            [FieldOffset(0)]public uint type;
            [FieldOffset(8)]public KEY key;
        }
        [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
        [DllImport("kernel32.dll",SetLastError=true)]private static extern IntPtr OpenProcess(uint access,bool inherit,uint processId);
        [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
        [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]private static extern bool GetGUIThreadInfo(uint thread,ref GUI info);
        [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]private static extern short GetKeyState(int key);
        [DllImport("user32.dll")]private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern short VkKeyScanEx(char value,IntPtr layout);
        internal static bool TryImeSymbol(char value,IntPtr layout,out ushort key,out bool shift)
        {
            key=0;shift=false;
            if(value<33||value>126||Char.IsLetterOrDigit(value))return false;
            short mapping=VkKeyScanEx(value,layout);
            if(mapping==-1||((mapping>>8)&~1)!=0)return false;
            key=(ushort)(mapping&255);shift=(mapping&256)!=0;return true;
        }
        internal static IntPtr CurrentLayout(){return GetKeyboardLayout(0);}
        [DllImport("imm32.dll")]private static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hwnd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
        internal static string CompositionSequence(string value,bool imeOpen)
        {
            if(!imeOpen)return null;
            switch(value)
            {
                case "「」":return "[]";
#if COMBINED
                case "『』":return "z[z]";
                case "（）":return "()";
#endif
                case "…":return "z.";case "‥":return "z,";
                case "「":return "[";case "」":return "]";
                case "『":return "z[";case "』":return "z]";
                case "（":return "(";case "）":return ")";
                case "。":case "．":return ".";
                default:return null;
            }
        }
        internal static string WindowsValue(string value)
        {
            return value=="、"||value=="，"?",":value;
        }
        private bool ImeOpen()
        {
            GUI gui=new GUI{size=(uint)Marshal.SizeOf(typeof(GUI))};
            if(!GetGUIThreadInfo(thread,ref gui))return false;
            IntPtr ime=ImmGetDefaultIMEWnd(gui.focus),result;
            return ime!=IntPtr.Zero&&SendMessageTimeout(ime,0x283,new IntPtr(5),IntPtr.Zero,2,1,out result)!=IntPtr.Zero&&result==new IntPtr(1);
        }
        private static bool AppendNativeSequence(List<INPUT> list,string sequence,IntPtr layout)
        {
            List<INPUT> batch=new List<INPUT>();
            foreach(char c in sequence)
            {
                ushort key;bool shift;
                if(c>='a'&&c<='z'){key=(ushort)Char.ToUpperInvariant(c);shift=(GetKeyState(0x14)&1)!=0;}
                else if(!TryImeSymbol(c,layout,out key,out shift))return false;
                if(shift)batch.Add(Key(0x10,0,0));
                batch.Add(Key(key,0,0));batch.Add(Key(key,0,2));
                if(shift)batch.Add(Key(0x10,0,2));
            }
            list.AddRange(batch);return true;
        }
        [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,INPUT[] inputs,int size);
        private IntPtr target,field;
        internal static bool SameField(IntPtr expected,IntPtr current)
        {
            return current!=IntPtr.Zero&&(expected==IntPtr.Zero||expected==current);
        }
        private readonly List<ushort> previousModifiers=new List<ushort>();
        private uint pid,thread;
        private IntPtr processHandle;
        internal bool HasForegroundTarget(){return Active&&GetForegroundWindow()==target;}
        public bool Active
        {
            get;
            private set;
        }
        public string Status="Local text";
        public bool Begin()
        {
            Stop("Local text");
            IntPtr hwnd=GetForegroundWindow();
            uint id;
            uint tid=GetWindowThreadProcessId(hwnd,out id);
            if(hwnd==IntPtr.Zero||id==(uint)Process.GetCurrentProcess().Id)
            {
                Status="Select a target application first";
                return false;
            }
            processHandle=OpenProcess(0x100000,false,id); // SYNCHRONIZE: pins this process identity until Stop.
            if(processHandle==IntPtr.Zero)
            {
                Status="Target unavailable";
                return false;
            }
            target=hwnd;
            pid=id;
            thread=tid;
            Active=true;
            if(!Validate())return false;
            Status="External input: "+Process.GetProcessById((int)pid).ProcessName;
            return true;
        }
        public void Stop(string reason)
        {
            if(Active)AppLog.Write("output_stop",reason);
            previousModifiers.Clear();
            if(processHandle!=IntPtr.Zero){CloseHandle(processHandle);processHandle=IntPtr.Zero;}
            Active=false;
            target=field=IntPtr.Zero;
            Status=reason;
        }
        public bool Validate()
        {
            if(!Active)return false;
            try
            {
                uint currentPid;
                uint currentThread=GetWindowThreadProcessId(target,out currentPid);
                GUI gui=new GUI
                {
                    size=(uint)Marshal.SizeOf(typeof(GUI))
                }
                ;
                if(!IsWindow(target)||GetForegroundWindow()!=target||currentPid!=pid||currentThread!=thread||
                processHandle==IntPtr.Zero||WaitForSingleObject(processHandle,0)!=258||!GetGUIThreadInfo(thread,ref gui)||
                !SameField(field,gui.focus)||(gui.flags&0x1e)!=0)
                {
                    AppLog.Write("output_focus_lost","foreground="+GetForegroundWindow()+"; target="+target+"; focus="+gui.focus+"; flags="+gui.flags);
                    Stop("External input stopped: target/focus changed");
                    return false;
                }
                field=gui.focus;
                return true;
            }
            catch
            {
                Stop("External input stopped: target closed");
                return false;
            }
        }
        private static INPUT Key(ushort vk,ushort scan,uint flags)
        {
            // Navigation keys are distinct from keypad digits even with NumLock on.
            // IMEs use the extended bit; ordinary edit controls can hide its absence.
            if(vk==0x25||vk==0x27||vk==0x5b)flags|=1;
            return new INPUT
            {
                type=1,key=new KEY
                {
                    vk=vk,scan=scan,flags=flags
                }
            }
            ;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW",ExactSpelling=true)]
        private static extern IntPtr ReadEdit(IntPtr hwnd,uint message,IntPtr count,System.Text.StringBuilder text,uint flags,uint timeout,out IntPtr result);
        internal static bool MatchesPair(string text,int start,int end,string original)
        {
            if(start!=end||end<2||end>text.Length||original==null||original.Length!=1)return false;
            string group="、，,".Contains(original)?"、，,":"。．.".Contains(original)?"。．.":"";
            return text[end-2]==text[end-1]&&group.IndexOf(text[end-1])>=0;
        }
        private bool CanReplace(string original)
        {
            var name=new System.Text.StringBuilder(128);
            GetClassName(field,name,name.Capacity);
            string type=name.ToString();
            if(!type.Equals("Edit",StringComparison.OrdinalIgnoreCase)&&!type.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase))return false;
            IntPtr password,selection,count;
            if(SendMessageTimeout(field,0xD2,IntPtr.Zero,IntPtr.Zero,2,5,out password)==IntPtr.Zero||password!=IntPtr.Zero||
               SendMessageTimeout(field,0xB0,IntPtr.Zero,IntPtr.Zero,2,5,out selection)==IntPtr.Zero)return false;
            int start=(int)(selection.ToInt64()&65535),end=(int)((selection.ToInt64()>>16)&65535);
            if(start!=end||end<2||end>4096)return false;
            var text=new System.Text.StringBuilder(end+1);
            return ReadEdit(field,13,new IntPtr(text.Capacity),text,2,5,out count)!=IntPtr.Zero&&count.ToInt64()==end&&
                MatchesPair(text.ToString(),start,end,original);
        }
        public bool Send(Emission e)
        {
            if(!Validate())return false;
            if(!ModifiersClear(delegate(int modifier){return (GetAsyncKeyState(modifier)&0x8000)!=0;},previousModifiers,delegate{System.Threading.Thread.Sleep(1);}))
            {
                Stop("External input stopped: physical modifier held");
                return false;
            }
            List<INPUT> list=new List<INPUT>();
            if(e.DeleteBefore!=0){
                if(e.DeleteBefore!=2||e.Value!="…"||e.Ctrl||e.Alt){Stop("External input stopped: invalid replacement");return false;}
                if(!CanReplace(e.OriginalValue))
                {
                    e.DeleteBefore=0;
                    e.Value=e.OriginalValue??e.Value;
                }
                for(int i=0;i<e.DeleteBefore;i++){list.Add(Key(8,0,0));list.Add(Key(8,0,2));}
            }
            List<ushort> mods=new List<ushort>();
            string v=WindowsValue(e.Value);
            if(v=="Undo")
            {
                v="z";
                e.Ctrl=true;
                e.Alt=e.Shift=e.Caps=false;
            }
            bool letter=v.Length==1&&v[0]>='a'&&v[0]<='z';
            string sequence=!e.Ctrl&&!e.Alt&&CompositionSequence(v,true)!=null?CompositionSequence(v,ImeOpen()):null;
            bool pair=Keyboard.BracketPair(v)&&!e.Ctrl&&!e.Alt;
            if(pair||sequence!=null)
            {
                if(pair&&sequence==null&&v[0]>127)
                {
                    foreach(char c in v){list.Add(Key(0,c,4));list.Add(Key(0,c,6));}
                }
                else if(!AppendNativeSequence(list,sequence??v,GetKeyboardLayout(thread))){Stop("External input stopped: composition key unavailable");return false;}
                if(pair){list.Add(Key(0x25,0,0));list.Add(Key(0x25,0,2));}
                // Native sequences own their temporary Shift transitions too.
                mods.Add(0x10);
            }
            else
            {
            ushort symbolKey=0;bool symbolShift=false;
            if(v.Length==1&&v[0]>=33&&v[0]<=126&&!Char.IsLetterOrDigit(v[0])&&!TryImeSymbol(v[0],GetKeyboardLayout(thread),out symbolKey,out symbolShift))
            {
                Stop("External input stopped: symbol key unavailable in target layout");return false;
            }
            bool shift=letter?(e.Ctrl||e.Alt?e.Shift:e.Shift^e.Caps^((GetKeyState(0x14)&1)!=0)):e.Shift&&(v.Length>1||v.Length==1&&Char.IsDigit(v[0]));
            shift|=symbolShift;
            if(e.Ctrl)mods.Add(0x11);
            if(e.Alt)mods.Add(0x12);
            if(shift)mods.Add(0x10);
            foreach(ushort m in mods)list.Add(Key(m,0,0));
            ushort key=symbolKey;
            if(letter)key=(ushort)Char.ToUpperInvariant(v[0]);
            else if(v.Length==1&&Char.IsDigit(v[0]))key=v[0];
            else if(v=="Space")key=0x20;
            else if(v=="Enter")key=0x0d;
            else if(v=="Tab")key=9;
            else if(v=="Backspace")key=8;
            else if(v=="Left")key=0x25;
            else if(v=="Right")key=0x27;
            else if(v=="ImeToggle")key=0x19;
            else if(v=="Esc")key=0x1b;
            else if(v=="Win")key=0x5b;
            if(key!=0)
            {
                list.Add(Key(key,0,0));
                list.Add(Key(key,0,2));
            }
            else
            {
                if(e.Ctrl||e.Alt||v.Length!=1)
                {
                    Stop("External input stopped: unsupported chord");
                    return false;
                }
                // Explicit symbols use Unicode so US/JIS OEM virtual-key differences do not remap them.
                list.Add(Key(0,v[0],4));
                list.Add(Key(0,v[0],6));
            }
            for(int i=mods.Count-1;i>=0;i--)list.Add(Key(mods[i],0,2));
            }
            if(!Validate())return false;
            uint sent=SendInput((uint)list.Count,list.ToArray(),Marshal.SizeOf(typeof(INPUT)));
            foreach(ushort modifier in mods)if(!previousModifiers.Contains(modifier))previousModifiers.Add(modifier);
            if(sent!=list.Count)
            {
                // Release only key-down events accepted from this batch; never retry the character.
                Dictionary<string,INPUT> owned=new Dictionary<string,INPUT>();
                for(int i=0;i<sent;i++)
                {
                    INPUT item=list[i];
                    string id=item.key.vk+":"+item.key.scan+":"+(item.key.flags&4);
                    if((item.key.flags&2)!=0)owned.Remove(id);
                    else owned[id]=item;
                }
                List<INPUT> release=new List<INPUT>();
                foreach(INPUT down in owned.Values)
                {
                    INPUT up=down;
                    up.key.flags|=2;
                    release.Add(up);
                }
                if(release.Count>0)SendInput((uint)release.Count,release.ToArray(),Marshal.SizeOf(typeof(INPUT)));
                Stop("External input stopped: SendInput blocked/partial (no retry)");
                return false;
            }
            return Validate();
        }
        public bool SendCurrent(Emission e,Action<string> startField=null)
        {
            bool changed=!Active||!Validate();
            if(changed)
            {
                if(!Begin())return false;
                if(startField!=null)startField(e.OriginalValue??e.Value);
                // Never delete punctuation that belonged to a previous foreground app.
                if(e.DeleteBefore>0){e.DeleteBefore=0;e.Value=e.OriginalValue??e.Value;}
            }
            return Send(e);
        }
        internal static bool ModifiersClear(Func<int,bool> isDown,ICollection<ushort> previous,Action wait){
            int remaining=30;
            foreach(int key in new[]{0x10,0x11,0x12,0x5b,0x5c}){
                // SendInput queues events. Even the key-down can still be pending when the next batch starts.
                // Wait only for modifiers emitted by this session; never ignore
                // a modifier that stays down and never inject a release of a physical key.
                while(isDown(key)){
                    if(!previous.Contains((ushort)key)||remaining--<=0)return false;
                    wait();
                }
            }
            return true;
        }
    }
}


