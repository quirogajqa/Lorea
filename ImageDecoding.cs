// SPDX-License-Identifier: GPL-3.0-only
// Copyright (c) 2026 Lorea contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace Piccasa
{
    static class ImageDecoding
    {
        internal static void ConfigureImagePolicy(ProcessStartInfo info, string root)
        {
            string policy = Path.Combine(root,"thumbnail-policy");
            if (!File.Exists(Path.Combine(policy,"policy.xml"))) throw new IOException("Falta la política del decodificador.");
            info.EnvironmentVariables["MAGICK_CONFIGURE_PATH"] = policy;
            info.EnvironmentVariables["MAGICK_TEMPORARY_PATH"] = info.WorkingDirectory;
        }

        internal static void StopDecoder(Process process)
        {
            try {
                if (!process.HasExited) process.Kill();
            } catch (InvalidOperationException) {
            } catch (System.ComponentModel.Win32Exception) {
            }
            try { process.WaitForExit(2000); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        internal static void CleanWorkDirectory(string path)
        {
            try {
                var directory=new DirectoryInfo(path);
                if (!directory.Exists || (directory.Attributes&FileAttributes.ReparsePoint)!=0) return;
                foreach (var file in directory.EnumerateFiles()) {
                    if (!Regex.IsMatch(file.Name,@"\A(?:input\.[a-z0-9]+|validated\.svg|normalized\.svg|result\.png|thumb\.png|magick-[\w.-]+)\z")) continue;
                    try { file.Delete(); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                if (directory.GetFileSystemInfos().Length==0) directory.Delete();
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        internal static void CleanOldWorkDirectories(string root, string prefix)
        {
            try {
                var parent=new DirectoryInfo(root);
                if (!parent.Exists || (parent.Attributes&FileAttributes.ReparsePoint)!=0) return;
                DateTime cutoff=DateTime.UtcNow.AddDays(-7);
                foreach (var entry in parent.EnumerateDirectories(prefix+"*")) {
                    Guid id;
                    if (entry.Name.StartsWith(prefix,StringComparison.Ordinal) &&
                        Guid.TryParseExact(entry.Name.Substring(prefix.Length),"N",out id) &&
                        entry.LastWriteTimeUtc<cutoff)
                        CleanWorkDirectory(entry.FullName);
                }
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        const int SvgLimit = 8 * 1024 * 1024;
        const string SvgNamespace="http://www.w3.org/2000/svg";
        const string XlinkNamespace="http://www.w3.org/1999/xlink";
        static readonly HashSet<string> UnsafeSvgElements = new HashSet<string>(new[] {
            "script", "style", "foreignObject", "image", "feImage", "use", "animate",
            "animateMotion", "animateTransform", "animateColor", "set", "discard", "pattern", "mask", "filter"
        }, StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> SvgResourceElements = new HashSet<string>(new[] {
            "clipPath", "linearGradient", "radialGradient", "marker"
        }, StringComparer.OrdinalIgnoreCase);
        static readonly Regex SvgUrl = new Regex(@"url\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex LocalSvgUrl = new Regex(@"url\s*\(\s*(['""]?)#[\w.@:-]+\1\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex SvgFragment = new Regex(@"\A#[\w.@:-]+\z", RegexOptions.CultureInvariant);

        static XmlReaderSettings SafeSvgSettings()
        {
            return new XmlReaderSettings {
                DtdProcessing=DtdProcessing.Ignore, XmlResolver=null, IgnoreProcessingInstructions=true,
                IgnoreComments=true, MaxCharactersInDocument=SvgLimit, MaxCharactersFromEntities=1024
            };
        }

        internal static void StageImage(string input, string output, bool svg, bool compressed, CancellationToken cancellation)
        {
            long limit=svg ? SvgLimit : 1024L*1024*1024;
            using (var file=File.OpenRead(input)) {
                if (file.Length>limit) throw new InvalidDataException("El archivo supera el tamaño permitido.");
                using (var gzip=compressed ? new GZipStream(file,CompressionMode.Decompress,true) : null)
                using (var target=File.Create(output)) {
                    Stream source=(Stream)gzip ?? file;
                    byte[] buffer=new byte[65536];
                    int count;
                    while ((count=source.Read(buffer,0,buffer.Length))>0) {
                        cancellation.ThrowIfCancellationRequested();
                        if (target.Length+count>limit) throw new InvalidDataException("La imagen supera el tamaño permitido.");
                        target.Write(buffer,0,count);
                    }
                }
            }
        }

        internal static void PrepareSvg(string input, string output)
        {
            using (var reader=XmlReader.Create(input,SafeSvgSettings())) {
                reader.MoveToContent();
                if (reader.LocalName=="vector") {
                    int elements=0;
                    do {
                        CheckVectorBudget(reader,ref elements,10000);
                        if (reader.NodeType!=XmlNodeType.Element) continue;
                        while (reader.MoveToNextAttribute()) {
                            string value=reader.Value;
                            if (value.IndexOf('\\')>=0 || value.IndexOf('@')>=0 || value.Contains("/*") || SvgUrl.IsMatch(value))
                                throw new InvalidDataException("El vector Android contiene referencias no permitidas.");
                        }
                        reader.MoveToElement();
                    } while (reader.Read());
                } else {
                    if (reader.LocalName!="svg" || (reader.NamespaceURI!="" && reader.NamespaceURI!=SvgNamespace))
                        throw new InvalidDataException("El archivo no contiene un SVG ni un vector Android.");
                    using (var writer=XmlWriter.Create(output)) WriteSvg(reader,writer);
                    return;
                }
            }
            NormalizeAndroidVector(input,output);
        }

        static void CheckVectorBudget(XmlReader reader, ref int elements, int limit)
        {
            if (reader.Depth>128 || (reader.NodeType==XmlNodeType.Element && ++elements>limit))
                throw new InvalidDataException("El vector supera el límite de complejidad.");
        }

        static void WriteSvg(XmlReader reader, XmlWriter writer)
        {
            int elements=0, references=0, resourceDepth=-1, ignoredDepth=-1;
            do {
                CheckVectorBudget(reader,ref elements,50000);
                if (ignoredDepth>=0) {
                    if (reader.Depth==ignoredDepth && reader.NodeType==XmlNodeType.EndElement) ignoredDepth=-1;
                    continue;
                }
                if (reader.NodeType==XmlNodeType.Element) {
                    string element=reader.LocalName;
                    bool empty=reader.IsEmptyElement;
                    if (element=="metadata" || (reader.NamespaceURI!="" && reader.NamespaceURI!=SvgNamespace)) {
                        if (!empty) ignoredDepth=reader.Depth;
                        continue;
                    }
                    if (UnsafeSvgElements.Contains(element)) throw new InvalidDataException("El SVG contiene elementos no permitidos.");
                    if (resourceDepth<0 && SvgResourceElements.Contains(element)) resourceDepth=reader.Depth;
                    writer.WriteStartElement(reader.Prefix,element,reader.NamespaceURI);
                    while (reader.MoveToNextAttribute()) {
                        if (reader.NamespaceURI!="" && reader.NamespaceURI!=XlinkNamespace &&
                            reader.NamespaceURI!="http://www.w3.org/XML/1998/namespace") continue;
                        string name=reader.LocalName, value=reader.Value.Trim();
                        bool href=name.Equals("href",StringComparison.OrdinalIgnoreCase);
                        bool style=name.Equals("style",StringComparison.OrdinalIgnoreCase);
                        var urls=LocalSvgUrl.Matches(value);
                        int count=urls.Count+(href ? 1 : 0);
                        if (name.Equals("src",StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("base",StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("on",StringComparison.OrdinalIgnoreCase) ||
                            (href && !SvgFragment.IsMatch(value)) ||
                            (style && value.IndexOf('@')>=0) ||
                            (name!="id" && (value.IndexOf('\\')>=0 || value.Contains("/*"))) ||
                            SvgUrl.IsMatch(LocalSvgUrl.Replace(value,"")) ||
                            (count>0 && (resourceDepth>=0 || (references+=count)>2048)))
                            throw new InvalidDataException("El SVG contiene referencias no permitidas.");
                        writer.WriteAttributeString(reader.Prefix,name,reader.NamespaceURI,reader.Value);
                    }
                    reader.MoveToElement();
                    if (empty) {
                        writer.WriteEndElement();
                        if (resourceDepth==reader.Depth) resourceDepth=-1;
                    }
                } else if (reader.NodeType==XmlNodeType.EndElement) {
                    writer.WriteFullEndElement();
                    if (resourceDepth==reader.Depth) resourceDepth=-1;
                } else if (reader.NodeType==XmlNodeType.Whitespace || reader.NodeType==XmlNodeType.SignificantWhitespace) {
                    writer.WriteWhitespace(reader.Value);
                } else if (reader.NodeType==XmlNodeType.Text || reader.NodeType==XmlNodeType.CDATA) {
                    writer.WriteString(reader.Value);
                }
            } while (reader.Read());
        }
        internal static bool NormalizeAndroidVector(string input,string output)
        {
            var document=new XmlDocument { XmlResolver=null };
            using(var reader=XmlReader.Create(input,SafeSvgSettings())) {
                reader.MoveToContent();
                // Ordinary SVGs go directly to the renderer; only Android vectors need conversion.
                if(reader.LocalName!="vector") return false;
                document.Load(reader);
            }
            var root=document.DocumentElement;
            if(root==null || root.LocalName!="vector") return false;
            const string android="http://schemas.android.com/apk/res/android";
            string width=root.GetAttribute("viewportWidth",android),height=root.GetAttribute("viewportHeight",android);
            double w,h;
            if(!double.TryParse(width,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out w) || !double.TryParse(height,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out h) || !(w>0 && w<=32768 && h>0 && h<=32768)) throw new IOException("El vector Android no tiene dimensiones válidas.");
            using(var writer=XmlWriter.Create(output,new XmlWriterSettings { Encoding=Encoding.UTF8 })) {
                writer.WriteStartElement("svg","http://www.w3.org/2000/svg");
                writer.WriteAttributeString("width",width); writer.WriteAttributeString("height",height);
                writer.WriteAttributeString("viewBox","0 0 "+width+" "+height);
                int clipId=0;
                WriteAndroidPaths(root,writer,ref clipId);
                writer.WriteEndElement();
            }
            return true;
        }
        const string AndroidNamespace="http://schemas.android.com/apk/res/android";

        static void WriteAndroidPaths(XmlElement parent,XmlWriter writer,ref int clipId)
        {
            const string ns=AndroidNamespace;
            int openClips=0;
            foreach(XmlNode node in parent.ChildNodes) {
                var element=node as XmlElement;
                if(element==null) continue;
                if(element.LocalName=="group") {
                    writer.WriteStartElement("g");
                    var culture = System.Globalization.CultureInfo.InvariantCulture;
                    double px = ParseAndroidNumber(element, "pivotX", 0), py = ParseAndroidNumber(element, "pivotY", 0);
                    double tx = ParseAndroidNumber(element, "translateX", 0), ty = ParseAndroidNumber(element, "translateY", 0);
                    double rotation = ParseAndroidNumber(element, "rotation", 0);
                    double sx = ParseAndroidNumber(element, "scaleX", 1), sy = ParseAndroidNumber(element, "scaleY", 1);
                    writer.WriteAttributeString("transform",
                        "translate(" + tx.ToString(culture) + "," + ty.ToString(culture) + ") " +
                        "translate(" + px.ToString(culture) + "," + py.ToString(culture) + ") " +
                        "rotate(" + rotation.ToString(culture) + ") " +
                        "scale(" + sx.ToString(culture) + "," + sy.ToString(culture) + ") " +
                        "translate(" + (-px).ToString(culture) + "," + (-py).ToString(culture) + ")");
                    WriteAndroidPaths(element,writer,ref clipId);writer.WriteEndElement();
                } else if(element.LocalName=="path") {
                    writer.WriteStartElement("path");writer.WriteAttributeString("d",element.GetAttribute("pathData",ns));
                    WriteAndroidPaint(element,writer,"fill");
                    WriteAndroidPaint(element,writer,"stroke");
                    foreach(var pair in new[]{new[]{"strokeWidth","stroke-width"},new[]{"strokeLineCap","stroke-linecap"},new[]{"strokeLineJoin","stroke-linejoin"}}) if(element.HasAttribute(pair[0],ns)) writer.WriteAttributeString(pair[1],element.GetAttribute(pair[0],ns));
                    if(element.GetAttribute("fillType",ns)=="evenOdd") writer.WriteAttributeString("fill-rule","evenodd");
                    writer.WriteEndElement();
                } else if(element.LocalName=="clip-path") {
                    if(++clipId>64) throw new IOException("El vector Android contiene demasiados recortes.");
                    string id="clip-"+clipId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    writer.WriteStartElement("defs");
                    writer.WriteStartElement("clipPath");
                    writer.WriteAttributeString("id",id);
                    writer.WriteStartElement("path");
                    writer.WriteAttributeString("d",element.GetAttribute("pathData",ns));
                    if(element.GetAttribute("fillType",ns)=="evenOdd") writer.WriteAttributeString("clip-rule","evenodd");
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                    writer.WriteStartElement("g");
                    writer.WriteAttributeString("clip-path","url(#"+id+")");
                    openClips++;
                } else throw new IOException("Este vector Android contiene elementos aún no compatibles: "+element.LocalName);
            }
            while(openClips-->0) writer.WriteEndElement();
        }

        static double ParseAndroidNumber(XmlElement element, string name, double fallback)
        {
            string raw = element.GetAttribute(name, AndroidNamespace);
            if (string.IsNullOrEmpty(raw)) return fallback;
            double value;
            if (!double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ||
                double.IsNaN(value) || double.IsInfinity(value))
                throw new IOException("El vector Android contiene una transformación no válida.");
            return value;
        }

        static void WriteAndroidPaint(XmlElement element,XmlWriter writer,string paint)
        {
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            string color=element.GetAttribute(paint+"Color",AndroidNamespace);
            string alpha=element.GetAttribute(paint+"Alpha",AndroidNamespace);
            double opacity=1;
            if(alpha!="" && (!double.TryParse(alpha,System.Globalization.NumberStyles.Float,culture,out opacity) ||
                !(opacity>=0 && opacity<=1))) throw new IOException("El vector Android contiene una opacidad no válida.");
            if(color=="") color="none";
            else if(color[0]=='#') {
                string hex=color.Substring(1);
                uint parsed;
                if ((hex.Length!=3 && hex.Length!=4 && hex.Length!=6 && hex.Length!=8) ||
                    !uint.TryParse(hex,System.Globalization.NumberStyles.AllowHexSpecifier,culture,out parsed))
                    throw new IOException("El vector Android contiene un color no válido.");
                if(hex.Length==4 || hex.Length==8) {
                    int rgbDigits=hex.Length==4 ? 3 : 6;
                    opacity*=(parsed>>(rgbDigits*4))/(hex.Length==4 ? 15.0 : 255.0);
                    color="#"+hex.Substring(hex.Length-rgbDigits);
                }
            } else if(!Regex.IsMatch(color,@"\A[a-zA-Z]+\z")) {
                throw new IOException("El vector usa colores no compatibles de Android.");
            }
            writer.WriteAttributeString(paint,color);
            if(opacity!=1) writer.WriteAttributeString(paint+"-opacity",opacity.ToString(culture));
        }

    }
}
