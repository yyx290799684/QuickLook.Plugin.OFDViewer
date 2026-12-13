using Microsoft.Web.WebView2.Core;
using QuickLook.Plugin.OFD.Core;
using QuickLook.Plugin.OFD.Signatures;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace QuickLook.Plugin.OFD
{
    public partial class OFDPreview : UserControl
    {
        private string _ofdPath;
        private string _workDirectory;
        private bool _webViewReady;
        private bool _started;

        public OFDPreview()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        public void LoadFile(string path)
        {
            _ofdPath = path;
            if (_webViewReady && !_started)
                StartConversion();




        }

        private async void GetSignature(string ofdPath)
        {
            await Task.Delay(2000);
            var verifier = new OFDSignatureService();
            OFDVerificationSummary summary = verifier.VerifyFile(_ofdPath);


            string json = OFDSignatureJson.Serialize(summary);

            string script = "renderSignatureInfo(" + json + ");";
            File.WriteAllText(Path.Combine("C:\\Users\\yyx\\Desktop", "signature.json"), json, Encoding.UTF8);
            await Browser.ExecuteScriptAsync(script);

        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await Browser.EnsureCoreWebView2Async();
                Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _webViewReady = true;
                if (!String.IsNullOrEmpty(_ofdPath) && !_started)
                    StartConversion();
            }
            catch (Exception ex)
            {
                ShowError("WebView2 初始化失败：" + ex.Message);
            }
        }

        private async void StartConversion()
        {
            if (_started) return;
            _started = true;
            try
            {
                // 解压和 SVG 转换放在线程池，避免阻塞 QuickLook UI。
                var temp = await Task.Run(() => ConvertToTemporarySite(_ofdPath));
                _workDirectory = temp;

                Browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "ofd-preview.local", _workDirectory,
                    CoreWebView2HostResourceAccessKind.DenyCors);
                Browser.CoreWebView2.Navigate("https://ofd-preview.local/index.html");

                GetSignature(_ofdPath);

            }
            catch (Exception ex)
            {
                ShowError("OFD 解析或 SVG 转换失败：" + ex.Message);
            }
        }

        private static string ConvertToTemporarySite(string ofdPath)
        {
            var pluginDirectory = Path.GetDirectoryName(typeof(OFDPreview).Assembly.Location);
            var webDirectory = Path.Combine(pluginDirectory, "Web");
            if (!Directory.Exists(webDirectory))
                throw new DirectoryNotFoundException("插件 Web 目录不存在：" + webDirectory);

            var work = Path.Combine(Path.GetTempPath(),
                "QuickLook.OFD", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            Directory.CreateDirectory(Path.Combine(work, "pages"));

            try
            {
                File.Copy(Path.Combine(webDirectory, "index.html"), Path.Combine(work, "index.html"));
                File.Copy(Path.Combine(webDirectory, "viewer.css"), Path.Combine(work, "viewer.css"));
                File.Copy(Path.Combine(webDirectory, "viewer.js"), Path.Combine(work, "viewer.js"));

                using (var package = new OFDPackage(ofdPath))
                {
                    var document = new OFDParser().Parse(package);
                    var converter = new OFDToSvgConverter(package, document);
                    var pageNames = new System.Collections.Generic.List<string>();

                    for (int i = 0; i < document.Pages.Count; i++)
                    {
                        var svg = converter.ConvertPage(document.Pages[i]);
                        var fileName = "page-" + (i + 1) + ".svg";
                        File.WriteAllText(Path.Combine(work, "pages", fileName),
                            svg, new UTF8Encoding(false));
                        pageNames.Add("pages/" + fileName);
                    }

                    var manifest = "{\"pages\":[" +
                        String.Join(",", pageNames.ConvertAll(x => "\"" + x + "\"")) +
                        "]}";
                    File.WriteAllText(Path.Combine(work, "manifest.json"),
                        manifest, new UTF8Encoding(false));
                }

                return work;
            }
            catch
            {
                try { Directory.Delete(work, true); } catch { }
                throw;
            }
        }

        private void ShowError(string message)
        {
            try
            {
                if (Browser.CoreWebView2 != null)
                {
                    var safe = System.Security.SecurityElement.Escape(message);
                    Browser.NavigateToString("<html><meta charset='utf-8'><body style='font:14px Segoe UI;padding:24px;color:#900'>" +
                        safe + "</body></html>");
                }
            }
            catch { }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            try { Browser.CoreWebView2?.Stop(); } catch { }
        }

        public void Cleanup()
        {
            try
            {
                Browser.CoreWebView2?.Stop();
                if (!String.IsNullOrEmpty(_workDirectory) && Directory.Exists(_workDirectory))
                    Directory.Delete(_workDirectory, true);
            }
            catch { }
        }
    }
}
