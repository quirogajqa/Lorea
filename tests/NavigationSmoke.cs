// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
                var badge=typeof(Viewer).GetMethod("SetUpdateBadge",Instance);
                var updates=(Button)typeof(Viewer).GetField("updateButton",Instance).GetValue(viewer);
                badge.Invoke(viewer,new object[] { new Version(99,1,0) });
                var badgeLayout=updates.Content as StackPanel;
                if(updates.Height!=34 || badgeLayout==null || ((TextBlock)badgeLayout.Children[1]).Text!="● Nueva versión disponible" ||
                    !AutomationProperties.GetName(updates).Contains("Nueva versión disponible"))
                    throw new Exception("The pending update badge was not visible and accessible.");
                badge.Invoke(viewer,new object[] { null });
                if(!Equals(updates.Content,"Actualizaciones")) throw new Exception("The update badge did not clear.");
                var releaseType=typeof(Viewer).Assembly.GetType("Piccasa.Updates+Update",true);
                var release=Activator.CreateInstance(releaseType,true);
                releaseType.GetField("Version").SetValue(release,new Version(99,1,0));
                typeof(Viewer).GetMethod("OpenAvailableUpdate",Instance).Invoke(viewer,new[] { release });
                var manager=(Window)typeof(Viewer).GetField("updatesWindow",Instance).GetValue(viewer);
                await Task.Yield();
                var refresh=(Button)manager.GetType().GetField("refresh",Instance).GetValue(manager);
                var download=(Button)manager.GetType().GetField("primary",Instance).GetValue(manager);
                if(refresh.Visibility!=Visibility.Visible || !Equals(refresh.Content,"Buscar de nuevo") ||
                    !Equals(download.Content,"Descargar")) throw new Exception("A cached release cannot be refreshed.");
                manager.Close();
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

                await TestZoomAndDrag(viewer);
                await TestPointerZoom(viewer);
                await TestFolderOpening(viewer,photos);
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

    static async Task TestZoomAndDrag(Viewer viewer)
    {
        var type=typeof(Viewer);
        var detail=type.GetMethod("LoadZoomDetail",Instance);
        var request=type.GetField("detailLoad",Instance);
        var zoom=type.GetField("zoomTarget",Instance);
        var photo=(Image)type.GetField("photo",Instance).GetValue(viewer);
        var source=(BitmapSource)photo.Source;
        double fit=Math.Min(photo.ActualWidth/source.Width,photo.ActualHeight/source.Height);
        var presentation=PresentationSource.FromVisual(viewer);
        if(fit<=0 || presentation==null) throw new Exception("The photo was not laid out.");
        double pixelsPerZoom=source.Width*fit*presentation.CompositionTarget.TransformToDevice.M11;
        int first=2600, last=4500;
        zoom.SetValue(viewer,(first+0.5)/pixelsPerZoom);
        detail.Invoke(viewer,null);
        if(request.GetValue(viewer)==null) throw new Exception("The first detail request did not start.");
        zoom.SetValue(viewer,(last+32.0)/pixelsPerZoom);
        detail.Invoke(viewer,null);
        var timer=Stopwatch.StartNew();
        while(((BitmapSource)photo.Source).PixelWidth<last && timer.ElapsedMilliseconds<15000) await Task.Delay(25);
        if(((BitmapSource)photo.Source).PixelWidth<last)
            throw new Exception("The final zoom request did not load after the first decode.");

        type.GetMethod("OriginalSize",Instance).Invoke(viewer,null);
        source=(BitmapSource)photo.Source;
        double fittedWidth=source.Width*Math.Min(photo.ActualWidth/source.Width,photo.ActualHeight/source.Height);
        double left=(photo.ActualWidth-fittedWidth)/2;
        double displayed=photo.PointToScreen(new Point(left+fittedWidth,0)).X-photo.PointToScreen(new Point(left,0)).X;
        int originalWidth=(int)type.GetField("originalPixelWidth",Instance).GetValue(viewer);
        if(Math.Abs(displayed-originalWidth)>2) throw new Exception("The 1:1 view is not using the original pixel width.");

        var dragging=type.GetField("dragging",Instance);
        dragging.SetValue(viewer,true);
        photo.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0) { RoutedEvent=Mouse.LostMouseCaptureEvent });
        if((bool)dragging.GetValue(viewer)) throw new Exception("Dragging stayed active after mouse capture was lost.");
        Console.WriteLine("PASS newest zoom detail, 1:1 pixel width and lost mouse capture.");
    }

    static async Task TestPointerZoom(Viewer viewer)
    {
        var type=typeof(Viewer);
        var photo=(Image)type.GetField("photo",Instance).GetValue(viewer);
        var offset=(TranslateTransform)type.GetField("offset",Instance).GetValue(viewer);
        type.GetMethod("Reset",Instance).Invoke(viewer,null);
        photo.LayoutTransform=new RotateTransform(90);
        viewer.UpdateLayout();
        await Task.Delay(80);
        offset.X=31;
        offset.Y=-19;
        var zoom=type.GetMethod("Zoom",Instance);
        var first=new Point(photo.ActualWidth*.4,photo.ActualHeight*.45);
        var before=photo.TranslatePoint(first,viewer);
        zoom.Invoke(viewer,new object[] { 1.2,first });
        await Task.Delay(120);
        if((photo.TranslatePoint(first,viewer)-before).Length>.5)
            throw new Exception("The zoom moved the image point while animating: "+before+" -> "+photo.TranslatePoint(first,viewer)+"; "+photo.RenderTransform.Value+"; "+photo.ActualWidth+"x"+photo.ActualHeight);
        var second=new Point(photo.ActualWidth*.55,photo.ActualHeight*.6);
        before=photo.TranslatePoint(second,viewer);
        zoom.Invoke(viewer,new object[] { 1.2,second });
        await Task.Delay(380);
        if((photo.TranslatePoint(second,viewer)-before).Length>.5)
            throw new Exception("Changing the zoom pivot moved the image point.");
        photo.LayoutTransform=Transform.Identity;
        type.GetMethod("Reset",Instance).Invoke(viewer,null);
        Console.WriteLine("PASS pointer zoom with panning, rotation and a second wheel step.");
    }

    static async Task TestFolderOpening(Viewer viewer,string[] photos)
    {
        var type=typeof(Viewer);
        var open=type.GetMethod("LoadPath",Instance);
        var folder=type.GetField("folderLoad",Instance);
        var load=type.GetField("photoLoad",Instance);
        open.Invoke(viewer,new object[] { photos[0],IntPtr.Zero });
        if(folder.GetValue(viewer)==null) throw new Exception("Folder opening did not yield to the dispatcher.");
        open.Invoke(viewer,new object[] { photos[2],IntPtr.Zero });
        var timer=Stopwatch.StartNew();
        while((folder.GetValue(viewer)!=null || load.GetValue(viewer)!=null) && timer.ElapsedMilliseconds<15000)
            await Task.Delay(25);
        var displayed=(string[])type.GetField("files",Instance).GetValue(viewer);
        int index=(int)type.GetField("index",Instance).GetValue(viewer);
        if(folder.GetValue(viewer)!=null || load.GetValue(viewer)!=null)
            throw new Exception("The newest folder request did not complete.");
        if(!string.Equals(displayed[index],photos[2],StringComparison.OrdinalIgnoreCase))
            throw new Exception("A stale folder request replaced the selected file.");
        Console.WriteLine("PASS asynchronous folder opening and latest request.");
    }
}
