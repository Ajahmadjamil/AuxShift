using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Colours, scaling, icons and drawing helpers shared by both windows. Sizes are in 96-dpi pixels.
static class Ui
{
    public static readonly Color Bg = Color.FromArgb(17, 18, 23), Card = Color.FromArgb(27, 29, 36), Hover = Color.FromArgb(38, 41, 50),
        Line = Color.FromArgb(42, 45, 55), Border = Color.FromArgb(58, 63, 78), Fg = Color.FromArgb(242, 244, 250), Dim = Color.FromArgb(150, 157, 176),
        Accent = Color.FromArgb(61, 220, 151), AccentInk = Color.FromArgb(10, 36, 26), Switch = Color.FromArgb(31, 157, 107),
        Gray = Color.FromArgb(107, 114, 133), Warn = Color.FromArgb(255, 176, 92);
    public static readonly float K = Scale();
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

    static float Scale() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
    public static int S(float v) { return (int)Math.Round(v * K); }
    public static Rectangle R(float x, float y, float w, float h) { return new Rectangle(S(x), S(y), S(w), S(h)); }

    public static Font F(float px, bool bold)
    {
        Font f; string key = px + (bold ? "b" : "");
        if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px * K, GraphicsUnit.Pixel);
        return f;
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height)); var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Fill(Graphics g, Color c, RectangleF r, float radius)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath p = Round(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
    }

    public static void Outline(Graphics g, Color c, Rectangle r, float radius, float width)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = width / 2 + 0.5f;
        using (GraphicsPath p = Round(RectangleF.FromLTRB(r.Left + h, r.Top + h, r.Right - h, r.Bottom - h), radius)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p);
    }

    public static void Text(Graphics g, string t, Font f, Color c, Rectangle r, TextFormatFlags align)
    { TextRenderer.DrawText(g, t, f, r, c, align | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine); }

    public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
        Right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter;

    // Icons are drawn on a 24 x 24 grid centred on (cx, cy).
    public static void Icon(Graphics g, string name, float cx, float cy, float size, Color c)
    {
        GraphicsState old = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(cx, cy); g.ScaleTransform(size / 24, size / 24); g.TranslateTransform(-12, -12);
        using (var p = new Pen(c, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var b = new SolidBrush(c))
            switch (name)
            {
                case "laptop": g.DrawRectangle(p, 4, 4, 16, 12); g.DrawLine(p, 2, 19.5f, 22, 19.5f); break;
                case "phone": using (GraphicsPath q = Round(new RectangleF(6, 1, 12, 22), 2)) g.DrawPath(p, q); g.DrawLine(p, 11, 19, 13, 19); break;
                case "both": g.DrawRectangle(p, 2, 4, 13, 12); g.DrawLine(p, 1, 19.5f, 15, 19.5f); g.DrawRectangle(p, 18.5f, 6.5f, 4.5f, 13); break;
                case "headset": g.DrawArc(p, 4, 3, 16, 18, 180, 180); g.DrawRectangle(p, 3, 13, 3, 6); g.DrawRectangle(p, 18, 13, 3, 6); g.DrawLines(p, new[] { new PointF(19.5f, 19), new PointF(17, 22), new PointF(13, 22) }); break;
                case "sliders":
                    g.DrawLine(p, 3, 7.5f, 13.5f, 7.5f); g.DrawEllipse(p, 14, 4.8f, 5.4f, 5.4f); g.DrawLine(p, 20, 7.5f, 21, 7.5f);
                    g.DrawLine(p, 3, 16.5f, 4, 16.5f); g.DrawEllipse(p, 4.6f, 13.8f, 5.4f, 5.4f); g.DrawLine(p, 10.5f, 16.5f, 21, 16.5f); break;
                case "previous": g.FillRectangle(b, 5, 5, 2.4f, 14); g.FillPolygon(b, new[] { new PointF(19, 5), new PointF(19, 19), new PointF(9, 12) }); break;
                case "next": g.FillRectangle(b, 16.6f, 5, 2.4f, 14); g.FillPolygon(b, new[] { new PointF(5, 5), new PointF(5, 19), new PointF(15, 12) }); break;
                case "play": g.FillPolygon(b, new[] { new PointF(7.5f, 4), new PointF(7.5f, 20), new PointF(20, 12) }); break;
                case "pause": g.FillRectangle(b, 5.5f, 4, 5, 16); g.FillRectangle(b, 13.5f, 4, 5, 16); break;
                case "minimize": g.DrawLine(p, 5, 13, 19, 13); break;
                case "close": g.DrawLine(p, 4, 4, 20, 20); g.DrawLine(p, 20, 4, 4, 20); break;
                case "down": g.DrawLines(p, new[] { new PointF(5, 9), new PointF(12, 16), new PointF(19, 9) }); break;
            }
        g.Restore(old);
    }

    // The app's icon: a rounded square with the letter of the current mode.
    public static void Badge(Graphics g, string letter, Rectangle r, Color back)
    {
        Fill(g, back, r, r.Width * 0.24f);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using (var f = new Font("Segoe UI", r.Height * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var b = new SolidBrush(AccentInk))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString(letter, f, b, new RectangleF(r.X, r.Y + r.Height * 0.02f, r.Width, r.Height), sf);
    }
}

// Base for all custom controls: mouse, keyboard, focus ring and screen reader support.
abstract class Soft : Control
{
    protected bool Over, Down;
    public Color Back = Ui.Bg;       // what is behind the control
    protected float Radius = 10;
    protected Soft(AccessibleRole role)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, false); // Press raises Click
        AccessibleRole = role; Cursor = Cursors.Hand; TabStop = true;
    }

    protected abstract void Draw(Graphics g);
    protected virtual void Press() { OnClick(EventArgs.Empty); }
    protected virtual AccessibleStates Extra { get { return AccessibleStates.None; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Back);
        Draw(e.Graphics);
        if (Focused && ShowFocusCues) Ui.Outline(e.Graphics, Ui.Fg, ClientRectangle, Ui.S(Radius), 2);
    }

    protected override void OnMouseEnter(EventArgs e) { Over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool hit = Down && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
        Down = false; Invalidate(); base.OnMouseUp(e);
        if (hit) Press();
    }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; Press(); } base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xF5) { Press(); return; }                             // BM_CLICK, sent by automation tools
        if (m.Msg == 0x203) m.Msg = 0x201;                                  // count a fast second click as a click
        base.WndProc(ref m);
    }

    protected override AccessibleObject CreateAccessibilityInstance() { return new Access(this); }
    class Access : ControlAccessibleObject
    {
        readonly Soft s;
        public Access(Soft s) : base(s) { this.s = s; }
        public override AccessibleStates State { get { return base.State | s.Extra; } }
        public override string DefaultAction { get { return "Press"; } }
        public override void DoDefaultAction() { s.Press(); }
        public override string Value { get { return s.Spoken ?? base.Value; } set { } }
    }
    protected virtual string Spoken { get { return null; } }
}

// Plain text; redraws only when it changes.
class SoftText : Control
{
    readonly TextFormatFlags align;
    public SoftText(string t, Rectangle r, Font f, Color c, Color back, TextFormatFlags align)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false; AccessibleRole = AccessibleRole.StaticText;
        Text = t; Bounds = r; Font = f; ForeColor = c; BackColor = back; this.align = align;
    }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); Ui.Text(e.Graphics, Text, Font, ForeColor, ClientRectangle, align); }
}

class Toggle : Soft
{
    bool on;
    public event Action<bool> Picked;
    public Toggle() : base(AccessibleRole.CheckButton) { Radius = 12; }
    public bool On { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
    protected override AccessibleStates Extra { get { return on ? AccessibleStates.Checked : AccessibleStates.None; } }
    protected override void Press() { On = !on; if (Picked != null) Picked(on); }
    protected override void Draw(Graphics g)
    {
        int m = Ui.S(3), d = Height - 2 * m;
        Ui.Fill(g, on ? Ui.Switch : Ui.Border, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f);
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, on ? Width - m - d - 1 : m, m, d - 1, d - 1);
    }
}

// Rounded button with a text or an icon.
class SoftButton : Soft
{
    public string Glyph; public float GlyphSize = 18; public bool Circle, Outlined;
    public Color Fill = Ui.Card, Ink = Ui.Fg, HoverFill = Ui.Hover;
    public SoftButton() : base(AccessibleRole.PushButton) { }
    public void SetGlyph(string g) { if (Glyph != g) { Glyph = g; Invalidate(); } }
    protected override void Draw(Graphics g)
    {
        float r = Circle ? Height / 2f : Ui.S(Radius);
        var box = new RectangleF(0, 0, Width - 1, Height - 1);
        Ui.Fill(g, Over || Down ? HoverFill : Fill, box, r);
        if (Outlined) Ui.Outline(g, Ui.Border, ClientRectangle, r, Math.Max(1, Ui.K));
        if (Glyph != null) Ui.Icon(g, Glyph, Width / 2f, Height / 2f, Ui.S(GlyphSize), Ink);
        else Ui.Text(g, Text, Font, Ink, ClientRectangle, Ui.Middle);
    }
}

// One third of the Laptop / Phone / Both switch.
class ModeButton : Soft
{
    bool on; string keys = "";
    readonly string glyph, name;
    public ModeButton(string name, string glyph) : base(AccessibleRole.RadioButton) { this.name = name; this.glyph = glyph; Text = AccessibleName = name; Back = Ui.Card; }
    protected override AccessibleStates Extra { get { return on ? AccessibleStates.Checked : AccessibleStates.None; } }
    public void Set(bool on, string keys) { if (this.on != on || this.keys != keys) { this.on = on; this.keys = keys; Invalidate(); } }
    protected override void Draw(Graphics g)
    {
        if (on || Over) Ui.Fill(g, on ? Ui.Accent : Ui.Hover, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(Radius));
        Ui.Icon(g, glyph, Width / 2f, Ui.S(21), Ui.S(21), on ? Ui.AccentInk : Ui.Fg);
        Ui.Text(g, name, Ui.F(14, true), on ? Ui.AccentInk : Ui.Fg, new Rectangle(0, Ui.S(37), Width, Ui.S(22)), Ui.Middle);
        Ui.Text(g, keys, Ui.F(11, false), on ? Color.FromArgb(18, 74, 52) : Ui.Dim, new Rectangle(0, Ui.S(60), Width, Ui.S(18)), Ui.Middle);
    }
}

// One option of a small switch, such as the microphone choice.
class ChoiceButton : Soft
{
    bool on; readonly string glyph;
    public ChoiceButton(string name, string glyph) : base(AccessibleRole.RadioButton) { this.glyph = glyph; Text = name; Radius = 8; }
    public bool On { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
    protected override AccessibleStates Extra { get { return on ? AccessibleStates.Checked : AccessibleStates.None; } }
    protected override void Draw(Graphics g)
    {
        if (on || Over) Ui.Fill(g, on ? Ui.Accent : Ui.Hover, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(Radius));
        Color c = on ? Ui.AccentInk : Ui.Fg; Font f = Ui.F(13, true);
        int icon = Ui.S(15), gap = Ui.S(8), text = TextRenderer.MeasureText(g, Text, f, Size, TextFormatFlags.NoPadding).Width, x = (Width - icon - gap - text) / 2;
        Ui.Icon(g, glyph, x + icon / 2f, Height / 2f, icon, c);
        Ui.Text(g, Text, f, c, new Rectangle(x + icon + gap, 0, Width - x - icon - gap, Height), Ui.Left);
    }
}

// Volume slider: drag, click, mouse wheel or arrow keys.
class Slider : Soft
{
    int value = 100; readonly Color color;
    public event Action<int> Picked;
    public Slider(Color c) : base(AccessibleRole.Slider) { color = c; Back = Ui.Card; }
    public int Value { get { return value; } set { if (this.value != value) { this.value = value; Invalidate(); } } }
    protected override string Spoken { get { return value.ToString(); } }
    int Knob { get { return Ui.S(15); } }
    int Edge { get { return Ui.S(3); } }
    void Pick(int v) { v = Math.Max(0, Math.Min(100, v)); if (v == value) return; Value = v; if (Picked != null) Picked(v); }
    void FromMouse(int x) { Pick((int)Math.Round((x - Edge - Knob / 2.0) * 100 / Math.Max(1, Width - Knob - 2 * Edge))); }
    protected override void Press() { }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) FromMouse(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (Down) FromMouse(e.X); base.OnMouseMove(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Pick(value + Math.Sign(e.Delta) * 5); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Pick(value - 5); else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Pick(value + 5);
        base.OnKeyDown(e);
    }
    protected override void Draw(Graphics g)
    {
        float t = Ui.S(8), y = (Height - t) / 2f, x = Edge + (Width - Knob - 2 * Edge) * value / 100f;
        Ui.Fill(g, Ui.Border, new RectangleF(Edge, y, Width - 2 * Edge - 1, t), t / 2);
        Ui.Fill(g, color, new RectangleF(Edge, y, x - Edge + Knob / 2f, t), t / 2);
        using (var b = new SolidBrush(color)) g.FillEllipse(b, x, (Height - Knob) / 2f, Knob - 1, Knob - 1);
    }
}

// Drop-down list.
class Picker : Soft
{
    readonly string[] items; int index = -1;
    public event Action<int> Picked;
    public Picker(string[] items) : base(AccessibleRole.ComboBox) { this.items = items; Back = Ui.Card; Radius = 9; }
    public int Index { get { return index; } set { if (index != value) { index = value; Text = value < 0 ? "Custom" : items[value]; } } }
    protected override string Spoken { get { return Text; } }
    protected override void Press()
    {
        var m = new ContextMenuStrip { Renderer = new DarkMenu(), Font = Ui.F(13, false), ShowImageMargin = false, ShowCheckMargin = true, BackColor = Ui.Card, ForeColor = Ui.Fg };
        for (int i = 0; i < items.Length; i++)
        {
            int n = i;
            var it = new ToolStripMenuItem(items[i], null, delegate { if (n != index) { Index = n; if (Picked != null) Picked(n); } }) { Checked = i == index, ForeColor = Ui.Fg };
            m.Items.Add(it);
        }
        m.Closed += delegate { BeginInvoke((Action)m.Dispose); };
        m.Show(this, new Point(0, Height + Ui.S(4)));
    }
    protected override void Draw(Graphics g)
    {
        Ui.Fill(g, Over ? Ui.Hover : Ui.Bg, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(Radius));
        Ui.Outline(g, Ui.Border, ClientRectangle, Ui.S(Radius), Math.Max(1, Ui.K));
        Ui.Text(g, Text, Ui.F(12.5f, false), Ui.Fg, new Rectangle(Ui.S(12), 0, Width - Ui.S(34), Height), Ui.Left);
        Ui.Icon(g, "down", Width - Ui.S(15), Height / 2f, Ui.S(12), Ui.Fg);
    }
}

class DarkMenu : ToolStripProfessionalRenderer
{
    public DarkMenu() : base(new Colors()) { RoundedEdges = false; }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    { using (var b = new SolidBrush(Ui.Accent)) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; int d = Ui.S(6); e.Graphics.FillEllipse(b, e.ImageRectangle.X + (e.ImageRectangle.Width - d) / 2, (e.Item.Height - d) / 2, d, d); } }
    class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Ui.Card; } }
        public override Color ImageMarginGradientBegin { get { return Ui.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Ui.Card; } }
        public override Color ImageMarginGradientEnd { get { return Ui.Card; } }
        public override Color MenuBorder { get { return Ui.Border; } }
        public override Color MenuItemBorder { get { return Ui.Hover; } }
        public override Color MenuItemSelected { get { return Ui.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Ui.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Ui.Hover; } }
        public override Color SeparatorDark { get { return Ui.Line; } }
        public override Color SeparatorLight { get { return Ui.Line; } }
    }
}

// Area with rounded cards and divider lines behind its controls.
class Canvas : Panel
{
    public readonly List<Rectangle> Cards = new List<Rectangle>(), Lines = new List<Rectangle>();
    public Canvas() { DoubleBuffered = true; BackColor = Ui.Bg; }
    protected override void OnPaint(PaintEventArgs e) { Paint_(e.Graphics, Cards, Lines); }
    public static void Paint_(Graphics g, List<Rectangle> cards, List<Rectangle> lines)
    {
        foreach (Rectangle r in cards) Ui.Fill(g, Ui.Card, r, Ui.S(14));
        g.SmoothingMode = SmoothingMode.None;
        using (var b = new SolidBrush(Ui.Line)) foreach (Rectangle r in lines) g.FillRectangle(b, r);
    }
}

// Borderless window with its own title bar.
class DarkForm : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    protected readonly List<Rectangle> Cards = new List<Rectangle>(), Lines = new List<Rectangle>();

    public DarkForm(string title, int w, int h, bool minimize)
    {
        AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; DoubleBuffered = true;
        Text = title; BackColor = Ui.Bg; ForeColor = Ui.Fg; Font = Ui.F(13, false);
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(Ui.S(w), Ui.S(h));
        MaximizeBox = false; MinimizeBox = minimize;
        if (minimize) TitleButton("minimize", "Minimize", w - 82).Click += delegate { WindowState = FormWindowState.Minimized; };
        TitleButton("close", "Close", w - 40).Click += delegate { Close(); };
    }

    SoftButton TitleButton(string glyph, string name, int x)
    {
        var b = new SoftButton { Glyph = glyph, GlyphSize = 13, Fill = Ui.Bg, Ink = Ui.Dim, Bounds = Ui.R(x, 5, 34, 32), AccessibleName = name, TabStop = false };
        Controls.Add(b); return b;
    }

    protected override CreateParams CreateParams
    { get { CreateParams p = base.CreateParams; p.Style |= 0x20000 | 0x80000; p.ClassStyle |= 0x20000; return p; } } // taskbar minimize, system menu, shadow

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int v = 1; try { DwmSetWindowAttribute(Handle, 20, ref v, 4); v = 2; DwmSetWindowAttribute(Handle, 33, ref v, 4); } catch { } // dark, rounded corners
    }

    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Canvas.Paint_(e.Graphics, Cards, Lines); }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1) // drag the window by its top edge
        {
            int y = (short)((long)m.LParam >> 16);
            if (PointToClient(new Point(0, y)).Y < Ui.S(42)) m.Result = (IntPtr)2;
        }
    }

    protected static SoftText Say(Control on, string t, float x, float y, float w, float h, Font f, Color c, Color back, TextFormatFlags align)
    { var l = new SoftText(t, Ui.R(x, y, w, h), f, c, back, align); on.Controls.Add(l); return l; }
    protected static void Put(Control l, string t) { if (l.Text != t) l.Text = t; }
    protected static void Tint(Control l, Color c) { if (l.ForeColor != c) { l.ForeColor = c; l.Invalidate(); } }
}
