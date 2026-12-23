using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Finds the phone (USB first, then Wi-Fi) and keeps the scrcpy audio stream running.
// All adb work happens on one background thread.
public class Phone
{
    const string Port = "5555", NoWifi = "Connect the phone to Wi-Fi and keep it plugged in";
    readonly string scrcpy, adb, wifiFile;
    readonly Action<string> log;
    volatile Process child;
    readonly Remote remote;
    volatile bool closing, disableWifi, prepared;
    volatile string wifiAddress = "";       // ip:port once set up
    volatile string serial = "";            // so that another phone on the network is never picked
    volatile bool setupRestart;
    readonly string delayFile;
    volatile int delay = 60;                // Wi-Fi buffer in ms; below ~40 sound starts dropping out
    public volatile bool RestartReady;      // Android itself turns wireless debugging back on
    public volatile string RestartNote = "";
    public volatile bool WifiEnabled;
    public volatile bool OnWifi;            // current stream goes over Wi-Fi
    public volatile string Device = "";     // adb name of the phone while streaming, else ""
    public volatile int Pid;                // scrcpy process while streaming, else 0
    public volatile string Status = "Looking for your phone...";
    public volatile string WifiNote = "";
    public volatile bool Enabled = true;    // master switch: find the phone and stream, or stay idle

    public Remote Remote { get { return remote; } }

    public Phone(string root, Action<string> log)
    {
        this.log = log;
        remote = new Remote(root, Adb, log);
        scrcpy = Path.Combine(root, @"scrcpy\scrcpy.exe");
        wifiFile = Path.Combine(root, "wireless.txt");
        // Prefer the Android SDK's adb: two different adb versions keep killing each other's server.
        string sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                  @"Android\Sdk\platform-tools\adb.exe");
        adb = File.Exists(sdk) ? sdk : Path.Combine(root, @"scrcpy\adb.exe");
        if (File.Exists(wifiFile))
        {
            string[] l = File.ReadAllLines(wifiFile);
            WifiEnabled = true;
            if (l.Length > 0) wifiAddress = l[0].Trim();
            if (l.Length > 1) serial = l[1].Trim();
            RestartReady = l.Length > 2 && l[2] == "restart";
        }
        delayFile = Path.Combine(root, "wifi-delay.txt");
        int d;
        if (File.Exists(delayFile) && int.TryParse(File.ReadAllText(delayFile), out d) && d >= 15 && d <= 500) delay = d;
        // Clean up a stream left over from a crash.
        foreach (Process p in Process.GetProcessesByName("scrcpy"))
            try { if (string.Equals(p.MainModule.FileName, scrcpy, StringComparison.OrdinalIgnoreCase)) p.Kill(); } catch { }
    }

    public void Start() { new Thread(Loop) { IsBackground = true }.Start(); }
    public void Stop() { closing = true; remote.Close(); KillChild(); }

    // Off: stop the stream and helper, but keep looking so the phone app can turn AuxShift back on.
    public void SetEnabled(bool on)
    {
        if (on == Enabled) return;
        Enabled = on;
        if (!on) { remote.Close(); KillChild(); Status = "AuxShift is off"; }
        else Status = "Looking for your phone...";
    }

    public void SetWifi(bool on)
    {
        if (on == WifiEnabled) return;
        WifiEnabled = on;
        prepared = false;
        if (on) { disableWifi = false; Save(); WifiNote = "Setting up..."; }
        else { disableWifi = true; File.Delete(wifiFile); WifiNote = ""; }
        KillChild(); // the loop picks the change up and reconnects
    }

    void Save() { if (WifiEnabled) File.WriteAllLines(wifiFile, new[] { wifiAddress, serial, RestartReady ? "restart" : "" }); }

    public int Delay
    {
        get { return delay; }
        set
        {
            if (value == delay) return;
            delay = value;
            File.WriteAllText(delayFile, value.ToString());
            if (OnWifi && Pid != 0) KillChild(); // reconnects with the new value
        }
    }

    // Started by the button in the window; the phone then asks for permission itself.
    public void SetupRestart() { RestartNote = "Unlock the phone, tick Always allow, tap Allow"; setupRestart = true; }

    void KillChild() { try { Process p = child; if (p != null) p.Kill(); } catch { } }

    void Loop()
    {
        int tick = 0;
        while (!closing)
        {
            try { Step(tick++); }
            catch (Exception e) { log("phone: " + e.Message); }
            Pid = 0;
            if (Enabled) Device = "";
            for (int i = 0; i < 20 && !closing; i++) Thread.Sleep(100);
        }
    }

    void Step(int tick)
    {
        string usb = null, wifi = null; bool unauthorized = false;
        foreach (string line in Devices())
        {
            string[] f = line.Split('\t');
            if (f.Length < 2 || f[0].StartsWith("emulator-")) continue;
            bool isUsb = !f[0].Contains(":") && !f[0].Contains("._adb");
            if (f[1] == "unauthorized") unauthorized = true;
            if (f[1] != "device") continue;
            if (isUsb && usb == null) usb = f[0];
            if (wifiAddress != "" && f[0] == wifiAddress) wifi = f[0];
            if (serial != "" && f[0].StartsWith("adb-" + serial)) wifi = f[0];
        }

        if (disableWifi)
        {
            string any = usb ?? wifi;
            if (any != null && RestartReady) Adb("-s " + any + " shell settings put global adb_wifi_enabled 0");
            RestartReady = false; RestartNote = "";
            if (any != null) log("wifi off: " + Adb("-s " + any + " usb"));
            if (wifiAddress != "") Adb("disconnect " + wifiAddress);
            disableWifi = false; wifiAddress = "";
            Thread.Sleep(1500);
            return;
        }
        if (!Enabled)
        {
            Idle(usb, wifi, unauthorized, tick);
            return;
        }
        if (usb != null)
        {
            if (WifiEnabled && !prepared) PrepareWifi(usb);
            Stream(usb, false);
        }
        else if (WifiEnabled && wifi != null) { WifiNote = ""; Stream(wifi, true); }
        else
        {
            Status = unauthorized ? "Unlock the phone and tap Allow" : "Phone not connected";
            if (!WifiEnabled) return;
            prepared = false; // the phone may have restarted
            if (wifiAddress == "") { WifiNote = "Plug the phone in once to set this up"; return; }
            if (tick % 2 != 0) return;
            foreach (string address in Addresses())
                if (Adb("connect " + address).Contains("connected to"))
                {
                    log("connected to " + address);
                    if (wifiAddress != address) { wifiAddress = address; Save(); }
                    return;
                }
            WifiNote = RestartReady ? "Looking for the phone. Unlock it and check its Wi-Fi"
                                    : "Not found. Same Wi-Fi? If the phone restarted, plug it in once";
        }
    }

    // Keep the adb link so the phone app can turn AuxShift back on, without starting sound.
    void Idle(string usb, string wifi, bool unauthorized, int tick)
    {
        Pid = 0;
        Status = "AuxShift is off";
        if (usb != null) { Device = usb; return; }
        if (WifiEnabled && wifi != null) { Device = wifi; WifiNote = ""; return; }
        Device = "";
        if (!WifiEnabled || wifiAddress == "" || tick % 2 != 0) return;
        foreach (string address in Addresses())
            if (Adb("connect " + address).Contains("connected to"))
            {
                log("connected to " + address);
                if (wifiAddress != address) { wifiAddress = address; Save(); }
                return;
            }
        if (unauthorized) Status = "AuxShift is off";
    }

    // Where the phone may be: announced secure port first (it changes every time), then the fixed port.
    List<string> Addresses()
    {
        var secure = new List<string>(); var plain = new List<string>();
        if (serial != "")
            foreach (string line in Ask("host:mdns:services"))
            {
                string[] f = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 3 || !f[0].StartsWith("adb-" + serial)) continue;
                if (f[1].StartsWith("_adb-tls-connect")) secure.Add(f[2]);
                else if (f[1].StartsWith("_adb._tcp")) plain.Add(f[2]);
            }
        secure.AddRange(plain);
        if (!secure.Contains(wifiAddress)) secure.Add(wifiAddress);
        return secure;
    }

    // Turns on Android's own wireless debugging. With "Always allow on this network" ticked on the
    // phone, Android 17 switches it back on by itself whenever it joins that Wi-Fi.
    void TurnOnRestart(string device)
    {
        setupRestart = false;
        Adb("-s " + device + " shell settings put global adb_wifi_enabled 1");
        for (int i = 0; i < 30 && !closing && WifiEnabled; i++)
        {
            Thread.Sleep(2000);
            foreach (string a in Addresses())
            {
                if (a == wifiAddress || a.EndsWith(":" + Port)) continue;
                string r = Adb("connect " + a);
                log("secure connection: " + r);
                bool ok = r.Contains("connected to");
                RestartReady = ok;
                RestartNote = ok ? "" : "The phone refused this laptop. Pairing is needed";
                if (ok) { Adb("disconnect " + a); Save(); }
                return;
            }
        }
        RestartNote = "Not allowed on the phone";
    }

    // Lets adb listen on the phone's Wi-Fi address. The phone forgets this when it restarts.
    void PrepareWifi(string usb)
    {
        string ip = Adb("-s " + usb + " shell ip -o -f inet addr");
        Match m = Regex.Match(ip, @"\bwlan\d+\s+inet (\d+\.\d+\.\d+\.\d+)");
        if (!m.Success)
        {
            if (WifiNote != NoWifi) log("no Wi-Fi address on the phone: " + ip);
            WifiNote = NoWifi;
            return;
        }
        if (Adb("-s " + usb + " shell getprop service.adb.tcp.port").Trim() != Port)
        {
            log("wifi on: " + Adb("-s " + usb + " tcpip " + Port));
            Thread.Sleep(1500);
            Adb("-s " + usb + " wait-for-device");
        }
        wifiAddress = m.Groups[1].Value + ":" + Port;
        if (!WifiEnabled) return; // switched off meanwhile
        serial = usb;
        Save();
        prepared = true;
        WifiNote = "Ready. You can unplug the cable";
    }

    void Stream(string device, bool wifi)
    {
        Status = "Connecting...";
        string error = "";
        var psi = new ProcessStartInfo(scrcpy, "-s " + device +
            " --no-video --no-window --no-control --require-audio --audio-codec=raw --audio-buffer=" +
            (wifi ? delay + " --audio-output-buffer=5" : "50"));
        psi.UseShellExecute = false; psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = psi.RedirectStandardError = true;
        psi.EnvironmentVariables["ADB"] = adb;
        using (Process p = Process.Start(psi))
        {
            child = p;
            if (closing) p.Kill();
            DataReceivedEventHandler onLine = delegate(object s, DataReceivedEventArgs e)
            {
                if (string.IsNullOrEmpty(e.Data)) return;
                log("scrcpy: " + e.Data);
                if (e.Data.Contains("ERROR")) error = e.Data;
            };
            p.OutputDataReceived += onLine; p.ErrorDataReceived += onLine;
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            // Counts as connected only once it has survived start-up.
            if (!p.WaitForExit(2500))
            {
                OnWifi = wifi;
                Status = wifi ? "Phone connected over Wi-Fi" : "Phone connected by USB";
                Device = device;
                Pid = p.Id;
                remote.Connect(device);
                log("streaming, pid " + p.Id + (wifi ? " wifi" : " usb"));
                if (wifi && serial == "")
                {
                    serial = Adb("-s " + device + " shell getprop ro.serialno").Trim();
                    Save();
                }
                bool lost = false;
                for (int tick = 1; !p.WaitForExit(500); tick++)
                {
                    int silent = wifi ? remote.SilentMs : 0;
                    if (silent > 3000 != lost)
                    {
                        // Out of Wi-Fi range: the stream itself would hang for a long time, so bring the laptop back now.
                        lost = !lost;
                        log(lost ? "phone stopped answering" : "phone is back");
                        Status = lost ? "Phone out of reach. Laptop audio is on" : "Phone connected over Wi-Fi";
                        Pid = lost ? 0 : p.Id;
                    }
                    if (silent > 10000) { p.Kill(); Adb("disconnect " + device); continue; }
                    if (tick % 4 != 0 || lost) continue;
                    if (!wifi && WifiEnabled && !prepared) PrepareWifi(device); // Wi-Fi may have been off at first
                    if (setupRestart && WifiEnabled) TurnOnRestart(device);
                }
                Device = "";
                remote.Close();
            }
            Pid = 0; child = null;
            log("stream ended, code " + p.ExitCode);
            Status = error == "" ? "Reconnecting..." : "Phone audio failed, see log.txt";
        }
    }

    string[] Ask(string service)
    {
        try { return AdbLink.Ask(service); }
        catch (SocketException)
        {
            var psi = new ProcessStartInfo(adb, "start-server") { UseShellExecute = false, CreateNoWindow = true };
            using (Process p = Process.Start(psi)) p.WaitForExit(10000);
            return new string[0];
        }
    }

    string[] Devices() { return Ask("host:devices"); }

    public string Adb(string args)
    {
        var psi = new ProcessStartInfo(adb, args) { UseShellExecute = false, CreateNoWindow = true };
        psi.RedirectStandardOutput = psi.RedirectStandardError = true;
        var sb = new StringBuilder();
        using (Process p = Process.Start(psi))
        {
            DataReceivedEventHandler h = delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
            p.OutputDataReceived += h; p.ErrorDataReceived += h;
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            if (!p.WaitForExit(10000)) { try { p.Kill(); } catch { } }
            else Thread.Sleep(100); // let the last lines arrive
        }
        lock (sb) return sb.ToString().Trim();
    }
}
