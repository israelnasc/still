using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Still;

internal static class CoreTests
{
    static int passed, failed;
    static string root;
    static DateTime now;
    static double running;
    static SessionEngine Practice(string dir) { return new SessionEngine(new StateStore(dir), delegate { return now; }, true, delegate { return running; }); }
    static void CompleteDay(SessionEngine e)
    {
        int seconds = e.MinimumMinutes * 60; e.Start(seconds, "break", "Read a chapter", null);
        for (int i = 0; i < seconds; i++) { now = now.AddSeconds(1); running++; e.ObservePresence(); }
        Assert(e.ObserveExpiry(), "Practice timer did not finish");
    }
    static string NewDirectory() { string p = Path.Combine(root, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(p); return p; }
    static SessionEngine Engine(string dir) { return new SessionEngine(new StateStore(dir), delegate { return now; }, false); }
    static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception("Expected " + typeof(T).Name); }
    static AppRule Rule(string name) { return new AppRule { Name = name, ProcessName = name }; }
    static void Test(string name, Action body)
    {
        now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        running = 0;
        try { body(); passed++; Console.WriteLine("PASS " + name); } catch (Exception error) { failed++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
    }
    static int Main(string[] args)
    {
        string basis = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "Still-core-tests"));
        Directory.CreateDirectory(basis); root = Path.GetFullPath(Path.Combine(basis, Guid.NewGuid().ToString("N"))); Directory.CreateDirectory(root);
        Test("New state has no running timer", delegate { var e = Engine(NewDirectory()); Assert(!e.IsActive && e.State.History.Count == 0 && e.State.Settings.Minutes == 10, "Unexpected default state"); });
        Test("Timer survives reopening without resetting deadline", delegate { string d = NewDirectory(); var e = Engine(d); e.Start(600, "break", "Take a walk", null); long end = e.State.Active.EndsUtcTicks; now = now.AddSeconds(123); var reopened = Engine(d); Assert(reopened.IsActive && reopened.RemainingSeconds == 477 && reopened.State.Active.EndsUtcTicks == end, "Deadline reset"); });
        Test("Expiry unlocks and records completion exactly once", delegate { string d = NewDirectory(); var e = Engine(d); e.Start(30, "break", "", null); now = now.AddSeconds(31); Assert(e.ObserveExpiry(), "No expiry observed"); Assert(!e.ObserveExpiry(), "Repeated completion"); var reopened = Engine(d); Assert(!reopened.IsActive && reopened.State.History.Count == 1 && reopened.State.History[0].ProtectedSeconds == 30, "Completion was duplicated or lost"); });
        Test("Timer expires while application is closed", delegate { string d = NewDirectory(); Engine(d).Start(20, "break", "", null); now = now.AddDays(2); var e = Engine(d); Assert(e.RemainingSeconds == 0 && e.ObserveExpiry() && !e.IsActive, "Offline time was not accounted for"); });
        Test("Fractional seconds round up", delegate { var e = Engine(NewDirectory()); e.Start(60, "break", "", null); now = now.AddMilliseconds(100); Assert(e.RemainingSeconds == 60, "Timer rounded down early"); now = now.AddMilliseconds(900); Assert(e.RemainingSeconds == 59, "Timer second boundary wrong"); });
        Test("Backward clock change does not create negative elapsed or excess duration", delegate { var e = Engine(NewDirectory()); e.Start(60, "break", "", null); now = now.AddHours(-1); Assert(e.RemainingSeconds == 60, "Countdown exceeded chosen duration"); e.EndEarly("Need to stop now"); Assert(e.State.History[0].ProtectedSeconds == 0, "Negative protected duration"); });
        Test("Early exit needs a reason and records actual elapsed time", delegate { var e = Engine(NewDirectory()); e.Start(600, "break", "", null); Throws<ArgumentException>(delegate { e.EndEarly("no"); }); now = now.AddSeconds(95); e.EndEarly("Urgent call from family"); Assert(!e.IsActive && !e.State.History[0].Completed && e.State.History[0].ProtectedSeconds == 95, "Early exit accounting wrong"); });
        Test("Finishing an overdue timer is a completion", delegate { var e = Engine(NewDirectory()); e.Start(10, "break", "", null); now = now.AddSeconds(11); e.EndEarly(""); Assert(e.State.History[0].Completed, "Overdue timer incorrectly counted as stopped"); });
        Test("Invalid and excessive timer lengths rejected", delegate { var e = Engine(NewDirectory()); Throws<ArgumentOutOfRangeException>(delegate { e.Start(0, "break", "", null); }); Throws<ArgumentOutOfRangeException>(delegate { e.Start(86401, "break", "", null); }); Assert(!e.IsActive, "Invalid timer started"); });
        Test("Only one active timer is allowed", delegate { var e = Engine(NewDirectory()); e.Start(30, "break", "", null); Throws<InvalidOperationException>(delegate { e.Start(10, "apps", "", new[] { Rule("firefox") }); }); Assert(e.RemainingSeconds == 30, "Existing timer changed"); });
        Test("Selected-program mode requires a real target", delegate { var e = Engine(NewDirectory()); Throws<InvalidOperationException>(delegate { e.Start(30, "apps", "", new[] { Rule("taskmgr"), Rule("explorer") }); }); Assert(!e.IsActive, "Protected targets started a timer"); });
        Test("Selected programs persist and are independent of editable preferences", delegate { string d = NewDirectory(); var rule = Rule("firefox"); var e = Engine(d); e.Start(30, "apps", "Work", new[] { rule }); rule.ProcessName = "chrome"; var reopened = Engine(d); Assert(reopened.State.Active.Apps[0].ProcessName == "firefox", "Active rule snapshot changed"); });
        Test("Process matching is case-insensitive and supports exe suffix", delegate { Assert(RuleSafety.Matches(new[] { Rule("Firefox") }, "FIREFOX.exe"), "Case/extension mismatch"); Assert(!RuleSafety.Matches(new[] { Rule("firefox") }, "chrome"), "Wrong app matched"); });
        Test("Dotted process names do not collapse into the same program", delegate { Assert(RuleSafety.Matches(new[] { Rule("Example.Reader") }, "Example.Reader.exe"), "Dotted executable not matched"); Assert(!RuleSafety.Matches(new[] { Rule("Example.Reader") }, "Example.Editor"), "Unrelated dotted program matched"); });
        Test("Task Manager and security processes remain exempt", delegate { foreach (string n in new[] { "taskmgr.exe", "consent", "explorer", "SecHealthUI", "Still.exe", "winlogon" }) Assert(!RuleSafety.IsAllowed(n), "Protected program allowed: " + n); });
        Test("Corrupt primary state recovers the last good backup", delegate { string d = NewDirectory(); var store = new StateStore(d); var state = AppState.New(); store.Save(state); state.Settings.Minutes = 45; store.Save(state); File.WriteAllText(store.StatePath, "broken json"); var load = new StateStore(d); Assert(load.Load().Settings.Minutes == 10 && load.RecoveredBackup, "Backup not recovered"); });
        Test("Unreadable saved state is not silently erased", delegate { string d = NewDirectory(); string p = Path.Combine(d, "state.json"); File.WriteAllText(p, "not json"); Throws<IOException>(delegate { Engine(d); }); Assert(File.ReadAllText(p) == "not json", "User state overwritten"); });
        Test("Failed persistence prevents a new lock from starting", delegate { string file = Path.Combine(NewDirectory(), "not-a-directory"); File.WriteAllText(file, "x"); var e = Engine(file); Throws<IOException>(delegate { e.Start(30, "break", "", null); }); Assert(!e.IsActive, "Unsaved timer left active"); });
        Test("Failed completion save does not lose session or duplicate history", delegate { string d = NewDirectory(); var e = Engine(d); e.Start(10, "break", "", null); string moved = d + "-original"; Directory.Move(d, moved); File.WriteAllText(d, "blocked"); now = now.AddSeconds(12); Throws<IOException>(delegate { e.ObserveExpiry(); }); Assert(e.IsActive && e.RemainingSeconds == 0 && e.State.History.Count == 0, "Failure lost or duplicated session"); File.Delete(d); Directory.Move(moved, d); Assert(e.ObserveExpiry() && e.State.History.Count == 1, "Retry did not finish cleanly"); });
        Test("Unicode reminders round-trip and no temporary files leak", delegate { string d = NewDirectory(); var e = Engine(d); e.Start(30, "break", "Ler capitulo: coracao, atencao, pausa - 日本語", null); var reopened = Engine(d); Assert(reopened.State.Active.Intention.Contains("日本語"), "Unicode lost"); Assert(Directory.GetFiles(d, "*.tmp").Length == 0, "Atomic-write temporary file leaked"); });
        Test("Time labels handle hours and zero", delegate { Assert(SessionEngine.FormatTime(0) == "00:00" && SessionEngine.FormatTime(60) == "01:00" && SessionEngine.FormatTime(3661) == "01:01:01" && SessionEngine.FormatTime(86400) == "24:00:00", "Invalid time formatting"); });
        Test("Practice plan rejects timers below its initial ten-minute minimum", delegate { var e = Practice(NewDirectory()); Assert(e.MinimumMinutes == 10, "Wrong first level"); Throws<InvalidOperationException>(delegate { e.Start(599, "break", "", null); }); Assert(!e.IsActive, "Short timer started"); });
        Test("Observed completed session earns one practice day", delegate { var e = Practice(NewDirectory()); CompleteDay(e); Assert(e.State.PracticeDays == 1 && e.State.History[0].EarnedDay, "No practice credit"); });
        Test("Multiple sessions on one date cannot farm practice days", delegate { var e = Practice(NewDirectory()); CompleteDay(e); CompleteDay(e); Assert(e.State.PracticeDays == 1 && !e.State.History[0].EarnedDay, "Duplicate day credit"); });
        Test("Five separate days unlock a higher minimum on the next day", delegate { var e = Practice(NewDirectory()); for (int i = 0; i < 5; i++) { if (i > 0) now = now.AddDays(1); CompleteDay(e); } Assert(e.MinimumMinutes == 10, "Level changed mid-day"); now = now.AddDays(1); Assert(e.MinimumMinutes == 15, "Next level missing"); Throws<InvalidOperationException>(delegate { e.Start(600, "break", "", null); }); });
        Test("All six practice levels advance and final minimum stays sixty", delegate { var e = Practice(NewDirectory()); for (int i = 0; i < 31; i++) { if (i > 0) now = now.AddDays(1); CompleteDay(e); } Assert(e.MinimumMinutes == 60 && e.LevelIndex == 5 && e.State.PracticeDays == 31, "Progression boundary wrong"); });
        Test("Early exit earns no practice day", delegate { var e = Practice(NewDirectory()); e.Start(600, "break", "", null); for (int i = 0; i < 599; i++) { now = now.AddSeconds(1); running++; e.ObservePresence(); } e.EndEarly("Need to stop early"); Assert(e.State.PracticeDays == 0, "Early exit earned credit"); });
        Test("Closed-app expiry cannot earn a practice day", delegate { string d = NewDirectory(); var e = Practice(d); e.Start(600, "break", "", null); now = now.AddHours(2); var reopened = Practice(d); reopened.ObserveExpiry(); Assert(reopened.State.PracticeDays == 0 && !reopened.IsActive, "Offline expiry earned credit or failed to release"); });
        Test("Sleep and clock jumps cannot supply observed practice time", delegate { var e = Practice(NewDirectory()); e.Start(600, "break", "", null); now = now.AddMinutes(10); running += 600; e.ObservePresence(); e.ObserveExpiry(); Assert(e.State.PracticeDays == 0, "Sleep interval earned credit"); });
        Test("Wall-clock-only forward jump earns no practice day", delegate { var e = Practice(NewDirectory()); e.Start(600, "break", "", null); now = now.AddDays(1); running++; e.ObservePresence(); e.ObserveExpiry(); Assert(e.State.PracticeDays == 0, "Clock jump earned credit"); });
        Test("Missed dates pause progress without erasing completed days", delegate { var e = Practice(NewDirectory()); CompleteDay(e); now = now.AddDays(20); Assert(e.State.PracticeDays == 1 && e.MinimumMinutes == 10, "Missed days changed progress"); CompleteDay(e); Assert(e.State.PracticeDays == 2, "Practice failed after pause"); });
        Test("Clearing visible history and reopening preserves practice progress", delegate { string d = NewDirectory(); var e = Practice(d); CompleteDay(e); e.State.History.Clear(); e.SaveSettings(); var reopened = Practice(d); Assert(reopened.State.PracticeDays == 1 && reopened.State.LastPracticeDate == e.State.LastPracticeDate, "History clearing reset progression"); });
        Test("Backward calendar dates cannot earn another day", delegate { var e = Practice(NewDirectory()); CompleteDay(e); now = now.AddDays(-1); CompleteDay(e); Assert(e.State.PracticeDays == 1, "Backward date farming allowed"); });
        Test("Selected-program sessions earn practice credit under the same minimum", delegate { var e = Practice(NewDirectory()); e.Start(600, "apps", "Study", new[] { Rule("firefox") }); for (int i = 0; i < 600; i++) { now = now.AddSeconds(1); running++; e.ObservePresence(); } e.ObserveExpiry(); Assert(e.State.PracticeDays == 1 && e.State.History[0].EarnedDay, "Selected-program credit differs"); });
        Test("Higher minimum survives history clearing and restart", delegate { string d = NewDirectory(); var e = Practice(d); for (int i = 0; i < 5; i++) { if (i > 0) now = now.AddDays(1); CompleteDay(e); } now = now.AddDays(1); e.State.History.Clear(); e.SaveSettings(); var reopened = Practice(d); Assert(reopened.MinimumMinutes == 15, "Earned minimum reset"); Throws<InvalidOperationException>(delegate { reopened.Start(600, "break", "", null); }); });
        Test("Failed practice save rolls back credit and retry earns exactly one day", delegate { string d = NewDirectory(); var e = Practice(d); e.Start(600, "break", "", null); for (int i = 0; i < 600; i++) { now = now.AddSeconds(1); running++; e.ObservePresence(); } string moved = d + "-original"; Directory.Move(d, moved); File.WriteAllText(d, "blocked"); Throws<IOException>(delegate { e.ObserveExpiry(); }); Assert(e.State.PracticeDays == 0 && e.State.History.Count == 0 && e.IsActive, "Unsaved credit leaked"); File.Delete(d); Directory.Move(moved, d); e.ObserveExpiry(); Assert(e.State.PracticeDays == 1 && e.State.History.Count == 1, "Credit duplicated or lost"); });
        Test("Dark theme preference survives reopening", delegate { string d = NewDirectory(); var e = Practice(d); e.State.Settings.DarkMode = true; e.SaveSettings(); Assert(Practice(d).State.Settings.DarkMode, "Dark preference lost"); e.State.Settings.DarkMode = false; e.SaveSettings(); Assert(!Practice(d).State.Settings.DarkMode, "Light preference lost"); });
        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed");
        string resolved = Path.GetFullPath(root);
        if (!resolved.StartsWith(basis.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("Unsafe test cleanup path");
        Directory.Delete(resolved, true);
        return failed == 0 ? 0 : 1;
    }
}
