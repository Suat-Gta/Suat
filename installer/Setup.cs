// Suat's setup and uninstaller. build-setup.ps1 appends the program as a zip, then its length and "SUATZIP1".
// Setup.exe [/S] [/D=folder] [/nodesktop]     Uninstall.exe /uninstall [/S] [/all]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("Suat Setup")]
[assembly: AssemblyProduct("Suat")]
[assembly: AssemblyVersion("2.0.0.0")]

static class Setup
{
    const string App = "Suat", Magic = "SUATZIP1", List = "installed-files.txt", Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Suat";
    static readonly string Self = Assembly.GetExecutingAssembly().Location;
    static string MenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), App + ".lnk");
    static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), App + ".lnk");

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool silent = args.Contains("/S");
        try
        {
            if (args.Contains("/uninstall")) return Uninstall(silent, args.Contains("/all"));
            var given = args.FirstOrDefault(a => a.StartsWith("/D="));
            var folder = given != null ? given.Substring(3) : DefaultFolder();
            if (silent) { Install(folder, !args.Contains("/nodesktop"), null); return 0; }
            Application.Run(new SetupForm(folder));
            return 0;
        }
        catch (Exception e)
        {
            if (silent) File.WriteAllText(Path.Combine(Path.GetTempPath(), "suat-setup-error.txt"), e.ToString());
            else MessageBox.Show(e.Message, App, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    /// Where Suat already is, else the drive with the most room: the engine and its shader cache are large.
    static string DefaultFolder()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(Key)) if (key?.GetValue("InstallLocation") is string old && Directory.Exists(old)) return old;
        var drive = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).OrderByDescending(d => d.AvailableFreeSpace).First();
        return string.Equals(drive.Name, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", App) : Path.Combine(drive.Name, App);
    }

    static long Payload(FileStream f, out long start)
    {
        var tail = new byte[16]; f.Seek(-16, SeekOrigin.End); f.Read(tail, 0, 16);
        if (Encoding.ASCII.GetString(tail, 8, 8) != Magic) throw new InvalidOperationException("This setup file is incomplete.");
        long size = BitConverter.ToInt64(tail, 0); start = f.Length - 16 - size;
        return size;
    }

    static void RequireClosed(string folder)
    {
        foreach (var name in new[] { "Suat", "vodka" })
            foreach (var p in Process.GetProcessesByName(name))
                using (p) { string at = null; try { at = p.MainModule.FileName; } catch (Exception) { } if (at != null && at.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Suat or the game is open. Close it, then try again."); }
    }

    public static void Install(string folder, bool desktop, Action<int> progress)
    {
        folder = Path.GetFullPath(folder).TrimEnd('\\');
        if (folder.Length <= 2) throw new InvalidOperationException("Choose a folder, not a whole drive.");
        RequireClosed(folder);
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any() && !File.Exists(Path.Combine(folder, List))) throw new InvalidOperationException("That folder already holds other files. Choose an empty or new folder.");
        using (var f = new FileStream(Self, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
        {
            long size = Payload(f, out long start);
            using (var zip = new ZipArchive(new Part(f, start, size), ZipArchiveMode.Read))
            {
                long total = zip.Entries.Sum(e => e.Length), done = 0;
                if (new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace < total + (1L << 30)) throw new InvalidOperationException("There is not enough free space on that drive.");
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, List), zip.Entries.Where(e => e.Name != "").Select(e => e.FullName.Replace('/', '\\')));
                var buffer = new byte[1 << 20];
                foreach (var e in zip.Entries)
                {
                    var to = Path.GetFullPath(Path.Combine(folder, e.FullName));
                    if (!to.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Bad path in the setup file.");
                    if (e.Name == "") { Directory.CreateDirectory(to); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (File.Exists(to)) File.SetAttributes(to, FileAttributes.Normal);
                    using (var from = e.Open()) using (var o = File.Create(to))
                        for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0;) { o.Write(buffer, 0, n); done += n; progress?.Invoke((int)(done * 100 / total)); }
                }
            }
            // The uninstaller is this program without the zip.
            var uninstaller = Path.Combine(folder, "Uninstall.exe"); var head = new byte[start]; f.Position = 0; for (int at = 0, n; at < head.Length && (n = f.Read(head, at, head.Length - at)) > 0;) at += n;
            File.WriteAllBytes(uninstaller, head);
            var exe = Path.Combine(folder, "Suat.exe");
            Link(MenuLink, exe, folder); if (desktop) Link(DesktopLink, exe, folder);
            using (var key = Registry.CurrentUser.CreateSubKey(Key))
            {
                key.SetValue("DisplayName", App); key.SetValue("DisplayVersion", "2.0.0"); key.SetValue("Publisher", App); key.SetValue("DisplayIcon", exe); key.SetValue("InstallLocation", folder);
                key.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall"); key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /uninstall /S");
                key.SetValue("EstimatedSize", 1130000, RegistryValueKind.DWord); key.SetValue("NoModify", 1, RegistryValueKind.DWord); key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
    }

    static void Link(string at, string exe, string folder)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell"); var shell = Activator.CreateInstance(type);
        object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { at }); var t = link.GetType();
        void Set(string n, string v) => t.InvokeMember(n, BindingFlags.SetProperty, null, link, new object[] { v });
        Set("TargetPath", exe); Set("WorkingDirectory", folder); Set("Description", "Suat game launcher"); t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    static int Uninstall(bool silent, bool all)
    {
        var folder = Path.GetDirectoryName(Self);
        if (!File.Exists(Path.Combine(folder, List))) throw new InvalidOperationException("This is not a Suat folder.");
        if (!silent)
        {
            var a = MessageBox.Show("Remove Suat?\n\nYes: remove it, but keep your saves, backups, settings and mods.\nNo: remove everything, including your saves and backups in Suat. This can't be undone.\nCancel: keep Suat.", App, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (a == DialogResult.Cancel) return 2;
            all = a == DialogResult.No;
            if (all && MessageBox.Show("Permanently delete your saves and backups in Suat too?", App, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return 2;
        }
        RequireClosed(folder);
        foreach (var rel in File.ReadAllLines(Path.Combine(folder, List)))
        {
            var f = Path.GetFullPath(Path.Combine(folder, rel));
            if (f.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(f)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        }
        foreach (var d in all ? new[] { "webview", "logs", "cache", "ui", "licenses", "engine", "data", "backups" } : new[] { "webview", "logs", "cache", "ui", "licenses" })
            if (Directory.Exists(Path.Combine(folder, d))) Directory.Delete(Path.Combine(folder, d), true);
        if (all) File.Delete(Path.Combine(folder, "suat.json"));
        if (all) File.Delete(Path.Combine(folder, List));
        if (Directory.Exists(Path.Combine(folder, "engine"))) Prune(Path.Combine(folder, "engine"));
        File.Delete(MenuLink); File.Delete(DesktopLink);
        Registry.CurrentUser.DeleteSubKeyTree(Key, false);
        if (!silent) MessageBox.Show(all ? "Suat has been removed." : "Suat has been removed. Your saves, backups, settings and mods are still in " + folder + ".", App, MessageBoxButtons.OK, MessageBoxIcon.Information);
        // A running program can't delete itself, so a hidden prompt does. rmdir only removes an empty folder.
        Process.Start(new ProcessStartInfo("cmd.exe", "/d /c \"ping -n 3 127.0.0.1 >nul & del \"" + Self + "\" & rmdir \"" + folder + "\"\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return 0;
    }
    static void Prune(string dir) { foreach (var d in Directory.GetDirectories(dir)) Prune(d); if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
}

/// A read-only window onto part of a file.
sealed class Part : Stream
{
    readonly Stream s; readonly long start, size; long at;
    public Part(Stream s, long start, long size) { this.s = s; this.start = start; this.size = size; }
    public override int Read(byte[] b, int o, int n) { n = (int)Math.Min(n, size - at); if (n <= 0) return 0; s.Position = start + at; n = s.Read(b, o, n); at += n; return n; }
    public override long Seek(long o, SeekOrigin w) => at = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? at + o : size + o;
    public override long Position { get => at; set => at = value; }
    public override long Length => size;
    public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false;
    public override void Flush() { } public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
}

sealed class SetupForm : Form
{
    public SetupForm(string folder)
    {
        Color back = Color.FromArgb(23, 25, 26), panel = Color.FromArgb(38, 43, 44), text = Color.FromArgb(244, 246, 241), dim = Color.FromArgb(168, 177, 174), sign = Color.FromArgb(0, 106, 74);
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
        Text = "Suat Setup"; Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); Font = new Font("Bahnschrift", 10.5f); BackColor = back; DoubleBuffered = true; ForeColor = text;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(560, 316);
        // The green sign at the top, with its painted line.
        Paint += (s, e) => { var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float k = ClientSize.Width / 560f; using (var b = new SolidBrush(sign)) using (var o = Round(12 * k, 12 * k, 536 * k, 82 * k, 12 * k)) g.FillPath(b, o); using (var w = new Pen(Color.White, 2.2f * k)) using (var o = Round(17.5f * k, 17.5f * k, 525 * k, 71 * k, 8 * k)) g.DrawPath(w, o); };
        var title = new Label { Text = "Install Suat", Font = new Font("Bahnschrift SemiBold", 19), ForeColor = Color.White, BackColor = sign, AutoSize = true, Location = new Point(28, 25) };
        var about = new Label { Text = "Uses about 1.1 GB, plus up to 20 GB later for the shader cache.", ForeColor = Color.White, BackColor = sign, AutoSize = true, Location = new Point(31, 61) };
        var where = new Label { Text = "Install to", AutoSize = true, Location = new Point(23, 110) };
        var path = new TextBox { Text = folder, Location = new Point(26, 135), Width = 410, BackColor = panel, ForeColor = text, BorderStyle = BorderStyle.FixedSingle };
        var browse = Make("Browse", panel, text, new Rectangle(446, 132, 90, 31));
        var desktop = new CheckBox { Text = "Add a desktop shortcut", Checked = true, AutoSize = true, Location = new Point(26, 176) };
        var status = new Label { ForeColor = dim, Location = new Point(23, 208), Size = new Size(513, 24) };
        var bar = new ProgressBar { Location = new Point(26, 236), Size = new Size(510, 8), Visible = false };
        var install = Make("Install", sign, Color.White, new Rectangle(416, 262, 120, 38));
        bool done = false, busy = false;
        browse.Click += (s, e) => { using (var d = new FolderBrowserDialog { Description = "Suat gets its own folder inside the one you choose." }) if (d.ShowDialog(this) == DialogResult.OK) path.Text = Path.Combine(d.SelectedPath, "Suat"); };
        FormClosing += (s, e) => { if (busy) e.Cancel = true; };
        install.Click += async (s, e) =>
        {
            if (done) { Process.Start(new ProcessStartInfo(Path.Combine(path.Text, "Suat.exe")) { WorkingDirectory = path.Text }); Close(); return; }
            busy = true; install.Enabled = path.Enabled = browse.Enabled = desktop.Enabled = false; bar.Visible = true; status.Text = "Installing…";
            string to = path.Text; bool link = desktop.Checked; int shown = -1;
            try { await Task.Run(() => Setup.Install(to, link, p => { if (p != shown) { shown = p; BeginInvoke((Action)(() => bar.Value = Math.Min(100, p))); } })); done = true; title.Text = "Suat is installed"; status.Text = "To remove it later, use Windows Settings > Apps."; bar.Visible = false; install.Text = "Open"; }
            catch (Exception x) { MessageBox.Show(this, x.Message, "Suat", MessageBoxButtons.OK, MessageBoxIcon.Warning); status.Text = ""; bar.Visible = false; path.Enabled = browse.Enabled = desktop.Enabled = true; }
            busy = false; install.Enabled = true;
        };
        AcceptButton = install; Controls.AddRange(new Control[] { title, about, where, path, browse, desktop, status, bar, install }); ActiveControl = install;
    }
    static System.Drawing.Drawing2D.GraphicsPath Round(float x, float y, float w, float h, float r) { var p = new System.Drawing.Drawing2D.GraphicsPath(); p.AddArc(x, y, 2 * r, 2 * r, 180, 90); p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90); p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90); p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90); p.CloseFigure(); return p; }
    static Button Make(string t, Color back, Color fore, Rectangle at) { var b = new Button { Text = t, BackColor = back, ForeColor = fore, Bounds = at, FlatStyle = FlatStyle.Flat }; b.FlatAppearance.BorderSize = 0; return b; }
}
