using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Hidden form that owns the hotkeys, tray icon and control window.
class AuxShift : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "AuxShift";
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string LogFile = Path.Combine(Root, "log.txt");
    static readonly object logLock = new object();

    readonly Settings settings = new Settings(Root);
    readonly Mixer mixer = new Mixer(Root);
    readonly Phone phone = new Phone(Root, Log);
    readonly Mic mic;
    readonly WebRemote remote;
    volatile View view = new View();          // what the window and the phone remote show
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ControlWindow window = new ControlWindow();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly ToolStripMenuItem powerItem = new ToolStripMenuItem("Turn off");
    SettingsWindow settingsWindow;
    Mode mode = Mode.Laptop;
    bool active = true, shownConnected, micWanted, cable;
    MicSource otherMic = MicSource.Laptop;    // used while the phone is not the microphone
    string micTarget, micNote = "";
    int registered, tick;
    string taken = "";

    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "AuxShiftOpenWindow"))
        using (new Mutex(true, "AuxShiftSwitcher", out first))
        {
            if (!first) { open.Set(); return; } // already running: just bring up its window
            try { Unpack.Run(Root); File.WriteAllText(LogFile, ""); }
            catch (Exception e)
            {
                MessageBox.Show("AuxShift cannot save its files here:\n" + Root + "\n\nMove AuxShift.exe to a folder of its own, for example in Documents, and open it again.\n\n" + e.Message,
                    "AuxShift", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log("error: " + e.Exception); };
            var f = new AuxShift();
            ThreadPool.RegisterWaitForSingleObject(open, delegate { f.BeginInvoke((Action)f.OpenWindow); }, null, -1, false);
            if (Array.IndexOf(args, "--tray") < 0) f.OpenWindow();
            Application.Run();
            GC.KeepAlive(f);
        }
    }

    AuxShift()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, delegate { OpenWindow(); });
        menu.Items.Add(new ToolStripSeparator());
        powerItem.Click += delegate { SetOn(!active); };
        menu.Items.Add(powerItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Laptop audio", null, delegate { SetMode(Mode.Laptop); });
        menu.Items.Add("Phone audio", null, delegate { SetMode(Mode.Phone); });
        menu.Items.Add("Both", null, delegate { SetMode(Mode.Both); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open app on phone", null, delegate { OpenApp(); });
        menu.Items.Add("Settings", null, delegate { OpenSettings(); });
        menu.Items.Add("Exit", null, delegate { Quit(); });
        menu.Renderer = new DarkMenu(); menu.ShowImageMargin = false; menu.ForeColor = Ui.Fg;
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenWindow(); };
        tray.Visible = true;

        window.PowerPicked += SetOn;
        window.ModePicked += SetMode;
        window.WifiPicked += delegate(bool wifiOn) { if (!active) return; Log("wifi " + wifiOn); phone.SetWifi(wifiOn); Sync(); };
        window.DelayPicked += delegate(int ms) { if (!active) return; Log("wifi delay " + ms); phone.Delay = ms; };
        window.RestartPicked += delegate { if (!active) return; Log("restart setup"); phone.SetupRestart(); Sync(); };
        window.MicPicked += PickMic;
        window.KeyPicked += delegate(string key) { if (active) phone.Remote.Key(key); };
        window.PhoneLevelPicked += delegate(int v) { if (!active) return; settings["level.phone"] = v.ToString(); Sync(); };
        window.LaptopLevelPicked += delegate(int v) { if (!active) return; settings["level.laptop"] = v.ToString(); Sync(); };
        window.SettingsPicked += OpenSettings;
        mic = new Mic(Root, phone.Adb, Log);
        remote = new WebRemote(phone.Adb, Log, delegate { return view; }, delegate(string action, string value) { return (bool)Invoke((Func<bool>)delegate { return FromPhone(action, value); }); });
        RestoreMicrophone(); // in case the app was closed abruptly last time
        Audio.Device first = Audio.Microphone(Audio.Devices(true), true, Audio.DefaultMicrophone());
        if (settings["mic.source"] == "Headset" || settings["mic.source"] == "" && first != null && first.Id == Audio.DefaultMicrophone()) otherMic = MicSource.Headset;
        CheckMicrophones(false);
        Mode last;
        if (settings.Is("remember", true) && Enum.TryParse(settings["mode"], out last)) mode = last;
        active = settings.Is("on", true);
        phone.SetEnabled(active);
        if (!active) Idle();

        IntPtr h = Handle; // creates the hidden window that receives hotkeys
        RegisterHotKeys();
        if (taken != "") Tip("Shortcut already used by another program: " + taken + ". Change it in Settings.");

        Sync();
        timer.Interval = 200;
        timer.Tick += delegate { Sync(); };
        timer.Start();
        SystemEvents.SessionEnding += delegate { Restore(); };
        phone.Start();
    }

    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) Do(Settings.Shortcuts[(int)m.WParam][0]);
        base.WndProc(ref m);
    }

    void RegisterHotKeys()
    {
        UnregisterHotKeys();
        taken = "";
        for (int i = 0; i < Settings.Shortcuts.Length; i++)
        {
            Keys k = settings.Shortcut(Settings.Shortcuts[i][0]);
            if ((k & Keys.KeyCode) == Keys.None) continue;
            uint mod = 0x4000u | ((k & Keys.Alt) != 0 ? 1u : 0) | ((k & Keys.Control) != 0 ? 2u : 0) | ((k & Keys.Shift) != 0 ? 4u : 0); // no auto-repeat
            if (!RegisterHotKey(Handle, i, mod, (uint)(k & Keys.KeyCode))) taken += (taken == "" ? "" : ", ") + Settings.Show(k);
        }
        registered = Settings.Shortcuts.Length;
        Log("hotkeys " + (taken == "" ? "ok" : "taken: " + taken));
    }

    void UnregisterHotKeys() { for (int i = 0; i < registered; i++) UnregisterHotKey(Handle, i); registered = 0; }

    void Do(string action)
    {
        if (!active) return;
        if (action == "laptop") SetMode(Mode.Laptop);
        else if (action == "phone") SetMode(Mode.Phone);
        else if (action == "both") SetMode(Mode.Both);
        else if (action == "mic") SetMic(!micWanted);
        else phone.Remote.Key(action);
    }

    // A command from the app on the phone.
    bool FromPhone(string action, string value)
    {
        Mode m; MicSource s; int n;
        if (action == "on" && (value == "1" || value == "0")) SetOn(value == "1");
        else if (!active) return false;
        else if (action == "mode" && Enum.TryParse(value, out m) && Enum.IsDefined(typeof(Mode), m)) SetMode(m);
        else if (action == "mic" && Enum.TryParse(value, out s) && Enum.IsDefined(typeof(MicSource), s))
        {
            if (s == MicSource.Phone && Audio.Cable(false) == null) return false; // would open a question on the laptop
            PickMic(s);
        }
        else if ((action == "phone" || action == "laptop") && int.TryParse(value, out n) && n >= 0 && n <= 100) { settings["level." + action] = n.ToString(); Sync(); }
        else return false;
        return true;
    }

    void OpenApp()
    {
        if (remote.Ready) remote.Open(delegate { BeginInvoke((Action)delegate { Tip("Install the AuxShift app on the phone first"); }); });
        else Tip(settings.Is("remote", true) ? "Connect the phone first" : "Turn on the phone remote in Settings first");
    }

    void OpenSettings()
    {
        if (settingsWindow != null) { settingsWindow.Activate(); return; }
        settingsWindow = new SettingsWindow(settings, StartsWithWindows()) { Icon = tray.Icon, TakenShortcuts = delegate { return taken; } };
        settingsWindow.StartupPicked += SetStartup;
        settingsWindow.AppPicked += OpenApp;
        settingsWindow.Changed += delegate { Sync(); };
        settingsWindow.Recording += delegate(bool on) { if (on) UnregisterHotKeys(); else RegisterHotKeys(); };
        settingsWindow.FormClosed += delegate { settingsWindow = null; if (registered == 0) RegisterHotKeys(); };
        settingsWindow.Show();
    }

    void SetMic(bool on)
    {
        if (!active) return;
        cable = Audio.Cable(false) != null;
        if (on && !cable)
        {
            Sync();
            if (MessageBox.Show("To act as a microphone, the phone needs a virtual audio cable on this laptop.\n\n" +
                "VB-CABLE is a free (donationware) driver. Install it as administrator, restart Windows, then turn this on again.\n\nOpen its download page?",
                "AuxShift", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                System.Diagnostics.Process.Start("https://vb-audio.com/Cable/");
            return;
        }
        micWanted = on;
        Log("mic wanted " + on);
        Sync();
        if (!window.Visible) Tip(on ? (phone.Pid == 0 ? "Phone microphone turns on when the phone connects" : "Phone microphone on") : "Phone microphone off");
    }

    void CheckOutput()
    {
        try { string to = Audio.LeaveCable(); if (to != null) { Log("sound output moved from the virtual cable to " + to); Tip("Sound now plays on " + to); } }
        catch (Exception e) { Log("sound output: " + e.Message); }
    }

    void PickMic(MicSource m)
    {
        if (!active) return;
        if (m == MicSource.Phone) { SetMic(true); return; }
        otherMic = m;
        settings["mic.source"] = m.ToString();
        settings["mic.previous"] = ""; // the choice below replaces the microphone from before
        if (micWanted) { micWanted = false; mic.Stop(); }
        Log("microphone: " + m);
        CheckMicrophones(true);
        Sync();
    }

    // Finds the chosen laptop or headset microphone. Makes it Windows' default when just picked,
    // or when the headset connects or disconnects; otherwise leaves the user's Windows settings alone.
    void CheckMicrophones(bool picked)
    {
        try
        {
            System.Collections.Generic.List<Audio.Device> all = Audio.Devices(true);
            string now = Audio.DefaultMicrophone();
            Audio.Device laptop = Audio.Microphone(all, false, now), headset = Audio.Microphone(all, true, now);
            Audio.Device want = otherMic == MicSource.Headset && headset != null ? headset : laptop;
            string id = want == null ? "" : want.Id;
            if (!micWanted && want != null && id != now && (picked || micTarget != null && micTarget != id))
            {
                Audio.SetDefaultMicrophone(id); now = id;
                Log("default microphone: " + want.Name);
            }
            micTarget = id;
            Audio.Device used = all.Find(delegate(Audio.Device d) { return d.Id == now; });
            bool jack = Audio.JackInUse();
            micNote = want == null ? "No microphone found"
                : id != now && used != null ? "Windows is using " + used.Name
                : want == headset ? want.Name
                : otherMic == MicSource.Headset ? (jack ? "Headphone jack, if it has a mic" : "No headset found, using laptop")
                : jack && headset == null ? "A plugged-in headset may take over" : "Using the laptop's own mic";
        }
        catch (Exception e) { Log("microphones: " + e.Message); }
    }

    // While the phone is the microphone, apps that use Windows' default microphone get it automatically.
    void UseMicrophone()
    {
        if (!settings.Is("mic.default", true)) { RestoreMicrophone(); return; }
        if (settings["mic.previous"] != "") return;
        try
        {
            Audio.Device c = Audio.Cable(true);
            string now = Audio.DefaultMicrophone();
            if (c == null || now == null || now == c.Id) return;
            settings["mic.previous"] = now; // record first, then change
            Audio.SetDefaultMicrophone(c.Id);
            Log("default microphone: phone");
        }
        catch (Exception e) { Log("default microphone: " + e.Message); }
    }

    void RestoreMicrophone()
    {
        string old = settings["mic.previous"];
        if (old == "") return;
        try
        {
            Audio.Device c = Audio.Cable(true);
            if (c != null && Audio.DefaultMicrophone() == c.Id) // unless changed by hand
            {
                System.Collections.Generic.List<Audio.Device> all = Audio.Devices(true);
                if (!all.Exists(delegate(Audio.Device d) { return d.Id == old; })) // a headset that is gone by now
                { Audio.Device l = Audio.Microphone(all, false, null); if (l != null) old = l.Id; }
                Audio.SetDefaultMicrophone(old);
            }
            Log("default microphone: restored");
        }
        catch (Exception e) { Log("default microphone: " + e.Message); }
        settings["mic.previous"] = "";
    }

    void OpenWindow()
    {
        window.Show();
        Sync();
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    void SetMode(Mode m)
    {
        if (!active) return;
        mode = m;
        settings["mode"] = m.ToString();
        Log("mode " + m + " connected=" + (phone.Pid != 0));
        Sync();
        if (window.Visible) return; // the window already shows it
        if (phone.Pid == 0 && m != Mode.Laptop) Tip("Phone not connected yet; laptop audio stays on.");
        else Tip(m == Mode.Both ? "Laptop + phone audio" : m + " audio");
    }

    void SetOn(bool value)
    {
        if (active == value) { Sync(); return; }
        active = value;
        settings.Set("on", active);
        Log("auxshift " + (active ? "on" : "off"));
        if (!active) Idle();
        else phone.SetEnabled(true);
        Sync();
        if (!window.Visible) Tip(active ? "AuxShift on. Looking for your phone." : "AuxShift off. Sound is back to normal.");
    }

    // Stop streaming, the helper and the phone microphone, and put Windows sound back as it was.
    void Idle()
    {
        phone.Remote.Hold(false);
        micWanted = false;
        mic.Stop();
        phone.SetEnabled(false);
        Restore();
    }

    void Sync()
    {
        int pid = active ? phone.Pid : 0;
        bool conn = active && pid != 0;
        int pl = settings.Number("level.phone", 100, 0, 100), ll = settings.Number("level.laptop", 100, 0, 100);
        mixer.PhoneLevel = pl / 100f; mixer.LaptopLevel = ll / 100f;
        mixer.KeepAudible = new System.Collections.Generic.HashSet<string>(settings.KeepAudible, StringComparer.OrdinalIgnoreCase);
        phone.Remote.Hold(active && mode == Mode.Laptop && settings.Is("pause", true));
        if (tick++ % 25 == 0) { cable = Audio.Cable(false) != null; CheckOutput(); CheckMicrophones(false); }
        mic.Sync(active && micWanted, phone.Device);
        if (mic.Live) UseMicrophone(); else if (!micWanted) RestoreMicrophone();
        try { mixer.Apply(active ? mode : Mode.Both, pid); } catch (Exception e) { Log("mixer: " + e.Message); }
        string key = (active ? mode.ToString() : "Off") + (conn ? "+" : "-");
        if ((string)tray.Tag != key)
        {
            tray.Tag = key;
            Icon old = tray.Icon;
            tray.Icon = MakeIcon(active ? mode.ToString().Substring(0, 1) : "–", conn ? Ui.Accent : Ui.Gray);
            window.Icon = tray.Icon;
            if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
            tray.Text = !active ? "AuxShift: off" : "AuxShift: " + mode + (conn ? " (phone connected)" : " (phone not connected)");
        }
        powerItem.Text = active ? "Turn off" : "Turn on";
        if (conn != shownConnected)
        {
            shownConnected = conn;
            if (active && !window.Visible) Tip(conn ? phone.Status + ". " + Settings.Show(settings.Shortcut("phone")) + " for phone audio." : "Phone disconnected. Laptop audio is on.");
        }
        view = new View {
            On = active, Mode = mode, Connected = conn, Status = active ? phone.Status : "AuxShift is off", Wifi = phone.WifiEnabled, WifiNote = phone.WifiNote, Delay = phone.Delay,
            RestartReady = phone.RestartReady, RestartNote = phone.RestartNote, PhoneLevel = pl, LaptopLevel = ll,
            Mic = micWanted ? MicSource.Phone : otherMic, MicLive = mic.Live, MicLevel = mic.Level, CableInstalled = cable,
            MicNote = !active ? "Turn AuxShift on to use the microphone" : !micWanted ? micNote : mic.Live ? "On. In apps, choose \"CABLE Output\"" : mic.Status,
            Playing = conn && phone.Remote.Playing,
            Shortcuts = new[] { Settings.Show(settings.Shortcut("laptop")), Settings.Show(settings.Shortcut("phone")), Settings.Show(settings.Shortcut("both")) } };
        if (window.Visible) window.Show(view);
        remote.Sync(settings.Is("remote", true) ? phone.Device : "");
        remote.Tell();
    }

    static string RunCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

    static bool StartsWithWindows()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && string.Equals(k.GetValue(RunName) as string, RunCommand, StringComparison.OrdinalIgnoreCase);
    }

    static void SetStartup(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) k.SetValue(RunName, RunCommand); else k.DeleteValue(RunName, false);
        Log("start with Windows " + on);
    }

    static Icon MakeIcon(string t, Color c)
    {
        using (var bmp = new Bitmap(32, 32))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            Ui.Badge(g, t, new Rectangle(0, 0, 31, 31), c);
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    void Restore() { try { mixer.LaptopLevel = 1; mixer.Apply(Mode.Both, active ? phone.Pid : 0); RestoreMicrophone(); } catch { } }

    void Quit()
    {
        timer.Stop();
        mic.Stop();
        Restore();
        remote.Stop();
        phone.Stop();
        UnregisterHotKeys();
        tray.Visible = false;
        window.AllowClose = true;
        Log("exit");
        Application.Exit();
    }

    void Tip(string s) { tray.ShowBalloonTip(1500, "AuxShift", s, ToolTipIcon.None); }

    static void Log(string s)
    {
        lock (logLock) try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss ") + s + "\r\n"); } catch { }
    }
}
