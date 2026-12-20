using System;
namespace StickKeyboard
{
    internal static class SelfTests
    {
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
        public static int Previews(string dir)
        {
            var panel=new Keyboard();
            var hold=new HandInput(0,0,false,true);
            panel.Update(hold,hold,0);panel.Update(hold,hold,.51);
            panel.Update(new HandInput(0,0,false),new HandInput(0,0,false),.6);
            panel.Update(new HandInput(0,1,false),new HandInput(0,0,false),.7);
            using(var bitmap=Renderer.Draw(panel,null,true))bitmap.Save(System.IO.Path.Combine(dir,"vr-settings.png"));
             VisualStyle.Theme=KeyboardTheme.Light;
             using(var bitmap=Renderer.Draw(panel,null,true))bitmap.Save(System.IO.Path.Combine(dir,"vr-settings-light.png"));
             VisualStyle.Theme=KeyboardTheme.Dark;

            var k=new Keyboard();
            for(int i=0;i<3;i++)
            {
                k.Layer=i;
                using(var image=Renderer.Draw(k,"",true))
                    image.Save(System.IO.Path.Combine(dir,"row"+i+".png"));
            }
            k.Layer=0;
            k.Left.Band=0;
            k.Right.Band=2;
            using(var image=Renderer.Draw(k,"",true))
                image.Save(System.IO.Path.Combine(dir,"flick.png"));
            k.Left.Band=k.Right.Band=1;
            VisualStyle.Theme=KeyboardTheme.Light;
            k.Layer=0;
            using(var image=Renderer.Draw(k,"",true))
                image.Save(System.IO.Path.Combine(dir,"row-light.png"));
            k.Right.Index=k.Left.Index;
            using(var image=Renderer.Draw(k,"",true))
                image.Save(System.IO.Path.Combine(dir,"overlap-light.png"));
            return 0;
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
                 if(saved.Theme!=KeyboardTheme.Light||saved.HoldMs!=90)throw new Exception("menu persistence");
             }
             finally{System.IO.File.Delete(file);}
        }
        public static int Run(string root)
        {
            TestMenu();
            var k=new Keyboard();
            var n=new HandInput(0,0,false);
            var press=new HandInput(0,0,true);
            var up=new HandInput(0,1,false);
            var down=new HandInput(0,-1,false);
            k.Update(n,n,0);
            k.Update(press,press,.1);
            k.Update(n,n,.2);
            k.Update(new HandInput(0,1,false,true),new HandInput(0,-1,false,true),.3);
            k.Update(up,down,.8);
            Check(k.Text=="fkr,","two cursors and no flick repeat");
            k.Update(n,n,.9);
            var combo=new HandInput(0,0,true,true);
            k.Update(up,down,.91);
            k.Update(n,n,.92);
            Check(k.Text=="fkr,","ignore bare vertical");
            k.Update(combo,n,1);
            k.Update(combo,n,1.074);
            Check(k.Layer==0&&k.Text=="fkr,","hold pending");
            k.Update(combo,n,1.075);
            Check(k.Layer==1&&k.LeftPulse,"75 ms");
            k.Update(combo,n,1.18);
            k.Update(n,n,1.2);
            k.Update(press,press,1.3);
            Check(k.Text=="fkr,48","shared numeric layer");
            k.Update(n,n,1.4);
            k.Preferences.HoldMs=150;
            k.Update(n,combo,1.5);
            k.Update(n,n,1.6);
            Check(k.Text=="fkr,488"&&k.Layer==1,"short combo");
            k.Update(n,combo,1.7);
            k.Update(n,combo,1.85);
            k.Update(n,n,1.9);
            Check(k.Layer==0&&k.Left.Index==3&&k.Right.Index==7,"positions");
            for(int i=0;i<Row.Columns;i++){
                k.Update(new HandInput(-1,0,false),new HandInput(1,0,false),2+i);
                Check(k.Left.Index==(Row.Columns+2-i)%Row.Columns&&k.Right.Index==(8+i)%Row.Columns,"wrap");
                k.Update(n,n,2.1+i);
            }
            Check(Row.Columns==12,"twelve columns");
            var click=new Keyboard();
            for(int col=0;col<12;col++){
                int index=Renderer.HitTestCanvas(click,56+80*col,96,false);
                Check(index==12+col,"home hit");
                click.Click(index);
            }
            Check(Renderer.HitTestCanvas(click,950,240,true)==-1,"below key");
            Check(click.Text=="asdfghjkl;'\n'","quote pair and Enter");
            Check(Renderer.HitTestCanvas(click,950,239,true)==35,"desktop bottom right");
            foreach(string pair in Row.Pairs)
            {
                k.Text="";
                k.Apply(pair);k.Apply("a");
                Check(k.Text==pair.Insert(1,"a"),"pair "+pair);
            }
            for(int layer=0;layer<3;layer++)for(int i=0;i<3*Row.Columns;i++)
                Check(Row.At(layer,i%Row.Columns,i/Row.Columns).Length>0,"map");
            k=new Keyboard();
            k.Update(n,n,0);
            k.Update(new HandInput(1,0,false),n,.1);
            k.Update(new HandInput(1,0,false),n,.2);
            Check(k.Left.Index==4,"initial delay");
            k.Update(new HandInput(1,0,false),n,.5);
            Check(k.Left.Index==5,"repeat");
            k.Update(up,n,.6);
            Check(k.Text=="","no flick on diagonal return");
            k.Update(n,n,.7);
            k.Update(new HandInput(0,1,false,true),n,.8);
            Check(k.Text=="y","upper symbol");
            k.Update(n,n,.9);
            k.Update(n,new HandInput(0,0,true,true),1);
            k.Update(n,new HandInput(0,0,true,true),1.08);
            Check(k.Layer==1,"right grip switch");
            k.Click(24);
            Check(k.Layer==2,"commands");
            k.Click(24);
            Check(k.Layer==1,"back to symbols");
            k.Update(n,n,1.2);
            k.Update(combo,combo,1.3);
            k.Update(combo,combo,1.4);
            Check(k.Layer==0,"simultaneous chords toggle only once");
             k.Update(n,n,1.45);
             k.Update(combo,n,1.5);
             k.Update(new HandInput(0,0,false,true),new HandInput(0,0,false,true),1.54);
             k.Update(n,n,1.7);
             Check(k.Layer==0&&k.Text=="yh","short press must not become a delayed toggle");
            k.Suspend();
            Check(k.Layer==0,"hide reset");
            k.Update(n,n,2);
            k.Update(new HandInput(0,0,false,false,true),new HandInput(0,0,false,false,true),2.1);
            Check(k.TakeHideRequest(),"visibility");
            k=new Keyboard();
            k.Apply("Shift");k.Apply("Shift");
            Check(k.CapsLock,"caps");
            k.Apply("Shift");
            Check(!k.CapsLock,"unlock");
            foreach(string pair in Row.Pairs)
            {
                bool found=false;
                for(int i=0;i<3*Row.Columns;i++)if(Row.At(1,i%Row.Columns,i/Row.Columns)==pair)found=true;
                Check(found,"missing pair "+pair);
            }
            return 0;
        }
    }
}
