using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using UnityEngine; using ModPanel;
namespace Billow
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    class Menu : Panel
    {
        protected override int Slot => 1; protected override string Title => "Billow"; protected override string Folder => "Billow"; protected override string[] Tabs => new[] { "Toggles", "Look", "Fuels", "Report" }.Concat(Tune.show ? new[] { "Advanced" } : new string[0]).ToArray(); protected override float Width => tab == 4 && Tune.show ? 460 : 380; int tuned; bool resting; /* how the line about changed settings looks; set only between two layouts */ static readonly string[] fuels = { "solid", "Solid fuel", "kerolox", "Liquid fuel (kerosene)", "methalox", "Methane", "hydrolox", "Hydrogen", "hypergolic", "Monopropellant, hypergolic", "jet", "Jet engines" }; string said = ""; float saidTill;
        protected override void Awake() { Options.Load(); Tune.Load(); Report.Listen(); base.Awake(); }
        protected override void Save() { Options.Save(); Tune.Save(); }
        protected override float Picture(float x, float y) { float c = Mathf.Max(Kit.Disc(x, y, -0.48f, -0.18f, 0.42f), Kit.Disc(x, y, 0.02f, 0.22f, 0.56f), Kit.Disc(x, y, 0.52f, -0.14f, 0.40f)); if (Mathf.Abs(x) < 0.5f && y < 0 && y > -0.56f) c = 1; if (y < -0.56f) c = 0; float cut = Mathf.Abs(new Vector2(x - 0.1f, y - 0.16f).magnitude - 0.3f) < 0.055f && (x > 0.02f || y > 0.2f) ? 1 : 0; return y < -0.72f && y > -0.86f && Mathf.Abs(x) < 0.55f ? 1 : c - cut; }
        void Say(string s) { said = s; saidTill = Time.unscaledTime + 4; }
        static void Clear() { if (Core.me != null) Core.me.Wipe(); }
        // says that advanced settings are changed, also while their page is hidden, so that nobody takes his own changes for a fault
        void Tuned()
        {
            if (Event.current.type == EventType.Layout) { tuned = Tune.Changed; resting = !Tune.use; } if (tuned == 0) return;
            GUILayout.BeginHorizontal(); GUILayout.Label(tuned + (tuned == 1 ? " advanced setting" : " advanced settings") + (resting ? " switched off" : " changed"), Kit.text); GUILayout.FlexibleSpace(); if (Kit.Button(resting ? "Use mine" : "Use standard")) { Tune.Use(!Tune.use); GUI.changed = true; } GUILayout.EndHorizontal();
        }
        string find = "", found = ""; Vector2 at; readonly List<float[]> before = new List<float[]>(); Knob lastMoved; float movedAt; int undos;
        // the values as they are, for Undo. One pull at a slider is one step, however many values it runs through
        void Keep(Knob k) { if (k != null && k == lastMoved && Time.unscaledTime - movedAt < 0.8f) { movedAt = Time.unscaledTime; return; } lastMoved = k; movedAt = Time.unscaledTime; before.Add(Tune.All.Select(x => x.own).ToArray()); if (before.Count > 60) before.RemoveAt(0); }
        void Undo() { if (before.Count == 0) return; var b = before[before.Count - 1]; before.RemoveAt(before.Count - 1); for (int i = 0; i < b.Length; i++) Tune.All[i].Set(b[i]); lastMoved = null; GUI.changed = true; }
        static bool Has(Knob k, string s) { string all = k.label + " " + k.gname + " " + k.head + " " + sections[(int)k.part] + " " + k.note + " " + k.name; foreach (string w in s.Split(' ')) if (w != "" && all.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false; return true; }
        static readonly string[] sections = { "Smoke", "Engines", "Fuels", "Explosions", "Wreckage", "Dust and water", "Soil", "Re-entry", "Materials", "Near space", "Light and colour", "Wind and sound", "Limits and speed", "Behaviour", "Performance" };   // in the order of "Section"
        Section part, partNext; string open = "", openNext = ""; readonly string[] headOf = new string[16], headNext = new string[16]; bool[] touched = new bool[16]; List<string> heads = new List<string>(); readonly HashSet<string> dotted = new HashSet<string>();
        bool shelf, shelfNext, stale = true; List<string> stock = new List<string>(); string named = "", sure = ""; float sureTill;
        protected override void Update() { base.Update(); if (Tune.peek && (!Open || !Input.GetMouseButton(0))) Tune.Peek(false); }   // the button may never hear that the mouse was let go: window closed, scene left, another program in front
        protected override void OnDestroy() { Tune.Peek(false); base.OnDestroy(); }
        void Loaded(string s) { Say(s); GUI.changed = true; lastMoved = null; }
        // everything back to standard, but never without a copy
        void Clean() { Keep(null); Say(Tune.Keep("Before reset") + " Everything is standard now."); stale = true; foreach (var k in Tune.All) k.Back(); Tune.Use(true); GUI.changed = true; }
        void Shelf()
        {
            if (Event.current.type == EventType.Layout && stale) { stale = false; stock = Tune.Presets(); }
            Kit.Head("Save the changed settings"); string n = Tune.Name(named); bool old = stock.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase)); GUILayout.BeginHorizontal(); named = Kit.Search(named, "Name", "preset name"); if (Kit.Button(old ? "Replace" : "Save", n != "" && tuned > 0, GUILayout.Width(90))) { Kit.Quiet(); Say(Tune.Keep(n)); named = ""; stale = true; } GUILayout.EndHorizontal();
            Kit.Head("Presets"); at = Kit.Begin(at, Screen.height / Scale); GUILayout.BeginHorizontal(); GUILayout.Label("Standard", Kit.text, GUILayout.Height(32)); GUILayout.FlexibleSpace(); if (Kit.Button("Load", tuned > 0, GUILayout.Width(70))) Clean(); GUILayout.Space(76); GUILayout.EndHorizontal();
            foreach (string s in stock)
            {
                GUILayout.BeginHorizontal(); GUILayout.Label(s, Kit.text, GUILayout.Height(32)); GUILayout.FlexibleSpace(); if (Kit.Button("Load", true, GUILayout.Width(70))) { Keep(null); Loaded(Tune.Fetch(s)); } bool ask = sure == s && Time.unscaledTime < sureTill;
                if (Kit.Button(ask ? "Sure?" : "Delete", true, GUILayout.Width(74))) { if (ask) { Say(Tune.Drop(s)); stale = true; sure = ""; } else { sure = s; sureTill = Time.unscaledTime + 4; } } GUILayout.EndHorizontal();
            }
            if (Kit.End(ref at)) Shrink(); Kit.Head("Share"); GUILayout.BeginHorizontal(); if (Kit.Button("Copy", tuned > 0)) { GUIUtility.systemCopyBuffer = Tune.Give(); Say("Copied. It is plain text."); } if (Kit.Button("Paste")) { Keep(null); string s; if (Tune.Take(GUIUtility.systemCopyBuffer, out s)) Loaded(s); else { before.RemoveAt(before.Count - 1); Say(s); } } GUILayout.EndHorizontal();
            Kit.Note(Time.unscaledTime < saidTill ? said : "Loading or pasting replaces all your advanced settings. Undo brings them back.");
        }
        void Foot()
        {
            Kit.Line(); GUILayout.BeginHorizontal(); if (Kit.Button("Undo", undos > 0)) Undo(); if (Kit.Button("Reset section", !shelf && found == "" && touched[(int)part])) { Keep(null); foreach (var k in Tune.All) if (k.part == part) k.Back(); GUI.changed = true; } if (Kit.Button("Reset all", tuned > 0)) Clean(); GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal(); if (Kit.Button(shelf ? "Back to the sliders" : "Presets and sharing")) { Kit.Quiet(); shelfNext = !shelf; stale = true; Shrink(); } bool h = Kit.Hold("Hold to compare", Options.on && Tune.use && tuned > 0); if (h != Tune.peek && Event.current.type != EventType.Layout) Tune.Peek(h); GUILayout.EndHorizontal();
            Kit.Note("Click a number to type one, a dot for the standard value. Hold to compare: the standard look, but smoke already in the air keeps what is marked New smoke only.");
        }
        void Advanced()
        {
            if (Event.current.type == EventType.Layout && shelf != shelfNext) { shelf = shelfNext; at.y = 0; } if (shelf) { if (Event.current.type == EventType.Layout) { Tune.Soils(); undos = before.Count; } Tuned(); Shelf(); Foot(); return; }
            Tuned(); find = Kit.Search(find, "Search");
            if (Event.current.type == EventType.Layout) Tune.Soils();
            if (Event.current.type == EventType.Layout)   // what the list shows may only change between two layouts
            {
                if (found != find || part != partNext || headOf[(int)partNext] != headNext[(int)partNext]) at.y = 0; found = find; undos = before.Count; part = partNext; open = openNext; headOf[(int)part] = headNext[(int)part];
                heads = Tune.All.Where(k => k.part == part && !k.gone && k.head != null).Select(k => k.head).Distinct().ToList(); if (heads.Count > 0 && !heads.Contains(headOf[(int)part])) headOf[(int)part] = headNext[(int)part] = part == Section.Soil && FlightGlobals.currentMainBody != null && heads.Contains(FlightGlobals.currentMainBody.bodyName) ? FlightGlobals.currentMainBody.bodyName : heads[0];
                Array.Clear(touched, 0, touched.Length); dotted.Clear(); foreach (var k in Tune.All) if (k.changed && !k.gone) { touched[(int)k.part] = true; if (k.head != null && k.part == part) dotted.Add(k.head); }
            }
            if (found == "")
            {
                float w = (Width - 28 - 12) / 3; for (int i = 0; i < sections.Length; i += 3) { GUILayout.BeginHorizontal(); for (int n = i; n < Mathf.Min(i + 3, sections.Length); n++) if (Kit.Pick(sections[n] + (touched[n] ? "  •" : ""), n == (int)part, GUILayout.Width(w))) { Kit.Quiet(); partNext = (Section)n; } GUILayout.EndHorizontal(); }
                if (heads.Count > 0) { Kit.Line(); for (int i = 0; i < heads.Count; i += 3) { GUILayout.BeginHorizontal(); for (int n = i; n < Mathf.Min(i + 3, heads.Count); n++) if (Kit.Pick(heads[n] + (dotted.Contains(heads[n]) ? "  •" : ""), heads[n] == headOf[(int)part], GUILayout.Width(w))) { Kit.Quiet(); headNext[(int)part] = heads[n]; } GUILayout.EndHorizontal(); } }
                Kit.Line();
            }
            bool live = Options.on && Tune.use, none = true; if (found == "" && part == Section.Limits) Kit.Note(Options.lean ? "Performance mode is on and sets what is grey here. Section Performance: what it leaves alone." : "These trade looks for speed. Performance mode, page Look, wins over them."); if (found == "" && part == Section.Lean) Kit.Note(Options.lean ? "Performance mode is on. What you switch on here it leaves alone; each costs some of the speed." : "What Performance mode (page Look) leaves alone. Does nothing while that is off."); GUI.enabled = live; at = Kit.Begin(at, Screen.height / Scale); string title = null;
            foreach (var k in Tune.All)
            {
                if (k.gone || (found == "" ? k.part != part || k.head != null && k.head != headOf[(int)part] : !Has(k, found))) continue; none = false;
                if (found != "") { string t = sections[(int)k.part] + (k.head != null ? ", " + k.head : ""); if (t != title) Kit.Head(title = t); }
                GUI.enabled = live && !(k.part == Section.Limits && (Budget.Cuts(k) || k == Tune.pieces && Options.keep && !Options.lean)); bool back = false; if (k.group != null) { var g = k.group; string id = k.name.Substring(0, k.name.LastIndexOf('.')); if (k.First) { if (Kit.Swatch(k.gname, new Color(g[0].own, g[1].own, g[2].own), open == id, k.changed, out back) && !back) { Kit.Quiet(); openNext = open == id ? "" : id; } } if (back) { Keep(null); k.Back(); GUI.changed = true; } if (open != id) continue; }
                float x = k.kind == Kind.Switch ? Kit.Flip(k.label, k.own > 0.5f, k.changed, out back) ? 1 : 0 : k.kind == Kind.Key ? (int)Kit.PressKey(k.name, k.label, (KeyCode)(int)k.own, k.changed, out back) : Kit.Row(k.name, k.group != null ? "    " + k.label : k.label, k.own, k.low, k.high, k.digits, k.changed && k.group == null, out back); if (back) { Keep(null); k.Back(); GUI.changed = true; } else if (x != k.own) { Keep(k); k.Set(x); }
                if (k.group == null) { string under = (k.note + (k.when == When.Live || k.part == Section.Air || k.part == Section.Wrecks || k.name.StartsWith("water") ? "" : k.part == Section.Blasts ? " New explosions only." : " New smoke only.") + (k.slow ? " High: slower." : "")).Trim(); if (under != "") Kit.Under(under); else GUILayout.Space(5); }
            }
            if (none) Kit.Note("Nothing found."); GUI.enabled = true; if (Kit.End(ref at)) Shrink();
            Foot();
        }
        protected override void Page(int tab)
        {
            if (tab == 0)
            {
                bool was = Options.on; Options.on = Kit.Switch("Billow", Options.on, Options.on ? "On. Alt+" + (KeyCode)(int)Tune.key.v + " in flight does the same." : "Off. The other mods draw their own smoke again."); if (was && !Options.on) Clear(); Kit.Line(); bool on = Options.on, a = Options.engines, b = Options.pad, c = Options.air;
                Options.engines = Kit.Switch("Engine smoke", Options.engines, null, on); Options.pad = Kit.Switch("Launch pad cloud", Options.pad, "Needs engine smoke.", on && Options.engines); Options.dust = Kit.Switch("Ground dust", Options.dust, "From landings, wheels and blasts. For landings, the launch pad cloud must be on.", on); Options.air = Kit.Switch("Re-entry trails", Options.air, null, on); Options.blasts = Kit.Switch("Explosions", Options.blasts, null, on);
                Kit.Line(); Options.shadows = Kit.Switch("Smoke shadows", Options.shadows, null, on); Options.splash = Kit.Switch("Water splashes", Options.splash, "Spray and foam where craft hit the sea. Off: Volumetric Explosion FX draws its own.", on); Options.leaks = Kit.Switch("Burning wreckage", Options.leaks, "Torn-off tanks and boosters with fuel in them burn, fly about and leave a trail.", on); Options.smooth = Kit.Switch("Smooth crashes", Options.smooth, "Breaking parts go over several frames, so a crash does not stop the game.", on); Options.lateSound = Kit.Switch("Late explosion sound", Options.lateSound, "Far explosions are heard later. Silent across space.", on);
                if (a && !Options.engines || b && !Options.pad || c && !Options.air) Clear();
            }
            else if (tab == 2)
            {
                Kit.Note("Which engines leave a trail. The launch pad cloud has its own switch.");
                for (int i = 0; i < fuels.Length; i += 2) { bool was = !Options.noTrail.Contains(fuels[i]), now = Kit.Switch(fuels[i + 1] + (Core.me != null && Core.me.Burning(fuels[i]) ? "  (burning now)" : ""), was, null, Options.on && Options.engines); if (now == was) continue; if (now) Options.noTrail.Remove(fuels[i]); else { Options.noTrail.Add(fuels[i]); if (Core.me != null) Core.me.Drop(fuels[i]); } }
                Kit.Note(Tune.show ? "Colour and amount for each fuel: page Advanced, Fuels." : "Colour and amount for each fuel: Look, Advanced settings.");
            }
            else if (tab == 4) Advanced();
            else if (tab == 3)
            {
                var r = Report.now; Kit.Note("Slow, or looks wrong? Record while it happens, then send the file. You can move the quality slider while it records. In the last 3 seconds the smoke blinks: that measures what drawing it costs.");
                if (r != null) { if (Kit.Big("Stop (" + Mathf.CeilToInt(r.Left) + " s left)", true)) r.Finish("stopped by the player"); } else if (Kit.Big("Record 30 seconds", false, Core.Working)) Report.Begin();
                if (Report.last != null) { Kit.Note("Saved: GameData/Billow/PluginData/" + Report.lastName); if (Kit.Button("Copy report")) { GUIUtility.systemCopyBuffer = Report.last; Say("Copied."); } if (Time.unscaledTime < saidTill) Kit.Note(said); }
                Kit.Note(Core.me == null ? "Only works in flight." : "It holds your settings, graphics card, frame times and the names of your mod folders. Nothing is sent anywhere.");
            }
            else
            {
                GUI.enabled = Options.on; Options.density = Kit.Slide("Thickness", Options.density, 0.3f, 2); Options.wind = Kit.Slide("Wind", Options.wind, 0, 2, "none"); Options.clear = Mathf.Round(Kit.Slide("Smoke clears", Options.clear, 0.2f, 3, null, null, "0.0") * 10) / 10; Kit.Note(Options.clear < 0.95f ? "Smoke hangs longer. 0.2 is nearest to real life: minutes, not seconds." : Options.clear > 1.05f ? "Smoke clears faster than standard." : "Standard speed. Lower: smoke hangs longer. Works on smoke already in the air."); Options.thin = Mathf.Round(Kit.Slide("Smoke gone (atm)", Options.thin, 0, 0.02f, "never", null, "0.000") * 1000) / 1000; Kit.Note(Options.thin > 0 ? "Engine smoke fades as the air thins and is gone at this pressure. Higher value: gone lower down. The space jellyfish is not affected." : "Engine smoke stays up to the edge of space."); { bool was = Options.lean; Options.lean = Kit.Switch("Performance mode", Options.lean, Options.lean ? "Simpler smoke, much faster. To keep single things: Advanced, Performance." : "Simpler smoke, much faster: fewer fine folds and small trails, softer shadows.", Options.on); if (was != Options.lean) GUI.changed = true; was = Options.keep; Options.keep = Kit.Switch("Keep all smoke", Options.keep, Options.lean ? "Not in Performance mode." : "For strong graphics cards. Off: with a lot of smoke at once, the least visible trails go.", Options.on && !Options.lean); if (was != Options.keep) GUI.changed = true; } GUI.enabled = Options.on && (!Options.lean || Budget.KeepsQuality); Options.steps = Mathf.RoundToInt(Kit.Slide("Picture quality", Options.steps, 60, 200, null, null, "0") / 10) * 10; Kit.Note((Options.steps == 150 ? "Standard quality." : Options.steps < 150 ? "Below 150: coarser and faster." : "Above 150: sharper, and much slower.") + " Thickness changes new smoke only."); GUI.enabled = Options.on;
                Kit.Line(); bool c = Options.colours, s = Options.screws; Options.colours = Kit.Switch("Coloured smoke", Options.colours, "From the metals that burn, such as copper green."); Options.screws = Kit.Switch("Corkscrews", Options.screws, "Behind spinning craft and lifting wings."); if (c != Options.colours || s != Options.screws) Rules.Apply(); GUI.enabled = true;
                Kit.Line(); GUILayout.BeginHorizontal(); if (Kit.Button("Clear smoke", Core.me != null)) { Clear(); Say("Smoke cleared."); } if (Kit.Button("Reload rules")) Say(Rules.Reload()); if (Kit.Button("Reset")) { Options.Reset(); Rules.Apply(); Clear(); Say("Back to the original settings."); GUI.changed = true; } GUILayout.EndHorizontal();
                Kit.Note(Time.unscaledTime < saidTill ? said : "Finer rules: GameData/Billow/SmokeRules.cfg. Edit it, then press Reload rules.");
                Kit.Line(); Tuned(); bool adv = Tune.show; Tune.show = Kit.Switch("Advanced settings", Tune.show, "Many more sliders. For tinkering."); if (adv != Tune.show) { GUI.changed = true; Shrink(); }
            }
        }
    }
}
