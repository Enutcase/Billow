using System; using System.Linq; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Re-entry behind the hull (the plasma on the hull is Firefly's). What is drawn follows from three things: what kind of craft it is, how thin the air is, how hot it gets.
    public partial class Core
    {
        class Prong { public Part part; public float size; public Stuff made; public int id; }
        class Shape { public int parts, own; public float known; public float wings; public Traits t = new Traits(); public Vector3[] pts; public float gThin, gLate, gCloud, gPlume, gOn; public float a, b, tail, area, mean, seen, peak, last; public Vector3 mid, e1, tipL, tipR; public List<Prong> prongs = new List<Prong>(); }
        class Near { public Vector3d at; public Vector3 back, e1; public float r, ratio, len, glow, fog, coma; public Color tint; public Vessel v; }
        readonly Dictionary<uint, Shape> shapes = new Dictionary<uint, Shape>(); readonly List<Near> nears = new List<Near>(); readonly Vector4[] wkA = new Vector4[6], wkB = new Vector4[6], wkC = new Vector4[6], wkD = new Vector4[6], wkE = new Vector4[6]; float haze;
        readonly Dictionary<uint, double> shield = new Dictionary<uint, double>(); readonly Dictionary<uint, Vector2> loss = new Dictionary<uint, Vector2>();
        const float NearLen = 13; static readonly Color Magnesium = new Color(1, 0.99f, 0.96f), Frost = new Color(0.90f, 0.95f, 1);
        void Know(Vessel v, Shape s)
        {
            Transform root = v.rootPart.transform; var l = new List<Vector3>(); var wings = new List<Vector3>(); float lift = 0; s.prongs.Clear();
            foreach (var p in All(v))
            {
                Vector3 lo = Vector3.one * 1e9f, hi = -lo; bool wing = false; var w = p.FindModuleImplementing<ModuleLiftingSurface>(); if (w != null && p.FindModuleImplementing<ModuleCommand>() == null && w.deflectionLiftCoeff > 0.05f) { wing = true; lift += w.deflectionLiftCoeff; }
                foreach (var m in p.FindModelComponents<MeshRenderer>()) { if (m == null || !m.enabled || !m.gameObject.activeInHierarchy) continue; var f = m.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; var b = f.sharedMesh.bounds; if (Vector3.Scale(b.size, m.transform.lossyScale).magnitude > 60) continue; for (int i = 0; i < 6; i++) { Vector3 c = Vector3.zero; c[i / 2] = b.extents[i / 2] * (i % 2 * 2 - 1); c = root.InverseTransformPoint(m.transform.TransformPoint(b.center + c)); l.Add(c); lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); if (wing) wings.Add(c); } }   // the six face centres: corners would make round parts too wide
                float size = lo.x > hi.x ? 0.5f : (hi - lo).magnitude * 0.5f; var made = Rules.Of(p.partInfo); if (p.mass > 0.004f && !made.shield) s.prongs.Add(new Prong { part = p, size = size, made = made });
            }
            if (l.Count == 0) l.Add(Vector3.zero); s.pts = l.ToArray(); s.parts = All(v).Count(); s.own = v.parts.Count; s.known = Time.time; Vector3 com = root.InverseTransformPoint(v.CoM);
            bool plane = false; if (wings.Count > 0 && lift / Mathf.Max(v.GetTotalMass(), 0.1f) > 0.06f)   // wings that lie in one plane, not fins all round
            {
                float best = 0; Vector3 a = wings[0], b = wings[0]; foreach (var x in wings) if ((x - com).sqrMagnitude > best) { best = (x - com).sqrMagnitude; a = x; } best = 0; foreach (var x in wings) if ((x - a).sqrMagnitude > best) { best = (x - a).sqrMagnitude; b = x; } Vector3 span = (b - a).normalized, len = Vector3.ProjectOnPlane(Vector3.up, span).normalized, thick = Vector3.Cross(span, len); float t0 = 1e9f, t1 = -1e9f; foreach (var x in wings) { float q = Vector3.Dot(x, thick); t0 = Mathf.Min(t0, q); t1 = Mathf.Max(t1, q); } plane = (b - a).magnitude > 2.2f * (t1 - t0) && Mathf.Abs(Vector3.Dot(span, Vector3.up)) < 0.6f; s.tipL = a; s.tipR = b;
            }
            s.wings = plane && v.parts.Count > 3 ? 1 : 0;
            foreach (var g in s.prongs) g.id = (int)(g.part.persistentId % 977); s.prongs = s.prongs.OrderByDescending(g => ((root.InverseTransformPoint(g.part.transform.position) - com).magnitude + g.size) * (1 + 0.6f * g.made.strength)).Take(8).ToList();
            var pick = new List<Prong>(); foreach (var g in s.prongs) if (pick.All(o => (o.part.transform.position - g.part.transform.position).magnitude > Mathf.Max(0.7f, 0.5f * (o.size + g.size)))) pick.Add(g); s.prongs = pick.Take(Rules.streams).ToList();
        }
        Shape Outline(Vessel v, Vector3 back)
        {
            Shape s; if (!shapes.TryGetValue(v.persistentId, out s)) shapes[v.persistentId] = s = new Shape(); Transform root = v.rootPart.transform; List<Vessel> with; if (s.own != v.parts.Count || s.parts != All(v).Count() || mates.TryGetValue(v.persistentId, out with) && Time.time - s.known > 0.5f) { int was = s.own; Know(v, s); if (was > v.parts.Count) Snap(v, s, was - v.parts.Count); }
            Vector3 d = root.InverseTransformDirection(back), x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.8f ? Vector3.up : Vector3.right).normalized, y = Vector3.Cross(d, x); float tail = -1e9f, sx = 0, sy = 0; foreach (var p in s.pts) { tail = Mathf.Max(tail, Vector3.Dot(p, d)); sx += Vector3.Dot(p, x); sy += Vector3.Dot(p, y); } sx /= s.pts.Length; sy /= s.pts.Length;
            float xx = 0, xy = 0, yy = 0; foreach (var p in s.pts) { float a = Vector3.Dot(p, x) - sx, b = Vector3.Dot(p, y) - sy; xx += a * a; xy += a * b; yy += b * b; } float th = 0.5f * Mathf.Atan2(2 * xy, xx - yy); Vector3 e1 = x * Mathf.Cos(th) + y * Mathf.Sin(th), e2 = Vector3.Cross(d, e1); float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
            foreach (var p in s.pts) { float a = Vector3.Dot(p, e1), b = Vector3.Dot(p, e2); a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b); }
            Vector3 mid = root.TransformPoint(e1 * ((a0 + a1) / 2) + e2 * ((b0 + b1) / 2) + d * tail) - v.CoM; float ha = Mathf.Max((a1 - a0) / 2, 0.3f), hb = Mathf.Max((b1 - b0) / 2, 0.3f), dt = Time.deltaTime; bool first = Time.time - s.seen > 0.5f; float k = first ? 1 : 1 - Mathf.Exp(-dt * 9); s.seen = Time.time;
            s.a = Mathf.Lerp(s.a, ha, k); s.b = Mathf.Lerp(s.b, hb, k); s.mid = Vector3.Lerp(s.mid, mid, k); s.e1 = root.TransformDirection(ha >= hb ? e1 : e2); s.area = ha * hb; s.mean = first ? s.area : Mathf.Lerp(s.mean, s.area, 1 - Mathf.Exp(-dt / 2.5f)); return s;
        }
        // something broke off: a white burst of vapour, larger when a tank went
        void Snap(Vessel v, Shape s, int lost) { float when; if (!died.TryGetValue(v.persistentId, out when) || Time.time - when > 0.5f) return; if (Rules.puffs <= 0 || s.peak < 0.15f || Time.time - s.last < 0.12f) return; s.last = Time.time; Puff(v.CoM + UnityEngine.Random.insideUnitSphere * Mathf.Sqrt(s.area) * 0.5f, v.srf_velocity, Rules.puffs * Mathf.Clamp(1.2f + 0.9f * Mathf.Sqrt(lost) + 0.35f * Mathf.Sqrt(s.area), 1.5f, 9), Color.Lerp(Frost, s.t.dye, s.t.colour)); }
        internal void Puff(Vector3 pos, Vector3 vel, float r, Color dye)
        {
            if (trails.Count > Budget.Trails(170)) return; Basis(); Vector3d l = Local(pos); Vector3 v = LocalDir((Vector3d)vel); double alt = l.magnitude - body.Radius; float rho = Mathf.Max((float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), 2e-5f), stop = Mathf.Clamp(0.05f * Mathf.Sqrt(0.02f / rho), 0.04f, 0.5f), open = Mathf.Clamp(5 * Mathf.Pow(0.02f / rho, 0.25f), 3, 14); if (lamps.Count > 7) lamps.RemoveAt(0); lamps.Add(new Lamp { at = l, vel = v, r = r * 4, last = 0.35f, drag = 1e6f });
            for (int i = 0; i < 4; i++) { Vector3 d = Ball(); var a = new Node { pos = l + (Vector3d)d * (r * 0.3f), from = l, vel = v * Rnd(0.88f, 1) + d * r * 6, r0 = r * 0.35f, show = 1, wet = r * open * 1.6f * Options.density, soot = 0, sootLife = 1, wetLife = 26, glow = -9, cool = 7, lin = r * 9, grow = r * open * 0.34f, drag = stop, ash = Frost, dye = Color.Lerp(Frost, dye, 0.25f), link = true }; var b = a; b.pos += (Vector3d)d * (r * 0.5f); b.link = false; var t = new Trail { kind = "puff" }; t.n.Add(a); t.n.Add(b); trails.Add(t); }
        }
        // loose pieces that touch and fly together are one body to the air: one shock, one glow, one trail. Each used to get a set of its own
        readonly Dictionary<uint, List<Vessel>> mates = new Dictionary<uint, List<Vessel>>(); readonly HashSet<uint> carried = new HashSet<uint>(); float paired = -9;
        IEnumerable<Part> All(Vessel v) { List<Vessel> l; if (!mates.TryGetValue(v.persistentId, out l)) return v.parts; return v.parts.Concat(l.Where(m => m != null && m.parts != null).SelectMany(m => m.parts)); }
        static bool Touch(Vessel a, Vessel b, bool were) { if ((a.srf_velocity - b.srf_velocity).magnitude > (were ? 25 : 12)) return false; float slack = were ? 5 : 1; foreach (var p in a.parts) foreach (var q in b.parts) { float reach = 0.42f * (p.prefabSize.magnitude + q.prefabSize.magnitude) + slack; if ((p.transform.position - q.transform.position).sqrMagnitude < reach * reach) return true; } return false; }
        void Pair()
        {
            if (Time.time - paired < 0.25f && Time.time >= paired) return; paired = Time.time; var old = mates.ToDictionary(x => x.Key, x => new HashSet<uint>(x.Value.Where(m => m != null).Select(m => m.persistentId))); mates.Clear(); carried.Clear();
            var l = FlightGlobals.VesselsLoaded.Where(v => v != null && v.parts != null && v.parts.Count > 0 && v.rootPart != null && !v.packed && !v.LandedOrSplashed && v.srfSpeed > 300).OrderByDescending(v => v.totalMass).Take(40).ToList();
            for (int i = 0; i < l.Count; i++) { if (carried.Contains(l[i].persistentId)) continue; HashSet<uint> had; old.TryGetValue(l[i].persistentId, out had); var set = new List<Vessel>(); for (int j = i + 1; j < l.Count; j++) if (!carried.Contains(l[j].persistentId) && (Touch(l[i], l[j], had != null && had.Contains(l[j].persistentId)) || set.Any(m => Touch(m, l[j], had != null && had.Contains(l[j].persistentId))))) { set.Add(l[j]); carried.Add(l[j].persistentId); } if (set.Count > 0) mates[l[i].persistentId] = set; }
        }
        void Entry()
        {
            haze = 0; Pair(); foreach (var v in FlightGlobals.VesselsLoaded.ToList())
            {
                if (v == null || v.parts == null || v.parts.Count == 0 || v.rootPart == null || v.packed || v.LandedOrSplashed || v.srfSpeed < 300 || v.altitude > body.atmosphereDepth || carried.Contains(v.persistentId)) continue; Vector3 w; bool hot = Hooks.wakes.TryGetValue(v, out w) && Time.time - w.z < 0.12f; float want = hot || v.verticalSpeed < -15 ? Step(420, 900, (float)v.srfSpeed) : 0; float was; ramp.TryGetValue(v.persistentId, out was); was = Mathf.Lerp(was, want, 1 - Mathf.Exp(-Time.deltaTime / (want > was ? 0.9f : 1.8f))); if (want <= 0 && was < 0.003f) { ramp.Remove(v.persistentId); continue; } ramp[v.persistentId] = was; Air(v, was);   // on the way up only where Firefly shows heat too
            }
            if (shapes.Count > 60) foreach (var k2 in shapes.Where(x => Time.time - x.Value.seen > 5).Select(x => x.Key).ToList()) shapes.Remove(k2);
        }
        static float Step(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        readonly Dictionary<uint, float> ramp = new Dictionary<uint, float>();   // smoke comes and goes over seconds, never at one speed
        void Air(Vessel v, float gate)
        {
            Vector3 vel = v.srf_velocity; float u = vel.magnitude, dt = Time.deltaTime; Vector3 back = -vel / u; double alt = v.altitude; float rho = (float)Math.Max(body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), 1e-9); double char_ = 0, metal = 0; var s = Outline(v, back); float r = Mathf.Clamp(Mathf.Sqrt(s.a * s.b), 0.3f, 14);
            foreach (var p in All(v))
            {
                var a = p.Resources.Get("Ablator"); if (a != null) { double was; if (shield.TryGetValue(p.persistentId, out was) && was > a.amount) char_ += (was - a.amount) * a.info.density * 1000; shield[p.persistentId] = a.amount; }
                float hot = Mathf.InverseLerp(0.72f, 0.98f, (float)Math.Max(p.skinTemperature / p.skinMaxTemp, p.temperature / p.maxTemp)); if (hot > 0) metal += hot * hot * Math.Max(p.thermalConvectionFlux, 0) / 9000;   // kW over the heat that boils a kilogram of aluminium
            }
            Vector2 l; loss.TryGetValue(v.persistentId, out l); float k = 1 - Mathf.Exp(-dt * 3); l.x = Mathf.Lerp(l.x, (float)(char_ / Math.Max(dt, 1e-3)), k); l.y = Mathf.Lerp(l.y, (float)metal, k); loss[v.persistentId] = l;
            // how the air behaves: too thin for a shock, a tight shock, or thick and slow
            float lg = Mathf.Log10(rho), thin = 1 - Step(-5.3f, -3.0f, lg), q = 1.74e-4f * Mathf.Sqrt(rho / Mathf.Max(r, 0.3f)) * u * u * u, shine = Mathf.Clamp01((Mathf.Log10(Mathf.Max(q, 1)) - 4.4f) / 1.5f) * Step(1100, 2100, u) * 2.6f; s.peak = Mathf.Max(s.peak * Mathf.Exp(-dt / 60), shine);   // Sutton-Graves heating, W/m2
            float coma = Step(-5.4f, -4.3f, lg) * (1 - Step(-4.0f, -2.8f, lg)) * Step(3.85f, 4.35f, Mathf.Log10(Mathf.Max(q, 1))) * Step(1500, 2300, u) * 0.30f, late = Step(0.15f, 0.7f, s.peak) * (1 - Step(0.1f, 1.7f, shine)) * Step(450, 1150, u) * Step(-3.6f, -1.7f, lg);
            var ways = s.t; Rules.Judge(v, ways, back, s.wings, 0);
            // a tumbling craft shows the wind now a flat side, now an edge: it flares and fades
            float pulse = Mathf.Lerp(1, Mathf.Clamp(Mathf.Pow(s.area / Mathf.Max(s.mean, 0.01f), 1.7f), 0.18f, 2.4f) * (0.72f + 0.56f * Mathf.PerlinNoise(Time.time * 9, v.persistentId % 97)), Mathf.Clamp01(ways.flick)); shine *= pulse;
            float dense = Mathf.Clamp01(shine / 1.2f) * (1 - thin) * ways.cloud * Mathf.Clamp01(1 - late), plume = late * Mathf.Clamp01(0.12f + ways.cloud), fade = Mathf.Clamp(0.4f * Mathf.Sqrt(0.01f / rho), 0.12f, 1.6f), glide = 1 - Mathf.Exp(-dt / 2.5f); s.gCloud = Mathf.Lerp(s.gCloud, dense, glide); s.gPlume = Mathf.Lerp(s.gPlume, plume, glide); dense = s.gCloud; plume = s.gPlume; float left = Options.Left(body.GetPressure(alt) / 101.325); dense *= left; plume *= left;   /* the same rule as for engine smoke: in air this thin nothing holds a cloud together, only the glowing gas is left */ float soot = (l.x * 1500 + l.y * 2600) / u; coma *= Rules.halo * gate; soot *= gate * Mathf.Lerp(0.25f, 1, left); shine *= gate; dense *= gate; plume *= gate; soot *= Tune.entryCloud.v; dense *= Tune.entryCloud.v; plume *= Tune.entryCloud.v;
            airNote = v.vesselName + " " + s.parts + "p r " + r.ToString("0.0") + " rho " + lg.ToString("0.0") + " glow " + shine.ToString("0.00") + " halo " + coma.ToString("0.00") + " cloud " + dense.ToString("0.00") + " plume " + plume.ToString("0.00") + " | shield " + ways.shield.ToString("0.0") + " burn " + ways.burn.ToString("0.00") + " colour " + ways.colour.ToString("0.00") + " wing " + ways.wing.ToString("0.0") + " tumble " + ways.tumble.ToString("0.0") + " spin " + ways.spin.ToString("0.0") + " coil " + ways.coil.ToString("0.0") + " streams " + s.prongs.Count + " trails " + trails.Count + " nodes " + nodeCount;
            if (soot < 0.002f && shine < 0.02f && coma < 0.004f && plume < 0.01f) return;
            float seen = Seen(v.CoM), washed = shine * seen; Vector3 from = v.CoM + s.mid - back * (r * 0.35f);
            nears.Add(new Near { v = v, at = Local(from), back = back, e1 = s.e1, r = r, ratio = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(s.a, s.b) / Mathf.Min(s.a, s.b)), 1, 3), len = r * NearLen, glow = washed * (1 - thin * 0.8f) * Mathf.Lerp(1, 0.3f, ways.wing) * Tune.entryGlow.v, fog = dense * 4 + plume * 22, coma = coma * (0.55f + 0.45f * seen), tint = ways.tint }); haze = Mathf.Max(haze, Mathf.Clamp01(shine) * 0.55f * Rules.haze);
            if (shine < 0.02f && dense < 0.01f && plume < 0.01f && soot < 0.002f) return; uint[] me1 = { v.persistentId }; float sl = Mathf.Clamp(26 * Mathf.Sqrt(rho / 0.05f), 8, 45), lit = washed * (1 - thin * 0.7f), body1 = 1 - 0.85f * ways.wing; Color ash = Color.Lerp(new Color(0.30f, 0.28f, 0.26f), new Color(0.88f, 0.87f, 0.86f), l.y / Mathf.Max(l.x * 0.6f + l.y, 1e-5f)); Vector3 up = (v.CoM - (Vector3)origin).normalized;
            if (ways.wing > 0.05f && Rules.wings > 0)   // wings that lift: two tight corkscrews from the tips that widen until they flow together
            {
                Transform root = v.rootPart.transform; Vector3 a = root.TransformPoint(s.tipL), b = root.TransformPoint(s.tipR), half = Vector3.ProjectOnPlane(a - b, back) * 0.5f; float t0 = Mathf.Clamp(half.magnitude * 0.13f, 0.25f, 1.2f), sw = Swell(u, t0); Feed(Find("tips", me1), (a + b) / 2 + back * (t0 * 3), vel, back, t0, 0.5f * rho * u * Mathf.PI * t0 * t0, 0, sw * 4.5f * ways.wing * Mathf.Max(dense, plume), sl, 55, 0, ash, lit * 0.6f * ways.wing, me1, 1 / fade, 0, 0, half, 0.12f, -half.magnitude, 0.75f * Rules.wings, Color.Lerp(Frost, ways.dye, ways.colour * 0.3f), 2 * Mathf.PI * u / Mathf.Max(t0 * 110, 60));
            }
            else body1 = 1;
            // the ribbon behind the body; low down it turns into a thick grey plume, bit by bit
            float wide = r * 1.25f, swell = Swell(u, wide), g1 = plume / Mathf.Max(plume + dense, 1e-4f); Vector3 flat = Vector3.Cross(back, up).normalized; Color hue = Color.Lerp(ash, ways.dye, ways.colour * 0.8f), veil = Color.Lerp(Color.Lerp(Frost, new Color(0.95f, 0.95f, 0.95f), Mathf.Clamp01(ways.cloud)), ways.dye, ways.colour * 0.4f);
            Feed(Find("air", me1), from + back * (r * Mathf.Lerp(NearLen * 0.4f, 2.2f, g1)), vel, back, wide, Mathf.Lerp(0.5f, 1.8f, g1) * rho * u * Mathf.PI * wide * wide, (soot + swell * 3 * plume) * body1, swell * (5.5f * dense + 5 * plume) * body1, Mathf.Lerp(sl, 30, g1), Mathf.Lerp(Mathf.Lerp(30, 75, ways.cloud), 40, g1), 0, Color.Lerp(hue, new Color(0.80f, 0.79f, 0.78f), g1), lit * body1, me1, 1 / fade, 0, 0, flat, Mathf.Lerp(Mathf.Clamp(fade * 1.3f, 0.5f, 1.8f), 0.25f, g1), Rules.twin * Mathf.Lerp(1 - 0.6f * ways.flick, 0.35f, g1), ways.coil * 0.6f, Color.Lerp(veil, new Color(0.93f, 0.93f, 0.94f), g1), Rules.Rate(ways.spin, u));
            // parts that stick out draw their own streams: steady where they burn, now and then where they only give off gas
            if (ways.shield > 0.4f || shine < 0.12f || trails.Count > Budget.Trails(70) || v.parts.Count < 2) return; int most = trails.Count > Budget.Trails(40) ? 2 : Rules.streams, i = 0; float cool = Mathf.Clamp(fade * 1.3f, 0.5f, 1.8f);
            foreach (var g in s.prongs)
            {
                if (g.part == null || g.part.vessel != v || i >= most) continue; float heat = Step(Rules.startsAt, Rules.fullAt, (float)Math.Max(g.part.skinTemperature / g.part.skinMaxTemp, g.part.temperature / g.part.maxTemp)), leak = Step(0.60f, 0.70f, Mathf.PerlinNoise(Time.time * 1.1f, g.id * 1.37f)), on = Mathf.Lerp(0.6f * leak, 0.45f + 1.1f * Mathf.PerlinNoise(Time.time * 6, g.id * 1.37f), heat); i++; if (on < 0.02f) continue;
                float pr = Mathf.Clamp(g.size * 0.22f, 0.12f, 0.9f), ps = Swell(u, pr), c1 = Rules.colours ? g.made.strength * heat : 0; uint[] id = { g.part.persistentId }; Vector3 at = g.part.transform.position + back * (g.size * 0.8f + pr * 2); Feed(Find("prong", id), at, vel, back, pr, 0.5f * rho * u * Mathf.PI * pr * pr, 0, ps * 4 * dense * on, 5, 8 + 12 * heat, 0, Color.Lerp(Color.white, g.made.colour, Mathf.Clamp01(c1 * 1.3f)), lit * on * 0.95f, id, 0.75f / fade, 0, 0, Vector3.zero, cool * 0.7f, 0, Rules.debris * Mathf.Max(0.35f, Mathf.Max(ways.coil, ways.tumble)), Color.Lerp(Color.white, g.made.colour, c1 * 0.38f), ways.coil > 0.05f ? Rules.Rate(ways.spin, u) * 1.7f : 2 * Mathf.PI * u / Mathf.Max(pr * 110, 45));
                if (heat < 0.3f || i > 2 || shine < 0.5f || g.part.parent == null) continue;   // the shock of a boom or panel meets the shock of the body: white-hot gas squirts sideways out of the joint
                Vector3 joint = (g.part.transform.position + g.part.parent.transform.position) / 2, side = Vector3.ProjectOnPlane(g.part.transform.position - v.CoM, back).normalized; if (side.sqrMagnitude < 0.5f) continue; float squirt = heat * Step(0.45f, 0.75f, Mathf.PerlinNoise(Time.time * 8, g.id * 2.9f + 40)); if (squirt < 0.05f) continue; uint[] jd2 = { g.part.persistentId ^ 0x5a5a5a5au };
                Feed(Find("squirt", jd2), joint, vel, (side * 0.8f + back * 0.6f).normalized, pr * 0.6f, 0.02f * rho * u * Mathf.PI * r * r, 0, 0, 1, 1, 0, Magnesium, washed * 2.4f * squirt, jd2, 22, 0, r * 2.5f);
            }
        }
        static float Swell(float u, float r) => 0.46f * Mathf.Pow(0.5f * u * Mathf.PI * r * r, 1f / 3);
        // glowing gas is pale against a bright sky and blinding at night
        float Seen(Vector3 p) { if (cam == null) return 1; Vector3 e = cam.transform.position; float h = (float)((e - (Vector3)origin).magnitude - body.Radius), day = Mathf.Clamp01(Vector3.Dot(-sun.transform.forward, (e - (Vector3)origin).normalized) * 4 + 0.2f); return Mathf.Lerp(1.15f, Mathf.Lerp(0.72f, 0.4f, Mathf.Exp(-h / 9000)), day); }
        static float Glow(ref Node q) => q.shine * (Mathf.Exp(-q.age * q.dim) + (q.cond > 0 ? 0.10f * Mathf.Exp(-q.age * q.dim * 0.22f) : 0));
        // both tubes of the ribbon: which way they lie (turning slowly along the trail), how far apart, how much they have rolled; how far the wind has carried this piece, so its detail travels with it; the corkscrew
        void Twin(ref Node q, int n, int i)
        {
            bool roll = q.far <= 0 && q.along > 0.5f; lb[n * 2] = q.along > 0.01f && (q.far > 0 || roll) ? new Vector4(q.label, 0, 0, q.along) : Vector4.zero; if (roll) lb[n * 2 + 1] = V(F((Vector3d)q.jet), 0); else if (q.along > 0.01f) { Vector3 j = F((Vector3d)q.jet).normalized; lb[n * 2 + 1] = V(Vector3.Cross(j, Mathf.Abs(j.y) < 0.8f ? Vector3.up : Vector3.right).normalized, 0); } else lb[n * 2 + 1] = Vector4.zero;
            if (q.cond <= 0 && q.coil <= 0) { tw2[n * 3] = Vector4.zero; tw2[n * 3 + 2] = q.focus > 0 ? new Vector4(q.roll, NearBell ? q.odo : 0, q.seed, 0) : new Vector4(q.roll, Trail.Curl(ref q), Trail.Ahead(ref q), 0.49f * Mathf.Min(Trail.Billows(ref q) * Tune.billows.v, 1)); /* y: the row of eddies along the edge of plain exhaust; w up to 0.5: how much it billows, 1 = a ribbon or corkscrew */ tw2[n * 3 + 1] = V(F((Vector3d)(q.carry + Trail.Wander(q.odo))), q.focus > 0 && NearBell ? q.age / (Trail.bellLife * 2.2f) : 1);   /* w of a bell: how old, 0 to 1. As a share of its length it jumped whenever the oldest piece went */ return; } float r = nd[n * 3].w, tube, half, coil = q.coil; Vector3 a;
            if (q.cond <= 0) { coil *= Mathf.SmoothStep(0, 1, q.age * 2) * Mathf.Exp(-q.age / 14); half = 0; tube = r; a = Vector3.zero; } else if (q.gap < 0) { half = -q.gap; tube = r; a = q.split.normalized; coil *= Mathf.Exp(-q.age / 9); } else { float turn = 38 + (Mathf.PerlinNoise(q.odo / 2600, 7.7f) - 0.5f) * 150, open = q.gap * (1 - 0.75f * Mathf.InverseLerp(12, 60, q.age)) * Mathf.SmoothStep(0, 1, (q.age - 0.25f * q.cond) / (1.6f * q.cond)); a = Vector3.ProjectOnPlane(Quaternion.AngleAxis(turn, q.run) * q.split, q.run).normalized; half = 0.54f * r * open; tube = r * Mathf.Lerp(1, 0.5f, open); }
            float all = half + tube * (1 + coil); nd[n * 3].w = all; float hot = Mathf.Exp(-q.age * q.dim), rest = 0.10f * Mathf.Exp(-q.age * q.dim * 0.22f); tw2[n * 3] = V(F((Vector3d)a) * half, 2.4f * Mathf.Pow(q.age, 0.45f)); tw2[n * 3 + 1] = V(F(q.cond <= 0 ? (Vector3d)(q.carry + Trail.Wander(q.odo)) : (Vector3d)Vector3.ProjectOnPlane((Vector3)(q.pos - q.from), q.run)), tube / all); tw2[n * 3 + 2] = new Vector4(q.turn + 5 * Mathf.PerlinNoise(q.odo / 380, 3.3f), coil, q.cond <= 0 ? 0 : rest / (hot + rest), 1);
        }
        int NearVectors(Vector3d corner, Vector3d eye)
        {
            int c = 0; foreach (var w in nears.Where(x => x.v != null && (x.glow > 0.01f || x.coma > 0.004f || x.fog > 0.02f)).OrderBy(x => (x.at - eye).magnitude / x.r).Take(6)) { wkA[c] = V(F(w.at - corner), w.r); wkB[c] = V(F((Vector3d)LocalDir(w.back)), w.len); wkC[c] = V(F((Vector3d)LocalDir(w.e1)), w.ratio); wkD[c] = new Vector4(Mathf.Max(w.glow, 0.006f), w.fog, (float)(clock % 3600), w.v.persistentId % 97); wkE[c] = new Vector4(w.tint.r, w.tint.g, w.tint.b, w.coma); c++; } return c;
        }
    }
}
