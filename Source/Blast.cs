using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Explosions. Size and duration follow the usual rule for burning propellant: fireball radius 2.9 M^(1/3) m, lasting 0.45 M^(1/3) s (M in kg).
    // what burned, as shares of the mass: the rest is kerosene
    struct Mix { public float h2, ch4, solid, mono, wants, has; public float Pale => Mathf.Clamp01(h2 + ch4 * 0.38f + mono * 0.12f); public float Soot => Mathf.Clamp01(1 - 0.93f * h2 - 0.6f * ch4 - 0.3f * mono + solid * 0.3f);
        public Color Smoke => Color.Lerp(Color.Lerp(Color.Lerp(Color.Lerp(new Color(0.25f, 0.245f, 0.24f), new Color(0.58f, 0.57f, 0.56f), ch4), new Color(0.66f, 0.42f, 0.33f), mono), new Color(0.92f, 0.90f, 0.87f), solid), new Color(0.8f, 0.8f, 0.8f), h2); }
    class Chunk { public float late; public Heart heart; public Vector3d at; public Vector3 vel; public float age, last, size; public Trail trail; public bool down; }
    class Boom { public Vector3d at; public float r, last, push, age, dust, white, sooty, fire, start, front, pace; public Vector3 vel; public bool wet, aloft; public int seed; }
    class Shock { public Vector3d at; public float r, age, power = 1; }
    class Bits { public Heart heart; public object batch; public int[] which; public Trail[] trails; public Vector3[] was; public bool seen; public float fire = 1, end; public PieceShape[] shapes; public Quaternion frame = Quaternion.identity; }
    public partial class Core
    {
        internal readonly List<Shock> shocks = new List<Shock>(), pushes = new List<Shock>(); static readonly Vector4[] pu0 = new Vector4[4], pu1 = new Vector4[4]; internal static float nudge = 0.14f, bendAir = 0.0085f;
        // how the smoke itself feels them: pushed out as the front passes, then back (Nudge in the shader). Many blasts at once: the strongest four count
        void Push(Vector3d at, float r, float power) { if (r < 2.5f || power < 0.05f) return; var n = new Shock { at = at, r = r, power = power }; if (pushes.Count > 3) { int k = 0; for (int i = 1; i < 4; i++) if (Felt(pushes[i]) < Felt(pushes[k])) k = i; if (Felt(pushes[k]) > Felt(n)) return; pushes.RemoveAt(k); } pushes.Add(n); }
        static float Felt(Shock s) => s.r * s.power * Mathf.Exp(-2 * s.age);
        int Pushes(Vector3d corner) { int n = 0; foreach (var s in pushes) { pu0[n] = V(F(s.at - corner), s.r); pu1[n++] = new Vector4(s.age, Mathf.Min(nudge * s.r, 5) * s.power, 0, 0); } return n; } static readonly Vector4[] sh0 = new Vector4[4], sh1 = new Vector4[4];
        // the front starts faster than sound and settles to it; its bend weakens with distance
        int Shocks(Vector3d corner) { int n = 0; foreach (var s in shocks) { if (n == 4) break; float R = s.r * 0.35f + 340 * s.age + s.r * 0.9f * (1 - Mathf.Exp(-s.age * 9)); sh0[n] = V(F(s.at - corner), R); sh1[n++] = new Vector4(bendAir * s.power * Mathf.Clamp01(s.r / 12) * Mathf.Min(s.r / R, 1) * Mathf.Pow(Mathf.Clamp01(1 - s.age / 0.55f), 1.5f), 0.25f + R * 0.014f, 0, 0); } return n; }
        internal readonly List<Boom> booms = new List<Boom>(); readonly System.Random dice = new System.Random(); public static string blastNote = ""; public static int blastsBox, blastsAir, blastsSpace;
        readonly List<Shock> recentAir = new List<Shock>(); void AgeShocks(float dt) { for (int i = shocks.Count - 1; i >= 0; i--) if ((shocks[i].age += dt) > 0.55f) shocks.RemoveAt(i); for (int i = pushes.Count - 1; i >= 0; i--) if ((pushes[i].age += dt) > 3.5f) pushes.RemoveAt(i); }
        public static Vector3d bigAt; public Vector3d BigWorld => body.position + bx * bigAt.x + by * bigAt.y + bz * bigAt.z; public static float bigR, bigTime = -99;
        float Rnd(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        // how long the air needs to stop a cloud of radius r: it has to run into its own weight of air first, so a large one goes further, and in thin air all go very far
        static float Halt(float rho, float r) => 0.75f * Mathf.Clamp(Mathf.Sqrt(r / 12), 0.8f, 2) * Mathf.Sqrt(1.2f / Mathf.Max(rho, 1e-7f));
        Vector3 Ball() { for (; ; ) { var v = new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)); float m = v.sqrMagnitude; if (m < 1 && m > 0.05f) return v / Mathf.Sqrt(m); } }
        float bank, bankTime = -9;
        // Only two clouds can stand at once. A large blast used to go up as a few puffs when they did: it now takes the place of the one that shows least, never of one that still burns or is being fed.
        // That one fades out in a quarter of a second, and the blast waits for it
        class Held { public Vector3d at; public Vector3 vel; public float kg, size, part; public Mix mix; public bool water; public Stuff made; } readonly List<Held> queued = new List<Held>(); Box victim; float queuedAt; bool letting;
        Box Spare(float r)
        {
            if (box == null || box.dead || gone == null || gone.dead || r < 12 || r < 0.6f * Mathf.Max(box.blast, gone.blast)) return null; Box best = null; float least = 1e9f;
            foreach (var b in new[] { box, gone }) { if (b.blast > 0 ? b.age < 10 : b.quiet < 3) continue; float far = cam != null ? (float)(b.at - Local(cam.transform.position)).magnitude : 1000, shows = b.fade * Mathf.Pow(Mathf.Max(b.mass, 1), 1f / 3) / Mathf.Max(far, 50); if (shows < least) { least = shows; best = b; } } return best;
        }
        // A live cloud that has to go (there is room for two) does not vanish: what is left of it goes on as soft puffs that thin out by themselves
        void Leave(Box b, bool now)
        {
            if (b == null || b.dead || b.vac || b.map == null || b.fade < 0.03f || b.mass < 1) return; var all = new List<KeyValuePair<float, Vector3>>(); float side = b.mapSide * 2, r = side * 0.72f, stay = b.life > 0 && b.blast <= 0 ? Mathf.Clamp(b.life - b.quiet / 1.6f * Options.clear, 8, 60) : 0;
            for (int x = 0; x < 16; x += 2) for (int y = 0; y < 8; y += 2) for (int z = 0; z < 16; z += 2)
            {
                float m = 0; Vector3 mid = Vector3.zero; for (int k = 0; k < 8; k++) { int a = x + (k & 1), e = y + ((k >> 1) & 1), c = z + (k >> 2); float s = Mathf.Clamp(b.map[8 + 4 * (a + 16 * (e + 8 * c)) + 3], 0, 3); m += s; mid += new Vector3(a + 0.5f, e + 0.5f, c + 0.5f) * s; }
                if (m > 0.12f) all.Add(new KeyValuePair<float, Vector3>(m / 8, mid / m * b.mapSide));
            }
            all.Sort((p, q) => q.Key.CompareTo(p.Key)); Color tint = b.blast > 0 ? Color.Lerp(new Color(0.9f, 0.9f, 0.9f), b.soot, 0.85f) : Color.Lerp(new Color(0.93f, 0.92f, 0.90f), b.pad == null && Options.dust ? b.earth : b.soot, 0.4f);
            for (int i = 0; i < all.Count && i < 64; i++)
            {
                Vector3 p = all[i].Value; Vector3d at = b.mapAt + b.E * p.x + b.U * p.y + b.N * p.z; float ext = Mathf.Min(all[i].Key, 1.2f) * Sigma * b.fade * 0.8f; Vector3 way = LocalDir((Vector3d)Dir(b.E)) * Rnd(-1, 1) + LocalDir((Vector3d)Dir(b.N)) * Rnd(-1, 1);
                var a = new Node { pos = at - (Vector3d)way * (side * 0.2f), r0 = r * Rnd(0.85f, 1.15f), grow = r * 0.14f, show = 1, soot = ext * Mathf.PI * r * r / 1.9f, sootLife = stay > 0 ? stay * Rnd(0.85f, 1.1f) : Rnd(14, 24), wetLife = 1, cool = 1, ash = tint, link = true }; var c = a; c.pos = at + (Vector3d)way * (side * 0.2f); c.link = false; var t = new Trail { kind = "puff" }; if (now) t.born = Time.time - 1; t.n.Add(a); t.n.Add(c); trails.Add(t);
            }
        }
        void Clear(Box b) { if (b == null) return; if (!b.rush) Leave(b, true); if (b == gone) { gone.Free(); gone = null; } else if (b == box) { box.Free(); box = null; booms.Clear(); } }
        bool Waits(Vector3d l, float r, float pa, float speed)
        {
            if (letting) return false; if (victim != null) return true; if (pa < 12000 || speed >= 260 || cam == null || (cam.transform.position - (Vector3)World(l)).magnitude > 7000 || Spare(r) == null || gone.fade <= 0.3f) return false;
            if (box.blast > 0 && (l - box.at).magnitude < box.blast * 1.6f) l = box.Hold(l, box.cell * 8.5f); if (box.Inside(l, box.cell * 8) && box.cell < r * 0.6f && box.cell > r * 5.2f / Box.NX * 0.5f) return false;
            Vector3d mid; if (!box.open && box.Both(l, Mathf.Clamp(r * 5.2f / Box.NX, 0.35f, 5), out mid) > 0) return false; victim = Spare(r); Leave(victim, false); victim.rush = true; queuedAt = Time.time; return true;
        }
        void Unhold() { if (victim == null || !victim.dead && Time.time - queuedAt < 0.35f) return; Clear(victim); victim = null; var all = queued.ToArray(); queued.Clear(); letting = true; try { foreach (var h in all) Explode((Vector3)World(h.at), h.vel, h.kg, h.size, h.mix, h.water, h.made, h.part); } finally { letting = false; } }
        internal void Explode(Vector3 pos, Vector3 vel, float kg, float size, Mix mix, bool water, Stuff made = null, float part = 2)
        {
            Color smoke = mix.Smoke; if (made != null) smoke = Color.Lerp(smoke, new Color(made.colour.r * smoke.maxColorComponent, made.colour.g * smoke.maxColorComponent, made.colour.b * smoke.maxColorComponent), Rules.blasts * made.strength); float white = Mathf.Clamp01(mix.h2 + mix.ch4 * 0.25f), sooty = mix.Soot, pale = -Mathf.Max(mix.Pale, 1e-4f);
            if (cs == null || body == null) return; Basis(); Vector3d l = Local(pos); double alt = l.magnitude - body.Radius; float pa = (float)(body.atmosphere ? body.GetPressure(alt) * 1000 : 0), lp = Mathf.Log10(Mathf.Max(pa, 1e-3f)), rho = pa > 0 ? (float)body.GetDensity(pa / 1000, body.GetTemperature(alt)) : 0;
            if (!water && !(Sea > 0 && alt < 60) && Waits(l, Mathf.Clamp(Mathf.Max(2.9f * Mathf.Pow(Mathf.Max(kg, 0.01f), 1f / 3), size), 1.2f, 170), pa, vel.magnitude)) { queued.Add(new Held { at = l, vel = vel, kg = kg, size = size, mix = mix, water = water, made = made, part = part }); return; }
            float deep = 0; if (Sea > 0)   // water: the nearer to it, the more it throws up; a charge that goes off well below makes no fire and no smoke
            {
                deep = (float)Math.Max(-alt, 0); if (deep > 0) deep = Mathf.Max(deep - Crash.Sank(body, pos), 0.01f); float r1 = Mathf.Max(2.9f * Mathf.Pow(Mathf.Max(kg, 0.01f), 1f / 3), size), touch = deep > 0 ? Mathf.Exp(-deep / (3 * r1 + 5)) : Mathf.Clamp01(1 - (float)alt / Mathf.Max(r1 * 0.8f, 2)); if (touch > 0.02f) Wet(pos, vel, touch * kg * 2.5e5, Mathf.Min(part * 0.8f, 5));
                if (deep > 0) { pos -= (Vector3)((Vector3d)(pos - (Vector3)origin) / l.magnitude) * (float)alt; l = Local(pos); alt = 0; water = true; if (deep > r1 * 0.7f + 2) { blastNote = "under water, " + deep.ToString("0") + " m deep"; return; } kg *= Mathf.Exp(-deep / (r1 * 0.35f + 1)); size *= Mathf.Exp(-deep / (r1 * 0.35f + 1)); }
                // a wreck breaks up over several frames, but its fuel burns as one fireball: the first blast takes the fuel of all parts in line, their own blasts then no longer count it
                if (Time.time - bankTime > 3) bank = 0; if (alt < 8) { float more = bank > 0 ? 0 : Crash.Waiting() * 0.8f, own = Mathf.Min(kg, bank); if (more > 0) { kg = Mathf.Max(kg, more * 0.25f); bank = more;   /* the water puts most of it out; a quarter gives the size it had when all parts went in one step */ bankTime = Time.time; } else { bank = bank > 0 ? Mathf.Max(bank - own, 1) : 0; kg -= own; } }
            }
            // fuel needs oxygen: its own oxidizer, or air that has some and is thick enough. Solid fuel and monopropellant bring theirs along
            float breath = body.atmosphere && body.atmosphereContainsOxygen ? Step(2.7f, 4.3f, lp) : 0, fire = Mathf.Clamp01(1 - mix.wants * (1 - Mathf.Max(Mathf.Clamp01(mix.has), breath)));
            smoke = Color.Lerp(new Color(0.87f, 0.88f, 0.90f), smoke, fire); white = Mathf.Lerp(0.8f, white, fire); sooty = Mathf.Lerp(0.3f, sooty, fire); size *= Mathf.Lerp(0.7f, 1, fire); float heat = Mathf.Lerp(0.18f, 1, fire); if (kg > 0.5f) { fireAt = l; fireNow = fire; fireTime = Time.time; }
            float cube = Mathf.Pow(Mathf.Max(kg * Mathf.Lerp(0.12f, 1, fire), 0.01f), 1f / 3), r = Mathf.Clamp(Mathf.Max(2.9f * cube, size), 1.2f, 170), last = Mathf.Clamp(0.45f * cube, 0.5f, 13);
            Vector3 up = (pos - (Vector3)origin).normalized; RaycastHit hit; float high = Physics.Raycast(pos + up * 3, -up, out hit, r * 3 + 60, 1 << 15, QueryTriggerInteraction.Ignore) ? hit.distance - 3 : 1e9f; if (high > 1e8f && Physics.Raycast(pos + up * 40, -up, out hit, 40, 1 << 15, QueryTriggerInteraction.Ignore) && !(Sea > 0 && (Local(hit.point).magnitude < Sea))) { high = 0; pos = hit.point + up; l = Local(pos); }   // the wreck had sunk under the surface
            if (body.ocean) { if (alt < high) water = true; high = Mathf.Min(high, (float)Math.Max(alt, 0)); }
            if (r > bigR || Time.time - bigTime > 20) { bigAt = l; bigR = r; bigTime = Time.time; }
            float seen = cam != null ? (cam.transform.position - pos).magnitude : 0; blastNote = "kg " + kg.ToString("0") + " radius " + r.ToString("0.0") + " m, " + last.ToString("0.0") + " s, " + high.ToString("0") + " m up, " + pa.ToString("0") + " Pa, fire " + fire.ToString("0.00");
            float punch = Step(2.7f, 4, lp) * Mathf.Lerp(0.3f, 1, fire); Push(l, r, punch); bool first = true; for (int i = shocks.Count - 1; i >= 0; i--) if ((shocks[i].at - l).magnitude < shocks[i].r + r) { if (shocks[i].r * shocks[i].power >= r * punch * 0.6f) first = false; else if (shocks[i].age < 0.12f) shocks.RemoveAt(i); }   // one crash, one wave: not one for every tank
            if (first && punch > 0.02f && r > 5 && shocks.Count < 4) shocks.Add(new Shock { at = l, r = r, power = punch });
            if (Options.dust && punch > 0.15f && r > 13 && high < r && seen < 6000) { Vector3d g = Local(pos - up * Mathf.Max(high, 0)); Shake(g, r, punch * (1 - 0.7f * high / r), Ground.Under(body, pos - up * high, up, null).colour); }
            foreach (var o in recentAir) if (r < o.r * 0.5f && (o.at - l).magnitude < o.r * 1.4f && Time.time - o.age < 1.5f) { blastNote += " inside a larger one"; return; } recentAir.RemoveAll(o => Time.time - o.age > 1.5f); if (r > 6) recentAir.Add(new Shock { at = l, r = r, age = Time.time });
            bool threw = pa > 600 && seen < 120000 && r >= 2.5f; if (threw) Streaks(l, LocalDir(vel), r, fire, white, smoke, high < r * 1.5f, mix.solid);
            if (mix.solid > 0.25f && kg > 60) Throw(l, LocalDir(vel), r, Mathf.Clamp((int)(6 + kg / 250), 8, 20));
            bool aloft = high >= r * 1.5f && pa > 12000 && r > 6 && vel.magnitude < 260;   // a fireball in the air gets a live volume too, one without a floor
            bool moon = pa <= 600 && Options.dust && high < r * 1.5f && !water && hit.collider != null;
            if ((pa > 600 && (high < r * 1.5f || aloft) || moon) && seen < 7000 && r > 1.8f)
            {
                bool near = box != null && !box.dead && box.blast > 0 && (l - box.at).magnitude < box.blast * 1.6f; if (near) l = box.Hold(l, box.cell * 8.5f);   // a piece blowing up at the edge of the smoke volume still feeds it
                bool fits = box != null && !box.dead && box.Inside(l, box.cell * 8) && box.cell < r * 0.6f && box.cell > r * 5.2f / Box.NX * 0.5f, lesser = box != null && !box.dead && box.blast > 0 && box.age < 25 && r < box.blast * (near ? 1.3f : 0.6f);
                if (!fits && box != null && !box.dead && box.blast <= 0 && box.quiet < 3 && !box.Inside(l) && !(r > 25 && box.pad == null && (gone == null || gone.dead))) lesser = true;   // a large one does, while there is room for both: the launch cloud then stands and thins out   // a wreck going up somewhere else does not take the volume from a launch cloud that is still being fed
                Vector3d mid = l; float own = Mathf.Clamp(r * 5.2f / Box.NX, 0.35f, 5), both = !fits && !lesser && box != null ? box.Both(l, own, out mid) : 0;
                if (!fits && !lesser && both == 0 && box != null && !box.dead && gone != null && !gone.dead && gone.fade > 0.3f && r < Mathf.Max(box.blast, gone.blast) * 1.5f) { var old = Spare(r); if (old == null) lesser = true; else Clear(old); }   // two clouds stand already: this one goes up as puffs instead of wiping one out
                if (both > 0 && !aloft && !box.open) { var old = box; box = null; box = new Box(this, mid + (Vector3d)(l / l.magnitude) * (high < 1e8f ? -high : 0), both, null, false, old); old.Free(); fits = true; blastNote += " takes the old smoke along"; }
                if (!fits && !lesser) { Retire(); booms.Clear(); wetPad = water ? 1 : 0; var under = !aloft && hit.collider != null && Launch(hit.collider) ? hit.collider : null; float c1 = Mathf.Clamp(r * 5.2f / Box.NX, 0.35f, 5); Vector3 lead = under != null ? Vector3.zero : Vector3.ClampMagnitude(Vector3.ProjectOnPlane(vel, up) * 0.05f, r * 0.5f);   /* the volume stands ahead of a moving wreck: that is where its fire goes */
                    box = new Box(this, Local((aloft ? pos - up * (0.42f * Box.NY * c1) : high < 1e8f ? pos - up * high : pos) + lead), c1, under, false, null, aloft); fits = true; }
                if (fits) { if (threw && (source.free || r > source.r * 0.5f)) { source.free = false; source.box = box; } if (booms.Count > 5) { int old = 0; for (int i = 1; i < booms.Count; i++) if (booms[i].age / booms[i].last > booms[old].age / booms[old].last) old = i; booms.RemoveAt(old); } box.blast = Mathf.Max(box.blast, r); box.fire = 4.8f; if (moon) { box.sink = 0.9f; box.lift1 = 0.03f; box.bare = true; last = Mathf.Max(last * 0.35f, 0.4f); } if (booms.Count == 0) { box.burned = 0; box.seed1 = dice.Next(60); }   // tanks of one wreck burst towards the same sides, or their directions average out to a ball
                     box.burned += kg * fire; box.cool = Mathf.Max(0.10f, 0.95f / Mathf.Max(last, 0.45f * Mathf.Pow(box.burned, 1f / 3)));   // tanks that go up together burn as one fireball: it lasts as long as all their fuel does
                     if (moon) box.cool = 1.5f; if (booms.Count == 0 && both == 0) box.tintKg = 0; float weighs = Mathf.Max(kg * fire, 15), part1 = weighs / (box.tintKg + weighs); box.tint = box.tintKg <= 0 ? smoke : Color.Lerp(box.tint, smoke, part1); box.tintKg += weighs; box.sootTo = box.tint;   /* the colour of what burns most, by weight (user, 2026-12-24): it used to be that of the tank that went last, and at the start of the one that went first, so a small RCS tank could turn a whole fireball pink */
                    { Color c0 = box.tint, fresh = new Color(c0.r * Mathf.Lerp(0.56f, 1, white), c0.g * Mathf.Lerp(0.53f, 1, white), c0.b * Mathf.Lerp(0.50f, 1, white)); if (box.age < 0.01f && both == 0) box.soot = fresh; else if (box.age < 3) box.soot = Color.Lerp(box.soot, fresh, 0.8f * part1); }   // fresh soot is nearly black against the fire; it pales as the cloud thins
                    box.pale = r >= box.blast * 0.99f ? mix.Pale : box.pale; var soil = new Soil { colour = box.earth }; if (!aloft && !water && hit.collider != null) { soil = Ground.Under(body, hit.point, hit.normal, hit.collider); box.Soiled(soil, booms.Count == 0 ? 1 : 0.4f); } box.dirt = aloft || water || hit.collider == null ? 0 : Mathf.Max(box.dirt, 0.7f * Mathf.Clamp01(soil.loose)); if (moon) Pulse(l, r, soil); Vector3 ride = LocalDir((Vector3d)(aloft ? vel : Vector3.ProjectOnPlane(vel, up))) * (aloft ? 0.45f : 0.22f);   // the burning cloud goes on with the wreck for a moment
                    if (booms.Count == 0) { Vector3 go = LocalDir((Vector3d)vel), e1 = new Vector3(Vector3.Dot(go, (Vector3)box.E), Vector3.Dot(go, (Vector3)box.U), Vector3.Dot(go, (Vector3)box.N)).normalized; box.way = new Vector4(e1.x, e1.y, e1.z, 0.75f * Mathf.InverseLerp(15, 120, vel.magnitude)); }   // F9R and Ariane 5: a burst in flight is drawn out along the way it flew
                    booms.Add(new Boom { at = l, vel = Vector3.ClampMagnitude(ride, Mathf.Clamp(r * 4, aloft ? 110 : 60, 400)), start = Mathf.Clamp(part, box.cell * 1.5f, Mathf.Max(r * 0.42f, box.cell * 1.5f)), r = r, last = last, push = Mathf.Clamp(0.075f * last, 0.12f, 0.42f), dust = aloft || water || !Options.dust ? 0 : soil.loose * (moon ? 0.8f : 1.25f), white = white, sooty = moon ? sooty * 0.05f : sooty, fire = moon ? heat * 0.45f : heat, wet = water, aloft = aloft, seed = box.seed1 }); blastsBox++; blastNote += " live box, cell " + box.cell.ToString("0.00"); return; }
            }
            if (Options.dust && pa <= 600 && high < Mathf.Max(r * 0.7f, 5) && hit.collider != null && !water && seen < 5000 && kg + size > 2)   // no air: the ground under it is flung out in a sheet
            {
                var soil = Ground.Under(body, hit.point, hit.normal, hit.collider); float hurl = soil.loose * Mathf.Clamp(r / 9, 0.3f, 1.6f); if (hurl > 0.05f) { if (box == null || box.dead || !box.vac || !box.Inside(l, box.cell * 20)) { Retire(); booms.Clear(); wetPad = 0; box = new Box(this, Local(hit.point), Mathf.Clamp(r * 4 / 64, 0.4f, 1.4f), null, true) { earth = soil.colour }; } box.Throw(Local(hit.point), LocalDir((Vector3d)hit.normal), Mathf.Max(part, 1.5f), Mathf.Clamp(28 + r * 1.4f, 30, 85), (float)(body.GeeASL * 9.80665)); box.kick = 9 * hurl; box.kickLeft = 0.35f; box.quiet = 0; }
            }
            if (threw && source.box == null && !source.loose) source.free = true;   // no live cloud to grow out of: its trails start at the blast itself
            // in the air or in space: a cluster of rolling puffs that keep the speed of the wreck, then stop in the air, or fly apart without it
            float gap = 1 - Step(0.5f, 2.8f, lp), air = 1 - gap, thick = Mathf.Pow(Mathf.Clamp01(rho / 1.2f), 0.25f), stop = Halt(rho, r), roam = Mathf.Clamp(Mathf.Pow(stop / 0.55f, 1f / 3), 1, 2.4f), halt = gap > 0.999f ? 1e6f : stop; float thin = Mathf.Clamp(Mathf.Pow(101000 / Mathf.Max(pa, 30), 1f / 3), 1, 3.2f), R = r * thin; int n = r < 3 ? 2 : seen > 20000 || r < 9 || trails.Count > 90 ? 4 : 9; if (trails.Count > 180 && r < 9) return; Vector3 v = LocalDir(vel); if (gap > 0.5f) blastsSpace++; else blastsAir++; blastNote += " space share " + gap.ToString("0.00") + ", stops in " + stop.ToString("0.0") + " s, " + n + " puffs";
            // the thinner the air, the less there is to see: nothing holds the gas together, so it spreads at once, is see-through and cools in a moment. Full from 0.03 atm, a few percent below 0.0001 atm
            float body1 = Mathf.Lerp(0.05f, 1, Step(1, 3.48f, lp)), veil1 = Mathf.Lerp(0.3f, 1, body1), chill = Mathf.Lerp(2.6f, 1, body1); blastNote += ", body " + body1.ToString("0.00");
            if (r > 3) { if (lamps.Count > 7) lamps.RemoveAt(0); lamps.Add(new Lamp { at = l, vel = v * Mathf.Lerp(1, 0.5f, thick), r = Mathf.Lerp(R, r, gap), last = Mathf.Lerp(last * 0.8f, 0.8f, gap), drag = halt, power = heat * heat * veil1 }); }
            if (gap > 0.02f)
            {
                // no air to stop it or to burn in: a short flash, then the propellant freezes into a thin sunlit shell that keeps opening and fades
                if (trails.Count > 180) return; float open = Mathf.Lerp(90, 420, Mathf.InverseLerp(2, 60, r));
                var h = new Trail { kind = "puff" }; Vector3 ax = Ball(); var c0 = new Node { pos = l, vel = v, r0 = r * 0.5f, show = 1, wet = r * 1.1f * veil1 * gap * Options.density, sootLife = 1, wetLife = 7, glow = -9 * heat, cool = 5 * chill, lin = open, grow = 1e6f, drag = halt, ash = smoke, link = true }; var c1 = c0; c1.pos += (Vector3d)ax * (r * 0.3f); c1.vel += ax * open * 0.2f; c1.link = false; h.n.Add(c0); h.n.Add(c1); trails.Add(h);
                for (int i = 0; i < n; i++) { Vector3 d = Ball(); float s = open * Rnd(0.5f, 1.15f); var a = new Node { pos = l + (Vector3d)d * (r * 0.2f), vel = v + d * s * 0.55f, r0 = r * 0.2f, show = 1, wet = r * 0.3f * veil1 * gap * Options.density, soot = r * 0.12f * veil1 * (1 - white) * gap * Options.density, sootLife = 3, wetLife = 4, glow = -9 * heat, cool = 4 * chill, lin = s * 0.4f, grow = 1e6f, drag = halt, ash = smoke, link = true }; var b = a; b.pos = l + (Vector3d)d * (r * 0.6f); b.vel = v + d * s; b.link = false; var t = new Trail { kind = "puff" }; t.n.Add(a); t.n.Add(b); trails.Add(t); }
                if (air < 0.02f) return;
            }
            if (gap < 0.5f && vel.magnitude >= 260)   // a fast craft: what races ahead is the front of the fire. The smoke it leaves stays where it was laid and only swells; it used to slide along as a whole, with all its detail
            {
                int m = r < 3 ? 1 : r < 9 || trails.Count > 90 ? 2 : 4; float len = v.magnitude * Mathf.Min(stop, last), dense = Mathf.Pow(Mathf.Clamp(4 * R / Mathf.Max(len, 1), 0.02f, 1), 0.3f);
                for (int i = 0; i < m; i++)
                {
                    Vector3 d = Ahead(Ball(), v); float k = Rnd(0.75f, 1.2f) * (i == 0 ? 1.15f : 0.85f), spd = R / last * Rnd(0.8f, 2.2f) * roam * roam;
                    var q = new Node { r0 = R * 0.22f * k, show = 1, soot = R * 2.2f * sooty * body1 * air * dense * Options.density, wet = R * white * 0.6f * body1 * air * dense, sootLife = Mathf.Lerp(7, 24, pa / 60000), wetLife = 6, glow = -9 * heat, cool = 2.6f * chill / last, lin = R / (0.22f * last), grow = 0.42f * R * k * roam / Mathf.Pow(last, 1f / 3), drag = 0.8f, lift = Mathf.Min(11, 1.2f + R * 0.16f) * air, shine = pale, ash = smoke, link = true };
                    streaks.Add(new Streak { front = q, wide = true, stop = halt * Rnd(0.75f, 1.1f), at = l + (Vector3d)d * (R * 0.12f), vel = v * Mathf.Lerp(1, 0.62f, thick) * (i == 0 ? 1 : Rnd(0.35f, 0.92f)) + d * spd, last = last * Rnd(0.9f, 1.3f), trail = new Trail { kind = "front" } });
                }
                return;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Ball(); float k = Rnd(0.75f, 1.2f), spd = R / last * Rnd(0.4f, 0.9f) * roam * roam; var a = new Node { pos = l + (Vector3d)d * (R * 0.18f), vel = v * Mathf.Lerp(1, 0.45f, thick) + d * (spd * 0.5f), r0 = R * 0.16f * k, show = 1, soot = R * 2.2f * sooty * body1 * air * Options.density, wet = R * white * 0.6f * body1 * air, sootLife = Mathf.Lerp(7, 24, pa / 60000), wetLife = 6, glow = -9 * heat, cool = 2.6f * chill / last, lin = R / (0.22f * last), grow = 0.42f * R * k * roam / Mathf.Pow(last, 1f / 3), drag = halt, lift = Mathf.Min(11, 1.2f + R * 0.16f) * air, shine = pale, ash = smoke, link = true };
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
                jd[n * 4] = V(p, a.r * 0.4f); jd[n * 4 + 1] = Vector4.zero; jd[n * 4 + 2] = Vector4.zero; jd[n * 4 + 3] = new Vector4(2.6f * x, 1.2f * x, 0.42f * x, a.r * 3.2f); n++;
            }
        }
        // burning lumps of solid fuel: they fly out, fall, go on burning where they land, and trail thick white smoke
        readonly List<Chunk> chunks = new List<Chunk>();
        // what a moving craft throws goes its way: at speed hardly anything flies back against it
        Vector3 Ahead(Vector3 d, Vector3 vel) { float f = Mathf.InverseLerp(20, 130, vel.magnitude); if (f <= 0) return d; Vector3 way = vel.normalized; float s = Vector3.Dot(d, way); if (s < 0 && Rnd(0, 1) < f * 0.96f) d -= way * (2 * s); return (d + way * (0.45f * f)).normalized; }
        void Throw(Vector3d at, Vector3 vel, float r, int n) { for (int i = 0; i < n && chunks.Count < 26; i++) { Vector3 d = Ball(), up = (Vector3)(at / at.magnitude); if (Vector3.Dot(d, up) < 0) d -= up * (1.6f * Vector3.Dot(d, up)); d = Ahead(d, vel); var c = new Chunk { heart = source, at = at + (Vector3d)d * (r * 0.04), vel = vel * 0.9f + d * Rnd(35, 95) + up * Rnd(5, 35), last = Rnd(5, 11), size = Rnd(0.35f, 0.9f), trail = new Trail { kind = "chunk" } }; chunks.Add(c); } }
        // smoke trails that a blast throws out by itself: bits too small to see. They fly in arcs, in loose bunches and not evenly all round, thin out towards their end, and then the smoke stays and fades
        class Streak { public bool wide; public Node front; public float stop; public Vector3d at; public Vector3 vel; public float age, last, size, fire, life, wait, late; public Heart heart; public Color ash; public Trail trail; } readonly List<Streak> streaks = new List<Streak>(); float streakTime = -9; int streakLeft; bool veil; float streakBig; Heart source = new Heart(); Vector3 bunch;   // source: the cloud the trails of this wreck belong to
        void Streaks(Vector3d at, Vector3 vel, float r, float fire, float white, Color smoke, bool low, float solid)
        {
            if (r < 2.5f) return; if (Time.time - streakTime > 5 || (at - source.at).magnitude > 6 * Mathf.Max(source.r, r)) { streakLeft = solid > 0.25f ? 8 : 20; streakBig = r; source = new Heart { at = at, r = r, way = low ? Vector3.ProjectOnPlane(vel, (Vector3)(at / at.magnitude)) : vel, loose = !low && vel.magnitude >= 260, ride = Vector3.ClampMagnitude((low ? Vector3.ProjectOnPlane(vel, (Vector3)(at / at.magnitude)) : vel) * 0.45f, low ? Mathf.Clamp(r * 4, 60, 400) : Mathf.Clamp(r * 4, 110, 400)) }; if (source.loose) { double h0 = at.magnitude - body.Radius; float rho0 = (float)body.GetDensity(body.GetPressure(h0), body.GetTemperature(h0)); source.stop = Halt(rho0, r); source.ride = vel * Mathf.Lerp(1, 0.54f, Mathf.Pow(Mathf.Clamp01(rho0 / 1.2f), 0.25f)); /* as fast as the craft was, no limit: only the air stops it */ }; hearts.Add(source); veil = !low && solid < 0.6f && r > 5; } streakTime = Time.time; if (r > streakBig * 1.5f) { streakLeft = Mathf.Max(streakLeft, solid > 0.25f ? 6 : 14); streakBig = r; } source.r = Mathf.Max(source.r, r); source.ash = smoke; int n = Mathf.Min(Mathf.Min(Mathf.RoundToInt(2 + r * 0.3f), 16), Mathf.Min(streakLeft, 34 - streaks.FindAll(x => !x.wide).Count)); Vector3 up = (Vector3)(at / at.magnitude); if (low) vel = Vector3.ProjectOnPlane(vel, up) * 0.55f; float huge = Mathf.Max(1, source.r / 70), more = Mathf.Sqrt(huge);   // a trail grows with a very large fireball, or it never comes out of it
            // F9R: what is left of the cold propellant pours out below as white mist and stays as a puffy column
            if (veil) { veil = false; for (int i = 0; i < 3; i++) { var c = new Streak { heart = source, at = at, vel = vel * 0.25f + Ball() * (i == 0 ? 4 : 16) - up * (i == 0 ? 6 : 14), last = i == 0 ? 6.5f : Rnd(4, 8), size = (i == 0 ? 1.5f : 0.45f) * Mathf.Clamp(r / 16, 0.6f, 1.8f), life = 20, wait = 0.5f + i * 0.35f, ash = Color.Lerp(smoke, new Color(0.93f, 0.93f, 0.94f), 0.4f), trail = new Trail { kind = "streak" } }; streaks.Add(c); } }
            for (int i = 0; i < n && trails.Count < 150; i++)
            {
                bool pale = solid > 0.25f || Rnd(0, 1) < 0.55f; if (i % 3 == 0) bunch = Ball(); Vector3 d = (bunch + Ball() * 0.55f).normalized; float s = Vector3.Dot(d, up); if (low && s < 0.12f) d = (d + up * (0.12f - s + Rnd(0, 0.5f))).normalized; d = Ahead(d, source.way); float big = Rnd(0, 1); big *= big * big;
                var c = new Streak { heart = source, at = at + (Vector3d)d * (r * 0.04), vel = vel + d * (Mathf.Lerp(0.3f, 1.6f, Mathf.Pow(Rnd(0, 1), 1.4f)) * Mathf.Clamp(24 + r * 2.4f, 32, 150) * more), last = (low ? Rnd(2.2f, 5.5f) : Rnd(3.5f, 9)) * more, size = Mathf.Lerp(0.19f, 0.62f, big) * Mathf.Clamp(r / 16, 0.6f, 1.8f) * huge, fire = fire * Rnd(0.55f, 1), life = low ? Rnd(7, 13) : Rnd(11, 18), wait = Rnd(0.05f, 0.35f) + 0.35f * Mathf.Clamp01(source.ride.magnitude / 110), ash = Color.Lerp(smoke, new Color(0.62f, 0.61f, 0.60f), Rnd(0, pale ? 0.3f : 0.12f)), trail = new Trail { kind = "streak" } }; streaks.Add(c); streakLeft--;
            }
        }
        // a trail starts only where there is smoke already: 1 = go, 0 = wait for the smoke, -1 = none came
        int Rooted(Heart h, Vector3 way, ref Vector3d at, ref float late, float dt) { if (h != null && (h.loose || h.free)) { at = h.at + (Vector3d)way.normalized * (h.r * 0.1); return 1; } if (h == null || h.box == null && box == null) return 1; if (h.box != null && h.box.Root(h.at, way.normalized, h.r, out at)) return 1; late += dt; return late > 1 ? -1 : 0; }
        void Fly(float dt)
        {
            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                var c = streaks[i]; if (c.wait > 0) { c.wait -= dt; continue; } if (c.age == 0) { int ok = Rooted(c.heart, c.vel, ref c.at, ref c.late, dt); if (ok < 0) streaks.RemoveAt(i); if (ok <= 0) continue; trails.Add(c.trail); } c.age += dt;   // not sooner: a trail with nothing in it is swept away
                double m = c.at.magnitude; if (c.age > c.last || body.ocean && m < body.Radius) { streaks.RemoveAt(i); continue; } Vector3 up = (Vector3)(c.at / m); double alt = m - body.Radius; float rho = (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), left = 1 - c.age / c.last, k = c.size / 0.38f;
                if (c.wide)
                {
                    c.vel *= Mathf.Exp(-dt / c.stop); Vector3d to = c.at + (Vector3d)c.vel * dt; RaycastHit wall; if (Physics.Raycast((Vector3)World(c.at), Dir((Vector3d)c.vel), out wall, c.vel.magnitude * dt + 0.2f, 1 << 15, QueryTriggerInteraction.Ignore)) { streaks.RemoveAt(i); continue; } c.at = to; float u = c.vel.magnitude, full = Mathf.Sqrt(left);
                    var q = c.front; q.pos = to; q.vel = c.vel.normalized * Mathf.Min(u * 0.05f, 20) + Ball() * Mathf.Min(q.r0 * 0.25f, 6); q.r0 *= 0.45f + 0.55f * full; q.grow *= 0.5f + 0.5f * full; q.soot *= full; q.wet *= full; q.glow *= 0.35f + 0.65f * full; fed.Add(c.trail); c.trail.Put(q, true, Mathf.Max(q.r0 * 0.6f, u * 0.11f)); continue;
                }
                c.vel -= up * (float)(body.gMagnitudeAtCenter / (m * m)) * dt; c.vel -= c.vel * Mathf.Min(rho * c.vel.magnitude * 0.0055f / Mathf.Max(c.size, 0.25f) * dt, 0.5f); Vector3d next = c.at + (Vector3d)c.vel * dt; Vector3 a = (Vector3)World(c.at), b = (Vector3)World(next); RaycastHit hit; if (Physics.Raycast(a, b - a, out hit, (b - a).magnitude + 0.2f, 1 << 15, QueryTriggerInteraction.Ignore)) { streaks.RemoveAt(i); continue; } c.at = next;
                Feed(c.trail, b, Dir((Vector3d)c.vel), Vector3.zero, c.size * (0.35f + 0.65f * left), (6 + 40 * left) * k * k, 2.6f * Mathf.Pow(k, 1.6f) * Mathf.Min(1, left * 2.5f) * (0.35f + 0.65f * left), 0, c.life, 1, -17 * left * left * c.fire, c.ash, 0, NoIds, carry: 0.12f, cool: 0.9f, apart: 0.09f, whole: true, heart: c.heart);   // wide apart: all trails share 1000 pieces
            }
        }
        static readonly uint[] NoIds = new uint[0];
        void Chunks(float dt)
        {
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                var c = chunks[i]; if (c.age == 0) { int ok = Rooted(c.heart, c.vel, ref c.at, ref c.late, dt); if (ok < 0) chunks.RemoveAt(i); if (ok <= 0) continue; trails.Add(c.trail); } c.age += dt; if (c.age > c.last) { chunks.RemoveAt(i); continue; } double r = c.at.magnitude; Vector3 up = (Vector3)(c.at / r); double alt = r - body.Radius; float rho = (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), left = 1 - c.age / c.last;
                if (!c.down)
                {
                    c.vel += -up * (float)(body.gMagnitudeAtCenter / (r * r)) * dt; c.vel -= c.vel * Mathf.Min(rho * c.vel.magnitude * 0.0035f / c.size * dt, 0.5f); Vector3d next = c.at + (Vector3d)c.vel * dt; Vector3 a = (Vector3)World(c.at), b = (Vector3)World(next); RaycastHit hit;
                    if (body.ocean && next.magnitude < body.Radius) { chunks.RemoveAt(i); continue; } if (Physics.Raycast(a, b - a, out hit, (b - a).magnitude + 0.3f, 1 << 15, QueryTriggerInteraction.Ignore)) { c.down = true; next = Local(hit.point); c.vel = Vector3.zero; } c.at = next;
                }
                float burn = Mathf.Sqrt(left) * c.size; Feed(c.trail, (Vector3)World(c.at) + (c.down ? Dir((Vector3d)up) : Vector3.zero), Dir((Vector3d)c.vel), c.down ? Dir((Vector3d)up) * 0.35f : Vector3.zero, 0.5f + c.size * 0.5f, c.down ? 60 : 25, 5.5f * burn, 0, 26, 1, 26 * burn, c.heart != null ? c.heart.ash : new Color(0.93f, 0.91f, 0.88f), 0, NoIds, carry: 0.12f, apart: 0.16f, whole: true, heart: c.heart);
            }
        }
        // smoke behind pieces of the real parts
        Vector3d fireAt; float fireNow = 1, fireTime = -9;   // the last blast: its pieces burn only if it did
        readonly List<Bits> bits = new List<Bits>();
        internal float Piece(object batch, int count, Func<int, float, Vector3> where, Func<int, float> until, float age, bool air, PieceShape[] shapes = null, Quaternion frame = default(Quaternion))
        {
            Bits b = null; foreach (var x in bits) if (x.batch == batch) b = x; int busy = 0; foreach (var x in bits) if (x.end > 0) busy += x.which.Length;
            bool near = count > 0 && age < 0.6f && Time.time - fireTime < 0.8f && (Local(where(0, age)) - fireAt).magnitude < 80; if (b == null) { if (age > 3 || busy >= 30 || count == 0 || !air) return near ? fireNow : -1; int n = Mathf.Min(5, Mathf.Min(count, 30 - busy)); var best = new List<int>(); for (int i = 0; i < count; i++) if (Mathf.Min(until(i), 7) > age + 0.15f) best.Add(i); if (best.Count == 0) return -1; n = Mathf.Min(n, best.Count); Func<int, float> big = i => until(i) * (shapes == null || i >= shapes.Length ? 1 : 0.4f + Mathf.Sqrt(shapes[i].Mean)); best.Sort((p, q) => big(q).CompareTo(big(p))); b = new Bits { shapes = shapes,  batch = batch, which = new int[n], trails = new Trail[n], was = new Vector3[n], fire = near ? fireNow : 1, heart = near && Time.time - streakTime < 5 ? source : null };
                b.frame = frame; for (int i = 0; i < n; i++) { b.which[i] = best[i]; b.end = Mathf.Max(b.end, Mathf.Min(until(best[i]), 7)); b.trails[i] = new Trail { kind = "bit" }; trails.Add(b.trails[i]); b.was[i] = where(best[i], 0);
                    for (float t = 0; t < age; t += 0.08f) { int had = b.trails[i].n.Count; Vector3 p = where(best[i], t); Trace(b, i, p, (where(best[i], t + 0.04f) - p) / 0.04f, t); var l = b.trails[i].n; if (l.Count > had) { var q = l[l.Count - 1]; q.age = age - t; l[l.Count - 1] = q; } }   // the mod cuts parts up on another thread and shows the pieces a little late: the way they have come already smokes
                    if (age > 0) b.was[i] = where(best[i], age - Mathf.Min(Mathf.Max(Time.deltaTime, 0.005f), age)); } bits.Add(b); }
            b.seen = true; b.frame = frame; if (age > b.end) b.end = -1; if (near) b.fire = fireNow; float dt = Mathf.Max(Time.deltaTime, 0.005f);
            for (int i = 0; i < b.which.Length; i++) { float end = Mathf.Min(until(b.which[i]), 7); if (age > end || trails.IndexOf(b.trails[i]) < 0 && age > 0.5f) continue; Vector3 p = where(b.which[i], age); if (float.IsNaN(p.x)) continue; Vector3 v = (p - b.was[i]) / dt; b.was[i] = p; Trace(b, i, p, v, age); }
            return b.fire;
        }
        void Trace(Bits b, int i, Vector3 p, Vector3 v, float age)
        {
            float left = Mathf.Clamp01(1 - age / Mathf.Max(b.end, 0.1f)), r0 = 0.38f; int w = b.which[i]; if (b.shapes != null && w < b.shapes.Length && v.sqrMagnitude > 1) { var s = b.shapes[w]; Quaternion q = b.frame * s.Turn(age); r0 = Mathf.Clamp(0.8f * s.Wide(q, v), 0.07f, 3.5f); p += q * s.tip * 0.45f; } float k = r0 / 0.38f; Feed(b.trails[i], p, v, Vector3.zero, r0, (9 + 40 * left) * k * k, 1.5f * Mathf.Pow(k, 1.6f) * (0.25f + left) * Mathf.Lerp(0.35f, 1, b.fire), 0, 6, 1, 4 * left * b.fire * b.fire, Color.Lerp(new Color(0.85f, 0.86f, 0.88f), b.heart != null ? b.heart.ash : new Color(0.46f, 0.455f, 0.45f), b.fire), 0, None, carry: 0.12f, whole: b.heart != null, heart: b.heart);
        }
        static readonly uint[] None = new uint[0];
        void Sweep() { for (int i = bits.Count - 1; i >= 0; i--) { if (!bits[i].seen) bits.RemoveAt(i); else bits[i].seen = false; } }
        int Bursts(Vector3d corner, float dt)
        {
            int made = 0; for (int i = booms.Count - 1; i >= 0; i--)
            {
                var b = booms[i]; b.age += dt; float after = b.last + (b.wet && b.r < 25 ? 0 : b.r > 8 ? 14 : 4);   // the sea puts small fires out; much fuel floats and burns on
                if (b.age > after) { booms.RemoveAt(i); continue; } if (jetCount >= 15) continue; b.at += (Vector3d)b.vel * dt; b.vel *= Mathf.Exp(-dt / 0.5f); Vector3 p = box.In(b.at); float tau = Mathf.Max(0.15f, b.r / 105), wide = 1.4f * b.r, far = wide * (1 - Mathf.Exp(-b.age / tau)); b.front = b.start + far; b.pace = 0.8f * wide / tau * Mathf.Exp(-b.age / tau); float sweep = Mathf.Pow(Mathf.Clamp01(1.03f - 1.06f * far / wide), 0.8f) * Mathf.Min(1, 2.5f * b.start / b.front + 0.25f); int j = jetCount++ * 4; made++;
                bool boom = b.age < b.push; float ember = b.aloft ? 0 : 1 - Mathf.Clamp01(b.age / after), lit = boom ? 1 : Mathf.Pow(Mathf.Clamp01(1 - b.age / (b.last * 1.15f)), 1.5f), flick = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 9, i * 5.1f);
                float ball = boom ? Mathf.Lerp(b.start, Mathf.Max(b.r * 0.54f, b.start), 1 - Mathf.Pow(1 - Mathf.Clamp01(b.age / b.push), 2)) : Mathf.Max(b.r * 0.2f, b.start * 0.7f) * ember + 0.1f;   // it starts at the size of the part that went up, on the spot, and grows from there
                jd[j] = new Vector4(p.x, p.y + (boom ? (ball - b.start) * (b.aloft ? 0.30f : 0.08f) : 0), p.z, ball); jd[j + 1] = new Vector4(b.front, Mathf.Min(b.pace, 95), Mathf.Max(b.front * 0.22f, box.cell * 2.2f), boom ? -1 - Mathf.Clamp01(b.age / b.push) * 1.98f - 2 * b.seed : -1);   // which bursts, and how far they are
                jd[j + 2] = boom ? new Vector4(4.4f / b.push, 3.8f / b.push * Mathf.Max(b.sooty, 0.42f), 5.4f / b.push * b.fire, b.dust * 2.2f * sweep) : new Vector4(0, 0.7f * ember * b.sooty, 1.5f * ember * b.fire, b.dust * 2.2f * sweep); jd[j + 3] = new Vector4(2.3f, 1.05f, 0.36f, b.r * 2.4f) * (lit * flick * b.fire * b.fire); jd[j + 3].w = b.r * 2.4f;
            }
            return made;
        }
    }
}
