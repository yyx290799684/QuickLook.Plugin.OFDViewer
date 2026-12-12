using QuickLook.Common.Plugin;
using System;
using System.IO;
using System.Windows;

namespace QuickLook.Plugin.OFD
{
    // QuickLook IViewer plugin entry.
    // If your installed QuickLook.Common build has different interface signatures,
    // copy the signatures from the HelloWorld/OfficeViewer sample shipped with that exact build.
    public class Plugin : IViewer
    {
        public int Priority => 0;
        private OFDPreview _preview;

        public void Init()
        {
        }

        public bool CanHandle(string path)
        {
            return !String.IsNullOrEmpty(path) &&
                String.Equals(Path.GetExtension(path), ".ofd",
                    StringComparison.OrdinalIgnoreCase);
        }

        public void Prepare(string path, ContextObject context)
        {
            context.PreferredSize = new Size { Width = 800, Height = 600 };
        }


        public void Cleanup()
        {
            if (_preview != null)
            {
                _preview.Cleanup();
                _preview = null;
            }
        }

        public void View(string path, ContextObject context)
        {
            _preview = new OFDPreview();
            context.ViewerContent = _preview;
            context.IsBusy = true;
            _preview.LoadFile(path);
            context.IsBusy = false;
        }
    }
}
