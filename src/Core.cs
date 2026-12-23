using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Xml;

namespace Still
{
    public static class DataLimits
    {
        public static void Text(string value, int maximum, string field)
        {
            if (value != null && value.Length > maximum) throw new SerializationException(field + " is too long.");
        }
        public static void Rules(List<AppRule> rules)
        {
            if (rules == null) return;
            if (rules.Count > 128) throw new SerializationException("Too many selected programs.");
            foreach (AppRule rule in rules.Where(r => r != null)) { Text(rule.Name, 256, "Program name"); Text(rule.ProcessName, 260, "Process name"); Text(rule.Path, 4096, "Program path"); }
        }
        public static string DisplayName(string value) { value = value ?? ""; return value.Length <= 256 ? value : value.Substring(0, 256); }
    }

    public static class TestPathSafety
    {
        public static void Validate(string data, string captures, string production)
        {
            string normal = Path.GetFullPath(production).TrimEnd(Path.DirectorySeparatorChar);
            foreach (string path in new[] { data, captures })
            {
                string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
                if (full == Path.GetPathRoot(full).TrimEnd(Path.DirectorySeparatorChar) || full.StartsWith(@"\\")) throw new IOException("Choose a dedicated local test folder.");
                if (String.Equals(full, normal, StringComparison.OrdinalIgnoreCase) || full.StartsWith(normal + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || normal.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Test folders must be separate from your real Still data.");
                DirectoryInfo item = new DirectoryInfo(full);
                while (item != null) { if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked test folders are not supported."); item = item.Parent; }
            }
        }
    }

    [DataContract]
    public sealed class AppRule
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public string ProcessName { get; set; }
        [DataMember] public string Path { get; set; }
        public override string ToString() { return Name ?? ProcessName ?? "Application"; }
    }

    [DataContract]
    public sealed class Preferences
    {
        [DataMember] public int Minutes { get; set; }
        [DataMember] public string Mode { get; set; }
        [DataMember] public string Intention { get; set; }
        [DataMember] public bool ResumeAtSignIn { get; set; }
        [DataMember] public bool PlaySound { get; set; }
        [DataMember] public bool DarkMode { get; set; }
        [DataMember] public List<AppRule> Apps { get; set; }
        public static Preferences Defaults()
        {
            return new Preferences { Minutes = 10, Mode = "break", Intention = "", ResumeAtSignIn = true, PlaySound = false, Apps = new List<AppRule>() };
        }
        public void Normalize()
        {
            DataLimits.Text(Intention, 120, "Reminder"); DataLimits.Rules(Apps);
            Minutes = Math.Max(1, Math.Min(1440, Minutes));
            if (Mode != "apps") Mode = "break";
            if (Apps == null) Apps = new List<AppRule>();
            Apps = Apps.Where(a => a != null && RuleSafety.IsAllowed(a.ProcessName)).GroupBy(a => a.ProcessName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            Intention = Intention ?? "";
        }
    }

    [DataContract]
    public sealed class Session
    {
        [DataMember] public double ObservedSeconds { get; set; }
        [DataMember] public string Id { get; set; }
        [DataMember] public long StartedUtcTicks { get; set; }
        [DataMember] public long EndsUtcTicks { get; set; }
        [DataMember] public int DurationSeconds { get; set; }
        [DataMember] public string Mode { get; set; }
        [DataMember] public string Intention { get; set; }
        [DataMember] public List<AppRule> Apps { get; set; }
        public int RemainingSeconds(DateTime utcNow)
        {
            return (int)Math.Max(0, Math.Min(DurationSeconds, Math.Ceiling((EndsUtcTicks - utcNow.ToUniversalTime().Ticks) / (double)TimeSpan.TicksPerSecond)));
        }
        public bool Expired(DateTime utcNow) { return RemainingSeconds(utcNow) == 0; }
        public DateTime EndsLocal { get { return new DateTime(EndsUtcTicks, DateTimeKind.Utc).ToLocalTime(); } }
    }

    [DataContract]
    public sealed class HistoryEntry
    {
        [DataMember] public bool EarnedDay { get; set; }
        [DataMember] public string SessionId { get; set; }
        [DataMember] public long StartedUtcTicks { get; set; }
        [DataMember] public long FinishedUtcTicks { get; set; }
        [DataMember] public int PlannedSeconds { get; set; }
        [DataMember] public int ProtectedSeconds { get; set; }
        [DataMember] public string Mode { get; set; }
        [DataMember] public string Intention { get; set; }
        [DataMember] public bool Completed { get; set; }
        [DataMember] public string ExitReason { get; set; }
    }

    [DataContract]
    public sealed class AppState
    {
        public const int MaxHistoryEntries = 1000;
        [DataMember] public int PracticeDays { get; set; }
        [DataMember] public string LastPracticeDate { get; set; }
        [DataMember] public int Version { get; set; }
        [DataMember] public Preferences Settings { get; set; }
        [DataMember] public Session Active { get; set; }
        [DataMember] public List<HistoryEntry> History { get; set; }
        public static AppState New()
        {
            return new AppState { Version = 1, Settings = Preferences.Defaults(), History = new List<HistoryEntry>() };
        }
        public void Normalize()
        {
            if (Version != 0 && Version != 1) throw new SerializationException("This saved state uses an unsupported version.");
            DataLimits.Text(LastPracticeDate, 10, "Practice date");
            DateTime date;
            if (!String.IsNullOrEmpty(LastPracticeDate) && !DateTime.TryParseExact(LastPracticeDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) throw new SerializationException("The practice date is invalid.");
            if (Settings == null) Settings = Preferences.Defaults();
            PracticeDays = Math.Max(0, Math.Min(100000, PracticeDays));
            Settings.Normalize();
            if (History == null) History = new List<HistoryEntry>();
            if (History.Any(h => h == null || h.StartedUtcTicks <= 0 || h.StartedUtcTicks > DateTime.MaxValue.Ticks || h.FinishedUtcTicks <= 0 || h.FinishedUtcTicks > DateTime.MaxValue.Ticks || h.PlannedSeconds < 1 || h.PlannedSeconds > 86400 || h.ProtectedSeconds < 0 || h.ProtectedSeconds > h.PlannedSeconds))
                throw new SerializationException("The saved history is invalid.");
            if (History.Count > MaxHistoryEntries) History = History.Take(MaxHistoryEntries).ToList();
            foreach (HistoryEntry entry in History) { DataLimits.Text(entry.SessionId, 64, "Session identifier"); DataLimits.Text(entry.Intention, 120, "Reminder"); DataLimits.Text(entry.ExitReason, 300, "Exit reason"); }
            if (Active != null)
            {
                if (String.IsNullOrWhiteSpace(Active.Id)) throw new SerializationException("The saved timer identifier is missing.");
                DataLimits.Text(Active.Id, 64, "Session identifier"); DataLimits.Text(Active.Intention, 120, "Reminder"); DataLimits.Rules(Active.Apps);
                if (Active.DurationSeconds < 1 || Active.DurationSeconds > 86400 || Active.StartedUtcTicks <= 0 || Active.StartedUtcTicks > DateTime.MaxValue.Ticks || Active.EndsUtcTicks <= Active.StartedUtcTicks || Active.EndsUtcTicks > DateTime.MaxValue.Ticks || Active.EndsUtcTicks - Active.StartedUtcTicks != (long)Active.DurationSeconds * TimeSpan.TicksPerSecond)
                    throw new SerializationException("The saved timer is invalid.");
                if (Double.IsNaN(Active.ObservedSeconds) || Double.IsInfinity(Active.ObservedSeconds)) Active.ObservedSeconds = 0;
                Active.ObservedSeconds = Math.Max(0, Math.Min(Active.DurationSeconds, Active.ObservedSeconds));
                if (Active.Mode != "apps" && Active.Mode != "break") throw new SerializationException("The saved timer mode is invalid.");
                if (Active.Apps == null) Active.Apps = new List<AppRule>();
                Active.Apps = Active.Apps.Where(a => a != null && RuleSafety.IsAllowed(a.ProcessName)).ToList();
                if (Active.Mode == "apps" && Active.Apps.Count == 0) throw new SerializationException("The saved program timer has no valid targets.");
            }
        }
    }

    public static class RuleSafety
    {
        static readonly HashSet<string> Protected = new HashSet<string>(new[] {
            "still", "still.tests", "system", "idle", "registry", "explorer", "taskmgr", "winlogon", "logonui", "consent", "dwm", "csrss", "svchost", "lsass", "services", "smss", "sihost", "fontdrvhost", "securityhealthsystray", "securityhealthservice", "sechealthui", "securityhealthhost", "mssense", "msmpeng"
        }, StringComparer.OrdinalIgnoreCase);
        public static string NormalizeName(string name)
        {
            name = System.IO.Path.GetFileName((name ?? "").Trim());
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
        }
        public static bool IsAllowed(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return false;
            name = NormalizeName(name);
            return name.Length > 0 && !Protected.Contains(name);
        }
        public static bool Matches(IEnumerable<AppRule> rules, string processName)
        {
            if (!IsAllowed(processName) || rules == null) return false;
            string normalized = NormalizeName(processName);
            return rules.Any(r => r != null && String.Equals(NormalizeName(r.ProcessName), normalized, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class StateStore
    {
        public string DirectoryPath { get; private set; }
        public string StatePath { get { return System.IO.Path.Combine(DirectoryPath, "state.json"); } }
        public bool RecoveredBackup { get; private set; }
        public StateStore(string directory) { DirectoryPath = Path.GetFullPath(directory); }
        static void RejectLink(string path)
        {
            try { if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked state files or directories are not supported."); }
            catch (FileNotFoundException) { } catch (DirectoryNotFoundException) { }
        }
        void CheckPaths() { RejectLink(DirectoryPath); RejectLink(StatePath); RejectLink(StatePath + ".bak"); }
        static SecurityIdentifier[] TrustedSids() { return new[] { WindowsIdentity.GetCurrent().User, new SecurityIdentifier("S-1-5-18"), new SecurityIdentifier("S-1-5-32-544") }; }
        public void SecureExistingStorage()
        {
            CheckPaths();
            if (!Directory.Exists(DirectoryPath)) return;
            var acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false);
            foreach (SecurityIdentifier sid in TrustedSids()) acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(DirectoryPath, acl);
            foreach (string path in new[] { StatePath, StatePath + ".bak" }) if (File.Exists(path))
            {
                var fileAcl = new FileSecurity(); fileAcl.SetAccessRuleProtection(true, false);
                foreach (SecurityIdentifier sid in TrustedSids()) fileAcl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, AccessControlType.Allow));
                File.SetAccessControl(path, fileAcl);
            }
        }
        public AppState Load()
        {
            CheckPaths();
            if (!File.Exists(StatePath))
            {
                if (!File.Exists(StatePath + ".bak")) return AppState.New();
                try { AppState recovered = Read(StatePath + ".bak"); RecoveredBackup = true; return recovered; }
                catch (Exception error) { throw new IOException("Still could not read its backup. Existing data has been left in place.", error); }
            }
            try { return Read(StatePath); }
            catch (Exception first)
            {
                if (File.Exists(StatePath + ".bak"))
                {
                    try { AppState state = Read(StatePath + ".bak"); RecoveredBackup = true; return state; }
                    catch { }
                }
                throw new IOException("Still could not read its saved settings. Your existing data has been left in place.", first);
            }
        }
        static AppState Read(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 4 * 1024 * 1024) throw new SerializationException("The saved state is too large.");
                var quotas = new XmlDictionaryReaderQuotas { MaxDepth = 16, MaxStringContentLength = 8192, MaxArrayLength = 8192 };
                AppState state;
                using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, quotas)) state = (AppState)new DataContractJsonSerializer(typeof(AppState)).ReadObject(reader);
                if (state == null) throw new SerializationException("Empty state.");
                state.Normalize();
                return state;
            }
        }
        public void Save(AppState state)
        {
            CheckPaths();
            Directory.CreateDirectory(DirectoryPath);
            SecureExistingStorage();
            string temp = StatePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new DataContractJsonSerializer(typeof(AppState)).WriteObject(stream, state);
                    if (stream.Length > 4 * 1024 * 1024) throw new IOException("The saved state exceeds its size limit. Existing data was preserved.");
                    stream.Flush(true);
                }
                if (File.Exists(StatePath)) File.Replace(temp, StatePath, StatePath + ".bak", true);
                else File.Move(temp, StatePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public sealed class SessionEngine
    {
        readonly StateStore store;
        readonly Func<DateTime> clock;
        readonly bool progression;
        readonly Func<double> monotonic;
        double lastPulse;
        string countdownId;
        double countdownAnchor;
        int countdownRemaining;
        void ResetCountdown()
        {
            countdownId = IsActive ? State.Active.Id : null;
            countdownAnchor = monotonic(); countdownRemaining = IsActive ? State.Active.RemainingSeconds(clock()) : 0;
        }
        public const int DaysPerLevel = 5;
        static readonly int[] Levels = { 10, 15, 20, 30, 45, 60 };
        string Today { get { return clock().ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }
        public int LevelIndex { get { return Math.Min(Levels.Length - 1, Math.Max(0, State.PracticeDays - (State.LastPracticeDate == Today && State.PracticeDays > 0 ? 1 : 0)) / DaysPerLevel); } }
        public int MinimumMinutes { get { return progression ? Levels[LevelIndex] : 1; } }
        public string PracticeSummary { get { return "Level " + (LevelIndex + 1) + " of 6: " + MinimumMinutes + " min minimum  |  " + State.PracticeDays + " completed days" + (State.LastPracticeDate == Today ? "  |  Today complete" : "  |  Today still to do"); } }
        public void ObservePresence()
        {
            double current = monotonic(), delta = current - lastPulse; lastPulse = current;
            if (IsActive && delta > 0 && delta <= 2)
                State.Active.ObservedSeconds = Math.Min(State.Active.DurationSeconds, State.Active.ObservedSeconds + delta);
        }
        public AppState State { get; private set; }
        public SessionEngine(StateStore stateStore, Func<DateTime> utcClock, bool enforceProgression = true, Func<double> elapsedClock = null)
        {
            store = stateStore; clock = utcClock; State = store.Load();
            progression = enforceProgression; monotonic = elapsedClock ?? delegate { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; }; lastPulse = monotonic();
            ResetCountdown();
        }
        public bool IsActive { get { return State.Active != null; } }
        public int RemainingSeconds
        {
            get
            {
                if (!IsActive) return 0;
                if (countdownId != State.Active.Id) ResetCountdown();
                int elapsedRemaining = (int)Math.Max(0, Math.Ceiling(countdownRemaining - Math.Max(0, monotonic() - countdownAnchor)));
                return Math.Min(State.Active.RemainingSeconds(clock()), elapsedRemaining);
            }
        }
        public void SaveSettings() { State.Settings.Normalize(); store.Save(State); }
        public void Start(int seconds, string mode, string intention, IEnumerable<AppRule> rules)
        {
            if (IsActive) throw new InvalidOperationException("A timer is already running.");
            if (seconds < 1 || seconds > 86400) throw new ArgumentOutOfRangeException("seconds");
            if (progression && seconds < MinimumMinutes * 60) throw new InvalidOperationException("Your current level requires at least " + MinimumMinutes + " minutes. Shorter timers are unavailable.");
            if (mode != "apps" && mode != "break") throw new ArgumentException("Unknown timer mode.");
            DataLimits.Text(intention, 120, "Reminder");
            var input = (rules ?? new AppRule[0]).Take(129).ToList(); DataLimits.Rules(input);
            var apps = input.Where(a => a != null && RuleSafety.IsAllowed(a.ProcessName)).GroupBy(a => a.ProcessName, StringComparer.OrdinalIgnoreCase).Select(g => new AppRule { Name = g.First().Name, ProcessName = g.First().ProcessName, Path = g.First().Path }).ToList();
            if (mode == "apps" && apps.Count == 0) throw new InvalidOperationException("Choose at least one distracting app first.");
            DateTime now = clock().ToUniversalTime();
            State.Active = new Session { Id = Guid.NewGuid().ToString("N"), StartedUtcTicks = now.Ticks, EndsUtcTicks = now.AddSeconds(seconds).Ticks, DurationSeconds = seconds, Mode = mode, Intention = (intention ?? "").Trim(), Apps = apps };
            try { store.Save(State); }
            catch { State.Active = null; throw; }
            lastPulse = monotonic();
            ResetCountdown();
        }
        public bool ObserveExpiry()
        {
            if (!IsActive || RemainingSeconds > 0) return false;
            Finish(true, ""); return true;
        }
        public void EndEarly(string reason)
        {
            if (!IsActive) return;
            if (RemainingSeconds == 0) { Finish(true, ""); return; }
            if (String.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 8) throw new ArgumentException("Write a short reason before ending early.");
            DataLimits.Text(reason, 300, "Exit reason");
            Finish(false, reason.Trim());
        }
        void Finish(bool completed, string reason)
        {
            Session session = State.Active;
            if (session == null) return;
            DateTime now = clock().ToUniversalTime();
            int elapsed = completed ? session.DurationSeconds : Math.Max(0, Math.Min(session.DurationSeconds, (int)((now.Ticks - session.StartedUtcTicks) / TimeSpan.TicksPerSecond)));
            var entry = new HistoryEntry { SessionId = session.Id, StartedUtcTicks = session.StartedUtcTicks, FinishedUtcTicks = completed ? session.EndsUtcTicks : now.Ticks, PlannedSeconds = session.DurationSeconds, ProtectedSeconds = elapsed, Mode = session.Mode, Intention = session.Intention, Completed = completed, ExitReason = reason };
            int oldDays = State.PracticeDays; string oldDate = State.LastPracticeDate;
            // Credit only observed runtime, never an expired deadline from a closed/sleeping app.
            // A strictly later calendar date prevents duplicate days and backward-date farming.
            if (progression && completed && session.ObservedSeconds >= MinimumMinutes * 60 - 1 &&
                session.DurationSeconds >= MinimumMinutes * 60 && now.Ticks >= session.EndsUtcTicks &&
                String.CompareOrdinal(Today, State.LastPracticeDate ?? "") > 0)
            {
                State.PracticeDays++; State.LastPracticeDate = Today; entry.EarnedDay = true;
            }
            bool added = !State.History.Any(h => h.SessionId == session.Id);
            List<HistoryEntry> oldHistory = State.History;
            if (added)
            {
                State.History = oldHistory.Take(AppState.MaxHistoryEntries - 1).ToList();
                State.History.Insert(0, entry);
            }
            State.Active = null;
            try { store.Save(State); }
            catch { State.Active = session; State.PracticeDays = oldDays; State.LastPracticeDate = oldDate; State.History = oldHistory; throw; }
        }
        public int ProtectedMinutesToday()
        {
            DateTime today = clock().ToLocalTime().Date;
            return State.History.Where(h => new DateTime(h.FinishedUtcTicks, DateTimeKind.Utc).ToLocalTime().Date == today).Sum(h => h.ProtectedSeconds) / 60;
        }
        public static string FormatTime(int seconds)
        {
            seconds = Math.Max(0, seconds);
            TimeSpan span = TimeSpan.FromSeconds(seconds);
            return seconds >= 3600 ? ((int)span.TotalHours).ToString("00") + ":" + span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00") : span.Minutes.ToString("00") + ":" + span.Seconds.ToString("00");
        }
    }
}
