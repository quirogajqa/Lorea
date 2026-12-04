// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;
using Piccasa;

class CoreSmoke
{
    const BindingFlags StaticMethod = BindingFlags.Static | BindingFlags.NonPublic;

    [STAThread]
    static int Main(string[] args)
    {
        try {
            string fixture = Path.GetFullPath(args[0]);
            var assembly = typeof(Viewer).Assembly;
            TestUpdates(assembly.GetType("Piccasa.Updates", true), fixture);
            TestUpdateNotifications(assembly.GetType("Piccasa.UpdateNotifications", true));
            TestSvg(assembly.GetType("Piccasa.ImageDecoding", true), fixture);
            TestHeif(Path.GetDirectoryName(assembly.Location));
            TestCache(fixture);
            TestInstallerCleanup(assembly.GetType("Piccasa.Updates", true), fixture);
            TestManifest(assembly.Location);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (TargetInvocationException ex) {
            if (ex.InnerException is T) return;
            throw;
        }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    static object ReadRelease(MethodInfo read, string tag, string digest)
    {
        string json = "{\"tag_name\":\"" + tag + "\",\"body\":\"Release notes\",\"assets\":[{\"name\":\"Lorea-Setup.exe\",\"digest\":\"" + digest + "\"}]}";
        using (var input = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            return read.Invoke(null, new object[] { input, new Version(0, 1, 13, 0) });
    }

    static void TestUpdates(Type updates, string fixture)
    {
        var read = updates.GetMethod("ReadRelease", StaticMethod);
        var verify = updates.GetMethod("VerifyInstaller", StaticMethod);
        string path = Path.Combine(fixture, "fixture.bin");
        byte[] content = { 1, 2, 3, 4 };
        File.WriteAllBytes(path, content);
        string digest;
        using (var sha = SHA256.Create())
            digest = "sha256:" + BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "");
        var update = ReadRelease(read, "v0.1.14", digest);
        Require(update != null && (Version)update.GetType().GetField("Version").GetValue(update) == new Version(0, 1, 14),
            "Newer stable version not detected.");
        Require((string)update.GetType().GetField("Notes").GetValue(update) == "Release notes", "Missing release notes.");
        Require(ReadRelease(read, "v0.1.13", digest) == null && ReadRelease(read, "v0.1.12", digest) == null,
            "Equal or older release was offered.");
        Reject<IOException>(() => ReadRelease(read, "v0.1.14-beta", digest));
        Reject<IOException>(() => ReadRelease(read, "v0.1.14", ""));
        verify.Invoke(null, new[] { update, path });
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 5 });
        Reject<InvalidDataException>(() => verify.Invoke(null, new[] { update, path }));
        Console.WriteLine("PASS update versions, metadata and installer digest.");
    }

    static void TestUpdateNotifications(Type notifications)
    {
        var due=notifications.GetMethod("IsCheckDue",StaticMethod);
        var notify=notifications.GetMethod("ShouldNotify",StaticMethod);
        var newer=notifications.GetMethod("NewerVersion",StaticMethod);
        var today=new DateTime(2026,12,3,12,0,0,DateTimeKind.Utc);
        Func<long,long,bool> isDue=(success,attempt) => (bool)due.Invoke(null,new object[] { today,success,attempt });
        Require(isDue(0,0) && !isDue(today.AddDays(-7).AddTicks(1).Ticks,0) &&
            isDue(today.AddDays(-7).Ticks,0), "The seven-day interval did not follow the last successful check.");
        Require(!isDue(0,today.AddDays(-1).AddTicks(1).Ticks) && isDue(0,today.AddDays(-1).Ticks) &&
            isDue(today.AddDays(2).Ticks,today.AddDays(2).Ticks),
            "A failed check or a future timestamp blocked the next scheduled check.");
        var release=new Version(0,1,50);
        Func<string,bool> shouldNotify=previous => (bool)notify.Invoke(null,new object[] { release,previous });
        Require(shouldNotify(null) && shouldNotify("0.1.49") && !shouldNotify("0.1.50") &&
            !shouldNotify("0.1.51"), "A previously notified release could trigger another popup.");
        string installed=typeof(Viewer).Assembly.GetName().Version.ToString(3);
        Require(newer.Invoke(null,new object[] { installed })==null &&
            (Version)newer.Invoke(null,new object[] { "99.1.0" })==new Version(99,1,0),
            "The badge did not distinguish a newer release from the installed version.");
        Console.WriteLine("PASS update schedule, daily retry, clock adjustment and one popup per version.");
    }

    static void TestSvg(Type decoding, string fixture)
    {
        var prepare = decoding.GetMethod("PrepareSvg", StaticMethod);
        string input = Path.Combine(fixture, "source.svg"), output = Path.Combine(fixture, "prepared.svg");
        File.WriteAllText(input, "<!DOCTYPE svg><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\"><rect width=\"24\" height=\"24\"/></svg>");
        prepare.Invoke(null, new object[] { input, output });
        Require(!File.ReadAllText(output).Contains("DOCTYPE"), "A declaration reached the renderer.");
        File.WriteAllText(input, "<vector xmlns:android=\"http://schemas.android.com/apk/res/android\" android:viewportWidth=\"24\" android:viewportHeight=\"12\"><path android:pathData=\"M0 0L10 10\" android:fillColor=\"#80FF0000\"/></vector>");
        prepare.Invoke(null, new object[] { input, output });
        var document = new XmlDocument();
        document.Load(output);
        Require(document.DocumentElement.GetAttribute("viewBox") == "0 0 24 12" &&
            document.DocumentElement.FirstChild.Attributes["fill-opacity"] != null, "Android vector conversion failed.");
        File.WriteAllText(input, "<vector xmlns:android=\"http://schemas.android.com/apk/res/android\" android:viewportWidth=\"24\" android:viewportHeight=\"12\"><clip-path android:pathData=\"M0 0H12V12H0Z\" android:fillType=\"evenOdd\"/><path android:pathData=\"M0 0H24V12H0Z\" android:fillColor=\"#8F00\" android:fillAlpha=\"0.5\" android:strokeColor=\"#F00F\" android:strokeAlpha=\"0.25\"/></vector>");
        prepare.Invoke(null,new object[] { input,output });
        document.Load(output);
        var root = document.DocumentElement;
        var group = (XmlElement)root.LastChild;
        var shape = (XmlElement)group.FirstChild;
        double opacity = double.Parse(shape.GetAttribute("fill-opacity"),System.Globalization.CultureInfo.InvariantCulture);
        Require(root.GetElementsByTagName("clipPath").Count==1 && group.GetAttribute("clip-path")=="url(#clip-1)" &&
            shape.GetAttribute("fill")=="#F00" && Math.Abs(opacity-4.0/15)<0.000001 &&
            shape.GetAttribute("stroke-opacity")=="0.25", "Android clip or color alpha did not survive conversion.");
        File.WriteAllText(input, "<vector xmlns:android=\"http://schemas.android.com/apk/res/android\" android:viewportWidth=\"24\" android:viewportHeight=\"24\"><group android:pivotX=\"-5\" android:pivotY=\"-3\" android:rotation=\"90\"><path android:pathData=\"M0 0H10V10H0Z\" android:fillColor=\"#000\"/></group></vector>");
        prepare.Invoke(null, new object[] { input, output });
        document.Load(output);
        string transform = ((XmlElement)document.DocumentElement.FirstChild).GetAttribute("transform");
        Require(transform.Contains("translate(5,3)") && !transform.Contains("--"), "Negative Android pivot produced an invalid SVG transform.");
        File.WriteAllText(input, "<vector xmlns:android=\"http://schemas.android.com/apk/res/android\" android:viewportWidth=\"24\" android:viewportHeight=\"24\"><group android:rotation=\"bad\"/></vector>");
        Reject<IOException>(() => prepare.Invoke(null, new object[] { input, output }));
        File.WriteAllText(input, "<svg xmlns=\"http://www.w3.org/2000/svg\"><style>rect { fill: red; }</style></svg>");
        Reject<InvalidDataException>(() => prepare.Invoke(null, new object[] { input, output }));
        File.WriteAllText(input, "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:editor=\"urn:editor\" editor:file=\"C:\\Example\\icon.svg\"><rect id=\"icon@2x\"/></svg>\n");
        prepare.Invoke(null, new object[] { input, output });
        Require(File.ReadAllText(output).Contains("icon@2x") && !File.ReadAllText(output).Contains("urn:editor"),
            "SVG export metadata was not stripped while preserving the identifier.");
        string nested=string.Concat(Enumerable.Repeat("<g>",129))+string.Concat(Enumerable.Repeat("</g>",129));
        foreach (string element in new[] { "<feImage/>", "<a href=\"other.svg\"/>", nested }) {
            File.WriteAllText(input,"<svg xmlns=\"http://www.w3.org/2000/svg\">"+element+"</svg>");
            Reject<InvalidDataException>(() => prepare.Invoke(null,new object[] { input,output }));
        }
        var many = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\">");
        for (int i=0;i<50000;i++) many.Append("<g/>");
        File.WriteAllText(input,many.Append("</svg>").ToString());
        Reject<InvalidDataException>(() => prepare.Invoke(null, new object[] { input, output }));
        Console.WriteLine("PASS SVG validation and Android vector conversion.");
    }

    static void TestHeif(string directory)
    {
        var provider = Assembly.LoadFrom(Path.Combine(directory,"Lorea.Thumbnails.dll")).GetType("Piccasa.SvgThumbnails",true);
        var classify = provider.GetMethod("IsHeif",StaticMethod);
        Require(IsHeif(classify,"heic","heic",20) && IsHeif(classify,"mif1","heic",20) &&
            IsHeif(classify,"msf1","hevc",20) && !IsHeif(classify,"isom","hevc",20) &&
            !IsHeif(classify,"mif1","avif",20) && !IsHeif(classify,"heic","heic",16),
            "The thumbnail provider accepted or rejected the wrong HEIF header.");
        Console.WriteLine("PASS HEIF brand and box length checks.");
    }

    static bool IsHeif(MethodInfo classify, string major, string compatible, int length)
    {
        byte[] header=Encoding.ASCII.GetBytes("\0\0\0\u0014ftyp"+major+"\0\0\0\0"+compatible);
        return (bool)classify.Invoke(null,new object[] { header,length });
    }

    static void TestCache(string fixture)
    {
        Environment.SetEnvironmentVariable("TEMP", fixture);
        Environment.SetEnvironmentVariable("TMP", fixture);
        Require(string.Equals(Path.GetTempPath().TrimEnd('\\'), fixture.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase),
            "Cache test could not isolate the temporary directory.");
        string legacy = Path.Combine(fixture, "Piccasa-image-cache");
        Directory.CreateDirectory(legacy);
        string old = Path.Combine(legacy, new string('A', 64) + ".png");
        string recent = Path.Combine(legacy, new string('B', 64) + ".png");
        string unrelated = Path.Combine(legacy, "other.png");
        foreach (var file in new[] { old, recent, unrelated }) File.WriteAllBytes(file, new byte[0]);
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-8));
        File.SetLastWriteTimeUtc(unrelated, DateTime.UtcNow.AddDays(-8));
        typeof(Viewer).GetMethod("CleanConversionCache", StaticMethod, null, Type.EmptyTypes, null).Invoke(null, null);
        Require(!File.Exists(old) && File.Exists(recent) && File.Exists(unrelated), "Cache retention removed the wrong files.");

        string source = Path.Combine(fixture, "foto[1]@.webp");
        File.Move(Path.Combine(fixture, "sample.webp"), source);
        var decode = typeof(Viewer).GetMethod("DecodePath", StaticMethod);
        Reject<IOException>(() => decode.Invoke(null,new object[] {
            Path.Combine(fixture,"unlisted.webp"),CancellationToken.None,false
        }));
        Func<bool, string> convert = thumbnail => (string)decode.Invoke(null, new object[] { source, CancellationToken.None, thumbnail });
        string full = convert(false);
        string small = convert(true);
        Require(full == convert(false) && small != full && File.Exists(small) &&
            Path.GetFileName(Path.GetDirectoryName(full)) == "Lorea-image-cache", "Cache keys or directory did not match.");
        File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(-5));
        Require(full != convert(false), "Cache did not invalidate when source modification time changed.");
        Console.WriteLine("PASS cache reuse, invalidation and selective cleanup.");
    }

    static void TestInstallerCleanup(Type updates, string fixture)
    {
        string old=Path.Combine(fixture,"Lorea-"+Guid.NewGuid().ToString("N"));
        string recent=Path.Combine(fixture,"Lorea-"+Guid.NewGuid().ToString("N"));
        string unrelated=Path.Combine(fixture,"Lorea-test-data");
        DateTime expired=DateTime.UtcNow.AddDays(-8);
        foreach (string folder in new[] { old,recent,unrelated }) {
            Directory.CreateDirectory(folder);
            string installer=Path.Combine(folder,"Lorea-Setup.exe");
            File.WriteAllBytes(installer,new byte[] { 1,2,3 });
            if(folder==recent) continue;
            File.SetLastWriteTimeUtc(installer,expired);
            Directory.SetLastWriteTimeUtc(folder,expired);
        }
        updates.GetMethod("CleanOldInstallers",StaticMethod).Invoke(null,null);
        Require(!Directory.Exists(old) && File.Exists(Path.Combine(recent,"Lorea-Setup.exe")) &&
            File.Exists(Path.Combine(unrelated,"Lorea-Setup.exe")), "Installer cleanup removed the wrong files.");
        Console.WriteLine("PASS installer cleanup retained recent and unrelated files.");
    }

    static void TestManifest(string executable)
    {
        IntPtr module = LoadLibraryEx(executable, IntPtr.Zero, 2);
        Require(module != IntPtr.Zero, "Could not read the executable resource.");
        try {
            IntPtr resource = FindResource(module, new IntPtr(1), new IntPtr(24));
            Require(resource != IntPtr.Zero, "The executable has no manifest.");
            int length = SizeofResource(module, resource);
            IntPtr pointer = LockResource(LoadResource(module, resource));
            Require(pointer != IntPtr.Zero && length > 0, "The manifest resource could not be read.");
            var bytes = new byte[length];
            Marshal.Copy(pointer, bytes, 0, length);
            var manifest = new XmlDocument();
            using (var stream = new MemoryStream(bytes)) manifest.Load(stream);
            var dpi = manifest.GetElementsByTagName("dpiAwareness", "http://schemas.microsoft.com/SMI/2016/WindowsSettings");
            Require(dpi.Count == 1 && dpi[0].InnerText.StartsWith("PerMonitorV2", StringComparison.Ordinal), "PerMonitorV2 is missing.");
        } finally { FreeLibrary(module); }
        Require(File.ReadAllText(executable + ".config").Contains("Switch.System.Windows.DoNotScaleForDpiChanges=false"),
            "Missing WPF DPI configuration.");
        Console.WriteLine("PASS embedded PerMonitorV2 manifest and WPF configuration.");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
    [DllImport("kernel32.dll")] static extern int SizeofResource(IntPtr module, IntPtr info);
    [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr module, IntPtr info);
    [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr resource);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
}
