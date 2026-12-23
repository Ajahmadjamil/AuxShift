using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public enum MicSource { Phone, Laptop, Headset }

// Thin wrapper around the Windows Core Audio interfaces the app needs.
public static class Audio
{
    public class Device
    {
        public string Id, Name, Bus = "";  // Bus: how it is attached, e.g. HDAUDIO, USB, BTHHFENUM
        public int Form;                   // Windows' form factor: 3 headphones, 4 microphone, 5 headset
        public bool Removable { get { return Bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase) || Bus.Equals("USB", StringComparison.OrdinalIgnoreCase); } }
    }

    public static List<Device> Devices(bool capture)
    {
        var r = new List<Device>();
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDeviceCollection c = null;
        try
        {
            if (en.EnumAudioEndpoints(capture ? 1 : 0, 1, out c) != 0) return r;
            uint n; c.GetCount(out n);
            for (uint i = 0; i < n; i++)
            {
                IMMDevice d = null; IPropertyStore p = null;
                try
                {
                    if (c.Item(i, out d) != 0) continue;
                    var x = new Device(); d.GetId(out x.Id);
                    if (d.OpenPropertyStore(0, out p) == 0)
                    {
                        x.Name = Property(p, "a45c254e-df1c-4efd-8020-67d146a850e0", 14) as string;
                        x.Bus = Property(p, "a45c254e-df1c-4efd-8020-67d146a850e0", 24) as string ?? "";
                        x.Form = Property(p, "1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0) as int? ?? 0;
                    }
                    r.Add(x);
                }
                finally { Free(p); Free(d); }
            }
        }
        finally { Free(c); Free(en); }
        return r;
    }

    static object Property(IPropertyStore p, string id, int pid)
    {
        var key = new PropertyKey { Id = new Guid(id), Pid = pid }; var v = new PropVariant();
        try
        {
            if (p.GetValue(ref key, out v) != 0) return null;
            return v.Type == 31 ? Marshal.PtrToStringUni(v.Pointer) : v.Type == 19 ? (object)(int)v.Pointer.ToInt64() : null;
        }
        finally { PropVariantClear(ref v); }
    }

    // The laptop's own microphone or a headset's, or null. Many laptops, like the one this was written on, have a single
    // entry for the built-in microphone and the headphone jack; the sound driver then chooses between those two.
    public static Device Microphone(List<Device> all, bool headset, string preferred)
    {
        List<Device> l = all.FindAll(delegate(Device d)
        {
            string n = d.Name ?? "";
            if (n.StartsWith("CABLE ", StringComparison.OrdinalIgnoreCase) || d.Form != 4 && d.Form != 5) return false; // also skips Stereo Mix and Line In
            bool own = d.Form == 5 || d.Removable || n.IndexOf("headset", StringComparison.OrdinalIgnoreCase) >= 0
                || n.StartsWith("External Mic", StringComparison.OrdinalIgnoreCase);
            return own == headset;
        });
        return l.Find(delegate(Device d) { return d.Id == preferred; }) ?? (l.Count > 0 ? l[0] : null);
    }

    // Something is plugged into the headphone jack.
    public static bool JackInUse() { return Devices(false).Exists(delegate(Device d) { return !d.Removable && (d.Form == 3 || d.Form == 5); }); }

    // VB-CABLE carries sound from its "CABLE Input" speaker to its "CABLE Output" microphone.
    public static Device Cable(bool capture)
    {
        return Devices(capture).Find(delegate(Device d)
        { return d.Name != null && d.Name.StartsWith(capture ? "CABLE Output" : "CABLE Input", StringComparison.OrdinalIgnoreCase); });
    }

    public static string DefaultMicrophone() { return Default(true, 0); }

    static string Default(bool capture, int role)
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice d = null;
        try
        {
            string id = null;
            if (en.GetDefaultAudioEndpoint(capture ? 1 : 0, role, out d) == 0) d.GetId(out id);
            return id;
        }
        finally { Free(d); Free(en); }
    }

    public static void SetDefaultMicrophone(string id) { for (int role = 0; role < 3; role++) SetDefault(id, role); }

    static void SetDefault(string id, int role)
    {
        var p = (IPolicyConfig)new PolicyConfigClient();
        try { Marshal.ThrowExceptionForHR(p.SetDefaultEndpoint(id, role)); }
        finally { Free(p); }
    }

    // Installing VB-CABLE can make it Windows' main speaker, and then nothing is heard. Moves sound back to
    // headphones, or else speakers. Returns the new output's name, or null if nothing had to change.
    public static string LeaveCable()
    {
        List<Device> all = Devices(false), real = all.FindAll(delegate(Device d) { return !IsCable(d); });
        Device to = real.Find(delegate(Device d) { return d.Form == 3 || d.Form == 5; }) ?? real.Find(delegate(Device d) { return d.Form == 1; }) ?? (real.Count > 0 ? real[0] : null);
        if (to == null) return null;
        bool moved = false;
        for (int role = 0; role < 3; role++)
        {
            string now = Default(false, role);
            if (!all.Exists(delegate(Device d) { return d.Id == now && IsCable(d); })) continue;
            SetDefault(to.Id, role); moved = true;
        }
        return moved ? to.Name : null;
    }

    static bool IsCable(Device d) { return d.Name != null && d.Name.StartsWith("CABLE ", StringComparison.OrdinalIgnoreCase); }

    public static void Free(object o) { if (o != null) Marshal.ReleaseComObject(o); }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);
}

// Plays 48 kHz 16-bit stereo sound on one specific output device.
public class Player : IDisposable
{
    IAudioClient client; IAudioRenderClient render; uint size;

    public Player(string deviceId)
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice d = null;
        try
        {
            Marshal.ThrowExceptionForHR(en.GetDevice(deviceId, out d));
            Guid iid = typeof(IAudioClient).GUID; object o;
            Marshal.ThrowExceptionForHR(d.Activate(ref iid, 23, IntPtr.Zero, out o));
            client = (IAudioClient)o;
            var f = new WaveFormat { Tag = 1, Channels = 2, Rate = 48000, BytesPerSecond = 192000, Align = 4, Bits = 16 };
            // Shared mode; Windows converts to whatever format the device uses.
            Marshal.ThrowExceptionForHR(client.Initialize(0, unchecked((int)0x88000000), 400000, 0, ref f, IntPtr.Zero));
            Marshal.ThrowExceptionForHR(client.GetBufferSize(out size));
            iid = typeof(IAudioRenderClient).GUID;
            Marshal.ThrowExceptionForHR(client.GetService(ref iid, out o));
            render = (IAudioRenderClient)o;
            Marshal.ThrowExceptionForHR(client.Start());
        }
        catch { Dispose(); throw; }
        finally { Audio.Free(d); Audio.Free(en); }
    }

    // Frames that can be written now without waiting.
    public int Free { get { uint pad; Marshal.ThrowExceptionForHR(client.GetCurrentPadding(out pad)); return (int)(size - pad); } }

    public void Write(short[] samples, int frames)
    {
        IntPtr p;
        Marshal.ThrowExceptionForHR(render.GetBuffer((uint)frames, out p));
        Marshal.Copy(samples, 0, p, frames * 2);
        Marshal.ThrowExceptionForHR(render.ReleaseBuffer((uint)frames, 0));
    }

    public void Dispose()
    {
        if (client != null) client.Stop();
        Audio.Free(render); Audio.Free(client);
        render = null; client = null;
    }
}

[StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public int Pid; }
[StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, A, B, C; public IntPtr Pointer, D; }
[StructLayout(LayoutKind.Sequential, Pack = 2)] struct WaveFormat { public short Tag, Channels; public int Rate, BytesPerSecond; public short Align, Bits, Extra; }

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
[ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection c);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d);
    [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore p);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}

[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore { void _1(); void _2(); [PreserveSig] int GetValue(ref PropertyKey k, out PropVariant v); }

// Undocumented, but it is what volume tools use to change the default device.
[ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig
{
    void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10();
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
}

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    [PreserveSig] int Initialize(int mode, int flags, long duration, long period, ref WaveFormat f, IntPtr session);
    [PreserveSig] int GetBufferSize(out uint n);
    void _3();
    [PreserveSig] int GetCurrentPadding(out uint n);
    void _5(); void _6(); void _7();
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    void _10(); void _11();
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioRenderClient { [PreserveSig] int GetBuffer(uint n, out IntPtr p); [PreserveSig] int ReleaseBuffer(uint n, int flags); }

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2 { void _1(); void _2(); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s); }

[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int s);
    void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
    [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string s);
    [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string s);
    [PreserveSig] int GetProcessId(out uint pid);
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float v, ref Guid ctx);
    [PreserveSig] int GetMasterVolume(out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
