
using System;
using System.IO;
using System.Text;

namespace QuickLook.Plugin.OFD.Core
{
    public static class OFDLogger
    {
        private static readonly object LockObject = new object();

        private static readonly string LogDirectory =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuickLook",
                "Logs");

        private static readonly string LogFile =
            Path.Combine(LogDirectory, "QuickLook.Plugin.OFD.log");

        public static string LogPath
        {
            get { return LogFile; }
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        public static void Warning(string message)
        {
            Write("WARN", message, null);
        }

        public static void Error(string message, Exception ex = null)
        {
            Write("ERROR", message, ex);
        }

        public static void Write(string level, string message, Exception ex)
        {
            try
            {
                lock (LockObject)
                {
                    Directory.CreateDirectory(LogDirectory);

                    using (var writer = new StreamWriter(
                        LogFile,
                        true,
                        new UTF8Encoding(false)))
                    {
                        writer.WriteLine(
                            "[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] {2}",
                            DateTime.Now,
                            level,
                            message);

                        if (ex != null)
                        {
                            writer.WriteLine(ex.ToString());
                        }

                        writer.WriteLine();
                    }
                }
            }
            catch
            {
                // 日志写入失败不能影响插件预览
            }

            try
            {
                System.Diagnostics.Debug.WriteLine(
                    "[OFD][" + level + "] " + message);

                if (ex != null)
                    System.Diagnostics.Debug.WriteLine(ex);
            }
            catch
            {
            }
        }

        public static void Initialize()
        {
            Info("========== OFD Plugin Starting ==========");
            Info("Log file: " + LogFile);
            Info("Application: " + AppDomain.CurrentDomain.FriendlyName);
            Info("64-bit process: " + Environment.Is64BitProcess);
            Info("OS: " + Environment.OSVersion);
            Info(".NET: " + Environment.Version);

            AppDomain.CurrentDomain.UnhandledException +=
                (sender, args) =>
                {
                    var ex = args.ExceptionObject as Exception;

                    Error(
                        "AppDomain UnhandledException. IsTerminating=" +
                        args.IsTerminating,
                        ex);
                };

            System.Threading.Tasks.TaskScheduler.UnobservedTaskException +=
                (sender, args) =>
                {
                    Error(
                        "UnobservedTaskException",
                        args.Exception);

                    args.SetObserved();
                };
        }
    }
}
