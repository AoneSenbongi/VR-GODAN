# GODAN VR keyboard specification

Updated 2026-11-28 JST. Build 20261128-osc1. Windows x64/.NET Framework/OpenVR.
Scope: this standalone prototype only; no Android/Windows IME changes or publication.

## Keyboard and display

- Meltype Android GODAN visual reference: flat key grid, left/right cursor outlines,
  always-visible consonant flick legends and selected candidate inside its key.
- VR canvas 1184x494 (192px transparent left extension when numpad is closed): keys, modifier status and exceptional connection/capture status.
  No title, text editor, help/footer/build label or floating flick popup on VR surface.
  Approved exception: VRChat kana chat mode reuses the notice line for the pending
  romaji buffer and its character count (see VRChat delivery).
  Desktop has an 88px local editor (1184x582); PC settings are collapsed behind 設定.
- Normal visible-region width .42m (full extended texture .5013m), initially .60m forward/.15m below HMD with yaw-only orientation.
  World/standing space anchor; later head motion does not move it. Not VRChat-world
  attachment. Hold R3+right grip to move/rotate with preserved controller offset.
- System/light/dark themes and punctuation choices remain persistent in per-user settings.
  Triple punctuation replaces two characters locally. Windows requires the same focused control and a verified matching suffix in a standard Edit field. Otherwise type normally.

## Selection and input

- Left vowels A/I/U/E/O; right K/H,S/M,T/Y,N/R,Esc/W. Esc is selectable below N. Kana size key is removed by user decision; English Caps is in Commands.
- Navigation is cardinal adjacent steps, .55 engagement/.30 neutral. Initial cardinal direction stays latched until neutral.
  Left-stick navigation favors vertical movement: horizontal requires |X| >= 1.4 × |Y|.
  Repeat after 320ms, then 110ms; no catch-up. Wrap across each hand/panel domain,
  skipping absent/duplicate span cells. Right side controls remain available during numpad mode.
- Triggers insert selected keys. Scalar latch: first .45, neutral <=.20; .10 peak
  fall releases, .10 valley rise re-presses (minimum .30). Reset requires neutral.
- Right grip+right stick flick: engage .35, neutral .30, axis hysteresis .08.
  Already-ready cursor accepts grip+deflection in same sample; startup/capture loss
  still requires neutral. Commit when returning to neutral while gripping; early
  grip release cancels. No vowel or numeric down-flicks.
- Y left inserts (), W left inserts 「」 in one batch, with caret inside. This follows
  Meltype Android godan-prototype-20261029/android/Meltype.Android.Core/GodanKeyboard.cs.
  Y/W right remain unassigned per user correction (do not add ; or backslash there).
- Remaining existing letter/punctuation flicks retained: K up Q/right G, H up F/left P/
  right B, S up J/right Z, M up L/right -, T up C/right D, Y up X, W up V,
  R up ?/left configured period/right !/down configured comma.
- Left grip holds large 789/456/123/wide-0/decimal numpad, restoring prior left selection.
- Left-side Ctrl/Left/Symbols/Shift/IME, right-side Backspace/Right/Space/tall Enter.
  Five symbols pages contain all 32 US ASCII punctuation characters and Japanese
  punctuation/…/‥. Next wraps to page one. Holding right grip on any symbol page
  opens Commands (Esc/Tab/Alt/Win/editing); Win takes the former CapsLock slot,
  and CapsLock is operated by double-tapping Shift. Releasing restores the active symbol page,
  retaining access after B reassignment. Left 英字 returns from either panel to letters.
- X Backspace, Y Space, A Enter, B Ctrl. Backspace held repeat .45s then .08s.
- L3 and R3 Shift, right B Ctrl: immediately active while down. Short release <300ms
  without input latches next input only; holding >=300ms or using while down leaves
  no latch on release. Holding applies across repeated inputs. On-screen Shift/Ctrl/Alt
  remain one-shot; case persists. Startup-held buttons require release.
- Both stick clicks override typing and toggle shown/hidden, requiring both released
  to rearm. R3+right grip grab also overrides Shift/input. Hide/grab/capture loss resets
  modifiers, pending flick and triggers. Hidden action set reserves only stick clicks.
- Actual accepted insertion/operation pulses its hand (20ms,150Hz,.35); movement silent.
  Suppressed/rejected input has no pulse.

## Foreground Windows delivery

- Send automatically to current foreground Windows app/field, including an app shown
  by XSOverlay. Never activate/elevate the target or retry a partial send. Reject self.
- Identity pinned with SYNCHRONIZE process handle; validate HWND/PID/thread/focus/alive
  at delivery. Between emissions only cheap foreground HWND checks. No repeated process
  start-time lookup on input polling path. Physical modifiers block boundedly; previously
  queued owned modifier releases may be awaited for at most 30ms.
- Letters/digits/edit/shortcut keys use native VKs. ASCII punctuation uses target-thread
  VkKeyScanEx mapping and Shift, not Unicode packets (including !/? and parentheses).
- Special Japanese punctuation queries target focus default IME window open status
  with bounded 1ms WM_IME_CONTROL. In open mode send native sequences: … z., ‥ z,,
  「」 [], 『』 z[/z], Japanese period native period. Otherwise explicit
  Japanese characters use Unicode. Paired brackets send both plus Left in one batch.
  Do not force Enter, change user's IME, or rewrite composition cross-process.
- Half/full-width key emits VK_KANJI. Selected Windows IME owns conversion/composition;
  Meltype engine is not embedded/installed. Per-IME composition is a physical check.
- No native XSOverlay keyboard replacement/provider or WebView-specific integration.
  Focus-check/send race and same-window manual caret changes remain limitations.

Retry a failed auto-focus request up to three times at 250 ms while chat remains open. Stop if the user changes foreground.

## VRChat kana chat delivery (2026-11-28)

- PC settings add 送信先 with two targets: Windows (IME, default) and VRChat (かな送信).
  Manual selection is persisted. Chatbox detection can temporarily override the live
  route without overwriting that preference. Route changes take effect before the next
  input. Detection continues while visible. Three consecutive valid misses switch
  back to Windows while keeping the keyboard visible. Failed captures do not count.
  The target is a persisted PrototypeSettings.SendTarget; switching stops the foreground
  session, suspends the keyboard and clears the pending buffer. Only the PC window offers
  the switch; no on-overlay toggle.
- VRChat mode routes keys into the local text buffer (romaji accumulation, Backspace,
  Undo, pair brackets with inner caret, Space as a literal space). Enter commits the
  whole buffer: straight romaji-to-kana conversion (no dictionary, no kanji; unknown
  sequences, uppercase and symbols pass through), then one OSC datagram to
  /chatbox/input 127.0.0.1:9000 with send-immediately=false and notification=false.
  The user reviews and sends the text in VRChat's input UI.
  The commit callback clears the buffer, then requests a hide so controllers return to
  the game (2026-11-28). Empty buffers never send.
- ImeToggle stays ignored in VRChat mode. Opening the VRChat chatbox from inside the
  keyboard was withdrawn by the user (2026-11-28): at that point the keyboard is not
  in use yet, so a key on it cannot be the opener.
- Buffer limit is 144 characters (VRChat chatbox limit); overflow appends are rejected.
  The notice line shows the buffer tail and count/144; this is the single approved
  VR-surface text display.
- Optional idle auto-hide (設定 無操作で隠す, values 0/5/10/20/30/60/120s, default 5s):
  while visible, no keyboard activity for the chosen time hides the overlay. Activity
  is any changed VR poll tick; toggling resets the timer.
- Experimental chatbox detection (設定 チャットボックス検出で自動表示, default off):
  ChatboxWatch captures the SteamVR "VRビュー" mirror window (vrmonitor; opened from the
  status-window menu → VRビューを表示, persisted as steamvr.showMirrorView) every 500ms —
  the VRChat desktop view never contains HMD-side UI, so the composited headset frame is
  the only surface with the chatbox entry UI. Detection is shape matching anchored on the
  entry UI's teal-green send button: teal clusters (deep green gap g-r>120, blue tint
  b>g-100) become candidate placements, and the best luminance MAD score of the template
  (a user-cropped PNG, %LOCALAPPDATA%\VR GODAN\chatbox-template.png,
  regenerated via --capture-chatbox-template when UI scale or placement changes) decides.
  Calibration on live captures: open 0.82 with the trimmed 250x68 template (0.77 before
  trimming), lime-video world 0.48, closed = no anchor; a plain color-count detection
  misfired on worlds with similar greens and was replaced. False positives in more worlds
  raised the open threshold from 0.60 to 0.70 (release below 0.65).
  Matching continues while visible. Each capture window must first yield three
  consecutive valid misses below the release threshold before automatic opening is armed.
  Two hits at >= 0.86 open the keyboard for Windows input. Enter is suppressed
  while the chat field is detected so the user submits in VRChat. Three valid
  misses clear the chat state without hiding the keyboard.
  On detection, request foreground focus once for VRChat. When the keyboard is
  hidden, restore the
  previous window only if VRChat still owns foreground focus.
  If the direct request is denied, retry using a temporary attachment to the
  foreground input queue and verify the foreground window afterward.
  Occlusion can still cause misses. Match scores are logged as chatbox_detect
  VRChat input falls back to Windows after 60 seconds without text input or
  10 minutes in VRChat mode. An unchanged open detection does not re-select VRChat.
  lines for threshold tuning. Sending hides the keyboard only when the
  chatbox is closed, so consecutive chats keep it up. No template or mirror window
  leaves the feature idle. It never runs outside a visible VR instance. Reliability in
  more worlds and with changed UI scale is a physical-check item.
- OSC 1.0 wire format: address /chatbox/input, typetag ,sFF, UTF-8 string, four-byte
  alignment. UDP is fire-and-forget; no delivery acknowledgement exists. Send failures
  are logged and keep the buffer.
- Foreground Windows delivery (the section above) remains the default and unchanged.

## Runtime and validation

- Action sets activate without HMD tracking: the allowed condition omits TrackingValid
  (2026-11-28), so L3+R3 visibility and controller polling work before tracking is
  established. Key capture still requires valid tracking; the notice line shows the
  wait state while it is missing.
- Persistent GPU D3D11 BGRA texture via SetOverlayTexture; never recurring SetOverlayRaw.
  Bitmap drawing AND GPU upload run on worker, lifetime locked separately from input.
  Coalesced native 4ms input messages, immediate PC key edges; changed frames <=90fps,
  plus unchanged VR-frame upload30Hz. Idle uploads do not repaint the PC PictureBox.
- Highest ordinary overlay order; dashboard pauses/hides. SteamVR auto-launch starts
  hidden. If the SteamVR runtime is not ready at the first auto-launch connection, retry
  hidden every two seconds for up to30 seconds; per-user single instance; repeated launch
  shows existing. The VR host exits on the SteamVR quit event or when a previously
  observed vrserver process is no longer running. Show/Hide/QueryState
  pipe retained. Pressure trace opt-in --trace-input; bounded ring, no character content.
- Previous physical rapid-input fix was user-confirmed. Current changes need physical
  ergonomic/per-IME checks; synthetic replay/build/hidden runtime do not establish those.
- Required local checks: core regression, actual desktop event loop, isolated foreground
  target input, hidden real OpenVR connection/texture/placement. Never stop user SteamVR
  for null-HMD tests. See docs/CURRENT_STATE.md and artifacts for current evidence.

## Portability and current decisions

- Immediate per-key foreground output remains mandatory for the Windows target. No
  kana-size rewrite, or patched Meltype prerequisite. Existing voiced letter flicks stay.
  The VRChat kana chat target is the one approved buffer mode (see VRChat delivery);
  it never touches the Windows/IME path.
- Normal-grid case slot is now Esc; English Caps remains in Commands.
- Runtime registration uses a per-install-path manifest under LOCALAPPDATA/VR GODAN. Only owned old registrations are removed. Utility connection
  registers first, then reconnects as Overlay so SteamVR sees updated binary/action paths.
  OpenVR application-property strings are decoded as UTF-8, including Japanese paths.
- Normal logs/settings are per-user, not written into the installation folder.
  Package.ps1 includes the two exes, native DLLs, input files, OpenVR license and guide.
- Continuous refresh is implemented; physical comparison is postponed by the user.
  Do not claim the display regression or rapid navigation physically accepted.

## Fixed right-hand numpad layout (2026-11-04)

Numpad expands one192px column left of the normal layout. Right consonants, symbols, Commands and side operations keep their bounds and selection across left-grip transitions. Reserve a transparent192px left margin in the persistent1184x494 surface; normal visible grid remains its previous physical size/position. Set physical width to0.42*1184/992m and shift the texture centre left by0.42*96/992m in overlay-local coordinates. This avoids texture recreation and mode-dependent world transforms.


## Controller resize (2026-11-04)

Hold L3+left grip to resize while visible. Capture the left-controller position, current width and HMD forward direction at gesture start. Project displacement onto that fixed direction; outward increases, toward the user decreases. Width=startWidth*2^(depth/0.30m), clamped to0.15..1.00m for normal visible grid. Release either to retain size. Ignore sideways/upward movement. Preserve world anchor, aspect ratio and transparent-left compensation; no texture resize or settings persistence. L3+R3 visibility has priority, resize suppresses typing/Shift/numpad and right-hand grab; capture/tracking loss cancels and requires click release.


## IME punctuation investigation (2026-11-04)

Real TSF composition probe confirmed Meltype keeps !/?/ellipsis in active typing, but after explicit Space it commits the prior text. Pair+Left then continued typing also commits the prior composition. Microsoft IME exposed an independent sender bug: Left without KEYEVENTF_EXTENDEDKEY may be read as numpad4. Mark arrow down/up as extended. Do not claim z. is universal: this PC's Microsoft IME produces fullwidth z+period. Product IME-side changes await user scope choice; do not silently alter installed IME or buffer VR text.


User correction: Meltype's commit on bracket continuation is expected and must remain.
The previous interpretation as a defect is withdrawn; no IME/caret behavior change.

## Symbol-panel left-hand stability (2026-11-04)

Opening five symbol pages, Commands and returning to letters must preserve left geometry, selection and hit testing, for vowels/side controls and large numpad. The Symbols label changes to 英字 intentionally. Commands are drawn and hit-tested only at PanelBounds; obsolete command Key.Bounds must never intercept left controls. Rendering/selection were stable; invisible old command hitboxes incorrectly overlapped Ctrl/Left/Shift on Commands page.


## Naming and inactive input pause (2026-11-04)

User rejects MeltypeVR naming: the application uses the PC's selected IME. Use Stick Keyboard for window title, SteamVR registration/overlay name, guides and ZIP. Copy legacy settings and chat template if missing. Keep existing IPC identifiers for settings and running-instance compatibility; these are legacy identifiers, not branding. Intentional UpdateActionState with zero sets during tracking loss/dashboard pause may return NoActiveActionSet and must not disconnect the overlay. Retain errors for nonempty requests or other failures. Verify actual SteamVR overlay existence/visibility rather than only requested shown state.


## Double-tap Shift Caps Lock (2026-11-04)

Keep Shift highlighted throughout Caps Lock. Show the lit Shift indicator in the left header while the large numpad covers Shift.

Two unused short taps of the same Shift control (L3, R3, or on-screen Shift) within350ms between releases toggle Caps Lock and clear one-shot Shift. While Caps Lock is active, one unused short Shift tap turns it off without leaving one-shot Shift. Single-tap/hold behavior remains. Different Shift controls do not form a pair. Input, Ctrl/Alt, grip use, long holds, hide/capture loss reset the double-tap candidate; L3+R3 show/hide and grip+click manipulation retain priority. Caps Lock is indicated using the existing CAPS status. No IME-side changes.


- Windows sends 、 and ， as physical comma regardless of IME status. The IME selects the glyph.

## VR settings
Hold both grips at rest for 500 ms. Release both before navigation. Vertical selects, horizontal previews, trigger saves, grip cancels the pending edit and returns. Keep input and auto-hide suspended in the menu.
