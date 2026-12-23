using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

// The AuxShift.exe that people download carries the scrcpy and phone folders inside (install.ps1 -Package).
// They are written next to it on the first start and after an update. Other builds carry nothing.
static class Unpack
{
    public static void Run(string folder)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("files.zip"))
        {
            if (s == null) return;
            string version, marker = Path.Combine(folder, @"scrcpy\unpacked.txt");
            using (var sha = SHA256.Create()) version = BitConverter.ToString(sha.ComputeHash(s));
            if (File.Exists(marker) && File.ReadAllText(marker) == version) return;
            s.Position = 0;
            using (var zip = new ZipArchive(s))
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (e.Name == "") continue; // a folder
                    string to = Path.Combine(folder, e.FullName.Replace('/', '\\'));
                    byte[] data;
                    using (Stream from = e.Open()) using (var m = new MemoryStream()) { from.CopyTo(m); data = m.ToArray(); }
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (File.Exists(to))
                    {
                        if (Same(to, data)) continue;
                        // adb may still be running from here: a running program cannot be overwritten, but it can be renamed.
                        string old = to + ".old";
                        try { File.Delete(old); } catch (UnauthorizedAccessException) { old = to + "." + Guid.NewGuid().ToString("N") + ".old"; }
                        File.Move(to, old);
                        try { File.Delete(old); } catch (UnauthorizedAccessException) { }
                    }
                    File.WriteAllBytes(to, data);
                }
            File.WriteAllText(marker, version); // last, so that an interrupted start tries again
        }
    }

    static bool Same(string file, byte[] data)
    {
        if (new FileInfo(file).Length != data.Length) return false;
        byte[] now;
        using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var m = new MemoryStream()) { f.CopyTo(m); now = m.ToArray(); }
        for (int i = 0; i < data.Length; i++) if (now[i] != data[i]) return false;
        return true;
    }
}
