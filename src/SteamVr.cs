using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Valve.VR;
namespace StickKeyboard
{
    internal sealed class SteamVr : IDisposable
    {
#if COMBINED
        public const string OverlayKey = "local.vrstickkeyboards.combined";
#else
        public const string OverlayKey = "local.stickkeyboard.prototype";
#endif
        private ulong overlay, typingSet, visibilitySet;
        private readonly VisibilityChord visibilityChord=new VisibilityChord();
        private readonly GrabChord rightGesture=new GrabChord();
        private readonly GrabChord leftGesture=new GrabChord();
        private readonly OverlayScale scale=new OverlayScale();
        private readonly OverlayPlacement placement=new OverlayPlacement();
        private readonly TriggerLatch leftTrigger=new TriggerLatch(),rightTrigger=new TriggerLatch();
        private readonly InputTrace trace=Array.IndexOf(Environment.GetCommandLineArgs(),"--trace-input")>=0?new InputTrace():null;
        private int traceNumber;
        private readonly NavigationTrace navigationTrace=Array.IndexOf(Environment.GetCommandLineArgs(),"--trace-navigation")>=0?new NavigationTrace():null;
        private void SaveNavigationTrace()
        {
            if(navigationTrace==null||navigationTrace.Count==0||AppLog.PathName==null)return;
            string path=Path.ChangeExtension(AppLog.PathName,null)+"-navigation-"+(++traceNumber)+".csv";
            try{navigationTrace.Save(path);AppLog.Write("navigation_trace","samples="+navigationTrace.Count+"; file="+Path.GetFileName(path));}
            catch(IOException error){AppLog.Write("navigation_trace_error",error.GetType().Name);}
            navigationTrace.Clear();
        }
        private void SaveTrace()
        {
            SaveNavigationTrace();
            if(trace==null||trace.Count==0||AppLog.PathName==null)return;
            string path=Path.ChangeExtension(AppLog.PathName,null)+"-input-"+(++traceNumber)+".csv";
            try{trace.Save(path);AppLog.Write("input_trace","samples="+trace.Count+"; file="+Path.GetFileName(path));}
            catch(IOException error){AppLog.Write("input_trace_error",error.GetType().Name);}
            trace.Clear();
        }
        private ulong leftMove, rightMove, leftSelect, rightSelect;
        private ulong leftGrip, rightGrip, leftClick, rightClick;
        private ulong leftHaptic, rightHaptic;
        private ulong deleteKey,spaceKey,enterKey,ctrlKey;
        private EVRInputError lastHapticError;
        private bool initialized;
        private bool displayed;
        private readonly object surfaceGate=new object();
        private OverlayTexture texture;
        private int uploadedFrames;
        private readonly TrackedDevicePose_t[] poses = new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
        public bool Visible = true;
        public bool CaptureActive
        {
            get;
            private set;
        }
        public bool TrackingValid
        {
            get;
            private set;
        }
        public bool QuitRequested
        {
            get;
            private set;
        }
        public string Status = "Connecting to SteamVR...";
        private string previousStatus;
        private static void Check(EVROverlayError error, string operation)
        {
            if (error != EVROverlayError.None) throw new InvalidOperationException(operation + ": " + error);
        }
        private static void Check(EVRInputError error, string operation)
        {
            if (error != EVRInputError.None) throw new InvalidOperationException(operation + ": " + error);
        }
        internal static void CheckActionState(EVRInputError error,int activeSets)
        {
            if(activeSets==0&&error==EVRInputError.NoActiveActionSet)return;
            Check(error,"UpdateActionState");
        }
        internal static void UpdateActions(VRActiveActionSet_t[] sets)
        {
            CheckActionState(OpenVR.Input.UpdateActionState(sets,(uint)Marshal.SizeOf(typeof(VRActiveActionSet_t))),sets.Length);
        }
        private ulong Action(string path)
        {
            ulong value = 0;
            Check(OpenVR.Input.GetActionHandle(path, ref value), path);
            return value;
        }
        private static EVRApplicationError RegisterManifest()
        {
            // Old builds registered the manifest next to their binary. Remove only
            // that owned legacy registration before installing the per-user one.
            EVRApplicationError previousError=EVRApplicationError.None;
            var previousBinary=new System.Text.StringBuilder(4096);
            OpenVR.Applications.GetApplicationPropertyString(OverlayKey,EVRApplicationProperty.BinaryPath_String,previousBinary,4096,ref previousError);
            if(previousError==EVRApplicationError.None&&Path.IsPathRooted(previousBinary.ToString()))
            {
                string legacy=Path.Combine(Path.GetDirectoryName(previousBinary.ToString()),"app.vrmanifest");
                if(File.Exists(legacy))
                {
                    var json=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(legacy)) as System.Collections.Generic.Dictionary<string,object>;
                    object apps;
                    if(json!=null&&json.TryGetValue("applications",out apps))
                    {
                        var list=apps as object[];
                        var own=list!=null&&list.Length==1?list[0] as System.Collections.Generic.Dictionary<string,object>:null;
                        object key;
                        if(own!=null&&own.TryGetValue("app_key",out key)&&Object.Equals(key,OverlayKey))
                        {
                            var removed=OpenVR.Applications.RemoveApplicationManifest(legacy);
                            if(removed!=EVRApplicationError.None&&removed!=EVRApplicationError.NoManifest&&removed!=EVRApplicationError.InvalidManifest)throw new InvalidOperationException("Remove legacy keyboard registration: "+removed);
                        }
                    }
                }
            }
            bool changed;
            string path=AppManifest.Ensure(out changed);
            foreach(string directory in new[]{AppManifest.UserDirectory
#if !COMBINED
                ,PrototypeSettings.LegacyDirectory
#endif
            })
            {
            if(!Directory.Exists(directory))continue;
            foreach(string older in Directory.GetFiles(directory,"app*.vrmanifest"))
            {
                if(String.Equals(older,path,StringComparison.OrdinalIgnoreCase))continue;
                var removed=OpenVR.Applications.RemoveApplicationManifest(older);
                if(removed!=EVRApplicationError.None&&removed!=EVRApplicationError.NoManifest&&removed!=EVRApplicationError.InvalidManifest)throw new InvalidOperationException("Remove previous keyboard registration: "+removed);
            }
            }
            EVRApplicationError added=OpenVR.Applications.AddApplicationManifest(path,false);
            return added;
        }
        public static int EnableAutostart()
        {
            EVRInitError error=EVRInitError.None;
            OpenVR.Init(ref error,EVRApplicationType.VRApplication_Utility);
            if(error!=EVRInitError.None)throw new InvalidOperationException("SteamVR init: "+error);
            try
            {
                EVRApplicationError added=RegisterManifest();
                if(added!=EVRApplicationError.None)throw new InvalidOperationException("Register autostart manifest: "+added);
                EVRApplicationError enabled=OpenVR.Applications.SetApplicationAutoLaunch(OverlayKey,true);
                if(enabled!=EVRApplicationError.None||!OpenVR.Applications.GetApplicationAutoLaunch(OverlayKey))throw new InvalidOperationException("Enable autostart: "+enabled);
                AppLog.Write("autostart_enabled","SteamVR native auto-launch verified; starts hidden");
                return 0;
            }
            finally{OpenVR.Shutdown();}
        }
        public SteamVr(bool visible=true)
        {
            Visible=visible;
            try
            {
                EVRInitError error = EVRInitError.None;
                OpenVR.Init(ref error, EVRApplicationType.VRApplication_Utility);
                if(error!=EVRInitError.None)throw new InvalidOperationException("SteamVR registration init: "+error);
                try{var registration=RegisterManifest();if(registration!=EVRApplicationError.None)throw new InvalidOperationException("Register keyboard: "+registration);}
                finally{OpenVR.Shutdown();}
                OpenVR.Init(ref error, EVRApplicationType.VRApplication_Overlay);
                if (error != EVRInitError.None) throw new InvalidOperationException("SteamVR init: " + error);
                initialized = true;
                EVRApplicationError appError = RegisterManifest();
                if (appError != EVRApplicationError.None) throw new InvalidOperationException("Register temporary app: " + appError);
                appError=OpenVR.Applications.SetApplicationAutoLaunch(OverlayKey,true);
                if(appError!=EVRApplicationError.None||!OpenVR.Applications.GetApplicationAutoLaunch(OverlayKey))throw new InvalidOperationException("Enable requested SteamVR autostart: "+appError);
                appError = OpenVR.Applications.IdentifyApplication((uint)Process.GetCurrentProcess().Id, OverlayKey);
                if (appError != EVRApplicationError.None) throw new InvalidOperationException("Identify app: " + appError);
                string manifest = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "input", "actions.json");
                Check(OpenVR.Input.SetActionManifestPath(manifest), "SetActionManifestPath");
                Check(OpenVR.Input.GetActionSetHandle("/actions/typing", ref typingSet), "typing set");
                Check(OpenVR.Input.GetActionSetHandle("/actions/visibility",ref visibilitySet),"visibility set");
                leftMove = Action("/actions/typing/in/left_move");
                rightMove = Action("/actions/typing/in/right_move");
                leftSelect = Action("/actions/typing/in/left_select");
                rightSelect = Action("/actions/typing/in/right_select");
                leftGrip = Action("/actions/typing/in/left_numpad");
                rightGrip = Action("/actions/typing/in/right_flick");
                deleteKey=Action("/actions/typing/in/delete");
                spaceKey=Action("/actions/typing/in/space");
                enterKey=Action("/actions/typing/in/enter");
                ctrlKey=Action("/actions/typing/in/commands");
                leftClick = Action("/actions/visibility/in/left_click");
                rightClick = Action("/actions/visibility/in/right_click");
                leftHaptic = Action("/actions/typing/out/left_haptic");
                rightHaptic = Action("/actions/typing/out/right_haptic");
                EVRSettingsError settingError = EVRSettingsError.None;
                bool priorityAllowed = OpenVR.Settings.GetBool("steamvr", "globalActionSetPriority", ref settingError);
                if (settingError != EVRSettingsError.None || !priorityAllowed)
                throw new InvalidOperationException("SteamVR globalActionSetPriority is disabled or unavailable; typing capture cannot be requested safely.");
                Check(OpenVR.Overlay.CreateOverlay(OverlayKey, BuildInfo.AppName, ref overlay), "CreateOverlay");
                Check(OpenVR.Overlay.SetOverlaySortOrder(overlay,UInt32.MaxValue),"SetOverlaySortOrder");
                int adapter=-1;
                OpenVR.System.GetDXGIOutputInfo(ref adapter);
                texture=new OverlayTexture(adapter,Renderer.Width,Renderer.Height);
                AppLog.Write("texture_initialized","D3D11 persistent BGRA; adapter="+adapter);
                Check(OpenVR.Overlay.SetOverlayWidthInMeters(overlay, 0.42f*Renderer.Width/992), "SetOverlayWidthInMeters");
                OpenVR.System.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding,0,poses);
                TrackingValid=poses[0].bPoseIsValid&&poses[0].bDeviceIsConnected;
                if(TrackingValid)ResetPlacement();
                Check(OpenVR.Overlay.SetOverlayInputMethod(overlay, VROverlayInputMethod.None), "SetOverlayInputMethod");
                PresentOverlay(OpenVR.Overlay.IsDashboardVisible());
                AppLog.Write("vr_initialized", "GODAN manifest and fourteen action handles loaded; overlay=" + overlay);
            }
            catch
            {
                Dispose();
                throw;
            }
        }
        private VRActiveActionSet_t[] Sets(bool capture)
        {
            VRActiveActionSet_t visibility=new VRActiveActionSet_t{ulActionSet=visibilitySet,nPriority=OpenVR.k_nActionSetOverlayGlobalPriorityMin};
            return capture?new[]{new VRActiveActionSet_t{ulActionSet=typingSet,nPriority=OpenVR.k_nActionSetOverlayGlobalPriorityMin},visibility}:new[]{visibility};
        }
        private void ApplyPlacement()
        {
            Check(OpenVR.Overlay.SetOverlayWidthInMeters(overlay,scale.Width*Renderer.Width/992),"Resize overlay");
            HmdMatrix34_t transform=SurfacePose(placement.World,scale.Width).Native();
            Check(OpenVR.Overlay.SetOverlayTransformAbsolute(overlay,ETrackingUniverseOrigin.TrackingUniverseStanding,ref transform),"SetOverlayTransformAbsolute");
        }
        internal static Pose SurfacePose(Pose anchor)
        {
            return SurfacePose(anchor,.42f);
        }
        internal static Pose SurfacePose(Pose anchor,float width){return anchor.Multiply(Pose.Identity(-width*Renderer.LeftExtension/2/992));}
        internal void Resize(Pose controller,Pose head,bool held)
        {
            if(!held){scale.End();return;}
            if(!scale.Resizing)scale.Begin(controller,head);
            if(scale.Move(controller))ApplyPlacement();
        }
        private void PresentOverlay(bool dashboard)
        {
            bool show=Visible&&placement.Placed&&!dashboard;
            if(show==displayed)return;
            Check(show?OpenVR.Overlay.ShowOverlay(overlay):OpenVR.Overlay.HideOverlay(overlay),"PresentOverlay");
            displayed=show;
        }
        public void ResetPlacement()
        {
            if(!TrackingValid)return;
            scale.End();leftGesture.Update(false,false,false);
            placement.Place(Pose.From(poses[0].mDeviceToAbsoluteTracking));ApplyPlacement();
            AppLog.Write("placement","world anchor reset in front of HMD; normal width="+scale.Width.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+"m, distance=0.60m");
        }
        private static InputDigitalActionData_t Digital(ulong handle)
        {
            InputDigitalActionData_t data = new InputDigitalActionData_t();
            Check(OpenVR.Input.GetDigitalActionData(handle, ref data, (uint)Marshal.SizeOf(typeof(InputDigitalActionData_t)), 0), "GetDigitalActionData");
            return data;
        }
        private readonly System.Collections.Generic.Dictionary<ulong,string> lastAvailability=new System.Collections.Generic.Dictionary<ulong,string>();
        private HandInput Read(ulong move, ulong select, ulong grip, ulong click,TriggerLatch trigger)
        {
            InputAnalogActionData_t analog = new InputAnalogActionData_t();
            Check(OpenVR.Input.GetAnalogActionData(move, ref analog, (uint)Marshal.SizeOf(typeof(InputAnalogActionData_t)), 0), "GetAnalogActionData");
            InputAnalogActionData_t pressure=new InputAnalogActionData_t();
            Check(OpenVR.Input.GetAnalogActionData(select,ref pressure,(uint)Marshal.SizeOf(typeof(InputAnalogActionData_t)),0),"GetAnalogActionData trigger pressure");
            InputDigitalActionData_t gripData = Digital(grip), clickData = Digital(click);
            HandInput input = new HandInput(analog.x, analog.y, trigger.Update(pressure.x,pressure.bActive), gripData.bState, clickData.bState);
            input.NativeAge=analog.fUpdateTime;
            input.Available = analog.bActive && pressure.bActive && gripData.bActive && clickData.bActive;
            string availability=analog.bActive+"/"+pressure.bActive+"/"+gripData.bActive+"/"+clickData.bActive;
            string previous;if(!lastAvailability.TryGetValue(move,out previous)||previous!=availability){
                AppLog.Write("input_availability",move+" move/select/grip/click="+availability+"; system="+OpenVR.System.IsInputAvailable());lastAvailability[move]=availability;
            }
            return input;
        }
        public bool DashboardOpen
        {
            get;
            private set;
        }
        public bool Poll(Keyboard keyboard, double now)
        {
            VREvent_t ev = new VREvent_t();
            while (OpenVR.System.PollNextEvent(ref ev, (uint)Marshal.SizeOf(typeof(VREvent_t))))
            if (ev.eventType == (uint)EVREventType.VREvent_Quit)
            {
                QuitRequested = true;
                OpenVR.System.AcknowledgeQuit_Exiting();
            }
            OpenVR.System.GetDeviceToAbsoluteTrackingPose(ETrackingUniverseOrigin.TrackingUniverseStanding, 0, poses);
            TrackingValid = poses[0].bPoseIsValid && poses[0].bDeviceIsConnected;
            bool dashboard = OpenVR.Overlay.IsDashboardVisible();
            DashboardOpen = dashboard;
            if(TrackingValid&&!placement.Placed)
            {
                ResetPlacement();
            }
            PresentOverlay(dashboard);
            bool capture = Visible && TrackingValid && !dashboard && !QuitRequested;
            // allowed intentionally omits TrackingValid so the show/hide chord and controller
            // inputs keep working before HMD tracking is established; capture still needs it.
            bool allowed=!dashboard&&!QuitRequested;
            UpdateActions(allowed?Sets(capture):new VRActiveActionSet_t[0]);
            CaptureActive = false;
            InputDigitalActionData_t lc=allowed?Digital(leftClick):new InputDigitalActionData_t(),rc=allowed?Digital(rightClick):new InputDigitalActionData_t();
            if(visibilityChord.Update(lc.bState,rc.bState,allowed&&lc.bActive&&rc.bActive))
            {
                rightGesture.Update(false,false,false);leftGesture.Update(false,false,false);scale.End();placement.End();
                SetVisible(!Visible,keyboard);return true;
            }
            bool wasDragging=rightGesture.Dragging;
            bool wasResizing=leftGesture.Dragging;
            InputDigitalActionData_t grip=capture?Digital(rightGrip):new InputDigitalActionData_t();
            InputDigitalActionData_t leftHeld=capture?Digital(leftGrip):new InputDigitalActionData_t();
            leftGesture.Update(lc.bState,leftHeld.bState,!keyboard.Menu.Open&&capture&&lc.bActive&&leftHeld.bActive&&!rc.bState);
            rightGesture.Update(rc.bState,grip.bState,!keyboard.Menu.Open&&capture&&rc.bActive&&grip.bActive&&!lc.bState&&!leftGesture.Dragging);
            if(!leftGesture.Dragging)scale.End();
            if(!rightGesture.Dragging)placement.End();
            bool changed = false;
            int beforeLeft=keyboard.Left.Index,beforeRight=keyboard.Right.Index;
            HandInput left = new HandInput(), right = new HandInput();
            if (capture)
            {
                left = Read(leftMove, leftSelect, leftGrip, leftClick,leftTrigger);
                right = Read(rightMove, rightSelect, rightGrip, rightClick,rightTrigger);
                left.Button1=OptionalButton(deleteKey);
                left.Button2=OptionalButton(spaceKey);
                right.Button1=OptionalButton(enterKey);
                right.Button2=OptionalButton(ctrlKey);
                if(!left.Available||!right.Available)
                {
                    leftGesture.Update(false,false,false);scale.End();
                    keyboard.Suspend();
                    leftTrigger.Reset();rightTrigger.Reset();
                    UpdateActions(Sets(false));
                }
                else
                {
                    CaptureActive=true;
                    if(leftGesture.Dragging||wasResizing)
                    {
                        keyboard.Suspend();leftTrigger.Reset();rightTrigger.Reset();CaptureActive=false;
                        uint device=OpenVR.System.GetTrackedDeviceIndexForControllerRole(ETrackedControllerRole.LeftHand);
                        bool valid=device<poses.Length&&poses[device].bPoseIsValid&&poses[device].bDeviceIsConnected;
                        if(leftGesture.Dragging&&valid)
                        {
                            Pose controller=Pose.From(poses[device].mDeviceToAbsoluteTracking);
                            Resize(controller,Pose.From(poses[0].mDeviceToAbsoluteTracking),true);
                        }
                        else if(leftGesture.Dragging){scale.End();leftGesture.Update(false,false,false);}
                        changed=true;
                    }
                    else if(rightGesture.Dragging||wasDragging)
                    {
                        keyboard.Suspend();
                        leftTrigger.Reset();rightTrigger.Reset();
                        uint device=OpenVR.System.GetTrackedDeviceIndexForControllerRole(ETrackedControllerRole.RightHand);
                        bool valid=device<poses.Length&&poses[device].bPoseIsValid&&poses[device].bDeviceIsConnected;
                        if(rightGesture.Dragging&&valid)
                        {
                            Pose controller=Pose.From(poses[device].mDeviceToAbsoluteTracking);
                            if(!placement.Grabbing)placement.Begin(controller);
                            placement.Move(controller);ApplyPlacement();
                        }
                        else if(rightGesture.Dragging)placement.End();
                        if(rightGesture.Dragging||wasDragging)CaptureActive=false;
                        changed=true;
                    }
                    else changed |= keyboard.Update(left, right, now);
                    if (!keyboard.HideRequested)
                    {
                        if (keyboard.LeftPulse) Pulse(leftHaptic,keyboard.Preferences.Amplitude);
                        if (keyboard.RightPulse) Pulse(rightHaptic,keyboard.Preferences.Amplitude);
                    }
                    if (keyboard.TakeHideRequest())
                    {
                        SetVisible(false, keyboard);
                        capture = false;
                        changed = true;
                    }
                }
            }
            else {keyboard.Suspend();leftTrigger.Reset();rightTrigger.Reset();}
            if(Visible)PipelineTrace.Record(1,0,keyboard.Left.Index,keyboard.Right.Index,left.X,left.Y,right.X,right.Y,left.NativeAge,right.NativeAge);
            if(Visible&&navigationTrace!=null)navigationTrace.Record(now,left,right,beforeLeft,beforeRight,keyboard,(capture?1:0)|(CaptureActive?2:0)|(rightGesture.Dragging?4:0)|(TrackingValid?8:0)|(dashboard?16:0));
            if(Visible&&trace!=null)
            {
                int flags=(left.Select?1:0)|(right.Select?2:0)|(left.Available?4:0)|(right.Available?8:0)|(CaptureActive?16:0)|(keyboard.LeftPulse?32:0)|(keyboard.RightPulse?64:0)|(rightGesture.Dragging?128:0);
                trace.Record(now,leftTrigger.Pressure,rightTrigger.Pressure,flags);
            }
            Status = !Visible ? "Hidden - press L3 + R3 to show" :
            dashboard ? "Paused while SteamVR dashboard is open" :
            !TrackingValid ? "Waiting for HMD tracking - input capture released" :
            !(left.Available && right.Available) ? "Waiting for both controllers / input bindings" :
            leftGesture.Dragging?"Resizing keyboard - release L3 or left grip to place":
            rightGesture.Dragging?"Moving keyboard - release R3 to place":
            "Typing to foreground app - L3 Shift / R3 + right grip to move";
            if (Status != previousStatus)
            {
                AppLog.Write("vr_state", Status);
                previousStatus = Status;
                changed = true;
            }
            return changed;
        }
        private static bool OptionalButton(ulong action)
        {
            InputDigitalActionData_t d=Digital(action);
            return d.bActive&&d.bState;
        }
        private void Pulse(ulong action,float amplitude)
        {
            if(amplitude<=0)return;
            EVRInputError error = OpenVR.Input.TriggerHapticVibrationAction(action, 0, 0.020f, 150f, amplitude, 0);
            if (error != EVRInputError.None && error != lastHapticError) AppLog.Write("haptic_error", error.ToString());
            lastHapticError = error;
        }
        public void SetVisible(bool visible, Keyboard keyboard)
        {
            if(!visible)keyboard.ResetSymbolPanel();
            keyboard.Suspend();
            leftTrigger.Reset();rightTrigger.Reset();
            placement.End();
            scale.End();leftGesture.Update(false,false,false);
            // Showing the keyboard re-places it in front of where the user is currently
            // looking, so it never comes back at a stale world position.
            if(visible)placement.Clear();
            Visible = visible;
            PresentOverlay(OpenVR.Overlay.IsDashboardVisible());
            // Release immediately, without waiting for the next desktop timer tick.
            CaptureActive = false;
            UpdateActions(Sets(false));
            AppLog.Write("visibility", visible ? "shown" : "hidden; capture released");
            if(!visible)SaveTrace();else if(trace!=null)trace.Clear();
        }
        public void Upload(Bitmap bitmap)
        {
            lock(surfaceGate)
            {
            if(!initialized||texture==null)return;
            Texture_t frame=new Texture_t{handle=texture.Upload(bitmap),eType=ETextureType.DirectX,eColorSpace=EColorSpace.Gamma};
            Check(OpenVR.Overlay.SetOverlayTexture(overlay,ref frame),"SetOverlayTexture");
            uploadedFrames++;
            if(uploadedFrames==1||uploadedFrames%300==0)AppLog.Write("texture_frames",uploadedFrames.ToString());
            }
        }
        public void VerifyRuntimeSurface(bool requireVisible=true)
        {
            foreach(ulong action in new[]{leftSelect,rightSelect})
            {
                InputAnalogActionData_t pressure=new InputAnalogActionData_t();
                Check(OpenVR.Input.GetAnalogActionData(action,ref pressure,(uint)Marshal.SizeOf(typeof(InputAnalogActionData_t)),0),"verify scalar trigger action");
            }
            if (requireVisible&&!OpenVR.Overlay.IsOverlayVisible(overlay)) throw new Exception("Overlay did not become visible.");
            uint order=0;Check(OpenVR.Overlay.GetOverlaySortOrder(overlay,ref order),"read overlay order");
            if(order!=UInt32.MaxValue)throw new Exception("Keyboard overlay is not configured in front.");
            ETrackingUniverseOrigin origin=ETrackingUniverseOrigin.TrackingUniverseSeated;
            HmdMatrix34_t transform = new HmdMatrix34_t();
            Check(OpenVR.Overlay.GetOverlayTransformAbsolute(overlay,ref origin,ref transform),"read world transform");
            if(origin!=ETrackingUniverseOrigin.TrackingUniverseStanding||!placement.Placed)throw new Exception("Overlay world anchor mismatch.");
            Pose actual=Pose.From(transform),expected=SurfacePose(placement.World,scale.Width);for(int i=0;i<12;i++)if(Math.Abs(actual.M[i]-expected.M[i])>.001f)throw new Exception("Overlay world pose mismatch.");
            uint width = 0, height = 0;
            Check(OpenVR.Overlay.GetOverlayTextureSize(overlay,ref width,ref height),"GetOverlayTextureSize");
            if (width != Renderer.Width || height != Renderer.Height) throw new Exception("Runtime texture dimensions mismatch: " + width + "x" + height);
            AppLog.Write("surface_verified", width + "x" + height + "; world transform verified");
        }
        public void Dispose()
        {
            lock(surfaceGate)
            {
            if (!initialized) return;
            try
            {
                if (typingSet != 0)
                OpenVR.Input.UpdateActionState(new VRActiveActionSet_t[0], (uint)Marshal.SizeOf(typeof(VRActiveActionSet_t)));
                if (overlay != 0) OpenVR.Overlay.DestroyOverlay(overlay);
                SaveTrace();
            }
            finally
            {
                OpenVR.Shutdown();
                if(texture!=null){texture.Dispose();texture=null;}
                initialized = false;
                CaptureActive = false;
            }
            }
        }
    }
}




