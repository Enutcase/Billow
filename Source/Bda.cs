using System; using System.Collections.Generic; using System.Reflection; using HarmonyLib; using UnityEngine;
namespace Billow
{
    // BDArmory: its missiles do not use the engine module of the game, so Billow never saw them. Everything goes through names looked up at start: without BDArmory, or with one that has changed, nothing happens here.
    // Missiles leave the smoke of a solid motor, cruise missiles on their small turbine that of a jet; the fuel smoke that BDArmory itself trails is held back for exactly those. Warheads: see BlastIn in Hooks.cs
    static class Bda
    {
        static Type missile; static FieldInfo thrustNow, boost, cruise, cruiseTime, kind, boostOut, cruiseOut; static PropertyInfo throttle, state; static FieldInfo owner; public static float trail = 1, blast = 1; static bool fault; public static string note = "";
        public static readonly HashSet<Part> mine = new HashSet<Part>();   // whose smoke Billow draws in this picture
        public static bool Linked => missile != null && !fault;
        public static void Link(Harmony h)
        {
            var t = AccessTools.TypeByName("BDArmory.Weapons.Missiles.MissileLauncher"); thrustNow = AccessTools.Field(t, "currentThrust"); boost = AccessTools.Field(t, "thrust"); cruise = AccessTools.Field(t, "cruiseThrust"); cruiseTime = AccessTools.Field(t, "cruiseTime"); kind = AccessTools.Field(t, "weaponClass"); boostOut = AccessTools.Field(t, "boostEmitters"); cruiseOut = AccessTools.Field(t, "pEmitters"); throttle = AccessTools.Property(t, "Throttle"); state = AccessTools.Property(t, "MissileState");
            var e = AccessTools.TypeByName("BDArmory.FX.BDAGaplessParticleEmitter"); owner = AccessTools.Field(e, "part"); var step = AccessTools.Method(e, "FixedUpdate");
            if (thrustNow == null || boost == null || cruise == null || cruiseTime == null || throttle == null || state == null || owner == null || step == null) throw new Exception("fields changed"); h.Patch(step, prefix: new HarmonyMethod(typeof(Bda), nameof(Hold))); missile = t;
        }
        // Volumetric Explosion FX draws a sooty fireball for every shell with explosive in it, however small: a burst of a 20 mm cannon hung a rope of black beads in the sky (2026-12-27). Those of less than about 0.1 kg of TNT flash and leave one pale puff
        public static void Calm(Harmony h) { var m = AccessTools.Method(AccessTools.TypeByName("VolumetricExplosionFX.Rendering.HitBursts"), "Hit"); if (m == null || !System.Linq.Enumerable.Any(m.GetParameters(), p => p.Name == "explosive")) throw new Exception("not found"); h.Patch(m, prefix: new HarmonyMethod(typeof(Bda), nameof(Shell))); }
        static void Shell(float size, ref bool explosive) { if (blast > 0 && size < 0.75f && Core.Working && Options.blasts) explosive = false; }
        // Fires and fuel leaks of battle damage: puffs one by one, at the speed of a jet a row of beads. Billow takes the place of each and draws its own burning trail or fuel mist there; what they do to the part stays with BDArmory
        class Wound { public Component c; public bool fire; public float seen; public Part part; public ParticleSystemRenderer[] own; public bool off; } static readonly Dictionary<Component, Wound> wounds = new Dictionary<Component, Wound>(); static readonly List<Component> healed = new List<Component>(); static readonly HashSet<uint> taken = new HashSet<uint>();
        public static void Wounds(Harmony h) { foreach (string n in new[] { "FireFX", "FuelLeakFX" }) { var m = AccessTools.Method(AccessTools.TypeByName("BDArmory.FX." + n), "FixedUpdate"); if (m == null) throw new Exception(n + " changed"); h.Patch(m, postfix: new HarmonyMethod(typeof(Bda), n == "FireFX" ? nameof(Burns1) : nameof(Drips))); } }
        static void Burns1(Component __instance) => Mark(__instance, true); static void Drips(Component __instance) => Mark(__instance, false);
        static void Mark(Component c, bool fire) { Wound w; if (!wounds.TryGetValue(c, out w)) wounds[c] = w = new Wound { c = c, fire = fire, own = c.GetComponentsInChildren<ParticleSystemRenderer>(true) }; w.seen = Time.time; w.part = c.GetComponentInParent<Part>(); Hide(w, trail > 0 && Core.Working && Options.leaks); }
        static void Hide(Wound w, bool off) { if (w.off == off) return; w.off = off; foreach (var r in w.own) if (r != null) r.forceRenderingOff = off; }
        static readonly Fuel burning = new Fuel { name = "wreck", soot = 16, water = 0.12f, contrail = 5e-5f, sootLife = 14, glow = 1.05f, ash = new Color(0.20f, 0.195f, 0.19f), flame = new Color(2.3f, 1.15f, 0.42f) }, mist = new Fuel { name = "wreck", soot = 7, water = 0.1f, contrail = 5e-5f, sootLife = 2.5f, glow = 0, ash = new Color(0.86f, 0.87f, 0.89f), flame = Color.black };
        public static void Open(Core core, Action<Part, Vector3, Vector3, Fuel, float, uint> jet)
        {
            if (wounds.Count == 0) return; taken.Clear(); healed.Clear(); int n = 0; foreach (bool fire in new[] { true, false }) foreach (var w in wounds.Values)   // a part that burns does not drip as well
            {
                if (w.c == null) { healed.Add(w.c); continue; } if (w.fire != fire || !w.off || Time.time - w.seen > 0.15f || !w.c.gameObject.activeInHierarchy || w.part == null || w.part.vessel == null || w.part.vessel.packed || n >= 10 || !taken.Add(w.part.persistentId)) continue; n++;
                Vector3 v = w.part.vessel.srf_velocity, back = v.magnitude > 15 ? -v.normalized : (Vector3)w.part.vessel.upAxis; jet(w.part, w.c.transform.position, back, fire ? burning : mist, (fire ? 9 : 4) * trail, w.part.persistentId ^ 0x2545F491u);
            }
            foreach (var c in healed) wounds.Remove(c);
        }
        static bool Hold(object __instance) { if (mine.Count == 0 || !Core.Working || !Options.engines) return true; var p = owner.GetValue(__instance) as Part; return p == null || !mine.Contains(p); }
        static readonly Dictionary<Vessel, KeyValuePair<int, List<PartModule>>> known = new Dictionary<Vessel, KeyValuePair<int, List<PartModule>>>(); static readonly List<Vessel> old = new List<Vessel>();
        public static void Clean() { mine.Clear(); if (Time.frameCount % 300 != 0) return; old.Clear(); foreach (var v in known.Keys) if (v == null) old.Add(v); foreach (var v in old) known.Remove(v); }
        // where the flame comes out: the middle of the part's own flames, else its tail
        static Vector3 Tail(PartModule m, bool boosting, Vector3 ahead)
        {
            var l = (boosting ? boostOut : cruiseOut)?.GetValue(m) as System.Collections.IList; Vector3 s = Vector3.zero; int n = 0; if (l != null) foreach (object o in l) { var c = o as Component; if (c == null) continue; float x = Vector3.Dot(c.transform.position - m.part.transform.position, ahead); if (x > 0) continue; s += c.transform.position; n++; }
            if (n > 0) return s / n; return m.part.transform.position - ahead * (m.part.prefabSize.magnitude * 0.45f);
        }
        public struct Burning { public PartModule m; public Vector3 pos, dir; public float thrust, isp; public string fuel; }
        public static void Of(Vessel v, List<Burning> to)
        {
            if (!Linked || trail <= 0) return; try
            {
                KeyValuePair<int, List<PartModule>> k; if (!known.TryGetValue(v, out k) || k.Key != v.parts.Count) { var l = new List<PartModule>(); foreach (var p in v.parts) for (int i = 0; i < p.Modules.Count; i++) if (missile.IsInstanceOfType(p.Modules[i])) l.Add(p.Modules[i]); known[v] = k = new KeyValuePair<int, List<PartModule>>(v.parts.Count, l); }
                foreach (var m in k.Value)
                {
                    if (m == null || m.part == null) continue; int s = Convert.ToInt32(state.GetValue(m, null)); if (s != 2 && s != 3) continue;   // Idle, Drop, Boost, Cruise, PostThrust
                    float th = (float)thrustNow.GetValue(m) * (float)throttle.GetValue(m, null) * 1000; if (th < 200 || kind != null && kind.GetValue(m).ToString() == "SLW") continue;   // a torpedo swims
                    bool turbine = s == 3 && (float)cruise.GetValue(m) < 0.2f * (float)boost.GetValue(m) && (float)cruiseTime.GetValue(m) > 60; Vector3 ahead = m.part.transform.forward; to.Add(new Burning { m = m, pos = Tail(m, s == 2, ahead), dir = -ahead, thrust = th, isp = turbine ? 2500 : 240, fuel = turbine ? "jet" : "solid" });
                }
            }
            catch (Exception e) { fault = true; mine.Clear(); Debug.LogWarning("[Billow] BDArmory missiles: off (" + e + ")"); }
        }
        // kilograms of fuel whose fireball is as large as that of so much TNT. TNT has too little oxygen of its own: a short flash and dark grey smoke, see "brisant" in Blast.cs. 0 = not a warhead for Billow
        public static float Charge(string kind, float tnt)
        {
            if (blast <= 0 || tnt <= 0) return 0; float k = blast * blast * blast; switch (kind) { case "Shell": case "HighExplosive": case "Bomb": case "ContinuousRod": return 0.9f * tnt * k; case "Incendiary": return 1.2f * tnt * k; case "Thermobaric": return 1.6f * tnt * k; } return 0;   // nuclear, EMP, solid shot and buildings stay with Volumetric Explosion FX
        }
    }
    public partial class Core
    {
        readonly List<Bda.Burning> shots = new List<Bda.Burning>();
        void Wounds() { Bda.Open(this, (p, at, back, f, flow, id) => { float th = flow * 45; var g = new Gun { pos = at, dir = back, thrust = th, mdot = flow, r0 = Mathf.Sqrt(th / 1.6e6f), lip = 0.22f, rim = 0, fuel = f, id = id, all = new[] { id }, part = p, top = 999 }; guns.Add(g); vents.Add(g); groups.Add(new List<Gun> { g }); }); }
        void Missiles(Vessel v)
        {
            shots.Clear(); Bda.Of(v, shots); foreach (var b in shots)
            {
                var f = Fuel.Named(b.fuel); if (f == null) continue; var p = b.m.part; uint id = p.persistentId ^ 0x5BD1E995u; float slim = Mathf.Min(p.prefabSize.x, Mathf.Min(p.prefabSize.y, p.prefabSize.z));
                var g = new Gun { pos = b.pos, dir = b.dir, thrust = b.thrust, mdot = b.thrust / (b.isp * 9.80665f) * Bda.trail, r0 = Mathf.Sqrt(b.thrust / 1.6e6f), lip = Mathf.Clamp(slim * 0.3f, 0.04f, 0.5f), rim = 0, fuel = f, id = id, all = new[] { id }, part = p, top = 999 /* its own motor, no separation motor */ };
                guns.Add(g); vents.Add(g); groups.Add(new List<Gun> { g }); if (!Options.noTrail.Contains(b.fuel)) Bda.mine.Add(p);
            }
            Bda.note = shots.Count > 0 ? shots.Count + " missiles, " + shots[0].fuel + " " + (shots[0].thrust / 1000).ToString("0") + " kN" : Bda.note;
        }
    }
}
