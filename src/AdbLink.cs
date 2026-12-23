using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

// Talks to the local adb server directly, so nothing has to start adb.exe again and again.
public static class AdbLink
{
    // Opens a two-way stream to the phone, e.g. "exec:<command>" or "localabstract:<name>".
    public static TcpClient Open(string device, string service)
    {
        var c = new TcpClient();
        try
        {
            c.NoDelay = true;
            c.ReceiveTimeout = 5000;
            c.Connect("127.0.0.1", 5037);
            Request(c.GetStream(), "host:transport:" + device);
            Request(c.GetStream(), service);
            c.ReceiveTimeout = 0;
            return c;
        }
        catch { c.Close(); throw; }
    }

    public static string[] Ask(string service)
    {
        using (var c = new TcpClient())
        {
            c.ReceiveTimeout = 3000;
            c.Connect("127.0.0.1", 5037);
            NetworkStream s = c.GetStream();
            Send(s, service);
            string r = new StreamReader(s, Encoding.ASCII).ReadToEnd(); // OKAY + 4 hex digits + list
            return r.Length > 8 ? r.Substring(8).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
        }
    }

    static void Send(NetworkStream s, string text)
    {
        byte[] q = Encoding.ASCII.GetBytes(Encoding.ASCII.GetByteCount(text).ToString("x4") + text);
        s.Write(q, 0, q.Length);
    }

    static void Request(NetworkStream s, string text)
    {
        Send(s, text);
        var b = new byte[4];
        for (int n = 0; n < 4; ) { int k = s.Read(b, n, 4 - n); if (k <= 0) throw new IOException("adb closed the connection"); n += k; }
        if (Encoding.ASCII.GetString(b) != "OKAY") throw new IOException("adb refused " + text.Split(' ')[0]);
    }
}
