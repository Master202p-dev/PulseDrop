using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Windows;

[assembly: AssemblyTitle("PulseDrop")]
[assembly: AssemblyDescription("Fast native YouTube & media downloader with animated glass UI")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("PulseDrop")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]

namespace PulseDrop
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Enforce TLS 1.2 & unlock 144+ FPS animations before creating any WPF window
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            SmoothWindowPhysics.UnlockHighRefreshRate();

            string langArg = null;
            string screenshotDir = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    langArg = args[++i];
                else if (string.Equals(args[i], "--screenshot-out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    screenshotDir = args[++i];
            }

            if (!string.IsNullOrEmpty(langArg))
            {
                AppSettings s = Storage.LoadSettings();
                s.Lang = string.Equals(langArg, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
                Storage.SaveSettings(s);
            }

            try
            {
                Application app = new Application();
                app.DispatcherUnhandledException += delegate (object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs exArgs)
                {
                    if (!string.IsNullOrEmpty(screenshotDir))
                    {
                        try { File.WriteAllText(Path.Combine(screenshotDir, "capture_error.txt"), exArgs.Exception.ToString()); } catch { }
                        exArgs.Handled = true;
                        app.Shutdown(2);
                    }
                };
                MainWindow win = new MainWindow();

                if (!string.IsNullOrEmpty(screenshotDir))
                {
                    win.ContentRendered += delegate
                    {
                        try
                        {
                            win.RenderScreenshots(screenshotDir);
                        }
                        catch (Exception ex)
                        {
                            try { File.WriteAllText(Path.Combine(screenshotDir, "capture_error.txt"), ex.ToString()); } catch { }
                        }
                        finally
                        {
                            win.Close();
                            app.Shutdown();
                        }
                    };
                }

                app.Run(win);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(screenshotDir))
                {
                    try { File.WriteAllText(Path.Combine(screenshotDir, "capture_error.txt"), ex.ToString()); } catch { }
                    Environment.ExitCode = 2;
                }
                else
                {
                    MessageBox.Show(ex.ToString(), "PulseDrop Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
