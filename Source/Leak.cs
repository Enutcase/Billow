using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // A tank or booster that is torn off with fuel in it does not just fall: the fuel burns out of the tear, pushes the piece along and leaves a trail.
    // Goes by what is in the part, never by its name, so parts of any mod count. What burns, and as what, is in SmokeRules.cfg (BURNS nodes; other mods can add some)
    class Burns { public string fuel = "kerolox"; public bool self; }
    class Leak { public Part part; public Vector3 at, dir; public float age, last, size, push, seed, heat, sooty; public Color ash; public Fuel fuel; public float hole, burstAt = -9; public int phase; public Vector3 kick; public float power = 1, want = 1, next, doom = -1, blow = -1; public bool solid; public double kg; public Trail seep; public float fury; /* 0 = a little smoke, 1 = the tank bursts open under pressure */ public float rate; /* kg a second that feed the jet */ }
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
        internal readonly List<Leak> leaks = new List<Leak>(); internal int leaked, leakBlown; bool leakFault;
        // which craft just lost a part for good: only then does something burst. A stage let go or a piece that comes loose is no explosion
        readonly Dictionary<uint, float> died = new Dictionary<uint, float>(); void Dead(Part p) { if (p != null && p.vessel != null) { if (died.Count > 200) died.Clear(); died[p.vessel.persistentId] = Time.time; } }
        void LeakLinks(bool on) { if (on) GameEvents.onPartWillDie.Add(Dead); else GameEvents.onPartWillDie.Remove(Dead); if (on) { GameEvents.onPartJointBreak.Add(Torn); GameEvents.onPartWillDie.Add(Beside); } else { GameEvents.onPartJointBreak.Remove(Torn); GameEvents.onPartWillDie.Remove(Beside); } }
        // Hard hits. How fast two things met decides what becomes of the wreckage: full tanks near the place mostly go up within the first second, and what lives through that and spills fuel mostly blows up later (user, 2026-12-25).
        // Only what nobody flies: see Wreck. A stage that is let go hits nothing and tears nothing
        class Hit { public Vector3d at; public float speed, time; public double kg; public Vector3d spot; public Mix mix; public Vector3 vel, axis; } static readonly List<Hit> hits = new List<Hit>(); static readonly HashSet<Part> judged = new HashSet<Part>(); const float Hard = 60, Around = 55, Later = 1.5f; internal static int blownAtOnce;
        internal static void Bump(Part __instance, Collision __0)
        {
            float s = __0.relativeVelocity.magnitude; if (s < Hard || !Working || !Options.leaks || CheatOptions.NoCrashDamage || __instance == null || __instance.vessel == null || __instance.vessel.packed) return;
            var b = __instance.vessel.mainBody; Vector3d at = b.GetRelSurfacePosition(__instance.transform.position); foreach (var h in hits) if (Time.time - h.time < 0.25f && (h.at - at).magnitude < 20) { h.speed = Mathf.Max(h.speed, s); return; } if (hits.Count >= 16) return;
            var n = new Hit { at = at, speed = s, time = Time.time }; hits.Add(n); var o = __0.collider != null ? __0.collider.GetComponentInParent<Part>() : null; if (o == null || o.vessel == null || o.vessel == __instance.vessel || o.vessel.isEVA) return;
            // Two craft: where they meet both are crushed and part of their fuel burns there, at once, before the halves have gone on. Without it nothing was left between two fireballs far apart (user, 2026-12-25)
            foreach (var h in hits) if (h != n && h.kg > 0) return; double most = 0; float mass = 0; Vector3 mv = Vector3.zero; Vector3 w = __instance.transform.position; foreach (var v in new[] { __instance.vessel, o.vessel }) foreach (var p in v.parts) { if (p == null || p.State == PartStates.DEAD || (p.transform.position - w).sqrMagnitude > 24 * 24) continue; float m1 = p.mass + p.resourceMass; mass += m1; mv += (p.rb != null ? p.rb.velocity : v.rootPart.rb != null ? v.rootPart.rb.velocity : Vector3.zero) * m1; Mix x; bool self, solid; double kg = Burn.In(p, out x, out self, out solid); n.kg += kg; if (kg > most) { most = kg; n.mix = x; } }
            n.kg *= 0.32; n.spot = QuaternionD.Inverse((QuaternionD)b.bodyTransform.rotation) * ((Vector3d)w - b.position); n.vel = mv / Mathf.Max(mass, 0.01f) + (Vector3)Krakensbane.GetFrameVelocity(); n.axis = __0.relativeVelocity / s;
        }
        static float Struck(Part p, float reach) { if (hits.Count == 0) return 0; Vector3d at = p.vessel.mainBody.GetRelSurfacePosition(p.transform.position); float s = 0; foreach (var h in hits) if ((h.at - at).magnitude < reach + 0.5f * h.speed * (Time.time - h.time)) s = Mathf.Max(s, h.speed); return s; }
        Vector3 crush;   // set while the blast at the place of a crash is made: the way the two came together. It is squeezed out to the sides
        void Judge()
        {
            if (hits.Count == 0) { if (judged.Count > 0) judged.Clear(); return; } hits.RemoveAll(h => Time.time - h.time > Later); if (hits.Count == 0) return;
            foreach (var h in hits) if (h.kg > 150 && Time.time - h.time > 0.03f) { float kg = (float)h.kg; h.kg = -1; var b = body; crush = LocalDir((Vector3d)h.axis); try { Explode((Vector3)(b.position + (QuaternionD)b.bodyTransform.rotation * h.spot), h.vel, kg, 2, h.mix, false, null, 3); } finally { crush = Vector3.zero; } }
            foreach (var v in FlightGlobals.VesselsLoaded)   // pieces come loose over several frames (Crash.cs), so each is judged once, when it has become wreckage
            {
                if (v.packed || !Wreck(v)) continue; foreach (var p in v.parts)
                {
                    if (p == null || p.State == PartStates.DEAD || p.resourceMass < 0.05f || judged.Contains(p) || Crash.Condemned(p)) continue; float s = Struck(p, Around); if (s <= 0) continue; judged.Add(p); Mix m; bool self, solid; if (Burn.In(p, out m, out self, out solid) < 50 || !self && m.has < 0.4f && !body.atmosphereContainsOxygen) continue;
                    if (dice.NextDouble() < Mathf.Lerp(0.3f, 0.55f, Mathf.InverseLerp(Hard, 300, s)) * Tune.burnBlow.v) { blownAtOnce++; { float late = Rnd(0, 1); Crash.Blow(p, 0.02f + 0.5f * late * late); } } else Open(p, null, 1);   // it lives, but not in one piece: it spills its fuel, burns, and mostly blows up a few seconds later
                }
            }
        }
        void Torn(PartJoint j, float force) { if (force <= 0 || j == null || rips.Count > 200) return; if (Opens(j.Host, j.Target, false)) rips.Add(new Rip { part = j.Host, from = j.Target, time = Time.time }); if (Opens(j.Target, j.Host, false)) rips.Add(new Rip { part = j.Target, from = j.Host, time = Time.time }); }
        // Autostruts and the joints of other mods break too, or are made anew, while the tank stays where it is: a craft waiting on the pad burned (GitHub issue 1). So a tear waits until the two are no longer one craft. In a big crash that takes a few frames, see Crash.cs
        class Rip { public Part part, from; public float time; } readonly List<Rip> rips = new List<Rip>(); internal int ripped, ripsWhole;
        static bool Gone(Part p) => p == null || p.State == PartStates.DEAD || p.vessel == null;
        void Rips()
        {
            for (int i = rips.Count - 1; i >= 0; i--)
            {
                var r = rips[i]; if (Gone(r.part)) { rips.RemoveAt(i); continue; }
                if (Gone(r.from) || r.from.vessel != r.part.vessel) { rips.RemoveAt(i); ripped++; Open(r.part, r.from, 0.8f); } else if (Time.time - r.time > 1.5f) { rips.RemoveAt(i); ripsWhole++; }
            }
        }   // staging lets go with no force
        void Beside(Part p) { if (p == null || !Crash.Blasted(p)) return; if (Opens(p.parent, p, true)) Open(p.parent, p, 0.55f); if (p.children != null) foreach (var c in p.children) if (Opens(c, p, true)) Open(c, p, 0.55f); }
        // Fuel only runs out where a fuel line or the wall of a tank broke. A fin, an aerial, a nose cone or a strut that comes off leaves the tank whole, and so does whatever is built to let go; any part with 4 kg of fuel used to sputter, cabins with their few litres for the thrusters as well (user, 2026-12-27)
        static bool LetsGo(Part p) { for (int i = 0; i < p.Modules.Count; i++) { var m = p.Modules[i]; if (m is ModuleDecouplerBase || m is ModuleDockingNode || m is LaunchClamp || m is ModuleProceduralFairing || m is ModuleParachute) return true; } return false; }
        static bool Cabin(Part p) { if (p.CrewCapacity > 0) return true; for (int i = 0; i < p.Modules.Count; i++) if (p.Modules[i] is ModuleCommand) return true; return false; }
        static bool Piped(Part p) { for (int i = 0; i < p.Modules.Count; i++) if (p.Modules[i] is ModuleEngines) return true; foreach (PartResource r in p.Resources) if (r != null && r.maxAmount > 0 && (Burn.what.ContainsKey(r.resourceName) || Burn.ox.Contains(r.resourceName))) return true; return false; }   // an engine, or another tank: a line ran between the two
        static bool Opens(Part p, Part from, bool died)
        {
            if (p == null || from == null || p.Resources == null || p.Resources.Count == 0) return false; if (p.vessel != null && p.vessel.mainBody != null && Struck(p, 6) > 0) return true;   // a hard hit crushes the wall itself
            if (Cabin(p) || LetsGo(p) || LetsGo(from)) return false; Mix m; bool self, solid; Burn.In(p, out m, out self, out solid); if (died) { Mix m2; bool a, b; if (Burn.In(from, out m2, out a, out b) > 25) return true; }   // the blast of a full neighbour tears it open
            return !solid && !Cabin(from) && Piped(from);   // the casing of a booster is a pressure vessel of its own: nothing runs out of it when a joint breaks
        }   // the part next to it blew up
        void Open(Part p, Part from, float chance)
        {
            if (leakFault || !Working || !Options.leaks || Budget.Leaks <= 0 || p == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || !p.vessel.loaded || body == null || Crash.Condemned(p)) return;
            try
            {
                foreach (var l in leaks) if (l.part == p) return; Mix mix; bool self, solid; float hull; double kg = Burn.In(p, out mix, out self, out solid); if (kg < Mathf.Max(4, 150 * p.mass) /* the last dregs of a tank do not feed a jet */ || dice.NextDouble() > chance * Tune.burnChance.v) return;
                Leak worst = null; if (leaks.Count >= Budget.Leaks) { foreach (var l in leaks) if (worst == null || l.kg < worst.kg) worst = l; if (worst.kg >= kg) return; leaks.Remove(worst); }
                Vector3 c = p.transform.TransformPoint(p.CoMOffset), other = from != null ? from.transform.position : c + (Mathf.Abs(Ball().x) < 0.35f ? p.transform.right : p.transform.up * Mathf.Sign(Rnd(-1, 1))) * 3, at = (c + other) * 0.5f; float near = 1e9f; foreach (var col in p.GetComponentsInChildren<Collider>()) { var mc = col as MeshCollider; if (!col.enabled || col.isTrigger || mc != null && !mc.convex || col.GetComponentInParent<Part>() != p) continue; Vector3 q = col.ClosestPoint(other); float d = (q - other).sqrMagnitude; if (d < near) { near = d; at = q; } }
                Vector3 dir = at - c; if (dir.sqrMagnitude < 0.01f) dir = other - c; if (dir.sqrMagnitude < 0.01f) dir = p.transform.up; dir.Normalize(); hull = Hole(p, ref dir, ref at); dir = (dir + Ball() * 0.16f).normalized; float cubed = Mathf.Pow((float)kg, 1f / 3);
                var f = new Fuel { name = "wreck", soot = solid ? 95 : Mathf.Lerp(1.5f, 14, mix.Soot), water = 0.12f, contrail = 5e-5f, sootLife = solid ? 34 : 20, glow = 1.15f, ash = mix.Smoke, flame = new Color(2.3f, 1.15f, 0.42f) };
                // A small tank with a wide mouth is empty at once, a long one takes its time: the mass over the area of the hole. By the mass alone 500 kg sputtered for nine seconds out of a hole as wide as the tank (user, 2026-12-27). What pours out faster than twice the old rate is lost as spray and does not add to the jet. The grain of a booster burns, it does not run out: three times as long
                float slow = Mathf.Clamp(2 + 0.9f * cubed, 2.5f, 11), lasts = Mathf.Min(slow, 0.7f + (float)kg * (solid ? 3 : 1) / (2000 * Mathf.Max(hull * hull, 0.01f))) * Rnd(0.7f, 1.25f) * Tune.burnLast.v; lasts = Mathf.Max(lasts, 0.3f); float fury = Fury(solid, Struck(p, Around) > 0), share = Mathf.Lerp(0.06f, 1, fury); lasts *= Mathf.Lerp(2, 1, fury); if (!solid && fury < 0.22f) lasts = Mathf.Max(lasts, Rnd(10, 22) * Tune.burnLast.v);   // a small leak loses little, and for longer
                leaks.Add(new Leak { part = p, at = p.transform.InverseTransformPoint(at), dir = p.transform.InverseTransformDirection(dir), last = lasts, fury = fury, rate = (float)kg / lasts * Mathf.Min(1, 2 * lasts / slow) * share, size = hull, hole = hull, push = (solid ? Rnd(10, 20) : Rnd(3, 8)) * Tune.burnPush.v, seed = Rnd(0, 99), heat = self ? 1 : mix.has, sooty = mix.Soot, ash = mix.Smoke, solid = solid, kg = kg, fuel = f, power = 0.2f, want = Mathf.Lerp(0.9f, 3.2f, fury), next = Rnd(0.18f, 0.35f), phase = 1 }); leaked++; { var l = leaks[leaks.Count - 1]; if (dice.NextDouble() < (Struck(p, Around * 2) > 0 ? 0.9f : 0.65f) * Tune.burnBlow.v) l.blow = l.last * Rnd(0.06f, 0.55f); }   // settled when it tears: most burn for a while and then blow up
            }
            catch (Exception e) { leakFault = true; Debug.LogWarning("[Billow] burning wreckage switched off: " + e); }
        }
        // How wide the torn end is, read from the part's own mesh as for the nozzles: what lies in the last slice towards the tear. A tear in the side is as wide as the part there, not as long as the whole tank
        static readonly Dictionary<string, Vector4> holes = new Dictionary<string, Vector4>();
        static float Hole(Part p, ref Vector3 dir, ref Vector3 at)
        {
            Transform t = p.transform; Vector3 dl = t.InverseTransformDirection(dir); { float ax = Mathf.Abs(dl.x), ay = Mathf.Abs(dl.y), az = Mathf.Abs(dl.z); if (ay > 0.8f) dl = Vector3.up * Mathf.Sign(dl.y); else { dl.y = 0; dl.Normalize(); } }   /* parts are built along y */
            string key = (p.partInfo != null ? p.partInfo.name : p.name) + "|" + (p.variants != null && p.variants.SelectedVariant != null ? p.variants.SelectedVariant.Name : "") + "|" + p.scaleFactor.ToString("0.00") + "|" + Mathf.RoundToInt(dl.x * 4) + "," + Mathf.RoundToInt(dl.y * 4) + "," + Mathf.RoundToInt(dl.z * 4); Vector4 h;
            if (!holes.TryGetValue(key, out h))
            {
                var all = new List<Vector3>(); foreach (var mf in p.GetComponentsInChildren<MeshFilter>()) { var m = mf.sharedMesh; var re = mf.GetComponent<MeshRenderer>(); if (m == null || !m.isReadable || re == null || !re.enabled || mf.GetComponentInParent<Part>() != p) continue; string n = mf.name.ToLowerInvariant(); if (n.Contains("plume") || n.Contains("flame") || n.Contains("shroud") || n.Contains("fairing") || n.StartsWith("fx") || re.sharedMaterial != null && re.sharedMaterial.shader != null && re.sharedMaterial.shader.name.Contains("Waterfall")) continue; var v = m.vertices; int step = Mathf.Max(1, v.Length / 1500); for (int i = 0; i < v.Length; i += step) all.Add(t.InverseTransformPoint(mf.transform.TransformPoint(v[i]))); }
                Vector3 e = Vector3.Cross(dl, Mathf.Abs(dl.y) < 0.8f ? Vector3.up : Vector3.right).normalized, f = Vector3.Cross(dl, e); h = Vector4.zero;
                if (all.Count > 20)
                {
                    var s = new List<float>(); foreach (var q in all) s.Add(Vector3.Dot(q, dl)); s.Sort(); float hi = s[(int)(s.Count * 0.985f)], lo = s[(int)(s.Count * 0.015f)], from = hi - 0.14f * (hi - lo) - 0.01f; var a = new List<float>(); var b = new List<float>(); foreach (var q in all) if (Vector3.Dot(q, dl) >= from) { a.Add(Vector3.Dot(q, e)); b.Add(Vector3.Dot(q, f)); }
                    if (a.Count > 6) { a.Sort(); b.Sort(); int c = a.Count, i0 = (int)(c * 0.03f), i1 = c - 1 - i0; float wa = (a[i1] - a[i0]) * 0.5f, wb = (b[i1] - b[i0]) * 0.5f, small = Mathf.Min(wa, wb), big = Mathf.Min(Mathf.Max(wa, wb), 1.5f * small); Vector3 mid = dl * hi + e * ((a[i1] + a[i0]) * 0.5f) + f * ((b[i1] + b[i0]) * 0.5f); h = new Vector4(mid.x, mid.y, mid.z, Mathf.Sqrt(small * big)); }
                }
                if (h.w < 0.03f) { Vector3 z = p.prefabSize; float x1 = Mathf.Abs(dl.y) > 0.8f ? Mathf.Min(z.x, z.z) : Mathf.Min(Mathf.Min(z.x, z.z), z.y); Vector3 mid = Vector3.Scale(dl, z) * 0.5f; h = new Vector4(mid.x, mid.y, mid.z, Mathf.Clamp(x1 * 0.5f, 0.1f, 5)); }
                holes[key] = h;
            }
            dir = t.TransformDirection(dl); at = t.TransformPoint(new Vector3(h.x, h.y, h.z)); return h.w;
        }
        static bool Wreck(Vessel v) => v != null && v != FlightGlobals.ActiveVessel && !v.isEVA && v.GetCrewCount() == 0 && !v.IsControllable;   // only what nobody flies is pushed about and burnt empty
        static float Sputter(Leak l) { float left = Mathf.Clamp01(1 - l.age / l.last), n = Mathf.PerlinNoise(l.age * 17, l.seed), m = Mathf.PerlinNoise(l.age * 5, l.seed + 40); return Mathf.Clamp(l.power * Mathf.Sqrt(left) * Mathf.Clamp01(l.age / 0.03f + 0.3f) * (0.62f + 0.5f * n + 0.25f * m), 0.04f, 3.2f); }
        // the fire changes its mind: weak, steady, a strong jet, or almost out for a moment. A strong one may tear the tank open: it flares up and blows. True = now
        bool Mood(Leak l, float dt)
        {
            if (l.doom > 0) { l.want = 3.6f; if ((l.doom -= dt) <= 0) return true; }
            else if (l.age >= l.next)
            {
                // it chokes, then bursts open: pressure builds up behind whatever blocks the hole. Phases: 1 burst, 2 burning on, 0 choked
                if (l.phase == 1) { l.phase = 2; l.want = Rnd(0.22f, 0.7f); l.next = l.age + Rnd(0.15f, 0.6f); }
                else if (l.phase == 2 && dice.NextDouble() < 0.65) { l.phase = 0; l.want = 0.03f; l.next = l.age + Rnd(0.10f, 0.40f); }
                else { l.phase = 1; l.want = Mathf.Lerp(Rnd(0.8f, 1.2f), Rnd(2.0f, 3.4f), l.fury); l.next = l.age + Rnd(0.09f, 0.30f) * Mathf.Lerp(3, 1, l.fury); l.kick = Ball() * Rnd(0.10f, 0.34f) * l.fury; }
            }
            l.power += (l.want - l.power) * (1 - Mathf.Exp(-dt / (l.want > l.power ? 0.02f : 0.13f)));
            if (l.doom < 0 && l.blow > 0 && l.age > l.blow && l.heat > 0.4f && l.kg > 20 && l.age > 0.5f && Wreck(l.part.vessel) && !CheatOptions.NoCrashDamage) l.doom = Rnd(0.15f, 0.45f); return false;
        }
        // How fast it comes out, m/s. A tank holds a few bar and a hole has no nozzle: fuel pours and burns in the open. Only the casing of a booster is under real pressure. It was 420 and 900 for all of them
        static float Exit(Leak l) => (l.solid ? Mathf.Lerp(150, 450, l.fury) : Mathf.Lerp(3, 110, Mathf.Pow(l.fury, 1.4f)) * Mathf.Lerp(0.6f, 1, l.heat)) * Tune.burnForce.v;
        float Fury(bool solid, bool struck) { double d = dice.NextDouble(); float x = solid ? Rnd(0.45f, 1) : d < 0.6 ? Rnd(0, 0.15f) : d < 0.88 ? Rnd(0.25f, 0.55f) : Rnd(0.7f, 1); return Mathf.Clamp01(x + (struck ? 0.2f : 0)); }
        void LeakPush()
        {
            if (leaks.Count == 0 || leakFault || !Options.leaks) return;
            try
            {
                float dt = Time.fixedDeltaTime; foreach (var l in leaks)
                {
                    var p = l.part; if (p == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || !Wreck(p.vessel) || p.rb == null) continue; float f = Mathf.Min(Sputter(l), 1.6f), mass = Mathf.Max((float)p.vessel.GetTotalMass(), 0.02f), speed = Exit(l), most = l.rate * speed / 1000;   // never more than the fuel could give, kN
                    float push = Mathf.Min(mass * l.push * Mathf.Lerp(0.05f, 0.6f, l.fury), most) * f * Mathf.Lerp(0.3f, 1, l.heat); Vector3 way = -p.transform.TransformDirection(l.dir) * push; if (p.rb.angularVelocity.magnitude < 3.5f) p.AddForceAtPosition(way, p.transform.TransformPoint(l.at)); else p.AddForce(way); if (!CheatOptions.InfinitePropellant) Burn.Drain(p, l.kg / l.last * f * Mathf.Lerp(0.06f, 1, l.fury) * dt);
                }
            }
            catch (Exception e) { leakFault = true; Debug.LogWarning("[Billow] burning wreckage switched off: " + e); }
        }
        void Leaking(float dt)
        {
            leaks.RemoveAll(l => Crash.Condemned(l.part));   // the places are for what lives
            List<Part> burst = null; for (int i = leaks.Count - 1; i >= 0; i--)
            {
                var l = leaks[i]; var p = l.part; l.age += dt; if (p == null || p.State == PartStates.DEAD || p.vessel == null || p.vessel.packed || l.age > l.last || !Options.leaks) { leaks.RemoveAt(i); continue; }
                int was = l.phase; if (Mood(l, dt)) { (burst ?? (burst = new List<Part>())).Add(p); leaks.RemoveAt(i); continue; } if (l.phase == 1 && (was != 1 || l.burstAt < 0)) { l.burstAt = l.age; Spit(l); }
            }
            if (burst != null) foreach (var p in burst) if (p != null && p.State != PartStates.DEAD) { leakBlown++; p.explode(); }
        }
        // each burst knocks the smoke around it, and a big hole throws out burning bits
        void Spit(Leak l)
        {
            if (!body.atmosphere || l.fury < 0.2f) return; Vector3 at = l.part.transform.TransformPoint(l.at), dir = l.part.transform.TransformDirection(l.dir); Vector3d w = Local(at); float rho = Rho(w.magnitude - body.Radius); if (rho < 0.02f) return; Push(w, 2.5f + 3 * l.hole, Mathf.Clamp01(rho / 1.2f) * 0.6f * l.fury);
            int n = l.hole < 0.3f || l.heat < 0.3f || l.fury < 0.4f ? 0 : l.age < 0.2f ? 3 : dice.NextDouble() < 0.6 ? 1 : 0; Vector3 v = LocalDir((Vector3d)Speed(l.part)), d = LocalDir((Vector3d)dir); for (int i = 0; i < n && chunks.Count < 20; i++) chunks.Add(new Chunk { at = w, vel = v + (d + Ball() * 0.45f).normalized * Rnd(28, 75) * Mathf.Lerp(0.4f, 0.8f, l.fury), last = Rnd(1.2f, 3.2f), size = Mathf.Clamp(l.hole * Rnd(0.12f, 0.3f), 0.08f, 0.6f), trail = new Trail { kind = "chunk" } });
        }
        public static string leakNote = "";
        // Smoke that comes out of a small tear at walking pace: what carries it is its own heat, and the craft flies away from it
        void Seep(Leak l, Vector3 at, Vector3 dir, float pa)
        {
            if (pa < 300) return; { float turn1 = l.seed * 2.4f; Vector3 rim = l.part.transform.right * Mathf.Cos(turn1) + l.part.transform.forward * Mathf.Sin(turn1); if (Mathf.Abs(Vector3.Dot(dir, l.part.transform.up)) > 0.7f) { at += rim * l.hole; dir = (rim + dir * 0.3f).normalized; } }   /* a small tear between two tanks opens at the rim, not in the middle, where the hull hid it */ float left = Mathf.Clamp01(1 - l.age / l.last), n1 = Mathf.PerlinNoise(l.age * 1.7f, l.seed), n2 = Mathf.PerlinNoise(l.seed, l.age * 2.3f), r = Mathf.Clamp(l.hole * 0.30f, 0.12f, 0.6f) * (0.7f + 0.6f * n1), much = Mathf.Clamp01(l.age / 0.5f) * Mathf.Sqrt(left) * (0.45f + 0.9f * n2); Vector3 v = Speed(l.part), up = (at - (Vector3)origin).normalized; float u = v.magnitude; if (l.seep == null || !trails.Contains(l.seep)) { if (trails.Count > Budget.Trails(260)) return; l.seep = new Trail { kind = "seep" }; trails.Add(l.seep); }
            var q = new Node { pos = Local(at + dir * (r * 0.5f)), vel = LocalDir((Vector3d)(v * Mathf.Min(0.03f, 1.5f / Mathf.Max(u, 1)) + dir * (1.2f + 6 * l.fury) + Ball() * 0.35f)), r0 = r, show = 1, soot = r * Mathf.Lerp(4, 10, l.sooty) * much * Options.density * Tune.puffThick.v, wetLife = 1, sootLife = 8 * Tune.puffLife.v, glow = 0, cool = 3, lin = 0.6f, grow = 0.4f + 0.9f * r, drag = 0.8f, lift = (1.6f + 2 * r) * Hot * Tune.rise.v * Mathf.Sqrt(Mathf.Clamp01(pa / 101325)), ash = l.fuel.ash.a > 0 ? Color.Lerp(l.ash, new Color(0.45f, 0.45f, 0.46f), 0.35f) : l.ash };
            fed.Add(l.seep); l.seep.Put(q, true, Mathf.Max(0.5f, u * 0.05f), 0.13f);
        }
        // A leak is an engine nobody asked for: a real jet out of a hole as wide as the torn end, with the thrust that the fuel lost each second gives. So everything that holds for engines holds here too: calm air, tumbling, the ground, other smoke (user, 2026-12-24)
        void LeakGuns()
        {
            if (!body.atmosphere) return; foreach (var l in leaks)
            {
                var p = l.part; if (p == null || p.vessel == null) continue; float f = Sputter(l); Vector3 at = p.transform.TransformPoint(l.at), flap = new Vector3(Mathf.PerlinNoise(l.age * 7, l.seed + 3) - 0.5f, Mathf.PerlinNoise(l.age * 7, l.seed + 13) - 0.5f, Mathf.PerlinNoise(l.age * 7, l.seed + 23) - 0.5f) * 0.42f, dir = p.transform.TransformDirection((l.dir + flap + l.kick).normalized);   /* no nozzle holds it straight: it flaps, and each burst breaks out to another side */ double alt = Local(at).magnitude - body.Radius, pa = body.GetPressure(alt) * 1000; if (Sea > 0 && alt < 0.3) continue;
                float lp = Mathf.Log10(Mathf.Max((float)pa, 1e-3f)), breath = body.atmosphereContainsOxygen ? Step(2.7f, 4.3f, lp) : 0, fire = Mathf.Max(l.heat, breath); l.heat = Mathf.MoveTowards(l.heat, fire, Time.deltaTime * 3);
                if (!l.solid && l.fury < 0.22f) { Seep(l, at, p.transform.TransformDirection(l.dir), (float)pa); continue; }
                float flow = l.rate * f, speed = Exit(l), th = Mathf.Max(flow * speed, 60); Color ash = Color.Lerp(new Color(0.88f, 0.89f, 0.91f), l.solid ? l.ash : l.ash * 0.6f, l.heat); ash.a = 1; l.fuel.ash = ash; l.fuel.glow = (l.solid ? 1.25f : 0.84f) * l.heat * Mathf.Lerp(0.4f, 1, l.fury * 2);   /* burning fuel is orange, only the grains of a booster are white-hot */ l.fuel.flame = new Color(2.3f, 1.15f, 0.42f) * l.heat;
                uint id = p.flightID ^ 0x9E3779B9u; var g = new Gun { pos = at, dir = dir, thrust = th, mdot = flow, r0 = Mathf.Sqrt(th / 1.6e6f), fuel = l.fuel, id = id, all = new[] { id }, part = p, top = 999, lip = l.hole * Mathf.Lerp(0.3f, 1, l.fury * 1.5f), rim = 0 }; guns.Add(g); vents.Add(g); groups.Add(new List<Gun> { g }); leakNote = "hole " + l.hole.ToString("0.00") + " thrust " + (th / 1000).ToString("0.0") + " kN flow " + flow.ToString("0") + " kg/s";
            }
        }
    }
}
