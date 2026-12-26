using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Suat
{
    static class Files
    {
        /// Writes next to the target and swaps it in, so a crash never leaves half a file.
        public static void Write(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".suat-new";
            using (var f = new FileStream(temp, FileMode.Create)) { f.Write(data, 0, data.Length); f.Flush(true); }
            for (int left = 20; ; left--)
            {
                try { if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path); return; }
                catch (IOException) when (left > 0) { System.Threading.Thread.Sleep(25); }
            }
        }
        public static void Write(string path, string text) => Write(path, new UTF8Encoding(false).GetBytes(text));

        /// Lets Windows accept paths over 260 characters.
        static string Long(string p) => p.StartsWith(@"\\") ? p : @"\\?\" + Path.GetFullPath(p);

        public static long Copy(string from, string to, Func<string, bool> skip = null, Action<long> progress = null)
        {
            from = Long(from); to = Long(to);
            long done = 0;
            Directory.CreateDirectory(to);
            foreach (var f in new DirectoryInfo(from).GetFiles())
            {
                if (skip != null && skip(f.FullName)) continue;
                var target = Path.Combine(to, f.Name);
                if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                f.CopyTo(target, true);
                File.SetAttributes(target, FileAttributes.Normal);
                done += f.Length; progress?.Invoke(f.Length);
            }
            foreach (var d in new DirectoryInfo(from).GetDirectories())
            {
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0 || skip != null && skip(d.FullName)) continue;
                done += Copy(d.FullName, Path.Combine(to, d.Name), skip, progress);
            }
            return done;
        }
        public static long Size(string dir) => Directory.Exists(dir) ? new DirectoryInfo(Long(dir)).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

        /// `relative` joined to `root`, refusing anything that would leave it.
        public static string Inside(string root, string relative)
        {
            var full = Path.GetFullPath(Path.Combine(root, relative.Replace('/', '\\')));
            if (!full.StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("That path is outside Suat's folder.");
            return full;
        }
    }

    /// `key = value` files (settings.ini, bindings.ini). Comments and unknown lines are kept.
    static class Ini
    {
        static readonly char[] Comment = { '#', ';' };
        static bool Entry(string line, out string key, out string value)
        {
            key = value = null;
            var t = line.Trim('\uFEFF', ' ', '\t');
            int eq = t.IndexOf('=');
            if (t.Length == 0 || t[0] == '#' || t[0] == ';' || t[0] == '[' || eq <= 0) return false;
            key = t.Substring(0, eq).Trim(); value = t.Substring(eq + 1).Split(Comment)[0].Trim();
            return true;
        }
        public static Dictionary<string, string> Read(string path)
        {
            var d = new Dictionary<string, string>();
            if (File.Exists(path)) foreach (var line in File.ReadAllLines(path)) if (Entry(line, out var k, out var v)) d[k] = v;
            return d;
        }
        /// Null removes the key. `section` names the [section] a new key goes in; null for a file without sections.
        public static void Save(string path, Dictionary<string, string> changes, Func<string, string> section)
        {
            var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
            var left = new Dictionary<string, string>(changes);
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (!Entry(lines[i], out var k, out var v) || !changes.TryGetValue(k, out var want)) continue;
                if (want == null || !left.ContainsKey(k)) { lines.RemoveAt(i); left.Remove(k); continue; }
                left.Remove(k);
                if (v == want) continue;
                int c = lines[i].IndexOfAny(Comment);
                lines[i] = k + " = " + want + (c >= 0 ? "  " + lines[i].Substring(c) : "");
            }
            foreach (var kv in left.Where(x => x.Value != null))
            {
                var head = section == null ? null : "[" + section(kv.Key) + "]";
                if (head == null) { lines.Add(kv.Key + " = " + kv.Value); continue; }
                int at = lines.FindIndex(l => l.Trim().Equals(head, StringComparison.OrdinalIgnoreCase));
                if (at < 0) { if (lines.Count > 0) lines.Add(""); lines.Add(head); at = lines.Count - 1; }
                lines.Insert(at + 1, kv.Key + " = " + kv.Value);
            }
            Files.Write(path, string.Join("\r\n", lines) + "\r\n");
        }
    }
}
