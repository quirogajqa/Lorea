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
        }

        const int SvgLimit = 8 * 1024 * 1024;
        static readonly HashSet<string> UnsafeSvgElements = new HashSet<string>(new[] {
            "script", "style", "foreignObject", "image", "feImage", "use", "animate",
            "animateMotion", "animateTransform", "animateColor", "set", "discard"
        }, StringComparer.OrdinalIgnoreCase);
        static readonly Regex SvgUrl = new Regex(@"url\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex LocalSvgUrl = new Regex(@"url\s*\(\s*(['""]?)#[\w.:-]+\1\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex SvgFragment = new Regex(@"\A#[\w.:-]+\z", RegexOptions.CultureInvariant);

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
                if (reader.LocalName!="svg" && reader.LocalName!="vector") throw new InvalidDataException("El archivo no contiene un SVG ni un vector Android.");
                do {
                    if (reader.Depth>128) throw new InvalidDataException("El vector contiene demasiados niveles.");
                    if (reader.NodeType!=XmlNodeType.Element) continue;
                    if (UnsafeSvgElements.Contains(reader.LocalName)) throw new InvalidDataException("El SVG contiene elementos no permitidos.");
                    while (reader.MoveToNextAttribute()) {
                        string name=reader.LocalName, value=reader.Value.Trim();
                        if (name.Equals("src",StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("base",StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("on",StringComparison.OrdinalIgnoreCase) ||
                            (name.Equals("href",StringComparison.OrdinalIgnoreCase) && !SvgFragment.IsMatch(value)) ||
                            value.IndexOf('\\')>=0 || value.IndexOf('@')>=0 || value.Contains("/*") ||
                            SvgUrl.IsMatch(LocalSvgUrl.Replace(value,"")))
                            throw new InvalidDataException("El SVG contiene referencias no permitidas.");
                    }
                    reader.MoveToElement();
                } while (reader.Read());
            }
            if (NormalizeAndroidVector(input,output)) return;
            // Rewrite the parsed XML so declarations and processing instructions never reach the renderer.
            var document=new XmlDocument { XmlResolver=null, PreserveWhitespace=true };
            using (var reader=XmlReader.Create(input,SafeSvgSettings())) document.Load(reader);
            document.Save(output);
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
            if(!double.TryParse(width,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out w) || !double.TryParse(height,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out h) || w<=0 || h<=0) throw new IOException("El vector Android no tiene dimensiones válidas.");
            using(var writer=XmlWriter.Create(output,new XmlWriterSettings { Encoding=Encoding.UTF8 })) {
                writer.WriteStartElement("svg","http://www.w3.org/2000/svg");
                writer.WriteAttributeString("width",width); writer.WriteAttributeString("height",height);
                writer.WriteAttributeString("viewBox","0 0 "+width+" "+height);
                WriteAndroidPaths(root,writer);
                writer.WriteEndElement();
            }
            return true;
        }
        static void WriteAndroidPaths(XmlElement parent,XmlWriter writer)
        {
            const string ns="http://schemas.android.com/apk/res/android";
            foreach(XmlNode node in parent.ChildNodes) {
                var element=node as XmlElement;
                if(element==null) continue;
                if(element.LocalName=="group") {
                    writer.WriteStartElement("g");
                    Func<string,string,string> value=(name,fallback)=>element.HasAttribute(name,ns) ? element.GetAttribute(name,ns) : fallback;
                    string px=value("pivotX","0"),py=value("pivotY","0");
                    writer.WriteAttributeString("transform","translate("+value("translateX","0")+","+value("translateY","0")+") translate("+px+","+py+") rotate("+value("rotation","0")+") scale("+value("scaleX","1")+","+value("scaleY","1")+") translate(-"+px+",-"+py+")");
                    WriteAndroidPaths(element,writer);writer.WriteEndElement();
                } else if(element.LocalName=="path") {
                    writer.WriteStartElement("path");writer.WriteAttributeString("d",element.GetAttribute("pathData",ns));
                    foreach(var pair in new[]{new[]{"fillColor","fill"},new[]{"strokeColor","stroke"}}) {
                        string color=element.GetAttribute(pair[0],ns);
                        if(color=="") color=pair[1]=="fill" ? "none" : "none";
                        if(color.StartsWith("@") || color.StartsWith("?")) throw new IOException("El vector usa colores externos de Android.");
                        if(color.Length==9 && color[0]=='#') {
                            writer.WriteAttributeString(pair[1]+"-opacity",(Convert.ToInt32(color.Substring(1,2),16)/255.0).ToString(System.Globalization.CultureInfo.InvariantCulture));
                            color="#"+color.Substring(3);
                        }
                        writer.WriteAttributeString(pair[1],color);
                    }
                    foreach(var pair in new[]{new[]{"strokeWidth","stroke-width"},new[]{"strokeLineCap","stroke-linecap"},new[]{"strokeLineJoin","stroke-linejoin"}}) if(element.HasAttribute(pair[0],ns)) writer.WriteAttributeString(pair[1],element.GetAttribute(pair[0],ns));
                    if(element.GetAttribute("fillType",ns)=="evenOdd") writer.WriteAttributeString("fill-rule","evenodd");
                    writer.WriteEndElement();
                } else throw new IOException("Este vector Android contiene elementos aún no compatibles: "+element.LocalName);
            }
        }

    }
}
