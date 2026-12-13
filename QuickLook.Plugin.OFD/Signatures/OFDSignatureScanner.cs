using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;

namespace QuickLook.Plugin.OFD.Signatures
{
    internal sealed class OFDSignatureScanItem
    {
        public string SignatureId { get; set; }
        public string SignatureType { get; set; }
        public string SignatureXmlPath { get; set; }
        public byte[] SignatureXmlBytes { get; set; }
        public byte[] SignedValueBytes { get; set; }
        public string SignatureMethod { get; set; }
        public string CheckMethod { get; set; }
        public List<OFDSignatureReference> References { get; private set; }

        public OFDSignatureScanItem()
        {
            References = new List<OFDSignatureReference>();
        }
    }

    internal sealed class OFDSignatureReference
    {
        public string FileRef { get; set; }
        public string CheckValue { get; set; }
    }

    internal static class OFDSignatureScanner
    {
        public static List<OFDSignatureScanItem> Scan(
        ZipArchive archive,
        out List<string> diagnostics)
        {
            if (archive == null)
                throw new ArgumentNullException("archive");

            diagnostics = new List<string>();
            var results = new List<OFDSignatureScanItem>();

            // 先记录 ZIP 中的签名清单路径，方便排查。
            var signatureLists = archive.Entries
                .Where(e =>
                {
                    string path = e.FullName.Replace('\\', '/').TrimStart('/');
                    return path.EndsWith(
                        "Signs/Signatures.xml",
                        StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            diagnostics.Add("ZIP 文件条目数量：" + archive.Entries.Count);
            diagnostics.Add("找到签名清单数量：" + signatureLists.Count);

            foreach (var listEntry in signatureLists)
            {
                diagnostics.Add("签名清单：" + listEntry.FullName);

                XmlDocument listDoc = LoadXml(ReadEntry(listEntry));

                // 使用 LocalName，兼容默认命名空间和带前缀命名空间。
                List<XmlElement> signatureNodes =
                    GetElementsByLocalName(listDoc, "Signature");

                diagnostics.Add(
                    "清单中的 Signature 节点数量：" + signatureNodes.Count);

                foreach (XmlElement element in signatureNodes)
                {
                    string baseLoc = GetAttribute(element, "BaseLoc");
                    string id = GetAttribute(element, "ID");
                    string type = GetAttribute(element, "Type");

                    diagnostics.Add(
                        "签名节点 ID=" + id +
                        ", Type=" + type +
                        ", BaseLoc=" + baseLoc);

                    if (string.IsNullOrWhiteSpace(baseLoc))
                    {
                        diagnostics.Add("跳过：Signature 节点没有 BaseLoc。");
                        continue;
                    }

                    string signatureXmlPath =
                        ResolveOFDPath(listEntry.FullName, baseLoc);

                    ZipArchiveEntry signatureEntry =
                        FindEntry(archive, signatureXmlPath);

                    if (signatureEntry == null)
                    {
                        diagnostics.Add(
                            "找不到 Signature.xml：" + signatureXmlPath);
                        continue;
                    }

                    byte[] signatureXmlBytes = ReadEntry(signatureEntry);
                    XmlDocument signatureDoc = LoadXml(signatureXmlBytes);

                    var item = new OFDSignatureScanItem
                    {
                        SignatureId = id,
                        SignatureType = type,
                        SignatureXmlPath = signatureXmlPath,
                        SignatureXmlBytes = signatureXmlBytes
                    };

                    XmlNode methodNode =
                        GetFirstElementByLocalName(signatureDoc, "SignatureMethod");

                    if (methodNode != null)
                        item.SignatureMethod = methodNode.InnerText.Trim();

                    XmlNode referencesNode =
                        GetFirstElementByLocalName(signatureDoc, "References");

                    if (referencesNode != null)
                    {
                        XmlElement referencesElement =
                            referencesNode as XmlElement;

                        item.CheckMethod = referencesElement == null
                            ? null
                            : GetAttribute(referencesElement, "CheckMethod");

                        foreach (XmlNode refNode in referencesNode.ChildNodes)
                        {
                            XmlElement refElement = refNode as XmlElement;

                            if (refElement == null ||
                                !string.Equals(
                                    refElement.LocalName,
                                    "Reference",
                                    StringComparison.Ordinal))
                                continue;

                            item.References.Add(new OFDSignatureReference
                            {
                                FileRef = GetAttribute(refElement, "FileRef"),
                                CheckValue = GetChildText(refElement, "CheckValue")
                            });
                        }
                    }

                    string signedValueLoc =
                        GetChildText(signatureDoc.DocumentElement, "SignedValue");

                    if (string.IsNullOrWhiteSpace(signedValueLoc))
                    {
                        diagnostics.Add(
                            "签名文件没有找到 SignedValue：" + signatureXmlPath);
                    }
                    else
                    {
                        string signedValuePath =
                            ResolveOFDPath(signatureXmlPath, signedValueLoc);

                        ZipArchiveEntry signedValueEntry =
                            FindEntry(archive, signedValuePath);

                        if (signedValueEntry != null)
                        {
                            item.SignedValueBytes = ReadEntry(signedValueEntry);
                            diagnostics.Add(
                                "找到 SignedValue：" + signedValuePath);
                        }
                        else
                        {
                            try
                            {
                                item.SignedValueBytes =
                                    Convert.FromBase64String(signedValueLoc.Trim());

                                diagnostics.Add("SignedValue 按 Base64 内容读取。");
                            }
                            catch
                            {
                                diagnostics.Add(
                                    "找不到 SignedValue 文件：" + signedValuePath);
                            }
                        }
                    }

                    diagnostics.Add(
                        "已扫描签名 ID=" + item.SignatureId +
                        "，Reference 数量=" + item.References.Count);

                    results.Add(item);
                }
            }

            diagnostics.Add("最终扫描到签名数量：" + results.Count);

            return results;
        }

        // 保留旧接口，避免其他调用位置报错。
        public static List<OFDSignatureScanItem> Scan(ZipArchive archive)
        {
            List<string> ignored;
            return Scan(archive, out ignored);
        }

        private static List<XmlElement> GetElementsByLocalName(
            XmlDocument document, string localName)
        {
            var result = new List<XmlElement>();

            if (document == null || document.DocumentElement == null)
                return result;

            foreach (XmlNode node in document.GetElementsByTagName("*"))
            {
                XmlElement element = node as XmlElement;

                if (element != null &&
                    string.Equals(
                        element.LocalName,
                        localName,
                        StringComparison.Ordinal))
                {
                    result.Add(element);
                }
            }

            return result;
        }

        private static XmlNode GetFirstElementByLocalName(
            XmlDocument document, string localName)
        {
            return GetElementsByLocalName(document, localName)
                .FirstOrDefault();
        }

        private static XmlDocument LoadXml(byte[] bytes)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };

            var doc = new XmlDocument
            {
                XmlResolver = null
            };

            using (var stream = new MemoryStream(bytes))
            using (XmlReader reader = XmlReader.Create(stream, settings))
            {
                doc.Load(reader);
            }

            return doc;
        }

        private static string GetAttribute(XmlElement element, string name)
        {
            return element.HasAttribute(name)
                ? element.GetAttribute(name).Trim()
                : null;
        }

        private static string GetChildText(XmlNode parent, string localName)
        {
            if (parent == null)
                return null;

            foreach (XmlNode child in parent.ChildNodes)
            {
                if (child.NodeType == XmlNodeType.Element &&
                    string.Equals(
                        child.LocalName,
                        localName,
                        StringComparison.Ordinal))
                {
                    return child.InnerText.Trim();
                }
            }

            return null;
        }

        private static byte[] ReadEntry(ZipArchiveEntry entry)
        {
            const long MaxXmlOrSignatureSize = 32 * 1024 * 1024;

            if (entry.Length > MaxXmlOrSignatureSize)
                throw new InvalidDataException(
                    "OFD 签名相关文件超过允许大小：" + entry.FullName);

            using (Stream input = entry.Open())
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        private static ZipArchiveEntry FindEntry(
            ZipArchive archive, string path)
        {
            string normalized = NormalizePath(path);

            return archive.Entries.FirstOrDefault(e =>
                string.Equals(
                    NormalizePath(e.FullName),
                    normalized,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static string ResolveOFDPath(
            string currentFilePath, string referencedPath)
        {
            if (string.IsNullOrWhiteSpace(referencedPath))
                return null;

            string path = referencedPath.Trim().Replace('\\', '/');

            // OFD 以 / 开头的路径从包根目录开始。
            if (path.StartsWith("/", StringComparison.Ordinal))
                return NormalizePath(path);

            // 相对路径以当前 XML 所在目录为基准。
            int slash = currentFilePath.LastIndexOf('/');
            string baseDirectory = slash >= 0
                ? currentFilePath.Substring(0, slash + 1)
                : string.Empty;

            return NormalizePath(baseDirectory + path);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            var parts = new List<string>();

            foreach (string part in path.Replace('\\', '/').Split('/'))
            {
                if (part.Length == 0 || part == ".")
                    continue;

                if (part == "..")
                {
                    if (parts.Count == 0)
                        throw new InvalidDataException(
                            "OFD 内部路径越界：" + path);

                    parts.RemoveAt(parts.Count - 1);
                    continue;
                }

                parts.Add(part);
            }

            return string.Join("/", parts);
        }
    }
}