using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    class Stuff { public string name = "?"; public Color colour = Color.white; public float strength, cloud = 0.5f; public bool shield, vents; public HashSet<string> parts = new HashSet<string>(); public List<string> modules = new List<string>(); public List<KeyValuePair<string, double>> res = new List<KeyValuePair<string, double>>(); }
    // what a craft's smoke is like right now. Everything glides, nothing switches
    class Traits { public Color dye = Color.white, tint = Color.white; public float colour, cloud, burn, shield, wing, tumble, spin, flick, coil, area; public float turnRate; public bool set; }
    // The one place that decides how smoke looks: values from SmokeRules.cfg, facts from the craft itself
    static class Rules
    {
        public static bool colours = true, screws = true; public static float startsAt = 0.5f, fullAt = 0.9f, blasts = 0.25f, dying = 0.35f, spin0 = 0.35f, spin1 = 1.6f, pitch = 400, wings = 1, debris = 0.8f, exhaust = 0.45f, twin = 1, bare = 0.1f, wingCloud = 0.5f, flicker = 1, halo = 1, puffs = 1, haze = 1; public static int streams = 4;
        static readonly List<Stuff> stuff = new List<Stuff>(); static readonly Dictionary<string, Stuff> known = new Dictionary<string, Stuff>(); static bool read; public static string note = "";
        static Color Col(ConfigNode n, Color was) { string v = n.GetValue("colour") ?? n.GetValue("color"); if (v == null) return was; var a = v.Split(','); float r, g, b; var c = System.Globalization.CultureInfo.InvariantCulture; var s = System.Globalization.NumberStyles.Float; return a.Length >= 3 && float.TryParse(a[0], s, c, out r) && float.TryParse(a[1], s, c, out g) && float.TryParse(a[2], s, c, out b) ? new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b)) : was; }
        public static void Load()
        {
            if (read) return; read = true; colours = screws = true; Tune.Code(); foreach (string k in Fuel.Names) Fuel.Named(k).Plain(); try   // first the values of the code: what is no longer in the file, or came from the menu, must not pass for the standard
            {
                var all = fileFirst ? new List<ConfigNode>() : GameDatabase.Instance.GetConfigNodes("BILLOW_SMOKE").ToList(); if (all.Count == 0) { var f = ConfigNode.Load(KSPUtil.ApplicationRootPath + "GameData/Billow/SmokeRules.cfg"); if (f != null) all.AddRange(f.GetNodes("BILLOW_SMOKE")); }
                foreach (var n in all)
                {
                    foreach (var m in n.GetNodes("MATERIAL")) { var s = new Stuff { colour = Col(m, Color.white) }; m.TryGetValue("name", ref s.name); m.TryGetValue("strength", ref s.strength); m.TryGetValue("cloud", ref s.cloud); m.TryGetValue("shield", ref s.shield); m.TryGetValue("vents", ref s.vents); foreach (string p in m.GetValues("part")) s.parts.Add(p.Trim().Replace('_', '.')); foreach (string p in m.GetValues("module")) s.modules.Add(p.Trim()); foreach (string p in m.GetValues("resource")) { var a = p.Trim().Split(' '); double q = 0; if (a.Length > 1) double.TryParse(a[a.Length - 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out q); s.res.Add(new KeyValuePair<string, double>(a[0], q)); } stuff.Add(s); }
                    var c = n.GetNode("COLOUR"); if (c != null) { c.TryGetValue("on", ref colours); c.TryGetValue("startsAt", ref startsAt); c.TryGetValue("fullAt", ref fullAt); c.TryGetValue("blasts", ref blasts); c.TryGetValue("dyingEngine", ref dying); }
                    c = n.GetNode("CORKSCREW"); if (c != null) { c.TryGetValue("on", ref screws); c.TryGetValue("spinStarts", ref spin0); c.TryGetValue("spinFull", ref spin1); c.TryGetValue("metresPerTurn", ref pitch); c.TryGetValue("wings", ref wings); c.TryGetValue("debris", ref debris); c.TryGetValue("exhaust", ref exhaust); }
                    c = n.GetNode("SHAPE"); if (c != null) { c.TryGetValue("twinTubes", ref twin); c.TryGetValue("bareCloud", ref bare); c.TryGetValue("wingCloud", ref wingCloud); c.TryGetValue("sideStreams", ref streams); c.TryGetValue("flicker", ref flicker); c.TryGetValue("halo", ref halo); c.TryGetValue("puffs", ref puffs); c.TryGetValue("heatHaze", ref haze); }
                    Burn.Read(n); foreach (var u in n.GetNodes("FUEL")) { string k = u.GetValue("name"); if (k == null) continue; Fuel f; try { f = Fuel.Named(k.Trim()); } catch (KeyNotFoundException) { continue; } if (f == null) continue; f.ash = Col(u, f.ash); u.TryGetValue("soot", ref f.soot); u.TryGetValue("water", ref f.water); u.TryGetValue("life", ref f.sootLife); }
                }
            }
            catch (Exception e) { bad = true; Debug.LogWarning("[Billow] SmokeRules.cfg: " + e.Message); }
            ModFuels.Apply(); streams = Mathf.Clamp(streams, 0, 8); spin1 = Mathf.Max(spin1, spin0 + 0.01f); fullAt = Mathf.Max(fullAt, startsAt + 0.01f); pitch = Mathf.Max(pitch, 20); own = new[] { colours, screws }; if (stuff.Count == 0) stuff.Add(new Stuff { name = "aluminium", colour = new Color(1, 0.74f, 0.26f), strength = 0.75f }); foreach (string k in Fuel.Names) Fuel.Named(k).Mark(); foreach (var s in stuff) Tune.Material(s); Tune.FromFile(); Apply(); note = stuff.Count + " materials";
        }
        static bool[] own; static bool fileFirst;
        // the menu on top of what the file says: the advanced settings, then the two switches
        public static void Apply() { if (own == null) return; Tune.Push(); spin1 = Mathf.Max(spin1, spin0 + 0.01f); fullAt = Mathf.Max(fullAt, startsAt + 0.01f); colours = own[0] && Options.colours; screws = own[1] && Options.screws; if (!screws) wings = debris = exhaust = 0; if (!colours) blasts = dying = 0; }
        public static string Reload() { stuff.Clear(); known.Clear(); read = false; fileFirst = true; bad = false; Load(); return bad ? "The rules file has a mistake in it; see KSP.log." : "Rules read again: " + note + "."; }
        static bool bad;
        // from the part's own definition, so it works for a part that is already gone too
        public static Stuff Of(AvailablePart a)
        {
            Load(); if (a == null || a.partPrefab == null) return stuff[stuff.Count - 1]; Stuff s; if (known.TryGetValue(a.name, out s)) return s; string n = a.name.Replace('_', '.'); s = stuff.FirstOrDefault(x => x.parts.Contains(n));
            if (s == null) { var p = a.partPrefab; s = stuff.FirstOrDefault(x => x.modules.Any(m => p.Modules != null && p.Modules.Contains(m)) || x.res.Any(r => { var q = p.Resources.Get(r.Key); return q != null && q.maxAmount >= r.Value; })) ?? stuff[stuff.Count - 1]; } return known[a.name] = s;
        }
        public static Stuff Of(string name) { AvailablePart a = null; if (!string.IsNullOrEmpty(name)) a = PartLoader.getPartInfoByName(name.Replace('_', '.')); return a == null ? null : Of(a); }
        // how strongly smoke screws for a spin about the direction of travel
        public static float Coil(float spin) => screws ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(spin0, spin1, Mathf.Abs(spin))) : 0;
        public static float Rate(float spin, float u) => 2 * Mathf.PI * u / Mathf.Clamp(pitch / Mathf.Max(Mathf.Abs(spin), 0.01f), 60, 4000) * Mathf.Sign(spin);
        public static void Judge(Vessel v, Traits t, Vector3 back, float wingShare, float areaSwing)
        {
            Load(); Vector3 w = v.angularVelocity; if (v.rootPart.rb != null) w = v.rootPart.rb.angularVelocity; float spin = Vector3.Dot(w, back), tum = (w - back * spin).magnitude, all = 0, hot = 0, sh = 0, cl = 0, str = 0; Color c = Color.clear;
            foreach (var p in v.parts)
            {
                var s = Of(p.partInfo); float a = Mathf.Max((float)p.exposedArea, 0.02f), heat = Mathf.InverseLerp(startsAt, fullAt, (float)Math.Max(p.skinTemperature / p.skinMaxTemp, p.temperature / p.maxTemp)); all += a; if (s.shield) { var ab = p.Resources.Get("Ablator"); if (ab == null || ab.amount > 0.5) { sh += a * 3; continue; } } hot += a * heat; float k = a * heat; cl += k * s.cloud; str += k * s.strength; c += s.colour * (k * s.strength);
            }
            float dt = Time.deltaTime, g = t.set ? 1 - Mathf.Exp(-dt / 0.7f) : 1; float shield = Mathf.Clamp01(sh / all), burn = Mathf.Clamp01(hot / all * 2.3f), wing = wingShare * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.0f, 2.5f, tum))), cloud = Mathf.Max(shield, Mathf.Lerp(Mathf.Lerp(bare, wingCloud, wing), hot > 0 ? Mathf.Max(cl / hot, bare) : bare, burn));
            t.set = true; t.shield = Mathf.Lerp(t.shield, shield, g); t.burn = Mathf.Lerp(t.burn, burn * (1 - shield), g); t.wing = Mathf.Lerp(t.wing, wing, g); t.cloud = Mathf.Lerp(t.cloud, cloud, g); t.colour = Mathf.Lerp(t.colour, colours && hot > 0 ? str / hot * burn * (1 - shield) : 0, g); if (str > 1e-4f) t.dye = Color.Lerp(t.dye, new Color(c.r / str, c.g / str, c.b / str), g); t.spin = Mathf.Lerp(t.spin, spin, g); t.tumble = Mathf.Lerp(t.tumble, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 1.2f, tum)), g);
            t.coil = Coil(t.spin); t.flick = flicker * t.tumble * (1 - t.shield); Color plain = Color.Lerp(new Color(1, 0.72f, 1.9f), Color.white, Mathf.Max(t.shield, t.burn * 0.8f)); t.tint = Color.Lerp(plain, new Color(t.dye.r * 1.5f, t.dye.g * 1.5f, t.dye.b * 1.5f), t.colour * 0.55f);
        }
    }
}
