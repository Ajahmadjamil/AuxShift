using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ControlWindow : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    static readonly Color Bg = Color.FromArgb(24, 26, 30), Card = Color.FromArgb(38, 41, 47),
        Fg = Color.FromArgb(240, 242, 245), Dim = Color.FromArgb(165, 171, 181),
        Accent = Color.FromArgb(22, 128, 82), Live = Color.FromArgb(62, 207, 142);

    readonly Button[] modes = new Button[3];
    readonly Label dot, status, hint, wifiNote;
    readonly CheckBox wifi, startup;
    readonly ComboBox delay;
    readonly Button restart;
    static readonly int[] Delays = { 40, 60, 120 };
    readonly float k;
    bool updating, canSetup;

    public event Action<Mode> ModePicked;
    public event Action<bool> WifiPicked, StartupPicked;
    public event Action<int> DelayPicked;
    public event Action RestartPicked;
    public bool AllowClose;

    public ControlWindow()
    {
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
        AutoScaleMode = AutoScaleMode.None;
        Text = "AuxShift";
        BackColor = Bg; ForeColor = Fg;
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(S(420), S(360));

        dot = Text_("\u25CF", 20, 16, 22, 26, Dim, 11f);
        status = Text_("", 42, 16, 358, 26, Fg, 11f);
        string[] names = { "Laptop", "Phone", "Both" };
        for (int i = 0; i < 3; i++)
        {
            Mode m = (Mode)i;
            var b = new Button {
                Text = names[i], Bounds = R(20 + i * 130, 56, 120, 76), FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 13f), ForeColor = Fg, BackColor = Card, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += delegate { if (ModePicked != null) ModePicked(m); };
            Controls.Add(b); modes[i] = b;
        }
        hint = Text_("", 20, 142, 380, 24, Dim, 9f);
        wifi = Check("Wireless (Wi-Fi)", 180); wifi.Width = S(190); // leaves room for the delay list
        wifi.CheckedChanged += delegate { if (!updating && WifiPicked != null) WifiPicked(wifi.Checked); };
        wifiNote = Text_("", 39, 206, 370, 22, Dim, 9f);
        delay = new ComboBox { Bounds = R(230, 180, 170, 28), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                               BackColor = Card, ForeColor = Fg, Font = new Font("Segoe UI", 9f), AccessibleName = "Wireless delay" };
        delay.Items.AddRange(new object[] { "Low delay", "Balanced", "Smoothest" });
        delay.SelectedIndexChanged += delegate { if (!updating && DelayPicked != null) DelayPicked(Delays[delay.SelectedIndex]); };
        Controls.Add(delay);
        restart = new Button { Bounds = R(39, 232, 361, 32), FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Fg,
                               Font = new Font("Segoe UI", 9f), TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand };
        restart.FlatAppearance.BorderSize = 0;
        restart.Click += delegate { if (canSetup && RestartPicked != null) RestartPicked(); };
        Controls.Add(restart);
        startup = Check("Start with Windows", 280);
        startup.CheckedChanged += delegate { if (!updating && StartupPicked != null) StartupPicked(startup.Checked); };
        Text_("Ctrl+Shift+  L laptop    P phone    B both", 20, 322, 380, 24, Dim, 9f);
    }

    int S(int v) { return (int)Math.Round(v * k); }
    Rectangle R(int x, int y, int w, int h) { return new Rectangle(S(x), S(y), S(w), S(h)); }

    Label Text_(string t, int x, int y, int w, int h, Color c, float size)
    {
        var l = new Label { Text = t, Bounds = R(x, y, w, h), ForeColor = c, Font = new Font("Segoe UI", size),
                            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        Controls.Add(l); return l;
    }

    CheckBox Check(string t, int y)
    {
        var c = new CheckBox { Text = t, Bounds = R(22, y, 370, 26), Cursor = Cursors.Hand };
        Controls.Add(c); return c;
    }

    public void Show(Mode mode, bool connected, string statusText, bool wifiOn, string note, bool startsWithWindows,
                     int delayMs, bool restartReady, string restartNote)
    {
        updating = true;
        Set(status, statusText);
        dot.ForeColor = connected ? Live : Dim;
        for (int i = 0; i < 3; i++)
        {
            bool on = (int)mode == i;
            Color c = on ? Accent : Card;
            if (modes[i].BackColor != c)
            {
                modes[i].BackColor = c;
                modes[i].FlatAppearance.MouseOverBackColor = on ? Accent : Color.FromArgb(52, 56, 64);
            }
            modes[i].AccessibleName = modes[i].Text + (on ? ", selected" : "");
        }
        Set(hint, !connected && mode != Mode.Laptop ? "Laptop audio stays on until the phone connects."
            : mode == Mode.Laptop ? "Laptop is playing. Phone is muted."
            : mode == Mode.Phone ? "Phone is playing. Laptop apps are muted." : "Laptop and phone are both playing.");
        if (wifi.Checked != wifiOn) wifi.Checked = wifiOn;
        Set(wifiNote, wifiOn ? (note != "" ? note : "On") : "Listen without the cable. Both devices must be on the same Wi-Fi.");
        int d = Array.IndexOf(Delays, delayMs);
        if (delay.SelectedIndex != d && !delay.DroppedDown) delay.SelectedIndex = d;
        delay.Visible = restart.Visible = wifiOn;
        string rt = restartReady ? "\u2713  Reconnects after a phone restart" : restartNote != "" ? restartNote
                  : connected ? "Set up reconnecting after a phone restart" : "Connect the phone to set up restart reconnecting";
        if (restart.Text != rt) restart.Text = rt;
        bool can = connected && !restartReady;
        canSetup = can;
        Color rc = can ? Fg : Dim; // stays enabled: Windows draws disabled text unreadably on dark
        if (restart.ForeColor != rc) restart.ForeColor = rc;
        if (startup.Checked != startsWithWindows) startup.Checked = startsWithWindows;
        updating = false;
    }

    static void Set(Label l, string t) { if (l.Text != t) l.Text = t; }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { } // dark title bar
    }

    // The X button only hides the window; the switcher keeps running near the clock.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason != CloseReason.WindowsShutDown) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }
}
