using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Ritmo
{
    public sealed class Language
    {
        public string id, name, file, template;
        public string Relative => ".ritmo/" + id + "/" + file;
        public byte[] Render(int number) => id == "scratch" ? Scratch(number) :
            Data.Utf8.GetBytes(template.Replace("@", number.ToString()));

        // Recognise only a byte-for-byte copy of one of our examples (including CRLF checkouts).
        public int Previous(byte[] bytes)
        {
            string text;
            if (id == "scratch")
            {
                using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
                {
                    var project = zip.GetEntry("project.json");
                    Data.Need(project != null && project.Length < 64000, Data.L("Unrecognized Scratch project.", "Projeto Scratch desconhecido."));
                    using (var sr = new StreamReader(project.Open())) text = sr.ReadToEnd();
                }
            }
            else
            {
                text = Data.Utf8.GetString(bytes).Replace("\r\n", "\n");
                bytes = Data.Utf8.GetBytes(text);
            }
            var finds = Regex.Matches(text, id == "scratch" ? @"\x22NUM1\x22:\[1,\[4,\x22(\d+)" : @"\b(\d{1,4})\b");
            foreach (Match match in finds)
                if (int.TryParse(match.Groups[1].Value, out int n) && n > 0 && n <= 997 && bytes.SequenceEqual(Render(n))) return n;
            throw new InvalidOperationException(Data.L("The example was modified or belongs to another project. Check ", "Exemplo modificado ou de outra origem. Confira ") + Relative + ".");
        }

        // Scratch 3 stores its blocks, stage and sprite in a ZIP archive.
        static byte[] Scratch(int n)
        {
            using (var memory = new MemoryStream())
            {
                using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                {
                    void Write(string path, string text)
                    {
                        var entry = archive.CreateEntry(path, CompressionLevel.NoCompression);
                        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                        using (var writer = new StreamWriter(entry.Open(), Data.Utf8)) writer.Write(text);
                    }
                    object Costume(string name, int w, int h, string drawing)
                    {
                        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {w} {h}' width='{w}' height='{h}'>{drawing}</svg>";
                        using (var md5 = MD5.Create())
                        {
                            string hash = BitConverter.ToString(md5.ComputeHash(Data.Utf8.GetBytes(svg))).Replace("-", "").ToLowerInvariant();
                            Write(hash + ".svg", svg);
                            return new { name, assetId = hash, dataFormat = "svg", md5ext = hash+".svg",
                                bitmapResolution = 1, rotationCenterX = w/2, rotationCenterY = h/2 };
                        }
                    }
                    var stage = Costume("Backdrop",480,360,"<rect width='480' height='360' fill='#f4f2ff'/>");
                    var sprite = Costume("Ritmo",80,80,"<rect x='2' y='2' width='76' height='76' rx='20' fill='#7044ea'/>");
                    var empty = new object();
                    var none = Array.Empty<object>();
                    var blocks = new {
                        start = new {opcode="event_whenflagclicked",next="say",parent=(string)null,inputs=empty,fields=empty,shadow=false,topLevel=true,x=60,y=60},
                        say = new {opcode="looks_say",next=(string)null,parent="start",inputs=new {MESSAGE=new object[]{3,"square",new object[]{10,""}}},fields=empty,shadow=false,topLevel=false},
                        square = new {opcode="operator_multiply",next=(string)null,parent="say",inputs=new {
                            NUM1=new object[]{1,new object[]{4,n.ToString()}}, NUM2=new object[]{1,new object[]{4,n.ToString()}}
                        },fields=empty,shadow=false,topLevel=false}
                    };
                    Write("project.json", Data.Json(new {
                        targets = new object[] {
                            new {isStage=true,name="Stage",variables=empty,lists=empty,broadcasts=empty,blocks=empty,comments=empty,currentCostume=0,costumes=new[]{stage},sounds=none,volume=100,layerOrder=0,tempo=60,videoTransparency=50,videoState="off",textToSpeechLanguage=(string)null},
                            new {isStage=false,name="Ritmo",variables=empty,lists=empty,broadcasts=empty,blocks,comments=empty,currentCostume=0,costumes=new[]{sprite},sounds=none,volume=100,layerOrder=1,visible=true,x=0,y=0,size=100,direction=90,draggable=false,rotationStyle="all around"}
                        },monitors=none,extensions=none,meta=new {semver="3.0.0",vm="3.0.0",agent="Ritmo"}
                    }));
                }
                return memory.ToArray();
            }
        }
    }
}
