using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Valve.VR;
namespace StickKeyboard
{
    internal static class SelfTests
    {
        private static readonly List<string> passed=new List<string>();
        private static double time;
        [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SendMessageW")]private static extern IntPtr SendMessageValue(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
        [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr hwnd,int show);
        [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,IntPtr process);
        [DllImport("kernel32.dll")]private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]private static extern bool AttachThreadInput(uint from,uint to,bool attach);
        [DllImport("imm32.dll")]private static extern bool ImmDisableIME(uint thread);
        [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
        private static void FocusOwnTestWindow(IntPtr hwnd)
        {
            uint current=GetCurrentThreadId(),foreground=GetWindowThreadProcessId(ForegroundSession.GetForegroundWindow(),IntPtr.Zero);
            bool attached=foreground!=current&&foreground!=0&&AttachThreadInput(current,foreground,true);
            try{ShowWindow(hwnd,9);SetForegroundWindow(hwnd);}finally{if(attached)AttachThreadInput(current,foreground,false);}
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,StringBuilder lp);
        private static HandInput N
        {
            get
            {
                return new HandInput(0,0,false);
            }
        }
        private static HandInput H(float x=0,float y=0,bool select=false,bool grip=false,bool click=false)
        {
            return new HandInput(x,y,select,grip,click);
        }
        private static void A(bool ok,string name)
        {
            if(!ok)throw new Exception("FAIL: "+name);
            passed.Add(name);
        }
        private static uint NativeKeyFlags(ushort vk,uint flags)
        {
            var method=typeof(ForegroundSession).GetMethod("Key",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            object input=method.Invoke(null,new object[]{vk,(ushort)0,flags});
            object key=input.GetType().GetField("key").GetValue(input);
            return (uint)key.GetType().GetField("flags").GetValue(key);
        }
        private static void Step(Keyboard k,HandInput l,HandInput r)
        {
            k.Update(l,r,time+=.02);
        }
        private static void Arm(Keyboard k)
        {
            Step(k,N,N);
            Step(k,N,N);
        }
        private static void Report(string root,string name)
        {
            string hash;
            using(System.Security.Cryptography.SHA256 sha=System.Security.Cryptography.SHA256.Create())
            using(FileStream file=File.OpenRead(Application.ExecutablePath))hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
            File.WriteAllText(Path.Combine(root,"artifacts",name+".json"),new JavaScriptSerializer().Serialize(new
            {
                build=BuildInfo.Id,executable=Application.ExecutablePath,sha256=hash,timestamp_utc=DateTime.UtcNow.ToString("o"),count=passed.Count,passed=passed
            }
            ));
        }
        public static void Previews(string root)
        {
#if COMBINED
            CombinedTest.Previews(root);
#endif
            var panel=new Keyboard();
            var hold=new HandInput(0,0,false,true);
            panel.Update(hold,hold,0);panel.Update(hold,hold,.51);
            panel.Update(new HandInput(0,0,false),new HandInput(0,0,false),.6);
            panel.Update(new HandInput(0,1,false),new HandInput(0,0,false),.7);
            using(var bitmap=Renderer.Draw(panel,null,true))bitmap.Save(System.IO.Path.Combine(root,"artifacts","vr-settings.png"));
             VisualStyle.Theme=KeyboardTheme.Light;
             using(var bitmap=Renderer.Draw(panel,null,true))bitmap.Save(System.IO.Path.Combine(root,"artifacts","vr-settings-light.png"));
             VisualStyle.Theme=KeyboardTheme.Dark;

            VisualStyle.Theme=KeyboardTheme.Dark;Keyboard state=new Keyboard();
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview.png"));
            Arm(state);Step(state,H(grip:true),N);Step(state,H(grip:true),N);
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-numpad.png"));
            state=new Keyboard();Arm(state);Step(state,N,H(grip:true));Step(state,N,H(grip:true));Step(state,N,H(1,0,grip:true));
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-flick.png"));
            state=new Keyboard();state.Apply("Symbols");
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-symbols.png"));
            state=new Keyboard();state.Right.Switch(state.Layout,Board.Commands);
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-commands.png"));
            VisualStyle.Theme=KeyboardTheme.Light;state=new Keyboard();using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-light.png"));VisualStyle.Theme=KeyboardTheme.Dark;
            state=new Keyboard();state.OscMode=true;state.Apply("konnnitiha");
            using(Bitmap image=Renderer.Draw(state,null,true))image.Save(Path.Combine(root,"artifacts","preview-vrchat.png"));
        }
        private static string Current(Keyboard k,bool left)
        {
            return k.Layout.Keys[left?k.Left.Index:k.Right.Index].Value;
        }
        private static void Flick(Keyboard k,string key,float x,float y)
        {
            k.Right.Index=k.Layout.Find(key);
            k.Right.Column=k.Layout.Keys[k.Right.Index].Column;
            Arm(k);
            Step(k,N,H(grip:true));
            Step(k,N,H(grip:true));
            Step(k,N,H(x,y,grip:true));
            Step(k,N,H(grip:true));
        }
        private static void TestMenu()
        {
            var board=new Keyboard();
            var idle=new HandInput(0,0,false);
            var grip=new HandInput(0,0,false,true);
            var next=new HandInput(1,0,false);
            var pull=new HandInput(0,0,true);
            int sent=0;
            board.ExternalOutput=delegate(Emission e){sent++;return true;};
            board.Update(idle,idle,0);
            board.Update(grip,grip,1);
            board.Update(grip,grip,1.499);
            if(board.Menu.Open)throw new Exception("early settings");
            board.Update(grip,grip,1.5);
            board.Update(grip,grip,1.6);
            if(!board.RenderSnapshot().Menu.Open)throw new Exception("settings missing");
            board.Update(idle,idle,2);
            board.Update(next,idle,3);
            board.Update(idle,idle,4);
            board.Update(idle,pull,5);
            if(board.Preferences.Theme!=KeyboardTheme.Light||!board.Menu.Changed)throw new Exception("commit");
            board.Update(idle,idle,6);
            board.Update(idle,next,7);
            board.Update(idle,idle,8);
            board.Update(grip,idle,9);
            board.Update(idle,idle,10);
            if(sent!=0||board.Menu.Open||board.Preferences.Theme!=KeyboardTheme.Light)throw new Exception("menu leak");
            board.Update(grip,grip,11);
            board.Update(new HandInput(1,0,false,true),grip,11.2);
            board.Update(grip,grip,12);
            if(board.Menu.Open)throw new Exception("active grip chord");
             board.Update(idle,idle,13);
             board.Update(grip,grip,14);
             board.Update(grip,grip,14.51);
             board.Update(idle,idle,15);
             board.Update(new HandInput(0,1,false),idle,16);
             board.Update(idle,idle,17);
             board.Update(next,idle,18);
             board.Update(idle,idle,19);
             board.Update(pull,idle,20);
             string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
             try
             {
                 board.Preferences.Save(file);
                 var saved=PrototypeSettings.Load(file);
                 if(saved.Theme!=KeyboardTheme.Light||saved.Vertical!=2)throw new Exception("menu persistence");
             }
             finally{System.IO.File.Delete(file);}
        }
        public static int Run(string root)
        {
#if COMBINED
            CombinedTest.Run();
#else
            TestMenu();
#endif
            passed.Clear();
            A(!ForegroundSession.SameField(new IntPtr(1),new IntPtr(2))&&ForegroundSession.SameField(new IntPtr(1),new IntPtr(1)),"Changing child focus invalidates the session");
            A(ForegroundSession.MatchesPair("a,,",3,3,"，")&&!ForegroundSession.MatchesPair("abc",3,3,"，")
                &&!ForegroundSession.MatchesPair("a,,",1,3,"，")&&!ForegroundSession.MatchesPair("a,,",3,3,"．"),"Only replace verified punctuation without selection");
            A(MainForm.RetryFocus(1,1,2,true,true)&&!MainForm.RetryFocus(1,1,2,false,true)
                &&!MainForm.RetryFocus(1,1,2,true,false)&&!MainForm.RetryFocus(4,1,2,true,true)
                &&!MainForm.RetryFocus(1,1,0,true,true),"Focus retries bounded by time, chat and foreground");
            Keyboard changedField=new Keyboard();
            int deletions=0;
            changedField.ExternalOutput=delegate(Emission item){deletions+=item.DeleteBefore;return true;};
            changedField.Apply(",");
            changedField.StartField(",");
            changedField.Apply(",");
            A(deletions==0,"Two commas in new field do not trigger replacement");
            changedField.Apply(",");
            A(deletions==2,"Third comma in new field triggers replacement");
            var capsIndicator=new Keyboard();
            capsIndicator.Apply("Shift");
            capsIndicator.Apply("Shift");
            A(capsIndicator.CapsLock&&!capsIndicator.ShiftActive&&capsIndicator.ModifierActive(capsIndicator.Layout.Keys[capsIndicator.Layout.Find("Shift")]),"Shift stays highlighted under Caps Lock");
            A(!MainForm.AllowWindowsKey(true,"Enter")&&MainForm.AllowWindowsKey(true,"a")
              &&MainForm.AllowWindowsKey(false,"Enter"),"Detected chat accepts text but reserves submission for VRChat");
            var hiddenPanel=new Keyboard();
            hiddenPanel.Apply("Symbols");
            hiddenPanel.Apply("Next");
            Step(hiddenPanel,N,H(grip:true));
            A(hiddenPanel.Layout.Find("Win")>=0,"Command panel has a Windows key");
            int winColumn=0;
            int winIndex=hiddenPanel.Layout.Move(hiddenPanel.Layout.At(Board.Commands,0,0),Direction.Down,ref winColumn);
            A(hiddenPanel.Layout.Keys[winIndex].Value=="Win","Win replaces CapsLock below Shift");
            hiddenPanel.ResetSymbolPanel();
            A(hiddenPanel.Layout.Keys[hiddenPanel.Right.Index].Board==Board.Consonants&&hiddenPanel.SymbolPage==0,"Hiding resets the symbol and command panels");
            A(NativeKeyFlags(0x5b,0)==1&&NativeKeyFlags(0x5b,2)==3,"Left Windows key uses extended down and up");
            A(!MainForm.VrchatInputExpired(59,59) && MainForm.VrchatInputExpired(60,60)
              && MainForm.VrchatInputExpired(600,1),"VRChat fallback uses both idle and maximum session limits");
            A(ChatboxWatch.MatchOn==.86,"Chat opening threshold is restored to .86");
            int baseline=0;
            for(int i=0;i<12;i++)A(!ChatboxWatch.ArmOpening(.84,ref baseline),"Persistent startup match cannot arm automatic opening");
            A(!ChatboxWatch.ArmOpening(.20,ref baseline)&&!ChatboxWatch.ArmOpening(.20,ref baseline)
              &&ChatboxWatch.ArmOpening(.20,ref baseline)&&ChatboxWatch.ArmOpening(.84,ref baseline),
              "Confirmed closed baseline arms subsequent opening");
            int misses=0;
            A(ChatboxWatch.KeepOpenAfterSample(true, false, ref misses)
              && ChatboxWatch.KeepOpenAfterSample(true, false, ref misses)
              && !ChatboxWatch.KeepOpenAfterSample(true, false, ref misses),
              "Three consecutive valid misses close an open chatbox");
            misses=2;
            A(ChatboxWatch.KeepOpenAfterSample(true, true, ref misses)&&misses==0,
              "A matching frame resets pending chatbox closure");
            A(MainForm.ResolveSendTarget("Windows", "Vrchat")=="Vrchat" &&
              MainForm.ResolveSendTarget("Vrchat", "Windows")=="Windows" &&
              MainForm.ResolveSendTarget("Vrchat", null)=="Vrchat",
              "Automatic routes override both manual choices and clearing restores the manual route");
            bool emptyAccepted=true;try{SteamVr.CheckActionState(EVRInputError.NoActiveActionSet,0);}catch(InvalidOperationException){emptyAccepted=false;}
            A(emptyAccepted,"Intentional empty action set does not disconnect SteamVR when tracking/dashboard pauses input");
            bool realError=false;try{SteamVr.CheckActionState(EVRInputError.NoActiveActionSet,1);}catch(InvalidOperationException){realError=true;}
            A(realError,"NoActiveActionSet remains an error when visibility/typing action sets were requested");
            StartupRetry retry=new StartupRetry(30,2);
            A(!retry.Due(0),"SteamVR startup retry is initially idle");
            retry.Failed(0);
            A(!retry.Due(1.99)&&retry.Due(2),"SteamVR startup retry waits two seconds after a failed initial connection");
            retry.Failed(2);
            A(retry.Due(4)&&!retry.Due(4.01),"SteamVR startup retry is consumed once per scheduled attempt");
            retry.Failed(28);A(retry.Due(30),"SteamVR startup retry allows the final scheduled attempt at its deadline");
            retry.Failed(30);A(!retry.Scheduled,"SteamVR startup retry stops at the startup deadline");
            retry.Connected();A(!retry.Scheduled,"Successful SteamVR connection clears pending startup retry");
            Keyboard doubleShift=new Keyboard();Arm(doubleShift);
            Step(doubleShift,H(click:true),N);Step(doubleShift,N,N);Step(doubleShift,H(click:true),N);Step(doubleShift,N,N);
            A(doubleShift.CapsLock&&!doubleShift.ShiftActive,"Double-tap L3 toggles Caps Lock without leaving one-shot Shift");
            doubleShift.Apply("k");doubleShift.Apply("a");A(doubleShift.Text=="KA","Caps Lock persists across multiple inputs");
            Step(doubleShift,H(click:true),N);Step(doubleShift,N,N);
            A(!doubleShift.CapsLock&&!doubleShift.ShiftActive,"Single-tap Shift disables Caps Lock without one-shot Shift");
            Keyboard rightDouble=new Keyboard();Arm(rightDouble);Step(rightDouble,N,H(click:true));Step(rightDouble,N,N);Step(rightDouble,N,H(click:true));Step(rightDouble,N,N);
            A(rightDouble.CapsLock&&!rightDouble.ShiftActive,"Double-tap R3 enables Caps Lock");
            Step(rightDouble,N,H(click:true));Step(rightDouble,N,N);A(!rightDouble.CapsLock&&!rightDouble.ShiftActive,"Single R3 tap disables Caps Lock");
            Keyboard screenDouble=new Keyboard();screenDouble.Apply("Shift");screenDouble.Apply("Shift");
            A(screenDouble.CapsLock&&!screenDouble.ShiftActive,"On-screen double Shift enables Caps Lock");
            screenDouble.Apply("Shift");A(!screenDouble.CapsLock&&!screenDouble.ShiftActive,"Single on-screen Shift disables Caps Lock");
            Keyboard spacedShift=new Keyboard();Arm(spacedShift);Step(spacedShift,H(click:true),N);Step(spacedShift,N,N);spacedShift.Update(N,N,time+=.351);Step(spacedShift,H(click:true),N);Step(spacedShift,N,N);
            A(!spacedShift.CapsLock,"Separated Shift taps do not activate Caps Lock");
            Keyboard differentShift=new Keyboard();Arm(differentShift);Step(differentShift,H(click:true),N);Step(differentShift,N,N);Step(differentShift,N,H(click:true));Step(differentShift,N,N);
            A(!differentShift.CapsLock,"L3 then R3 do not count as double tap of one Shift control");
            Keyboard typedBetween=new Keyboard();Arm(typedBetween);Step(typedBetween,H(click:true),N);Step(typedBetween,N,N);typedBetween.Apply("k");Step(typedBetween,H(click:true),N);Step(typedBetween,N,N);
            A(!typedBetween.CapsLock&&typedBetween.Text=="K"&&typedBetween.ShiftActive,"Typing between Shift taps cancels double-tap candidate");
            Keyboard pausedShift=new Keyboard();Arm(pausedShift);Step(pausedShift,H(click:true),N);Step(pausedShift,N,N);pausedShift.Suspend();Arm(pausedShift);Step(pausedShift,H(click:true),N);Step(pausedShift,N,N);
            A(!pausedShift.CapsLock&&pausedShift.ShiftActive,"Hide/capture suspension cancels pending Shift double tap");
            Keyboard heldBetween=new Keyboard();Arm(heldBetween);Step(heldBetween,H(click:true),N);Step(heldBetween,N,N);heldBetween.Update(H(click:true),N,time+=.001);heldBetween.Update(H(click:true),N,time+=.301);heldBetween.Update(N,N,time+=.001);heldBetween.Update(H(click:true),N,time+=.001);heldBetween.Update(N,N,time+=.001);
            A(!heldBetween.CapsLock,"A long hold between two short taps cancels the earlier tap");
            Keyboard hideShift=new Keyboard();Arm(hideShift);Step(hideShift,H(click:true),N);Step(hideShift,N,N);Step(hideShift,H(click:true),H(click:true));
            A(hideShift.TakeHideRequest()&&!hideShift.CapsLock,"Both-click visibility chord has priority over Caps Lock");
            A(NativeKeyFlags(0x25,0)==1&&NativeKeyFlags(0x25,2)==3,"Left arrow uses extended key down and up for IME composition caret");
            A(NativeKeyFlags(0x27,0)==1&&NativeKeyFlags(0x27,2)==3,"Right arrow uses extended key down and up");
            A(NativeKeyFlags(0x41,0)==0&&NativeKeyFlags(0,4)==4,"Ordinary and Unicode input keep their original flags");
            Dictionary<string,object> portableManifest=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app.vrmanifest")));
            Dictionary<string,object> portableApp=(Dictionary<string,object>)((System.Collections.IList)portableManifest["applications"])[0];
            A(!Path.IsPathRooted(Convert.ToString(portableApp["binary_path_windows"])),"Distributed manifest is independent of build-PC absolute paths");
            string portableRoot=Path.Combine(root,"artifacts","portable path 日本語 "+Guid.NewGuid().ToString("N"));
            string portableSource=Path.Combine(portableRoot,"first"),portableMoved=Path.Combine(portableRoot,"moved"),manifestCache=Path.Combine(portableRoot,"user data","app.vrmanifest");
            foreach(string directory in new[]{portableSource,portableMoved}){Directory.CreateDirectory(Path.Combine(directory,"input"));File.WriteAllText(Path.Combine(directory,BuildInfo.Binary),"");File.WriteAllText(Path.Combine(directory,"input","actions.json"),"{}");}
            AppManifest.WriteFor(portableSource,manifestCache);AppManifest.WriteFor(portableMoved,manifestCache);
            var movedManifest=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(manifestCache));
            var movedApp=(Dictionary<string,object>)((System.Collections.IList)movedManifest["applications"])[0];
            A(Convert.ToString(movedApp["binary_path_windows"])==Path.Combine(portableMoved,BuildInfo.Binary),"Runtime manifest follows moved executable with spaces and Japanese path");
            A(Convert.ToString(movedApp["action_manifest_path"])==Path.Combine(portableMoved,"input","actions.json")&&Convert.ToString(movedApp["arguments"])=="--start-hidden","Moved startup uses matching action assets and hidden arguments");
            A(!File.Exists(Path.Combine(portableMoved,"app.vrmanifest")),"Runtime manifest is written to user data rather than install folder");
            Keyboard cachedState=new Keyboard();AssertRender(cachedState,"normal",false);
            cachedState.Right.Index=cachedState.Layout.Find("n");cachedState.Right.Column=0;AssertRender(cachedState,"moved cursor",false);
            cachedState.Apply("Ctrl");AssertRender(cachedState,"modifier",false);
            cachedState.Apply("Symbols");AssertRender(cachedState,"symbols",false);cachedState.Apply("Next");AssertRender(cachedState,"symbol page",false);
            cachedState.Right.Switch(cachedState.Layout,Board.Commands);AssertRender(cachedState,"commands",false);
            cachedState=new Keyboard();cachedState.Left.Switch(cachedState.Layout,Board.Numpad);AssertRender(cachedState,"numpad",false);
            cachedState=new Keyboard();cachedState.Text="test";AssertRender(cachedState,"desktop",true);
            VisualStyle.Theme=KeyboardTheme.Light;AssertRender(cachedState,"light",true);VisualStyle.Theme=KeyboardTheme.Dark;AssertRender(cachedState,"dark",true);
            cachedState=new Keyboard();Arm(cachedState);Step(cachedState,N,H(grip:true));Step(cachedState,N,H(1,0,grip:true));AssertRender(cachedState,"active flick",false);
            cachedState=new Keyboard();using(Bitmap modified=Renderer.Draw(cachedState,null,true))modified.SetPixel(40,40,Color.Magenta);AssertRender(cachedState,"returned frame does not mutate cached grid",false);
            Keyboard stableNav=new Keyboard();Arm(stableNav);stableNav.Right.Index=stableNav.Layout.Find("t");stableNav.Right.Column=0;
            Step(stableNav,N,H(-.68377f,.72964f));int stableIndex=stableNav.Right.Index;
            Step(stableNav,N,H(-.76864f,.63964f));A(stableNav.Right.Index==stableIndex,"Physical diagonal wobble does not cause second sideways jump before neutral");
            stableNav=new Keyboard();Arm(stableNav);stableNav.Right.Index=stableNav.Layout.Find("n");stableNav.Right.Column=0;
            Step(stableNav,N,H(0,-1,select:true));Step(stableNav,N,H(0,-1));stableNav.Update(N,H(0,-1),time+=.350);
            A(Current(stableNav,false)=="k","Held navigation resumes after operation-key input without requiring neutral");
            stableNav=new Keyboard();stableNav.Right.Index=stableNav.Layout.At(Board.SideRight,3,0);stableNav.Right.Column=3;int operationIndex=stableNav.Right.Index;
            stableNav.Apply("Ctrl");A(stableNav.Right.Index==operationIndex,"Side Ctrl does not move opposite cursor off Enter");
            stableNav.Apply("Shift");A(stableNav.Right.Index==operationIndex,"Side Shift does not move opposite cursor off Enter");
            A(Layout.Flick("y",Direction.Left)=="()"&&Layout.Flick("y",Direction.Right)==null,"Meltype GODAN Y has pair without extra semicolon");
            A(Layout.Flick("w",Direction.Left)=="「」"&&Layout.Flick("w",Direction.Right)==null,"Meltype GODAN W has pair without extra backslash");
            Keyboard tapModifier=new Keyboard();Arm(tapModifier);HandInput ctrlButton=H();ctrlButton.Button2=true;Step(tapModifier,N,ctrlButton);Step(tapModifier,N,N);
            A(tapModifier.CtrlActive&&Current(tapModifier,false)=="k","Right B tap latches Ctrl without opening commands");
            tapModifier.Apply("a");A(tapModifier.AllSelected&&!tapModifier.CtrlActive,"Tapped Ctrl is consumed by one input");
            foreach(bool rightHand in new[]{false,true})
            {
                Keyboard mod=new Keyboard();Arm(mod);
                Step(mod,rightHand?N:H(click:true),rightHand?H(click:true):N);Step(mod,N,N);
                A(mod.ShiftActive,"Short Shift press arms one input "+rightHand);
                mod.Apply("a");mod.Apply("a");A(mod.Text=="Aa"&&!mod.ShiftActive,"Short Shift consumed once "+rightHand);
                mod=new Keyboard();Arm(mod);Step(mod,rightHand?N:H(click:true),rightHand?H(click:true):N);
                mod.Update(rightHand?N:H(click:true),rightHand?H(click:true):N,time+=.350);mod.Apply("a");mod.Apply("a");Step(mod,N,N);mod.Apply("a");
                A(mod.Text=="AAa"&&!mod.ShiftActive,"Held Shift repeats and clears on release "+rightHand);
                mod=new Keyboard();Arm(mod);Step(mod,rightHand?N:H(click:true),rightHand?H(click:true):N);mod.Update(rightHand?N:H(click:true),rightHand?H(click:true):N,time+=.350);Step(mod,N,N);
                A(!mod.ShiftActive,"Unused long Shift press does not latch "+rightHand);
            }
            tapModifier=new Keyboard();Arm(tapModifier);Step(tapModifier,N,ctrlButton);tapModifier.Update(N,ctrlButton,time+=.350);
            List<Emission> heldEmissions=new List<Emission>();tapModifier.ExternalOutput=delegate(Emission e){heldEmissions.Add(e);return true;};tapModifier.Apply("a");tapModifier.Apply("c");Step(tapModifier,N,N);tapModifier.Apply("k");
            A(heldEmissions.Count==3&&heldEmissions[0].Ctrl&&heldEmissions[1].Ctrl&&!heldEmissions[2].Ctrl,"Held B applies Ctrl across inputs only until release");
            tapModifier=new Keyboard();Step(tapModifier,N,ctrlButton);A(!tapModifier.CtrlActive,"Startup held B does not enable Ctrl");
            foreach(string pair in new[]{"()","「」"})
            {
                Keyboard paired=new Keyboard();Flick(paired,pair=="()"?"y":"w",-1,0);
                A(paired.Text==pair&&paired.Caret==1,"Flick inserts whole pair with inner caret "+pair);
                paired.Apply("a");A(paired.Text==pair[0]+"a"+pair[1],"Next input goes inside bracket pair "+pair);
                paired=new Keyboard();paired.Text=new string('a',239);paired.Apply(pair);A(paired.Text.Length==239,"Bracket pair is never partially inserted at text limit "+pair);
            }
            Keyboard gentle=new Keyboard();Arm(gentle);Step(gentle,N,H(.38f,0,grip:true));Step(gentle,N,H(grip:true));A(gentle.Text=="g","Short .38 flick accepted on simultaneous grip");
            gentle=new Keyboard();Arm(gentle);Step(gentle,N,H(.38f,0));A(Current(gentle,false)=="k","Lower flick threshold does not alter navigation threshold");
            gentle=new Keyboard();Step(gentle,N,H(.8f,0,grip:true));Step(gentle,N,H(grip:true));A(gentle.Text=="","Startup deflected grip still requires neutral");
            foreach(string plannedSymbol in new[]{"…","‥","「","」","「」","『","』","（","）","．"})
                A(ForegroundSession.CompositionSequence(plannedSymbol,true)!=null&&ForegroundSession.CompositionSequence(plannedSymbol,false)==null,"IME-native punctuation plan only while open "+plannedSymbol);
            A(ForegroundSession.CompositionSequence("…",true)=="z."&&ForegroundSession.CompositionSequence("「」",true)=="[]","Meltype ellipsis and bracket-pair native sequences");
            foreach(string comma in new[]{"、","，",","}) A(ForegroundSession.WindowsValue(comma)==",","Physical comma regardless of IME "+comma);
            Keyboard accessibleCase=new Keyboard();Arm(accessibleCase);accessibleCase.Right.Index=accessibleCase.Layout.Find("n");accessibleCase.Right.Column=0;
            Step(accessibleCase,N,H(0,-1));A(Current(accessibleCase,false)=="Esc","Replacement Escape key is reachable below N");
            string normalEscape=null;accessibleCase.ExternalOutput=delegate(Emission e){normalEscape=e.Value;return true;};Step(accessibleCase,N,N);Step(accessibleCase,N,H(select:true));
            A(normalEscape=="Esc"&&!accessibleCase.CapsLock,"Replacement grid key emits Escape rather than changing case");
            accessibleCase=new Keyboard();Arm(accessibleCase);accessibleCase.Right.Index=accessibleCase.Layout.At(Board.Consonants,4,0);accessibleCase.Right.Column=0;Step(accessibleCase,N,H(grip:true));Step(accessibleCase,N,H(1,0,grip:true));
            A(Current(accessibleCase,false)=="w","Escape key does not trap movement in a nonexistent flick mode");
            Layout wrapping=new Layout();int wrapColumn=0;
            int wrapped=wrapping.Move(wrapping.Find("a"),Direction.Up,ref wrapColumn);
            A(wrapping.Keys[wrapped].Value=="o","Top vowel wraps to bottom vowel");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.Find("o"),Direction.Down,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="a","Bottom vowel wraps to top vowel");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.At(Board.SideLeft,0,0),Direction.Left,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="a","Left operation edge wraps to vowel");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.Find("k"),Direction.Left,ref wrapColumn);A(wrapping.Keys[wrapped].Board==Board.SideRight&&wrapping.Keys[wrapped].Value=="Backspace","Left consonant edge wraps to right operation");
            wrapped=wrapping.Move(wrapped,Direction.Right,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="k","Right operation edge wraps to first consonant");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.At(Board.SideRight,0,0),Direction.Up,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="Enter"&&wrapColumn==4,"Top right operation wraps to lower Enter half");
            wrapped=wrapping.Move(wrapped,Direction.Up,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="Space","Vertical move skips duplicate half of tall Enter");
            wrapColumn=3;wrapped=wrapping.Move(wrapping.At(Board.SideRight,3,0),Direction.Down,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="Backspace","Bottom tall Enter wraps immediately without a dead step");
            wrapColumn=2;wrapped=wrapping.Move(wrapping.Find("9"),Direction.Right,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="7","Numpad right edge wraps left");
            wrapColumn=1;wrapped=wrapping.Move(wrapping.Find("8"),Direction.Up,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="0"&&wrapColumn==1,"Numpad top wraps to wide zero preserving middle column");
            wrapped=wrapping.Move(wrapped,Direction.Down,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="8","Wide zero wraps back to the same top column");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.Find("symbol0"),Direction.Left,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="symbol2","Symbols row wraps horizontally");
            wrapColumn=0;wrapped=wrapping.Move(wrapping.Find("Shift"),Direction.Left,ref wrapColumn);A(wrapping.Keys[wrapped].Value=="Alt","Commands row wraps horizontally");
            Keyboard escape=new Keyboard();string escaped=null;escape.ExternalOutput=delegate(Emission e){escaped=e.Value;return true;};
            escape.Right.Switch(escape.Layout,Board.Commands);escape.Apply(escape.Layout.Keys[escape.Layout.At(Board.Commands,1,2)].Value);A(escaped=="Esc","B Commands panel includes an emitting Escape key");
            escape=new Keyboard();Arm(escape);Step(escape,H(grip:true),N);Step(escape,H(grip:true),N);escape.Right.Index=escape.Layout.Find("h");escape.Right.Column=1;
            Step(escape,H(grip:true),H(1,0));A(Current(escape,false)=="Backspace"&&Renderer.Visible(escape,escape.Layout.Keys[escape.Right.Index]),"Numpad retains access to right side operations");
            Keyboard symbolsToggle=new Keyboard();symbolsToggle.Apply("Symbols");symbolsToggle.Apply("Symbols");
            A(symbolsToggle.Layout.Keys[symbolsToggle.Right.Index].Board==Board.Consonants,"Symbols key toggles back to letters");
            Keyboard panelLeft=new Keyboard();panelLeft.Apply("Symbols");
            int fixedLeft=panelLeft.Left.Index,fixedColumn=panelLeft.Left.Column;
            for(int page=0;page<7;page++)
            {
                if(page==6)panelLeft.Apply("Symbols");
                A(panelLeft.Left.Index==fixedLeft&&panelLeft.Left.Column==fixedColumn,"Symbol page preserves left selection "+page);
                for(int i=0;i<panelLeft.Layout.Keys.Count;i++)
                {
                    Key key=panelLeft.Layout.Keys[i];if(key.Board!=Board.Vowels&&key.Board!=Board.SideLeft)continue;
                    RectangleF box=Renderer.Bounds(panelLeft,key);
                    int hit=Renderer.HitTest(panelLeft,box.X+box.Width/2,box.Y+box.Height/2);
                    A(hit==i,"Symbol/Commands page left hitbox stays on "+key.Value+" page="+page);
                }
                if(page<4)panelLeft.Apply("Next");
                else if(page==4)Step(panelLeft,N,H(grip:true));
            }
            InputTrace trace=new InputTrace(3);for(int i=0;i<5;i++)trace.Record(i,i/10f,i/20f,i);
            InputTrace.Sample[] traced=trace.Snapshot();A(traced.Length==3&&traced[0].Time==2&&traced[2].Time==4,"Input trace ring retains latest samples chronologically");
            trace.Clear();A(trace.Count==0,"A hidden/show boundary clears diagnostic samples");
            Keyboard rapid=new Keyboard();Arm(rapid);TriggerLatch pressureLatch=new TriggerLatch();pressureLatch.Update(0);
            for(int i=0;i<20;i++)foreach(float pressure in new[]{.8f,.65f})
            {
                Step(rapid,N,H(select:pressureLatch.Update(pressure)));
            }
            A(rapid.Text.Length==20,"Twenty shallow trigger repetitions produce twenty keys (actual="+rapid.Text.Length+")");
            rapid=new Keyboard();Arm(rapid);Step(rapid,N,H(select:true,click:true));
            A(rapid.Text=="K","R3 holds Shift during trigger input");
            rapid=new Keyboard();Step(rapid,H(click:true),H(click:true));Step(rapid,H(click:true),H(click:true));Step(rapid,H(select:true,click:true),H(select:true,click:true));
            A(rapid.Text==""&&!rapid.HideRequested,"Startup-held visibility chord blocks typing until released");
            pressureLatch=new TriggerLatch();A(!pressureLatch.Update(.9f),"Startup-held trigger is blocked");
            pressureLatch.Update(0);A(pressureLatch.Update(.5f),"First trigger press starts at .45");
            A(pressureLatch.Update(.48f)&&pressureLatch.Update(.51f),"Small pressure jitter does not release a key");
            A(!pressureLatch.Update(.35f)&&pressureLatch.Update(.50f),"Shallow release and repress rearm without full return");
            pressureLatch.Reset();A(!pressureLatch.Update(.8f),"Hidden/grab/capture reset requires neutral");
            pressureLatch.Update(0);A(pressureLatch.Update(.8f),"Release after reset rearms trigger");
            rapid=new Keyboard();rapid.Text="abc";Arm(rapid);Step(rapid,H(-1,0),N);Step(rapid,N,N);Step(rapid,H(select:true),N);
            A(rapid.CtrlActive,"Permanent Ctrl key arms next chord");Step(rapid,N,N);Step(rapid,H(1,0),N);Step(rapid,N,N);Step(rapid,H(select:true),N);
            A(rapid.AllSelected&&!rapid.CtrlActive,"Reachable Ctrl then A performs select-all and releases Ctrl");
            A(!pressureLatch.Update(.8f,false)&&!pressureLatch.Update(.8f),"Unavailable input cannot leak a held trigger");
            ushort symbolKey;bool symbolShift;
            A(ForegroundSession.TryImeSymbol('!',ForegroundSession.CurrentLayout(),out symbolKey,out symbolShift)&&symbolKey!=0&&symbolShift,"Exclamation maps to native shifted key for IME");
            A(ForegroundSession.TryImeSymbol('?',ForegroundSession.CurrentLayout(),out symbolKey,out symbolShift)&&symbolKey!=0&&symbolShift,"Question maps to native shifted key for IME");
            Keyboard feedback=new Keyboard();Arm(feedback);Step(feedback,N,H(select:true));
            A(feedback.RightPulse&&!feedback.LeftPulse,"Typing pulses the input hand");
            Step(feedback,N,N);Step(feedback,H(0,-1),N);A(!feedback.LeftPulse&&!feedback.RightPulse,"Cursor movement produces no vibration");
            Keyboard frozen=feedback.RenderSnapshot();string frozenText=frozen.Text;int frozenIndex=frozen.Left.Index;
            feedback.Text="different";feedback.Left.Index=feedback.Layout.Find("o");feedback.Preferences.Comma=",";
            A(frozen.Text==frozenText&&frozen.Left.Index==frozenIndex&&frozen.Preferences.Comma=="，","Render snapshot is isolated from subsequent input and preference changes");
            feedback=new Keyboard();feedback.Text="abc";Arm(feedback);feedback.Right.Index=feedback.Layout.Find("Backspace");
            Step(feedback,H(select:true),H(select:true));A(feedback.Text=="ab"&&!feedback.LeftPulse&&feedback.RightPulse,"Suppressed simultaneous letter has no false input vibration");
            feedback=new Keyboard();feedback.ExternalOutput=delegate(Emission e){return false;};Arm(feedback);Step(feedback,N,H(select:true));
            A(!feedback.LeftPulse&&!feedback.RightPulse,"Rejected external output produces no input vibration");
            UsabilityTests();
            OverlayControlTests();
            BindingContractTests(root);
            Keyboard k=new Keyboard();
            A(Current(k,true)=="a"&&Current(k,false)=="k","GODAN A/K starts");
            HashSet<char> letters=new HashSet<char>();
            foreach(Key key in k.Layout.Keys)if((key.Board==Board.Vowels||key.Board==Board.Consonants)&&key.Value.Length==1)letters.Add(key.Value[0]);
            string[] keys=
            {
                "k","h","s","m","t","y","n","r","w"
            }
            ;
            Direction[] dirs=
            {
                Direction.Up,Direction.Left,Direction.Right,Direction.Down
            }
            ;
            string[,] expected=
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
            for(int i=0;i<9;i++)for(int j=0;j<4;j++)
            {
                string value=Layout.Flick(keys[i],dirs[j]);
                A(value==expected[i,j],keys[i]+" "+dirs[j]+" mapping");
                if(value!=null&&value.Length==1&&Char.IsLetter(value[0]))letters.Add(value[0]);
                Keyboard f=new Keyboard();
                float x=dirs[j]==Direction.Left?-1:dirs[j]==Direction.Right?1:0,y=dirs[j]==Direction.Up?1:dirs[j]==Direction.Down?-1:0;
                Flick(f,keys[i],x,y);
                A(f.Text==(value==null?"":f.Resolve(value)),keys[i]+" "+dirs[j]+" full gesture");
                A(f.RightPulse==(value!=null),keys[i]+" "+dirs[j]+" commit feedback");
                Step(f,N,H(grip:true));
                A(f.Text==(value==null?"":f.Resolve(value)),keys[i]+" "+dirs[j]+" no duplicate neutral commit");
            }
            A(letters.Count==26,"All 26 letters reachable");
            A(Layout.Symbols.Length==32&&new HashSet<char>(Layout.Symbols).Count==32,"32 unique US symbols");
            foreach(string v in keys)A(Layout.Flick(v,Direction.Down)==(v=="r"?"、":null),"No numeric down flick "+v);
            Arm(k);
            Step(k,H(1,0),N);
            A(Current(k,true)=="Ctrl"&&!k.LeftPulse,"Vowel right edge wraps to left side");
            Step(k,N,N);Step(k,H(1,0),N);Step(k,N,N);
            Step(k,H(0,-.54f),N);
            A(Current(k,true)=="a","Deadzone .54");
            Step(k,H(0,-1),N);
            A(Current(k,true)=="i"&&!k.LeftPulse,"Immediate downward vowel step without movement vibration");
            k.Update(H(0,-1),N,time+=.31);
            A(Current(k,true)=="i","Repeat delay");
            k.Update(H(0,-1),N,time+=.02);
            A(Current(k,true)=="u","Repeat after 320ms");
            k.Update(H(0,-1),N,time+=10);
            A(Current(k,true)=="e","No catchup burst");
            Arm(k);
            k.Right.Index=k.Layout.Find("n");
            k.Right.Column=0;
            Step(k,N,H(0,-1));
            A(Current(k,false)=="Esc"&&!k.RightPulse,"N moves to replacement Escape key");
            int c=0,z=k.Layout.Move(k.Layout.Find("1"),Direction.Down,ref c);
            A(k.Layout.Keys[z].Value=="0"&&c==0,"One to zero retains left column");
            z=k.Layout.Move(z,Direction.Up,ref c);
            A(k.Layout.Keys[z].Value=="1","Zero returns to one");
            c=1;
            z=k.Layout.Move(k.Layout.Find("2"),Direction.Down,ref c);
            z=k.Layout.Move(z,Direction.Up,ref c);
            A(k.Layout.Keys[z].Value=="2","Zero returns to two");
            z=k.Layout.Move(k.Layout.Find("0"),Direction.Right,ref c);
            A(k.Layout.Keys[z].Value==".","Wide zero skips duplicate cell on right");
            z=k.Layout.Move(z,Direction.Left,ref c);
            A(k.Layout.Keys[z].Value=="0"&&c==1,"Decimal to zero remembers central column");
            k=new Keyboard();
            Step(k,H(select:true),H(select:true));
            A(k.Text=="","Startup held triggers ignored");
            Arm(k);
            Step(k,H(select:true),H(select:true));
            A(k.Text=="ka","Same frame consonant before vowel");
            Step(k,H(select:true),H(select:true));
            A(k.Text=="ka","No trigger repeat");
            Arm(k);
            Step(k,H(grip:true,select:true),N);
            A(k.Text=="ka"&&Current(k,true)=="5","Mode boundary discards trigger");
            Step(k,H(grip:true),N);
            Step(k,H(grip:true,select:true),N);
            A(k.Text=="ka5","Numpad trigger types");
            Step(k,N,N);
            A(Current(k,true)=="a","Release restores vowel cursor");
            Step(k,H(grip:true),N);
            A(Current(k,true)=="5","Numpad selection retained");
            k=new Keyboard();
            Arm(k);
            Step(k,N,H(0,1,grip:true));
            Step(k,N,H(grip:true));
            A(k.Text=="q","Ready cursor accepts simultaneous grip and deflection"); k=new Keyboard();Arm(k);Step(k,N,H(grip:true));Step(k,N,H(grip:true));
            Step(k,N,H(1,0,grip:true));
            Step(k,N,H(1,0));
            Step(k,N,N);
            A(k.Text=="","Early grip release cancels");
            Step(k,N,H(grip:true));
            Step(k,N,H(grip:true));
            Step(k,N,H(0,1,grip:true,select:true));
            Step(k,N,H(grip:true,select:true));
            Step(k,N,H(grip:true,select:true));
            A(k.Text=="q","Candidate trigger ignored without deferred base input");
            Step(k,H(select:true),H(grip:true));
            A(k.Text=="qa","Left trigger continues during right flick");
            Step(k,H(grip:true),H(grip:true));
            Step(k,H(grip:true),H(1,0,grip:true));
            Step(k,H(grip:true,select:true),H(grip:true));
            A(k.Text=="qag5","Both grips independent and commit ordered");
            k=new Keyboard();
            Arm(k);
            Step(k,N,H(grip:true));
            Step(k,N,H(0,1,grip:true));
            k.Suspend();
            Step(k,N,H(grip:true));
            A(k.Text=="","Suspend cancels pending flick");
            Step(k,new HandInput(),N);
            A(!k.Right.FlickMode,"Unavailable input cancels flick state");
            k=new Keyboard();
            Arm(k);
            Step(k,H(select:true,click:true),H(select:true,click:true));
            A(k.HideRequested&&k.Text=="","Both click hide before typing");
            A(k.TakeHideRequest()&&!k.TakeHideRequest(),"Hide request consumed once");
            k=new Keyboard();
            Step(k,H(click:true),H(click:true));
            A(!k.HideRequested,"Startup held clicks do not hide");
            Arm(k);
            Step(k,H(click:true),N);
            k.Update(H(click:true),N,time+=3);
            A(!k.HideRequested&&Current(k,true)=="a","Single click neither resets nor hides");
            k=new Keyboard();
            Arm(k);
            HandInput face=H(select:true);
            face.Button2=true;
            Step(k,H(select:true),face);
            A(k.CtrlActive||k.LastShortcut.StartsWith("Ctrl+"),"Right B applies Ctrl to simultaneous trigger inputs"); k=new Keyboard();k.Right.Switch(k.Layout,Board.Commands);
            k.Apply("Shift");
            A(k.ShiftActive&&k.Layout.Keys[k.Right.Index].Board==Board.Commands,"One-shot Shift keeps the command panel open");
            k.Apply("a");
            k.Apply("a");
            A(k.Text=="Aa"&&!k.ShiftActive,"Shift consumed once");
            k.Apply("CapsLock");
            k.Apply("a");
            k.Apply("Shift");
            k.Apply("a");
            k.Apply("1");
            A(k.Text=="AaAa1","Caps XOR Shift, numbers unchanged");
            k=new Keyboard();
            k.Apply("Symbols");
            for(int page=0;page<4;page++)
            {
                for(int i=0;i<8;i++)k.Apply("symbol"+i);
                k.Apply("Next");
            }
            A(k.Text==Layout.Symbols&&k.SymbolPage==4,"All symbol pages emit explicit symbols");
            k.Text="abc";
            string clip="";
            k.CopyText=delegate(string v)
            {
                clip=v;
            }
            ;
            k.PasteText=delegate
            {
                return clip;
            }
            ;
            k.Apply("Ctrl");
            k.Apply("a");
            k.Apply("Ctrl");
            k.Apply("c");
            A(clip=="abc"&&k.AllSelected,"Local Ctrl A/C");
            k.Apply("Ctrl");
            k.Apply("x");
            A(k.Text==""&&clip=="abc","Local Ctrl X");
            k.Apply("Ctrl");
            k.Apply("v");
            A(k.Text=="abc","Local Ctrl V");
            k.Apply("Enter");
            k.Apply("Tab");
            k.Apply("Space");
            A(k.Text=="abc\n\t ","Enter Tab Space retained");
            k.Apply("Backspace");
            A(k.Text=="abc\n\t","Backspace retained");
            k.Text=new string('x',240);
            k.Apply("a");
            A(k.Text.Length==240,"Local buffer bounded");
            List<string> emitted=new List<string>();
            k.ExternalOutput=delegate(Emission e)
            {
                emitted.Add(e.Value);
                return true;
            }
            ;
            k.Apply("Ctrl");
            k.Apply("a");
            A(emitted.Count==1&&emitted[0]=="a"&&!k.AllSelected&&k.Text.Length==240,"External output excludes local editing");
            A(Cursor.Axis(.7f,.75f,Direction.Right)==Direction.Right,"Diagonal axis hysteresis");
            A(Cursor.Axis(.8f,.65f,Direction.None,true)==Direction.Up &&
              Cursor.Axis(.8f,-.65f,Direction.None,true)==Direction.Down &&
              Cursor.Axis(.8f,.3f,Direction.None,true)==Direction.Right &&
              Cursor.Axis(.8f,.65f,Direction.None)==Direction.Right,
              "Only left-stick navigation favors vertical diagonals");
            A(Cursor.Axis(0,.8f,Direction.Right)==Direction.Up,"Dominant axis switches");
            A(Cursor.Axis(0,.4f,Direction.Up)==Direction.Up,"Intermediate zone preserves direction");
            int modifierPolls=0;
            A(ForegroundSession.ModifiersClear(delegate(int key){return key==0x10&&modifierPolls<3;},new ushort[]{0x10},delegate{modifierPolls++;}),"Own queued Shift release is awaited before next batch");
            A(modifierPolls==3,"Wait ends as soon as own Shift is released");
            modifierPolls=0;
            A(!ForegroundSession.ModifiersClear(delegate(int key){return key==0x10;},new ushort[]{0x10},delegate{modifierPolls++;})&&modifierPolls<=30,"Sustained physical Shift still blocks within bounded wait");
            modifierPolls=0;
            A(!ForegroundSession.ModifiersClear(delegate(int key){return key==0x11;},new ushort[0],delegate{modifierPolls++;})&&modifierPolls==0,"Unowned physical Ctrl blocks immediately");
            using(Bitmap image=Renderer.Draw(k,"Core renderer test",true))A(image.Width==1184&&image.Height==494,"Persistent VR surface includes one transparent extension column");
            Keyboard edit=new Keyboard();
            edit.Text="abc";
            edit.Apply("Left");
            edit.Apply("x");
            A(edit.Text=="abxc"&&edit.Caret==3,"Arrow moves insertion caret");
            edit.Apply("Backspace");
            A(edit.Text=="abc"&&edit.Caret==2,"Delete before caret");
            edit.Apply("Undo");
            A(edit.Text=="abxc"&&edit.Caret==3,"Undo restores text and caret");
            edit.Apply("Ctrl");
            edit.Apply("z");
            A(edit.Text=="abc"&&edit.Caret==2,"Local Ctrl Z restores prior edit");
            Keyboard ui=new Keyboard();
            Keyboard expanded=new Keyboard();expanded.Left.Switch(expanded.Layout,Board.Numpad);
            foreach(Key key in expanded.Layout.Keys)if(key.Board==Board.Consonants||key.Board==Board.Symbols||key.Board==Board.SideRight)
                A(Renderer.Bounds(expanded,key)==Renderer.Bounds(ui,key),"Numpad keeps right-hand geometry fixed "+key.Value);
            foreach(Key key in expanded.Layout.Keys)if(key.Board==Board.Commands)
                A(Renderer.PanelBounds(expanded,key)==Renderer.PanelBounds(ui,key),"Numpad keeps command geometry fixed "+key.Value);
            A(Renderer.Bounds(expanded,expanded.Layout.Keys[expanded.Layout.Find("7")]).Left==-112,"Numpad extends one full column to the left");
            expanded.Apply("CapsLock");
            using(Bitmap lit=Renderer.Draw(expanded,null,true))
                A(lit.GetPixel(22,14).ToArgb()==(VisualStyle.Dark?VisualStyle.Popup:VisualStyle.Flick).ToArgb(),"Caps lights Shift on numpad");
            expanded.Apply("CapsLock");
            Keyboard stableRight=new Keyboard();Arm(stableRight);stableRight.Right.Index=stableRight.Layout.Find("Enter");stableRight.Right.Column=3;
            int rightBefore=stableRight.Right.Index;Step(stableRight,H(grip:true),N);
            A(stableRight.Right.Index==rightBefore,"Opening numpad preserves selected right operation");Step(stableRight,N,N);
            A(stableRight.Right.Index==rightBefore,"Closing numpad preserves selected right operation");
            using(Bitmap normal=Renderer.Draw(ui,null,true))using(Bitmap numbers=Renderer.Draw(expanded,null,true))
            {
                A(normal.Width==numbers.Width&&normal.Width==1184,"Numpad does not resize the persistent canvas");
                A(normal.GetPixel(16,100).A==0&&numbers.GetPixel(16,100).A==255,"Left extension is transparent until numpad opens");
                bool equal=true;for(int y=48;y<478&&equal;y++)for(int x=592;x<1168;x++)if(normal.GetPixel(x,y)!=numbers.GetPixel(x,y)){equal=false;break;}
                A(equal,"Right keycaps and cursor pixels remain identical across numpad transition");
            }
            Pose unchangedAnchor=Pose.Identity(1,2,3),surface=SteamVr.SurfacePose(unchangedAnchor);
            float oldWorldX=1+(.42f*(700-992f/2)/992),newWorldX=surface.M[3]+(.42f*((700+192)-1184f/2)/992);
            A(Math.Abs(oldWorldX-newWorldX)<.00001,"Canvas extension preserves original world key scale and position");
            A(Renderer.Bounds(expanded,expanded.Layout.Keys[expanded.Layout.Find("5")]).Width==192,"Large numpad full-width digit keys");
            A(Renderer.Bounds(expanded,expanded.Layout.Keys[expanded.Layout.Find("0")]).Width==384,"Large numpad double-width zero");
            foreach(Key key in expanded.Layout.Keys)if(Renderer.Visible(expanded,key)){
                RectangleF box=Renderer.Bounds(expanded,key);
                int hit=Renderer.HitTest(expanded,box.X+box.Width/2,box.Y+box.Height/2);
                A(hit>=0&&expanded.Layout.Keys[hit].Value==key.Value,"Large numpad geometry and right-hand hit test "+key.Value);
            }
            foreach(Key key in ui.Layout.Keys)if(Renderer.Visible(ui,key))
            {
                int hit=Renderer.HitTest(ui,key.Bounds.X+key.Bounds.Width/2,key.Bounds.Y+key.Bounds.Height/2);
                A(hit>=0&&ui.Layout.Keys[hit].Value==key.Value,"GODAN keycap hit test "+key.Value);
                float px=key.Bounds.X+key.Bounds.Width/2-64+Renderer.LeftExtension,py=key.Bounds.Y+key.Bounds.Height/2-192;
                int vrHit=Renderer.HitTestCanvas(ui,px,py,false),pcHit=Renderer.HitTestCanvas(ui,px,py+88,true);
                A(vrHit>=0&&pcHit>=0&&ui.Layout.Keys[vrHit].Value==key.Value&&ui.Layout.Keys[pcHit].Value==key.Value,"Cropped VR and desktop pointer coordinates agree "+key.Value);
            }
            ui.Click(ui.Layout.Find("Shift"));
            ui.Click(ui.Layout.Find("k"));
            A(ui.Text=="K","Mouse path shares one-shot modifiers");
            ui.Click(ui.Layout.Find("Symbols"));
            Key symbol=ui.Layout.Keys[ui.Layout.Find("symbol0")];
            A(ui.Layout.Keys[Renderer.HitTest(ui,symbol.Bounds.X+2,symbol.Bounds.Y+2)].Value=="symbol0","Symbols panel hit test overrides normal keycaps");
            Keyboard oscKeys=new Keyboard();oscKeys.OscMode=true;
            // The production commit callback clears the buffer after sending; mirror that here.
            string oscSent=null;oscKeys.CommitText=delegate(string value){oscSent=value;oscKeys.Text="";};
            oscKeys.Apply("k");oscKeys.Apply("a");oscKeys.Apply("Space");oscKeys.Apply("n");oscKeys.Apply("i");
            A(oscKeys.Text=="ka ni","VRChat mode buffers romaji with spaces");
            oscKeys.Apply("Enter");
            A(oscSent=="ka ni"&&oscKeys.Text=="","Enter commits the VRChat buffer and clears it");
            oscKeys.Apply("Enter");A(oscSent=="ka ni","Empty VRChat buffer Enter does not re-send");
            oscKeys.Apply("ImeToggle");A(oscKeys.Text=="","Half-width toggle is ignored in VRChat mode");
            oscKeys.Apply("()");A(oscKeys.Text=="()"&&oscKeys.Caret==1,"Pair brackets place caret inside VRChat buffer");
            Keyboard oscLimit=new Keyboard();oscLimit.OscMode=true;oscLimit.Text=new string('a',144);
            oscLimit.Apply("a");A(oscLimit.Text.Length==144,"VRChat buffer rejects overflow past 144 characters");
            Keyboard oscNormal=new Keyboard();oscNormal.Apply("Enter");A(oscNormal.Text=="\n","Windows mode keeps newline Enter");
            Keyboard oscRender=new Keyboard();oscRender.OscMode=true;oscRender.Apply("k");
            Keyboard oscSnapshot=oscRender.RenderSnapshot();
            A(oscSnapshot.OscMode&&oscSnapshot.Text=="k","Render snapshot carries VRChat mode and buffer");
            AssertRender(oscRender,"vrchat buffer",false);
            A(KanaConvert.ToKana("konnichiwa")=="こんにちわ","Romaji n-n-i resolves to ん + に (got="+KanaConvert.ToKana("konnichiwa")+")");
            A(KanaConvert.ToKana("kana")=="かな","Romaji kana converts to かな");
            A(KanaConvert.ToKana("ann")=="あん","Final n becomes ん");
            A(KanaConvert.ToKana("nn")=="ん","Double n becomes one ん");
            A(KanaConvert.ToKana("kkya")=="っきゃ","Doubled consonant becomes small tsu");
            A(KanaConvert.ToKana("sha")=="しゃ","Digraph sha converts (got="+KanaConvert.ToKana("sha")+")");
            A(KanaConvert.ToKana("fuji")=="ふじ","Irregular spellings convert");
            A(KanaConvert.ToKana("konnnitiha")=="こんにちは","Konnitiha keeps trailing h-row reading");
            A(KanaConvert.ToKana("OK!")=="OK!","Uppercase and symbols pass through unchanged");
            byte[] oscPacket=OscChatbox.EncodeChatboxInput("あ");
            A(Encoding.UTF8.GetString(oscPacket,0,14)=="/chatbox/input","OSC address is first in the packet");
            A(oscPacket[14]==0&&oscPacket[15]==0&&oscPacket[16]==',',"OSC address is null-terminated, padded, and typetag follows alignment");
            A(oscPacket[16]==','&&oscPacket[17]=='s'&&oscPacket[18]=='F'&&oscPacket[19]=='F',"OSC typetag carries string and two false booleans");
            A(oscPacket.Length==16+8+((Encoding.UTF8.GetByteCount("あ")/4)*4+4),"OSC string payload is null-terminated to alignment");
            A(OscChatbox.EncodeChatboxInput("")[18]==(byte)'F'&&OscChatbox.EncodeChatboxInput("")[19]==(byte)'F',"Chatbox packet fills the input field without publishing or notifying");
            using(Bitmap templateImage=new Bitmap(200,80))
            {
                using(Graphics g=Graphics.FromImage(templateImage)){g.Clear(Color.FromArgb(20,20,20));g.DrawRectangle(new Pen(Color.White,3),6,6,130,60);g.FillRectangle(new SolidBrush(Color.FromArgb(46,204,113)),150,25,40,30);}
                double greenX,greenY;int tealCount;ChatboxWatch.TealCentroid(templateImage,out greenX,out greenY,out tealCount);
                A(tealCount>=20,"Template carries the teal send button ("+tealCount+" px)");
                byte[] templateGray=ChatboxWatch.LuminanceArray(templateImage);
                using(Bitmap captureImage=new Bitmap(600,300))
                {
                    using(Graphics g=Graphics.FromImage(captureImage)){g.Clear(Color.FromArgb(90,90,90));g.DrawImage(templateImage,180,60);}
                    byte[] captureGray=ChatboxWatch.LuminanceArray(captureImage);
                    double matchScore=ChatboxWatch.TemplateMatchScore(captureGray,600,300,templateGray,200,80,180,60);
                    A(matchScore>0.9,"Template match scores high over the placed chatbox UI (got="+matchScore.ToString("0.00")+")");
                    double mismatchScore=ChatboxWatch.TemplateMatchScore(captureGray,600,300,templateGray,200,80,400,200);
                    A(mismatchScore<matchScore-0.2,"A random frame region does not match the chatbox template (got="+mismatchScore.ToString("0.00")+")");
                }
            }
            PrototypeSettings userSettings=PrototypeSettings.Load(PrototypeSettings.UserPath);
            A(true,"UserPath load diagnostic: auto="+userSettings.AutoShowChatbox+" target="+userSettings.SendTarget+" idle="+userSettings.IdleHideSeconds+" comma="+userSettings.Comma);
            PreferenceTests(root);PipeTests();
            Report(root,"core-tests");
            return 0;
        }
        private static void AssertRender(Keyboard state,string name,bool editor)
        {
            using(Bitmap cached=Renderer.Draw(state,null,true,editor))using(Bitmap reference=Renderer.DrawUncached(state,null,true,editor))
            {
                System.Drawing.Imaging.BitmapData a=cached.LockBits(new Rectangle(0,0,cached.Width,cached.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                System.Drawing.Imaging.BitmapData b=reference.LockBits(new Rectangle(0,0,reference.Width,reference.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                bool same=true;int difference=-1;
                try
                {
                    byte[] x=new byte[a.Stride*cached.Height],y=new byte[b.Stride*reference.Height];Marshal.Copy(a.Scan0,x,0,x.Length);Marshal.Copy(b.Scan0,y,0,y.Length);
                    if(x.Length!=y.Length)same=false;
                    else for(int i=0;i<x.Length;i++)if(x[i]!=y[i]){same=false;difference=i;break;}
                }
                finally{cached.UnlockBits(a);reference.UnlockBits(b);}
                A(same,"Cached renderer matches every reference pixel: "+name+" (first diff="+difference+")");
            }
        }
        private static void UsabilityTests()
        {
            Keyboard k=new Keyboard();k.Text="abcdefghij";Arm(k);
            HandInput delete=H();delete.Button1=true;
            Step(k,delete,N);A(k.Text=="abcdefghi","X deletes immediately");
            k.Update(delete,N,time+=.44);A(k.Text=="abcdefghi","X waits initial repeat delay");
            k.Update(delete,N,time+=.02);A(k.Text=="abcdefgh","X holds repeat after 450ms");
            k.Update(delete,N,time+=.081);A(k.Text=="abcdefg","X repeat every 80ms");
            k.Update(delete,N,time+=5);A(k.Text=="abcdef","Repeat never catches up in a burst");
            Step(k,N,N);k.Update(N,N,time+=1);A(k.Text=="abcdef","Release stops deletion");
            k.Suspend();k.Update(delete,N,time+=1);A(k.Text=="abcdef","Startup-held delete requires release");
            k=new Keyboard();Arm(k);Step(k,H(-1,0),N);
            A(Current(k,true)=="Ctrl","Vowel cursor reaches permanent Ctrl key");
            Step(k,N,N);A(Current(k,true)=="Ctrl","Side cursor survives neutral polling");
            Step(k,H(0,-1),N);Step(k,N,N);Step(k,H(0,-1),N);
            A(Current(k,true)=="Symbols","Left side Symbols reachable with stick");
            Step(k,H(select:true),N);A(k.Layout.Keys[k.Right.Index].Board==Board.Symbols,"Trigger opens symbols from side");
            k=new Keyboard();Arm(k);Step(k,H(click:true),H(select:true));
            A(k.Text=="K"&&k.ShiftActive,"Hold L3 shifts first right letter");
            Step(k,H(click:true),N);Step(k,H(click:true),H(select:true));
            A(k.Text=="KK"&&k.ShiftActive,"Held Shift persists across letters");
            Step(k,N,N);Step(k,N,H(select:true));A(k.Text=="KKk"&&!k.ShiftActive,"L3 release clears held Shift");
            k=new Keyboard();Arm(k);Step(k,H(select:true,click:true),H(select:true,click:true));
            A(k.TakeHideRequest()&&k.Text=="","Both clicks beat held Shift and letters");
            k=new Keyboard();k.Text="abcdefgh";Arm(k);
            k.Right.Index=k.Layout.Find("Backspace");k.Right.Column=2;
            Step(k,N,H(select:true));k.Update(N,H(select:true),time+=.46);
            A(k.Text=="abcdef","Selected Backspace trigger repeats");
            k.Suspend();k.Update(N,H(select:true),time+=1);A(k.Text=="abcdef","Suspend stops trigger deletion");
            k=new Keyboard();Arm(k);k.Right.Index=k.Layout.Find("h");k.Right.Column=1;
            Step(k,N,H(1,0));A(Current(k,false)=="Backspace","Right cursor reaches visible Backspace");
            A(Renderer.Visible(k,k.Layout.Keys[k.Layout.Find("k")]),"Consonant board stays visible on right side");
            Step(k,N,N);Step(k,N,H(-1,0));A(Current(k,false)=="h","Right side returns to same consonant row");
            k.Right.Index=k.Layout.Find("w");k.Right.Column=1;Step(k,N,N);Step(k,N,H(1,0));
            A(Current(k,false)=="Enter","W enters lower half of Enter");
            Step(k,N,N);Step(k,N,H(-1,0));A(Current(k,false)=="w","Lower Enter returns to W");
            k=new Keyboard();Arm(k);Step(k,H(-1,0),N);Step(k,N,N);Step(k,H(grip:true),N);Step(k,H(grip:true),N);Step(k,N,N);
            A(Current(k,true)=="Ctrl","Numpad release restores side selection");
            k=new Keyboard();Arm(k);Step(k,H(click:true),N);Step(k,H(click:true),H(grip:true));Step(k,H(click:true),H(1,0,grip:true));Step(k,H(click:true),H(grip:true));
            A(k.Text=="G"&&k.ShiftActive,"Held Shift applies to flick output");
            k.Suspend();A(!k.ShiftActive,"Suspension clears held Shift");
        }
        private static bool Near(Pose a,Pose b){for(int i=0;i<12;i++)if(Math.Abs(a.M[i]-b.M[i])>.001f)return false;return true;}
        private static void OverlayControlTests()
        {
            VisibilityChord chord=new VisibilityChord();
            A(!chord.Update(true,true,true),"Startup-held chord cannot toggle");
            chord.Update(false,false,true);A(chord.Update(true,true,true),"Released then both clicks toggles");
            A(!chord.Update(true,true,true),"Held chord never oscillates visibility");
            chord.Update(false,true,true);A(!chord.Update(true,true,true),"Both clicks must release to rearm");
            chord.Update(false,false,true);A(chord.Update(true,true,true),"Same chord reopens after full release");
            chord.Update(false,false,false);A(!chord.Update(true,true,true),"Dashboard/tracking loss requires neutral rearm");
            GrabChord grab=new GrabChord();grab.Update(true,true,true);A(!grab.Dragging,"Startup-held grab blocked");
            grab.Update(false,true,true);grab.Update(true,false,true);A(!grab.Dragging,"R3 alone has no drag action");
            grab.Update(true,true,true);A(grab.Dragging,"R3 plus right grip grabs immediately");
            grab.Update(true,false,true);A(!grab.Dragging,"Grip release places keyboard");
            grab.Update(true,true,false);A(!grab.Dragging,"Capture loss cancels grab");
            OverlayPlacement placement=new OverlayPlacement();placement.Place(Pose.Identity(1,1.6f,2));
            OverlayScale sizing=new OverlayScale();Pose resizeStart=Pose.Identity(.2f,1,-.5f);
            sizing.Begin(resizeStart,Pose.Identity());A(!sizing.Move(resizeStart)&&Math.Abs(sizing.Width-.42f)<.00001,"Resize starts at current width without jumping");
            sizing.Move(Pose.Identity(.2f,1,-.8f));A(Math.Abs(sizing.Width-.84f)<.00001,"Pushing left controller 30cm away doubles size from gesture start");
            sizing.Move(Pose.Identity(.2f,1,-.2f));A(Math.Abs(sizing.Width-.21f)<.00001,"Pulling left controller 30cm toward user halves size");
            sizing.Move(resizeStart);A(Math.Abs(sizing.Width-.42f)<.00001,"Returning to start restores gesture starting size");
            sizing.Move(Pose.Identity(.8f,2,-.5f));A(Math.Abs(sizing.Width-.42f)<.00001,"Sideways and vertical movements do not resize");
            sizing.Move(Pose.Identity(.2f,1,-50));A(Math.Abs(sizing.Width-1)<.00001,"Resize upper bound is one metre");
            sizing.Move(Pose.Identity(.2f,1,50));A(Math.Abs(sizing.Width-.15f)<.00001,"Resize lower bound prevents disappearance");
            sizing.End();sizing.Move(resizeStart);A(!sizing.Resizing&&Math.Abs(sizing.Width-.15f)<.00001,"Release retains final size and ignores later motion");
            sizing.Begin(resizeStart,Pose.Identity());sizing.Move(Pose.Identity(.2f,1,-.8f));A(Math.Abs(sizing.Width-.30f)<.00001,"Next gesture starts from retained size");
            sizing.End();sizing.Begin(resizeStart,new Pose(0,0,1,0,0,1,0,0,-1,0,0,0));
            sizing.Move(Pose.Identity(-.1f,1,-.5f));A(Math.Abs(sizing.Width-.60f)<.00001,"Resize uses HMD forward direction captured at gesture start");
            sizing.End();
            A(Near(placement.World,Pose.Identity(1,1.45f,1.4f)),"World anchor initial forward placement");
            Pose original=placement.World;Pose controller=Pose.Identity(.2f,1.1f,-.4f);placement.Begin(controller);placement.Move(controller);
            A(Near(original,placement.World),"Grab preserves controller-to-panel offset without snapping");
            placement.Move(Pose.Identity(.7f,1.3f,-.1f));
            A(Near(placement.World,Pose.Identity(1.5f,1.65f,1.7f)),"Controller translation moves anchored keyboard");
            Pose moved=placement.World;placement.End();placement.Move(Pose.Identity(20,20,20));A(Near(moved,placement.World),"Release leaves pose fixed in world");
            Pose rotation=new Pose(0,0,1,2,0,1,0,3,-1,0,0,4);
            A(Near(rotation.Multiply(rotation.Inverse()),Pose.Identity()),"Rigid inverse handles controller rotation");
            placement.Place(rotation);A(Math.Abs(placement.World.M[3]-1.4f)<.001f&&Math.Abs(placement.World.M[11]-4)<.001f,"Initial placement follows head yaw once");
            placement.Clear();A(!placement.Placed&&!placement.Grabbing,"Clearing the anchor lets the next poll re-place it at the current gaze");
        }
        private static void BindingContractTests(string root)
        {
            foreach(string controller in new[]{"oculus_touch","knuckles"})
            {
                Dictionary<string,object> doc=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"input","bindings_"+controller+".json")));
                Dictionary<string,object> bindings=(Dictionary<string,object>)doc["bindings"];
                Dictionary<string,object> visibility=(Dictionary<string,object>)bindings["/actions/visibility"];
                object[] sources=(object[])visibility["sources"];
                A(sources.Length==2,controller+" visibility binds exactly two stick buttons");
                object[] typingSources=(object[])((Dictionary<string,object>)bindings["/actions/typing"])["sources"];
                foreach(object entry in typingSources)
                {
                    Dictionary<string,object> source=(Dictionary<string,object>)entry;
                    if(Convert.ToString(source["path"]).EndsWith("/trigger",StringComparison.Ordinal))
                    {
                        Dictionary<string,object> input=(Dictionary<string,object>)source["inputs"];
                        A(input.ContainsKey("pull")&&!input.ContainsKey("click"),controller+" trigger binds scalar pull for shallow rapid repetitions");
                    }
                }
                foreach(object item in sources)
                {
                    Dictionary<string,object> inputs=(Dictionary<string,object>)((Dictionary<string,object>)item)["inputs"];
                    A(inputs.Count==1&&inputs.ContainsKey("click"),controller+" hidden action set captures no axes/triggers/grips");
                }
            }
            Keyboard k=new Keyboard();Arm(k);k.Left.Index=k.Layout.Find("o");Step(k,H(-1,0),N);
            A(Current(k,true)=="ImeToggle","Bottom left IME key reachable from O");
            string sent=null;k.ExternalOutput=delegate(Emission e){sent=e.Value;return true;};Step(k,H(select:true),N);
            A(sent=="ImeToggle"&&k.Text=="","IME key emits command instead of text");
        }
        private static void PreferenceTests(string root){
            Keyboard k=new Keyboard();A(k.Resolve("、")=="，"&&k.Resolve("。")=="．","Android default comma/period preferences");
            k.Preferences.Comma=",";k.Preferences.Period="。";A(k.Resolve("、")==","&&k.Resolve("。")=="。","Configured punctuation changes flick output");
            k.Apply("Symbols");for(int i=0;i<4;i++)k.Apply("Next");A(k.Resolve("symbol2")=="，"&&k.Resolve("symbol3")=="．","Full-width punctuation directly selectable in fifth symbols page");
            int symbolSelection=k.Right.Index;
            Step(k,N,H(grip:true));
            A(k.Layout.Keys[k.Right.Index].Board==Board.Commands,"Right grip opens Commands from symbols");
            Step(k,N,N);
            A(k.Right.Index==symbolSelection&&k.Resolve("symbol2")=="，","Grip release restores the symbol page and selection");
            k.Apply("Next");A(k.SymbolPage==0&&k.Layout.Keys[k.Right.Index].Board==Board.Symbols,"Last symbol page wraps to first");
            Step(k,N,H(grip:true));k.Apply("Symbols");A(k.Layout.Keys[k.Right.Index].Board==Board.Consonants,"English key returns from Commands");
            foreach(string p in new[]{"、","，",",","。","．","."}){
                k=new Keyboard();if("、，,".Contains(p))k.Preferences.Comma=p;else k.Preferences.Period=p;
                k.Apply(p);k.Apply(p);A(k.Text==p+p,"Two punctuation unchanged "+p);k.Apply(p);A(k.Text=="…","Three identical punctuation becomes ellipsis "+p);
                k.Apply("Undo");A(k.Text==p+p,"Undo restores two punctuation as one step "+p);
                k=new Keyboard();if("、，,".Contains(p))k.Preferences.Comma=p;else k.Preferences.Period=p;for(int i=0;i<6;i++)k.Apply(p);A(k.Text=="……","Six identical punctuation becomes two ellipses "+p);
            }
            k=new Keyboard();k.Apply("，");k.Apply("．");k.Apply("，");A(k.Text=="，．，","Mixed comma/period is not replaced");
            k.Text="，，";k.Apply("，");A(k.Text=="，，，","Existing text is not counted as own consecutive input");
            k=new Keyboard();k.Apply("，");k.Apply("，");k.Apply("Left");k.Apply("，");A(!k.Text.Contains("…"),"Caret operation resets punctuation streak");
            k=new Keyboard();k.Apply("，");k.Apply("，");k.Suspend();k.Apply("，");A(k.Text=="，，，","Suspension resets punctuation streak");
            k=new Keyboard();List<Emission> output=new List<Emission>();k.ExternalOutput=delegate(Emission e){output.Add(e);return true;};for(int i=0;i<3;i++)k.Apply("．");
            A(output.Count==3&&output[0].DeleteBefore==0&&output[1].DeleteBefore==0&&output[2].Value=="…"&&output[2].DeleteBefore==2&&k.Text=="","External ellipsis replaces only own previous two in one command");
            string settingsPath=Path.Combine(root,"artifacts","preferences-"+Guid.NewGuid().ToString("N"),"settings.json");
            string legacyDir=Path.GetDirectoryName(settingsPath),newDir=Path.Combine(legacyDir,"new");
            Directory.CreateDirectory(legacyDir);
            File.WriteAllText(settingsPath,"old");
            File.WriteAllText(Path.Combine(legacyDir,"chatbox-template.png"),"template");
            PrototypeSettings.ImportLegacy(legacyDir,newDir);
            A(File.ReadAllText(Path.Combine(newDir,"settings.json"))=="old"&&File.Exists(Path.Combine(newDir,"chatbox-template.png")),"Import legacy preferences and template");
            File.WriteAllText(Path.Combine(newDir,"settings.json"),"new");
            PrototypeSettings.ImportLegacy(legacyDir,newDir);
            A(File.ReadAllText(Path.Combine(newDir,"settings.json"))=="new"&&File.ReadAllText(settingsPath)=="old","Never overwrite either settings file");
            PrototypeSettings preferences=new PrototypeSettings{Theme=KeyboardTheme.Light,Comma=",",Period="。"};preferences.Save(settingsPath);PrototypeSettings loaded=PrototypeSettings.Load(settingsPath);
            A(loaded.Theme==KeyboardTheme.Light&&loaded.Comma==","&&loaded.Period=="。","Theme/punctuation settings persist");
            preferences.Theme=KeyboardTheme.Dark;preferences.Comma="，";preferences.Save(settingsPath);A(PrototypeSettings.Load(settingsPath).Theme==KeyboardTheme.Dark,"Atomic preference update");
            preferences.SendTarget="Vrchat";preferences.Save(settingsPath);PrototypeSettings targetReloaded=PrototypeSettings.Load(settingsPath);
            A(targetReloaded.SendTarget=="Vrchat"&&targetReloaded.Theme==KeyboardTheme.Dark,"Send target persists with other preferences");
            File.WriteAllText(settingsPath,"{bad");A(PrototypeSettings.Load(settingsPath).SendTarget=="Windows"&&PrototypeSettings.Load(settingsPath).Comma=="，","Invalid preferences use safe defaults");
            PrototypeSettings legacy=new PrototypeSettings{Theme=KeyboardTheme.Light,Comma=",",Period="。",SendTarget=null};legacy.Save(settingsPath);
            PrototypeSettings legacyLoaded=PrototypeSettings.Load(settingsPath);A(legacyLoaded.SendTarget=="Windows"&&legacyLoaded.Theme==KeyboardTheme.Light,"Settings written before the VRChat mode keep their values and gain the Windows target");
            File.WriteAllText(settingsPath,"{bad");A(PrototypeSettings.Load(settingsPath).Comma=="，","Invalid preferences use safe defaults");
            KeyboardTheme previous=VisualStyle.Theme;VisualStyle.Theme=KeyboardTheme.Light;A(VisualStyle.Key.ToArgb()==Color.White.ToArgb()&&VisualStyle.Ink.R==32,"Android light palette");
            VisualStyle.Theme=KeyboardTheme.Dark;A(VisualStyle.Key.R==43&&VisualStyle.Ink.R==232,"Android dark palette");VisualStyle.Theme=previous;
        }
        private static void PipeTests()
        {
            SummonPipe.UseTestPipe();
            bool visible=false;
            int applied=0;
            JavaScriptSerializer json=new JavaScriptSerializer();
            using(SummonPipe host=new SummonPipe(delegate(string action)
            {
                visible=action=="Show";applied++;return true;
            }
            ,delegate
            {
                return visible;
            }
            ))
            {
                Dictionary<string,object> query=json.Deserialize<Dictionary<string,object>>(SummonPipe.Request("QueryState"));
                A((bool)query["ok"]&&!(bool)query["visible"],"Pipe QueryState handshake");
                string session=(string)query["sessionId"],request=Guid.NewGuid().ToString("N");
                string first=SummonPipe.Request("Show",session,request);
                A((bool)json.Deserialize<Dictionary<string,object>>(first)["ok"]&&visible,"Pipe explicit Show");
                A(SummonPipe.Request("Show",session,request)==first&&applied==1,"Duplicate request is idempotent");
                A(!(bool)json.Deserialize<Dictionary<string,object>>(SummonPipe.Request("Hide",session,request))["ok"]&&visible,"Reject reused request id with different command");
                A(!(bool)json.Deserialize<Dictionary<string,object>>(SummonPipe.Request("Hide","stale",Guid.NewGuid().ToString("N")))["ok"]&&visible,"Reject stale session");
                A(!(bool)json.Deserialize<Dictionary<string,object>>(SummonPipe.Request("Toggle",session,Guid.NewGuid().ToString("N")))["ok"],"Reject unsupported Toggle");
                A((bool)json.Deserialize<Dictionary<string,object>>(SummonPipe.Request("Hide"))["ok"]&&!visible,"Explicit Hide");
            }
        }
        private static void Pump(int ms)
        {
            Stopwatch watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<ms)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
        }
        private static void Key(MainForm f,Keys key,bool down)
        {
            PostMessage(f.Handle,down?0x100u:0x101u,new IntPtr((int)key),IntPtr.Zero);
            Pump(70);
        }
        private static void Tap(MainForm f,Keys key)
        {
            Key(f,key,true);
            Key(f,key,false);
        }
        public static int DesktopSmoke(string root)
        {
            passed.Clear();
            using(MainForm vrLoop=new MainForm(false,false,false))
            {
                vrLoop.Show();Pump(160);int frames=vrLoop.CompletedRenderFrames,ticks=vrLoop.InputTicks,previews=vrLoop.PresentedFrames;Pump(240);
                A(vrLoop.CompletedRenderFrames-frames>=4,"VR-mode surface continues submitting unchanged frames rather than freezing after one update (frames="+(vrLoop.CompletedRenderFrames-frames)+")");
                A(vrLoop.PresentedFrames==previews,"Unchanged VR refresh does not repaint PC preview");
                A(vrLoop.InputTicks-ticks>=24,"Continuous VR refresh preserves input-loop throughput (ticks="+(vrLoop.InputTicks-ticks)+")");vrLoop.Close();
            }
            using(MainForm f=new MainForm(true,false,false))
            {
                f.Show();
                f.Activate();
                Pump(180);
                A(f.KeyboardShown,"Desktop starts shown");
                int polls=f.InputTicks;Pump(200);int received=f.InputTicks-polls;AppLog.Write("input_pump_probe","polls="+received+" over 200ms");A(received>=20,"Input pump remains above 100Hz while rendering frames (polls="+received+")");
                for(int i=0;i<12;i++){PostMessage(f.Handle,0x100,new IntPtr((int)Keys.P),IntPtr.Zero);PostMessage(f.Handle,0x101,new IntPtr((int)Keys.P),IntPtr.Zero);}
                Pump(180);A(f.State.Text==new string('k',12),"Twelve queued rapid trigger press/release pairs all delivered");f.State.Text="";
                Tap(f,Keys.I);Tap(f,Keys.I);A(f.State.CapsLock&&!f.State.ShiftActive,"Actual desktop R3 double tap enables Caps Lock");
                Tap(f,Keys.P);Tap(f,Keys.P);A(f.State.Text=="KK","Actual Caps Lock capitalizes repeated trigger inputs");
                Tap(f,Keys.I);A(!f.State.CapsLock&&!f.State.ShiftActive,"Actual desktop single Shift tap disables Caps Lock");
                Tap(f,Keys.P);A(f.State.Text=="KKk","Trigger returns to lowercase after single-tap Caps release");f.State.Text="";
                Tap(f,Keys.P);
                Tap(f,Keys.Q);
                A(f.State.Text=="ka","Actual PC key events produce ka");
                Tap(f,Keys.S);
                Tap(f,Keys.Q);
                A(f.State.Text=="kai","WASD selects vowels");
                Key(f,Keys.E,true);
                Tap(f,Keys.Q);
                A(f.State.Text=="kai5","E holds numpad and Q types 5");
                Key(f,Keys.E,false);
                A(Current(f.State,true)=="i","PC grip release restores I");
                Key(f,Keys.O,true);
                Tap(f,Keys.Right);
                A(f.State.Text=="kai5g","O/right/neutral commits G");
                Key(f,Keys.O,false);
                Tap(f,Keys.C);
                A(f.State.Text=="kai5g\n","C simulates Enter");
                Tap(f,Keys.Z);
                A(f.State.Text=="kai5g","Z simulates Backspace");
                Tap(f,Keys.V);
                A(f.State.CtrlActive&&f.State.Layout.Keys[f.State.Right.Index].Board==Board.Consonants,"V taps right B to latch Ctrl without opening panel");
                Tap(f,Keys.P);
                A(!f.State.CtrlActive&&f.State.LastShortcut=="Ctrl+K","Tapped B applies Ctrl to exactly next input");
                Tap(f,Keys.R);
                Tap(f,Keys.Q);
                A(f.State.Text=="kai5gI","Tapped Shift applied to next vowel");
                for(int i=0;i<4;i++)Tap(f,Keys.Down);
                A(Current(f.State,false)=="Esc","Actual PC joystick keys reach Escape below N");string beforeEscape=f.State.Text;
                Tap(f,Keys.P);A(f.State.Text==beforeEscape&&f.KeyboardShown&&!f.State.CapsLock,"Trigger on grid Escape cancels without typing or hiding keyboard");
                Key(f,Keys.R,true);
                Key(f,Keys.I,true);
                A(!f.KeyboardShown,"R+I hides actual window keyboard");
                Key(f,Keys.R,false);
                Key(f,Keys.I,false);
                Key(f,Keys.R,true);Key(f,Keys.I,true);A(f.KeyboardShown,"R+I reopens from hidden state");Key(f,Keys.R,false);Key(f,Keys.I,false);
                Tap(f,Keys.Escape);
                Tap(f,Keys.Escape);
                A(f.KeyboardShown,"Esc reopens");
                f.SetPreferencesForTest(1,1,1);A(!VisualStyle.Dark&&f.State.Resolve("、")=="，"&&f.State.Resolve("。")=="．","Actual settings controls apply light theme and punctuation");
                using(Bitmap image=f.DrawToBitmapForTest())image.Save(Path.Combine(root,"artifacts","desktop-light.png"));
                f.SetPreferencesForTest(2,0,0);A(VisualStyle.Dark&&f.State.Resolve("、")=="、"&&f.State.Resolve("。")=="。","Actual settings controls apply dark theme and punctuation");
                using(Bitmap image=f.DrawToBitmapForTest())image.Save(Path.Combine(root,"artifacts","desktop.png"));
                f.Close();
            }
            Report(root,"desktop-smoke");
            return 0;
        }
        private static void VrFrame(SteamVr vr,Keyboard k,string input,int ms)
        {
            File.WriteAllText(Environment.GetEnvironmentVariable("STICK_TEST_INPUT_FILE"),input);
            Stopwatch sw=Stopwatch.StartNew();
            while(sw.ElapsedMilliseconds<ms)
            {
                vr.Poll(k,sw.Elapsed.TotalSeconds+time);
                Thread.Sleep(12);
            }
            time+=ms/1000.0;
        }
        // Captures the same window the chatbox watch reads (HMD mirror preferred) so a
        // template can be cropped from a real frame.
        public static int CaptureChatboxTemplate(string root)
        {
            string source;
            IntPtr hwnd=ChatboxWatch.FindCaptureWindow(out source);
            if(hwnd==IntPtr.Zero)
            {
                Console.WriteLine("HMD mirror and VRChat window not found.");
                return 1;
            }
            using(Bitmap capture=ChatboxWatch.CaptureWindow(hwnd))
            {
                if(capture==null)
                {
                    Console.WriteLine("Window capture failed.");
                    return 1;
                }
                Directory.CreateDirectory(Path.Combine(root,"artifacts"));
                string path=Path.Combine(root,"artifacts","mirror-capture-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png");
                capture.Save(path,System.Drawing.Imaging.ImageFormat.Png);
                Console.WriteLine("source="+source+" saved="+path);
            }
            return 0;
        }
        // Live-reception check: fills the VRChat entry UI for review.
        public static int SendOscTest(string root)
        {
            OscChatbox osc=new OscChatbox();
            osc.FillEntry("VRキーボード テスト: 入力UI");
            osc.Dispose();
            Report(root,"send-osc-test");
            return 0;
        }
        // Sends a real datagram to a loopback listener; no SteamVR or VRChat involved.
        public static int OscSmoke(string root)
        {
            passed.Clear();
            using(UdpClient listener=new UdpClient(0,System.Net.Sockets.AddressFamily.InterNetwork))
            {
                IPEndPoint bound=(IPEndPoint)listener.Client.LocalEndPoint;
                listener.Client.ReceiveTimeout=3000;
                OscChatbox sender=new OscChatbox(System.Net.IPAddress.Loopback.ToString(),bound.Port);
                string kana=KanaConvert.ToKana("konnnitiha");
                sender.FillEntry(kana);
                sender.Dispose();
                IPEndPoint remote=new IPEndPoint(System.Net.IPAddress.Any,0);
                byte[] received=listener.Receive(ref remote);
                A(received[0]==(byte)'/'&&Encoding.UTF8.GetString(received,0,14)=="/chatbox/input","OSC datagram starts with the chatbox address");
                A(received[14]==0&&received[15]==0&&received[16]==(byte)','&&received[17]==(byte)'s'&&received[18]==(byte)'F'&&received[19]==(byte)'F',"OSC typetag is ,sFF immediately after the aligned address");
                string payload=Encoding.UTF8.GetString(received,16+8,received.Length-(16+8));
                A(payload.StartsWith(kana, StringComparison.Ordinal)&&payload.TrimEnd('\0')==kana,"OSC datagram carries the converted kana as UTF-8 payload");
                A(received.Length==16+8+((Encoding.UTF8.GetByteCount(kana)/4)*4+4),"OSC payload is null-terminated to four-byte alignment");
            }
            Report(root,"osc-smoke");
            return 0;
        }
        // Coexists with a user's runtime: never shows an overlay or requests input.
        public static int ConnectionSmoke(string root)
        {
            passed.Clear();
            using(SteamVr vr=new SteamVr(false))
            {
                A(!vr.Visible&&!vr.CaptureActive,"Real production manifest connects without visible keyboard or typing capture");
                A(OpenVR.Applications.GetApplicationAutoLaunch(SteamVr.OverlayKey),"First successful connection enables requested native autostart");
                var applicationName=new StringBuilder(256);EVRApplicationError nameError=EVRApplicationError.None;
                OpenVR.Applications.GetApplicationPropertyString(SteamVr.OverlayKey,EVRApplicationProperty.Name_String,applicationName,256,ref nameError);
                A(nameError==EVRApplicationError.None&&applicationName.ToString()==BuildInfo.AppName,"SteamVR registration uses Stick Keyboard name");
                EVRApplicationError propertyError=EVRApplicationError.None;StringBuilder binaryPath=new StringBuilder(4096);
                OpenVR.Applications.GetApplicationPropertyString(SteamVr.OverlayKey,EVRApplicationProperty.BinaryPath_String,binaryPath,4096,ref propertyError);
                A(propertyError==EVRApplicationError.None&&String.Equals(binaryPath.ToString(),Path.Combine(AppDomain.CurrentDomain.BaseDirectory,BuildInfo.Binary),StringComparison.OrdinalIgnoreCase),"SteamVR registered the current executable path from per-user manifest (actual="+binaryPath+"; error="+propertyError+")");
                Keyboard hidden=new Keyboard();vr.Poll(hidden,0);
                A(!vr.Visible&&!vr.CaptureActive&&hidden.Text=="","Real hidden visibility polling keeps typing released");
                SteamVr.UpdateActions(new VRActiveActionSet_t[0]);
                A(true,"Real empty action-set pause does not disconnect runtime");
                vr.Poll(hidden,.01);
                A(!vr.Visible&&!vr.CaptureActive,"Visibility polling resumes after empty action-set pause");
                using(Bitmap image=Renderer.Draw(new Keyboard(),"Hidden connection verification",false))vr.Upload(image);
                vr.VerifyRuntimeSurface(false);
                A(true,"Real world-anchor transform and D3D11 surface verified while hidden");
                ulong resizeOverlay=0;A(OpenVR.Overlay.FindOverlay(SteamVr.OverlayKey,ref resizeOverlay)==EVROverlayError.None,"Find own hidden overlay for resize verification");
                vr.Resize(Pose.Identity(),Pose.Identity(),true);vr.Resize(Pose.Identity(0,0,-.30f),Pose.Identity(),true);
                float nativeWidth=0;
                A(OpenVR.Overlay.GetOverlayWidthInMeters(resizeOverlay,ref nativeWidth)==EVROverlayError.None&&Math.Abs(nativeWidth-.84f*Renderer.Width/992)<.0001,"Real SteamVR overlay doubles from outward resize gesture");
                vr.VerifyRuntimeSurface(false);
                A(true,"Real resized surface retains compensated world anchor and persistent texture");
                vr.Resize(Pose.Identity(0,0,5),Pose.Identity(),false);
                OpenVR.Overlay.GetOverlayWidthInMeters(resizeOverlay,ref nativeWidth);
                A(Math.Abs(nativeWidth-.84f*Renderer.Width/992)<.0001,"Real resize release retains size without further controller motion");
            }
            Report(root,"connection-smoke");return 0;
        }
        public static int TextureSmoke(string root)
        {
            passed.Clear();
            EVRInitError init=EVRInitError.None;
            OpenVR.Init(ref init,EVRApplicationType.VRApplication_Overlay);
            A(init==EVRInitError.None,"Connect to running SteamVR for hidden texture test");
            ulong overlay=0;
            OverlayTexture texture=null;
            try
            {
                A(OpenVR.Overlay.CreateOverlay("local.stickkeyboard.texture-test."+Process.GetCurrentProcess().Id,"Hidden texture regression test",ref overlay)==EVROverlayError.None,"Create independent hidden test overlay");
                int adapter=-1;OpenVR.System.GetDXGIOutputInfo(ref adapter);
                texture=new OverlayTexture(adapter,Renderer.Width,Renderer.Height);
                Keyboard k=new Keyboard();
                Stopwatch pacing=Stopwatch.StartNew();
                using(Bitmap image=Renderer.Draw(k,"GPU regression",true))
                using(Graphics g=Graphics.FromImage(image))
                {
                    for(int i=0;i<1200;i++)
                    {
                        g.FillRectangle((i%2==0)?Brushes.Red:Brushes.Blue,0,0,8,8);
                        Texture_t frame=new Texture_t{handle=texture.Upload(image),eType=ETextureType.DirectX,eColorSpace=EColorSpace.Gamma};
                        EVROverlayError error=OpenVR.Overlay.SetOverlayTexture(overlay,ref frame);
                        if(error!=EVROverlayError.None)throw new Exception("GPU overlay frame "+i+": "+error);
                        if(i%300==0)AppLog.Write("test_texture_frame",i.ToString());
                        long wait=(i+1)*1000L/30-pacing.ElapsedMilliseconds;
                        if(wait>0)Thread.Sleep((int)wait);
                    }
                }
                A(true,"1200 consecutive SetOverlayTexture submissions at 30 fps without RequestFailed");
                uint width=0,height=0;
                A(OpenVR.Overlay.GetOverlayTextureSize(overlay,ref width,ref height)==EVROverlayError.None&&width==Renderer.Width&&height==Renderer.Height,"SteamVR GPU texture retains current renderer dimensions after repeated updates");
                A(!OpenVR.Overlay.IsOverlayVisible(overlay),"Test overlay remained hidden; no input action state requested");
            }
            finally
            {
                if(overlay!=0)OpenVR.Overlay.DestroyOverlay(overlay);
                OpenVR.Shutdown();
                if(texture!=null)texture.Dispose();
            }
            Report(root,"texture-runtime-smoke");return 0;
        }
        public static int RuntimeSmoke(string root)
        {
            passed.Clear();
            Keyboard k=new Keyboard();
            using(SteamVr vr=new SteamVr())
            {
                const string n="0 0 0 0 0 0 0 0 0 0 0 0 0 0";
                VrFrame(vr,k,n,3000);
                A(vr.CaptureActive,"Real OpenVR capture active with both virtual controllers");
                using(Bitmap image=Renderer.Draw(k,vr.Status,true))vr.Upload(image);
                Thread.Sleep(250);
                vr.VerifyRuntimeSurface();
                A(true,"Real OpenVR texture/transform verified");
                VrFrame(vr,k,"0 0 1 0 0 0 1 0 0 0",150);
                A(k.Text=="ka","Real simultaneous triggers right then left");
                VrFrame(vr,k,n,120);
                VrFrame(vr,k,"0 -1 0 0 0 0 0 0 0 0",100);
                VrFrame(vr,k,n,100);
                A(Current(k,true)=="i","Real left analog selects I");
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 1 0",120);
                VrFrame(vr,k,"0 0 1 0 0 0 0 0 1 0",100);
                A(k.Text=="ka5","Real left grip numpad input");
                VrFrame(vr,k,n,120);
                A(Current(k,true)=="i","Real numpad release restores I");
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 0 1",120);
                VrFrame(vr,k,"0 0 0 0 1 0 0 0 0 1",120);
                A(k.Text=="ka5","Real flick preview has no early output");
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 0 1",120);
                A(k.Text=="ka5g","Real right grip flick commits G");
                VrFrame(vr,k,"0 0 0 0 0 1 0 0 0 1",100);
                VrFrame(vr,k,n,120);
                A(k.Text=="ka5g","Real early grip release cancels Q");
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 0 0 0 0 1 0",120);
                A(k.Text=="ka5g\n","Real right A Enter action");
                VrFrame(vr,k,n,120);
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 0 0 1 0 0 0",120);
                A(k.Text=="ka5g","Real left X delete action");
                VrFrame(vr,k,n,120);
                VrFrame(vr,k,"0 0 0 0 0 0 0 0 0 0 0 0 0 1",120);
                A(k.CtrlActive&&k.Layout.Keys[k.Right.Index].Board==Board.Consonants,"Real right B Ctrl action");
                VrFrame(vr,k,n,120);
                VrFrame(vr,k,"0 0 0 1 0 0 0 1 0 0",150);
                A(!vr.Visible&&!vr.CaptureActive&&k.Text=="ka5g","Real both click hide releases priority before output");
                VrFrame(vr,k,"0 -1 0 0 1 0 0 0 0 0",150);
                A(k.Text=="ka5g"&&Current(k,true)=="i","Hidden runtime input ignored");
                vr.SetVisible(true,k);
                VrFrame(vr,k,n,1200);
                A(vr.CaptureActive,"Show reacquires capture after neutral");
                Thread.Sleep(100);
                string haptics=File.ReadAllText(Environment.GetEnvironmentVariable("STICK_TEST_INPUT_FILE")+".haptics");
                A(haptics.Contains("left 0.02 150 0.35"),"Real left-hand typing haptic received");
                A(haptics.Contains("right 0.02 150 0.35"),"Real right flick 20ms haptic received");
                int lp=0,rp=0;
                foreach(string line in haptics.Split('\n'))
                {
                    if(line.Trim()=="left 0.02 150 0.35")lp++;
                    if(line.Trim()=="right 0.02 150 0.35")rp++;
                }
                A(lp==3&&rp==3,"Three input pulses per hand; none for movement/modes/cancel/hide");
            }
            Report(root,"runtime-smoke");
            return 0;
        }
        public static int TestTarget(string path,uint parent)
        {
            // English transport fixture only: disable IME on this child thread, not
            // in the user's apps or Windows input-language configuration.
            ImmDisableIME(0);
            using(Form f=new Form
            {
                Text="GODAN isolated input target",Width=500,Height=250,TopMost=true,StartPosition=FormStartPosition.CenterScreen
            }
            )
            {
                TextBox box=new TextBox
                {
                    Multiline=true,Dock=DockStyle.Fill,ImeMode=ImeMode.Disable
                }
                ;
                f.Controls.Add(box);
                f.Activated+=delegate{box.Focus();};
                box.KeyDown+=delegate(object sender,KeyEventArgs e){File.AppendAllText(path+".keys",e.KeyCode+" mods="+e.Modifiers+" selection="+box.SelectionLength+Environment.NewLine);};
                f.Shown+=delegate
                {
                    box.Focus();
                    File.WriteAllText(path+".tmp",f.Handle.ToInt64()+" "+box.Handle.ToInt64());
                    File.Move(path+".tmp",path);
                }
                ;
                using(System.Windows.Forms.Timer grant=new System.Windows.Forms.Timer
                {
                    Interval=30
                }
                )
                {
                    grant.Tick+=delegate
                    {
                        if(ForegroundSession.GetForegroundWindow()==f.Handle)AllowSetForegroundWindow(parent);
                    }
                    ;
                    grant.Start();
                    Application.Run(f);
                }
            }
            return 0;
        }
        private static string ReadText(IntPtr hwnd)
        {
            StringBuilder s=new StringBuilder(512);
            SendMessage(hwnd,0x0d,new IntPtr(512),s);
            return s.ToString();
        }
        private static bool WaitText(IntPtr hwnd,string expected){
            Stopwatch wait=Stopwatch.StartNew();while(wait.ElapsedMilliseconds<1800){if(ReadText(hwnd)==expected)return true;Pump(20);}return ReadText(hwnd)==expected;
        }
        public static int ForegroundSmoke(string root)
        {
            ImmDisableIME(0);
            passed.Clear();
            string path=Path.Combine(root,"artifacts","test-target-"+Guid.NewGuid().ToString("N")+".txt");
            Process process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--test-target \""+path+"\" "+Process.GetCurrentProcess().Id)
            {
                UseShellExecute=false
            }
            );
            try
            {
                Stopwatch wait=Stopwatch.StartNew();
                while(!File.Exists(path)&&wait.ElapsedMilliseconds<5000)Pump(20);
                string[] ids=File.ReadAllText(path).Split(' ');
                IntPtr hwnd=new IntPtr(Int64.Parse(ids[0])),box=new IntPtr(Int64.Parse(ids[1]));
                FocusOwnTestWindow(hwnd);
                Stopwatch activation=Stopwatch.StartNew();
                while(ForegroundSession.GetForegroundWindow()!=hwnd&&activation.ElapsedMilliseconds<180000)Pump(50);
                Pump(100);
                A(ForegroundSession.GetForegroundWindow()==hwnd,"Own isolated target foreground");
                ForegroundSession session=new ForegroundSession();
                bool begun=false;Stopwatch beginWait=Stopwatch.StartNew();
                while(!begun&&beginWait.ElapsedMilliseconds<3000){FocusOwnTestWindow(hwnd);Pump(30);begun=session.Begin();}
                A(begun,"Capture explicit target identity: "+session.Status);
                Stopwatch quiet=Stopwatch.StartNew(),quietLimit=Stopwatch.StartNew();
                while(quiet.ElapsedMilliseconds<200&&quietLimit.ElapsedMilliseconds<3000)
                {
                    for(int key=8;key<255;key++)if((GetAsyncKeyState(key)&0x8000)!=0){quiet.Restart();break;}
                    Pump(20);
                }
                SendMessage(box,0x0c,IntPtr.Zero,new StringBuilder(""));
                File.WriteAllText(path+".keys","");
                A(session.Send(new Emission
                {
                    Value="k"
                }
                )&&session.Send(new Emission
                {
                    Value="a"
                }
                ),"Send real letter key pairs: "+session.Status);
                Pump(120);
                A(WaitText(box,"ka"),"Target TextBox receives ka (actual="+ReadText(box)+"; keys="+(File.Exists(path+".keys")?File.ReadAllText(path+".keys"):"none")+")");
                A(session.Send(new Emission
                {
                    Value="c",Shift=true
                }
                ),"Send one-shot shifted letter");
                A(session.Send(new Emission
                {
                    Value="1",Shift=true
                }
                ),"Send Shift+1 through ordinary digit VK");
                A(session.Send(new Emission
                {
                    Value="?"
                }
                ),"Send explicit Unicode symbol: "+session.Status);
                Pump(120);
                A(WaitText(box,"kaC!?"),"Letters digits and punctuation verified in actual control");
                A(!File.ReadAllText(path+".keys").Contains("Packet"),"Question uses native key events instead of a separately committed Unicode packet");
                A(session.Send(new Emission{Value="!"})&&WaitText(box,"kaC!?!"),"Direct exclamation uses native shifted key and inserts expected symbol");
                A(session.Send(new Emission
                {
                    Value="a",Ctrl=true
                }
                ),"Send Ctrl A");
                A(session.Send(new Emission
                {
                    Value="x"
                }
                ),"Replace selection");
                Pump(100);
                A(WaitText(box,"x"),"External Ctrl A edits only target (actual="+ReadText(box)+"; keys="+File.ReadAllText(path+".keys")+")");
                Keyboard punctuation=new Keyboard();punctuation.ExternalOutput=session.Send;for(int i=0;i<3;i++)punctuation.Apply(",");Pump(50);A(WaitText(box,"x…"),"Real external three-period replacement (actual="+ReadText(box)+"; "+session.Status+")");
                foreach(string pair in new[]{"()","「」"})
                {
                    SendMessage(box,0x0c,IntPtr.Zero,new StringBuilder(""));
                    A(session.Send(new Emission{Value=pair})&&session.Send(new Emission{Value="k"})&&WaitText(box,pair[0]+"k"+pair[1]),"Actual foreground pair and inner caret "+pair+" actual="+ReadText(box));
                }
                SendMessage(box,0x0c,IntPtr.Zero,new StringBuilder(""));string symbols="";
                foreach(char symbol in Layout.Symbols){symbols+=symbol;A(session.Send(new Emission{Value=symbol.ToString()})&&WaitText(box,symbols),"Actual target-layout PC symbol "+symbol+" actual="+ReadText(box));}
                SendMessage(box,0x0c,IntPtr.Zero,new StringBuilder("x…"));SendMessageValue(box,0xb1,new IntPtr(2),new IntPtr(2));
                A((SendMessageValue(box,0xb0,IntPtr.Zero,IntPtr.Zero).ToInt64()&0xffff)==2,"Fixture resets caret to end after PC-symbol tests");
                using(Form other=new Form
                {
                    Text="GODAN focus-loss guard"
                }
                )
                {
                    TextBox nextBox=new TextBox{Dock=DockStyle.Fill};other.Controls.Add(nextBox);
                    other.Show();
                    FocusOwnTestWindow(other.Handle);nextBox.Focus();
                    Pump(100);
                    A(!session.Send(new Emission
                    {
                        Value="q"
                    }
                    )&&!session.Active,"Focus change stops session before SendInput");
                    A(ReadText(box)=="x…","No character after focus change");
                    A(!session.SendCurrent(new Emission{Value="b"})&&nextBox.Text=="","Current-foreground mode rejects its own keyboard process");
                    other.Close();
                }
                string nextPath=path+".second";
                Process second=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--test-target \""+nextPath+"\" "+Process.GetCurrentProcess().Id){UseShellExecute=false});
                try
                {
                    Stopwatch nextWait=Stopwatch.StartNew();while(!File.Exists(nextPath)&&nextWait.ElapsedMilliseconds<5000)Pump(20);
                    string[] nextIds=File.ReadAllText(nextPath).Split(' ');IntPtr nextHwnd=new IntPtr(Int64.Parse(nextIds[0])),nextEdit=new IntPtr(Int64.Parse(nextIds[1]));
                    FocusOwnTestWindow(nextHwnd);Pump(120);
                    A(session.SendCurrent(new Emission{Value="b"}),"Current-foreground mode starts on another external app without a button: "+session.Status);
                    A(WaitText(nextEdit,"b")&&ReadText(box)=="x…","Automatic foreground delivery reaches only new target");
                }
                finally{if(!second.HasExited){second.CloseMainWindow();if(!second.WaitForExit(2000))second.Kill();}second.Dispose();}
                FocusOwnTestWindow(hwnd);
                Pump(100);
                A(session.Begin(),"Explicit restart accepted");
                using(MainForm panel=new MainForm(false,false,false))
                {
                    panel.Show();
                    Pump(150);
                    A(ForegroundSession.GetForegroundWindow()==hwnd,"VR control form ShowWithoutActivation preserves target");
                    A((GetWindowLongPtr(panel.Handle,-20).ToInt64()&0x08000000)!=0,"VR control form WS_EX_NOACTIVATE set");
                    A(SendMessageValue(panel.Handle,0x21,IntPtr.Zero,IntPtr.Zero).ToInt64()==3,"VR control form WM_MOUSEACTIVATE returns MA_NOACTIVATE");
                    panel.State.ExternalOutput=session.Send;
                    panel.State.Apply("a");
                    Pump(100);
                    A(WaitText(box,"x…a")&&panel.State.Text=="","Actual external sink while nonactivating panel is visible (actual="+ReadText(box)+"; "+session.Status+")");
                    panel.Close();
                }
                A(session.Send(new Emission{Value="ImeToggle"}),"Send IME half/full-width VK to own fixture");
                Pump(120);A(File.ReadAllText(path+".keys").Contains(((Keys)0x19).ToString()),"Actual fixture receives VK_KANJI (Kanji/Hanja enum alias)");
                A(session.Send(new Emission{Value="Esc"}),"Send Escape through ordinary keyboard VK");Pump(100);
                A(File.ReadAllText(path+".keys").Contains("Escape"),"Actual target receives Escape without text insertion");
                process.CloseMainWindow();
                process.WaitForExit(2000);
                A(!session.Validate()&&!session.Active,"Target exit invalidates identity");
            }
            finally
            {
                if(!process.HasExited)
                {
                    process.CloseMainWindow();
                    if(!process.WaitForExit(2000))process.Kill();
                }
                process.Dispose();
            }
            Report(root,"foreground-smoke");
            return 0;
        }
    }
}

















