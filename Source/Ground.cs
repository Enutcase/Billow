using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // What lies under a spot. loose: 0 rock or concrete, 1 loose sand; hold: wind along the ground (m/s) that starts to lift it; frost: share of snow
    struct Soil { public Color colour; public float loose, hold, frost; public bool built; public string name; }
    // Ground colours and looseness by planet and biome: Billow's own Ground.cfg first, then the lists of Volumetric Ground FX if it is there
    static class Ground
    {
        class Kind { public Color colour, high; public bool painted, rises; public float loose = -1, frost = -1, hold = -1, from = 30, to = 60; } class World { public Kind all = new Kind(); public float times = 1, ease = 1; public Dictionary<string, Kind> biomes = new Dictionary<string, Kind>(StringComparer.OrdinalIgnoreCase); }
        // the advanced settings: a colour for the whole planet instead of all lists and of what the camera sees, and a factor for how loose it is
        internal class Mine { public Color listed, colour; public bool dyed; public float loose = 1; } internal static readonly Dictionary<string, Mine> mine = new Dictionary<string, Mine>();
        internal static Mine Own(string body) { Mine m; if (mine.TryGetValue(body, out m)) return m; if (worlds == null) Load(); World w; m = new Mine(); m.listed = m.colour = worlds.TryGetValue(body, out w) && w.all.painted ? w.all.colour : new Color(0.55f, 0.50f, 0.44f); return mine[body] = m; }
        static Dictionary<string, World> worlds; static readonly string[] soft = { "terrain", "grass", "ground", "soil", "dirt" }; static readonly Dictionary<int, bool> hard = new Dictionary<int, bool>();
        static readonly Color Concrete = new Color(0.68f, 0.67f, 0.64f); public static string note = "";
        static bool Hue(string v, ref Color to) { if (v == null) return false; var a = v.Split(','); float r, g, b; var c = System.Globalization.CultureInfo.InvariantCulture; var s = System.Globalization.NumberStyles.Float; if (a.Length < 3 || !float.TryParse(a[0], s, c, out r) || !float.TryParse(a[1], s, c, out g) || !float.TryParse(a[2], s, c, out b)) return false; to = new Color(r, g, b); return true; }
        static void Read(ConfigNode n, Kind k) { if (Hue(n.GetValue("dustA") ?? n.GetValue("colour"), ref k.colour)) k.painted = true; if (Hue(n.GetValue("colourAbove"), ref k.high)) k.rises = true; n.TryGetValue("aboveStart", ref k.from); n.TryGetValue("aboveFull", ref k.to); n.TryGetValue("erodibility", ref k.loose); n.TryGetValue("steamFraction", ref k.frost); n.TryGetValue("thresholdVelocity", ref k.hold); }
        static void Load()
        {
            worlds = new Dictionary<string, World>(StringComparer.OrdinalIgnoreCase); foreach (string node in new[] { "BILLOW_GROUND_BASE", "GROUNDBLASTFX_BODY", "BILLOW_GROUND" }) foreach (var n in GameDatabase.Instance.GetConfigNodes(node))   // later ones win
                {
                    string name = n.GetValue("name"); if (name == null) continue; World w; if (!worlds.TryGetValue(name.Trim(), out w)) worlds[name.Trim()] = w = new World(); Read(n, w.all); n.TryGetValue("erodibilityScale", ref w.times); n.TryGetValue("thresholdScale", ref w.ease);
                    foreach (var m in n.GetNodes("BIOME")) { string bn = m.GetValue("name"); if (bn == null) continue; Kind k; if (!w.biomes.TryGetValue(bn.Trim(), out k)) w.biomes[bn.Trim()] = k = new Kind(); Read(m, k); }
                }
        }
        // terrain (the planet's own surface, or a building's lawn) or something built?
        static bool Built(Collider c)
        {
            if (c == null) return false; bool b; int id = c.GetInstanceID(); if (hard.TryGetValue(id, out b)) return b; if (hard.Count > 4000) hard.Clear(); b = c.GetComponent<PQ>() == null; if (b) { int i = 0; for (var t = c.transform; t != null && i < 12 && b; t = t.parent, i++) { string n = t.name; if (n.StartsWith("ParallaxCollider", StringComparison.OrdinalIgnoreCase)) b = false; else if (n.IndexOf("launchpad", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0) break; else foreach (string s in soft) if (n.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0) b = false; } } return hard[id] = b;
        }
        static string at = ""; static Vector3d seen; static CelestialBody of; static Kind near;
        public static Soil Under(CelestialBody b, Vector3 p, Vector3 normal, Collider c)
        {
            if (worlds == null) Load(); World w; if (!worlds.TryGetValue(b.bodyName, out w)) worlds[b.bodyName] = w = new World();
            Vector3d l = Core.me.Local(p); if (of != b || (l - seen).magnitude > 60) { of = b; seen = l; near = null; at = ""; if (b.BiomeMap != null) try { at = b.BiomeMap.GetAtt(b.GetLatitude(p) * Math.PI / 180, b.GetLongitude(p) * Math.PI / 180).name; } catch { } w.biomes.TryGetValue(at, out near); }
            var s = new Soil { colour = near != null && near.painted ? near.colour : w.all.painted ? w.all.colour : new Color(0.55f, 0.50f, 0.44f), loose = (near != null && near.loose >= 0 ? near.loose : w.all.loose >= 0 ? w.all.loose : 0.8f) * w.times, hold = (near != null && near.hold > 0 ? near.hold : 40) * w.ease, frost = near != null && near.frost > 0 ? near.frost : 0, built = Built(c), name = at };
            if (near != null && near.rises) s.colour = Color.Lerp(s.colour, near.high, Mathf.InverseLerp(near.from, near.to, (float)b.GetAltitude(p)));   // sand at the water, earth further up
            Mine my; bool dyed = mine.TryGetValue(b.bodyName, out my) && my.dyed; if (dyed) s.colour = my.colour;
            if (s.built) { s.colour = Color.Lerp(Concrete, s.colour, 0.35f); s.loose *= 0.08f; s.hold *= 2.5f; s.frost = 0; s.name = "built"; }
            s.loose *= Mathf.Lerp(1, 0.4f, Mathf.InverseLerp(25, 50, Vector3.Angle(normal, p - (Vector3)b.position))); if (my != null) s.loose *= my.loose;   // steep ground is mostly bare rock
            if (!s.built && !b.isHomeWorld) { asked = l; askedAt = Time.time; askedUp = normal; if (!dyed && skinOf == b && skinN > 0 && (l - skinAt).magnitude < 3000) s.colour = shade; }
            note = s.name + (s.colour == shade ? " seen " + skin.r.ToString("0.00") + "," + skin.g.ToString("0.00") + "," + skin.b.ToString("0.00") : "") + " sight " + sight + " loose " + s.loose.ToString("0.00") + " from " + s.hold.ToString("0") + " m/s"; return s;
        }
        // The dust has the colour of the ground as it is drawn, whatever planet or texture mod made it; the lists are only for where it cannot be seen. Kerbin keeps its list (the user wants it so)
        internal static Vector3d asked, skinAt; internal static Vector3 askedUp; internal static float askedAt = -9, probed = -9; internal static bool waiting; static Color skin, shade; static int skinN; static CelestialBody skinOf;
        internal static bool Known(CelestialBody b, Vector3d l) => b != null && !(mine.ContainsKey(b.bodyName) && mine[b.bodyName].dyed) && !b.isHomeWorld && skinOf == b && skinN > 0 && (l - skinAt).magnitude < 3000; internal static Color Shade => shade;
        internal static Color Lit(CelestialBody b) => b != null && !b.atmosphere ? (skinOf == b && skinN > 0 ? skin : new Color(0.35f, 0.35f, 0.35f)) : Color.black;   // the ground as a lamp, on worlds without a sky
        static Vector4 sum; static CelestialBody sumOf; internal static string sight = "none";
        static Color Fine(Color c) { float g = c.grayscale, red = Mathf.Clamp01((c.r - c.b) / Mathf.Max(c.r, 0.01f)); Color p = Color.Lerp(c, new Color(g, g, g), 0.2f - 0.14f * red); p.g += 0.06f * red * g; float up = 1.12f + 0.12f * (1 - g); return new Color(Mathf.Min(p.r * up, 0.9f), Mathf.Min(p.g * up, 0.9f), Mathf.Min(p.b * up, 0.9f)); }
        internal static void Seen(CelestialBody b, Vector3d at, float[] d) { waiting = false; if (d == null) { sight = "no answer"; return; } if (sumOf != b) { sumOf = b; sum = Vector4.zero; } sum += new Vector4(d[0], d[1], d[2], d[3]); sight = d[3].ToString("0"); if (sum.w < 3) return; d = new[] { sum.x, sum.y, sum.z, sum.w }; sum = Vector4.zero; var c = new Color(d[0] / d[3], d[1] / d[3], d[2] / d[3]); if (c.maxColorComponent < 0.01f) return; if (skinOf != b || (at - skinAt).magnitude > 3000) skinN = 0; if (skinN > 0 && (at - skinAt).magnitude < 200 && c.grayscale < 0.9f * skin.grayscale) return; skin = skinN == 0 ? c : Color.Lerp(skin, c, 0.3f); skinN++; shade = Fine(skin); skinAt = at; skinOf = b; }
        // air along the ground under a jet: k sqrt(thrust / density) / height, a little stronger than what lifts the soil raises little, much stronger all of it
        public static float Gust(float thrust, float height, float thick) => Mathf.Min(3.5f * Mathf.Sqrt(thrust / Mathf.Max(thick, 0.02f)) / Mathf.Max(height, 1), 800);
        public static float Lift(ref Soil s, float gust) => Mathf.Clamp01((gust - s.hold) / 100) * s.loose * Tune.engineDust.v;
    }
}
