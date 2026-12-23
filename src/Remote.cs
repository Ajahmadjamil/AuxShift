using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// Live connection to the small helper on the phone (phone\AuxHelper.java):
// pauses and resumes apps, sends media keys, and notices when the phone stops answering.
public class Remote
{
    const string RemoteJar = "/data/local/tmp/auxshift-helper.jar";
    readonly string jar; readonly Func<string, string> adb; readonly Action<string> log;
    readonly object gate = new object();
    volatile TcpClient link; volatile bool open, answered;
    volatile int run;                         // changes with every Connect and Close; older threads then stop
    long lastPong;
    bool wantHold;
    volatile bool playing;
    public bool Playing { get { return Ready && playing; } } // something is making sound on the phone

    public Remote(string root, Func<string, string> adb, Action<string> log)
    { jar = Path.Combine(root, @"phone\auxshift-helper.jar"); this.adb = adb; this.log = log; }

    // Time since the phone last answered; 0 until it has answered once (older phones may not run the helper).
    public int SilentMs { get { return open && answered ? (int)((Stopwatch.GetTimestamp() - Interlocked.Read(ref lastPong)) * 1000 / Stopwatch.Frequency) : 0; } }
    public bool Ready { get { return open && answered; } }

    public void Connect(string device)
    {
        Close();
        int mine = run;
        new Thread(delegate()
        {
            // Android may stop the helper at any time. Waits longer each time if it cannot start at all.
            for (int wait = 2; run == mine; wait = Math.Min(wait * 2, 60))
            {
                if (Run(device, mine)) wait = 2;
                for (int i = 0; i < wait * 10 && run == mine; i++) Thread.Sleep(100);
            }
        }) { IsBackground = true }.Start();
    }

    // Returns when the helper stops. True if it had started.
    bool Run(string device, int mine)
    {
        bool started = false;
        TcpClient c = null;
        try
        {
            adb("-s " + device + " push \"" + jar + "\" " + RemoteJar);
            c = AdbLink.Open(device, "exec:CLASSPATH=" + RemoteJar + " app_process / AuxHelper 2>&1");
            var r = new StreamReader(c.GetStream(), Encoding.ASCII);
            string l;
            while ((l = r.ReadLine()) != null)
            {
                Interlocked.Exchange(ref lastPong, Stopwatch.GetTimestamp());
                if (l == "ready")
                {
                    lock (gate) { if (run != mine) break; link = c; open = started = true; }
                    new Thread(delegate() { while (link == c) { Send("ping"); Thread.Sleep(700); } }) { IsBackground = true }.Start();
                    if (wantHold) Send("hold");
                    log("phone controls ready");
                }
                else if (l.StartsWith("pong")) { answered = true; playing = l.EndsWith("1"); }
                else log("phone: " + l);
            }
        }
        catch (Exception e) { if (c == null || link == c) log("phone controls: " + e.Message); }
        finally
        {
            lock (gate) if (link == c) { link = null; open = answered = false; }
            if (c != null) c.Close();
        }
        return started;
    }

    public void Close()
    {
        lock (gate) { run++; TcpClient c = link; link = null; open = answered = false; if (c != null) c.Close(); }
    }

    // Pauses whatever plays on the phone, or lets it resume.
    public void Hold(bool on)
    {
        if (wantHold == on) return;
        wantHold = on;
        Send(on ? "hold" : "free");
    }

    public void Key(string name) { Send("key " + name); }

    void Send(string s)
    {
        lock (gate)
        {
            if (link == null) return;
            try { byte[] b = Encoding.ASCII.GetBytes(s + "\n"); link.GetStream().Write(b, 0, b.Length); }
            catch (Exception) { } // the reader notices the broken connection
        }
    }
}
