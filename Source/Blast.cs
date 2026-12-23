using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Explosions. Size and duration follow the usual rule for burning propellant: fireball radius 2.9 M^(1/3) m, lasting 0.45 M^(1/3) s (M in kg).
    // what burned, as shares of the mass: the rest is kerosene
    struct Mix { public float h2, ch4, solid, mono, wants, has; public float Pale => Mathf.Clamp01(h2 + ch4 * 0.38f + mono * 0.12f); public float Soot => Mathf.Clamp01(1 - 0.93f * h2 - 0.6f * ch4 - 0.3f * mono + solid * 0.3f);
        public Color Smoke => Color.Lerp(Color.Lerp(Color.Lerp(Color.Lerp(new Color(0.42f, 0.40f, 0.376f), new Color(0.58f, 0.57f, 0.56f), ch4), new Color(0.62f, 0.33f, 0.16f), mono), new Color(0.92f, 0.90f, 0.87f), solid), new Color(0.8f, 0.8f, 0.8f), h2); }
    class Chunk { public Vector3d at; public Vector3 vel; public float age, last, size; public Trail trail; public bool down; }
    class Boom { public Vector3d at; public float r, last, push, age, dust, white, sooty, fire, start, front, pace; public Vector3 vel;  public bool wet; }
    class Shock { public Vector3d at; public float r, age, power = 1; }
    class Bits { public object batch; public int[] which; public Trail[] trails; public Vector3[] was; public bool seen; public float fire = 1; }
    public partial class Core
    {
        internal readonly List<Shock> shocks = new List<Shock>(); static readonly Vector4[] sh0 = new Vector4[4], sh1 = new Vector4[4];
        // the front starts faster than sound and settles to it; its bend weakens with distance
        int Shocks(Vector3d corner) { int n = 0; foreach (var s in shocks) { if (n == 4) break; float R = s.r * 0.35f + 340 * s.age + s.r * 0.9f * (1 - Mathf.Exp(-s.age * 9)); sh0[n] = V(F(s.at - corner), R); sh1[n++] = new Vector4(0.02f * s.power * Mathf.Clamp01(s.r / 12) * s.r / R * Mathf.Clamp01(1 - s.age / 0.9f), 0.35f + R * 0.035f, 0, 0); } return n; }
        internal readonly List<Boom> booms = new List<Boom>(); readonly System.Random dice = new System.Random(); public static string blastNote = ""; public static int blastsBox, blastsAir, blastsSpace;
        readonly List<Shock> recentAir = new List<Shock>(); void AgeShocks(float dt) { for (int i = shocks.Count - 1; i >= 0; i--) if ((shocks[i].age += dt) > 0.9f) shocks.RemoveAt(i); }
        public static Vector3d bigAt; public Vector3d BigWorld => body.position + bx * bigAt.x + by * bigAt.y + bz * bigAt.z; public static float bigR, bigTime = -99;
        float Rnd(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        Vector3 Ball() { for (; ; ) { var v = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)); float m = v.sqrMagnitude; if (m < 1 && m > 0.05f) return v / Mathf.Sqrt(m); } }
        internal void Explode(Vector3 pos, Vector3 vel, float kg, float size, Mix mix, bool water, Stuff made = null, float part = 2)
        {
            Color smoke = mix.Smoke; if (made != null) smoke = Color.Lerp(smoke, new Color(made.colour.r * smoke.maxColorComponent, made.colour.g * smoke.maxColorComponent, made.colour.b * smoke.maxColorComponent), Rules.blasts * made.strength); float white = Mathf.Clamp01(mix.h2 + mix.ch4 * 0.25f), sooty = mix.Soot, pale = -Mathf.Max(mix.Pale, 1e-4f);
            if (cs == null || body == null) return; Basis(); Vector3d l = Local(pos); double alt = l.magnitude - body.Radius; float pa = (float)(body.atmosphere ? body.GetPressure(alt) * 1000 : 0), lp = Mathf.Log10(Mathf.Max(pa, 1e-3f)), rho = pa > 0 ? (float)body.GetDensity(pa / 1000, body.GetTemperature(alt)) : 0;
            float deep = 0; if (Sea > 0)   // water: the nearer to it, the more it throws up; a charge that goes off well below makes no fire and no smoke
            {
                deep = (float)Math.Max(-alt, 0); float r1 = Mathf.Max(2.9f * Mathf.Pow(Mathf.Max(kg, 0.01f), 1f / 3), size), touch = deep > 0 ? Mathf.Exp(-deep / (3 * r1 + 5)) : Mathf.Clamp01(1 - (float)alt / Mathf.Max(r1 * 0.8f, 2)); if (touch > 0.02f) Wet(pos, vel, touch * kg * 2.5e5, Mathf.Min(part * 0.8f, 5));
                if (deep > 0) { pos -= (Vector3)((Vector3d)(pos - (Vector3)origin) / l.magnitude) * (float)alt; l = Local(pos); alt = 0; water = true; if (deep > r1 * 0.7f + 2) { blastNote = "under water, " + deep.ToString("0") + " m deep"; return; } kg *= Mathf.Exp(-deep / (r1 * 0.35f + 1)); size *= Mathf.Exp(-deep / (r1 * 0.35f + 1)); }
            }
            // fuel needs oxygen: its own oxidizer, or air that has some and is thick enough. Solid fuel and monopropellant bring theirs along
            float breath = body.atmosphere && body.atmosphereContainsOxygen ? Step(2.7f, 4.3f, lp) : 0, fire = Mathf.Clamp01(1 - mix.wants * (1 - Mathf.Max(Mathf.Clamp01(mix.has), breath)));
            smoke = Color.Lerp(new Color(0.87f, 0.88f, 0.90f), smoke, fire); white = Mathf.Lerp(0.8f, white, fire); sooty = Mathf.Lerp(0.3f, sooty, fire); size *= Mathf.Lerp(0.7f, 1, fire); float heat = Mathf.Lerp(0.18f, 1, fire); if (kg > 0.5f) { fireAt = l; fireNow = fire; fireTime = Time.time; }
            float cube = Mathf.Pow(Mathf.Max(kg * Mathf.Lerp(0.12f, 1, fire), 0.01f), 1f / 3), r = Mathf.Clamp(Mathf.Max(2.9f * cube, size), 1.2f, 170), last = Mathf.Clamp(0.45f * cube, 0.5f, 9);
            Vector3 up = (pos - (Vector3)origin).normalized; RaycastHit hit; float high = Physics.Raycast(pos + up * 3, -up, out hit, r * 3 + 60, 1 << 15, QueryTriggerInteraction.Ignore) ? hit.distance - 3 : 1e9f; if (high > 1e8f && Physics.Raycast(pos + up * 40, -up, out hit, 40, 1 << 15, QueryTriggerInteraction.Ignore) && !(Sea > 0 && (Local(hit.point).magnitude < Sea))) { high = 0; pos = hit.point + up; l = Local(pos); }   // the wreck had sunk under the surface
            if (body.ocean) { if (alt < high) water = true; high = Mathf.Min(high, (float)Math.Max(alt, 0)); }
            if (r > bigR || Time.time - bigTime > 20) { bigAt = l; bigR = r; bigTime = Time.time; }
            float seen = cam != null ? (cam.transform.position - pos).magnitude : 0; blastNote = "kg " + kg.ToString("0") + " radius " + r.ToString("0.0") + " m, " + last.ToString("0.0") + " s, " + high.ToString("0") + " m up, " + pa.ToString("0") + " Pa, fire " + fire.ToString("0.00");
            float punch = Step(2.7f, 4, lp) * Mathf.Lerp(0.3f, 1, fire); if (punch > 0.02f && r > 5 && shocks.Count < 4) shocks.Add(new Shock { at = l, r = r, power = punch });
            if (Options.dust && punch > 0.15f && r > 13 && high < r && seen < 6000) { Vector3d g = Local(pos - up * Mathf.Max(high, 0)); Shake(g, r, punch * (1 - 0.7f * high / r), Ground.Under(body, pos - up * high, up, null).colour); }
            foreach (var o in recentAir) if (r < o.r * 0.5f && (o.at - l).magnitude < o.r * 1.4f && Time.time - o.age < 1.5f) { blastNote += " inside a larger one"; return; } recentAir.RemoveAll(o => Time.time - o.age > 1.5f); if (r > 6) recentAir.Add(new Shock { at = l, r = r, age = Time.time });
            if (mix.solid > 0.25f && kg > 60) Throw(l, LocalDir(vel), r, Mathf.Clamp((int)(4 + kg / 350), 5, 12));
            if (pa > 600 && high < r * 1.5f && seen < 7000 && r > 1.8f)
            {
                bool near = box != null && !box.dead && box.blast > 0 && (l - box.at).magnitude < box.blast * 1.6f; if (near) l = box.Hold(l, box.cell * 8.5f);   // a piece blowing up at the edge of the smoke volume still feeds it
                bool fits = box != null && !box.dead && box.Inside(l, box.cell * 8) && box.cell < r * 0.6f && box.cell > r * 5.2f / Box.NX * 0.5f, lesser = box != null && !box.dead && box.blast > 0 && box.age < 25 && r < box.blast * (near ? 1.3f : 0.6f);
                if (!fits && box != null && !box.dead && box.blast <= 0 && box.quiet < 3 && !box.Inside(l)) lesser = true;   // a wreck going up somewhere else does not take the volume from a launch cloud that is still being fed
                Vector3d mid = l; float own = Mathf.Clamp(r * 5.2f / Box.NX, 0.35f, 5), both = !fits && !lesser && box != null ? box.Both(l, own, out mid) : 0;
                if (!fits && !lesser && both == 0 && box != null && !box.dead && gone != null && !gone.dead && gone.fade > 0.3f && r < Mathf.Max(box.blast, gone.blast) * 1.5f) lesser = true;   // two clouds stand already: this one goes up as puffs instead of wiping one out
                if (both > 0) { var old = box; box = null; box = new Box(this, mid + (Vector3d)(l / l.magnitude) * (high < 1e8f ? -high : 0), both, null, false, old); old.Free(); fits = true; blastNote += " takes the old smoke along"; }
                if (!fits && !lesser) { Retire(); booms.Clear(); wetPad = water ? 1 : 0; var under = hit.collider != null && Launch(hit.collider) ? hit.collider : null; box = new Box(this, Local(high < 1e8f ? pos - up * high : pos), Mathf.Clamp(r * 5.2f / Box.NX, 0.35f, 5), under); fits = true; }
                if (fits) { if (booms.Count > 5) { int old = 0; for (int i = 1; i < booms.Count; i++) if (booms[i].age / booms[i].last > booms[old].age / booms[old].last) old = i; booms.RemoveAt(old); } box.blast = Mathf.Max(box.blast, r); box.fire = 10; box.cool = Mathf.Max(0.15f, 1.75f / last); box.sootTo = smoke; if (box.age < 0.01f && both == 0) box.soot = smoke; box.pale = r >= box.blast * 0.99f ? mix.Pale : box.pale; var soil = new Soil { colour = box.earth }; if (!water && hit.collider != null) { soil = Ground.Under(body, hit.point, hit.normal, hit.collider); box.Soiled(soil, booms.Count == 0 ? 1 : 0.4f); } Vector3 ride = LocalDir((Vector3d)Vector3.ProjectOnPlane(vel, up)) * 0.45f;   // the burning cloud goes on with the wreck for a moment
                    booms.Add(new Boom { at = l, vel = Vector3.ClampMagnitude(ride, 60), start = Mathf.Clamp(part, box.cell * 1.5f, Mathf.Max(r * 0.42f, box.cell * 1.5f)), r = r, last = last, push = Mathf.Clamp(0.16f * last, 0.16f, 0.8f), dust = water || !Options.dust ? 0 : soil.loose * 1.25f, white = white, sooty = sooty, fire = heat, wet = water }); blastsBox++; blastNote += " live box, cell " + box.cell.ToString("0.00"); return; }
            }
            if (Options.dust && pa <= 600 && high < Mathf.Max(r * 0.7f, 5) && hit.collider != null && !water && seen < 5000 && kg + size > 2)   // no air: the ground under it is flung out in a sheet
            {
                var soil = Ground.Under(body, hit.point, hit.normal, hit.collider); float hurl = soil.loose * Mathf.Clamp(r / 9, 0.3f, 1.6f); if (hurl > 0.05f) { if (box == null || box.dead || !box.vac || !box.Inside(l, box.cell * 20)) { Retire(); booms.Clear(); wetPad = 0; box = new Box(this, Local(hit.point), Mathf.Clamp(r * 4 / 64, 0.4f, 1.4f), null, true) { earth = soil.colour }; } box.Throw(Local(hit.point), LocalDir((Vector3d)hit.normal), Mathf.Max(part, 1.5f), Mathf.Clamp(28 + r * 1.4f, 30, 85), (float)(body.GeeASL * 9.80665)); box.kick = 9 * hurl; box.kickLeft = 0.35f; box.quiet = 0; }
            }
            // in the air or in space: a cluster of rolling puffs that keep the speed of the wreck, then stop in the air, or fly apart without it
            float gap = 1 - Step(0.5f, 2.8f, lp), air = 1 - gap, thick = Mathf.Pow(Mathf.Clamp01(rho / 1.2f), 0.25f), stop = 0.55f * Mathf.Pow(1.2f / Mathf.Max(rho, 1e-7f), 0.4f), roam = Mathf.Clamp(Mathf.Pow(stop / 0.55f, 1f / 3), 1, 2.4f), halt = gap > 0.999f ? 1e6f : stop; float thin = Mathf.Clamp(Mathf.Pow(101000 / Mathf.Max(pa, 30), 1f / 3), 1, 3.2f), R = r * thin; int n = r < 3 ? 2 : seen > 20000 || r < 9 || trails.Count > 90 ? 4 : 9; if (trails.Count > 180 && r < 9) return; Vector3 v = LocalDir(vel); if (gap > 0.5f) blastsSpace++; else blastsAir++; blastNote += " space share " + gap.ToString("0.00") + ", stops in " + stop.ToString("0.0") + " s, " + n + " puffs";
            if (r > 3) { if (lamps.Count > 7) lamps.RemoveAt(0); lamps.Add(new Lamp { at = l, vel = v * Mathf.Lerp(1, 0.5f, thick), r = Mathf.Lerp(R, r, gap), last = Mathf.Lerp(last * 0.8f, 0.8f, gap), drag = halt, power = heat * heat }); }
            if (gap > 0.02f)
            {
                // no air to stop it or to burn in: a short flash, then the propellant freezes into a thin sunlit shell that keeps opening and fades
                if (trails.Count > 180) return; float open = Mathf.Lerp(90, 420, Mathf.InverseLerp(2, 60, r));
                var h = new Trail { kind = "puff" }; Vector3 ax = Ball(); var c0 = new Node { pos = l, vel = v, r0 = r * 0.5f, show = 1, wet = r * 1.1f * gap * Options.density, sootLife = 1, wetLife = 7, glow = -9 * heat, cool = 5, lin = open, grow = 1e6f, drag = halt, ash = smoke, link = true }; var c1 = c0; c1.pos += (Vector3d)ax * (r * 0.3f); c1.vel += ax * open * 0.2f; c1.link = false; h.n.Add(c0); h.n.Add(c1); trails.Add(h);
                for (int i = 0; i < n; i++) { Vector3 d = Ball(); float s = open * Rnd(0.5f, 1.15f); var a = new Node { pos = l + (Vector3d)d * (r * 0.2f), vel = v + d * s * 0.55f, r0 = r * 0.2f, show = 1, wet = r * 0.3f * gap * Options.density, soot = r * 0.12f * (1 - white) * gap * Options.density, sootLife = 3, wetLife = 4, glow = -9 * heat, cool = 4, lin = s * 0.4f, grow = 1e6f, drag = halt, ash = smoke, link = true }; var b = a; b.pos = l + (Vector3d)d * (r * 0.6f); b.vel = v + d * s; b.link = false; var t = new Trail { kind = "puff" }; t.n.Add(a); t.n.Add(b); trails.Add(t); }
                if (air < 0.02f) return;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Ball(); float k = Rnd(0.75f, 1.2f), spd = R / last * Rnd(0.4f, 0.9f) * roam * roam; var a = new Node { pos = l + (Vector3d)d * (R * 0.18f), vel = v * Mathf.Lerp(1, 0.45f, thick) + d * (spd * 0.5f), r0 = R * 0.16f * k, show = 1, soot = R * 2.2f * sooty * air * Options.density, wet = R * white * 0.6f * air, sootLife = Mathf.Lerp(7, 24, pa / 60000), wetLife = 6, glow = -9 * heat, cool = 2.6f / last, lin = R / (0.22f * last), grow = 0.42f * R * k * roam / Mathf.Pow(last, 1f / 3), drag = halt, lift = Mathf.Min(11, 1.2f + R * 0.16f) * air, shine = pale, ash = smoke, link = true };
                var b = a; b.pos = l + (Vector3d)d * (R * 0.5f); b.vel = v * Mathf.Lerp(1, 0.62f, thick) + d * spd; b.r0 *= 0.8f; b.grow *= 0.85f; b.link = false; var t = new Trail { kind = "puff" }; t.n.Add(a); t.n.Add(b); trails.Add(t);
            }
        }
        // fireballs in the air light the smoke around them (the ones in a live box are lamps already)
        class Lamp { public Vector3d at; public Vector3 vel; public float r, last, age, drag, power = 1; } readonly List<Lamp> lamps = new List<Lamp>();
        void Lamps(Vector3d corner, ref int n)
        {
            float dt = Time.deltaTime; for (int i = lamps.Count - 1; i >= 0; i--)
            {
                var a = lamps[i]; a.age += dt; a.at += (Vector3d)a.vel * dt; a.vel *= Mathf.Exp(-dt / a.drag); if (a.age > a.last) { lamps.RemoveAt(i); continue; } if (n >= 16) continue; float x = Mathf.Pow(1 - a.age / a.last, 1.6f) * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 9, i * 3.7f)) * a.power; Vector3 p = F(a.at - corner);
                jd[n * 4] = V(p, a.r * 0.4f); jd[n * 4 + 1] = Vector4.zero; jd[n * 4 + 2] = Vector4.zero; jd[n * 4 + 3] = new Vector4(5.2f * x, 2.3f * x, 0.75f * x, a.r * 3.2f); n++;
            }
        }
        // burning lumps of solid fuel: they fly out, fall, go on burning where they land, and trail thick white smoke
        readonly List<Chunk> chunks = new List<Chunk>();
        void Throw(Vector3d at, Vector3 vel, float r, int n) { for (int i = 0; i < n && chunks.Count < 18; i++) { Vector3 d = Ball(), up = (Vector3)(at / at.magnitude); if (Vector3.Dot(d, up) < 0) d -= up * (1.6f * Vector3.Dot(d, up)); var c = new Chunk { at = at + (Vector3d)d * (r * 0.25), vel = vel * 0.9f + d * Rnd(35, 95) + up * Rnd(5, 35), last = Rnd(5, 11), size = Rnd(0.35f, 0.9f), trail = new Trail { kind = "chunk" } }; trails.Add(c.trail); chunks.Add(c); } }
        static readonly uint[] NoIds = new uint[0];
        void Chunks(float dt)
        {
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                var c = chunks[i]; c.age += dt; if (c.age > c.last) { chunks.RemoveAt(i); continue; } double r = c.at.magnitude; Vector3 up = (Vector3)(c.at / r); double alt = r - body.Radius; float rho = (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), left = 1 - c.age / c.last;
                if (!c.down)
                {
                    c.vel += -up * (float)(body.gMagnitudeAtCenter / (r * r)) * dt; c.vel -= c.vel * Mathf.Min(rho * c.vel.magnitude * 0.0016f / c.size * dt, 0.5f); Vector3d next = c.at + (Vector3d)c.vel * dt; Vector3 a = (Vector3)World(c.at), b = (Vector3)World(next); RaycastHit hit;
                    if (body.ocean && next.magnitude < body.Radius) { chunks.RemoveAt(i); continue; } if (Physics.Raycast(a, b - a, out hit, (b - a).magnitude + 0.3f, 1 << 15, QueryTriggerInteraction.Ignore)) { c.down = true; next = Local(hit.point); c.vel = Vector3.zero; } c.at = next;
                }
                float burn = Mathf.Sqrt(left) * c.size; Feed(c.trail, (Vector3)World(c.at) + (c.down ? Dir((Vector3d)up) : Vector3.zero), Dir((Vector3d)c.vel), c.down ? Dir((Vector3d)up) * 0.35f : Vector3.zero, 0.5f + c.size * 0.5f, c.down ? 60 : 25, 5.5f * burn, 0, 26, 1, 26 * burn, new Color(0.93f, 0.91f, 0.88f), 0, NoIds);
            }
        }
        // smoke behind pieces of the real parts
        Vector3d fireAt; float fireNow = 1, fireTime = -9;   // the last blast: its pieces burn only if it did
        readonly List<Bits> bits = new List<Bits>();
        internal float Piece(object batch, int count, Func<int, Vector3> where, Func<int, float> until, float age, bool air)
        {
            Bits b = null; foreach (var x in bits) if (x.batch == batch) b = x; int busy = 0; foreach (var x in bits) busy += x.which.Length;
            bool near = count > 0 && age < 0.6f && Time.time - fireTime < 0.8f && (Local(where(0)) - fireAt).magnitude < 80; if (b == null) { if (age > 0.6f || busy >= 16 || count == 0 || !air) return near ? fireNow : -1; int n = Mathf.Min(4, Mathf.Min(count, 16 - busy)); b = new Bits { batch = batch, which = new int[n], trails = new Trail[n], was = new Vector3[n] }; var best = new List<int>(); for (int i = 0; i < count; i++) best.Add(i); best.Sort((p, q) => until(q).CompareTo(until(p))); for (int i = 0; i < n; i++) { b.which[i] = best[i]; b.trails[i] = new Trail { kind = "bit" }; trails.Add(b.trails[i]); b.was[i] = where(best[i]); } bits.Add(b); }
            b.seen = true; if (near) b.fire = fireNow; float dt = Mathf.Max(Time.deltaTime, 0.005f);
            for (int i = 0; i < b.which.Length; i++) { float end = Mathf.Min(until(b.which[i]), 5); if (age > end || trails.IndexOf(b.trails[i]) < 0 && age > 0.5f) continue; Vector3 p = where(b.which[i]); if (float.IsNaN(p.x)) continue; Vector3 v = (p - b.was[i]) / dt; b.was[i] = p; float left = 1 - age / Mathf.Max(end, 0.1f); Feed(b.trails[i], p, Vector3.ClampMagnitude(v, 400), Vector3.zero, 0.38f, 9 + 40 * left, 1.1f * (0.25f + left) * Mathf.Lerp(0.35f, 1, b.fire), 0, 6, 1, 4 * left * b.fire * b.fire, Color.Lerp(new Color(0.85f, 0.86f, 0.88f), new Color(0.3f, 0.29f, 0.28f), b.fire), 0, None); }
            return b.fire;
        }
        static readonly uint[] None = new uint[0];
        void Sweep() { for (int i = bits.Count - 1; i >= 0; i--) { if (!bits[i].seen) bits.RemoveAt(i); else bits[i].seen = false; } }
        int Bursts(Vector3d corner, float dt)
        {
            int made = 0; for (int i = booms.Count - 1; i >= 0; i--)
            {
                var b = booms[i]; b.age += dt; float after = b.last + (b.wet && b.r < 25 ? 0 : b.r > 8 ? 14 : 4);   // the sea puts small fires out; much fuel floats and burns on
                if (b.age > after) { booms.RemoveAt(i); continue; } if (jetCount >= 15) continue; b.at += (Vector3d)b.vel * dt; b.vel *= Mathf.Exp(-dt / 0.5f); Vector3 p = box.In(b.at); float tau = Mathf.Max(0.2f, b.r / 75), wide = 0.95f * b.r, far = wide * (1 - Mathf.Exp(-b.age / tau)); b.front = b.start + far; b.pace = 0.8f * wide / tau * Mathf.Exp(-b.age / tau); float sweep = Mathf.Pow(Mathf.Clamp01(1.03f - 1.06f * far / wide), 0.8f) * Mathf.Min(1, 2.5f * b.start / b.front + 0.25f); int j = jetCount++ * 4; made++;
                bool boom = b.age < b.push; float ember = 1 - Mathf.Clamp01(b.age / after), lit = boom ? 1 : Mathf.Pow(Mathf.Clamp01(1 - b.age / (b.last * 1.15f)), 1.5f), flick = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 9, i * 5.1f);
                float ball = boom ? Mathf.Lerp(b.start, Mathf.Max(b.r * 0.42f, b.start), 1 - Mathf.Pow(1 - Mathf.Clamp01(b.age / b.push), 2)) : Mathf.Max(b.r * 0.2f, b.start * 0.7f) * ember + 0.1f;   // it starts at the size of the part that went up, on the spot, and grows from there
                jd[j] = new Vector4(p.x, p.y + (boom ? (ball - b.start) * 0.55f : 0), p.z, ball); jd[j + 1] = new Vector4(b.front, Mathf.Min(b.pace, 95), Mathf.Max(b.front * 0.22f, box.cell * 2.2f), -1);
                jd[j + 2] = boom ? new Vector4(4.4f / b.push, 3.8f / b.push * Mathf.Max(b.sooty, 0.42f), 5.4f / b.push * b.fire, b.dust * 4 * sweep) : new Vector4(0, 1.1f * ember * b.sooty, 2.2f * ember * b.fire, b.dust * 4 * sweep); jd[j + 3] = new Vector4(5.2f, 2.3f, 0.75f, b.r * 2.4f) * (lit * flick * b.fire * b.fire); jd[j + 3].w = b.r * 2.4f;
            }
            return made;
        }
    }
}
