using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.CompilerServices;

namespace Still
{
    internal static class Xp
    {
        public static bool Dark;
        public static Color Surface { get { return Dark ? Color.FromArgb(34, 38, 49) : Face; } }
        public static Color Ink { get { return Dark ? Color.FromArgb(231, 233, 239) : Color.Black; } }
        sealed class Original { public Color Back, Fore; }
        static readonly ConditionalWeakTable<Control, Original> Originals = new ConditionalWeakTable<Control, Original>();
        public static void Apply(Control control)
        {
            Remember(control); ApplyCore(control);
        }
        static void Remember(Control control)
        {
            Originals.GetValue(control, delegate(Control c) { return new Original { Back = c.BackColor, Fore = c.ForeColor }; });
            foreach (Control child in control.Controls) Remember(child);
        }
        static void ApplyCore(Control control)
        {
            Original style = Originals.GetValue(control, delegate(Control c) { return new Original { Back = c.BackColor, Fore = c.ForeColor }; });
            if (Dark)
            {
                bool input = control is TextBoxBase || control is ListBox || control is NumericUpDown || control is DataGridView;
                control.BackColor = style.Back == Color.Transparent ? Color.Transparent : input ? Color.FromArgb(24, 28, 36) : style.Back == Color.White ? Color.FromArgb(34, 38, 49) : Surface;
                if (control is LockScreen) control.BackColor = Color.FromArgb(20, 36, 67);
                control.ForeColor = style.Fore == Navy ? Color.FromArgb(155, 198, 255) : style.Fore == Muted ? Color.FromArgb(174, 181, 195) : Ink;
            }
            else { control.BackColor = style.Back; control.ForeColor = style.Fore; }
            DataGridView grid = control as DataGridView;
            if (grid != null)
            {
                grid.BackgroundColor = Dark ? Color.FromArgb(24, 28, 36) : Color.White;
                grid.DefaultCellStyle.BackColor = grid.BackgroundColor; grid.DefaultCellStyle.ForeColor = Ink;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Surface; grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
                grid.GridColor = Dark ? Color.FromArgb(68, 76, 91) : Color.FromArgb(210, 210, 197);
            }
            foreach (Control child in control.Controls) ApplyCore(child);
            control.Invalidate(true);
        }
        public static readonly Color Face = Color.FromArgb(236, 233, 216);
        public static readonly Color Blue = Color.FromArgb(0, 84, 227);
        public static readonly Color Navy = Color.FromArgb(0, 51, 102);
        public static readonly Color Muted = Color.FromArgb(90, 90, 80);
        public static Font CaptionFont() { return new Font("Trebuchet MS", 10, FontStyle.Bold, GraphicsUnit.Point); }
        public static Font Font(float size, FontStyle style) { return new Font("Tahoma", size, style, GraphicsUnit.Point); }
        public static Label Label(string text, float size, FontStyle style)
        {
            return new Label { Text = text, AutoSize = false, Font = Font(size, style), BackColor = Color.Transparent, ForeColor = Color.Black };
        }
        public static XpButton Button(string text, EventHandler click)
        {
            XpButton button = new XpButton { Text = text, Font = Font(9, FontStyle.Regular) };
            if (click != null) button.Click += click;
            return button;
        }
        public static void Box(Graphics g, Rectangle rectangle, Color fill)
        {
            using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, rectangle);
            ControlPaint.DrawBorder3D(g, rectangle, Border3DStyle.Sunken);
        }
    }

    internal sealed class XpButton : Button
    {
        bool hot, down;
        public bool Primary { get; set; }
        public XpButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat; BackColor = Xp.Face; Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color top = Xp.Dark ? Color.FromArgb(down ? 47 : 72, down ? 53 : 80, down ? 66 : 98) : down ? Color.FromArgb(215, 217, 207) : Color.White;
            Color bottom = Xp.Dark ? Color.FromArgb(38, 44, 57) : down ? Color.FromArgb(232, 232, 224) : Color.FromArgb(219, 216, 202);
            if (!Enabled) { top = Xp.Surface; bottom = Xp.Surface; }
            using (var gradient = new LinearGradientBrush(r, top, bottom, LinearGradientMode.Vertical)) e.Graphics.FillRectangle(gradient, r);
            using (var pen = new Pen(Enabled ? Color.FromArgb(0, 60, 116) : Color.FromArgb(170, 170, 160))) e.Graphics.DrawRectangle(pen, r);
            if (Enabled && (hot || Primary || Focused))
                using (var pen = new Pen(hot ? Color.FromArgb(235, 172, 52) : Color.FromArgb(131, 180, 226), 2)) e.Graphics.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
            Rectangle text = new Rectangle(5, down ? 3 : 2, Width - 10, Height - 4);
            TextRenderer.DrawText(e.Graphics, Text, Font, text, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(5, 5, Width - 10, Height - 10));
        }
    }

    internal sealed class XpTabs : TabControl
    {
        public XpTabs()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed; ItemSize = new Size(120, 30); SizeMode = TabSizeMode.Fixed;
            Font = Xp.Font(9, FontStyle.Regular); Padding = new Point(14, 5);
        }
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if ((message.Msg == 0x000F || message.Msg == 0x0317 || message.Msg == 0x0318) && Xp.Dark && TabPages.Count > 0)
            {
                Rectangle last = GetTabRect(TabPages.Count - 1);
                using (Graphics graphics = message.Msg == 0x000F ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(message.WParam))
                using (var brush = new SolidBrush(Xp.Surface)) graphics.FillRectangle(brush, last.Right + 1, 0, Math.Max(0, Width - last.Right - 1), last.Bottom);
            }
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Rectangle r = GetTabRect(e.Index);
            bool selected = SelectedIndex == e.Index;
            if (!selected) { r.Y += 3; r.Height -= 3; }
            using (var fill = new LinearGradientBrush(r, Xp.Dark ? Color.FromArgb(selected ? 34 : 56, selected ? 38 : 62, selected ? 49 : 76) : selected ? Color.White : Color.FromArgb(247, 246, 240), Xp.Dark ? Xp.Surface : selected ? Color.White : Color.FromArgb(226, 224, 211), LinearGradientMode.Vertical)) e.Graphics.FillRectangle(fill, r);
            using (var pen = new Pen(Color.FromArgb(145, 155, 156))) e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (selected)
            {
                using (var pen = new Pen(Color.FromArgb(230, 139, 44), 3)) e.Graphics.DrawLine(pen, r.Left + 2, r.Top + 1, r.Right - 3, r.Top + 1);
                using (var pen = new Pen(Xp.Dark ? Xp.Surface : Color.White, 3)) e.Graphics.DrawLine(pen, r.Left + 1, r.Bottom - 1, r.Right - 2, r.Bottom - 1);
            }
            TextRenderer.DrawText(e.Graphics, TabPages[e.Index].Text, Font, r, Xp.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class XpProgress : Control
    {
        double fraction;
        public double Fraction { get { return fraction; } set { double next = Math.Max(0, Math.Min(1, value)); if (Math.Abs(next - fraction) < 0.00001) return; fraction = next; Invalidate(); } }
        public XpProgress() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Height = 24; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = ClientRectangle; r.Width--; r.Height--;
            Xp.Box(e.Graphics, r, Xp.Dark ? Color.FromArgb(24, 28, 36) : Color.FromArgb(250, 250, 244));
            int count = Math.Max(1, (Width - 8) / 11), filled = (int)Math.Round(count * fraction);
            for (int n = 0; n < filled; n++)
            {
                Rectangle b = new Rectangle(4 + n * 11, 4, 8, Math.Max(1, Height - 9));
                using (var brush = new LinearGradientBrush(b, Color.FromArgb(163, 231, 131), Color.FromArgb(27, 151, 40), LinearGradientMode.Vertical)) e.Graphics.FillRectangle(brush, b);
            }
        }
    }

    internal sealed class XpCheckBox : CheckBox
    {
        public XpCheckBox() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            Rectangle box = new Rectangle(1, (Height - 13) / 2, 13, 13);
            using (var brush = new LinearGradientBrush(box, Color.White, Enabled ? Color.FromArgb(215, 226, 211) : Xp.Face, LinearGradientMode.Vertical)) e.Graphics.FillRectangle(brush, box);
            using (var pen = new Pen(Enabled ? Color.FromArgb(28, 81, 128) : Color.Gray)) e.Graphics.DrawRectangle(pen, box);
            if (Checked) using (var pen = new Pen(Enabled ? Color.FromArgb(28, 126, 38) : Color.Gray, 2)) e.Graphics.DrawLines(pen, new[] { new Point(box.X + 3, box.Y + 6), new Point(box.X + 6, box.Y + 9), new Point(box.X + 11, box.Y + 3) });
            Rectangle label = new Rectangle(22, 0, Width - 23, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, label, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, label);
        }
    }

    internal sealed class XpRadioButton : RadioButton
    {
        public XpRadioButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            Rectangle circle = new Rectangle(1, (Height - 13) / 2, 13, 13);
            using (var fill = new LinearGradientBrush(circle, Color.White, Color.FromArgb(211, 221, 209), LinearGradientMode.Vertical)) e.Graphics.FillEllipse(fill, circle);
            using (var pen = new Pen(Enabled ? Color.FromArgb(28, 81, 128) : Color.Gray)) e.Graphics.DrawEllipse(pen, circle);
            if (Checked) using (var fill = new SolidBrush(Enabled ? Color.FromArgb(32, 135, 43) : Color.Gray)) e.Graphics.FillEllipse(fill, circle.X + 4, circle.Y + 4, 6, 6);
            Rectangle label = new Rectangle(22, 0, Width - 23, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, label, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, label);
        }
    }

    internal class XpForm : Form
    {
        readonly Icon ownedIcon;
        readonly Font captionFont = Xp.CaptionFont();
        public bool AllowMinimize = true;
        public bool AllowMaximize = true;
        bool hotClose;
        public XpForm()
        {
            FormBorderStyle = FormBorderStyle.None; BackColor = Xp.Face; Font = Xp.Font(9, FontStyle.Regular);
            Padding = new Padding(4, 34, 4, 4); StartPosition = FormStartPosition.CenterScreen;
            ownedIcon = Native.AppIcon; Icon = ownedIcon;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnShown(EventArgs e) { Xp.Apply(this); base.OnShown(e); }
        protected override void Dispose(bool disposing)
        {
            bool release = disposing && !IsDisposed;
            base.Dispose(disposing);
            if (release) { if (ownedIcon != null) ownedIcon.Dispose(); captionFont.Dispose(); }
        }
        Rectangle CloseRectangle { get { return new Rectangle(Width - 31, 5, 24, 24); } }
        Rectangle MaxRectangle { get { return new Rectangle(Width - 58, 5, 24, 24); } }
        Rectangle MinRectangle { get { return new Rectangle(Width - (AllowMaximize ? 85 : 58), 5, 24, 24); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var border = new Pen(Color.FromArgb(0, 55, 194), 4)) e.Graphics.DrawRectangle(border, 2, 2, Width - 4, Height - 4);
            Rectangle title = new Rectangle(3, 3, Width - 6, 29);
            using (var gradient = new LinearGradientBrush(title, Color.FromArgb(60, 148, 255), Color.FromArgb(0, 75, 224), LinearGradientMode.Vertical)) e.Graphics.FillRectangle(gradient, title);
            using (var pen = new Pen(Color.FromArgb(112, 180, 255))) e.Graphics.DrawLine(pen, 8, 3, Width - 8, 3);
            if (Icon != null) e.Graphics.DrawIcon(Icon, new Rectangle(9, 9, 16, 16));
            TextRenderer.DrawText(e.Graphics, Text, captionFont, new Rectangle(31, 6, Math.Max(1, Width - 145), 24), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            DrawTitleButton(e.Graphics, CloseRectangle, true, "x");
            if (AllowMaximize) DrawTitleButton(e.Graphics, MaxRectangle, false, "box");
            if (AllowMinimize) DrawTitleButton(e.Graphics, MinRectangle, false, "min");
        }
        void DrawTitleButton(Graphics g, Rectangle r, bool close, string glyph)
        {
            Color top = close ? Color.FromArgb(244, 155, 117) : Color.FromArgb(127, 181, 255);
            Color bottom = close ? (hotClose ? Color.FromArgb(244, 62, 36) : Color.FromArgb(193, 48, 29)) : Color.FromArgb(18, 89, 214);
            using (var fill = new LinearGradientBrush(r, top, bottom, LinearGradientMode.Vertical)) g.FillRectangle(fill, r);
            using (var p = new Pen(Color.White)) g.DrawRectangle(p, r);
            using (var p = new Pen(Color.White, 2))
            {
                if (glyph == "x") { g.DrawLine(p, r.X + 7, r.Y + 7, r.Right - 7, r.Bottom - 7); g.DrawLine(p, r.Right - 7, r.Y + 7, r.X + 7, r.Bottom - 7); }
                else if (glyph == "min") g.DrawLine(p, r.X + 6, r.Bottom - 7, r.Right - 6, r.Bottom - 7);
                else g.DrawRectangle(p, r.X + 6, r.Y + 6, 12, 12);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e) { bool h = CloseRectangle.Contains(e.Location); if (h != hotClose) { hotClose = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseRectangle.Contains(e.Location)) { Close(); return; }
            if (AllowMaximize && MaxRectangle.Contains(e.Location)) { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; return; }
            if (AllowMinimize && MinRectangle.Contains(e.Location)) { WindowState = FormWindowState.Minimized; return; }
            if (e.Y < 32) { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); }
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { if (e.Y < 32 && AllowMaximize) WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; base.OnMouseDoubleClick(e); }
        protected override void WndProc(ref Message message)
        {
            const int WM_NCHITTEST = 0x84;
            if (message.Msg == WM_NCHITTEST && AllowMaximize && WindowState == FormWindowState.Normal)
            {
                Point p = PointToClient(new Point(unchecked((short)((long)message.LParam & 0xffff)), unchecked((short)(((long)message.LParam >> 16) & 0xffff))));
                int result = p.X < 5 ? (p.Y < 5 ? 13 : p.Y > Height - 6 ? 16 : 10) : p.X > Width - 6 ? (p.Y < 5 ? 14 : p.Y > Height - 6 ? 17 : 11) : p.Y < 5 ? 12 : p.Y > Height - 6 ? 15 : 0;
                if (result != 0) { message.Result = new IntPtr(result); return; }
            }
            base.WndProc(ref message);
        }
    }
}
