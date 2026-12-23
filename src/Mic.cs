using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;

// Turns the phone into a laptop microphone:
// phone mic -> scrcpy's server on the phone -> adb -> VB-CABLE "CABLE Input" -> apps record "CABLE Output".
public class Mic
{
    const string RemoteJar = "/data/local/tmp/auxshift-mic.jar", ServerVersion = "5.2";
    const int Target = 48 * 60; // frames kept in reserve: 60 ms

    readonly string server; readonly Func<string, string> adb; readonly Action<string> log;
    readonly object gate = new object();
    readonly short[] ring = new short[48000 * 2]; // one second
    int head, count;                              // in frames
    volatile bool running; volatile string device = ""; volatile TcpClient sound, shell;
    Thread thread;
    public volatile string Status = "";
    public volatile bool Live;
    public volatile int Level;                    // 0-100, decays by itself
    public string OutputOverride;                 // for tests

    public Mic(string root, Func<string, string> adb, Action<string> log)
    {
        server = Path.Combine(root, @"scrcpy\scrcpy-server"); this.adb = adb; this.log = log;
    }

    // Called regularly; starts, stops or moves the microphone to match what is wanted.
    public void Sync(bool wanted, string phone)
    {
        if (running && (!wanted || phone != device)) Stop();
        if (wanted && phone != "" && !running)
        {
            if (thread != null && thread.IsAlive) return; // previous run is still closing
            running = true; device = phone;
            thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; thread.Start();
        }
        if (!wanted) Status = "";
        else if (phone == "") Status = "Waiting for the phone";
    }

    public void Stop()
    {
        running = false; Live = false; Level = 0;
        try { TcpClient c = sound; if (c != null) c.Close(); } catch { }
        try { TcpClient c = shell; if (c != null) c.Close(); } catch { }
    }

    void Run()
    {
        while (running)
        {
            try { Session(); }
            catch (Exception e) { if (running) { log("mic: " + e.Message); Status = "Microphone interrupted, retrying"; } }
            Live = false; Level = 0;
            try { if (sound != null) sound.Close(); if (shell != null) shell.Close(); } catch { }
            for (int i = 0; i < 20 && running; i++) Thread.Sleep(100);
        }
    }

    void Session()
    {
        string output = OutputOverride;
        if (output == null)
        {
            Audio.Device cable = Audio.Cable(false);
            if (cable == null) { Status = "VB-CABLE is not installed"; return; }
            output = cable.Id;
        }
        Status = "Starting...";
        adb("-s " + device + " push \"" + server + "\" " + RemoteJar);
        string id = (Guid.NewGuid().GetHashCode() & 0x7fffffff).ToString("x8");
        shell = AdbLink.Open(device, "exec:CLASSPATH=" + RemoteJar + " app_process / com.genymobile.scrcpy.Server " + ServerVersion +
            " scid=" + id + " log_level=warn tunnel_forward=true video=false audio=true control=false cleanup=false" +
            " raw_stream=true audio_codec=raw audio_source=mic");
        for (int i = 0; ; i++) // the server needs a moment before it listens
        {
            Thread.Sleep(150);
            if (!running) return;
            try { sound = AdbLink.Open(device, "localabstract:scrcpy_" + id); break; }
            catch (IOException) { if (i == 40) throw new IOException("the phone did not start its microphone"); }
        }
        lock (gate) { head = count = 0; }
        var play = new Thread(PlayLoop) { IsBackground = true, Priority = ThreadPriority.Highest };
        NetworkStream s = sound.GetStream();
        s.ReadTimeout = 5000;
        var buf = new byte[3840]; int have = 0; bool started = false;
        try
        {
            while (running)
            {
                int n = s.Read(buf, have, buf.Length - have);
                if (n <= 0) throw new IOException("the phone closed the microphone");
                have += n;
                int frames = have / 4;
                Push(buf, frames);
                have -= frames * 4;
                if (have > 0) Buffer.BlockCopy(buf, frames * 4, buf, 0, have);
                if (!started) { started = true; Live = true; Status = "On"; log("mic on"); play.Start(output); }
                if (!play.IsAlive) throw new IOException("the virtual cable stopped working");
            }
        }
        finally { Live = false; if (started) { play.Join(1000); log("mic off"); } }
    }

    void Push(byte[] b, int frames)
    {
        int peak = 0;
        lock (gate)
            for (int i = 0; i < frames; i++)
            {
                if (count == 48000) { head = (head + 1) % 48000; count--; }
                int at = (head + count) % 48000 * 2;
                ring[at] = BitConverter.ToInt16(b, i * 4); ring[at + 1] = BitConverter.ToInt16(b, i * 4 + 2);
                peak = Math.Max(peak, Math.Abs((int)ring[at]));
                count++;
            }
        Level = Math.Max(Level * 9 / 10, peak * 100 / 32768);
    }

    void PlayLoop(object output)
    {
        try
        {
            using (var p = new Player((string)output))
            {
                var chunk = new short[480 * 2]; bool primed = false;
                while (Live)
                {
                    while (p.Free >= 480)
                    {
                        lock (gate)
                        {
                            if (!primed && count >= Target) primed = true;
                            // The two clocks differ slightly: nudge the speed by one sample per 10 ms, or skip if far behind.
                            if (count > Target * 4) { head = (head + count - Target) % 48000; count = Target; }
                            int take = !primed ? 0 : count > Target * 3 / 2 ? 481 : count < Target / 2 ? 479 : 480;
                            if (take > count) { take = 0; primed = false; } // ran dry: play silence and refill
                            for (int i = 0; i < 480; i++)
                            {
                                int at = (head + Math.Min(i, take - 1)) % 48000 * 2;
                                chunk[i * 2] = take == 0 ? (short)0 : ring[at]; chunk[i * 2 + 1] = take == 0 ? (short)0 : ring[at + 1];
                            }
                            head = (head + take) % 48000; count -= take;
                        }
                        p.Write(chunk, 480);
                    }
                    Thread.Sleep(4);
                }
            }
        }
        catch (Exception e) { log("mic output: " + e.Message); }
    }
}
