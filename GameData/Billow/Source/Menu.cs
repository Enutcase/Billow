using System; using System.Globalization; using UnityEngine; using ModPanel;
namespace Billow
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    class Menu : Panel
    {
        protected override int Slot => 1; protected override string Title => "Billow"; protected override string Folder => "Billow"; protected override string[] Tabs => new[] { "What it draws", "Look" }; string said = ""; float saidTill;
        protected override void Awake() { Options.Load(); base.Awake(); }
        protected override void Save() { Options.Save(); }
        protected override float Picture(float x, float y) { float c = Mathf.Max(Kit.Disc(x, y, -0.48f, -0.18f, 0.42f), Kit.Disc(x, y, 0.02f, 0.22f, 0.56f), Kit.Disc(x, y, 0.52f, -0.14f, 0.40f)); if (Mathf.Abs(x) < 0.5f && y < 0 && y > -0.56f) c = 1; if (y < -0.56f) c = 0; float cut = Mathf.Abs(new Vector2(x - 0.1f, y - 0.16f).magnitude - 0.3f) < 0.055f && (x > 0.02f || y > 0.2f) ? 1 : 0; return y < -0.72f && y > -0.86f && Mathf.Abs(x) < 0.55f ? 1 : c - cut; }
        void Say(string s) { said = s; saidTill = Time.unscaledTime + 4; }
        static void Clear() { if (Core.me != null) Core.me.Wipe(); }
        protected override void Page(int tab)
        {
            if (tab == 0)
            {
                bool was = Options.on; Options.on = Kit.Switch("Billow", Options.on, Options.on ? "On. Alt+F9 in flight does the same." : "Off. The other mods draw their own smoke again."); if (was && !Options.on) Clear(); Kit.Line(); bool on = Options.on, a = Options.engines, b = Options.pad, c = Options.air;
                Options.engines = Kit.Switch("Engine smoke", Options.engines, null, on); Options.pad = Kit.Switch("Launch pad cloud", Options.pad, "Needs engine smoke.", on && Options.engines); Options.dust = Kit.Switch("Ground dust", Options.dust, "From landings, wheels and blasts. For landings, the launch pad cloud must be on.", on); Options.air = Kit.Switch("Re-entry trails", Options.air, null, on); Options.blasts = Kit.Switch("Explosions", Options.blasts, null, on);
                Kit.Line(); Options.shadows = Kit.Switch("Smoke shadows", Options.shadows, null, on); Options.splash = Kit.Switch("Water splashes", Options.splash, "Spray and foam where craft hit the sea. Off: Volumetric Explosion FX draws its own.", on); Options.lateSound = Kit.Switch("Late explosion sound", Options.lateSound, "Far explosions are heard later. Silent across space.", on);
                if (a && !Options.engines || b && !Options.pad || c && !Options.air) Clear();
            }
            else
            {
                GUI.enabled = Options.on; Options.density = Kit.Slide("Thickness", Options.density, 0.3f, 2); Options.wind = Kit.Slide("Wind", Options.wind, 0, 2, "none"); Options.steps = Mathf.RoundToInt(Kit.Slide("Picture quality", Options.steps, 60, 200, null, null, "0") / 10) * 10; Kit.Note("Lower quality is faster. Thickness changes new smoke only.");
                Kit.Line(); bool c = Options.colours, s = Options.screws; Options.colours = Kit.Switch("Coloured smoke", Options.colours, "From the metals that burn, such as copper green."); Options.screws = Kit.Switch("Corkscrews", Options.screws, "Behind spinning craft and lifting wings."); if (c != Options.colours || s != Options.screws) Rules.Apply(); GUI.enabled = true;
                Kit.Line(); GUILayout.BeginHorizontal(); if (Kit.Button("Clear smoke", Core.me != null)) { Clear(); Say("Smoke cleared."); } if (Kit.Button("Reload rules")) Say(Rules.Reload()); if (Kit.Button("Reset")) { Options.Reset(); Rules.Apply(); Clear(); Say("Back to the original settings."); GUI.changed = true; } GUILayout.EndHorizontal();
                Kit.Note(Time.unscaledTime < saidTill ? said : "Finer rules: GameData/Billow/SmokeRules.cfg. Edit it, then press Reload rules.");
            }
        }
    }
}
