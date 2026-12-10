using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
namespace StickKeyboard
{
    internal static class PipelineTrace
    {
        private struct Row{public double Time;public int Kind,Frame,L,R;public float LX,LY,RX,RY,LAge,RAge;}
        private static readonly Row[] rows=Array.IndexOf(Environment.GetCommandLineArgs(),"--trace-pipeline")>=0?new Row[32768]:null;
        private static readonly object gate=new object();
        private static int next,count,part;
        public static void Record(int kind,int frame,int left,int right,float lx=0,float ly=0,float rx=0,float ry=0,float lage=0,float rage=0)
        {
            if(rows==null)return;
            Row row=new Row{Time=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,Kind=kind,Frame=frame,L=left,R=right,LX=lx,LY=ly,RX=rx,RY=ry,LAge=lage,RAge=rage};
            lock(gate){rows[next]=row;next=(next+1)%rows.Length;count=Math.Min(count+1,rows.Length);}
        }
        private static string F(double v){return v.ToString("F6",CultureInfo.InvariantCulture);}
        public static void Save()
        {
            if(rows==null||AppLog.PathName==null)return;
            Row[] snapshot;
            lock(gate)
            {
                if(count==0)return;snapshot=new Row[count];int first=(next-count+rows.Length)%rows.Length;
                for(int i=0;i<count;i++)snapshot[i]=rows[(first+i)%rows.Length];next=count=0;
            }
            string path=Path.ChangeExtension(AppLog.PathName,null)+"-pipeline-"+(++part)+".csv";
            try
            {
                using(StreamWriter w=new StreamWriter(path,false))
                {
                    w.WriteLine("time_s,kind,frame,left_index,right_index,lx,ly,rx,ry,left_native_age,right_native_age");
                    foreach(Row r in snapshot)w.WriteLine(F(r.Time)+","+r.Kind+","+r.Frame+","+r.L+","+r.R+","+F(r.LX)+","+F(r.LY)+","+F(r.RX)+","+F(r.RY)+","+F(r.LAge)+","+F(r.RAge));
                }
                AppLog.Write("pipeline_trace","rows="+snapshot.Length+"; file="+Path.GetFileName(path));
            }
            catch(IOException e){AppLog.Write("pipeline_trace_error",e.GetType().Name);}
        }
    }
}
