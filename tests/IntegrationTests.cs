using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Still
{
    internal static class IntegrationTests
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS " + message); }
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            string folder = Path.GetFullPath(args[0]); Directory.CreateDirectory(folder);
            DateTime now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
            var engine = new SessionEngine(new StateStore(folder), delegate { return now; }, false);
            ForegroundInfo foreground = new ForegroundInfo { Name = "firefox", Window = IntPtr.Zero };
            Rectangle[] displays = { new Rectangle(-28000, -28000, 1000, 700), new Rectangle(-26000, -28000, 1000, 700) };
            using (var main = new MainForm(engine, true, false))
            using (var manager = new LockManager(main, delegate { return foreground; }, delegate { return displays; }, true))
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
                Console.WriteLine("RESULT: foreground enforcement and multi-display integration passed; test windows stayed off-screen and non-activating.");
            }
            return 0;
        }
    }
}
