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
    static readonly Keys[] HotKeys = { Keys.L, Keys.P, Keys.B }; // Ctrl+Shift+..., same order as Mode
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "AuxShift";
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string LogFile = Path.Combine(Root, "log.txt");
    static readonly object logLock = new object();

    readonly Mixer mixer = new Mixer(Path.Combine(Root, "muted-apps.txt"));
    readonly Phone phone = new Phone(Root, Log);
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ControlWindow window = new ControlWindow();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    Mode mode = Mode.Laptop;
    bool shownConnected;

    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "AuxShiftOpenWindow"))
        using (new Mutex(true, "AuxShiftSwitcher", out first))
        {
            if (!first) { open.Set(); return; } // already running: just bring up its window
            File.WriteAllText(LogFile, "");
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
        menu.Items.Add("Laptop audio", null, delegate { SetMode(Mode.Laptop); });
        menu.Items.Add("Phone audio", null, delegate { SetMode(Mode.Phone); });
        menu.Items.Add("Both", null, delegate { SetMode(Mode.Both); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { Quit(); });
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenWindow(); };
        tray.Visible = true;

        window.ModePicked += SetMode;
        window.WifiPicked += delegate(bool on) { Log("wifi " + on); phone.SetWifi(on); Sync(); };
        window.DelayPicked += delegate(int ms) { Log("wifi delay " + ms); phone.Delay = ms; };
        window.RestartPicked += delegate { Log("restart setup"); phone.SetupRestart(); Sync(); };
        window.StartupPicked += delegate(bool on) { SetStartup(on); Sync(); };

        IntPtr h = Handle; // creates the hidden window that receives hotkeys
        string taken = "";
        for (int i = 0; i < HotKeys.Length; i++)
            if (!RegisterHotKey(h, i, 0x4006, (uint)HotKeys[i])) taken += " Ctrl+Shift+" + HotKeys[i]; // no auto-repeat
        Log("hotkeys " + (taken == "" ? "ok" : "taken:" + taken));
        if (taken != "") Tip("Already used by another program:" + taken + ". Use the window instead.");

        Sync();
        timer.Interval = 400;
        timer.Tick += delegate { Sync(); };
        timer.Start();
        SystemEvents.SessionEnding += delegate { Restore(); };
        phone.Start();
    }

    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) SetMode((Mode)(int)m.WParam);
        base.WndProc(ref m);
    }

    void OpenWindow()
    {
        Sync();
        window.Show();
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    void SetMode(Mode m)
    {
        mode = m;
        Log("mode " + m + " connected=" + (phone.Pid != 0));
        Sync();
        if (window.Visible) return; // the window already shows it
        if (phone.Pid == 0 && m != Mode.Laptop) Tip("Phone not connected yet; laptop audio stays on.");
        else Tip(m == Mode.Both ? "Laptop + phone audio" : m + " audio");
    }

    void Sync()
    {
        int pid = phone.Pid;
        bool conn = pid != 0;
        try { mixer.Apply(mode, pid); } catch (Exception e) { Log("mixer: " + e.Message); }
        string key = mode + (conn ? "+" : "-");
        if ((string)tray.Tag != key)
        {
            tray.Tag = key;
            Icon old = tray.Icon;
            tray.Icon = MakeIcon(mode.ToString().Substring(0, 1), conn ? Color.SeaGreen : Color.DimGray);
            window.Icon = tray.Icon;
            if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
            tray.Text = "AuxShift: " + mode + (conn ? " (phone connected)" : " (phone not connected)");
        }
        if (conn != shownConnected)
        {
            shownConnected = conn;
            if (!window.Visible) Tip(conn ? phone.Status + ". Ctrl+Shift+P for phone, L for laptop." : "Phone disconnected. Laptop audio is on.");
        }
        window.Show(mode, conn, phone.Status, phone.WifiEnabled, phone.WifiNote, StartsWithWindows(),
                    phone.Delay, phone.RestartReady, phone.RestartNote);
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
        using (var br = new SolidBrush(c))
        using (var f = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            g.FillEllipse(br, 0, 0, 31, 31);
            g.DrawString(t, f, Brushes.White, new RectangleF(0, 0, 32, 32), sf);
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    void Restore() { try { mixer.Apply(Mode.Both, phone.Pid); } catch { } }

    void Quit()
    {
        timer.Stop();
        Restore();
        phone.Stop();
        for (int i = 0; i < HotKeys.Length; i++) UnregisterHotKey(Handle, i);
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
