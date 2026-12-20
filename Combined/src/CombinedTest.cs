using System;
using System.IO;
namespace StickKeyboard
{
    internal static class CombinedTest
    {
        static void Check(bool value){if(!value)throw new Exception("Layout switch failed");}
        static readonly HandInput Idle=new HandInput(0,0,false),Grip=new HandInput(0,0,false,true),
            Press=new HandInput(0,0,true),Next=new HandInput(1,0,false);
        static void Switch(Keyboard k,double t)
        {
            k.Update(Idle,Idle,t);
            k.Update(Grip,Grip,t+.1);
            k.Update(Grip,Grip,t+.7);
            Check(k.Menu.Open);
            k.Update(Idle,Idle,t+.8);
            k.Update(Idle,Next,t+.9);
            k.Update(Idle,Idle,t+1);
            k.Update(Press,Idle,t+1.1);
            k.Update(Idle,Idle,t+1.2);
            k.Update(Idle,Grip,t+1.3);
            k.Update(Idle,Idle,t+1.4);
            k.Update(Idle,Idle,t+1.5);
            Check(!k.Menu.Open);
        }
        public static void Run()
        {
            var k=new Keyboard();
            k.Update(Idle,Idle,0);k.Update(Press,Idle,.1);
            Check(k.Text=="a");
            Switch(k,1);
            Check(k.Preferences.UseRow&&k.Text=="a");
            k.Update(Press,Idle,3);k.Update(Idle,Idle,3.1);
            k.Update(Idle,new HandInput(0,1,false,true),3.2);
            Check(k.Text=="afi");
            k.Update(Idle,Idle,3.3);
            var combo=new HandInput(0,0,true,true);
            k.Update(combo,Idle,3.4);k.Update(combo,Idle,3.475);
            Check(k.Layer==1);
            var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
            try{k.Preferences.Save(path);Check(PrototypeSettings.Load(path).UseRow);}
            finally{File.Delete(path);}
            Switch(k,4);
            k.Update(Idle,Press,6);
            Check(!k.Preferences.UseRow&&k.Text=="afik");
        }
        public static void Previews(string root)
        {
            var k=new Keyboard();
            Switch(k,1);
            using(var b=Renderer.Draw(k.RenderSnapshot(),null,true))b.Save(Path.Combine(root,"artifacts","combined-row.png"));
            k.Update(Grip,Grip,4);k.Update(Grip,Grip,4.6);
            using(var b=Renderer.Draw(k.RenderSnapshot(),null,true))b.Save(Path.Combine(root,"artifacts","combined-menu.png"));
        }
    }
}
