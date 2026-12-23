using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Still
{
    internal sealed class LockScreen : Form
    {
        readonly Session session;
        readonly Func<int> remaining;
        readonly bool preview;
        readonly Panel frame;
        readonly Label heading, clock, ends, intention;
        readonly XpProgress progress;
        readonly Timer paintTimer = new Timer();
        bool allowClose;
        internal bool PassiveDisplay;
        protected override bool ShowWithoutActivation { get { return PassiveDisplay; } }
        protected override void OnShown(EventArgs e) { Xp.Apply(this); base.OnShown(e); }
        public LockScreen(Session active, Func<int> remainingSeconds, bool isPreview, Action<Form> earlyExit, Action work)
        {
            session = active; remaining = remainingSeconds; preview = isPreview;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = !preview; BackColor = Color.FromArgb(90, 126, 220); AutoScroll = true;
            Font = Xp.Font(9, FontStyle.Regular); DoubleBuffered = true; KeyPreview = true;
            frame = new Panel { BackColor = Xp.Face, Size = new Size(680, 440) };
            frame.Paint += delegate(object sender, PaintEventArgs e) {
                using (var p = new Pen(Color.FromArgb(0, 55, 194), 4)) e.Graphics.DrawRectangle(p, 2, 2, frame.Width - 4, frame.Height - 4);
                Rectangle r = new Rectangle(3, 3, frame.Width - 6, 28);
                using (var b = new LinearGradientBrush(r, Color.FromArgb(60, 148, 255), Color.FromArgb(0, 75, 224), LinearGradientMode.Vertical)) e.Graphics.FillRectangle(b, r);
                using (Font f = Xp.Font(10, FontStyle.Bold)) TextRenderer.DrawText(e.Graphics, preview ? "Still - Lock screen preview" : "Still - Timer running", f, new Rectangle(15, 6, frame.Width - 30, 23), Color.White, TextFormatFlags.VerticalCenter);
            };
            Controls.Add(frame);
            heading = Xp.Label(session.Mode == "break" ? "This computer is taking a break." : "This program is taking a break.", 15, FontStyle.Bold); heading.TextAlign = ContentAlignment.MiddleCenter; heading.ForeColor = Xp.Navy; heading.SetBounds(22, 57, 636, 37); frame.Controls.Add(heading);
            Label detail = Xp.Label(session.Mode == "break" ? "You can return when the timer reaches zero." : "Switch to another program to continue your work.", 10, FontStyle.Regular); detail.TextAlign = ContentAlignment.MiddleCenter; detail.SetBounds(22, 105, 636, 28); frame.Controls.Add(detail);
            clock = Xp.Label("25:00", 43, FontStyle.Bold); clock.TextAlign = ContentAlignment.MiddleCenter; clock.ForeColor = Xp.Navy; clock.SetBounds(22, 143, 636, 76); frame.Controls.Add(clock);
            ends = Xp.Label("", 9, FontStyle.Regular); ends.TextAlign = ContentAlignment.MiddleCenter; ends.SetBounds(22, 228, 636, 25); frame.Controls.Add(ends);
            progress = new XpProgress(); progress.SetBounds(90, 264, 500, 24); frame.Controls.Add(progress);
            intention = Xp.Label(String.IsNullOrWhiteSpace(session.Intention) ? "Your programs will stay open." : session.Intention, 10, FontStyle.Regular); intention.TextAlign = ContentAlignment.MiddleCenter; intention.SetBounds(40, 306, 600, 43); frame.Controls.Add(intention);
            if (preview)
            {
                XpButton close = Xp.Button("Close preview", delegate { ForceClose(); }); close.Primary = true; close.SetBounds(264, 373, 150, 32); frame.Controls.Add(close); AcceptButton = close; CancelButton = close;
            }
            else
            {
                XpButton exit = Xp.Button("End early...", delegate { earlyExit(this); }); exit.SetBounds(session.Mode == "apps" ? 448 : 264, 373, 150, 32); frame.Controls.Add(exit);
                if (session.Mode == "apps")
                {
                    XpButton switchApp = Xp.Button("Switch to a work program", delegate { work(); }); switchApp.Primary = true; switchApp.SetBounds(81, 373, 330, 32); frame.Controls.Add(switchApp); AcceptButton = switchApp;
                }
            }
            Resize += delegate { CenterFrame(); };
            paintTimer.Interval = 1000; paintTimer.Tick += delegate { RefreshCountdown(); };
            Shown += delegate { CenterFrame(); RefreshCountdown(); paintTimer.Start(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (!allowClose && !preview && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
            FormClosed += delegate { paintTimer.Dispose(); };
            RefreshCountdown();
        }
        void CenterFrame() { frame.Location = new Point(Math.Max(0, (ClientSize.Width - frame.Width) / 2), Math.Max(0, (ClientSize.Height - frame.Height) / 2)); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var b = new LinearGradientBrush(ClientRectangle, Xp.Dark ? Color.FromArgb(17, 28, 49) : Color.FromArgb(67, 99, 188), Xp.Dark ? Color.FromArgb(31, 48, 78) : Color.FromArgb(109, 150, 234), LinearGradientMode.Vertical)) e.Graphics.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(Color.FromArgb(190, 215, 255))) { e.Graphics.DrawLine(p, 0, 78, Width, 78); e.Graphics.DrawLine(p, 0, Height - 68, Width, Height - 68); }
        }
        public void RefreshCountdown()
        {
            int seconds = Math.Max(0, remaining());
            clock.Text = SessionEngine.FormatTime(seconds);
            ends.Text = preview ? "Preview only - no timer has been started." : "Ends at " + session.EndsLocal.ToString("h:mm tt");
            progress.Fraction = 1.0 - seconds / (double)Math.Max(1, session.DurationSeconds);
        }
        public void ForceClose() { allowClose = true; Close(); }
    }

    internal sealed class LockManager : IDisposable
    {
        readonly MainForm main;
        readonly List<LockScreen> screens = new List<LockScreen>();
        IntPtr blockedWindow;
        readonly Func<ForegroundInfo> foreground;
        readonly Func<Rectangle[]> displayBounds;
        readonly bool passive;
        public LockManager(MainForm mainForm) : this(mainForm, delegate { IntPtr window; string name = Native.ForegroundProcess(out window); return new ForegroundInfo { Name = name, Window = window }; }, delegate { return Screen.AllScreens.Select(s => s.Bounds).ToArray(); }, false) { }
        internal LockManager(MainForm mainForm, Func<ForegroundInfo> foregroundReader, Func<Rectangle[]> displays, bool passiveDisplay) { main = mainForm; foreground = foregroundReader; displayBounds = displays; passive = passiveDisplay; }
        public bool Showing { get { return screens.Count > 0; } }
        internal int VisibleScreenCount { get { return screens.Count; } }
        public void Tick()
        {
            if (!main.Engine.IsActive || main.Engine.RemainingSeconds <= 0) { Release(); return; }
            Session active = main.Engine.State.Active;
            ForegroundInfo current = foreground(); IntPtr window = current.Window; string process = current.Name;
            string self = System.IO.Path.GetFileNameWithoutExtension(Application.ExecutablePath);
            bool ownWindow = String.Equals(process, self, StringComparison.OrdinalIgnoreCase);
            if (active.Mode == "break")
            {
                Rectangle[] displays = displayBounds();
                if (!Showing || screens.Count != displays.Length || screens.Any(s => !displays.Contains(s.Bounds))) ShowAll();
                // Security dialogs, Task Manager and the secure desktop remain accessible.
                bool security = new[] { "taskmgr", "consent", "logonui", "sechealthui", "securityhealthhost", "lockapp" }.Contains(process, StringComparer.OrdinalIgnoreCase);
                foreach (LockScreen screen in screens) screen.TopMost = !security && !passive;
                if (!passive && !security && !ownWindow && RuleSafety.IsAllowed(process))
                {
                    LockScreen primary = screens.FirstOrDefault(s => s.Bounds == Screen.PrimaryScreen.Bounds) ?? screens[0];
                    if (!primary.IsDisposed) { primary.BringToFront(); Native.SetForegroundWindow(primary.Handle); }
                }
            }
            else if (RuleSafety.Matches(active.Apps, process))
            {
                blockedWindow = window;
                if (!Showing)
                {
                    LockScreen screen = Create(active); screen.Bounds = passive ? displayBounds()[0] : Screen.FromHandle(window).Bounds; screens.Add(screen); screen.Show(); if (!passive) screen.Activate();
                }
            }
            else if (!ownWindow) Release();
        }
        LockScreen Create(Session session) { var screen = new LockScreen(session, delegate { return main.Engine.RemainingSeconds; }, false, delegate(Form owner) { main.EndEarly(owner); }, SwitchToWork); screen.PassiveDisplay = passive; if (passive) screen.TopMost = false; return screen; }
        public void ShowAll()
        {
            Release();
            if (!main.Engine.IsActive) return;
            foreach (Rectangle bounds in displayBounds())
            {
                LockScreen form = Create(main.Engine.State.Active); form.Bounds = bounds; screens.Add(form); form.Show();
            }
            if (!passive && screens.Count > 0) { LockScreen primary = screens.FirstOrDefault(s => s.Bounds == Screen.PrimaryScreen.Bounds) ?? screens[0]; primary.Activate(); }
        }
        void SwitchToWork()
        {
            if (blockedWindow != IntPtr.Zero) Native.ShowWindow(blockedWindow, 6);
            Release(); main.ShowDashboard();
        }
        public void Release()
        {
            foreach (LockScreen screen in screens.ToArray()) { if (!screen.IsDisposed) { screen.ForceClose(); screen.Dispose(); } }
            screens.Clear();
        }
        public void Dispose() { Release(); }
    }
    internal sealed class ForegroundInfo { public string Name; public IntPtr Window; }
}
