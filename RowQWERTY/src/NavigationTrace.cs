using System;
using System.Globalization;
using System.IO;
namespace StickKeyboard
{
    internal sealed class NavigationTrace
    {
        private struct Row{public double Time;public HandInput L,R;public int BeforeL,BeforeR,AfterL,AfterR,LFlags,RFlags,Flags;}
        private readonly Row[] rows=new Row[32768];
        private int next,count;
        public int Count{get{return count;}}
        public void Clear(){next=count=0;}
        public void Record(double now,HandInput l,HandInput r,int beforeL,int beforeR,Keyboard keyboard,int flags)
        {
            rows[next]=new Row{Time=now,L=l,R=r,BeforeL=beforeL,BeforeR=beforeR,AfterL=keyboard.Left.Index,AfterR=keyboard.Right.Index,LFlags=keyboard.Left.DiagnosticFlags,RFlags=keyboard.Right.DiagnosticFlags,Flags=flags};
            next=(next+1)%rows.Length;count=Math.Min(count+1,rows.Length);
        }
        private static string F(double v){return v.ToString("F5",CultureInfo.InvariantCulture);}
        private static int B(bool v){return v?1:0;}
        public void Save(string path)
        {
            using(StreamWriter w=new StreamWriter(path,false))
            {
                w.WriteLine("seconds,lx,ly,rx,ry,lgrip,rgrip,lclick,rclick,lselect,rselect,lavail,ravail,before_l,before_r,after_l,after_r,lstate,rstate,runtime_flags");
                int first=(next-count+rows.Length)%rows.Length;
                for(int i=0;i<count;i++)
                {
                    Row v=rows[(first+i)%rows.Length];
                    w.WriteLine(F(v.Time)+","+F(v.L.X)+","+F(v.L.Y)+","+F(v.R.X)+","+F(v.R.Y)+","+B(v.L.Grip)+","+B(v.R.Grip)+","+B(v.L.StickClick)+","+B(v.R.StickClick)+","+B(v.L.Select)+","+B(v.R.Select)+","+B(v.L.Available)+","+B(v.R.Available)+","+v.BeforeL+","+v.BeforeR+","+v.AfterL+","+v.AfterR+","+v.LFlags+","+v.RFlags+","+v.Flags);
                }
            }
        }
    }
}
