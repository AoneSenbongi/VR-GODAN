using System;
namespace StickKeyboard
{
    internal sealed class TriggerLatch
    {
        private bool blocked=true,pressed,rapid;
        private float peak,valley;
        public float Pressure {get;private set;}
        public void Reset(){blocked=true;pressed=rapid=false;peak=valley=0;}
        public bool Update(float pressure,bool available=true)
        {
            if(!available||Single.IsNaN(pressure)){Reset();return false;}
            pressure=Math.Max(0,Math.Min(1,pressure));
            Pressure=pressure;
            if(blocked)
            {
                if(pressure<=.20f){blocked=false;valley=pressure;}
                return false;
            }
            if(pressed)
            {
                peak=Math.Max(peak,pressure);
                if(pressure<=.20f||peak-pressure>=.10f){pressed=false;valley=pressure;rapid=pressure>.20f;}
                return pressed;
            }
            valley=Math.Min(valley,pressure);
            if(pressure<=.20f){rapid=false;valley=pressure;}
            if(rapid?pressure>=.30f&&pressure-valley>=.10f:pressure>=.45f)
            {
                pressed=true;peak=pressure;
            }
            return pressed;
        }
    }
}
