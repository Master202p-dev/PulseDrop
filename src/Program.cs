using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Windows;

[assembly: AssemblyTitle("PulseDrop")]
[assembly: AssemblyDescription("Fast native YouTube & media downloader with glass UI")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("PulseDrop")]

namespace PulseDrop
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // Enforce TLS 1.2 before creating any WPF window
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            string langArg = null;
            string screenshotDir = null;
            string updatedFrom = null;
            bool sendLogsCli = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    langArg = args[++i];
                else if (string.Equals(args[i], "--screenshot-out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    screenshotDir = args[++i];
                else if (string.Equals(args[i], "--updated-from", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    updatedFrom = args[++i];
                else if (string.Equals(args[i], "--send-logs", StringComparison.OrdinalIgnoreCase) || string.Equals(args[i], "/sendlogs", StringComparison.OrdinalIgnoreCase))
                    sendLogsCli = true;
            }

            if (sendLogsCli)
            {
                AppSettings ls = Storage.LoadSettings();
                TelemetryClient.Init(AppInfo.Name, AppInfo.Version, TelemetryClient.DefaultEndpointUrl, ls.TelemetryEnabled, ls.InstallId, ls.Lang);
                TelemetryClient.RecordAction("cli_send_logs", true, 0, "manual");
                bool ok = TelemetryClient.SendActionLogNow("cli_send_logs");
                Environment.ExitCode = ok ? 0 : 1;
                return;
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
                        return;
                    }
                    string report = TelemetryClient.SaveCrashForNextLaunch("ui_unhandled", exArgs.Exception, null);
                    ShowCrashReportDialog(report);
                    exArgs.Handled = false;
                };

                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs ueArgs)
                {
                    Exception uex = ueArgs.ExceptionObject as Exception;
                    if (uex != null) TelemetryClient.SaveCrashForNextLaunch("domain_unhandled", uex, null);
                };

                System.Threading.Tasks.TaskScheduler.UnobservedTaskException += delegate (object s, System.Threading.Tasks.UnobservedTaskExceptionEventArgs teArgs)
                {
                    TelemetryClient.TrackEventAsync("error", "unobserved_task", teArgs.Exception, 0, false, null);
                    teArgs.SetObserved();
                };

                MainWindow win = new MainWindow();
                if (!string.IsNullOrEmpty(updatedFrom))
                    win.UpdatedFromVersion = updatedFrom;

                if (!string.IsNullOrEmpty(screenshotDir))
                {
                    win.SuppressFunnel = true;
                    win.SuppressConsentPrompt = true;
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
        private static void ShowCrashReportDialog(string reportJson)
        {
            try
            {
                string msg = Loc.T(
                    "PulseDrop завершился с ошибкой.\n\nОтправить анонимный отчёт о сбое (без ссылок, файлов и путей)?\n\nДа — отправить отчёт один раз\nНет — скопировать JSON в буфер\nОтмена — закрыть",
                    "PulseDrop encountered an unexpected error.\n\nSend a one-time anonymous crash report (no links, files, or paths)?\n\nYes — send report once\nNo — copy JSON to clipboard\nCancel — close");
                MessageBoxResult r = MessageBox.Show(msg, "PulseDrop Crash Report", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes)
                {
                    bool sent = TelemetryClient.SendReportNow(reportJson);
                    MessageBox.Show(
                        sent ? Loc.T("Отчёт отправлен. Спасибо!", "Report sent. Thank you!") : Loc.T("Не удалось отправить (нет сети).", "Could not send (offline)."),
                        "PulseDrop", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else if (r == MessageBoxResult.No)
                {
                    try { Clipboard.SetText(reportJson); } catch { }
                }
            }
            catch { }
        }
    }
}
