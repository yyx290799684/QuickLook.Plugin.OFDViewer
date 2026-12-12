using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace QuickLook.Plugin.OFD.Core
{
    internal sealed class OFDPackage : IDisposable
    {
        private readonly ZipArchive _archive;

        public OFDPackage(string path)
        {
            _archive = ZipFile.OpenRead(path);
        }

        public bool Exists(string path)
        {
            return _archive.GetEntry(Normalize(path)) != null;
        }

        public XDocument ReadXml(string path)
        {
            var entry = _archive.GetEntry(Normalize(path));
            if (entry == null)
                throw new FileNotFoundException("OFD 内找不到 XML：" + path);

            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using (var stream = entry.Open())
            using (var reader = XmlReader.Create(stream, settings))
                return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        public byte[] ReadBytes(string path)
        {
            var entry = _archive.GetEntry(Normalize(path));
            if (entry == null)
                throw new FileNotFoundException("OFD 内找不到资源：" + path);

            using (var input = entry.Open())
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        public string[] Names()
        {
            return _archive.Entries.Select(x => x.FullName).ToArray();
        }

        public void Dispose()
        {
            _archive.Dispose();
        }

        public static string Normalize(string path)
        {
            var parts = (path ?? "").Replace('\\', '/').Split('/');
            var stack = new System.Collections.Generic.List<string>();
            foreach (var part in parts)
            {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..")
                {
                    if (stack.Count == 0)
                        throw new InvalidOperationException("OFD 资源路径越界。");
                    stack.RemoveAt(stack.Count - 1);
                }
                else stack.Add(part);
            }
            return String.Join("/", stack);
        }

        // relative is resolved against the directory containing baseFile.
        public static string Combine(string baseFile, string relative)
        {
            if (String.IsNullOrWhiteSpace(relative)) return Normalize(baseFile);
            relative = relative.Replace('\\', '/');
            if (relative.StartsWith("/")) return Normalize(relative.TrimStart('/'));

            var slash = (baseFile ?? "").LastIndexOf('/');
            var dir = slash >= 0 ? baseFile.Substring(0, slash + 1) : "";
            return Normalize(dir + relative);
        }

        public static string JoinDirectory(string directory, string file)
        {
            return Normalize((directory ?? "").TrimEnd('/') + "/" + (file ?? "").TrimStart('/'));
        }
    }
}
