using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Still
{
    internal sealed class HelpForm : XpForm
    {
        public HelpForm()
        {
            Text = "Still - Help"; ClientSize = new Size(610, 555); AllowMinimize = false; AllowMaximize = false;
            var content = new RichTextBox { ReadOnly = true, DetectUrls = false, BorderStyle = BorderStyle.Fixed3D, Font = Xp.Font(10, FontStyle.Regular), BackColor = Color.White, ForeColor = Color.Black, TabStop = true };
            content.SetBounds(20, 52, 570, 437);
            content.Text = "GET STARTED\nChoose Entire computer or Selected programs. Set a duration and press Start timer. Your programs stay open.\n\nSELECTED PROGRAMS\nUse Choose programs to pick distracting apps. Other apps stay usable. Switch to a work program minimizes the covered window.\n\nDAILY PRACTICE\nMinimums: 10, 15, 20, 30, 45, then 60 minutes. Finish five separate days at each level. The minimum rises the following day. Longer timers are allowed; shorter ones are blocked.\n\nOne full session earns one day. Extra sessions earn no extra days. Missed days pause progress. Clearing history keeps your level. Sleep and closed-app time cannot earn practice credit.\n\nSTOPPING\nEnd early requires a 10-second wait and a short reason, and earns no day. Closing the window leaves an active timer in the tray. Double-click its icon to return.\n\nSETTINGS\nDark changes the theme and is remembered. Options controls sound and resuming active timers at Windows sign-in. Preview starts no timer; Esc closes it.\n\nABOUT THE PLAN\nThe exact ladder is a practical choice, not a clinically proven treatment. Research notes are included beside the app. This is a soft lock; Windows recovery controls remain available.";
            Controls.Add(content);
            XpButton close = Xp.Button("Close", delegate { Close(); }); close.Primary = true; close.SetBounds(480, 505, 110, 32); Controls.Add(close); AcceptButton = close; CancelButton = close;
        }
    }

    internal sealed class AppPickerForm : XpForm
    {
        readonly CheckedListBox list;
        readonly TextBox search;
        readonly List<AppRule> all = new List<AppRule>();
        readonly HashSet<string> selected;
        public List<AppRule> Result { get; private set; }
        public AppPickerForm(IEnumerable<AppRule> existing)
        {
            Text = "Still - Choose programs"; ClientSize = new Size(570, 570); AllowMaximize = false; AllowMinimize = false;
            selected = new HashSet<string>((existing ?? new AppRule[0]).Select(a => a.ProcessName), StringComparer.OrdinalIgnoreCase);
            foreach (AppRule rule in existing ?? new AppRule[0]) AddRule(rule);
            Label intro = Xp.Label("Select the programs you want to put aside.", 10, FontStyle.Bold); intro.SetBounds(20, 50, 525, 25); Controls.Add(intro);
            Label hint = Xp.Label("Other programs will stay usable. Running programs are listed below.", 9, FontStyle.Regular); hint.SetBounds(20, 80, 525, 30); Controls.Add(hint);
            search = new TextBox { Font = Xp.Font(10, FontStyle.Regular) }; search.SetBounds(20, 119, 530, 26); Native.Cue(search, "Find a program..."); Controls.Add(search);
            list = new CheckedListBox { CheckOnClick = true, IntegralHeight = false, BorderStyle = BorderStyle.Fixed3D, Font = Xp.Font(10, FontStyle.Regular) }; list.SetBounds(20, 157, 530, 310); Controls.Add(list);
            list.ItemCheck += delegate(object sender, ItemCheckEventArgs e) { AppRule rule = list.Items[e.Index] as AppRule; if (rule == null) return; if (e.NewValue == CheckState.Checked) selected.Add(rule.ProcessName); else selected.Remove(rule.ProcessName); };
            XpButton browse = Xp.Button("Browse...", Browse); browse.SetBounds(20, 482, 110, 30); Controls.Add(browse);
            XpButton refresh = Xp.Button("Refresh list", delegate { LoadRunning(); }); refresh.SetBounds(140, 482, 110, 30); Controls.Add(refresh);
            XpButton ok = Xp.Button("OK", delegate { Result = all.Where(a => selected.Contains(a.ProcessName)).ToList(); DialogResult = DialogResult.OK; Close(); }); ok.SetBounds(330, 525, 105, 30); ok.Primary = true; Controls.Add(ok); AcceptButton = ok;
            XpButton cancel = Xp.Button("Cancel", delegate { DialogResult = DialogResult.Cancel; Close(); }); cancel.SetBounds(445, 525, 105, 30); Controls.Add(cancel); CancelButton = cancel;
            search.TextChanged += delegate { RefreshList(); };
            LoadRunning();
        }
        void AddRule(AppRule rule)
        {
            if (rule != null) rule.Name = DataLimits.DisplayName(rule.Name);
            if (rule == null || !RuleSafety.IsAllowed(rule.ProcessName) || all.Any(a => String.Equals(a.ProcessName, rule.ProcessName, StringComparison.OrdinalIgnoreCase))) return;
            all.Add(rule);
        }
        void LoadRunning()
        {
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.MainWindowHandle == IntPtr.Zero || !RuleSafety.IsAllowed(process.ProcessName)) continue;
                        string path = "", name = process.ProcessName;
                        try { path = process.MainModule.FileName; string product = FileVersionInfo.GetVersionInfo(path).ProductName; if (!String.IsNullOrWhiteSpace(product)) name = product; } catch { }
                        AddRule(new AppRule { Name = name + " (" + process.ProcessName + ")", ProcessName = process.ProcessName, Path = path });
                    }
                    catch { }
                }
            }
            RefreshList();
        }
        void RefreshList()
        {
            list.BeginUpdate(); list.Items.Clear();
            string term = search.Text.Trim();
            foreach (AppRule rule in all.OrderBy(a => a.Name))
                if (term.Length == 0 || rule.ToString().IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) list.Items.Add(rule, selected.Contains(rule.ProcessName));
            list.EndUpdate();
        }
        void Browse(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Title = "Choose a program", Filter = "Windows programs (*.exe)|*.exe", CheckFileExists = true, Multiselect = true, AutoUpgradeEnabled = false })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                foreach (string path in dialog.FileNames)
                {
                    string processName = Path.GetFileNameWithoutExtension(path);
                    if (!RuleSafety.IsAllowed(processName)) { MessageBox.Show(this, "Windows security and essential system programs cannot be added.", "Still", MessageBoxButtons.OK, MessageBoxIcon.Information); continue; }
                    string name = processName;
                    try { name = FileVersionInfo.GetVersionInfo(path).ProductName; } catch (IOException) { } catch (System.ComponentModel.Win32Exception) { } catch (UnauthorizedAccessException) { }
                    AddRule(new AppRule { Name = String.IsNullOrWhiteSpace(name) ? processName : name, ProcessName = processName, Path = path }); selected.Add(processName);
                }
                search.Text = ""; RefreshList();
            }
        }
    }

    internal sealed class CountdownForm : XpForm
    {
        readonly Timer timer = new Timer();
        readonly Label counter;
        int seconds = 5;
        public CountdownForm(string mode, int minutes)
        {
            Text = "Still - Start timer"; ClientSize = new Size(470, 295); AllowMinimize = false; AllowMaximize = false;
            Label title = Xp.Label(mode == "break" ? "Starting a computer break" : "Starting a focus timer", 12, FontStyle.Bold); title.SetBounds(22, 54, 420, 30); Controls.Add(title);
            Label body = Xp.Label(mode == "break" ? "Your screens will be covered for " + minutes + " minutes.\r\nYour programs and unsaved work will stay open." : "Your selected programs will be covered for " + minutes + " minutes.\r\nYou can continue using other programs.", 9, FontStyle.Regular); body.SetBounds(22, 97, 425, 55); Controls.Add(body);
            counter = Xp.Label("Starting in 5 seconds...", 12, FontStyle.Bold); counter.ForeColor = Xp.Navy; counter.SetBounds(22, 166, 425, 35); Controls.Add(counter);
            XpButton cancel = Xp.Button("Cancel", delegate { DialogResult = DialogResult.Cancel; Close(); }); cancel.SetBounds(332, 239, 112, 32); Controls.Add(cancel); CancelButton = cancel;
            timer.Interval = 1000; timer.Tick += delegate { seconds--; counter.Text = "Starting in " + seconds + " seconds..."; if (seconds <= 0) { timer.Stop(); DialogResult = DialogResult.OK; Close(); } }; Shown += delegate { timer.Start(); };
            FormClosed += delegate { timer.Dispose(); };
        }
    }

    internal sealed class EndSessionForm : XpForm
    {
        readonly Timer timer = new Timer();
        readonly Stopwatch elapsed = new Stopwatch();
        readonly TextBox reason;
        readonly Label wait;
        readonly XpButton end;
        public string Reason { get { return reason.Text.Trim(); } }
        public EndSessionForm()
        {
            Text = "Still - End timer early"; ClientSize = new Size(500, 335); AllowMinimize = false; AllowMaximize = false; TopMost = true;
            Label title = Xp.Label("Do you need to end this timer?", 12, FontStyle.Bold); title.SetBounds(22, 54, 455, 30); Controls.Add(title);
            Label message = Xp.Label("Take a moment, then write a short reason.\r\nThis will release the lock immediately.", 9, FontStyle.Regular); message.SetBounds(22, 95, 455, 45); Controls.Add(message);
            reason = new TextBox { Multiline = true, MaxLength = 300, Font = Xp.Font(10, FontStyle.Regular) }; reason.SetBounds(22, 154, 455, 70); Native.Cue(reason, "Why are you ending the timer? (at least 8 characters)"); Controls.Add(reason);
            wait = Xp.Label("Please wait 10 seconds.", 9, FontStyle.Regular); wait.SetBounds(22, 237, 455, 24); Controls.Add(wait);
            end = Xp.Button("End timer", delegate { if (elapsed.Elapsed.TotalSeconds < 10 || Reason.Length < 8) return; DialogResult = DialogResult.OK; Close(); }); end.SetBounds(246, 283, 110, 30); end.Enabled = false; Controls.Add(end);
            XpButton back = Xp.Button("Keep timer", delegate { DialogResult = DialogResult.Cancel; Close(); }); back.Primary = true; back.SetBounds(367, 283, 110, 30); Controls.Add(back); CancelButton = back;
            timer.Interval = 200; timer.Tick += delegate { int left = Math.Max(0, 10 - (int)elapsed.Elapsed.TotalSeconds); wait.Text = left > 0 ? "Please wait " + left + " seconds." : Reason.Length < 8 ? "Enter a reason of at least 8 characters to continue." : "You can now end this timer."; end.Enabled = left == 0 && Reason.Length >= 8; };
            Shown += delegate { elapsed.Start(); timer.Start(); reason.Focus(); }; FormClosed += delegate { timer.Dispose(); };
        }
    }
}
