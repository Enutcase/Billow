using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // A tank or booster that is torn off with fuel in it does not just fall: the fuel burns out of the tear, pushes the piece along and leaves a trail.
    // Goes by what is in the part, never by its name, so parts of any mod count. What burns, and as what, is in SmokeRules.cfg (BURNS nodes; other mods can add some)
    class Burns { public string fuel = "kerolox"; public bool self; }
    class Leak { public Part part; public Vector3 at, dir; public float age, last, size, push, seed, heat, sooty; public Color ash; public Trail trail; public float power = 1, want = 1, next, doom = -1; public bool solid; public double kg; }
    static class Burn
    {
        public static readonly Dictionary<string, Burns> what = new Dictionary<string, Burns>(StringComparer.OrdinalIgnoreCase); public static readonly HashSet<string> ox = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void Add(string fuel, bool self, string names) { foreach (string n in names.Split(' ')) what[n] = new Burns { fuel = fuel, self = self }; }
        static Burn()
        {
            Add("kerolox", false, "LiquidFuel Kerosene RP-1 Syntin Ethanol Ethanol75 Ethanol90 Methanol Gasoline LqdPropane Turpentine Aniline Aniline22 Aniline37 Furfuryl Tonka250 Tonka500"); Add("methalox", false, "LqdMethane Methane LqdEthane LqdNaturalGas"); Add("hydrolox", false, "LqdHydrogen LH2 Hydrogen LqdDeuterium");
            Add("solid", true, "SolidFuel PSPC HTPB PBAN HNIW NGNC PUFuel"); Add("hypergolic", true, "MonoPropellant Hydrazine MMH UDMH Aerozine50 UH25 HTP"); foreach (string n in "Oxidizer LqdOxygen LOX NTO MON1 MON3 MON10 MON15 MON20 MON25 NitricAcid IRFNA-III IRFNA-IV AK20 AK27 LqdFluorine ClF3 NitrousOxide HTP".Split(' ')) ox.Add(n);
        }
        public static void Read(ConfigNode n) { foreach (var b in n.GetNodes("BURNS")) { string f = (b.GetValue("as") ?? "").Trim(); bool self = false; b.TryGetValue("alone", ref self); foreach (string r in b.GetValues("resource")) if (f == "oxidizer") ox.Add(r.Trim()); else if (f == "nothing") what.Remove(r.Trim()); else if (f == "solid" || f == "kerolox" || f == "methalox" || f == "hydrolox" || f == "hypergolic") what[r.Trim()] = new Burns { fuel = f, self = self }; } }
        // how much is in it that burns, kg, and what the smoke of that is like
        public static double In(Part p, out Mix mix, out bool self, out bool solid)
        {
            Rules.Load(); mix = new Mix(); self = solid = false; double all = 0, need = 0, o = 0, alone = 0, hard = 0; if (p == null || p.Resources == null) return 0;
            foreach (PartResource r in p.Resources)
            {
                if (r == null || r.info == null || r.amount <= 0) continue; double kg = r.amount * r.info.density * 1000; Burns b; if (!what.TryGetValue(r.resourceName, out b)) { if (ox.Contains(r.resourceName)) o += kg; continue; }
                all += kg; if (b.self) alone += kg; else { mix.wants += (float)kg; need += kg * (b.fuel == "hydrolox" ? 5 : b.fuel == "methalox" ? 3 : 1.22); } switch (b.fuel) { case "hydrolox": mix.h2 += (float)kg; break; case "methalox": mix.ch4 += (float)kg; break; case "solid": mix.solid += (float)kg; hard += kg; break; case "hypergolic": mix.mono += (float)kg; break; }
            }
            if (all <= 0) return 0; float a = (float)all; mix.wants /= a; mix.h2 /= a; mix.ch4 /= a; mix.solid /= a; mix.mono /= a; mix.has = need > 0 ? Mathf.Clamp01((float)(o / need)) : 0; self = alone > all * 0.5; solid = hard > all * 0.5; return all;
        }
        public static void Drain(Part p, double kg) { double all = 0; foreach (PartResource r in p.Resources) if (r.amount > 0 && r.info.density > 0 && (what.ContainsKey(r.resourceName) || ox.Contains(r.resourceName))) all += r.amount * r.info.density * 1000; if (all <= 0) return; double left = Math.Max(1 - kg / all, 0); foreach (PartResource r in p.Resources) if (r.amount > 0 && r.info.density > 0 && (what.ContainsKey(r.resourceName) || ox.Contains(r.resourceName))) r.amount *= left; }
    }
    public partial class Core
    {
        internal readonly List<Leak> leaks = new List<Leak>(); internal int leaked, leakBlown; bool leakFault; const int MostLeaks = 10;
        // which craft just lost a part for good: only then does something burst. A stage let go or a piece that comes loose is no explosion
        readonly Dictionary<uint, float> died = new Dictionary<uint, float>(); void Dead(Part p) { if (p != null && p.vessel != null) { if (died.Count > 200) died.Clear(); died[p.vessel.persistentId] = Time.time; } }
        void LeakLinks(bool on) { if (on) GameEvents.onPartWillDie.Add(Dead); else GameEvents.onPartWillDie.Remove(Dead); if (on) { GameEvents.onPartJointBreak.Add(Torn); GameEvents.onPartWillDie.Add(Beside); } else { GameEvents.onPartJointBreak.Remove(Torn); GameEvents.onPartWillDie.Remove(Beside); } }
        void Torn(PartJoint j, float force) { if (force <= 0 || j == null) return; Open(j.Host, j.Target, 0.8f); Open(j.Target, j.Host, 0.8f); }   // staging lets go with no force
        void Beside(Part p) { if (p == null) return; Open(p.parent, p, 0.55f); if (p.children != null) foreach (var c in p.children) Open(c, p, 0.55f); }   // the part next to it blew up
        void Open(Part p, Part from, float chance)
        {
            if (leakFault || !Working || !Options.leaks || p == null || from == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || !p.vessel.loaded || body == null) return;
            try
            {
                foreach (var l in leaks) if (l.part == p) return; Mix mix; bool self, solid; float hull; double kg = Burn.In(p, out mix, out self, out solid); if (kg < 4 || dice.NextDouble() > chance) return;
                Leak worst = null; if (leaks.Count >= MostLeaks) { foreach (var l in leaks) if (worst == null || l.kg < worst.kg) worst = l; if (worst.kg >= kg) return; leaks.Remove(worst); }
                Vector3 c = p.transform.TransformPoint(p.CoMOffset), other = from.transform.position, at = (c + other) * 0.5f; float near = 1e9f; foreach (var col in p.GetComponentsInChildren<Collider>()) { var mc = col as MeshCollider; if (!col.enabled || col.isTrigger || mc != null && !mc.convex || col.GetComponentInParent<Part>() != p) continue; Vector3 q = col.ClosestPoint(other); float d = (q - other).sqrMagnitude; if (d < near) { near = d; at = q; } }
                { Vector3 z = p.prefabSize; float mid = z.x + z.y + z.z - Mathf.Max(z.x, Mathf.Max(z.y, z.z)) - Mathf.Min(z.x, Mathf.Min(z.y, z.z)); hull = mid > 0.05f ? mid * 0.75f : 9; } Vector3 dir = at - c; if (dir.sqrMagnitude < 0.01f) dir = other - c; if (dir.sqrMagnitude < 0.01f) dir = p.transform.up; float size = Mathf.Clamp(Mathf.Pow((float)kg / 1000, 1f / 3) * 0.9f, 0.25f, 2.2f); size = Mathf.Clamp(size, Mathf.Min(hull * 0.4f, 2.5f), Mathf.Max(hull, 0.2f)); dir = (dir.normalized + Ball() * 0.45f).normalized;
                leaks.Add(new Leak { part = p, at = p.transform.InverseTransformPoint(at), dir = p.transform.InverseTransformDirection(dir), last = Mathf.Clamp(2 + 0.9f * Mathf.Pow((float)kg, 1f / 3), 2.5f, 11) * Rnd(0.7f, 1.25f), size = size, push = solid ? Rnd(10, 20) : Rnd(3, 8), seed = Rnd(0, 99), heat = self ? 1 : mix.has, sooty = mix.Soot, ash = mix.Smoke, solid = solid, kg = kg, trail = new Trail { kind = "leak" } }); trails.Add(leaks[leaks.Count - 1].trail); leaked++;
            }
            catch (Exception e) { leakFault = true; Debug.LogWarning("[Billow] burning wreckage switched off: " + e); }
        }
        static bool Wreck(Vessel v) => v != null && v != FlightGlobals.ActiveVessel && !v.isEVA && v.GetCrewCount() == 0 && !v.IsControllable;   // only what nobody flies is pushed about and burnt empty
        static float Sputter(Leak l) { float left = 1 - l.age / l.last, n = Mathf.PerlinNoise(l.age * (l.solid ? 3 : 5), l.seed); return l.power * Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(left, 0)) * Mathf.Clamp01(l.age / 0.12f) * Mathf.Clamp01(l.solid ? 0.7f + 0.5f * n : 0.35f + n * 0.9f)); }
        // the fire changes its mind: weak, steady, a strong jet, or almost out for a moment. A strong one may tear the tank open: it flares up and blows. True = now
        bool Mood(Leak l, float dt)
        {
            if (l.doom > 0) { l.want = 3.6f; if ((l.doom -= dt) <= 0) return true; }
            else if (l.age >= l.next)
            {
                double x = dice.NextDouble(); if (x < 0.14) { l.want = 0.04f; l.next = l.age + Rnd(0.1f, 0.45f); } else if (x < 0.5) { l.want = Rnd(0.15f, 0.5f); l.next = l.age + Rnd(0.3f, 1.6f); } else if (x < 0.8) { l.want = Rnd(0.6f, 1.3f); l.next = l.age + Rnd(0.3f, 1.4f); } else { l.want = Rnd(1.7f, 3.2f); l.next = l.age + Rnd(0.25f, 1.1f); }
            }
            l.power += (l.want - l.power) * (1 - Mathf.Exp(-dt / (l.want > l.power ? 0.07f : 0.16f)));
            if (l.doom < 0 && l.power > 1.6f && l.heat > 0.4f && l.kg > 20 && l.age > 0.5f && dice.NextDouble() < dt * 0.4f && Wreck(l.part.vessel) && !CheatOptions.NoCrashDamage) l.doom = Rnd(0.15f, 0.45f); return false;
        }
        void LeakPush()
        {
            if (leaks.Count == 0 || leakFault || !Options.leaks) return;
            try
            {
                float dt = Time.fixedDeltaTime; foreach (var l in leaks)
                {
                    var p = l.part; if (p == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || !Wreck(p.vessel) || p.rb == null) continue; float f = Sputter(l), mass = Mathf.Max((float)p.vessel.GetTotalMass(), 0.02f), speed = l.heat > 0.05f ? (l.solid ? 900 : 380) : 70, most = (float)(l.kg / l.last) * speed / 1000;   // never more than the fuel could give, kN
                    float push = Mathf.Min(mass * l.push, most) * f * Mathf.Lerp(0.3f, 1, l.heat); Vector3 way = -p.transform.TransformDirection(l.dir) * push; if (p.rb.angularVelocity.magnitude < 3.5f) p.AddForceAtPosition(way, p.transform.TransformPoint(l.at)); else p.AddForce(way); if (!CheatOptions.InfinitePropellant) Burn.Drain(p, l.kg / l.last * f * dt);
                }
            }
            catch (Exception e) { leakFault = true; Debug.LogWarning("[Billow] burning wreckage switched off: " + e); }
        }
        void Leaking(float dt)
        {
            List<Part> burst = null; for (int i = leaks.Count - 1; i >= 0; i--)
            {
                var l = leaks[i]; var p = l.part; l.age += dt; if (p == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || l.age > l.last || !Options.leaks) { leaks.RemoveAt(i); continue; }
                if (Mood(l, dt)) { (burst ?? (burst = new List<Part>())).Add(p); leaks.RemoveAt(i); continue; } float f = Sputter(l); if (f < 0.03f) continue; float wide = Mathf.Sqrt(f); Vector3 at = p.transform.TransformPoint(l.at), dir = p.transform.TransformDirection(l.dir), v = Speed(p);
                double pa = body.atmosphere ? body.GetPressure(Local(at).magnitude - body.Radius) * 1000 : 0; float lp = Mathf.Log10(Mathf.Max((float)pa, 1e-3f)), breath = body.atmosphere && body.atmosphereContainsOxygen ? Step(2.7f, 4.3f, lp) : 0, fire = Mathf.Max(l.heat, breath), air = Step(0.5f, 3.2f, lp); if (air < 0.02f) continue; l.heat = Mathf.MoveTowards(l.heat, fire, dt * 3);
                Color ash = Color.Lerp(new Color(0.88f, 0.89f, 0.91f), l.solid ? l.ash : l.ash * 0.62f, fire); ash.a = 1; float dark = Mathf.Lerp(0.35f, 1, fire) * (l.solid ? 1.5f : Mathf.Lerp(0.25f, 1, l.sooty));
                Feed(l.trail, at + dir * (0.15f * l.size), v, dir * (0.35f + 0.65f * f), 0.2f + 0.42f * l.size * wide, 18 + 105 * l.size * f, 3.4f * l.size * wide * dark * air, 0, l.solid ? 26 : 11, 1, fire > 0.1f ? -13 * fire * Mathf.Lerp(0.5f, 1, Mathf.Clamp01(f)) : 0, ash, 0, new[] { p.flightID }, cool: l.solid ? 5 : 3.2f, carry: 0.12f);
            }
            if (burst != null) foreach (var p in burst) if (p != null && p.State != PartStates.DEAD) { leakBlown++; p.explode(); }
        }
    }
}
