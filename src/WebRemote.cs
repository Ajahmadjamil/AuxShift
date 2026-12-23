using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// Connection for the Android app (flutter/). The server only listens on this laptop itself; adb carries
// http://localhost:8765 on the phone to it, so nothing is opened to the Wi-Fi network.
class WebRemote
{
    public const int PhonePort = 8765;
    const string App = "com.codewithaj.aux_shift"; // the Android app in flutter/
    static readonly string Address = "localhost:" + PhonePort;
    readonly Func<string, string> adb; readonly Action<string> log; readonly Func<View> state; readonly Func<string, string, bool> act;
    TcpListener listener; volatile string device = "";
    readonly object work = new object(), gate = new object(); // work: held while talking to the phone, never by the window's thread
    volatile int asked; int done; string tunnel = "";         // newest request, last one carried out, phone that has the tunnel
    volatile bool telling; string told = ""; readonly System.Diagnostics.Stopwatch sinceTold = new System.Diagnostics.Stopwatch();
    public volatile bool Ready;               // the phone can reach the laptop now

    // act runs one command and returns false if it is not valid.
    public WebRemote(Func<string, string> adb, Action<string> log, Func<View> state, Func<string, string, bool> act)
    {
        this.adb = adb; this.log = log; this.state = state; this.act = act;
    }

    // Called regularly with the connected phone, or "" when there is none or the remote is off.
    public void Sync(string phone)
    {
        if (phone == device) return;
        lock (gate) { device = phone; Ready = false; asked++; }
        told = "";
        if (listener == null && phone != "")
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            TcpListener l = listener;
            new Thread(delegate() { Accept(l); }) { IsBackground = true }.Start();
        }
        int port = listener == null ? 0 : ((IPEndPoint)listener.LocalEndpoint).Port;
        ThreadPool.QueueUserWorkItem(delegate { lock (work) Connect(port); });
    }

    // Brings the tunnel in line with the newest request, whatever order the requests are carried out in.
    void Connect(int port)
    {
        int now; string phone;
        lock (gate) { now = asked; phone = device; }
        if (now == done) return;
        done = now;
        if (tunnel != "" && tunnel != phone) { Report(tunnel, "", false, false); adb("-s " + tunnel + " reverse --remove tcp:" + PhonePort); }
        tunnel = phone;
        if (phone == "") return;
        adb("-s " + phone + " reverse tcp:" + PhonePort + " tcp:" + port);
        bool ok = adb("-s " + phone + " reverse --list").Contains("tcp:" + PhonePort + " tcp:" + port);
        lock (gate) if (now == asked) Ready = ok;
        log("phone remote " + (ok ? "ready" : "could not be set up"));
    }

    // Keeps the Android app's notification current, so the app does not have to run in the background.
    // Repeated every minute: the notification removes itself when the reports stop. Does nothing without the app.
    public void Tell()
    {
        if (!Ready || telling) return;
        View v = state(); string mode = v.Mode.ToString(), d = device; bool fresh = told == "";
        bool live = v.On && v.Connected;
        if (!live)
        {
            if (told == "") return;
            telling = true; told = "";
            ThreadPool.QueueUserWorkItem(delegate { try { lock (work) if (Ready && device == d) Report(d, "", false, false); } finally { telling = false; } });
            return;
        }
        if (told == mode && sinceTold.ElapsedMilliseconds < 60000) return;
        telling = true; told = mode; sinceTold.Restart();
        ThreadPool.QueueUserWorkItem(delegate { try { lock (work) if (Ready && device == d) Report(d, mode, true, fresh); } finally { telling = false; } });
    }

    public void Stop() { if (Ready) Report(device, "", false, false); }

    void Report(string phone, string mode, bool connected, bool fresh)
    {
        adb("-s " + phone + " shell am broadcast -f 0x10000000 -n " + App + "/.LaptopReceiver" + (mode == "" ? "" : " --es mode " + mode) +
            " --ez connected " + (connected ? "true" : "false") + " --ez fresh " + (fresh ? "true" : "false"));
    }

    // Opens the app on the phone, or calls missing if it is not installed.
    public void Open(Action missing)
    {
        string d = device;
        if (Ready) ThreadPool.QueueUserWorkItem(delegate
        {
            string r = adb("-s " + d + " shell am start -n " + App + "/.MainActivity");
            log("open app: " + r);
            if (r.Contains("does not exist")) missing();
        });
    }

    void Accept(TcpListener l)
    {
        while (true)
        {
            TcpClient c;
            try { c = l.AcceptTcpClient(); } catch (Exception e) { log("phone remote: " + e.Message); return; }
            new Thread(delegate() { try { using (c) Answer(c); } catch (Exception) { } }) { IsBackground = true }.Start(); // the app may hang up any time
        }
    }

    void Answer(TcpClient c)
    {
        c.ReceiveTimeout = c.SendTimeout = 5000;
        NetworkStream s = c.GetStream();
        var head = new StringBuilder();
        while (!(head.Length > 3 && head[head.Length - 1] == '\n' && head[head.Length - 2] == '\r' && head[head.Length - 3] == '\n'))
        {
            int b = s.ReadByte();
            if (b < 0 || head.Length > 16000) return;
            head.Append((char)b);
        }
        string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries), first = lines[0].Split(' ');
        var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < lines.Length; i++) { int at = lines[i].IndexOf(':'); if (at > 0) h[lines[i].Substring(0, at)] = lines[i].Substring(at + 1).Trim(); }
        string v, host = h.TryGetValue("Host", out v) ? v : "";
        if (first.Length < 2 || host != Address) { Send(s, "403 Forbidden", "text/plain", new byte[0]); return; } // keeps other websites out

        string path = first[1];
        if (first[0] == "POST" && path == "/do")
        {
            int n = h.TryGetValue("Content-Length", out v) && int.TryParse(v, out n) ? n : 0;
            if (n < 1 || n > 100) return;
            var body = new byte[n];
            for (int have = 0; have < n; ) { int r = s.Read(body, have, n - have); if (r <= 0) return; have += r; }
            // Other websites cannot add this header without permission, which is never given.
            if (!h.ContainsKey("X-AuxShift")) { Send(s, "403 Forbidden", "text/plain", new byte[0]); return; }
            string[] p = Encoding.ASCII.GetString(body).Split('=');
            if (p.Length != 2 || !act(p[0], p[1])) { Send(s, "400 Bad Request", "text/plain", new byte[0]); return; }
            Send(s, "200 OK", "application/json", State());
        }
        else if (first[0] != "GET") Send(s, "405 Method Not Allowed", "text/plain", new byte[0]);
        else if (path == "/state") Send(s, "200 OK", "application/json", State());
        else Send(s, "404 Not Found", "text/plain", new byte[0]);
    }

    static void Send(Stream s, string status, string type, byte[] body)
    {
        byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length +
            "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
        s.Write(h, 0, h.Length); s.Write(body, 0, body.Length);
    }

    byte[] State()
    {
        View v = state();
        return Encoding.UTF8.GetBytes("{\"on\":" + (v.On ? "true" : "false") + ",\"mode\":\"" + v.Mode + "\",\"connected\":" + (v.Connected ? "true" : "false") + ",\"status\":" + Quote(v.Status) +
            ",\"phone\":" + v.PhoneLevel + ",\"laptop\":" + v.LaptopLevel + ",\"mic\":\"" + v.Mic + "\",\"micNote\":" + Quote(v.MicNote) +
            ",\"cable\":" + (v.CableInstalled ? "true" : "false") + "}");
    }

    static string Quote(string s)
    {
        var b = new StringBuilder("\"");
        foreach (char c in s ?? "") if (c < ' ' || c == '"' || c == '\\') b.Append("\\u" + ((int)c).ToString("x4")); else b.Append(c);
        return b.Append('"').ToString();
    }
}
