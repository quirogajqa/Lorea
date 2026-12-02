// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text;

[assembly: ComVisible(false)]
namespace Piccasa {
    [ComVisible(true), Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithStream {
        [PreserveSig] int Initialize(IStream stream,uint mode);
    }
    [ComVisible(true), Guid("E357FCCD-A995-4576-B01F-234630154E96"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IThumbnailProvider {
        [PreserveSig] int GetThumbnail(uint size,out IntPtr bitmap,out uint alphaType);
    }
    // Windows loads this COM component in its thumbnail surrogate; isolation is not disabled.
    [ComVisible(true), Guid("D7903169-9D1C-4CB8-9CA1-884652133E71"), ClassInterface(ClassInterfaceType.None)]
    public sealed class SvgThumbnails : IInitializeWithStream,IThumbnailProvider {
        byte[] contents;
        const int SvgLimit = 8 * 1024 * 1024;
        const int HeifLimit = 32 * 1024 * 1024;
        const int Fail=unchecked((int)0x80004005);
        static readonly HashSet<string> HevcBrands = new HashSet<string>(StringComparer.Ordinal) {
            "heic", "heix", "hevc", "hevx", "heim", "heis", "hevm", "hevs"
        };

        static bool IsHeif(byte[] header, int length)
        {
            if (length < 16 || header[4] != 'f' || header[5] != 't' || header[6] != 'y' || header[7] != 'p')
                return false;
            uint boxSize = ((uint)header[0]<<24) | ((uint)header[1]<<16) | ((uint)header[2]<<8) | header[3];
            if (boxSize<16 || boxSize>Math.Min(length,4096) || boxSize%4!=0) return false;
            if (HevcBrands.Contains(Encoding.ASCII.GetString(header,8,4))) return true;
            // mif1/msf1 are container brands. A HEVC-compatible brand must also be present.
            for (int offset=16; offset<boxSize; offset+=4)
                if (HevcBrands.Contains(Encoding.ASCII.GetString(header,offset,4))) return true;
            return false;
        }

        public int Initialize(IStream stream,uint mode) {
            if(contents!=null) return unchecked((int)0x800704DF);
            if(stream==null) return unchecked((int)0x80070057);
            try {
                using(var data=new MemoryStream()) {
                    byte[] buffer=new byte[65536];IntPtr count=Marshal.AllocHGlobal(4);
                    try {
                        while(true) {
                            stream.Read(buffer,buffer.Length,count);int length=Marshal.ReadInt32(count);
                            if(length<=0) break;
                            if(data.Length+length>HeifLimit) return Fail;
                            if(data.Length+length>SvgLimit && !IsHeif(data.GetBuffer(),(int)data.Length)) return Fail;
                            data.Write(buffer,0,length);
                        }
                    } finally { Marshal.FreeHGlobal(count); }
                    contents=data.ToArray();
                }
                return 0;
            } catch { return Fail; }
        }
        public int GetThumbnail(uint size,out IntPtr bitmap,out uint alphaType) {
            bitmap=IntPtr.Zero;alphaType=0;
            if(contents==null || size==0) return Fail;
            bool heif=IsHeif(contents,contents.Length);
            string directory=Path.Combine(Path.GetTempPath(),"Lorea-thumb-"+Guid.NewGuid().ToString("N"));
            string input=Path.Combine(directory,heif ? "input.heic" : "input.svg");
            string normalized=Path.Combine(directory,"normalized.svg"),output=Path.Combine(directory,"thumb.png");
            try {
                Directory.CreateDirectory(directory);File.WriteAllBytes(input,contents);
                if (!heif) ImageDecoding.PrepareSvg(input,normalized);
                string root=Path.GetDirectoryName(typeof(SvgThumbnails).Assembly.Location);
                string codec=Path.Combine(root,"codecs","magick.exe");
                int edge=(int)Math.Min(size,1024);
                var info=new ProcessStartInfo(codec) {
                    Arguments="-limit memory 64MiB -limit map 128MiB -limit disk 128MiB -limit width 8192 -limit height 8192 -limit time 6 " +
                        (heif ? "HEIC:input.heic[0] -auto-orient" : "-background none -density 96 RSVG:normalized.svg") +
                        " -thumbnail "+edge+"x"+edge+" -strip PNG:thumb.png",
                    WorkingDirectory=directory,
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
                };
                ImageDecoding.ConfigureImagePolicy(info,root);
                using(var process=Process.Start(info)) {
                    var errors=process.StandardError.ReadToEndAsync();
                    if(!process.WaitForExit(8000)) { process.Kill(); return Fail; }
                    if(process.ExitCode!=0 || !File.Exists(output)) return Fail;
                }
                BitmapSource frame;
                using(var stream=File.OpenRead(output)) frame=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                var converted=new FormatConvertedBitmap(frame,PixelFormats.Pbgra32,null,0);
                int stride=converted.PixelWidth*4;
                byte[] pixels=new byte[stride*converted.PixelHeight];converted.CopyPixels(pixels,stride,0);
                var header=new BitmapInfo { Size=40,Width=converted.PixelWidth,Height=-converted.PixelHeight,Planes=1,Bits=32,ImageSize=(uint)pixels.Length };
                IntPtr bits;bitmap=CreateDIBSection(IntPtr.Zero,ref header,0,out bits,IntPtr.Zero,0);
                if(bitmap==IntPtr.Zero) return Fail;
                Marshal.Copy(pixels,0,bits,pixels.Length);alphaType=2;return 0;
            } catch {
                if(bitmap!=IntPtr.Zero) DeleteObject(bitmap);bitmap=IntPtr.Zero;return Fail;
            } finally {
                foreach(string path in new[]{input,normalized,output}) try { if(File.Exists(path)) File.Delete(path); } catch { }
                try { if(Directory.Exists(directory)) Directory.Delete(directory,false); } catch { }
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct BitmapInfo {
            public uint Size;public int Width,Height;public ushort Planes,Bits;
            public uint Compression,ImageSize;public int X,Y;public uint Used,Important;
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    }
}
