// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Piccasa
{
    sealed class GifPlayer
    {
        readonly Action<BitmapSource> display;
        readonly DispatcherTimer gifTimer=new DispatcherTimer();
        System.Drawing.Image gifImage;
        System.Drawing.Bitmap gifSurface;
        WriteableBitmap gifBitmap;
        MemoryStream gifStream;
        int gifFrame, gifFrameCount, gifGeneration;
        int[] gifDelays;

        internal GifPlayer(Action<BitmapSource> display)
        {
            this.display=display;
            gifTimer.Tick+=delegate { AdvanceGif(); };
        }

        internal bool IsOpen { get { return gifImage!=null; } }

        internal void Stop()
        {
            ++gifGeneration;
            gifTimer.Stop();
            if(gifImage!=null) { gifImage.Dispose(); gifImage=null; }
            if(gifStream!=null) { gifStream.Dispose(); gifStream=null; }
            if(gifSurface!=null) { gifSurface.Dispose(); gifSurface=null; }
            gifBitmap=null;
        }
        const long MaxGifBytes = 64L * 1024 * 1024;
        internal async void Start(string path)
        {
            Stop();
            if(!string.Equals(Path.GetExtension(path),".gif",StringComparison.OrdinalIgnoreCase)) return;
            int generation=gifGeneration;
            try {
                byte[] bytes=await Task.Run(()=>new FileInfo(path).Length>MaxGifBytes ? null : File.ReadAllBytes(path));
                if(bytes==null || generation!=gifGeneration) return;
                gifStream=new MemoryStream(bytes);
                gifImage=System.Drawing.Image.FromStream(gifStream);
                gifFrameCount=gifImage.GetFrameCount(System.Drawing.Imaging.FrameDimension.Time);
                if(gifFrameCount<2) { Stop(); return; }
                double factor=Math.Min(1,3840.0/Math.Max(gifImage.Width,gifImage.Height));
                int width=Math.Max(1,(int)(gifImage.Width*factor));
                int height=Math.Max(1,(int)(gifImage.Height*factor));
                gifSurface=new System.Drawing.Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                gifBitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
                gifDelays=new int[gifFrameCount];
                byte[] timing=null;
                try { timing=gifImage.GetPropertyItem(0x5100).Value; } catch(ArgumentException) { }
                for(int i=0;i<gifFrameCount;i++) {
                    int delay=timing!=null && timing.Length>=(i+1)*4 ? BitConverter.ToInt32(timing,i*4) : 10;
                    gifDelays[i]=delay<=1 ? 100 : Math.Min(delay,60000)*10;
                }
                gifFrame=0;
                gifTimer.Interval=TimeSpan.FromMilliseconds(gifDelays[0]);gifTimer.Start();
            } catch { if(generation==gifGeneration) Stop(); } // A still GIF remains viewable if animation metadata is invalid.
        }
        void AdvanceGif()
        {
            if(gifImage==null) return;
            try {
                gifFrame=(gifFrame+1)%gifFrameCount;
                gifImage.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time,gifFrame);
                int width=gifSurface.Width, height=gifSurface.Height;
                var bounds=new System.Drawing.Rectangle(0,0,width,height);
                using(var graphics=System.Drawing.Graphics.FromImage(gifSurface)) {
                    graphics.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    graphics.DrawImage(gifImage,bounds,0,0,gifImage.Width,gifImage.Height,System.Drawing.GraphicsUnit.Pixel);
                }
                var pixels=gifSurface.LockBits(bounds,System.Drawing.Imaging.ImageLockMode.ReadOnly,
                    System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                try {
                    if(pixels.Stride>0) {
                        gifBitmap.WritePixels(new Int32Rect(0,0,width,height),pixels.Scan0,pixels.Stride*height,pixels.Stride);
                    } else {
                        int stride=-pixels.Stride;
                        for(int row=0;row<height;row++)
                            gifBitmap.WritePixels(new Int32Rect(0,row,width,1),IntPtr.Add(pixels.Scan0,row*pixels.Stride),stride,stride);
                    }
                } finally {
                    gifSurface.UnlockBits(pixels);
                }
                display(gifBitmap);
                gifTimer.Interval=TimeSpan.FromMilliseconds(gifDelays[gifFrame]);
            } catch { Stop(); }
        }

    }
}
