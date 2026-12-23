using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

public enum Mode { Laptop, Phone, Both }

// Mutes apps and sets their level in the Windows volume mixer.
// Windows remembers both per app, so everything we change is recorded on disk
// until it has been put back (survives crashes and apps closing).
public class Mixer
{
    readonly string mutedFile, volumeFile;
    readonly HashSet<string> mutedByUs = new HashSet<string>();
    readonly HashSet<string> handled = new HashSet<string>(); // session instances muted once this round
    readonly Dictionary<string, float> original = new Dictionary<string, float>(); // app -> its own volume
    readonly Dictionary<string, float> applied = new Dictionary<string, float>();  // session instance -> what we set
    readonly Dictionary<uint, string> names = new Dictionary<uint, string>();
    readonly uint self = (uint)Process.GetCurrentProcess().Id;
    float lastLevel = 1;
    bool wasPhone;

    public float PhoneLevel = 1, LaptopLevel = 1;
    public HashSet<string> KeepAudible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public Mixer(string folder)
    {
        mutedFile = Path.Combine(folder, "muted-apps.txt");
        volumeFile = Path.Combine(folder, "app-volumes.txt");
        if (File.Exists(mutedFile))
            foreach (string l in File.ReadAllLines(mutedFile)) if (l.Length > 0) mutedByUs.Add(l);
        if (File.Exists(volumeFile))
            foreach (string l in File.ReadAllLines(volumeFile))
            {
                int t = l.IndexOf('\t'); float v;
                if (t > 0 && float.TryParse(l.Substring(0, t), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) original[l.Substring(t + 1)] = v;
            }
    }

    // phonePid = 0 when the phone is not streaming: the laptop is then always audible at its own volume.
    public void Apply(Mode mode, int phonePid)
    {
        bool phoneOnly = mode == Mode.Phone && phonePid != 0;
        float level = phonePid != 0 ? LaptopLevel : 1;
        if (phoneOnly && !wasPhone) handled.Clear();
        wasPhone = phoneOnly;
        var unmuted = new HashSet<string>(); var reset = new HashSet<string>();
        bool newVolumes = false;

        ForEachSession(delegate(IAudioSessionControl2 c, ISimpleAudioVolume v)
        {
            uint pid; c.GetProcessId(out pid);
            if (pid == self) return; // our own microphone feed
            bool muted; v.GetMute(out muted);
            float now; v.GetMasterVolume(out now);
            Guid ctx = Guid.Empty;
            if (phonePid != 0 && pid == phonePid)
            {
                bool want = mode == Mode.Laptop;
                if (muted != want) v.SetMute(want, ref ctx);
                if (Differs(now, PhoneLevel)) v.SetMasterVolume(PhoneLevel, ref ctx);
                return;
            }
            string id, inst;
            c.GetSessionIdentifier(out id);
            c.GetSessionInstanceIdentifier(out inst);
            if (string.IsNullOrEmpty(id)) return;
            inst = inst ?? id;

            if (phoneOnly && !KeepAudible.Contains(NameOf(pid)))
            {
                // Only once per session, so un-muting an app by hand is respected.
                if (handled.Add(inst) && !muted)
                {
                    if (mutedByUs.Add(id)) SaveMuted(); // record first, then mute
                    v.SetMute(true, ref ctx);
                }
            }
            else if (mutedByUs.Contains(id))
            {
                handled.Remove(inst);
                if (v.SetMute(false, ref ctx) == 0) unmuted.Add(id);
            }

            float own, set;
            if (level < 0.995f)
            {
                if (!original.TryGetValue(id, out own)) { original[id] = own = now; newVolumes = true; SaveVolumes(); }
                else if (applied.TryGetValue(inst, out set) && Differs(now, set) && lastLevel > 0.02f)
                { original[id] = own = Math.Min(1, now / lastLevel); newVolumes = true; } // changed by hand
                float target = own * level;
                if (Differs(now, target)) v.SetMasterVolume(target, ref ctx);
                applied[inst] = target;
            }
            else if (original.TryGetValue(id, out own))
            {
                if (v.SetMasterVolume(own, ref ctx) == 0) reset.Add(id);
                applied.Remove(inst);
            }
        });

        lastLevel = level;
        if (unmuted.Count > 0) { mutedByUs.ExceptWith(unmuted); SaveMuted(); }
        foreach (string id in reset) original.Remove(id);
        if (reset.Count > 0 || newVolumes) SaveVolumes();
    }

    static bool Differs(float a, float b) { return Math.Abs(a - b) > 0.004f; }

    void SaveMuted() { File.WriteAllLines(mutedFile, new List<string>(mutedByUs).ToArray()); }

    void SaveVolumes()
    {
        var l = new List<string>();
        foreach (var p in original) l.Add(p.Value.ToString("R", CultureInfo.InvariantCulture) + "\t" + p.Key);
        File.WriteAllLines(volumeFile, l.ToArray());
    }

    string NameOf(uint pid)
    {
        string n;
        if (names.TryGetValue(pid, out n)) return n;
        if (names.Count > 500) names.Clear();
        return names[pid] = ProcessName(pid);
    }

    static string ProcessName(uint pid)
    {
        if (pid == 0) return "";
        try { using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName; } catch { return ""; }
    }

    // Names of the laptop apps that currently have a sound session.
    public static List<string> Apps()
    {
        var r = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        int self = Process.GetCurrentProcess().Id;
        ForEachSession(delegate(IAudioSessionControl2 c, ISimpleAudioVolume v)
        {
            uint pid; c.GetProcessId(out pid);
            string n = ProcessName(pid);
            if (n != "" && n != "scrcpy" && pid != self) r.Add(n);
        });
        return new List<string>(r);
    }

    internal delegate void SessionAction(IAudioSessionControl2 c, ISimpleAudioVolume v);

    internal static void ForEachSession(SessionAction act)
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
                        try { if (se.GetSession(j, out s) == 0) act(s, (ISimpleAudioVolume)s); }
                        catch (COMException) { }        // session vanished meanwhile
                        catch (InvalidCastException) { }
                        finally { Audio.Free(s); }
                    }
                }
                finally { Audio.Free(se); Audio.Free(mo); Audio.Free(d); }
            }
        }
        finally { Audio.Free(devs); Audio.Free(en); }
    }
}
