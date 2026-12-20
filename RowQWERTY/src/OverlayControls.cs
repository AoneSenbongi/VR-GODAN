using System;
using Valve.VR;
namespace StickKeyboard
{
    internal sealed class VisibilityChord
    {
        private bool armed;
        public bool Update(bool left,bool right,bool allowed)
        {
            if(!allowed){armed=false;return false;}
            if(!left&&!right)armed=true;
            if(armed&&left&&right){armed=false;return true;}
            return false;
        }
    }
    internal sealed class GrabChord
    {
        private bool armed;
        public bool Dragging {get;private set;}
        public void Update(bool click,bool grip,bool allowed)
        {
            if(!allowed){armed=Dragging=false;return;}
            if(!click)armed=true;
            Dragging=armed&&click&&grip;
        }
    }
    internal sealed class OverlayScale
    {
        public float Width {get;private set;}
        public bool Resizing {get;private set;}
        private float startWidth,x,y,z,dx,dy,dz;
        public OverlayScale(){Width=.42f;}
        public void Begin(Pose controller,Pose head)
        {
            x=controller.M[3];y=controller.M[7];z=controller.M[11];startWidth=Width;
            dx=-head.M[2];dy=-head.M[6];dz=-head.M[10];
            float length=(float)Math.Sqrt(dx*dx+dy*dy+dz*dz);
            if(length<.01f){dx=dy=0;dz=-1;}else{dx/=length;dy/=length;dz/=length;}
            Resizing=true;
        }
        public bool Move(Pose controller)
        {
            if(!Resizing)return false;
            float depth=(controller.M[3]-x)*dx+(controller.M[7]-y)*dy+(controller.M[11]-z)*dz;
            float next=(float)Math.Max(.15,Math.Min(1,startWidth*Math.Pow(2,depth/.30)));
            if(Math.Abs(next-Width)<.00001f)return false;
            Width=next;return true;
        }
        public void End(){Resizing=false;}
    }
    // Rigid transforms: row-major 3x4, metre units, matching OpenVR.
    internal sealed class Pose
    {
        public readonly float[] M;
        public Pose(params float[] values){M=values;}
        public static Pose From(HmdMatrix34_t p){return new Pose(p.m0,p.m1,p.m2,p.m3,p.m4,p.m5,p.m6,p.m7,p.m8,p.m9,p.m10,p.m11);}
        public HmdMatrix34_t Native(){return new HmdMatrix34_t{m0=M[0],m1=M[1],m2=M[2],m3=M[3],m4=M[4],m5=M[5],m6=M[6],m7=M[7],m8=M[8],m9=M[9],m10=M[10],m11=M[11]};}
        public static Pose Identity(float x=0,float y=0,float z=0){return new Pose(1,0,0,x,0,1,0,y,0,0,1,z);}
        public Pose Multiply(Pose b)
        {
            float[] result=new float[12];
            for(int r=0;r<3;r++)for(int c=0;c<4;c++)
            {
                for(int k=0;k<3;k++)result[r*4+c]+=M[r*4+k]*b.M[k*4+c];
                if(c==3)result[r*4+c]+=M[r*4+3];
            }
            return new Pose(result);
        }
        public Pose Inverse()
        {
            float[] result=new float[12];
            for(int r=0;r<3;r++)for(int c=0;c<3;c++)result[r*4+c]=M[c*4+r];
            for(int r=0;r<3;r++)for(int k=0;k<3;k++)result[r*4+3]-=result[r*4+k]*M[k*4+3];
            return new Pose(result);
        }
    }
    internal sealed class OverlayPlacement
    {
        public Pose World {get;private set;}
        private Pose offset;
        public bool Placed {get{return World!=null;}}
        public bool Grabbing {get{return offset!=null;}}
        public void Place(Pose head)
        {
            float x=head.M[2],z=head.M[10],length=(float)Math.Sqrt(x*x+z*z);
            if(length<.01f){x=0;z=1;}else{x/=length;z/=length;}
            World=new Pose(z,0,x,head.M[3]-.60f*x,0,1,0,head.M[7]-.15f,-x,0,z,head.M[11]-.60f*z);
            offset=null;
        }
        public void Begin(Pose controller){if(Placed)offset=controller.Inverse().Multiply(World);}
        public void Move(Pose controller){if(offset!=null)World=controller.Multiply(offset);}
        public void End(){offset=null;}
        // Dropping the anchor makes the next poll re-place the overlay in front of
        // wherever the user is currently looking.
        public void Clear(){World=null;offset=null;}
    }
}
