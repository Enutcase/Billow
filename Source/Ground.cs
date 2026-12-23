using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // What lies under a spot. loose: 0 rock or concrete, 1 loose sand; hold: wind along the ground (m/s) that starts to lift it; frost: share of snow
    struct Soil { public Color colour; public float loose, hold, frost; public bool built; public string name; }
    // Ground colours and looseness by planet and biome: Billow's own Ground.cfg first, then the lists of Volumetric Ground FX if it is there
    static class Ground
    {
        class Kind { public Color colour, high; public bool painted, rises; public float loose = -1, frost = -1, hold = -1, from = 30, to = 60; } class World { public Kind all = new Kind(); public float times = 1, ease = 1; public Dictionary<string, Kind> biomes = new Dictionary<string, Kind>(StringComparer.OrdinalIgnoreCase); }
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
            if (s.built) { s.colour = Color.Lerp(Concrete, s.colour, 0.35f); s.loose *= 0.08f; s.hold *= 2.5f; s.frost = 0; s.name = "built"; }
            s.loose *= Mathf.Lerp(1, 0.4f, Mathf.InverseLerp(25, 50, Vector3.Angle(normal, p - (Vector3)b.position)));   // steep ground is mostly bare rock
            note = s.name + " loose " + s.loose.ToString("0.00") + " from " + s.hold.ToString("0") + " m/s"; return s;
        }
        // air along the ground under a jet: k sqrt(thrust / density) / height, a little stronger than what lifts the soil raises little, much stronger all of it
        public static float Gust(float thrust, float height, float thick) => Mathf.Min(3.5f * Mathf.Sqrt(thrust / Mathf.Max(thick, 0.02f)) / Mathf.Max(height, 1), 800);
        public static float Lift(ref Soil s, float gust) => Mathf.Clamp01((gust - s.hold) / 100) * s.loose;
    }
}
