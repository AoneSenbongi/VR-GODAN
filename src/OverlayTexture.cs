using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace StickKeyboard
{
    internal sealed class OverlayTexture : IDisposable
    {
        [DllImport("overlay_texture.dll", CallingConvention=CallingConvention.Cdecl)]
        private static extern int TextureCreate(int adapter, uint width, uint height, out IntPtr state);
        [DllImport("overlay_texture.dll", CallingConvention=CallingConvention.Cdecl)]
        private static extern int TextureUpload(IntPtr state, IntPtr bgra, uint pitch, out IntPtr texture);
        [DllImport("overlay_texture.dll", CallingConvention=CallingConvention.Cdecl)]
        private static extern void TextureDestroy(IntPtr state);
        private IntPtr state;
        private readonly int width, height;
        public OverlayTexture(int adapter, int width, int height)
        {
            this.width=width; this.height=height;
            Marshal.ThrowExceptionForHR(TextureCreate(adapter,(uint)width,(uint)height,out state));
        }
        public IntPtr Upload(Bitmap bitmap)
        {
            if(state==IntPtr.Zero)throw new ObjectDisposedException("OverlayTexture");
            if(bitmap.Width!=width||bitmap.Height!=height)throw new ArgumentException("Overlay image dimensions changed.");
            BitmapData data=bitmap.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try
            {
                if(data.Stride<width*4)throw new ArgumentException("Overlay image requires positive BGRA stride.");
                IntPtr texture;
                Marshal.ThrowExceptionForHR(TextureUpload(state,data.Scan0,(uint)data.Stride,out texture));
                return texture;
            }
            finally{bitmap.UnlockBits(data);}
        }
        public void Dispose()
        {
            if(state!=IntPtr.Zero){TextureDestroy(state);state=IntPtr.Zero;}
        }
    }
}
