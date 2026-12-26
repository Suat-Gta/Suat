using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;

namespace Suat
{
    /// Starts the engine in engine\. The variables and arguments follow the open-source Vodka launcher (GPL-3.0-or-later).
    sealed class Engine
    {
        public const string GameExe = "game_scarlett_master.exe";
        readonly string root, dir, exe, logFile;
        readonly LinkedList<string> log = new LinkedList<string>();
        Process process;
        public string Kind { get; private set; }
        public Action<string, object> Event;
        public Action<double> Played;

        public Engine(string root)
        {
            this.root = root; dir = Path.Combine(root, "engine"); exe = Path.Combine(dir, "vodka.exe"); logFile = Path.Combine(root, "logs", "engine.log");
        }
        public bool Present => File.Exists(exe);
        public string Dir => dir;
        public string LogFile => logFile;
        public string[] Log { get { lock (log) return log.ToArray(); } }

        public bool Running
        {
            get
            {
                if (process != null && !process.HasExited) return true;
                foreach (var p in Process.GetProcessesByName("vodka"))
                    using (p) try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return true; } catch (Exception) { }
                return false;
            }
        }
        public static bool OtherVodkaRunning(string own)
        {
            foreach (var name in new[] { "vodka", "vodka-continued" })
                foreach (var p in Process.GetProcessesByName(name))
                    using (p) try { if (!string.Equals(p.MainModule.FileName, own, StringComparison.OrdinalIgnoreCase)) return true; } catch (Exception) { return true; }
            return false;
        }

        static string gpu;
        public static string Gpu()
        {
            if (gpu != null) return gpu;
            var names = new List<string>();
            try { using (var q = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController")) foreach (var o in q.Get()) names.Add((string)o["Name"] ?? ""); } catch (ManagementException) { }
            return gpu = names.FirstOrDefault(n => n.Contains("NVIDIA")) ?? names.FirstOrDefault(n => Regex.IsMatch(n, @"RX \d|Arc")) ?? names.FirstOrDefault() ?? "";
        }
        static int RtxSeries() { var m = Regex.Match(Gpu(), @"RTX (\d)0\d\d"); return m.Success ? int.Parse(m.Groups[1].Value) * 10 : 0; }

        public ProcessStartInfo Command(string kind, Dictionary<string, object> o, string game, string data, string cache, string bindings, Dictionary<string, string> saved)
        {
            string S(string k) => o.TryGetValue(k, out var v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture).Trim() : "";
            bool B(string k) => S(k) == "True";
            bool play = kind == "play";
            if (!Present) throw new InvalidOperationException("The engine folder is missing. Run the Suat setup again.");
            if (string.IsNullOrEmpty(game) || !File.Exists(Path.Combine(game, GameExe))) throw new InvalidOperationException("Choose your game folder first (System page). It must contain " + GameExe + ".");
            Directory.CreateDirectory(data); Directory.CreateDirectory(Path.Combine(cache, "shaders"));

            var i = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            var e = i.EnvironmentVariables;
            foreach (var k in e.Keys.Cast<string>().Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToList()) e.Remove(k);
            string series = S("console") == "series-s" ? "series-s" : "series-x";
            bool nvidia = Gpu().Contains("NVIDIA");

            e["LARP_LOG"] = "info"; e["NO_COLOR"] = "1";
            e["LARP_GAME_DIR"] = game; e["LARP_CACHE_DIR"] = cache; e["LARP_DATA_DIR"] = data;
            e["LARP_SHADER_REPLACE"] = Path.Combine(dir, "shader-replace");
            e["LARP_DLSS_PATH"] = Path.Combine(dir, "dlss"); e["LARP_FSR_PATH"] = Path.Combine(dir, "fsr"); e["LARP_XESS_PATH"] = Path.Combine(dir, "xess");
            bool streamline = File.Exists(Path.Combine(dir, "streamline", "sl.interposer.dll"));
            if (streamline) e["LARP_STREAMLINE_DIR"] = Path.Combine(dir, "streamline");
            if (play) { e["LARP_MNK_BINDINGS"] = bindings; e["LARP_OVERLAY_THEME"] = "suat"; }

            string gen = saved.TryGetValue("frame_generator", out var g) ? g : "default", rate = saved.TryGetValue("frame_generation", out var r) ? r : "off";
            bool xess = gen == "xess" && rate != "off";
            if (play && xess) e["LARP_XESS_FG"] = rate.TrimEnd('x');
            string int8 = nvidia && S("dlssInt8") != "" ? S("dlssInt8") : "off";
            bool unlocker = false; int rtx = RtxSeries();
            if (streamline && !xess)
            {
                bool dlssGen = rate != "off" && (gen == "default" || gen == "dlss");
                if ((rtx == 20 || rtx == 30) && int8 != "off") e["LARP_DLSS_INT8_FG"] = "1";
                else unlocker = B("useMfgUnlocker") && dlssGen && (rtx == 20 || rtx == 30 || rtx == 40 && rate != "2x");
                var dll = Path.Combine(dir, "mfg", "MFGUnlocker.dll");
                if (unlocker && File.Exists(dll)) e["LARP_MFG_UNLOCKER"] = dll; else unlocker = false;
            }
            if (int8 != "off" && !unlocker) { e["LARP_DLSS_INT8"] = int8; e["LARP_DLSS_INT8_DIR"] = Path.Combine(dir, "dlss-int8"); }

            string res = S("resolution"); bool auto = res == "" || res == "default", ultra = B("ultrawide") && auto;
            if (!auto) e["LARP_RESOLUTION"] = res;
            else if (!ultra) { var size = Screens.Primary(); if (Resolutions.Contains(size)) e["LARP_RESOLUTION"] = size; }
            e["LARP_RT"] = "hardware"; e["LARP_ULTRAWIDE"] = ultra ? "1" : "0";
            if (B("disableNativeMods")) e["LARP_NO_MODS"] = "1";
            if (S("mipBias") != "") e["LARP_MIP_BIAS"] = S("mipBias");
            if (B("gpuCrashDiagnostics")) e["LARP_D3D12_DRED"] = "1";
            if (S("dsInput") == "native") { e["LARP_DUALSENSE"] = "native"; e["LARP_DS_SDL"] = "0"; }
            if (S("dsInput") == "sdl") { e["LARP_DUALSENSE"] = "auto"; e["LARP_DS_SDL"] = "1"; }

            if (play)
            {
                if (nvidia && S("rrPreset") != "" && S("rrPreset") != "auto") e["LARP_RR_PRESET"] = S("rrPreset");
                if (nvidia && S("dlssPreset") != "" && S("dlssPreset") != "default") e["LARP_DLSS_PRESET"] = S("dlssPreset");
                if (S("subrenderWorkers") != "" && S("subrenderWorkers") != "0") e["LARP_SUBRENDER_WORKERS"] = S("subrenderWorkers");
                e["LARP_LAZY_PIPELINES"] = B("lazyPipelines") ? "1" : "0";
                if (B("hidePipelineBanner")) e["LARP_HIDE_PIPELINE_BANNER"] = "1";
                if (S("gameLanguage") != "" && S("gameLanguage") != "auto") e["LARP_GAME_LANGUAGE"] = S("gameLanguage");
                if (B("noLetterbox")) e["LARP_NO_LETTERBOX"] = "1";
                if (!B("allowTearing")) e["LARP_NO_TEARING"] = "1";
                if (B("vsync")) e["LARP_VSYNC"] = "1";
                if (!B("asyncCompute")) e["LARP_ASYNC_COMPUTE"] = "0";
                if (B("steadierSound")) { e["LARP_AUDIO_BUFFER_MS"] = "150"; e["LARP_AUDIO_MMCSS"] = "1"; }
                if (B("weatherFix")) e["LARP_WEATHER_FIX"] = "1";
                e["LARP_RAIN_FIX"] = B("rainFix") ? "1" : "0";
                if (!B("dsTriggers")) e["LARP_DS_TRIGGERS"] = "0";
                if (!B("dsHaptics")) e["LARP_DS_HAPTICS"] = "0";
                if (S("dsTriggerStrength") != "") e["LARP_DS_TRIGGER_STRENGTH"] = S("dsTriggerStrength");
                if (S("dsLightbar") != "" && S("dsLightbar") != "dynamic") e["LARP_DS_LIGHTBAR"] = S("dsLightbar");
                if (S("keptMipsMb") != "") e["LARP_KEPT_MIPS_MB"] = S("keptMipsMb");
                if (S("dstorageCacheGb") != "") e["LARP_DSTORAGE_CACHE_GB"] = S("dstorageCacheGb");
            }
            foreach (var part in S("customEnv").Split(';').Select(p => p.Trim()).Where(p => p != ""))
            {
                var m = Regex.Match(part, @"^(LARP_[A-Za-z0-9_]+)\s*=\s*([^\x00-\x1f]+)$");
                if (!m.Success) throw new InvalidOperationException("Extra variables: write each as LARP_NAME=value, with a semicolon between two of them.");
                e[m.Groups[1].Value.ToUpperInvariant()] = m.Groups[2].Value.Trim();
            }

            var a = new List<string>();
            if (play)
            {
                a.AddRange(new[] { "run", Quote(Path.Combine(game, GameExe)), "--execute", "--console", series });
                foreach (var (flag, key) in new[] { ("--stream-budget", "streamBudget"), ("--card-budget", "cardBudget") })
                    if (S(key) != "") { if (!int.TryParse(S(key), out var mb) || mb < 512) throw new InvalidOperationException("Memory budgets are in MB and at least 512."); a.Add(flag); a.Add(mb.ToString()); }
                a.Add("--");
                if (B("skipIntro")) a.Add("-skipToIIS");
            }
            else
            {
                a.AddRange(new[] { "prepare-shaders", Quote(game), "--console", series });
                if (S("prepareMode") == "balanced") a.AddRange(new[] { "--prepare-mode", "balanced" }); else if (S("prepareMode") != "fast") a.Add("--pipelines");
            }
            i.Arguments = string.Join(" ", a);
            return i;
        }
        static string Quote(string s) => "\"" + s.TrimEnd('\\') + "\"";
        static readonly HashSet<string> Resolutions = new HashSet<string>("5120x2160 5120x1440 3840x2400 3840x2160 3840x1600 3840x1080 3440x1440 2880x1920 2880x1800 2560x1600 2560x1440 2560x1080 2160x1440 1920x1200 1920x1080 1680x1050 1600x1200 1600x900 1440x900 1280x800 1280x720".Split(' '));

        public void Start(string kind, ProcessStartInfo info)
        {
            if (Running) throw new InvalidOperationException("The game is already running.");
            if (OtherVodkaRunning(exe)) throw new InvalidOperationException("Another Vodka is running. Close it first.");
            Directory.CreateDirectory(Path.GetDirectoryName(logFile));
            if (File.Exists(logFile)) { var old = logFile + ".old"; File.Delete(old); File.Move(logFile, old); }
            lock (log) log.Clear();
            var file = new StreamWriter(logFile, false, new UTF8Encoding(false)) { AutoFlush = true };
            var began = DateTime.UtcNow; bool cancelled = false;
            void Line(string t) { if (t == null) return; lock (log) { log.AddLast(t); if (log.Count > 1500) log.RemoveFirst(); if (file.BaseStream != null) file.WriteLine(t); } Event?.Invoke("log", t); }
            var p = new Process { StartInfo = info, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => Line(e.Data); p.ErrorDataReceived += (s, e) => Line(e.Data);
            Cancel = () => { cancelled = true; try { p.Kill(); } catch (InvalidOperationException) { } };
            p.Exited += (s, e) =>
            {
                p.WaitForExit(); // lets the last output lines arrive
                int code = p.ExitCode; double seconds = (DateTime.UtcNow - began).TotalSeconds;
                lock (log) file.Dispose();
                if (kind == "play") Played?.Invoke(seconds);
                Kind = null;
                Event?.Invoke("stopped", new Dictionary<string, object> { ["kind"] = kind, ["code"] = code, ["cancelled"] = cancelled, ["seconds"] = seconds });
            };
            try { p.Start(); } catch { file.Dispose(); throw; }
            p.StandardInput.Close(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            process = p; Kind = kind;
            Event?.Invoke("started", kind);
        }
        public Action Cancel = () => { };
    }

    static class Screens
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int i);
        /// The main display in real pixels, whatever the Windows scaling.
        public static string Primary() { var dc = GetDC(IntPtr.Zero); try { return GetDeviceCaps(dc, 118) + "x" + GetDeviceCaps(dc, 117); } finally { ReleaseDC(IntPtr.Zero, dc); } }
    }
}
