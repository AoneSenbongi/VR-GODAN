using System;
using System.IO;
using System.Web.Script.Serialization;
namespace StickKeyboard {
 internal enum KeyboardTheme { System, Light, Dark }
 internal sealed class PrototypeSettings {
  public KeyboardTheme Theme=KeyboardTheme.System;
  public string Comma="，",Period="．";
  public string SendTarget="Windows";
  public int IdleHideSeconds=5;
  public bool AutoShowChatbox=false;
   public int Haptics=2,Flick=1,Speed=1;
   public int Vertical=1;
#if COMBINED
   public bool UseRow;
   public int HoldMs=75;
   internal static readonly int[] HoldOptions={30,45,60,75,90,100,125,150,200,250,300,400,500};
#endif
   internal double RepeatSeconds {get{return Speed==0?.16:Speed==2?.075:.11;}}
   internal float Amplitude {get{return Haptics==0?0:Haptics==1?.16f:Haptics==3?.65f:.35f;}}
   internal PrototypeSettings Copy(){return (PrototypeSettings)MemberwiseClone();}
  internal static readonly string[] Commas={"、","，",","},Periods={"。","．","."},SendTargets={"Windows","Vrchat"};
  internal static string LegacyDirectory {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MeltypeVR","StickKeyboardPrototype");}}
  internal static void ImportLegacy(string source,string destination){
   foreach(string name in new[]{"settings.json","chatbox-template.png"}){
    string old=Path.Combine(source,name),current=Path.Combine(destination,name);
    if(!File.Exists(old)||File.Exists(current))continue;
    Directory.CreateDirectory(destination);
    File.Copy(old,current,false);
   }
  }
  internal static string UserPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),BuildInfo.AppName,"settings.json");}}
  public static PrototypeSettings Load(string path){
   try{if(File.Exists(path)){PrototypeSettings p=new JavaScriptSerializer().Deserialize<PrototypeSettings>(File.ReadAllText(path));if(p!=null&&Enum.IsDefined(typeof(KeyboardTheme),p.Theme)&&Array.IndexOf(Commas,p.Comma)>=0&&Array.IndexOf(Periods,p.Period)>=0){
    if(Array.IndexOf(SendTargets,p.SendTarget)<0)p.SendTarget="Windows"; // settings written before the VRChat mode
    if(p.IdleHideSeconds<0||p.IdleHideSeconds>360)p.IdleHideSeconds=5;
    if(p.Haptics<0||p.Haptics>3)p.Haptics=2;
     if(p.Flick<0||p.Flick>2)p.Flick=1;
     if(p.Speed<0||p.Speed>2)p.Speed=1;
     if(p.Vertical<0||p.Vertical>2)p.Vertical=1;
 #if COMBINED
    if(Array.IndexOf(HoldOptions,p.HoldMs)<0)p.HoldMs=75;
#endif
    return p;}}}
   catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
   return new PrototypeSettings();
  }
  public void Save(string path){
   Directory.CreateDirectory(Path.GetDirectoryName(path));string temporary=path+".tmp";
   File.WriteAllText(temporary,new JavaScriptSerializer().Serialize(this));
   if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
  }
 }
}
