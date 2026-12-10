using System.Drawing;
using Microsoft.Win32;
namespace StickKeyboard {
 // Color values reference the current Meltype-Android MobileStyle/GodanFeedback.
 internal static class VisualStyle {
  internal static KeyboardTheme Theme=KeyboardTheme.Dark;
  private static bool systemDark=ReadSystemDark();
  internal static bool Dark {get{return Theme==KeyboardTheme.System?systemDark:Theme==KeyboardTheme.Dark;}}
  private static bool ReadSystemDark(){try{using(RegistryKey key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))return key!=null&&(int)key.GetValue("AppsUseLightTheme",1)==0;}catch{return true;}}
  internal static bool RefreshSystemTheme(){bool next=ReadSystemDark();bool changed=next!=systemDark;systemDark=next;return changed;}
  private static Color C(int dr,int dg,int db,int lr,int lg,int lb){return Dark?Color.FromArgb(dr,dg,db):Color.FromArgb(lr,lg,lb);}
  internal static Color Page {get{return C(22,24,27,255,255,255);}}
  internal static Color Keyboard {get{return C(27,29,33,210,213,219);}}
  internal static Color Key {get{return C(43,46,51,255,255,255);}}
  internal static Color Function {get{return C(35,38,42,234,235,237);}}
  internal static Color Stroke {get{return C(58,62,68,215,216,218);}}
  internal static Color Field {get{return C(34,37,42,255,255,255);}}
  internal static Color Ink {get{return C(232,234,237,32,32,32);}}
  internal static Color Muted {get{return C(168,176,185,93,111,124);}}
  internal static readonly Color Flick=Color.FromArgb(128,203,196);
  internal static readonly Color Popup=Color.FromArgb(60,71,76);
 }
}

