// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Piccasa;

class NavigationSmoke
{
    const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 3) return 2;
        string[] photos = Array.ConvertAll(args,Path.GetFullPath);
        var app = new Application();
        var viewer = (Viewer)Activator.CreateInstance(typeof(Viewer),Instance,null,new object[] { true },null);
        int exitCode = 1;
        viewer.Loaded += async delegate {
            try {
                var show = typeof(Viewer).GetMethod("ShowImage",Instance);
                var navigate = typeof(Viewer).GetMethod("Navigate",Instance);
                var load = typeof(Viewer).GetField("photoLoad",Instance);
                show.Invoke(viewer,new object[] { photos,0,false });
                if (load.GetValue(viewer)==null) throw new Exception("The photo load did not yield to the dispatcher.");
                navigate.Invoke(viewer,new object[] { 1,false });
                navigate.Invoke(viewer,new object[] { 1,false });

                var timer=Stopwatch.StartNew();
                while (load.GetValue(viewer)!=null && timer.ElapsedMilliseconds<15000) await Task.Delay(20);
                if (load.GetValue(viewer)!=null || (int)typeof(Viewer).GetField("index",Instance).GetValue(viewer)!=2)
                    throw new Exception("The newest navigation request did not win.");

                var decode=typeof(Viewer).GetMethod("DecodePath",BindingFlags.NonPublic|BindingFlags.Static);
                string path=await Task.Run(() => (string)decode.Invoke(null,new object[] { photos[0],CancellationToken.None,true }));
                using (var stream=File.OpenRead(path)) {
                    var bitmap=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                    if (Math.Max(bitmap.PixelWidth,bitmap.PixelHeight)>160)
                        throw new Exception("The thumbnail conversion produced a full-size image.");
                }
                Console.WriteLine("PASS asynchronous navigation, latest selection and bounded thumbnails.");
                exitCode=0;
            } catch (Exception ex) {
                Console.WriteLine(ex);
            } finally {
                viewer.Close();
            }
        };
        app.Run(viewer);
        return exitCode;
    }
}
