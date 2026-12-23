using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Still - Focus Timer")]
[assembly: AssemblyDescription("Local Windows productivity timer with a Windows XP-style interface")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

namespace Still
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool smoke = args.Contains("--smoke-test"), background = args.Contains("--background");
            string directory = smoke ? Path.Combine(Path.GetTempPath(), "Still-smoke-" + Guid.NewGuid().ToString("N")) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Still");
            string captures = "";
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (smoke && args[i] == "--data-dir") directory = Path.GetFullPath(args[i + 1]);
                if (smoke && args[i] == "--screenshots") captures = Path.GetFullPath(args[i + 1]);
            }
            bool created;
            string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            using (var mutex = new Mutex(true, smoke ? "Local\\Still-Smoke-" + Guid.NewGuid().ToString("N") : "Local\\Still-FocusTimer-" + sid, out created))
            {
                if (!created)
                {
                    Native.PostMessage(new IntPtr(0xffff), Native.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                bool smokePathsValidated = false;
                try
                {
                    if (smoke)
                    {
                        if (String.IsNullOrWhiteSpace(captures)) captures = Path.Combine(directory, "screenshots");
                        TestPathSafety.Validate(directory, captures, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Still"));
                        smokePathsValidated = true;
                    }
                    var store = new StateStore(directory);
                    store.SecureExistingStorage();
                    var engine = new SessionEngine(store, delegate { return DateTime.UtcNow; });
                    engine.ObserveExpiry();
                    if (background && !engine.IsActive && !smoke) { Native.UpdateStartup(false, false); return 0; }
                    using (var main = new MainForm(engine, smoke, background))
                    {
                        if (smoke)
                        {
                            main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-20000, -20000); main.ShowInTaskbar = false;
                            if (String.IsNullOrWhiteSpace(captures)) captures = Path.Combine(directory, "screenshots");
                            string captureDirectory = captures;
                            main.Shown += delegate {
                                var delay = new System.Windows.Forms.Timer { Interval = 450 };
                                delay.Tick += delegate {
                                    delay.Stop(); delay.Dispose();
                                    try { main.CaptureSmokeScreens(captureDirectory); File.WriteAllText(Path.Combine(captureDirectory, "smoke-result.txt"), "PASS: home, history, options, practice plan, lock preview, active timer, dark theme, help; no real lock or startup entry created."); }
                                    catch (Exception error) { Directory.CreateDirectory(captureDirectory); File.WriteAllText(Path.Combine(captureDirectory, "smoke-result.txt"), error.ToString()); Environment.ExitCode = 2; }
                                    finally { main.Close(); }
                                };
                                delay.Start();
                            };
                        }
                        Application.Run(main);
                    }
                    return Environment.ExitCode;
                }
                catch (Exception error)
                {
                    if (smoke) { if (smokePathsValidated) { Directory.CreateDirectory(directory); File.WriteAllText(Path.Combine(directory, "startup-error.txt"), error.ToString()); } return 2; }
                    try { Native.UpdateStartup(false, false); } catch { }
                    MessageBox.Show(error.Message + "\r\n\r\nStill has closed and released its lock screens. Your saved data has been left in place.", "Still - Could not continue", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                finally { if (created) mutex.ReleaseMutex(); }
            }
        }
    }
}
