using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Still
{
    internal static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string message);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string text);
        public static readonly int ShowMessage = RegisterWindowMessage("Still.Productivity.ShowWindow.v1");
        public static string ForegroundProcess(out IntPtr window)
        {
            window = GetForegroundWindow();
            uint id; GetWindowThreadProcessId(window, out id);
            if (id == 0) return "";
            try { using (Process p = Process.GetProcessById((int)id)) return p.ProcessName; }
            catch { return ""; }
        }
        public static void Cue(TextBox textBox, string value)
        {
            textBox.HandleCreated += delegate { SendMessage(textBox.Handle, 0x1501, new IntPtr(1), value); };
            if (textBox.IsHandleCreated) SendMessage(textBox.Handle, 0x1501, new IntPtr(1), value);
        }
        public static void UpdateStartup(bool enabled, bool testMode)
        {
            if (testMode) return;
            string executable = Application.ExecutablePath;
            string command = "\"" + executable + "\" --background";
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                string current = key.GetValue("Still", "") as string ?? "";
                if (enabled)
                {
                    if (current.Length > 0 && !String.Equals(current, command, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Another Still startup entry already exists.");
                    key.SetValue("Still", command, RegistryValueKind.String);
                }
                else if (String.Equals(current, command, StringComparison.OrdinalIgnoreCase)) key.DeleteValue("Still", false);
            }
        }
        public static Bitmap AppLogo
        {
            get
            {
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Still.AppLogo"))
                {
                    if (stream == null) { using (Icon fallback = AppIcon) return fallback.ToBitmap(); }
                    using (Image source = Image.FromStream(stream))
                    {
                        var bitmap = new Bitmap(48, 48, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics graphics = Graphics.FromImage(bitmap))
                        {
                            graphics.Clear(Color.Transparent);
                            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                            graphics.DrawImage(source, new Rectangle(0, 0, 48, 48));
                        }
                        return bitmap;
                    }
                }
            }
        }
        public static Icon AppIcon
        {
            get
            {
                try
                {
                    using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Still.AppIcon"))
                        if (stream != null) using (var icon = new Icon(stream, new System.Drawing.Size(48, 48))) return (Icon)icon.Clone();
                    return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                }
                catch { return (Icon)SystemIcons.Application.Clone(); }
            }
        }
    }
}
