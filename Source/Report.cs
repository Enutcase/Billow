using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Rendering;
namespace Billow
{
    // "Record 30 seconds" in the menu: frame times, what the smoke costs and the settings, as a text file a player can send. Does nothing until asked.
    class Report : MonoBehaviour
    {
        const float Watch = 27, Blink = 3; const int Windows = 6;   // seconds of plain recording, then smoke shown and hidden in turn
        public static Report now; public static string last, lastName; static readonly List<string> log = new List<string>(); static bool listening;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        float start, second; bool blinking, done; int vsync, cap; readonly List<float> all = new List<float>(), part = new List<float>(), cpu = new List<float>(), shown = new List<float>(), hidden = new List<float>(); readonly StringBuilder rows = new StringBuilder();
        static uint rays, over, steps; static float asked; static bool waiting; int window = -1, settle;
        public float Left => Mathf.Max(Watch + Blink - (Time.unscaledTime - start), 0);

        // Billow's own lines from the log, so that nobody has to search KSP.log
        public static void Listen()
        {
            if (listening) return; listening = true;
            Application.logMessageReceived += (text, stack, type) => { if (text == null || text.IndexOf("Billow", StringComparison.Ordinal) < 0 && (type != LogType.Exception || stack == null || stack.IndexOf("Billow.", StringComparison.Ordinal) < 0)) return; if (!text.StartsWith("[Billow]") && type != LogType.Exception && type != LogType.Error) return; if (log.Count < 60) log.Add(type + ": " + text + (type == LogType.Exception ? "\n" + stack : "")); };
        }
        public static void Begin() { if (now != null || !Core.Working) return; now = new GameObject("Billow report").AddComponent<Report>(); }
        void Awake() { start = second = Time.unscaledTime; vsync = QualitySettings.vSyncCount; cap = Application.targetFrameRate; rays = over = steps = 0; waiting = false; asked = 0; }

        // twice a second the shader counts its steps; the numbers come back a few frames later
        internal static bool Counting(Core c) { if (now == null || now.blinking || waiting || Time.unscaledTime - asked < 0.5f) return false; asked = Time.unscaledTime; return true; }
        internal static void Read(CommandBuffer cb, ComputeBuffer b) { waiting = true; cb.RequestAsyncReadback(b, r => { waiting = false; if (r.hasError) return; var d = r.GetData<uint>(); rays = d[0]; over = d[1]; steps = d[2]; }); }

        void Update()
        {
            if (done) return; var c = Core.me; if (c == null || !Core.Working) { Finish("the flight ended or Billow was switched off"); return; }
            float t = Time.unscaledTime - start, ms = Time.unscaledDeltaTime * 1000;
            if (t < Watch)
            {
 
                 all.Add(ms); part.Add(ms); cpu.Add((float)c.cpu); if (Time.unscaledTime - second < 1) return; second = Time.unscaledTime; var v = FlightGlobals.ActiveVessel;
                rows.AppendLine(string.Format(C, "{0,4:0} {1,8:0.0} {2,8:0.0} {3,7:0.00} {4,7} {5,7} {6,5} {7,7} {8,9} {9,8} {10,10:0} {11,7:0}", t, part.Average(), part.Max(), cpu.Average(), c.Pieces, c.trails.Count, c.box != null ? "yes" : "no", rays > 0 ? N(steps / (float)rays) : "-", rays > 0 ? N(100f * over / rays) : "-", Options.steps, v != null ? v.altitude : 0, v != null ? v.srfSpeed : 0)); part.Clear(); cpu.Clear(); return;
            }
            if (!blinking) { blinking = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }   // a frame rate limit would hide the difference
            int w = (int)((t - Watch) / (Blink / Windows)); if (w >= Windows) { Finish(null); return; }
            if (w != window) { window = w; settle = 5; c.hide = w % 2 == 1; } else if (settle > 0) settle--; else (c.hide ? hidden : shown).Add(ms);   // the first frames still belong to the state before
        }
        void Restore() { if (Core.me != null) Core.me.hide = false; if (blinking) { QualitySettings.vSyncCount = vsync; Application.targetFrameRate = cap; blinking = false; } }
        void OnDestroy() { Restore(); if (now == this) now = null; }
        static float Mid(List<float> a, float at = 0.5f) { if (a.Count == 0) return 0; var s = a.OrderBy(x => x).ToList(); return s[Mathf.Min((int)(s.Count * at), s.Count - 1)]; }
        static string N(float v, string f = "0.0") => v.ToString(f, C);
        static string Clean(string s) { string u = Environment.UserName; return string.IsNullOrEmpty(u) || u.Length < 3 ? s : s.Replace(u, "<user>"); }   // log lines can hold the Windows user name

        static void Engines(StringBuilder o, Core c)
        {
            o.AppendLine("Engines at the end"); int n = 0; if (FlightGlobals.ready) foreach (var v in FlightGlobals.VesselsLoaded) { if (v == null || v.parts == null) continue; foreach (var p in v.parts) foreach (var m in p.FindModulesImplementing<ModuleEngines>()) { if (!m.EngineIgnited || n++ >= 30) continue; Fuel f = Fuel.Of(m); o.AppendLine((p.partInfo != null ? p.partInfo.name : p.name) + ", " + v.situation + ", " + string.Join(" + ", m.propellants.Select(x => x.name)) + " = " + (f == null ? "no smoke" : f.name) + ", " + N(m.finalThrust) + " kN"); } }
            if (n == 0) o.AppendLine("none running"); var a = FlightGlobals.ActiveVessel; if (a != null) o.AppendLine("air pressure " + (a.staticPressurekPa / 101.325).ToString("0.00000", C) + " atm (smoke needs " + Options.thin.ToString("0.0000", C) + ")"); if (c != null) o.AppendLine("burning leaks: now " + c.leaks.Count + ", so far " + c.leaked + "; joints broken without a tear " + c.ripsWhole); o.AppendLine();
        }
        public void Finish(string early)
        {
            if (done) return; done = true; var c = Core.me; int pw = c != null ? c.PictureW : 0, ph = c != null ? c.PictureH : 0; Restore();
            try
            {
                var o = new StringBuilder(); o.AppendLine("Billow report, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", C)).AppendLine();
                o.AppendLine("Billow " + typeof(Report).Assembly.GetName().Version.ToString(3) + ", KSP " + Versioning.GetVersionString() + ", " + SystemInfo.graphicsDeviceType);
                o.AppendLine("Graphics card: " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsMemorySize + " MB"); o.AppendLine("Processor: " + SystemInfo.processorType.Trim() + ", memory " + SystemInfo.systemMemorySize + " MB"); o.AppendLine("System: " + SystemInfo.operatingSystem);
                o.AppendLine("Screen: " + Screen.width + " x " + Screen.height + ", smoke drawn at " + pw + " x " + ph + ", vertical sync " + vsync + ", frame limit " + (cap > 0 ? cap.ToString() : "none")); o.AppendLine();
                if (early != null) o.AppendLine("Ended early: " + early);
                o.AppendLine("Frame time: middle " + N(Mid(all)) + " ms, slowest 1 in 100 " + N(Mid(all, 0.99f)) + " ms, worst " + N(Mid(all, 1)) + " ms, " + all.Count + " frames");
                if (shown.Count > 5 && hidden.Count > 5) o.AppendLine("Drawing the smoke costs " + N(Mid(shown) - Mid(hidden)) + " ms at the end of the recording (" + N(Mid(shown)) + " with it, " + N(Mid(hidden)) + " without, frame limit off)"); else o.AppendLine("Cost of drawing: not measured");
                o.AppendLine().AppendLine("Settings at the end").AppendLine("performance mode " + (Options.lean ? "on" : "off") + ", keep all smoke " + (Options.keep ? "on" : "off") + ", quality " + Options.steps + ", step length " + N(Options.Step, "0.00") + ", step limit " + Options.Limit + ", thickness " + N(Options.density) + ", wind " + N(Options.wind));
                Action<string, bool> S = (n, v) => o.Append(n + (v ? " on, " : " OFF, ")); S("engine smoke", Options.engines); S("pad cloud", Options.pad); S("ground dust", Options.dust); S("re-entry trails", Options.air); S("explosions", Options.blasts); S("shadows", Options.shadows); S("splashes", Options.splash); S("late sound", Options.lateSound); S("coloured smoke", Options.colours); S("corkscrews", Options.screws);
                o.AppendLine("fuels without a trail: " + (Options.noTrail.Count == 0 ? "none" : string.Join(", ", Options.noTrail))); o.Append(Tune.Told()); o.AppendLine();
                o.AppendLine("Every second. cpu = Billow's own work on the processor; pieces = parts of trails on the graphics card; box = pad or blast cloud; steps = average for each ray through smoke; past = share of those rays that went past the step limit; - = no smoke in view"); o.AppendLine(string.Format("{0,4} {1,8} {2,8} {3,7} {4,7} {5,7} {6,5} {7,7} {8,9} {9,8} {10,10} {11,7}", "s", "ms", "worst", "cpu ms", "pieces", "trails", "box", "steps", "past %", "quality", "height m", "m/s")); o.Append(rows).AppendLine();
                Engines(o, c); if (ModFuels.list.Count > 0) o.AppendLine("Fuels of other mods: " + string.Join(", ", ModFuels.list.Select(x => x.name + " = " + x.As + (x.choice == null ? x.sure ? " (guess)" : " (guess, not sure)" : " (chosen)")))).AppendLine(); o.AppendLine("Billow in the log"); foreach (string s in log) o.AppendLine(Clean(s)); o.AppendLine();
                string game = KSPUtil.ApplicationRootPath + "GameData"; o.AppendLine("Mod folders"); o.AppendLine(Clean(string.Join(", ", Directory.GetDirectories(game).Select(Path.GetFileName))));
                string name = "Report " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", C) + ".txt"; Directory.CreateDirectory(game + "/Billow/PluginData"); File.WriteAllText(game + "/Billow/PluginData/" + name, last = o.ToString()); lastName = name; ScreenMessages.PostScreenMessage("Billow report saved", 3);
            }
            catch (Exception e) { Debug.LogWarning("[Billow] report not saved: " + e.Message); ScreenMessages.PostScreenMessage("Billow report could not be saved", 4); }
            if (now == this) now = null; Destroy(gameObject);
        }
    }
}
