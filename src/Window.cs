using System;
using System.Drawing;
using System.Windows.Forms;

// Everything the window displays.
class View
{
    public Mode Mode; public bool Connected, Playing, Wifi, RestartReady, MicLive, CableInstalled;
    public MicSource Mic = MicSource.Laptop;
    public string Status = "", WifiNote = "", RestartNote = "", MicNote = "";
    public string[] Shortcuts = { "", "", "" };
    public int Delay, MicLevel, PhoneLevel, LaptopLevel;
}

class ControlWindow : DarkForm
{
    static readonly int[] Delays = { 40, 60, 120 };
    readonly ModeButton[] modes = new ModeButton[3];
    readonly SoftText status, hint, phoneValue, laptopValue, micNote, wifiNote;
    readonly Slider phoneLevel, laptopLevel;
    readonly SoftButton play, getDriver, restart;
    readonly ChoiceButton[] mics = new ChoiceButton[3];
    readonly Toggle wifi;
    readonly Picker delay;
    string letter = "L"; bool connected; int level = -1;

    public event Action<Mode> ModePicked;
    public event Action<bool> WifiPicked;
    public event Action<MicSource> MicPicked;
    public event Action<int> DelayPicked, PhoneLevelPicked, LaptopLevelPicked;
    public event Action<string> KeyPicked;
    public event Action RestartPicked, SettingsPicked;
    public bool AllowClose;

    public ControlWindow() : base("AuxShift", 420, 612, true)
    {
        var tips = new ToolTip();
        status = Say(this, "", 34, 51, 316, 24, Ui.F(15, true), Ui.Fg, Ui.Bg, Ui.Left);
        hint = Say(this, "", 34, 72, 316, 18, Ui.F(12, false), Ui.Dim, Ui.Bg, Ui.Left);
        var gear = new SoftButton { Glyph = "sliders", GlyphSize = 20, Ink = Ui.Dim, Bounds = Ui.R(360, 48, 44, 44), Text = "Settings", AccessibleName = "Settings" };
        gear.Click += delegate { if (SettingsPicked != null) SettingsPicked(); };
        Controls.Add(gear); tips.SetToolTip(gear, "Settings");

        Cards.Add(Ui.R(16, 106, 388, 92));
        string[,] m3 = { { "Laptop", "laptop" }, { "Phone", "phone" }, { "Both", "both" } };
        for (int i = 0; i < 3; i++)
        {
            Mode m = (Mode)i;
            modes[i] = new ModeButton(m3[i, 0], m3[i, 1]) { Bounds = Ui.R(20 + i * 128, 110, 124, 84) };
            modes[i].Click += delegate { if (ModePicked != null) ModePicked(m); };
            Controls.Add(modes[i]);
        }

        Cards.Add(Ui.R(16, 212, 388, 96));
        phoneLevel = Volume("Phone", 226, Ui.Accent, out phoneValue);
        phoneLevel.Picked += delegate(int v) { if (PhoneLevelPicked != null) PhoneLevelPicked(v); };
        laptopLevel = Volume("Laptop", 266, Ui.Gray, out laptopValue);
        laptopLevel.Picked += delegate(int v) { if (LaptopLevelPicked != null) LaptopLevelPicked(v); };

        Media("previous", "Previous track on the phone", 132, 24, tips);
        play = Media("play-pause", "Play or pause on the phone", 210, 30, tips);
        play.Glyph = "play"; play.Fill = Ui.Fg; play.Ink = Ui.Bg; play.HoverFill = Color.FromArgb(214, 218, 230);
        Media("next", "Next track on the phone", 288, 24, tips);

        Cards.Add(Ui.R(16, 396, 388, 198)); Lines.Add(new Rectangle(Ui.S(30), Ui.S(512), Ui.S(360), Math.Max(1, (int)Ui.K)));
        Say(this, "Microphone", 30, 408, 200, 22, Ui.F(14, true), Ui.Fg, Ui.Card, Ui.Left);
        micNote = Say(this, "", 30, 428, 360, 18, Ui.F(12, false), Ui.Dim, Ui.Card, Ui.Left);
        getDriver = new SoftButton { Text = "Get phone driver", Font = Ui.F(12.5f, false), Outlined = true, Back = Ui.Card, Bounds = Ui.R(272, 409, 118, 36), AccessibleName = "Get the VB-CABLE driver for the phone microphone" };
        getDriver.Click += delegate { if (MicPicked != null) MicPicked(MicSource.Phone); };
        Controls.Add(getDriver); getDriver.BringToFront(); tips.SetToolTip(getDriver, "The phone microphone needs the free VB-CABLE driver");
        string[,] mc = { { "Phone", "phone" }, { "Laptop", "laptop" }, { "Headset", "headset" } };
        for (int i = 0; i < 3; i++)
        {
            MicSource m = (MicSource)i;
            mics[i] = new ChoiceButton(mc[i, 0], mc[i, 1]) { Back = Ui.Bg, Bounds = Ui.R(33 + i * 119, 459, 116, 36), AccessibleName = mc[i, 0] + " microphone" };
            mics[i].Click += delegate { if (MicPicked != null) MicPicked(m); };
            Controls.Add(mics[i]);
        }

        Say(this, "Wireless (Wi-Fi)", 30, 529, 205, 22, Ui.F(14, true), Ui.Fg, Ui.Card, Ui.Left);
        delay = new Picker(new[] { "Low delay", "Balanced", "Smoothest" }) { Bounds = Ui.R(238, 523, 96, 34), AccessibleName = "Wireless delay" };
        delay.Picked += delegate(int i) { if (DelayPicked != null) DelayPicked(Delays[i]); };
        Controls.Add(delay); tips.SetToolTip(delay, "Lower delay may cause short dropouts on weak Wi-Fi");
        wifi = new Toggle { Back = Ui.Card, Bounds = Ui.R(346, 528, 44, 24), Text = "Wireless (Wi-Fi)", AccessibleName = "Wireless (Wi-Fi)" };
        wifi.Picked += delegate(bool on) { if (WifiPicked != null) WifiPicked(on); };
        Controls.Add(wifi);
        wifiNote = Say(this, "", 30, 563, 360, 20, Ui.F(12, false), Ui.Dim, Ui.Card, Ui.Left);
        restart = new SoftButton { Text = "Set up phone restart", Font = Ui.F(12, false), Ink = Ui.Accent, Fill = Ui.Card, Back = Ui.Card, Bounds = Ui.R(262, 560, 132, 26),
                                   AccessibleName = "Set up reconnecting after a phone restart", Visible = false };
        restart.Click += delegate { if (RestartPicked != null) RestartPicked(); };
        Controls.Add(restart); restart.BringToFront();
        tips.SetToolTip(restart, "Reconnect without the cable after the phone restarts");
    }

    Slider Volume(string name, int y, Color c, out SoftText value)
    {
        Say(this, name, 30, y, 60, 30, Ui.F(14, false), Ui.Fg, Ui.Card, Ui.Left);
        var s = new Slider(c) { Bounds = Ui.R(94, y, 251, 30), Text = name + " volume", AccessibleName = name + " volume" };
        Controls.Add(s);
        value = Say(this, "100", 350, y, 40, 30, Ui.F(13.5f, false), Ui.Dim, Ui.Card, Ui.Right);
        return s;
    }

    SoftButton Media(string key, string name, int cx, int r, ToolTip tips)
    {
        var b = new SoftButton { Glyph = key, GlyphSize = 18, Circle = true, Bounds = Ui.R(cx - r, 352 - r, r * 2, r * 2), Text = name, AccessibleName = name };
        b.Click += delegate { if (KeyPicked != null) KeyPicked(key); };
        Controls.Add(b); tips.SetToolTip(b, name); return b;
    }

    public void Show(View v)
    {
        string l = v.Mode.ToString().Substring(0, 1);
        if (l != letter || v.Connected != connected) { letter = l; connected = v.Connected; Invalidate(Ui.R(0, 0, 200, 100)); }
        Put(status, v.Status);
        Put(hint, !v.Connected && v.Mode != Mode.Laptop ? "Laptop audio stays on until the phone connects."
            : v.Mode == Mode.Laptop ? "Laptop is playing. Phone is muted."
            : v.Mode == Mode.Phone ? "Phone is playing. Laptop apps are muted." : "Laptop and phone are both playing.");
        for (int i = 0; i < 3; i++) modes[i].Set((int)v.Mode == i, v.Shortcuts[i]);
        phoneLevel.Value = v.PhoneLevel; Put(phoneValue, v.PhoneLevel.ToString());
        laptopLevel.Value = v.LaptopLevel; Put(laptopValue, v.LaptopLevel.ToString());
        play.SetGlyph(v.Playing ? "pause" : "play");

        getDriver.Visible = !v.CableInstalled;
        for (int i = 0; i < 3; i++) mics[i].On = (int)v.Mic == i;
        Put(micNote, v.MicNote);
        int mw = Ui.S(getDriver.Visible ? 236 : v.MicLive ? 262 : 360);
        if (micNote.Width != mw) micNote.Width = mw;
        int now = v.MicLive ? Math.Min(100, v.MicLevel) : -1;
        if (now != level) { level = now; Invalidate(Meter); }

        wifi.On = v.Wifi; delay.Visible = v.Wifi; delay.Index = Array.IndexOf(Delays, v.Delay);
        bool canSetup = v.Wifi && v.Connected && !v.RestartReady;
        string note = v.WifiNote != "" ? v.WifiNote : "On.";
        if (!v.Wifi) note = "Listen without the cable, on the same Wi-Fi.";
        else if (!v.Connected && !v.RestartReady && v.WifiNote == "") note = "On. Connect the phone to set up restart reconnecting.";
        else if (canSetup && v.RestartNote != "") note = v.RestartNote;
        else if (v.Connected && v.RestartReady && v.WifiNote == "") note = "On. Reconnects after a phone restart.";
        Put(wifiNote, note);
        restart.Visible = canSetup && !v.RestartNote.StartsWith("Unlock"); // hidden while waiting for the phone
        bool retry = v.RestartNote != "";
        Put(restart, retry ? "Try again" : "Set up phone restart");
        Rectangle rb = retry ? Ui.R(320, 560, 74, 26) : Ui.R(262, 560, 132, 26);
        if (restart.Bounds != rb) restart.Bounds = rb;
        int w = !restart.Visible ? Ui.S(360) : retry ? Ui.S(288) : Ui.S(230);
        if (wifiNote.Width != w) wifiNote.Width = w;
    }

    static Rectangle Meter { get { return Ui.R(306, 426, 84, 5); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        Ui.Badge(g, letter, Ui.R(16, 10, 20, 20), connected ? Ui.Accent : Ui.Gray);
        Ui.Text(g, "AuxShift", Ui.F(13, true), Ui.Fg, Ui.R(46, 8, 160, 24), Ui.Left);
        using (var b = new SolidBrush(connected ? Ui.Accent : Ui.Gray)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.FillEllipse(b, Ui.R(16, 66, 8, 8)); }
        Ui.Fill(g, Ui.Bg, Ui.R(30, 456, 360, 42), Ui.S(11)); // behind the microphone choice
        if (level >= 0)
        {
            Rectangle m = Meter;
            Ui.Fill(g, Ui.Border, m, m.Height / 2f);
            if (level > 3) Ui.Fill(g, Ui.Accent, new RectangleF(m.X, m.Y, m.Width * level / 100f, m.Height), m.Height / 2f);
        }
    }

    // Closing only hides the window; the switcher keeps running near the clock.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason != CloseReason.WindowsShutDown) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }
}
