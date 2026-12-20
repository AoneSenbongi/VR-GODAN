using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace StickKeyboard
{
    internal static class AppManifest
    {
        internal static string UserDirectory{get{return Path.GetDirectoryName(PrototypeSettings.UserPath);}}
        internal static string Ensure(out bool changed){ using(var hash=System.Security.Cryptography.SHA256.Create()){string id=BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(AppDomain.CurrentDomain.BaseDirectory.ToUpperInvariant()))).Replace("-","").Substring(0,16);return WriteFor(AppDomain.CurrentDomain.BaseDirectory,Path.Combine(UserDirectory,"app-"+id+".vrmanifest"),out changed);} }
        internal static string WriteFor(string directory,string path)
        {
            bool changed;return WriteFor(directory,path,out changed);
        }
        private static string WriteFor(string directory,string path,out bool changed)
        {
            string root=Path.GetFullPath(directory),binary=Path.Combine(root,BuildInfo.Binary),input=Path.Combine(root,"input","actions.json");
            if(!File.Exists(binary)||!File.Exists(input))throw new FileNotFoundException("Keyboard executable or input files missing. Keep the extracted package together.");
            var application=new Dictionary<string,object>{{"app_key",SteamVr.OverlayKey},{"launch_type","binary"},{"binary_path_windows",binary},{"action_manifest_path",input},{"arguments","--start-hidden"},{"is_dashboard_overlay",true},{"strings",new Dictionary<string,object>{{"en_us",new Dictionary<string,object>{{"name",BuildInfo.AppName}}}}}};
            string json=new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"applications",new[]{application}}});
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            changed=!File.Exists(path)||File.ReadAllText(path)!=json;
            if(!changed)return path;
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temporary,json);
            if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
            return path;
        }
    }
}


