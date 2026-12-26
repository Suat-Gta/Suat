using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Suat
{
    using Map = Dictionary<string, object>;

    /// Everything the window can ask for. All of Suat's files live under Root.
    public sealed class Api
    {
        const string Title = "7952987A";
        public readonly string Root;
        public Action<string, object> Event = (n, d) => { };
        public Form Window;
        readonly Engine engine;
        readonly Parts parts;
        readonly object gate = new object();
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        Map state;

        public Api(string root)
        {
            Root = root;
            engine = new Engine(root) { Event = (n, d) => { if (n == "stopped") Window?.BeginInvoke((Action)Back); Event(n, d); }, Played = s => { lock (gate) { state["playSeconds"] = Convert.ToDouble(state["playSeconds"]) + s; state["lastPlayed"] = DateTime.Now.ToString("s"); SaveState(); } } };
            parts = new Parts(engine.Dir);
            state = File.Exists(StateFile) ? json.Deserialize<Map>(File.ReadAllText(StateFile)) : new Map();
            foreach (var kv in new Map { ["game"] = "", ["cache"] = "", ["launch"] = new Map(), ["profiles"] = new Map(), ["playSeconds"] = 0.0, ["lastPlayed"] = "", ["welcomed"] = false })
                if (!state.ContainsKey(kv.Key) || state[kv.Key] == null) state[kv.Key] = kv.Value;
            foreach (var kv in Defaults) if (!Launch.ContainsKey(kv.Key)) Launch[kv.Key] = kv.Value;
        }

        static readonly Map Defaults = new Map
        {
            ["console"] = "series-x", ["resolution"] = "default", ["skipIntro"] = true, ["streamBudget"] = "", ["cardBudget"] = "", ["keptMipsMb"] = "", ["dlssPreset"] = "default", ["rrPreset"] = "auto",
            ["dlssInt8"] = "off", ["mipBias"] = "", ["subrenderWorkers"] = "0", ["lazyPipelines"] = false, ["prepareMode"] = "full", ["hidePipelineBanner"] = false, ["autoMinimize"] = true, ["gameLanguage"] = "auto",
            ["ultrawide"] = false, ["disableNativeMods"] = false, ["noLetterbox"] = false, ["allowTearing"] = true, ["vsync"] = false, ["asyncCompute"] = true, ["steadierSound"] = false, ["weatherFix"] = false, ["rainFix"] = true,
            ["gpuCrashDiagnostics"] = false, ["dsInput"] = "auto", ["dsTriggers"] = true, ["dsTriggerStrength"] = "strong", ["dsLightbar"] = "dynamic", ["dsHaptics"] = true, ["dstorageCacheGb"] = "", ["useMfgUnlocker"] = true, ["customEnv"] = "",
        };

        string StateFile => Path.Combine(Root, "suat.json");
        string Data => Path.Combine(Root, "data");
        string TitleDir => Path.Combine(Data, Title);
        string Saves => Path.Combine(TitleDir, "saves");
        string SettingsIni => Path.Combine(TitleDir, "settings.ini");
        string Bindings => Path.Combine(Data, "bindings.ini");
        string Backups => Path.Combine(Root, "backups");
        string Cache => (string)state["cache"] != "" ? (string)state["cache"] : Path.Combine(Root, "cache");
        Map Launch => (Map)state["launch"];
        void SaveState() { lock (gate) Files.Write(StateFile, json.Serialize(state)); }
        void Back() { if (Window.WindowState == FormWindowState.Minimized) Window.WindowState = FormWindowState.Normal; }

        public static bool NeedsWindow(string method) => method == "pickGame" || method == "pickCache" || method == "pickParts" || method == "play" || method == "open";

        public object Call(string method, Map a)
        {
            string S(string k) => a != null && a.TryGetValue(k, out var v) && v != null ? Convert.ToString(v) : "";
            switch (method)
            {
                case "state": return State();
                case "health": return Health();
                case "log": return engine.Log.Reverse().Take(500).Reverse().ToArray();
                case "setLaunch": lock (gate) { foreach (var kv in (Map)a["values"]) { if (!Defaults.ContainsKey(kv.Key)) throw new InvalidOperationException("Unknown option " + kv.Key); Launch[kv.Key] = kv.Value; } SaveState(); } return null;
                case "setSettings": SaveSettings((Map)a["values"]); return Ini.Read(SettingsIni);
                case "setBindings": Ini.Save(Bindings, ((Map)a["values"]).ToDictionary(k => k.Key, k => (string)k.Value), null); return Ini.Read(Bindings);
                case "resetBindings": if (File.Exists(Bindings)) { File.Copy(Bindings, Bindings + ".bak", true); File.Delete(Bindings); } Defaults_(); return Ini.Read(Bindings);
                case "saveProfile": lock (gate) { ((Map)state["profiles"])[Name(S("name"))] = new Map { ["launch"] = new Map(Launch), ["settings"] = Ini.Read(SettingsIni).ToDictionary(k => k.Key, k => (object)k.Value) }; SaveState(); } return null;
                case "deleteProfile": lock (gate) { ((Map)state["profiles"]).Remove(S("name")); SaveState(); } return null;
                case "applyProfile": ApplyProfile(S("name")); return null;
                case "setup": Closed(); Setup(S("name")); return null;
                case "resetSettings": lock (gate) { SaveSettings(Ini.Read(SettingsIni).Keys.ToDictionary(k => k, k => (object)null)); Forget(); } return null;
                case "welcomed": lock (gate) { state["welcomed"] = true; SaveState(); } return null;
                case "pickGame": return PickGame();
                case "pickCache": return PickCache();
                case "pickParts": return PickParts();
                case "addParts": Closed(); parts.Add(S("from"), t => Event("progress", t)); return null;
                case "open": return Open(S("what"));
                case "play": return Start("play");
                case "prepare": return Start("prepare");
                case "stop": engine.Cancel(); return null;
                case "nvprofile": return NvProfile();
                case "saves": return ListSaves();
                case "backups": return ListBackups();
                case "backup": return Backup("manual");
                case "restore": Restore(S("name")); return null;
                case "deleteBackup": Directory.Delete(BackupDir(S("name")), true); return null;
                case "readSaves": return ReadSaves();
                case "writeSaves": return WriteSaves((object[])a["files"]);
                case "mods": return ListMods();
                case "toggleMod": ToggleMod(S("path"), (bool)a["on"]); return null;
                case "findVodka": return FindVodka();
                case "import": return Import(a);
#if DEV
                case "plan": return Plan(S("kind"));
                case "dry": { var i = engine.Command("play", Launch, (string)state["game"], Data, Cache, Bindings, Ini.Read(SettingsIni)); i.Arguments = i.Arguments.Replace("--execute ", ""); engine.Start("play", i); return null; }
#endif
                default: throw new InvalidOperationException("Unknown request " + method);
            }
        }

        void Closed() { if (engine.Running) throw new InvalidOperationException("Close the game first."); }
        static string Name(string n) { n = n.Trim(); if (n == "" || n.Length > 40) throw new InvalidOperationException("Give it a name of up to 40 characters."); return n; }

        object State()
        {
            Defaults_();
            return new Map
            {
                ["root"] = Root, ["game"] = state["game"], ["gameOk"] = GameOk, ["cache"] = Cache, ["launch"] = Launch, ["settings"] = Ini.Read(SettingsIni), ["bindings"] = Ini.Read(Bindings), ["profiles"] = ((Map)state["profiles"]).Keys.ToArray(),
                ["playSeconds"] = state["playSeconds"], ["lastPlayed"] = state["lastPlayed"], ["welcomed"] = state["welcomed"], ["setup"] = Current, ["running"] = engine.Running ? engine.Kind ?? "play" : null, ["engine"] = engine.Present, ["parts"] = parts.Complete, ["editor"] = File.Exists(Path.Combine(Root, "ui", "editor", "index.html")), ["gpu"] = Engine.Gpu(), ["screen"] = Screens.Primary(),
            };
        }
        bool GameOk => (string)state["game"] != "" && File.Exists(Path.Combine((string)state["game"], Engine.GameExe));

        static readonly HashSet<string> Picture = new HashSet<string>(("display_mode hdr hdr_peak_brightness hdr_black_level hdr_brightness hdr_paper_white frame_rate frame_pacing upscaler upscaler_mode upscaler_sharpening upscaler_sharpener ray_reconstruction raw_reflections neural_rendering " +
            "neural_rendering_scale neural_rendering_passes neural_rendering_style neural_rendering_strength neural_rendering_detail neural_rendering_local_tone neural_rendering_skin_detail neural_rendering_auto_mask neural_rendering_preset frame_generation frame_generator reflex frame_warp " +
            "frame_warp_reach texture_detail texture_sharpness anisotropic_filtering full_reflections depth_of_field first_person first_person_fov color_filter vignette aim_vignette dark_edges heat_haze draw_scale crowd_density traffic_density scaling_mode taa motion_blur motion_blur_limit " +
            "motion_blur_scale gamma sync_interval rain_fix menu_key first_person_key perf_overlay panel_scale panel_key perf_alerts panel_position overlay_opacity left_stick_sensitivity left_stick_curve right_stick_sensitivity right_stick_curve").Split(' '));
        void SaveSettings(Map values)
        {
            foreach (var kv in values) if (!Regex.IsMatch(kv.Key, "^[a-z0-9_]+$") || kv.Value != null && !Regex.IsMatch((string)kv.Value, @"^[A-Za-z0-9 .%/\-]+$")) throw new InvalidOperationException("Invalid value for " + kv.Key);
            Ini.Save(SettingsIni, values.ToDictionary(k => k.Key, k => (string)k.Value), k => Picture.Contains(k) ? "picture" : "untested");
        }
        /// Ready-made setups, measured in busy city streets without DLSS or frame generation
        /// (ray reconstruction and raw reflections need DLSS, so they go off with it).
        static readonly Dictionary<string, Map> Setups = new Dictionary<string, Map>
        {
            ["balanced"] = Without(new Map { ["draw_scale"] = "80%", ["crowd_density"] = "75%", ["traffic_density"] = "65%", ["local_shadow_quality"] = "high", ["frame_rate"] = "40", ["frame_pacing"] = "on" }),
            ["fastest"] = Without(new Map { ["draw_scale"] = "60%", ["crowd_density"] = "50%", ["traffic_density"] = "50%", ["local_shadow_quality"] = "high", ["global_illumination_quality"] = "low" }),
        };
        static Map Without(Map m) { foreach (var k in "upscaler frame_generation ray_reconstruction raw_reflections neural_rendering reflex".Split(' ')) m[k] = "off"; return m; }
        /// The person's own values while a setup is on (null for one left at its default), else null.
        Map Mine => state.TryGetValue("mine", out var v) ? v as Map : null;
        string Current => Mine == null ? "own" : state.TryGetValue("setup", out var v) && v != null ? (string)v : "fastest"; // 1.2.0 had only Fastest
        void Forget() { state.Remove("setup"); if (state.Remove("mine")) SaveState(); }
        void Setup(string name)
        {
            lock (gate)
            {
                if (name != "own" && !Setups.ContainsKey(name)) throw new InvalidOperationException("Unknown setup " + name);
                if (name == Current) return;
                if (Mine != null) { SaveSettings(Mine); Forget(); }
                if (name == "own") return;
                var now = Ini.Read(SettingsIni);
                double Number(string v) => double.TryParse(v.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : double.MaxValue;
                // Nothing gets heavier than it was: a lower number stays, and local shadows only come down from ultra.
                var set = Setups[name].Where(f => { now.TryGetValue(f.Key, out var v); return f.Key == "local_shadow_quality" ? v == "ultra" : v == null || Number((string)f.Value) == double.MaxValue || Number(v) > Number((string)f.Value); }).ToDictionary(f => f.Key, f => f.Value);
                // Kept on disk before anything changes, so there is always a way back.
                state["mine"] = set.Keys.ToDictionary(k => k, k => now.TryGetValue(k, out var v) ? (object)v : null); state["setup"] = name; SaveState();
                try { SaveSettings(set); } catch { Forget(); throw; }
            }
        }
        void ApplyProfile(string name)
        {
            lock (gate)
            {
                var p = (Map)((Map)state["profiles"])[name]; var to = (Map)p["settings"];
                var all = Ini.Read(SettingsIni).Keys.ToDictionary(k => k, k => (object)null);
                foreach (var kv in to) all[kv.Key] = kv.Value;
                SaveSettings(all);
                foreach (var kv in (Map)p["launch"]) if (Defaults.ContainsKey(kv.Key)) Launch[kv.Key] = kv.Value;
                state.Remove("mine"); SaveState();
            }
        }

        void Defaults_()
        {
            if (File.Exists(Bindings)) return;
            Files.Write(Bindings, "# Suat keyboard and mouse controls. Separate several keys with commas.\r\n" + string.Join("\r\n", ("Enabled=1 Sensitivity=0.135 NativeAim=1 AimSensitivity=0.0015 InvertY=0 MenuMouse=1 Prompts=auto KeyboardDriving=1 VehicleAutoCenter=auto NativeActions=1 WheelWeaponSwitch=1 SprintMode=tap MoveUp=W MoveDown=S MoveLeft=A MoveRight=D Sprint=none RT=Mouse1 LT=Mouse2 A=Shift,Enter " +
                "B=R,Backspace X=Space,X Y=F LB=Tab RB=Q,Mouse5 LS=Ctrl RS=C,Mouse3 Menu=Esc View=V DpadUp=Up DpadDown=Down DpadLeft=Left DpadRight=E,Right Headlights=H QuickThrow=G SwitchShoulder=X Dive=Ctrl VehicleAim=Mouse2 Handbrake=Space AircraftYawLeft=Q AircraftYawRight=E Focus=CapsLock,Mouse4 RightStickMouse=Alt " +
                "LookUp=I LookDown=K LookLeft=J LookRight=L").Split(' ').Select(x => x.Replace("=", " = ").Replace(",", ", "))) + "\r\n");
        }

        object Start(string kind)
        {
            engine.Start(kind, engine.Command(kind, Launch, (string)state["game"], Data, Cache, Bindings, Ini.Read(SettingsIni)));
            if (kind == "play" && Launch["autoMinimize"] is bool m && m) Window.WindowState = FormWindowState.Minimized;
            return null;
        }
        /// The plan Play would use, for tests: nothing is started.
        public Map Plan(string kind) { var i = engine.Command(kind, Launch, (string)state["game"], Data, Cache, Bindings, Ini.Read(SettingsIni)); return new Map { ["args"] = i.Arguments, ["env"] = i.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("larp_", StringComparison.OrdinalIgnoreCase)).OrderBy(k => k).ToDictionary(k => k.ToUpperInvariant(), k => (object)i.EnvironmentVariables[k]) }; }

        object NvProfile()
        {
            Closed();
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(engine.Dir, "vodka.exe"), "nvprofile") { WorkingDirectory = engine.Dir, UseShellExecute = false, CreateNoWindow = true }))
            {
                p.WaitForExit();
                if (p.ExitCode == 0) return "The NVIDIA shader profile is set.";
                if (p.ExitCode == 3) throw new InvalidOperationException("No NVIDIA driver settings were found.");
                if (p.ExitCode != 2) throw new InvalidOperationException("The driver refused the change.");
            }
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(engine.Dir, "vodka.exe"), "nvprofile") { WorkingDirectory = engine.Dir, UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) { p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException("The driver refused the change."); }
            return "The NVIDIA shader profile is set.";
        }

        object PickGame()
        {
            using (var d = new OpenFileDialog { Title = "Find " + Engine.GameExe + " in your game folder", Filter = Engine.GameExe + "|" + Engine.GameExe, InitialDirectory = (string)state["game"] })
                if (d.ShowDialog(Window) == DialogResult.OK) lock (gate) { state["game"] = Path.GetDirectoryName(d.FileName); SaveState(); }
            return state["game"];
        }
        object PickCache()
        {
            Closed();
            using (var d = new FolderBrowserDialog { Description = "Choose where to keep the shader cache. Suat makes a folder of its own there." })
                if (d.ShowDialog(Window) == DialogResult.OK) lock (gate) { state["cache"] = Path.Combine(d.SelectedPath, "SuatCache"); SaveState(); }
            return Cache;
        }
        object PickParts()
        {
            string found = null; try { found = FindVodka()?["exe"] as string; } catch (Exception) { } // only a suggestion
            using (var d = new FolderBrowserDialog { Description = "Choose the folder of your VODKA 0.9.1 (with vodka.exe in it).", ShowNewFolderButton = false, SelectedPath = string.IsNullOrEmpty(found) ? "" : Path.GetDirectoryName(found) })
                return d.ShowDialog(Window) == DialogResult.OK ? d.SelectedPath : null;
        }
        object Open(string what)
        {
            var dirs = new Dictionary<string, string> { ["game"] = (string)state["game"], ["saves"] = Saves, ["backups"] = Backups, ["mods"] = Path.Combine(engine.Dir, "mods"), ["plugins"] = Path.Combine(engine.Dir, "plugins"), ["scripts"] = Path.Combine(engine.Dir, "scripts"), ["logs"] = Path.Combine(Root, "logs"), ["root"] = Root, ["licenses"] = Path.Combine(Root, "licenses") };
            if (!dirs.TryGetValue(what, out var dir) || dir == "") return null;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = false })?.Dispose();
            return null;
        }

        object Health()
        {
            var list = new List<Map>();
            void Add(string level, string title, string text) => list.Add(new Map { ["level"] = level, ["title"] = title, ["text"] = text });
            if (engine.Present && !parts.Complete) Add("bad", "Engine", "Some files are still missing. Add them from your VODKA 0.9.1 on the Play page."); else if (engine.Present) Add("ok", "Engine", "Installed in " + engine.Dir); else Add("bad", "Engine", "Missing. Run the Suat setup again.");
            if (GameOk) Add("ok", "Game files", (string)state["game"]); else Add("bad", "Game files", "Choose the folder that contains " + Engine.GameExe + ".");
            var gpu = Engine.Gpu(); Add(gpu.Contains("RTX") || Regex.IsMatch(gpu, "RX [6-9]") ? "ok" : "warn", "Graphics card", gpu == "" ? "Not recognised" : gpu);
            foreach (var g in new[] { ("Shader cache drive", Cache, 16L, "Below 16 GB the engine stops saving its streaming cache, which can cause stutter."), ("Windows drive", Environment.GetFolderPath(Environment.SpecialFolder.Windows), 15L, "Windows and the graphics driver need room here for their own caches.") })
            {
                var drive = new DriveInfo(Path.GetPathRoot(g.Item2)); long free = drive.AvailableFreeSpace >> 30;
                Add(free >= g.Item3 ? "ok" : "warn", g.Item1, $"{drive.Name.TrimEnd('\\')} has {free} GB free." + (free >= g.Item3 ? "" : " " + g.Item4));
            }
            if (Engine.OtherVodkaRunning(Path.Combine(engine.Dir, "vodka.exe"))) Add("warn", "Another Vodka is running", "Close it before you press Play.");
            return new Map { ["checks"] = list, ["cacheBytes"] = Files.Size(Cache), ["log"] = engine.LogFile };
        }

        // Saves. A container is <name>~<16 hex>\vN\{0,1,blobs,manifest}; the engine reads the highest N.
        static readonly Regex SaveFile = new Regex(@"^(?:[^/]+/)*[^/]+~[0-9A-Fa-f]{16}/v\d+/(?:0|1|manifest)$");
        object ListSaves()
        {
            var found = new List<Map>();
            if (Directory.Exists(Saves))
                foreach (var dir in Directory.GetDirectories(Saves, "*~*", SearchOption.AllDirectories))
                {
                    var v = Directory.GetDirectories(dir, "v*").OrderByDescending(d => int.TryParse(Path.GetFileName(d).Substring(1), out var n) ? n : -1).FirstOrDefault();
                    if (v == null || !File.Exists(Path.Combine(v, "0"))) continue;
                    var b = File.ReadAllBytes(Path.Combine(v, "0"));
                    if (b.Length < 0x170 || Encoding.ASCII.GetString(b, 0, 4) != "ASAV" || BitConverter.ToUInt32(b, 8) != 1) continue;
                    var label = Encoding.Unicode.GetString(b, 0x28, 0x100); int end = label.IndexOf('\0'); if (end >= 0) label = label.Substring(0, end);
                    var slot = Path.GetFileName(dir).Split('~')[0];
                    found.Add(new Map { ["slot"] = slot, ["label"] = label, ["time"] = (double)BitConverter.ToUInt32(b, 0x20), ["completion"] = (double)BitConverter.ToSingle(b, 0x158), ["auto"] = label.StartsWith("(Autosave)"), ["bytes"] = b.Length });
                }
            return found.OrderByDescending(m => (double)m["time"]).ToList();
        }
        object ReadSaves()
        {
            Closed();
            if (!Directory.Exists(Saves)) throw new InvalidOperationException("There are no saves yet.");
            int skip = Saves.Length + 1;
            return Directory.GetFiles(Saves, "*", SearchOption.AllDirectories).Select(f => new { f, rel = f.Substring(skip).Replace('\\', '/') }).Where(x => SaveFile.IsMatch(x.rel))
                .Select(x => new Map { ["path"] = x.rel, ["data"] = Convert.ToBase64String(File.ReadAllBytes(x.f)) }).ToList();
        }
        object WriteSaves(object[] files)
        {
            Closed();
            var todo = files.Cast<Map>().Select(f => new { rel = (string)f["path"], data = Convert.FromBase64String((string)f["data"]) }).ToList();
            foreach (var f in todo) if (!SaveFile.IsMatch(f.rel) || !File.Exists(Files.Inside(Saves, f.rel))) throw new InvalidOperationException("Unexpected save file " + f.rel);
            var name = (string)Backup("before edit");
            try
            {
                foreach (var f in todo) Files.Write(Files.Inside(Saves, f.rel), f.data);
                foreach (var f in todo) if (!File.ReadAllBytes(Files.Inside(Saves, f.rel)).SequenceEqual(f.data)) throw new IOException(f.rel + " did not read back correctly.");
            }
            catch (Exception e) { Swap(BackupDir(name)); throw new IOException("The save could not be written, so the old one was put back. " + e.Message); }
            return name;
        }

        string BackupDir(string name) { var d = Files.Inside(Backups, name); if (Path.GetDirectoryName(d) != Path.GetFullPath(Backups).TrimEnd('\\') || !Directory.Exists(d)) throw new InvalidOperationException("That backup no longer exists."); return d; }
        object ListBackups() => !Directory.Exists(Backups) ? new List<Map>() : new DirectoryInfo(Backups).GetDirectories().OrderByDescending(d => d.Name).Select(d => new Map { ["name"] = d.Name, ["bytes"] = Files.Size(d.FullName) }).ToList();
        object Backup(string why)
        {
            lock (gate)
            {
                if (!Directory.Exists(Saves)) throw new InvalidOperationException("There are no saves yet.");
                var name = DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + " " + why; var to = Path.Combine(Backups, name);
                for (int n = 2; Directory.Exists(to); n++) to = Path.Combine(Backups, name + " " + n);
                var temp = to + ".partial"; Files.Copy(Saves, temp); Directory.Move(temp, to);
                return Path.GetFileName(to);
            }
        }
        void Restore(string name) { Closed(); var from = BackupDir(name); if (Directory.Exists(Saves)) Backup("before restore"); Swap(from); }
        void Swap(string from)
        {
            var next = Saves + ".next"; var old = Saves + ".old";
            foreach (var d in new[] { next, old }) if (Directory.Exists(d)) Directory.Delete(d, true);
            Files.Copy(from, next);
            if (Directory.Exists(Saves)) Directory.Move(Saves, old);
            Directory.Move(next, Saves);
            if (Directory.Exists(old)) Directory.Delete(old, true);
        }

        // Mods: .asi and .dll files in engine\mods and engine\plugins. Off moves a file into a .disabled folder beside it.
        object ListMods()
        {
            var list = new List<Map>();
            foreach (var folder in new[] { "mods", "plugins" })
                foreach (var on in new[] { true, false })
                {
                    var dir = Path.Combine(engine.Dir, folder, on ? "" : ".disabled"); if (!Directory.Exists(dir)) continue;
                    foreach (var f in new DirectoryInfo(dir).GetFiles().Where(f => f.Extension.Equals(".asi", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".dll", StringComparison.OrdinalIgnoreCase)))
                        list.Add(new Map { ["name"] = Path.GetFileNameWithoutExtension(f.Name), ["path"] = folder + "/" + f.Name, ["folder"] = folder, ["on"] = on, ["bytes"] = f.Length, ["loader"] = f.Name.Equals("ViceHook.dll", StringComparison.OrdinalIgnoreCase) });
                }
            return list.OrderBy(m => (string)m["path"], StringComparer.OrdinalIgnoreCase).ToList();
        }
        void ToggleMod(string path, bool on)
        {
            Closed();
            var m = Regex.Match(path, @"^(mods|plugins)/([^/\\:]+\.(?:asi|dll))$", RegexOptions.IgnoreCase); if (!m.Success) throw new InvalidOperationException("Unknown mod.");
            var dir = Path.Combine(engine.Dir, m.Groups[1].Value); var active = Path.Combine(dir, m.Groups[2].Value); var off = Path.Combine(dir, ".disabled", m.Groups[2].Value);
            Directory.CreateDirectory(Path.GetDirectoryName(off));
            var (from, to) = on ? (off, active) : (active, off);
            if (File.Exists(to)) throw new InvalidOperationException("A file with that name is already there: " + to);
            File.Move(from, to);
        }

        // Import: copies from an installed Vodka. Nothing there is changed.
        Map FindVodka()
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
            if (!File.Exists(file)) return null;
            var c = json.Deserialize<Map>(File.ReadAllText(file)); var p = (Map)c["paths"];
            string P(string k) => p.TryGetValue(k, out var v) ? v as string ?? "" : "";
            string data = Path.Combine(P("dataDir"), Title), exe = P("larpExe");
            return new Map { ["game"] = P("gameDir"), ["data"] = data, ["exe"] = exe, ["cache"] = P("cacheDir"), ["bindings"] = P("bindings"), ["launch"] = c["launch"], ["hasSaves"] = P("dataDir") != "" && Directory.Exists(Path.Combine(data, "saves")), ["hasMods"] = File.Exists(exe), ["cacheBytes"] = P("cacheDir") == "" ? 0 : Files.Size(P("cacheDir")) };
        }
        static readonly HashSet<string> EngineParts = new HashSet<string>("D3D12 dlss dlss-int8 dlss-nr-compat fsr licenses linux logs mfg shader-replace streamline xess LICENSE README.md CHANGELOG.md sdl3-license.txt SDL3.dll vodka.exe vodka-launcher.exe vodka-continued.exe vodka-continued-launcher.exe Uninstall.exe .vodka-install.lock vodka-portable.txt".Split(' '), StringComparer.OrdinalIgnoreCase);
        static bool Leftover(string name) => EngineParts.Contains(name) || Regex.IsMatch(name, @"(^backup-|-backup$|-removed-|^mods_disabled|\.bak(-\d+)?$|^RTX\d*MFG|\.log$)", RegexOptions.IgnoreCase);
        object Import(Map want)
        {
            Closed();
            var v = FindVodka() ?? throw new InvalidOperationException("No Vodka settings were found on this PC.");
            if (Engine.OtherVodkaRunning(Path.Combine(engine.Dir, "vodka.exe"))) throw new InvalidOperationException("Close Vodka and the game first, so the copy is complete.");
            bool W(string k) => want.TryGetValue(k, out var x) && x is bool b && b;
            var done = new List<string>();
            string data = (string)v["data"], game = (string)v["game"], src = Path.GetDirectoryName((string)v["exe"]);
            lock (gate)
            {
                if (game != "" && File.Exists(Path.Combine(game, Engine.GameExe))) { state["game"] = game; done.Add("game folder"); }
                if (W("settings"))
                {
                    Directory.CreateDirectory(TitleDir);
                    if (File.Exists(Path.Combine(data, "settings.ini"))) { File.Copy(Path.Combine(data, "settings.ini"), SettingsIni, true); state.Remove("mine"); }
                    var keys = new[] { (string)v["bindings"], Path.Combine(game == "" ? data : game, "bindings.ini"), Path.Combine(Path.GetDirectoryName(data), "bindings.ini") }.FirstOrDefault(f => f != "" && File.Exists(f));
                    if (keys != null) { File.Copy(keys, Bindings, true); File.SetAttributes(Bindings, FileAttributes.Normal); }
                    foreach (var kv in (Map)v["launch"]) if (Defaults.TryGetValue(kv.Key, out var d)) Launch[kv.Key] = d is bool ? kv.Value is bool ? kv.Value : d : kv.Value == null ? "" : Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture);
                    done.Add("settings and keys");
                }
                if (W("saves") && (bool)v["hasSaves"])
                {
                    if (Directory.Exists(Saves)) Backup("before import");
                    Directory.CreateDirectory(TitleDir); Swap(Path.Combine(data, "saves"));
                    foreach (var extra in new[] { "storage" }) if (Directory.Exists(Path.Combine(data, extra))) Files.Copy(Path.Combine(data, extra), Path.Combine(TitleDir, extra));
                    done.Add("saves");
                }
                if (W("mods") && (bool)v["hasMods"])
                {
                    foreach (var f in Directory.GetFileSystemEntries(src))
                    {
                        var name = Path.GetFileName(f); if (Leftover(name)) continue;
                        Event("progress", "Copying " + name);
                        if (Directory.Exists(f)) Files.Copy(f, Path.Combine(engine.Dir, name)); else { File.Copy(f, Path.Combine(engine.Dir, name), true); }
                    }
                    done.Add("mods");
                }
                if (W("cache") && Directory.Exists((string)v["cache"]))
                {
                    long total = Convert.ToInt64(v["cacheBytes"]), at = 0; int shown = -1;
                    if (new DriveInfo(Path.GetPathRoot(Cache)).AvailableFreeSpace < total + (16L << 30)) throw new InvalidOperationException("Everything else was copied, but there is not enough free space for the shader cache.");
                    Files.Copy((string)v["cache"], Cache, null, n => { at += n; int pc = total == 0 ? 100 : (int)(at * 100 / total); if (pc != shown) { shown = pc; Event("progress", $"Copying the shader cache: {pc}%"); } });
                    done.Add("shader cache");
                }
                state["welcomed"] = true; SaveState();
            }
            return done;
        }
    }
}
