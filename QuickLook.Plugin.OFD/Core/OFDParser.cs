using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace QuickLook.Plugin.OFD.Core
{
    internal sealed class OFDParser
    {
        private static readonly XNamespace Ns = "http://www.ofdspec.org/2016";

        public OFDDocument Parse(OFDPackage package)
        {
            var ofdXml = package.ReadXml("OFD.xml");
            var docRoot = (string)ofdXml.Descendants(Ns + "DocRoot").FirstOrDefault();
            if (String.IsNullOrWhiteSpace(docRoot))
                throw new InvalidOperationException("OFD.xml 中缺少 DocRoot。");

            var documentPath = OFDPackage.Normalize(docRoot);
            var documentXml = package.ReadXml(documentPath);
            var result = new OFDDocument { DocumentXmlPath = documentPath };

            var commonData = documentXml.Root.Element(Ns + "CommonData");
            if (commonData == null)
                throw new InvalidOperationException("Document.xml 中缺少 CommonData。");

            foreach (var template in commonData.Elements(Ns + "TemplatePage"))
            {
                var id = (string)template.Attribute("ID");
                var location = (string)template.Attribute("BaseLoc");
                if (!String.IsNullOrEmpty(id) && !String.IsNullOrEmpty(location))
                    result.Templates[id] = OFDPackage.Combine(documentPath, location);
            }

            LoadResourceFile(package, result, commonData.Element(Ns + "PublicRes"));
            LoadResourceFile(package, result, commonData.Element(Ns + "DocumentRes"));

            var pagesElement = documentXml.Root.Element(Ns + "Pages");
            if (pagesElement != null)
            {
                foreach (var pageRef in pagesElement.Elements(Ns + "Page"))
                {
                    var baseLoc = (string)pageRef.Attribute("BaseLoc");
                    if (String.IsNullOrWhiteSpace(baseLoc)) continue;

                    var pagePath = OFDPackage.Combine(documentPath, baseLoc);
                    var pageXml = package.ReadXml(pagePath);
                    var physicalBox = pageXml.Descendants(Ns + "PhysicalBox").FirstOrDefault();
                    var box = ParseNumbers(physicalBox == null ? null : physicalBox.Value);

                    if (box.Length != 4 || box[2] <= 0 || box[3] <= 0)
                        throw new InvalidOperationException("页面 PhysicalBox 缺失或尺寸无效：" + pagePath);

                    var templateRef = pageXml.Root.Element(Ns + "Template");
                    result.Pages.Add(new OFDPageInfo
                    {
                        Id = (string)pageRef.Attribute("ID"),
                        ContentPath = pagePath,
                        Width = box[2],
                        Height = box[3],
                        TemplateId = templateRef == null ? null : (string)templateRef.Attribute("TemplateID")
                    });
                }
            }

            if (result.Pages.Count == 0)
                throw new InvalidOperationException("Document.xml 中没有可用页面。");

            return result;
        }

        private static void LoadResourceFile(OFDPackage package, OFDDocument document, XElement resourceRef)
        {
            if (resourceRef == null || String.IsNullOrWhiteSpace(resourceRef.Value)) return;

            var resourcePath = OFDPackage.Combine(document.DocumentXmlPath, resourceRef.Value.Trim());
            if (!package.Exists(resourcePath)) return;

            var xml = package.ReadXml(resourcePath);
            var baseLoc = (string)xml.Root.Attribute("BaseLoc") ?? "";
            var resourceDirectory = String.IsNullOrWhiteSpace(baseLoc)
                ? resourcePath.Substring(0, Math.Max(0, resourcePath.LastIndexOf('/') + 1)).TrimEnd('/')
                : OFDPackage.Combine(resourcePath, baseLoc);

            foreach (var font in xml.Descendants(Ns + "Font"))
            {
                var id = (string)font.Attribute("ID");
                var family = (string)font.Attribute("FamilyName")
                    ?? (string)font.Attribute("FontName") ?? "sans-serif";
                if (!String.IsNullOrEmpty(id)) document.Fonts[id] = family;
            }

            foreach (var media in xml.Descendants(Ns + "MultiMedia"))
            {
                var id = (string)media.Attribute("ID");
                var mediaFile = media.Element(Ns + "MediaFile");
                if (String.IsNullOrEmpty(id) || mediaFile == null) continue;
                document.Images[id] = OFDPackage.JoinDirectory(resourceDirectory, mediaFile.Value.Trim());
            }

            foreach (var unit in xml.Descendants(Ns + "CompositeGraphicUnit"))
            {
                var id = (string)unit.Attribute("ID");
                if (!String.IsNullOrEmpty(id))
                    document.CompositeGraphics[id] = resourcePath;
            }
        }

        private static double[] ParseNumbers(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return new double[0];
            var parts = value.Split(new[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            return parts.Select(x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        }
    }
}
