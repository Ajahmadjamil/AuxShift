using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

// Simple key=value settings file.
public class Settings
{
    readonly string file;
    readonly SortedDictionary<string, string> v = new SortedDictionary<string, string>();

    // Action name, label, default shortcut.
    public static readonly string[][] Shortcuts = {
        new[] { "laptop", "Laptop audio", "Control+Shift+L" },
        new[] { "phone", "Phone audio", "Control+Shift+P" },
        new[] { "both", "Both", "Control+Shift+B" },
        new[] { "mic", "Phone microphone on/off", "Control+Shift+F8" },
        new[] { "previous", "Previous track", "Control+Shift+F9" },
        new[] { "play-pause", "Play / pause", "Control+Shift+F10" },
        new[] { "next", "Next track", "Control+Shift+F11" },
    };

    public Settings(string folder)
    {
        file = Path.Combine(folder, "settings.txt");
        if (File.Exists(file))
            foreach (string l in File.ReadAllLines(file)) { int i = l.IndexOf('='); if (i > 0) v[l.Substring(0, i)] = l.Substring(i + 1); }
    }

    public string this[string key]
    {
        get { string s; return v.TryGetValue(key, out s) ? s : ""; }
        set { if (this[key] == value) return; v[key] = value; Save(); }
    }

    public bool Is(string key, bool normal) { string s = this[key]; return s == "" ? normal : s == "1"; }
    public void Set(string key, bool on) { this[key] = on ? "1" : "0"; }

    public int Number(string key, int normal, int min, int max)
    {
        int n; return int.TryParse(this[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Math.Max(min, Math.Min(max, n)) : normal;
    }

    // Keys.None means "no shortcut".
    public Keys Shortcut(string action)
    {
        string s = this["key." + action];
        if (s == "") foreach (string[] d in Shortcuts) if (d[0] == action) s = d[2];
        Keys r = Keys.None;
        foreach (string p in s.Split('+')) { Keys k; if (Enum.TryParse(p, out k)) r |= k; }
        return r;
    }

    public void SetShortcut(string action, Keys k)
    {
        string s = "";
        if ((k & Keys.Control) != 0) s += "Control+";
        if ((k & Keys.Alt) != 0) s += "Alt+";
        if ((k & Keys.Shift) != 0) s += "Shift+";
        this["key." + action] = s + (k & Keys.KeyCode);
    }

    public static string Show(Keys k)
    {
        if ((k & Keys.KeyCode) == Keys.None) return "None";
        string n = (k & Keys.KeyCode).ToString();
        if (n.Length == 2 && n[0] == 'D' && char.IsDigit(n[1])) n = n.Substring(1);
        return ((k & Keys.Control) != 0 ? "Ctrl+" : "") + ((k & Keys.Alt) != 0 ? "Alt+" : "") + ((k & Keys.Shift) != 0 ? "Shift+" : "") + n;
    }

    public List<string> KeepAudible
    {
        get { return new List<string>(this["keep"].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); }
        set { this["keep"] = string.Join("|", value.ToArray()); }
    }

    void Save()
    {
        var l = new List<string>();
        foreach (var p in v) l.Add(p.Key + "=" + p.Value);
        File.WriteAllLines(file, l.ToArray());
    }
}
