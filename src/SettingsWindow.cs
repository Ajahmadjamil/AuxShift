using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Records a key combination.
class ShortcutBox : Soft
{
    public event Action<Keys> Typed;
    public ShortcutBox() : base(AccessibleRole.PushButton) { Back = Ui.Card; Radius = 8; }
    protected override void Press() { Focus(); }
    protected override bool IsInputKey(Keys k) { return (k & Keys.KeyCode) != Keys.Tab; }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        Keys c = k & Keys.KeyCode;
        if (c == Keys.Tab) return base.ProcessCmdKey(ref m, k);
        if (c != Keys.ControlKey && c != Keys.ShiftKey && c != Keys.Menu && c != Keys.LWin && c != Keys.RWin && Typed != null) Typed(k);
        return true;
    }
    protected override void Draw(Graphics g)
    {
        Ui.Fill(g, Over ? Ui.Hover : Ui.Bg, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(Radius));
        Ui.Outline(g, Focused ? Ui.Accent : Ui.Border, ClientRectangle, Ui.S(Radius), Math.Max(1, Ui.K));
        Ui.Text(g, Text, Ui.F(12.5f, false), Text == "None" ? Ui.Dim : Ui.Fg, ClientRectangle, Ui.Middle);
    }
}

class NavButton : Soft
{
    bool on;
    public NavButton() : base(AccessibleRole.PageTab) { }
    public bool On { get { return on; } set { on = value; Invalidate(); } }
    protected override AccessibleStates Extra { get { return on ? AccessibleStates.Selected : AccessibleStates.None; } }
    protected override void Draw(Graphics g)
    {
        if (on || Over) Ui.Fill(g, Ui.Card, new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(Radius));
        Ui.Text(g, Text, Ui.F(14, true), on ? Ui.Accent : Ui.Fg, new Rectangle(Ui.S(12), 0, Width - Ui.S(16), Height), Ui.Left);
    }
}

// Changes apply immediately; there is nothing to save.
class SettingsWindow : DarkForm
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);
    readonly Settings settings;
    readonly List<NavButton> tabs = new List<NavButton>();
    readonly List<Canvas> pages = new List<Canvas>();
    SoftText message;

    public event Action Changed;               // any setting
    public event Action<bool> StartupPicked;
    public event Action AppPicked;             // open the app on the phone
    public event Action<bool> Recording;       // true while a shortcut box has the focus
    public Func<string> TakenShortcuts;        // shortcuts Windows refused, or ""

    public SettingsWindow(Settings s, bool startsWithWindows) : base("AuxShift settings", 640, 520, false)
    {
        settings = s; ShowInTaskbar = false;
        General(AddPage("General"), startsWithWindows);
        Shortcuts(AddPage("Shortcuts"));
        Apps(AddPage("Audible apps"));
        Remote(AddPage("Phone remote"));
        Open(0);
    }

    Canvas AddPage(string name)
    {
        int n = pages.Count;
        var t = new NavButton { Text = name, AccessibleName = name, Bounds = Ui.R(8, 48 + n * 48, 160, 44) };
        t.Click += delegate { Open(n); };
        Controls.Add(t); tabs.Add(t);
        var p = new Canvas { Bounds = Ui.R(188, 44, 446, 470), Visible = false };
        Say(p, name, 0, 2, 430, 34, Ui.F(20, true), Ui.Fg, Ui.Bg, Ui.Left);
        Controls.Add(p); pages.Add(p);
        return p;
    }

    void Open(int n) { for (int i = 0; i < pages.Count; i++) { pages[i].Visible = i == n; tabs[i].On = i == n; } }

    static void Row(Canvas p, string text, int y, int h, int width, bool last)
    {
        Say(p, text, 14, y + 4, width, h - 8, Ui.F(13.5f, false), Ui.Fg, Ui.Card, Ui.Left);
        if (!last) p.Lines.Add(new Rectangle(Ui.S(14), Ui.S(y + h), Ui.S(404), Math.Max(1, (int)Ui.K)));
    }

    static Toggle Switch(Control p, string name, bool on, int x, int y)
    { var t = new Toggle { Back = Ui.Card, On = on, Text = name, AccessibleName = name, Bounds = Ui.R(x, y, 44, 24) }; p.Controls.Add(t); return t; }

    void General(Canvas p, bool startsWithWindows)
    {
        string[,] rows = { { "Start with Windows", "" }, { "Pause the phone when I switch to the laptop", "pause" },
                           { "Remember the last mode", "remember" }, { "Make the phone my main microphone while it is on", "mic.default" } };
        p.Cards.Add(Ui.R(0, 43, 432, 244));
        for (int i = 0; i < 4; i++)
        {
            string key = rows[i, 1]; int y = 44 + i * 61;
            Row(p, rows[i, 0], y, 60, 350, i == 3);
            Toggle t = Switch(p, rows[i, 0], key == "" ? startsWithWindows : settings.Is(key, true), 374, y + 18);
            if (key == "") t.Picked += delegate(bool on) { if (StartupPicked != null) StartupPicked(on); };
            else t.Picked += delegate(bool on) { settings.Set(key, on); Fire(); };
        }
    }

    void Remote(Canvas p)
    {
        p.Cards.Add(Ui.R(0, 43, 432, 122));
        Row(p, "Control AuxShift from the phone", 44, 60, 350, false);
        Switch(p, "Control AuxShift from the phone", settings.Is("remote", true), 374, 62).Picked += delegate(bool on) { settings.Set("remote", on); Fire(); };
        Row(p, "Open the AuxShift app on the phone", 105, 60, 240, true);
        var b = new SoftButton { Text = "Open on phone", Font = Ui.F(13, false), Outlined = true, Back = Ui.Card, Bounds = Ui.R(298, 117, 120, 36), AccessibleName = "Open on phone" };
        b.Click += delegate { if (AppPicked != null) AppPicked(); };
        p.Controls.Add(b);
        string[] help = { "The AuxShift app, its Quick Settings tile and its notification need this.",
                          "It works while the phone is connected to AuxShift." };
        for (int i = 0; i < help.Length; i++) Say(p, help[i], 0, 178 + i * 24, 440, 20, Ui.F(12, false), Ui.Dim, Ui.Bg, Ui.Left);
    }

    void Shortcuts(Canvas p)
    {
        int n = Settings.Shortcuts.Length;
        p.Cards.Add(Ui.R(0, 43, 432, n * 50 + 2));
        for (int i = 0; i < n; i++)
        {
            string action = Settings.Shortcuts[i][0], label = Settings.Shortcuts[i][1]; int y = 44 + i * 50;
            Row(p, label, y, 49, 236, i == n - 1);
            var b = new ShortcutBox { Text = Settings.Show(settings.Shortcut(action)), AccessibleName = label + " shortcut", Bounds = Ui.R(258, y + 9, 160, 32) };
            b.GotFocus += delegate { if (Recording != null) Recording(true); };
            b.LostFocus += delegate { if (Recording != null) Recording(false); Taken(); };
            b.Typed += delegate(Keys k)
            {
                Keys c = k & Keys.KeyCode;
                if (c == Keys.Back || c == Keys.Delete) k = Keys.None;
                else if ((k & (Keys.Control | Keys.Alt)) == 0) { Warn("Include Ctrl or Alt so normal typing keeps working."); return; }
                else foreach (string[] d in Settings.Shortcuts)
                    if (d[0] != action && settings.Shortcut(d[0]) == k) { Warn(Settings.Show(k) + " is already used for \"" + d[1] + "\"."); return; }
                Warn("");
                settings.SetShortcut(action, k);
                b.Text = Settings.Show(k);
                Fire();
            };
            p.Controls.Add(b);
        }
        message = Say(p, "", 0, 43 + n * 50 + 10, 432, 20, Ui.F(12, false), Ui.Dim, Ui.Bg, Ui.Left);
        Warn("");
    }

    void Warn(string t)
    {
        Put(message, t == "" ? "Click a box and press the keys. Backspace removes a shortcut." : t);
        Tint(message, t == "" ? Ui.Dim : Ui.Warn);
    }

    void Taken() { string t = TakenShortcuts == null ? "" : TakenShortcuts(); Warn(t == "" ? "" : "Used by another program: " + t); }

    void Apps(Canvas p)
    {
        Say(p, "These keep playing in Phone mode. Useful for calls.", 0, 36, 432, 20, Ui.F(12, false), Ui.Dim, Ui.Bg, Ui.Left);
        List<string> keep = settings.KeepAudible;
        var names = new SortedSet<string>(Mixer.Apps(), StringComparer.OrdinalIgnoreCase); names.UnionWith(keep);
        int shown = Math.Max(1, Math.Min(names.Count, 7)), h = shown * 50;
        p.Cards.Add(Ui.R(0, 66, 432, h + 12));
        var list = new Canvas { Bounds = Ui.R(4, 72, 424, h), BackColor = Ui.Card, AutoScroll = names.Count > shown };
        list.HandleCreated += delegate { try { SetWindowTheme(list.Handle, "DarkMode_Explorer", null); } catch { } };
        p.Controls.Add(list);
        if (names.Count == 0) Say(list, "Apps appear here once they have played sound.", 10, 5, 400, 40, Ui.F(13.5f, false), Ui.Dim, Ui.Card, Ui.Left);
        int y = 0;
        foreach (string a in names)
        {
            string app = a;
            Say(list, app, 10, y + 5, 330, 40, Ui.F(13.5f, false), Ui.Fg, Ui.Card, Ui.Left);
            Switch(list, app, keep.Contains(app), names.Count > shown ? 352 : 370, y + 13).Picked += delegate(bool on)
            {
                List<string> k = settings.KeepAudible; k.Remove(app); if (on) k.Add(app);
                settings.KeepAudible = k; Fire();
            };
            y += 50;
            if (y < names.Count * 50) list.Controls.Add(new Panel { BackColor = Ui.Line, Bounds = new Rectangle(Ui.S(10), Ui.S(y), Ui.S(names.Count > shown ? 386 : 404), Math.Max(1, (int)Ui.K)) });
        }
        if (names.Count > 0) Say(p, "Apps appear here once they have played sound.", 0, 66 + h + 20, 432, 20, Ui.F(12, false), Ui.Dim, Ui.Bg, Ui.Left);
    }

    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Ui.Text(e.Graphics, Text, Ui.F(13, true), Ui.Fg, Ui.R(16, 8, 300, 26), Ui.Left); }

    void Fire() { if (Changed != null) Changed(); }
}
