using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

public enum Mode { Laptop, Phone, Both }

// Mutes/unmutes individual apps in the Windows volume mixer.
// Windows remembers per-app mutes, so everything we mute is recorded on disk
// until it has been unmuted again (survives crashes and apps closing).
public class Mixer
{
    readonly string stateFile;
    readonly HashSet<string> mutedByUs = new HashSet<string>();
    readonly HashSet<string> handled = new HashSet<string>(); // session instances muted once this round
    bool wasPhone;

    public Mixer(string stateFile)
    {
        this.stateFile = stateFile;
        if (File.Exists(stateFile))
            foreach (string l in File.ReadAllLines(stateFile)) if (l.Length > 0) mutedByUs.Add(l);
    }

    // phonePid = 0 when the phone is not streaming: the laptop is then always audible.
    public void Apply(Mode mode, int phonePid)
    {
        bool phoneOnly = mode == Mode.Phone && phonePid != 0;
        if (phoneOnly && !wasPhone) handled.Clear();
        wasPhone = phoneOnly;
        var restored = new HashSet<string>();

        ForEachSession(delegate(IAudioSessionControl2 c, ISimpleAudioVolume v)
        {
            uint pid; c.GetProcessId(out pid);
            bool muted; v.GetMute(out muted);
            Guid ctx = Guid.Empty;
            if (phonePid != 0 && pid == phonePid)
            {
                bool want = mode == Mode.Laptop;
                if (muted != want) v.SetMute(want, ref ctx);
                return;
            }
            string id, inst;
            c.GetSessionIdentifier(out id);
            c.GetSessionInstanceIdentifier(out inst);
            if (string.IsNullOrEmpty(id)) return;
            if (phoneOnly)
            {
                // Only once per session, so un-muting an app by hand is respected.
                if (handled.Add(inst ?? id) && !muted)
                {
                    if (mutedByUs.Add(id)) Save(); // record first, then mute
                    v.SetMute(true, ref ctx);
                }
            }
            else if (mutedByUs.Contains(id))
            {
                if (v.SetMute(false, ref ctx) == 0) restored.Add(id);
            }
        });

        if (restored.Count > 0) { mutedByUs.ExceptWith(restored); Save(); }
    }

    void Save() { File.WriteAllLines(stateFile, new List<string>(mutedByUs).ToArray()); }

    public static List<string> Describe()
    {
        var r = new List<string>();
        ForEachSession(delegate(IAudioSessionControl2 c, ISimpleAudioVolume v)
        {
            uint pid; c.GetProcessId(out pid);
            bool m; v.GetMute(out m);
            int st; c.GetState(out st);
            r.Add(pid + " muted=" + m + " state=" + st);
        });
        return r;
    }

    delegate void SessionAction(IAudioSessionControl2 c, ISimpleAudioVolume v);

    static void ForEachSession(SessionAction act)
    {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDeviceCollection devs = null;
        try
        {
            if (en.EnumAudioEndpoints(0, 1, out devs) != 0) return; // active outputs
            uint n; devs.GetCount(out n);
            for (uint i = 0; i < n; i++)
            {
                IMMDevice d = null; object mo = null; IAudioSessionEnumerator se = null;
                try
                {
                    if (devs.Item(i, out d) != 0) continue;
                    Guid iid = typeof(IAudioSessionManager2).GUID;
                    if (d.Activate(ref iid, 23, IntPtr.Zero, out mo) != 0) continue;
                    if (((IAudioSessionManager2)mo).GetSessionEnumerator(out se) != 0) continue;
                    int k; se.GetCount(out k);
                    for (int j = 0; j < k; j++)
                    {
                        IAudioSessionControl2 s = null;
                        try
                        {
                            if (se.GetSession(j, out s) == 0) act(s, (ISimpleAudioVolume)s);
                        }
                        catch (COMException) { }        // session vanished meanwhile
                        catch (InvalidCastException) { }
                        finally { Free(s); }
                    }
                }
                finally { Free(se); Free(mo); Free(d); }
            }
        }
        finally { Free(devs); Free(en); }
    }

    static void Free(object o) { if (o != null) Marshal.ReleaseComObject(o); }
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection c); }

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }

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
    void _1(); void _2();
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
