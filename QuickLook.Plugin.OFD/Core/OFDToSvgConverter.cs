using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace QuickLook.Plugin.OFD.Core
{
    // 针对当前发票样例实现常见 OFD 页面对象到 SVG 的转换。
    // OFD 长度单位按 mm 保留；CTM 按 SVG matrix(a b c d e f) 输出。
    internal sealed class OFDToSvgConverter
    {
        private static readonly XNamespace Ns = "http://www.ofdspec.org/2016";
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
        private readonly OFDPackage _package;
        private readonly OFDDocument _document;

        public OFDToSvgConverter(OFDPackage package, OFDDocument document)
        {
            _package = package;
            _document = document;
        }

        public string ConvertPage(OFDPageInfo page)
        {
            var root = new XElement(Svg + "svg",
                new XAttribute("width", F(page.Width) + "mm"),
                new XAttribute("height", F(page.Height) + "mm"),
                new XAttribute("viewBox", "0 0 " + F(page.Width) + " " + F(page.Height)));

            root.Add(new XElement(Svg + "rect",
                new XAttribute("x", "0"), new XAttribute("y", "0"),
                new XAttribute("width", F(page.Width)),
                new XAttribute("height", F(page.Height)),
                new XAttribute("fill", "#ffffff")));

            // 当前样例模板位于页面背景层，先绘制模板，再绘制页面正文。
            if (!String.IsNullOrEmpty(page.TemplateId) &&
                _document.Templates.ContainsKey(page.TemplateId))
            {
                var templateXml = _package.ReadXml(_document.Templates[page.TemplateId]);
                RenderPageContent(root, templateXml.Root);
            }

            var pageXml = _package.ReadXml(page.ContentPath);
            RenderPageContent(root, pageXml.Root);
            return new XDocument(root).ToString(SaveOptions.DisableFormatting);
        }

        private void RenderPageContent(XElement svgRoot, XElement ofdPage)
        {
            var content = ofdPage.Element(Ns + "Content");
            if (content == null) return;

            foreach (var layer in content.Elements(Ns + "Layer"))
            {
                foreach (var obj in layer.Elements())
                    RenderObject(svgRoot, obj, 0);
            }
        }

        private void RenderObject(XElement parent, XElement obj, int depth)
        {
            if (depth > 16) return;

            switch (obj.Name.LocalName)
            {
                case "PathObject":
                    RenderPath(parent, obj);
                    break;
                case "TextObject":
                    RenderText(parent, obj);
                    break;
                case "ImageObject":
                    RenderImage(parent, obj);
                    break;
                case "CompositeObject":
                    RenderComposite(parent, obj, depth + 1);
                    break;
            }
        }

        private void RenderComposite(XElement parent, XElement obj, int depth)
        {
            var resourceId = (string)obj.Attribute("ResourceID");
            var boundary = Numbers((string)obj.Attribute("Boundary"));
            if (String.IsNullOrEmpty(resourceId) || boundary.Length != 4 ||
                !_document.CompositeGraphics.ContainsKey(resourceId)) return;

            var resourcePath = _document.CompositeGraphics[resourceId];
            var resourceXml = _package.ReadXml(resourcePath);
            var unit = resourceXml.Descendants(Ns + "CompositeGraphicUnit")
                .FirstOrDefault(x => (string)x.Attribute("ID") == resourceId);
            if (unit == null) return;

            // 此发票的复合图形内容自身按 30x20 mm 编排，和 CompositeGraphicUnit
            // 上记录的页面画布尺寸 210x297 不同；对象 Boundary 是最终放置框。
            // 因此此样例使用平移放置，不按 Unit Width/Height 再缩放。
            var group = new XElement(Svg + "g",
                new XAttribute("transform", "translate(" + F(boundary[0]) + " " + F(boundary[1]) + ")"));

            foreach (var pageBlock in unit.Descendants(Ns + "PageBlock"))
                foreach (var child in pageBlock.Elements())
                    RenderObject(group, child, depth + 1);

            parent.Add(group);
        }

        private void RenderPath(XElement parent, XElement obj)
        {
            var boundary = Numbers((string)obj.Attribute("Boundary"));
            var abbreviated = (string)obj.Element(Ns + "AbbreviatedData");
            if (boundary.Length != 4 || String.IsNullOrWhiteSpace(abbreviated)) return;

            var pathData = ConvertAbbreviatedPath(abbreviated);
            if (String.IsNullOrWhiteSpace(pathData)) return;

            var transform = "translate(" + F(boundary[0]) + " " + F(boundary[1]) + ")";
            var ctm = Numbers((string)obj.Attribute("CTM"));
            if (ctm.Length == 6)
                transform += " matrix(" + String.Join(" ", ctm.Select(F)) + ")";

            var fillAttr = (string)obj.Attribute("Fill");
            var strokeAttr = (string)obj.Attribute("Stroke");
            var fill = fillAttr == null
                ? obj.Element(Ns + "FillColor") != null
                : String.Equals(fillAttr, "true", StringComparison.OrdinalIgnoreCase);
            var stroke = strokeAttr == null
                ? obj.Element(Ns + "StrokeColor") != null
                : String.Equals(strokeAttr, "true", StringComparison.OrdinalIgnoreCase);

            var path = new XElement(Svg + "path",
                new XAttribute("d", pathData),
                new XAttribute("transform", transform),
                new XAttribute("fill", fill ? ColorOf(obj.Element(Ns + "FillColor")) : "none"),
                new XAttribute("stroke", stroke ? ColorOf(obj.Element(Ns + "StrokeColor")) : "none"));

            var lineWidth = (string)obj.Attribute("LineWidth");
            if (!String.IsNullOrWhiteSpace(lineWidth))
                path.SetAttributeValue("stroke-width", lineWidth);
            var dash = (string)obj.Attribute("DashPattern");
            if (!String.IsNullOrWhiteSpace(dash))
                path.SetAttributeValue("stroke-dasharray", dash);
            var dashOffset = (string)obj.Attribute("DashOffset");
            if (!String.IsNullOrWhiteSpace(dashOffset))
                path.SetAttributeValue("stroke-dashoffset", dashOffset);
            if (String.Equals((string)obj.Attribute("Rule"), "Even-Odd", StringComparison.OrdinalIgnoreCase))
                path.SetAttributeValue("fill-rule", "evenodd");

            parent.Add(path);
        }

        private void RenderText(XElement parent, XElement obj)
        {
            var boundary = Numbers((string)obj.Attribute("Boundary"));
            var code = obj.Element(Ns + "TextCode");
            if (boundary.Length != 4 || code == null) return;

            var x = Number((string)code.Attribute("X"), 0);
            var y = Number((string)code.Attribute("Y"), 0);
            var size = Number((string)obj.Attribute("Size"), 3.5);
            var fontId = (string)obj.Attribute("Font");
            var family = fontId != null && _document.Fonts.ContainsKey(fontId)
                ? _document.Fonts[fontId] : "sans-serif";

            var transform = "translate(" + F(boundary[0]) + " " + F(boundary[1]) + ")";
            var ctm = Numbers((string)obj.Attribute("CTM"));
            if (ctm.Length == 6)
                transform += " matrix(" + String.Join(" ", ctm.Select(F)) + ")";

            var text = new XElement(Svg + "text",
                new XAttribute("x", F(x)),
                new XAttribute("y", F(y)),
                new XAttribute("font-family", family + ", sans-serif"),
                new XAttribute("font-size", F(size)),
                new XAttribute("fill", ColorOf(obj.Element(Ns + "FillColor"))),
                new XAttribute(XNamespace.Xml + "space", "preserve"));

            var content = code.Value;
            var delta = Numbers((string)code.Attribute("DeltaX"));
            if (delta.Length > 0 && content.Length == delta.Length)
            {
                for (int i = 0; i < content.Length; i++)
                {
                    var span = new XElement(Svg + "tspan", content[i].ToString());
                    if (i > 0) span.SetAttributeValue("dx", F(delta[i - 1]));
                    text.Add(span);
                }
            }
            else
            {
                text.Value = content;
            }

            parent.Add(new XElement(Svg + "g",
                new XAttribute("transform", transform), text));
        }

        private void RenderImage(XElement parent, XElement obj)
        {
            var resourceId = (string)obj.Attribute("ResourceID");
            var boundary = Numbers((string)obj.Attribute("Boundary"));
            if (String.IsNullOrEmpty(resourceId) || boundary.Length != 4 ||
                !_document.Images.ContainsKey(resourceId)) return;

            var resourcePath = _document.Images[resourceId];
            var bytes = _package.ReadBytes(resourcePath);
            var ext = System.IO.Path.GetExtension(resourcePath).ToLowerInvariant();
            var mime = ext == ".jpg" || ext == ".jpeg" ? "image/jpeg" :
                       ext == ".gif" ? "image/gif" : "image/png";
            var dataUri = "data:" + mime + ";base64," + Convert.ToBase64String(bytes);

            // OFD ImageObject 的 CTM 定义图片局部坐标到页面坐标的变换。
            // 样例二维码 CTM=scale(20,20)，局部图像为 1x1，Boundary 提供放置原点。
            var transform = "translate(" + F(boundary[0]) + " " + F(boundary[1]) + ")";
            var ctm = Numbers((string)obj.Attribute("CTM"));
            double imageWidth = 1, imageHeight = 1;
            if (ctm.Length == 6)
                transform += " matrix(" + String.Join(" ", ctm.Select(F)) + ")";
            else
            {
                imageWidth = boundary[2];
                imageHeight = boundary[3];
            }

            parent.Add(new XElement(Svg + "image",
                new XAttribute("x", "0"),
                new XAttribute("y", "0"),
                new XAttribute("width", F(imageWidth)),
                new XAttribute("height", F(imageHeight)),
                new XAttribute("transform", transform),
                new XAttribute("href", dataUri),
                new XAttribute("preserveAspectRatio", "none")));
        }

        private static string ConvertAbbreviatedPath(string source)
        {
            // 当前样例使用 M/L/B/C：B 为三次贝塞尔曲线，C 为闭合路径。
            // 转成 SVG 的 M/L/C/Z。其余不支持命令会被跳过，不伪装成完整 OFD Path parser。
            var tokenPattern = new Regex(@"[MLBCQHVZ]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?",
                RegexOptions.IgnoreCase);
            var tokens = tokenPattern.Matches(source).Cast<Match>()
                .Select(m => m.Value).ToList();

            var output = new StringBuilder();
            int i = 0;
            while (i < tokens.Count)
            {
                var command = tokens[i++];
                if (Regex.IsMatch(command, @"^[A-Za-z]$"))
                {
                    var upper = command.ToUpperInvariant();
                    if (upper == "C")
                    {
                        output.Append(" Z ");
                        continue;
                    }

                    string svgCommand = upper == "B" ? "C" : upper;
                    int count = (upper == "M" || upper == "L") ? 2 :
                                (upper == "B" || upper == "Q") ? (upper == "B" ? 6 : 4) :
                                (upper == "H" || upper == "V") ? 1 : 0;
                    if (count == 0) continue;

                    if (i + count > tokens.Count) break;
                    output.Append(svgCommand).Append(' ');
                    for (int n = 0; n < count; n++)
                        output.Append(tokens[i++]).Append(' ');
                }
                else
                {
                    // 略过孤立数字，防止输出无效 SVG path。
                }
            }
            return output.ToString().Trim();
        }

        private static string ColorOf(XElement color)
        {
            if (color == null) return "#000000";
            var values = Numbers((string)color.Attribute("Value"));
            if (values.Length < 3) return "#000000";
            return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}",
                Clamp(values[0]), Clamp(values[1]), Clamp(values[2]));
        }

        private static int Clamp(double value)
        {
            return Math.Max(0, Math.Min(255, (int)Math.Round(value)));
        }

        private static double[] Numbers(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return new double[0];
            return Regex.Matches(value, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")
                .Cast<Match>()
                .Select(m => Double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
        }

        private static double Number(string value, double fallback)
        {
            double result;
            return Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                ? result : fallback;
        }

        private static string F(double value)
        {
            return value.ToString("0.#####", CultureInfo.InvariantCulture);
        }
    }
}
