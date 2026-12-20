using System;
using System.Runtime.InteropServices;
using System.Threading;
namespace StickKeyboard
{
    // Posts at most one pending UI message. Rendering must not run in this callback.
    internal sealed class InputPump : IDisposable
    {
        public const int Message=0x8001;
        [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
        [DllImport("winmm.dll")]private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")]private static extern uint timeEndPeriod(uint period);
        private delegate void TimerCallback(uint timer,uint message,UIntPtr user,UIntPtr first,UIntPtr second);
        [DllImport("winmm.dll")]private static extern uint timeSetEvent(uint delay,uint resolution,TimerCallback callback,UIntPtr user,uint flags);
        [DllImport("winmm.dll")]private static extern uint timeKillEvent(uint timer);
        private readonly IntPtr window;
        private readonly uint timer;
        private readonly TimerCallback callback;
        private readonly bool period;
        private int pending,disposed;
        public InputPump(IntPtr window)
        {
            this.window=window;period=timeBeginPeriod(1)==0;
            callback=Wake;
            timer=timeSetEvent(4,1,callback,UIntPtr.Zero,0x101); // periodic, synchronous cancellation
            if(timer==0){if(period)timeEndPeriod(1);throw new InvalidOperationException("Cannot start controller input timer.");}
        }
        private void Wake(uint timer,uint message,UIntPtr user,UIntPtr first,UIntPtr second)
        {
            if(Interlocked.CompareExchange(ref disposed,0,0)!=0||Interlocked.Exchange(ref pending,1)!=0)return;
            if(!PostMessage(window,Message,IntPtr.Zero,IntPtr.Zero))Interlocked.Exchange(ref pending,0);
        }
        public void Acknowledge(){Interlocked.Exchange(ref pending,0);}
        public void Dispose()
        {
            if(Interlocked.Exchange(ref disposed,1)!=0)return;
            timeKillEvent(timer);if(period)timeEndPeriod(1);GC.KeepAlive(callback);
        }
    }
}
