using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Still
{
    internal static class IntegrationTests
    {
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int flags);
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS " + message); }
        [STAThread]
        static int Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if (args[0] == "--crash-probe") return CrashProbe(args[1]);
            string folder = Path.GetFullPath(args[0]); Directory.CreateDirectory(folder);
            DateTime now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
            var engine = new SessionEngine(new StateStore(folder), delegate { return now; }, false);
            ForegroundInfo foreground = new ForegroundInfo { Name = "firefox", Window = IntPtr.Zero };
            Rectangle[] displays = { new Rectangle(-28000, -28000, 1000, 700), new Rectangle(-26000, -28000, 1000, 700) };
            LockManager manager = null;
            using (var main = new MainForm(engine, true, false, delegate(MainForm form) { manager = new LockManager(form, delegate { return foreground; }, delegate { return displays; }, true); return manager; }))
            {
                engine.Start(60, "apps", "Work on assignment", new[] { new AppRule { Name = "Firefox", ProcessName = "firefox" } });
                manager.Tick(); Application.DoEvents(); Assert(manager.VisibleScreenCount == 1, "Selected program opens one lock screen");
                foreground.Name = System.IO.Path.GetFileNameWithoutExtension(Application.ExecutablePath); manager.Tick(); Assert(manager.Showing, "Lock stays present while its own controls have focus");
                foreground.Name = "notepad"; manager.Tick(); Assert(!manager.Showing, "Allowed work program releases the selected-program overlay");
                foreground.Name = "firefox"; manager.Tick(); Assert(manager.Showing, "Returning to a distracting program restores its overlay");
                now = now.AddSeconds(61); manager.Tick(); Assert(!manager.Showing, "Deadline releases overlays before history persistence");
                engine.ObserveExpiry();
                engine.Start(60, "break", "Take a break", null); manager.Tick(); Application.DoEvents(); Assert(manager.VisibleScreenCount == 2, "Computer break covers every connected display");
                displays = new[] { new Rectangle(-25000, -25000, 1024, 768) }; manager.Tick(); Assert(manager.VisibleScreenCount == 1, "Monitor change rebuilds the lock-screen coverage");
                now = now.AddSeconds(61); manager.Tick(); Assert(!manager.Showing, "Computer break releases at its deadline"); engine.ObserveExpiry();
                Assert(engine.State.History.Count == 2 && engine.State.History.All(h => h.Completed), "Both modes finish with one history entry each");
                engine.Start(60, "apps", "Resource lifecycle probe", new[] { new AppRule { Name = "Firefox", ProcessName = "firefox" } });
                int formsBefore = Application.OpenForms.Count;
                using (Process process = Process.GetCurrentProcess())
                {
                    int gdiBefore = GetGuiResources(process.Handle, 0), userBefore = GetGuiResources(process.Handle, 1);
                    for (int i = 0; i < 40; i++) { foreground.Name = "firefox"; manager.Tick(); Application.DoEvents(); foreground.Name = "notepad"; manager.Tick(); }
                    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Application.DoEvents();
                    int gdiAfter = GetGuiResources(process.Handle, 0), userAfter = GetGuiResources(process.Handle, 1);
                    Assert(!manager.Showing && Application.OpenForms.Count == formsBefore, "Repeated program switching leaves no orphan overlays");
                    Assert(gdiAfter <= gdiBefore + 20 && userAfter <= userBefore + 20, "Repeated program switching keeps GUI handles bounded");
                    Console.WriteLine("GUI handles after 40 switches: GDI " + gdiBefore + " -> " + gdiAfter + "; USER " + userBefore + " -> " + userAfter);
                }
                engine.EndEarly("Resource lifecycle probe complete");
                engine.Start(60, "break", "Disposal probe", null); manager.Tick(); Assert(manager.Showing, "Disposal probe has a passive overlay");
                main.Dispose(); Assert(!manager.Showing, "Disposing dashboard releases all owned overlays without FormClosed");
                Console.WriteLine("RESULT: foreground enforcement and multi-display integration passed; test windows stayed off-screen and non-activating.");
            }
            return 0;
        }
        static int CrashProbe(string folder)
        {
            var engine = new SessionEngine(new StateStore(folder), delegate { return DateTime.UtcNow; }, false);
            engine.Start(60, "break", "Crash recovery probe", null);
            LockManager manager = null;
            var main = new MainForm(engine, true, false, delegate(MainForm form) { manager = new LockManager(form, delegate { return new ForegroundInfo { Name = "notepad" }; }, delegate { return new[] { new Rectangle(-28000, -28000, 1000, 700) }; }, true); return manager; });
            main.StartPosition = FormStartPosition.Manual; main.Location = new Point(-24000, -24000); main.ShowInTaskbar = false;
            bool caught = false, shown = false;
            using (var failure = new Timer { Interval = 100 })
            {
                main.Shown += delegate { manager.Tick(); shown = manager.Showing; failure.Start(); };
                failure.Tick += delegate { failure.Stop(); throw new InvalidOperationException("Injected UI failure"); };
                try { using (main) Application.Run(main); }
                catch (InvalidOperationException error) { caught = error.Message == "Injected UI failure"; }
            }
            Assert(caught && shown && main.IsDisposed && !manager.Showing, "Unexpected UI exception unwinds and releases all passive lock screens");
            Assert(Application.OpenForms.Count == 0, "UI failure leaves no orphan forms");
            return 0;
        }
    }
}
