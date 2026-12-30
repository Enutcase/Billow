using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Small things around a craft (user, 2026-12-27): cold tanks that vent on the pad, puffs of the control thrusters, the dirty first puff and the last wisp of an engine
    public partial class Core
    {
        // ---- cold tanks. Liquid oxygen, hydrogen and methane boil all the time; what boils off is let out, and it chills the damp air to a white mist that sinks. The valves close before lift-off
        class Valve { public Part part; public Vector3 at, dir; public float size, seed, next = -1, till, puff; } class Column { public Part part; public Vector3 top, foot, side; public float r, seed; public double kg; public List<Trail> sheet; public Vector3d began; } class Cold { public int parts; public float known = -99, open, soak, shed = -1, last; public readonly List<Valve> valves = new List<Valve>(); public readonly List<Column> columns = new List<Column>(); }
        readonly Dictionary<uint, Cold> colds = new Dictionary<uint, Cold>(); static readonly HashSet<string> boils = new HashSet<string> { "Oxidizer", "LqdOxygen", "LOX", "LqdHydrogen", "LH2", "LqdMethane", "Methane" }; public static string extraNote = "";
        static double Chilled(Part p) { double kg = 0; foreach (PartResource r in p.Resources) if (r != null && r.info != null && r.amount > 0 && boils.Contains(r.resourceName)) kg += r.amount * r.info.density * 1000; return kg; }
        void Taps(Vessel v, Cold c)
        {
            c.known = Time.time; c.parts = v.parts.Count; c.valves.Clear(); var all = new List<KeyValuePair<double, Part>>(); foreach (var p in v.parts) { if (p == null || p.State == PartStates.DEAD || p.Resources == null) continue; double kg = Chilled(p); if (kg > 300) all.Add(new KeyValuePair<double, Part>(kg, p)); } all.Sort((a, b) => b.Key.CompareTo(a.Key));
            Vector3 up = (v.CoM - (Vector3)origin).normalized; Stack(c, all, up); int most = Budget.Trails(6); foreach (var x in all)
            {
                if (c.valves.Count >= most) break; Part p = x.Value; Vector3 mid = p.transform.TransformPoint(p.CoMOffset), away = Vector3.ProjectOnPlane(mid - v.CoM, up); if (away.magnitude < 0.5f) away = Quaternion.AngleAxis(c.valves.Count * 137.5f + 20, up) * Vector3.ProjectOnPlane(v.transform.right, up); away.Normalize();
                float tall = Mathf.Min(p.prefabSize.y, 12) * 0.32f; Vector3 from = mid + up * tall + away * 20, at = mid + up * tall; float near = 1e9f; foreach (var col in p.GetComponentsInChildren<Collider>()) { var mc = col as MeshCollider; if (!col.enabled || col.isTrigger || mc != null && !mc.convex || col.GetComponentInParent<Part>() != p) continue; Vector3 q = col.ClosestPoint(from); float d = (q - from).sqrMagnitude; if (d < near) { near = d; at = q; } } if (near > 1e8f) continue;
                c.valves.Add(new Valve { part = p, at = p.transform.InverseTransformPoint(at), dir = p.transform.InverseTransformDirection(away), size = Mathf.Clamp(0.13f * Mathf.Pow((float)x.Key / 1000, 0.25f), 0.09f, 0.35f), seed = p.persistentId % 997 });
            }
        }
        // how far the wall is from the middle, felt from eight sides: the size that the game gives for a part counts whatever sticks out of it, so the film stood far off the wall of side boosters
        static float Girth(Part p, Vector3 mid, Vector3 axis)
        {
            float most = Mathf.Clamp(Mathf.Min(p.prefabSize.x, p.prefabSize.z) * 0.5f, 0.3f, 6); var all = new List<float>(); Vector3 e = Vector3.ProjectOnPlane(p.transform.right, axis).normalized, f = Vector3.Cross(axis, e); var cols = p.GetComponentsInChildren<Collider>();
            for (int i = 0; i < 8; i++) { float a = i * 0.7854f + 0.2f, far = 0; Vector3 d = e * Mathf.Cos(a) + f * Mathf.Sin(a), from = mid + d * 30; foreach (var col in cols) { var mc = col as MeshCollider; if (!col.enabled || col.isTrigger || mc != null && !mc.convex || col.GetComponentInParent<Part>() != p) continue; Vector3 q = col.ClosestPoint(from) - mid; far = Mathf.Max(far, Vector3.Dot(q, d)); } if (far > 0.1f) all.Add(far); }
            if (all.Count < 4) return most; all.Sort(); return Mathf.Clamp(all[all.Count / 3], 0.25f, 8);
        }
        // cold tanks that stand on one another are one wall: the film runs down all of it, across the rings and decouplers between them
        void Stack(Cold c, List<KeyValuePair<double, Part>> all, Vector3 up)
        {
            Unsheet(c); c.columns.Clear(); foreach (var x in all) { Part p = x.Value; Transform t = p.transform; Vector3 mid = t.TransformPoint(p.CoMOffset), axis = Mathf.Abs(Vector3.Dot(t.up, up)) < 0.8f ? Vector3.zero : t.up * Mathf.Sign(Vector3.Dot(t.up, up)); if (axis == Vector3.zero) continue; float h = p.prefabSize.y * 0.5f; c.columns.Add(new Column { part = p, top = mid + axis * h, foot = mid - axis * h, side = Vector3.ProjectOnPlane(t.right, up).normalized, r = Girth(p, mid, axis), kg = x.Key, seed = p.persistentId % 97 }); }
            for (bool again = true; again;) { again = false; for (int i = 0; i < c.columns.Count && !again; i++) for (int j = i + 1; j < c.columns.Count && !again; j++) { var a = c.columns[i]; var b = c.columns[j]; float r = Mathf.Max(a.r, b.r); if (Mathf.Abs(a.r - b.r) > 0.3f * r || Vector3.ProjectOnPlane(a.top - b.top, up).magnitude > 0.35f * r) continue; float gap = Mathf.Max(Vector3.Dot(b.foot - a.top, up), Vector3.Dot(a.foot - b.top, up)); if (gap > 2.5f * r) continue; if (Vector3.Dot(b.top - a.top, up) > 0) a.top = b.top; if (Vector3.Dot(b.foot - a.foot, up) < 0) a.foot = b.foot; if (b.kg > a.kg) a.part = b.part; a.kg += b.kg; a.r = r; c.columns.RemoveAt(j); again = true; } }
            c.columns.Sort((a, b) => b.kg.CompareTo(a.kg)); int most = Budget.Trails(8); if (c.columns.Count > most) c.columns.RemoveRange(most, c.columns.Count - most); foreach (var q in c.columns) { Transform t = q.part.transform; q.top = t.InverseTransformPoint(q.top); q.foot = t.InverseTransformPoint(q.foot); q.side = t.InverseTransformDirection(q.side); }
        }
        void Frosts(float dt)
        {
            if (Tune.frost.v <= 0 || !body.atmosphere) return; Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.parts == null || v.packed || v.isEVA) continue; Cold c; bool known = colds.TryGetValue(v.persistentId, out c); bool rests = v.LandedOrSplashed && v.srfSpeed < 1 && (v.CoM - eye).sqrMagnitude < 1500 * 1500; if (rests) foreach (var g in guns) if (g.part != null && g.part.vessel == v) { rests = false; break; }
                if (!known) { if (!rests) continue; colds[v.persistentId] = c = new Cold(); } if (rests && (c.parts != v.parts.Count || Time.time - c.known > 10)) Taps(v, c); float thick = Mathf.Clamp01((float)(v.staticPressurekPa / 60)); c.open = Mathf.MoveTowards(c.open, rests ? thick : 0, dt / (rests ? 2 : 0.5f)); if (rests) c.soak = Mathf.Min(c.soak + dt, 6); Shed(v, c, rests, dt); if (c.open <= 0.01f) continue; if (!rests && v.srfSpeed > 8) { c.open = 0; continue; }
                foreach (var w in c.valves)
                {
                    if (w.part == null || w.part.vessel != v) continue; if (w.next < 0) w.next = Time.time + Rnd(1, 9); if (Time.time > w.next) { w.till = Time.time + Rnd(1.4f, 3); w.next = w.till + Rnd(8, 20); } w.puff = Mathf.MoveTowards(w.puff, Time.time < w.till ? 1 : 0, dt / (Time.time < w.till ? 0.3f : 0.9f));
                    float beat = w.puff, much = c.open * (0.16f + 0.84f * beat) * Tune.frost.v;   /* a faint trickle, and a proper puff now and then: NASA on the Delta II of SMAP, 2015, "occasional puff" for the rest of the countdown. Swinging every few seconds it looked like pulses (user, 2026-12-27) */
                    if (much < 0.02f) continue; Vector3 at = w.part.transform.TransformPoint(w.at), dir = w.part.transform.TransformDirection(w.dir), up = (at - (Vector3)origin).normalized; Vector3d l = Local(at + dir * 0.02f); if (Sea > 0 && l.magnitude < Sea) continue;
                    var ids = new[] { w.part.persistentId ^ 0x3c3c3c3cu }; var t = Find("frost", ids); t.ids.UnionWith(ids); fed.Add(t);
                    var q = new Node { pos = l, vel = LocalDir((Vector3d)(dir * (2.4f + 2.2f * beat) - up * 0.4f)), r0 = w.size, grow = 0.75f + 2.6f * w.size, lin = 1.1f, wet = 5.5f * w.size * much * Options.density, wetLife = 2.6f + 2f * beat, sootLife = 1, ash = Frost, dye = new Color(0.94f, 0.96f, 0.98f), show = 1, drag = 0.55f, lift = -0.55f, dim = 1 }; t.Put(q, true, 0.05f, 0.10f); { var h0 = t.head; h0.patch = 0.5f; t.head = h0; int i0 = t.n.Count - 1; if (i0 >= 0) { var n0 = t.n[i0]; n0.patch = 0.5f; t.n[i0] = n0; } }   /* no thick and thin stretches either */
                }
            }
            if (Time.frameCount % 600 == 0 && colds.Count > 20) colds.Clear();
        }
        // ---- what the cold tanks shake off. While they stand the damp air freezes on them; when the engines light and the rocket starts to move, frost and cold mist slide off the whole wall and flakes of ice fall (user, 2026-12-27)
        // The chilled air is heavier than the rest: it lies on the wall as one film, rolls down it and peels off at the foot, and the wall clears from the top. Single wisps here and there looked uneven (user, 2026-12-27)
        
        void Shed(Vessel v, Cold c, bool rests, float dt)
        {
            if (rests) { c.shed = -1; Unsheet(c); return; } if (c.soak < 4 || Tune.shed.v <= 0) return; if (c.shed < 0) { bool lit = false; foreach (var g in guns) if (g.part != null && g.part.vessel == v) { lit = true; break; } if (!lit) return; c.shed = 0; } c.shed += dt; if (c.shed > 2.5f) { c.soak = 0; Unsheet(c); return; }
            float much = Mathf.Clamp01(c.shed / 0.25f) * (1 - Mathf.SmoothStep(0, 1, (c.shed - 0.9f) / 1.5f)) * Mathf.Clamp01((float)(v.staticPressurekPa / 60)) * Tune.shed.v; Vector3 vel = v.srf_velocity, up = (v.CoM - (Vector3)origin).normalized; float u = vel.magnitude, slid = 2.5f * c.shed + 3 * c.shed * c.shed, dry = Mathf.Max(c.shed - 0.5f, 0); dry = 2.5f * dry + 3 * dry * dry; bool flakes = Time.time - c.last > 0.15f && c.shed < 1.8f && trails.Count < Budget.Trails(280);   /* the film itself is some 140 of them */ if (flakes) c.last = Time.time;
            foreach (var w in c.columns)
            {
                if (w.part == null || w.part.vessel == null) { if (w.sheet != null) { foreach (var o in w.sheet) o.n.Clear(); w.sheet = null; } continue; } Transform t = w.part.transform; Vector3 top = t.TransformPoint(w.top), foot = t.TransformPoint(w.foot), axis = (top - foot).normalized, mid = (top + foot) * 0.5f, e = Vector3.ProjectOnPlane(t.TransformDirection(w.side), axis).normalized, e2 = Vector3.Cross(axis, e); float r = w.r, tall = (top - foot).magnitude * 0.5f, tail = r * Mathf.Clamp(1.2f + 0.06f * u, 1.2f, 3.5f), whole = 2 * tall + tail; int slices = Mathf.Clamp(Mathf.CeilToInt(whole / (2.2f * r)), 4, 6); Vector3 see = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - mid, axis).normalized : Vector3.zero;   // smooth all the way: broken up by the speed it was tried and taken out again (user, 2026-12-27)
                int strands = 34; if (w.sheet == null) { w.sheet = new List<Trail>(); w.began = Local(mid); for (int i = 0; i < strands; i++) { var z = new Trail { kind = "sheet" }; w.sheet.Add(z); trails.Add(z); } }
                Vector3 gone = (Vector3)(Local(mid) - w.began) - LocalDir((Vector3d)axis) * slid;   // the pattern goes along with the rocket and slides down it
                for (int i = 0; i < strands; i++)
                {
                    var z = w.sheet[i]; if (!trails.Contains(z)) trails.Add(z); z.n.Clear(); float a = 6.2832f * i / strands; Vector3 o = e * Mathf.Cos(a) + e2 * Mathf.Sin(a); if (Vector3.Dot(o, see) < -0.25f) continue;   // behind the hull from here
                    for (int j = 0; j <= slices; j++)
                    {
                        float down = whole * j / slices, far = down / whole, past = Mathf.Max(down - 2 * tall, 0) / tail, wide = r * (0.115f + 0.02f * far + 0.10f * past), eddy = Mathf.PerlinNoise((down - slid) / (0.9f * r) + 40, w.seed + 2.2f * Mathf.Sin(a) + 1.3f * Mathf.Cos(a)) - 0.47f, wave = 1 + 0.25f * eddy, thick = much * wave * Mathf.SmoothStep(0, 1, (down - dry) / (1.6f * r) + 0.45f) * (j == 0 ? 0.3f : 1) * (0.8f + 0.4f * far) * (1 - past) * (1 - 0.4f * past);
                        z.n.Add(new Node { pos = Local(mid + axis * (tall - down) + o * (r * (1.02f + 0.012f * far + 0.05f * past))) /* smoke is soft: centred on the wall itself all of it lay inside the hull */, from = Local(mid), age = 0.15f, r0 = wide, grow = 0.01f, lin = 0.01f, wet = 0.40f * wide * Mathf.Max(thick, 0) * Options.density, wetLife = 0.4f, sootLife = 1, ash = Frost, dye = new Color(0.95f, 0.97f, 1), show = 1, drag = 1e6f, dim = 1, look = 1e9f, link = j < slices, odo = down + i * 53, blown = gone, carry = gone });
                    }
                }
                if (!flakes || dice.NextDouble() < 0.4) continue; { float turn = Rnd(0, 6.28f); Vector3 o = e * Mathf.Cos(turn) + e2 * Mathf.Sin(turn); float big = Rnd(0.03f, 0.09f) * Mathf.Sqrt(r); var f = new Node { pos = Local(mid + axis * Rnd(-tall, tall) + o * (r * 1.05f)), vel = LocalDir((Vector3d)(vel * 0.9f + o * Rnd(0.3f, 1.3f) - up * Rnd(0, 2))), r0 = big, grow = 0.02f, lin = 0.02f, wet = 3.5f * big, wetLife = 1.3f, sootLife = 1, ash = Color.white, show = 1, drag = 30, fall = (float)(body.GeeASL * 9.80665), dim = 1, link = true }; f.from = f.pos; var h = f; h.pos += (Vector3d)LocalDir((Vector3d)(up + o * 0.3f)) * (big * 2.5f); h.from = h.pos; h.link = false; var y = new Trail { kind = "flake" }; y.n.Add(f); y.n.Add(h); trails.Add(y); }
            }
        }
        void Unsheet(Cold c) { foreach (var w in c.columns) if (w.sheet != null) { foreach (var o in w.sheet) o.n.Clear(); w.sheet = null; } }
        // ---- control thrusters. Without air the gas is a narrow, smooth, faint jet that is gone at once (wide and lumpy at first: "too rough and fat compared to RL footage", user, 2026-12-27); in air it is a short white jet that stays behind
        class Fan1 { public Trail t; public Vector3d home; public float seen, on; public Vessel v; } readonly Dictionary<ulong, Fan1> fans = new Dictionary<ulong, Fan1>(); static readonly List<ulong> doneFans = new List<ulong>(); readonly Dictionary<uint, KeyValuePair<int, List<ModuleRCS>>> thrusters = new Dictionary<uint, KeyValuePair<int, List<ModuleRCS>>>();
        void Thrusters(float dt)
        {
            // gas that flies with the craft: moved along with it by hand. At 2,300 m/s the clock of the picture and that of the physics differ by metres
            foreach (var x in fans)
            {
                var f = x.Value; if (f.v == null || f.t.n.Count == 0) continue; Vector3d now = Local(f.v.CoMD), by = now - f.home; f.home = now; if (by.magnitude > 20000) { f.t.n.Clear(); continue; } var n = f.t.n; for (int i = 0; i < n.Count; i++) { var q = n[i]; if (q.drag < 1000) continue; q.pos += by + (Vector3d)q.jet * dt; n[i] = q; }
                int old = 0; while (old < n.Count && n[old].age > 0.55f && n[old].drag > 1000) old++; if (old > 0) n.RemoveRange(0, old);
            }
            doneFans.Clear(); foreach (var x in fans) if (x.Value.v == null || x.Value.t.n.Count == 0 && Time.time - x.Value.seen > 1) doneFans.Add(x.Key); foreach (var k1 in doneFans) fans.Remove(k1);
            if (Tune.thruster.v <= 0 || !Options.engines || Options.noTrail.Contains("hypergolic") || cam == null) return; Vector3 eye = cam.transform.position; int left = Budget.Trails(24);
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.parts == null || v.packed || (v.CoM - eye).sqrMagnitude > 600 * 600) continue; KeyValuePair<int, List<ModuleRCS>> e; if (!thrusters.TryGetValue(v.persistentId, out e) || e.Key != v.parts.Count) { var l = new List<ModuleRCS>(); foreach (var p in v.parts) if (p != null) l.AddRange(p.FindModulesImplementing<ModuleRCS>()); thrusters[v.persistentId] = e = new KeyValuePair<int, List<ModuleRCS>>(v.parts.Count, l); }
                foreach (var m in e.Value)
                {
                    if (m == null || m.part == null || !m.rcsEnabled || m.thrustForces == null || m.thrusterTransforms == null) continue; int c = Mathf.Min(m.thrustForces.Length, m.thrusterTransforms.Count);
                    for (int i = 0; i < c && left > 0; i++)
                    {
                        float kn = m.thrustForces[i]; var tr = m.thrusterTransforms[i]; if (kn < 0.02f || tr == null) continue; left--; Vector3 dir = m.useZaxis ? tr.forward : tr.up; Vector3d l = Local(tr.position); double alt = l.magnitude - body.Radius; if (Sea > 0 && alt < 0) continue; float rho = Rho(alt), power = Mathf.Sqrt(kn) * Mathf.Clamp01(0.35f + 0.65f * kn / Mathf.Max(m.thrusterPower, 0.05f)) * Tune.thruster.v * Options.density; bool bare = rho < 0.02f;
                        ulong key = (ulong)m.part.persistentId * 64 + (ulong)(i & 63); Fan1 f; if (!fans.TryGetValue(key, out f) || f.t.n.Count > 0 && f.t.n[0].drag > 1000 != bare) { fans[key] = f = new Fan1 { v = v, home = Local(v.CoMD) }; } if (f.t == null || !trails.Contains(f.t)) { f.t = new Trail { kind = "rcs" }; f.t.ids.Add(m.part.persistentId); trails.Add(f.t); f.home = Local(v.CoMD); } f.seen = Time.time; fed.Add(f.t); Vector3 go = LocalDir((Vector3d)dir); Node q;
                        if (bare) q = new Node { pos = l + (Vector3d)go * 0.03, jet = go * 95, r0 = 0.035f, lin = 9, grow = 400, wet = 0.17f * power, wetLife = 0.10f, sootLife = 1, ash = Color.white, show = 1, drag = 1e6f, dim = 1 };
                        else { float hold = Mathf.Clamp(0.06f / rho, 0.05f, 0.5f); q = new Node { pos = l + (Vector3d)go * 0.03, vel = go * 42 + LocalDir((Vector3d)Speed(m.part)) * Mathf.Clamp01(1 - (float)v.srfSpeed / 200) * 0.6f, r0 = 0.035f, lin = 5, grow = 0.6f * Mathf.Sqrt(Mathf.Max(kn, 0.2f)), wet = 0.20f * power, wetLife = 0.22f, sootLife = 1, ash = Color.white, show = 1, drag = hold, dim = 1 }; }
                        f.t.Put(q, true, 0.02f, 0.04f);
                    }
                }
            }
        }
        // ---- the first puff of an engine. Before the mixture is right it burns badly: soot for about half a second, the more the longer it had stood still. Clean fuels show next to nothing
        float Dirty(Gun g) { if (Tune.firstPuff.v <= 0 || g.part == null || g.fuel.name == "solid" || g.fuel.name == "wreck") return 1; Lit l; if (!lits.TryGetValue(g.part.persistentId, out l) || l.age > 1.2f) return 1; return 1 + 5.5f * Tune.firstPuff.v * Mathf.Clamp01(l.rest / 3) * Mathf.Exp(-l.age / 0.28f); }
        // ---- and the last: what is left in the injector dribbles and boils out, and the gas lets go of the nozzle wall unevenly. So it smokes here and there round the rim, in fits, each wisp its own way; warm smoke climbs up along the outside of the nozzle while the craft is slow, passing air sweeps it back.
        // One neat stream from the middle looked too perfect (user, 2026-12-27)
        const float Wisps1 = 3.6f; internal struct Rim { public Vector3 at, dir; public float lip; }
        static float Dice(uint k, int n) { uint h = k * 2654435761u + (uint)n * 40503u * 65537u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffff) / 65535f; }
        void Rims(Lit l, Gun g) { l.rims = new List<Rim>(); foreach (var x in vents) if (x.part == g.part && l.rims.Count < 4) l.rims.Add(new Rim { at = g.part.transform.InverseTransformPoint(x.pos + x.dir * x.Out), dir = g.part.transform.InverseTransformDirection(x.dir), lip = x.lip > 0 ? x.lip : x.r0 }); }
        void Wisps(float dt)
        {
            if (Tune.wisp.v <= 0 || !Options.engines || !body.atmosphere) return; int going = 0; foreach (var x in lits) if (Time.time - x.Value.seen > 0.05f && Time.time - x.Value.seen < Wisps1) going++; if (going == 0) return; int each = Mathf.Clamp(Budget.Trails(28) / going, 1, 4);
            foreach (var x in lits)
            {
                var l = x.Value; float gone = Time.time - l.seen; if (gone < 0.05f || gone > Wisps1 || l.age < 0.8f || l.rims == null || l.rims.Count == 0 || l.part == null || l.part.State == PartStates.DEAD || l.part.vessel == null || l.part.vessel.packed || l.fuel == null || l.fuel.name == "solid" || l.fuel.name == "wreck" || Options.noTrail.Contains(l.fuel.name)) continue;
                Vector3 vel = Speed(l.part); float u = vel.magnitude, slow = 1 - Mathf.InverseLerp(8, 45, u), sooty = Mathf.Clamp01(l.fuel.Natural * 1.2f); if (u > 150) continue; uint key = x.Key + (uint)Mathf.RoundToInt(l.seen * 10) * 7919u;   // another pattern each time
                for (int i = 0; i < each; i++)
                {
                    var m = l.rims[i % l.rims.Count]; float ends = Mathf.Lerp(0.7f, Wisps1, Dice(key, i * 7 + 1)), left = 1 - gone / ends; if (left <= 0) continue; float fits = Mathf.SmoothStep(0, 1, (Mathf.PerlinNoise(gone * Mathf.Lerp(1.3f, 3.2f, Dice(key, i * 7 + 2)), 50 * Dice(key, i * 7 + 3)) - 0.34f) / 0.22f); if (gone < 0.3f) fits = Mathf.Max(fits, 0.6f);
                    Vector3 dir = l.part.transform.TransformDirection(m.dir), at = l.part.transform.TransformPoint(m.at), e = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.8f ? Vector3.up : Vector3.right).normalized, e2 = Vector3.Cross(dir, e); float turn = 6.2832f * Dice(key, i * 7 + 4) + 1.6f * (Mathf.PerlinNoise(gone * 0.7f, 90 * Dice(key, i * 7 + 5)) - 0.5f), deep = Dice(key, i * 7 + 6) < 0.3f ? 0.45f : 1.02f /* some from inside the bell, most over its rim */; Vector3 o = e * Mathf.Cos(turn) + e2 * Mathf.Sin(turn); at += o * (m.lip * deep);
                    Vector3d p = Local(at); if (Sea > 0 && p.magnitude < Sea) continue; float rho = Rho(p.magnitude - body.Radius), much = left * fits * Mathf.Lerp(0.45f, 1.25f, Dice(key, i * 7)) * Mathf.Clamp01(rho / 0.5f) * (1 - Mathf.InverseLerp(50, 150, u)) * Tune.wisp.v; if (much < 0.03f) continue;
                    float r = Mathf.Clamp(m.lip * Mathf.Lerp(0.20f, 0.48f, Dice(key, i * 7 + 2)), 0.06f, 0.8f), lean = Mathf.PerlinNoise(gone * 2.3f, 30 * Dice(key, i * 7 + 1) + 7) - 0.5f, sway = Mathf.PerlinNoise(gone * 1.7f, 30 * Dice(key, i * 7 + 4) + 60) - 0.5f; bool creeps = Dice(key, i * 7 + 3) < 0.5f;   /* half of them creep up along the nozzle */ Vector3 side = Vector3.Cross(dir, o); var ids = new[] { (x.Key ^ 0x69696969u) + (uint)i * 2654435761u }; var t = Find("wisp", ids); t.ids.UnionWith(ids); fed.Add(t);
                    var q = new Node { pos = p, vel = LocalDir((Vector3d)(dir * (creeps ? Mathf.Lerp(0.6f, -1.9f, slow) : Mathf.Lerp(0.3f, 3, Dice(key, i * 7 + 5)) * left) + o * (creeps ? 0.12f : 0.5f + 2.4f * sway) + side * (4.5f * lean) + vel * Mathf.Lerp(0.12f, 0.45f, Dice(key, i * 7 + 6)))), r0 = r, grow = 0.35f + 1.2f * r, lin = 1.3f, soot = 2.6f * r * much * sooty * Options.density, wet = 1.6f * r * much * Options.density, sootLife = 1.8f, wetLife = 1.3f, ash = l.fuel.ash, show = 1, drag = 0.4f, lift = 0.9f + slow * (creeps ? 2.2f : 0.9f), dim = 1 }; t.Put(q, true, Mathf.Max(0.04f, u * 0.03f), 0.09f);
                }
            }
        }
        void Unextra() { colds.Clear(); fans.Clear(); }
    }
    // Automatic quality: when the picture rate falls below what the player wants and there is smoke in view, smoke is drawn coarser, step by step, and finer again once there is time to spare. If a step down does not help, smoke is not the cause: it goes back and leaves it alone for a while
    static class Auto
    {
        internal static int level; static readonly float[] share = { 1, 0.80f, 0.64f, 0.50f }, step = { 1, 1.18f, 1.42f, 1.75f }; static float ms = 16, over, under, wait, before; static int from; static bool judging; internal static string note = "";
        internal static float Share => Options.auto ? share[level] : 1; internal static float Step => Options.auto ? step[level] : 1; internal static bool Lower => Options.auto && level > 0;
        internal static void Tick(bool smoke)
        {
            if (!Options.auto) { level = 0; over = under = wait = 0; judging = false; return; } if (Time.timeScale == 0) return; float now = Mathf.Min(Time.unscaledDeltaTime * 1000, 250), dt = now / 1000; ms += (now - ms) * (1 - Mathf.Exp(-dt / 0.5f)); float most = 1000f / Mathf.Max(Options.fps, 10); note = "level " + level + ", " + ms.ToString("0.0") + " ms of " + most.ToString("0.0"); wait -= dt;
            if (judging && wait <= 0) { judging = false; if (ms > before * 0.96f && ms > most) { level = from; wait = 15; over = 0; return; } }
            if (!smoke) { over = 0; under += dt; if (under > 2 && level > 0) { level--; under = 0; } return; }
            if (ms > most * 1.08f) { over += dt; under = 0; } else if (ms < most * 0.75f) { under += dt; over = 0; } else over = under = 0;
            if (over > 0.8f && wait <= 0 && level < 3) { before = ms; from = level; level = Mathf.Min(level + (ms > most * 1.25f ? 2 : 1), 3); /* a small step is lost in the noise */ over = 0; wait = 1.6f; judging = true; } else if (under > 5 && level > 0) { level--; under = 0; }
        }
    }
}
