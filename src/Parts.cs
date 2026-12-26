using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Suat
{
    /// The public version leaves out the files Suat may not share. engine\parts.txt lists them ("sha256 bytes path"),
    /// and they are copied from the player's own VODKA 0.9.1. The full version has no such list.
    sealed class Parts
    {
        sealed class Part { public string Hash, Path; public long Bytes; }
        readonly string dir; readonly List<Part> all = new List<Part>();
        public Parts(string dir)
        {
            this.dir = dir; var file = Path.Combine(dir, "parts.txt");
            if (File.Exists(file)) foreach (var l in File.ReadAllLines(file).Where(l => l != "")) { var p = l.Split(new[] { ' ' }, 3); all.Add(new Part { Hash = p[0], Bytes = long.Parse(p[1]), Path = p[2] }); }
        }
        public bool Complete => all.All(p => File.Exists(Files.Inside(dir, p.Path)));

        /// Checks every file before it copies the first one. Nothing in `from` is changed.
        public void Add(string from, Action<string> say)
        {
            if (!File.Exists(Path.Combine(from, "vodka.exe")) && File.Exists(Path.Combine(from, "engine", "vodka.exe"))) from = Path.Combine(from, "engine");
            if (string.Equals(Path.GetFullPath(from).TrimEnd('\\'), Path.GetFullPath(dir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("That is Suat's own folder. Choose the folder of your VODKA 0.9.1.");
            var todo = all.Where(p => !File.Exists(Files.Inside(dir, p.Path))).ToList();
            var absent = todo.Where(p => !File.Exists(Files.Inside(from, p.Path))).ToList();
            if (absent.Count == all.Count) throw new InvalidOperationException("There is no VODKA in that folder. Choose the one with vodka.exe in it.");
            if (absent.Count > 0) throw new InvalidOperationException((absent.Count == 1 ? $"{absent[0].Path} is missing there." : $"{absent.Count} files are missing there, such as {absent[0].Path}.") + " Suat needs VODKA 0.9.1, installed completely.");
            long total = Math.Max(1, todo.Sum(p => p.Bytes)), at = 0; int shown = -1;
            if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace < total + (1L << 30)) throw new InvalidOperationException($"There is not enough free space. The engine files need {total >> 20} MB.");
            void Step(string what, long n) { at += n; int pc = (int)(at * 100 / total); if (pc != shown) { shown = pc; say($"{what}: {pc}%"); } }
            using (var sha = SHA256.Create())
                foreach (var p in todo)
                {
                    using (var f = File.OpenRead(Files.Inside(from, p.Path)))
                        if (f.Length != p.Bytes || BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "") != p.Hash) throw new InvalidOperationException($"{p.Path} is a different version. Suat needs the files of VODKA 0.9.1.");
                    Step("Checking", p.Bytes);
                }
            at = 0; shown = -1;
            foreach (var p in todo)
            {
                var to = Files.Inside(dir, p.Path); var part = to + ".part";
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(Files.Inside(from, p.Path), part, true); File.SetAttributes(part, FileAttributes.Normal); File.Move(part, to);
                Step("Copying", p.Bytes);
            }
        }
    }
}
