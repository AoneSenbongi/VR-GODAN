using System;
using System.Globalization;
using System.IO;
namespace StickKeyboard
{
    internal sealed class InputTrace
    {
        internal struct Sample
        {
            public double Time;
            public float Left,Right;
            public int Flags;
        }
        private readonly Sample[] rows;
        private int count,next;
        public int Count {get{return count;}}
        public InputTrace(int capacity=8192){rows=new Sample[capacity];}
        public void Clear(){count=next=0;}
        public void Record(double now,float left,float right,int flags)
        {
            rows[next]=new Sample{Time=now,Left=left,Right=right,Flags=flags};
            next=(next+1)%rows.Length;count=Math.Min(count+1,rows.Length);
        }
        public Sample[] Snapshot()
        {
            Sample[] result=new Sample[count];int first=(next-count+rows.Length)%rows.Length;
            for(int i=0;i<count;i++)result[i]=rows[(first+i)%rows.Length];return result;
        }
        public void Save(string path)
        {
            if(count==0||path==null)return;
            using(StreamWriter writer=new StreamWriter(path,false))
            {
                writer.WriteLine("seconds,left_pressure,right_pressure,left_held,right_held,left_available,right_available,capture,left_input,right_input,grabbing");
                foreach(Sample row in Snapshot())
                {
                    writer.Write(row.Time.ToString("F6",CultureInfo.InvariantCulture));
                    writer.Write(","+row.Left.ToString("F4",CultureInfo.InvariantCulture)+","+row.Right.ToString("F4",CultureInfo.InvariantCulture));
                    for(int bit=0;bit<8;bit++)writer.Write((row.Flags&(1<<bit))!=0?",1":",0");
                    writer.WriteLine();
                }
            }
        }
    }
}
