using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace Still
{
    internal sealed class MainForm : XpForm
    {
        public SessionEngine Engine { get; private set; }
        readonly bool testMode, background;
        readonly XpTabs tabs = new XpTabs();
        readonly TabPage timerPage = new TabPage("Timer"), historyPage = new TabPage("History"), optionsPage = new TabPage("Options");
        readonly TabPage planPage = new TabPage("Practice plan");
        readonly Label planStatus = Xp.Label("", 10, FontStyle.Bold);
        readonly Panel configure = new Panel(), activePanel = new Panel();
        readonly RadioButton entire = new XpRadioButton(), selected = new XpRadioButton();
        readonly NumericUpDown hours = new NumericUpDown(), minutes = new NumericUpDown();
        readonly GroupBox programGroup = new GroupBox();
        readonly ListBox programs = new ListBox();
        readonly TextBox intention = new TextBox();
        readonly Label modeHint, finishHint, today, activeClock, activeMode, activeEnds, activeReminder, activePrograms, status;
        readonly XpProgress activeProgress = new XpProgress();
        readonly CheckBox resume = new XpCheckBox(), sound = new XpCheckBox();
        readonly CheckBox dark = new XpCheckBox();
        readonly XpButton startButton, returnButton, clearHistory;
        readonly DataGridView history = new DataGridView();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly PictureBox bannerPicture = new PictureBox();
        readonly Timer timer = new Timer();
        readonly LockManager locks;
        ToolStripMenuItem trayEnd;
        bool initialized, exiting, storageWarning, resourcesDisposed;
        int ticks;

        public MainForm(SessionEngine engine, bool isTest, bool startInBackground, Func<MainForm, LockManager> lockFactory = null)
        {
            Engine = engine; testMode = isTest; background = startInBackground; Xp.Dark = engine.State.Settings.DarkMode;
            Text = "Still - Focus Timer"; ClientSize = new Size(900, 690); AllowMaximize = false;
            MaximizeBox = false; Font = Xp.Font(9, FontStyle.Regular);
            Panel banner = new Panel { BackColor = Color.White }; banner.SetBounds(4, 34, 892, 78); Controls.Add(banner);
            PictureBox picture = bannerPicture; picture.Image = Native.AppLogo; picture.SizeMode = PictureBoxSizeMode.CenterImage; picture.SetBounds(21, 14, 54, 48); banner.Controls.Add(picture);
            Label name = Xp.Label("Still", 12, FontStyle.Bold); name.ForeColor = Xp.Navy; name.SetBounds(92, 17, 580, 26); banner.Controls.Add(name);
            Label subtitle = Xp.Label("Focus timer", 9, FontStyle.Regular); subtitle.SetBounds(94, 46, 500, 24); banner.Controls.Add(subtitle);
            dark.Text = "Dark"; dark.AccessibleName = "Dark theme"; dark.SetBounds(710, 24, 90, 28); banner.Controls.Add(dark);
            XpButton help = Xp.Button("?", ShowHelp); help.AccessibleName = "Instructions"; help.Font = Xp.Font(12, FontStyle.Bold); help.SetBounds(818, 20, 35, 32); banner.Controls.Add(help);
            KeyPreview = true; KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.F1) { ShowHelp(sender, EventArgs.Empty); e.Handled = true; } };
            tabs.SetBounds(15, 127, 870, 511); Controls.Add(tabs);
            foreach (TabPage page in new[] { timerPage, historyPage, optionsPage, planPage }) { page.BackColor = Color.White; page.UseVisualStyleBackColor = false; tabs.TabPages.Add(page); }
            configure.Dock = DockStyle.Fill; configure.BackColor = Color.White; timerPage.Controls.Add(configure);

            GroupBox mode = Group("Limit", 18, 16, 340, 130, configure);
            entire.Text = "Entire computer"; entire.SetBounds(18, 27, 300, 25); mode.Controls.Add(entire);
            selected.Text = "Selected programs"; selected.SetBounds(18, 57, 300, 25); mode.Controls.Add(selected);
            modeHint = Xp.Label("", 8.25f, FontStyle.Regular); modeHint.ForeColor = Xp.Muted; modeHint.SetBounds(18, 90, 305, 34); mode.Controls.Add(modeHint);

            GroupBox time = Group("Time limit", 375, 16, 464, 130, configure);
            Label hourCaption = Xp.Label("Hours", 8.25f, FontStyle.Regular); hourCaption.SetBounds(17, 23, 74, 18); time.Controls.Add(hourCaption);
            Label minuteCaption = Xp.Label("Minutes", 8.25f, FontStyle.Regular); minuteCaption.SetBounds(110, 23, 85, 18); time.Controls.Add(minuteCaption);
            hours.Minimum = 0; hours.Maximum = 24; hours.Font = Xp.Font(16, FontStyle.Regular); hours.SetBounds(18, 44, 75, 34); time.Controls.Add(hours);
            minutes.Minimum = 0; minutes.Maximum = 59; minutes.Font = Xp.Font(16, FontStyle.Regular); minutes.SetBounds(111, 44, 75, 34); time.Controls.Add(minutes);
            finishHint = Xp.Label("", 8.25f, FontStyle.Regular); finishHint.SetBounds(18, 95, 255, 25); finishHint.ForeColor = Xp.Muted; time.Controls.Add(finishHint);
            int[] presets = { 10, 15, 30, 60 };
            for (int i = 0; i < presets.Length; i++)
            {
                int value = presets[i]; XpButton preset = Xp.Button(value + " min", delegate { SetDuration(value); }); preset.SetBounds(281 + (i % 2) * 82, 29 + (i / 2) * 43, 72, 30); time.Controls.Add(preset);
            }
            programGroup.Text = "Selected programs"; programGroup.SetBounds(18, 158, 821, 128); configure.Controls.Add(programGroup);
            programs.Font = Xp.Font(9, FontStyle.Regular); programs.IntegralHeight = false; programs.SetBounds(16, 25, 586, 84); programGroup.Controls.Add(programs);
            XpButton choose = Xp.Button("Choose programs...", ChoosePrograms); choose.SetBounds(620, 25, 183, 31); programGroup.Controls.Add(choose);
            XpButton clear = Xp.Button("Clear list", delegate { Engine.State.Settings.Apps.Clear(); UpdateProgramList(); }); clear.SetBounds(620, 72, 183, 31); programGroup.Controls.Add(clear);
            GroupBox reminder = Group("Reminder (optional)", 18, 299, 821, 70, configure);
            intention.Font = Xp.Font(10, FontStyle.Regular); intention.MaxLength = 120; intention.SetBounds(16, 27, 787, 27); Native.Cue(intention, "For example: read a chapter, finish a task, or take a walk."); reminder.Controls.Add(intention);
            Label explain = Xp.Label("Your work stays open. Use End early if you need to stop a running timer.", 8.25f, FontStyle.Regular); explain.ForeColor = Xp.Muted; explain.SetBounds(20, 381, 812, 23); configure.Controls.Add(explain);
            startButton = Xp.Button("Start timer", StartTimer); startButton.Primary = true; startButton.Font = Xp.Font(10, FontStyle.Bold); startButton.SetBounds(662, 411, 176, 34); configure.Controls.Add(startButton); AcceptButton = startButton;
            today = Xp.Label("", 8.25f, FontStyle.Regular); today.ForeColor = Xp.Muted; today.SetBounds(20, 450, 816, 21); configure.Controls.Add(today);

            activePanel.Dock = DockStyle.Fill; activePanel.BackColor = Color.White; activePanel.Visible = false; timerPage.Controls.Add(activePanel);
            Label running = Xp.Label("Timer running", 16, FontStyle.Bold); running.ForeColor = Xp.Navy; running.SetBounds(28, 28, 800, 35); activePanel.Controls.Add(running);
            activeMode = Xp.Label("", 10, FontStyle.Regular); activeMode.SetBounds(30, 79, 790, 27); activePanel.Controls.Add(activeMode);
            activeClock = Xp.Label("25:00", 44, FontStyle.Bold); activeClock.TextAlign = ContentAlignment.MiddleCenter; activeClock.ForeColor = Xp.Navy; activeClock.SetBounds(28, 119, 790, 90); activePanel.Controls.Add(activeClock);
            activeEnds = Xp.Label("", 9, FontStyle.Regular); activeEnds.TextAlign = ContentAlignment.MiddleCenter; activeEnds.SetBounds(28, 219, 790, 24); activePanel.Controls.Add(activeEnds);
            activeProgress.SetBounds(112, 263, 624, 27); activePanel.Controls.Add(activeProgress);
            activeReminder = Xp.Label("", 10, FontStyle.Regular); activeReminder.TextAlign = ContentAlignment.MiddleCenter; activeReminder.SetBounds(28, 309, 790, 37); activePanel.Controls.Add(activeReminder);
            activePrograms = Xp.Label("", 8.25f, FontStyle.Regular); activePrograms.ForeColor = Xp.Muted; activePrograms.TextAlign = ContentAlignment.MiddleCenter; activePrograms.SetBounds(28, 354, 790, 37); activePanel.Controls.Add(activePrograms);
            returnButton = Xp.Button("Show lock screen", delegate { if (Engine.IsActive && Engine.State.Active.Mode == "break") locks.ShowAll(); else Hide(); }); returnButton.Primary = true; returnButton.SetBounds(433, 415, 183, 33); activePanel.Controls.Add(returnButton);
            XpButton end = Xp.Button("End early...", delegate { EndEarly(this); }); end.SetBounds(636, 415, 183, 33); activePanel.Controls.Add(end);

            Label historyTitle = Xp.Label("Timer history", 12, FontStyle.Bold); historyTitle.SetBounds(20, 21, 800, 30); historyPage.Controls.Add(historyTitle);
            Label historyNote = Xp.Label("Completed and stopped timers are saved on this computer.", 9, FontStyle.Regular); historyNote.SetBounds(20, 61, 810, 25); historyPage.Controls.Add(historyNote);
            history.SetBounds(20, 101, 815, 298); history.BackgroundColor = Color.White; history.BorderStyle = BorderStyle.Fixed3D;
            history.ReadOnly = true; history.AllowUserToAddRows = false; history.AllowUserToDeleteRows = false; history.AllowUserToResizeRows = false; history.RowHeadersVisible = false; history.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            history.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; history.EnableHeadersVisualStyles = false; history.ColumnHeadersDefaultCellStyle.BackColor = Xp.Face; history.ColumnHeadersDefaultCellStyle.Font = Xp.Font(9, FontStyle.Bold); history.DefaultCellStyle.Font = Xp.Font(9, FontStyle.Regular); history.DefaultCellStyle.SelectionBackColor = Color.FromArgb(49, 106, 197); history.GridColor = Color.FromArgb(210, 210, 197); history.ColumnHeadersHeight = 28;
            foreach (string column in new[] { "Started", "Mode", "Planned", "Protected", "Result" }) history.Columns.Add(column, column);
            history.Columns[0].FillWeight = 160; history.Columns[1].FillWeight = 130; historyPage.Controls.Add(history);
            clearHistory = Xp.Button("Clear history", ClearHistory); clearHistory.SetBounds(690, 418, 145, 32); historyPage.Controls.Add(clearHistory);

            GroupBox startup = Group("Windows sign-in", 20, 22, 815, 108, optionsPage);
            resume.Text = "Resume running timers when I sign in to Windows"; resume.SetBounds(18, 28, 770, 25); startup.Controls.Add(resume);
            Label startupHint = Xp.Label("Still starts automatically only while a timer is running.", 8.25f, FontStyle.Regular); startupHint.ForeColor = Xp.Muted; startupHint.SetBounds(38, 64, 750, 25); startup.Controls.Add(startupHint);
            GroupBox alerts = Group("Timer completion", 20, 146, 815, 91, optionsPage);
            sound.Text = "Play a sound when a timer finishes"; sound.SetBounds(18, 29, 770, 25); alerts.Controls.Add(sound);
            GroupBox look = Group("Lock screen", 20, 253, 815, 92, optionsPage);
            XpButton preview = Xp.Button("Preview lock screen", Preview); preview.SetBounds(18, 30, 195, 32); look.Controls.Add(preview);
            Label previewHint = Xp.Label("Preview only. Press Esc to close it.", 8.25f, FontStyle.Regular); previewHint.SetBounds(236, 38, 550, 25); look.Controls.Add(previewHint);
            Label about = Xp.Label("Still 1.0\r\nA local soft-lock timer for Windows. No account or internet connection required.\r\nTimers continue counting during sleep. Emergency exit requires a short wait and a reason.", 9, FontStyle.Regular); about.SetBounds(24, 365, 805, 83); optionsPage.Controls.Add(about);

            Label planTitle = Xp.Label("Daily practice", 14, FontStyle.Bold); planTitle.ForeColor = Xp.Navy; planTitle.SetBounds(24, 20, 800, 32); planPage.Controls.Add(planTitle);
            planStatus.SetBounds(24, 65, 800, 44); planStatus.ForeColor = Xp.Navy; planPage.Controls.Add(planStatus);
            Label schedule = Xp.Label("Level       Minimum break       Completed days before moving on\r\n\r\n   1              10 minutes                         5 days\r\n   2              15 minutes                         5 days\r\n   3              20 minutes                         5 days\r\n   4              30 minutes                         5 days\r\n   5              45 minutes                         5 days\r\n   6              60 minutes                         Keep practising", 10, FontStyle.Regular); schedule.SetBounds(28, 118, 790, 169); planPage.Controls.Add(schedule);
            Label rules = Xp.Label("One full session earns one day. Extra sessions cannot earn extra days.\r\nThe minimum rises the day after you finish five days at a level.\r\nMissed days pause progress. Ending early earns no day.\r\nClosed-app and sleep time can finish a timer, but cannot earn practice credit.\r\nBoth timer modes count. Choose the programs that actually distract you.", 9, FontStyle.Regular); rules.SetBounds(28, 301, 790, 102); planPage.Controls.Add(rules);
            Label evidence = Xp.Label("This schedule is a practical design choice, not a clinically proven dose.\r\nResearch supports planning, clear goals and reducing distractions. See RESEARCH.md.", 8.25f, FontStyle.Regular); evidence.ForeColor = Xp.Muted; evidence.SetBounds(28, 421, 790, 42); planPage.Controls.Add(evidence);
            modeHint.Visible = false; explain.Visible = false; startupHint.Visible = false; previewHint.Visible = false; rules.Visible = false; evidence.Visible = false;
            about.Text = "Still 1.0.4";

            status = Xp.Label("Ready.", 8.25f, FontStyle.Regular); status.BorderStyle = BorderStyle.Fixed3D; status.SetBounds(8, 652, 884, 27); status.TextAlign = ContentAlignment.MiddleLeft; Controls.Add(status);
            ContextMenuStrip menu = new ContextMenuStrip { Font = Xp.Font(9, FontStyle.Regular), BackColor = Xp.Face, Renderer = new ToolStripSystemRenderer() }; menu.Items.Add("Show timer", null, delegate { ShowDashboard(); });
            trayEnd = (ToolStripMenuItem)menu.Items.Add("End timer early...", null, delegate { ShowDashboard(); EndEarly(this); }); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Exit", null, ExitApp);
            tray.Icon = Native.AppIcon; tray.Text = "Still - Focus Timer"; tray.ContextMenuStrip = menu; tray.Visible = !testMode; tray.DoubleClick += delegate { ShowDashboard(); };
            locks = lockFactory == null ? new LockManager(this) : lockFactory(this);
            Preferences prefs = Engine.State.Settings;
            SetDuration(prefs.Minutes); entire.Checked = prefs.Mode != "apps"; selected.Checked = prefs.Mode == "apps"; intention.Text = prefs.Intention; resume.Checked = prefs.ResumeAtSignIn; sound.Checked = prefs.PlaySound; dark.Checked = prefs.DarkMode;
            dark.CheckedChanged += delegate(object sender, EventArgs e) { if (!initialized) return; ApplyTheme(); SaveOptions(sender, e); };
            entire.CheckedChanged += delegate { UpdateMode(); }; selected.CheckedChanged += delegate { UpdateMode(); };
            hours.ValueChanged += delegate { UpdateFinishHint(); }; minutes.ValueChanged += delegate { UpdateFinishHint(); };
            resume.CheckedChanged += SaveOptions; sound.CheckedChanged += SaveOptions;
            tabs.SelectedIndexChanged += delegate { if (tabs.SelectedTab == historyPage) RefreshHistory(); };
            timer.Interval = 250; timer.Tick += Tick;
            initialized = true; UpdateMode(); UpdateProgramList(); UpdateFinishHint(); RefreshHistory(); RefreshSession(); ApplyTheme();
            Shown += delegate {
                try { Engine.ObserveExpiry(); SyncStartup(); } catch (Exception error) { ShowError(error); }
                RefreshSession(); timer.Start();
                if (background && !testMode) { Hide(); if (Engine.IsActive && Engine.State.Active.Mode == "break") locks.ShowAll(); }
            };
            FormClosing += HandleClosing;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !resourcesDisposed)
            {
                resourcesDisposed = true;
                timer.Stop(); timer.Dispose();
                if (locks != null) locks.Dispose();
                tray.Visible = false;
                Icon icon = tray.Icon; ContextMenuStrip menu = tray.ContextMenuStrip;
                tray.Dispose(); if (icon != null) icon.Dispose(); if (menu != null) menu.Dispose();
                if (bannerPicture.Image != null) { bannerPicture.Image.Dispose(); bannerPicture.Image = null; }
            }
            base.Dispose(disposing);
        }
        static GroupBox Group(string text, int x, int y, int width, int height, Control parent)
        {
            var group = new GroupBox { Text = text, Font = Xp.Font(9, FontStyle.Regular) }; group.SetBounds(x, y, width, height); parent.Controls.Add(group); return group;
        }
        void ShowHelp(object sender, EventArgs e) { using (var help = new HelpForm()) help.ShowDialog(this); }
        void ApplyTheme()
        {
            Xp.Dark = dark.Checked;
            foreach (Form form in Application.OpenForms) Xp.Apply(form);
            Xp.Apply(this);
            if (tray.ContextMenuStrip != null)
            {
                tray.ContextMenuStrip.BackColor = Xp.Surface; tray.ContextMenuStrip.ForeColor = Xp.Ink;
                foreach (ToolStripItem item in tray.ContextMenuStrip.Items) { item.BackColor = Xp.Surface; item.ForeColor = Xp.Ink; }
            }
        }
        int DurationMinutes { get { return (int)hours.Value * 60 + (int)minutes.Value; } }
        void SetDuration(int value) { value = Math.Max(Engine.MinimumMinutes, Math.Min(1440, value)); hours.Value = value / 60; minutes.Value = value % 60; UpdateFinishHint(); }
        void UpdateFinishHint()
        {
            if (finishHint == null) return;
            int value = DurationMinutes; finishHint.Text = value < Engine.MinimumMinutes ? "This level needs at least " + Engine.MinimumMinutes + " minutes." : "Ends at " + DateTime.Now.AddMinutes(value).ToString("h:mm tt") + " (" + value + " minutes)";
            planStatus.Text = Engine.PracticeSummary;
        }
        void UpdateMode()
        {
            programGroup.Enabled = selected.Checked;
            modeHint.Text = selected.Checked ? "Selected programs are covered. Everything else stays usable." : "Every screen is covered until your timer runs out.";
        }
        void UpdateProgramList()
        {
            programs.Items.Clear();
            foreach (AppRule rule in Engine.State.Settings.Apps) programs.Items.Add(rule);
            if (programs.Items.Count == 0) programs.Items.Add("No programs selected. Click Choose programs...");
        }
        void ChoosePrograms(object sender, EventArgs e)
        {
            using (var dialog = new AppPickerForm(Engine.State.Settings.Apps))
                if (dialog.ShowDialog(this) == DialogResult.OK) { Engine.State.Settings.Apps = dialog.Result; UpdateProgramList(); }
        }
        void ReadPreferences()
        {
            Preferences prefs = Engine.State.Settings; prefs.Minutes = Math.Max(1, Math.Min(1440, DurationMinutes)); prefs.Mode = selected.Checked ? "apps" : "break"; prefs.Intention = intention.Text.Trim(); prefs.ResumeAtSignIn = resume.Checked; prefs.PlaySound = sound.Checked; prefs.DarkMode = dark.Checked;
        }
        void StartTimer(object sender, EventArgs e)
        {
            if (Engine.IsActive) return;
            int value = DurationMinutes;
            if (value < Engine.MinimumMinutes || value > 1440) { MessageBox.Show(this, "Your current level requires at least " + Engine.MinimumMinutes + " minutes. Complete five days to progress to the next level.", "Still", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (selected.Checked && Engine.State.Settings.Apps.Count == 0) { MessageBox.Show(this, "Choose at least one program first.", "Still", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            ReadPreferences();
            using (var ready = new CountdownForm(Engine.State.Settings.Mode, value)) if (ready.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Engine.SaveSettings(); Engine.Start(value * 60, Engine.State.Settings.Mode, intention.Text, Engine.State.Settings.Apps);
                SyncStartup(); RefreshSession();
                if (Engine.State.Active.Mode == "break" && !testMode) locks.ShowAll();
                else { Hide(); Notify("Focus timer started", "Your selected programs are paused for " + value + " minutes."); }
            }
            catch (Exception error) { RefreshSession(); ShowError(error); }
        }
        void SaveOptions(object sender, EventArgs e)
        {
            if (!initialized) return;
            try { ReadPreferences(); Engine.SaveSettings(); SyncStartup(); }
            catch (Exception error) { ShowError(error); }
        }
        void SyncStartup()
        {
            try { Native.UpdateStartup(Engine.IsActive && Engine.State.Settings.ResumeAtSignIn, testMode); }
            catch (Exception error) { status.Text = "Timer saved, but automatic sign-in resume could not be updated: " + error.Message; }
        }
        void Tick(object sender, EventArgs e)
        {
            Engine.ObservePresence();
            if (!Engine.IsActive) { if (++ticks % 20 == 0) UpdateFinishHint(); return; }
            if (Engine.RemainingSeconds == 0)
            {
                // The screen must unlock at the deadline even if a disk write fails.
                locks.Release();
                try
                {
                    if (Engine.ObserveExpiry())
                    {
                        SetDuration(Math.Max(DurationMinutes, Engine.MinimumMinutes)); UpdateFinishHint();
                        SyncStartup(); RefreshSession(); RefreshHistory();
                        if (Engine.State.Settings.PlaySound) SystemSounds.Asterisk.Play();
                        Notify("Timer finished", "Your protected time is complete. You can use your programs again.");
                        if (Visible) status.Text = "Timer finished. Ready for another session.";
                    }
                }
                catch (Exception error) { if (!storageWarning) { storageWarning = true; status.Text = "Timer finished. History could not be saved: " + error.Message; Notify("Timer finished", "The lock is released, but history could not be saved."); } }
                return;
            }
            if (!testMode) locks.Tick();
            if (++ticks % 4 == 0) RefreshCountdown();
        }
        void RefreshCountdown()
        {
            if (!Engine.IsActive) return;
            Session session = Engine.State.Active; int seconds = Engine.RemainingSeconds;
            activeClock.Text = SessionEngine.FormatTime(seconds); activeEnds.Text = "Ends at " + session.EndsLocal.ToString("ddd, h:mm tt");
            activeProgress.Fraction = 1.0 - seconds / (double)session.DurationSeconds;
            status.Text = (session.Mode == "break" ? "Computer break" : "Selected programs") + " - " + SessionEngine.FormatTime(seconds) + " remaining";
            tray.Text = "Still - " + SessionEngine.FormatTime(seconds) + " remaining";
        }
        void RefreshSession()
        {
            bool active = Engine.IsActive;
            timer.Interval = active ? 250 : 1000;
            if (!active) storageWarning = false;
            configure.Visible = !active; activePanel.Visible = active;
            if (active)
            {
                activePanel.BringToFront(); Session session = Engine.State.Active;
                activeMode.Text = session.Mode == "break" ? "Limit: entire computer" : "Limit: selected programs";
                activeReminder.Text = String.IsNullOrWhiteSpace(session.Intention) ? "Your timer will finish automatically." : session.Intention;
                activePrograms.Text = session.Mode == "apps" ? String.Join(", ", session.Apps.Select(a => a.Name ?? a.ProcessName).ToArray()) : "All displays are covered. Your programs stay open.";
                returnButton.Text = session.Mode == "break" ? "Show lock screen" : "Continue working";
                AcceptButton = null; RefreshCountdown();
            }
            else { configure.BringToFront(); AcceptButton = startButton; status.Text = "Ready. No timer running."; tray.Text = "Still - Focus Timer"; }
            resume.Enabled = !active; sound.Enabled = !active; clearHistory.Enabled = !active && Engine.State.History.Count > 0; trayEnd.Enabled = active;
            today.Text = Engine.PracticeSummary;
        }
        public void EndEarly(Form owner)
        {
            if (!Engine.IsActive) return;
            using (var dialog = new EndSessionForm())
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                try { Engine.EndEarly(dialog.Reason); locks.Release(); SyncStartup(); RefreshSession(); RefreshHistory(); ShowDashboard(); }
                catch (Exception error) { ShowError(error); }
            }
        }
        void Preview(object sender, EventArgs e)
        {
            var sample = new Session { Mode = "break", Intention = "Take a walk. The internet can wait.", DurationSeconds = 1500, StartedUtcTicks = DateTime.UtcNow.Ticks, EndsUtcTicks = DateTime.UtcNow.AddMinutes(25).Ticks };
            using (var view = new LockScreen(sample, delegate { return 1500; }, true, delegate { }, delegate { }))
            { view.Bounds = Screen.FromControl(this).Bounds; view.ShowDialog(this); }
        }
        void RefreshHistory()
        {
            history.Rows.Clear();
            foreach (HistoryEntry entry in Engine.State.History.Take(500))
                history.Rows.Add(new DateTime(entry.StartedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy HH:mm"), entry.Mode == "apps" ? "Selected programs" : "Computer break", Math.Ceiling(entry.PlannedSeconds / 60.0) + " min", Math.Floor(entry.ProtectedSeconds / 60.0) + " min", entry.EarnedDay ? "Practice day earned" : entry.Completed ? "Completed" : "Stopped early");
        }
        void ClearHistory(object sender, EventArgs e)
        {
            if (Engine.IsActive || Engine.State.History.Count == 0) return;
            if (MessageBox.Show(this, "Clear the saved timer history?", "Still", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            List<HistoryEntry> old = Engine.State.History.ToList();
            try { Engine.State.History.Clear(); Engine.SaveSettings(); Engine.SaveSettings(); RefreshHistory(); RefreshSession(); }
            catch (Exception error) { Engine.State.History = old; ShowError(error); }
        }
        public void ShowDashboard()
        {
            Show(); WindowState = FormWindowState.Normal; Activate();
            if (Engine.IsActive && Engine.State.Active.Mode == "break" && Engine.RemainingSeconds > 0 && !testMode) locks.ShowAll();
        }
        void ExitApp(object sender, EventArgs e)
        {
            if (Engine.IsActive) { EndEarly(Visible ? (Form)this : null); if (Engine.IsActive) return; }
            exiting = true; Close();
        }
        void HandleClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing || exiting || testMode) return;
            if (Engine.IsActive && Engine.RemainingSeconds > 0)
            {
                e.Cancel = true; Hide();
                if (Engine.State.Active.Mode == "break") locks.ShowAll();
                else Notify("Timer is still running", "Double-click Still in the notification area to see your timer.");
            }
            else
            {
                try { ReadPreferences(); Engine.SaveSettings(); SyncStartup(); } catch { }
            }
        }
        void Notify(string title, string text) { if (!testMode) { tray.BalloonTipTitle = title; tray.BalloonTipText = text; tray.ShowBalloonTip(4000); } }
        void ShowError(Exception error) { MessageBox.Show(Visible ? (IWin32Window)this : null, error.Message, "Still", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == Native.ShowMessage) { ShowDashboard(); return; }
            base.WndProc(ref message);
        }
        internal void CaptureSmokeScreens(string directory)
        {
            Directory.CreateDirectory(directory);
            Control banner = bannerPicture.Parent;
            foreach (Label label in banner.Controls.OfType<Label>())
                foreach (ButtonBase action in banner.Controls.OfType<ButtonBase>())
                    if (label.Visible && action.Visible && label.Bounds.IntersectsWith(action.Bounds)) throw new InvalidOperationException("A banner label overlaps an interactive control.");
            // Regression: PNG-compressed ICO conversion previously produced random pixels.
            // Force resource cleanup, then check the rendered logo's distinct sand/glass colours.
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Bitmap logo = bannerPicture.Image as Bitmap;
            if (logo == null || logo.Width != 48 || logo.Height != 48 || logo.GetPixel(0, 0).A != 0) throw new InvalidOperationException("Banner logo has invalid dimensions or transparency.");
            foreach (Point logoPoint in new[] { new Point(24, 16), new Point(23, 17), new Point(25, 17), new Point(24, 36), new Point(23, 35), new Point(25, 35) })
            {
                Color pixel = logo.GetPixel(logoPoint.X, logoPoint.Y);
                if (pixel.A < 240 || pixel.R < 200 || pixel.G < 130 || pixel.G > 220 || pixel.B > 120) throw new InvalidOperationException("Banner hourglass sand pixels are corrupted.");
            }
            foreach (Point logoPoint in new[] { new Point(24, 8), new Point(12, 8) })
            {
                Color pixel = logo.GetPixel(logoPoint.X, logoPoint.Y);
                if (pixel.A < 240 || pixel.B < 180 || pixel.B <= pixel.R + 70) throw new InvalidOperationException("Banner hourglass frame pixels are corrupted.");
            }
            foreach (TabPage page in new[] { timerPage, historyPage, optionsPage, planPage })
            {
                tabs.SelectedTab = page; Application.DoEvents();
                using (var bitmap = new Bitmap(Width, Height)) { DrawToBitmap(bitmap, ClientRectangle); bitmap.Save(Path.Combine(directory, page.Text.ToLowerInvariant() + ".png")); }
            }
            tabs.SelectedTab = timerPage;
            var sample = new Session { Mode = "break", Intention = "Read a chapter.", DurationSeconds = 1500, StartedUtcTicks = DateTime.UtcNow.Ticks, EndsUtcTicks = DateTime.UtcNow.AddMinutes(25).Ticks };
            using (var view = new LockScreen(sample, delegate { return 1200; }, true, delegate { }, delegate { }))
            {
                view.StartPosition = FormStartPosition.Manual; view.Size = new Size(1100, 730); view.Location = new Point(-24000, -24000); view.Show(); Application.DoEvents(); view.RefreshCountdown();
                using (var bitmap = new Bitmap(view.Width, view.Height))
                {
                    view.DrawToBitmap(bitmap, view.ClientRectangle);
                    int panelPixels = 0;
                    for (int y = 0; y < bitmap.Height; y += 10) for (int x = 0; x < bitmap.Width; x += 10) if (bitmap.GetPixel(x, y).ToArgb() == Xp.Face.ToArgb()) panelPixels++;
                    if (panelPixels < 200) throw new InvalidOperationException("Lock screen controls did not render.");
                    bitmap.Save(Path.Combine(directory, "lock-preview.png"));
                }
                view.ForceClose();
            }
            Engine.Start(1500, "apps", "Finish the assignment.", new[] { new AppRule { Name = "Example browser", ProcessName = "example-browser" } });
            RefreshSession(); Application.DoEvents();
            using (var bitmap = new Bitmap(Width, Height)) { DrawToBitmap(bitmap, ClientRectangle); bitmap.Save(Path.Combine(directory, "running-timer.png")); }
            Engine.EndEarly("Automated UI verification"); locks.Release(); RefreshSession();
            bool previousTheme = dark.Checked; dark.Checked = true; tabs.SelectedTab = timerPage; Application.DoEvents();
            using (var bitmap = new Bitmap(Width, Height)) { DrawToBitmap(bitmap, ClientRectangle); if (bitmap.GetPixel(400, 400).GetBrightness() > 0.5f) throw new InvalidOperationException("Dark theme did not render."); bitmap.Save(Path.Combine(directory, "dark-timer.png")); }
            using (var help = new HelpForm())
            {
                help.StartPosition = FormStartPosition.Manual; help.Location = new Point(-22000, -22000); help.Show(); Application.DoEvents();
                using (var bitmap = new Bitmap(help.Width, help.Height)) { help.DrawToBitmap(bitmap, help.ClientRectangle); bitmap.Save(Path.Combine(directory, "dark-help.png")); }
                help.Close();
            }
            dark.Checked = previousTheme;
            if (!previousTheme && (configure.BackColor != Color.White || Xp.Dark)) throw new InvalidOperationException("Light theme did not restore.");
        }
    }
}
