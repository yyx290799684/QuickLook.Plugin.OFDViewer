using System.Collections.Generic;

namespace QuickLook.Plugin.OFD.Core
{
    internal sealed class OFDDocument
    {
        public string DocumentXmlPath { get; set; }
        public List<OFDPageInfo> Pages { get; } = new List<OFDPageInfo>();
        public Dictionary<string, string> Templates { get; } = new Dictionary<string, string>();
        public Dictionary<string, string> Fonts { get; } = new Dictionary<string, string>();
        public Dictionary<string, string> Images { get; } = new Dictionary<string, string>();
        public Dictionary<string, string> CompositeGraphics { get; } = new Dictionary<string, string>();
    }

    internal sealed class OFDPageInfo
    {
        public string Id { get; set; }
        public string ContentPath { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string TemplateId { get; set; }
    }
}
