using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // the cloud of a blast. The trails it threw out hang on it: they start inside its smoke, are left behind there and only fade with it
    class Heart { public Vector3 way; public float stop = 0.5f; public bool loose, free; public float born = Time.time; public Vector3 ride; public Color ash = new Color(0.46f, 0.455f, 0.45f); public Vector3d at; public Box box; public float r, left = 1; }
    struct Node { public float seed; public float focus, away; /* the bell of an engine near space: distance from its front to the engine, speed at which the craft leaves the gas behind */ public float roll; /* where in the row of eddies along its edge this piece lies, in radians */ public float gas, apart, load, weight; /* exhaust near space, see Bloom.cs: how it grows, the speed at which it flies apart, the time in which it sweeps up its own weight of air, gravity */ public float free; /* 0 to 1: how little the air holds this smoke together */ public float long1, mouth, slim; /* radius of the nozzle, and by how much the smoke is narrower than its full width right at it */ public Box host; public float held; /* the live cloud that draws this smoke instead, and how much of it: it comes back into view as that cloud goes */ public float mixed; /* 0 to 1: how far other smoke has caught this jet, see Merge.cs */ public float lit; /* metres of flame behind the nozzle, 0 = cools by the clock */ public float tie; public Vector3d pos, from; public Vector3 jet, blown, slip, carry; public float far, pace; public Vector3 vel, wind; public float age, r0, grow, soot, wet, sootLife, wetLife, glow, show, lin, cool, drag, lift, shine, dim, leave, bell, cond, gap, coil, odo, turn, fall, floor; public Vector3 split, run; public Color ash, dye; public bool link; public Vector3 bed, wall; public float sunk, stuck, look; public bool laid; }   // bed, wall: which way the ground and whatever stands in the way push back; sunk, stuck: how far the smoke still has to come out; look: age at which to feel for them again
    // A chain of smoke in the planet's own frame. Each node widens by the momentum the exhaust left in the air: radius = r0 + 0.35 (momentum per metre x time / air density)^(1/3)
    class Trail
    { public float seed = UnityEngine.Random.value, turned; public float born = -1;   // when it was first drawn: it fades in
       
        public readonly List<Node> n = new List<Node>(); public readonly HashSet<uint> ids = new HashSet<uint>(); public string kind; public Heart heart; public bool live, exhaust, dusty; public struct Neck { public Vector3d pos; public float r0, share; } public readonly List<Neck> necks = new List<Neck>(); public float meet;   // the nozzles this plume comes out of, and how far the outermost lies from the middle
        public float wide, push, reach, split = -9; public HashSet<uint> past; public Node cut; public bool seeded;   /* exhaust: how broad and how strong it is now (both glide); the engines it had before the last change, and its last piece then */
         public Node head; public double odo; public float turn; public float lastSeen;
        // how far a piece is from the nozzle it left
        internal static float Away(ref Node q) => q.far <= 0 ? 1e6f : Flown(ref q, q.age) + q.pace * q.age;
        // exhaust leaves as wide as the nozzle, as a smooth cone; it reaches its full width a few nozzles further on, and the lumps grow into it from there (user, 2026-12-24)
        internal static float Cone(float slim, float mouth, float away) => slim <= 0 || mouth <= 0 ? 0 : slim * Mathf.Exp(-away / (3.2f * mouth));
        // A jet is smooth and nearly straight first; eddies eat their way in from its edge and it breaks up only further on, the later the thinner the air (user, 2026-12-24). long1 = how many times longer than at the ground
        internal static float Rough(float mouth, float away, float long1) => mouth <= 0 ? 1 : Mathf.Lerp(0.07f, 1, Mathf.SmoothStep(0, 1, (away / (mouth * Mathf.Max(long1, 1)) - 5) / 33));
        internal static float Open(ref Node q) => q.mouth <= 0 || q.far <= 0 ? 1 : 1 - Mathf.Exp(-Away(ref q) / (13 * q.mouth * Mathf.Max(q.long1, 1)));   // share of its later width that it has reached
        public static float Radius(ref Node q) { float w = Wide(ref q); if (q.mouth <= 0 || q.age > 3) return w; float lip = q.r0 - q.slim; return lip + Mathf.Max(w - lip, 0) * Open(ref q); }
        static float Puff(float a, float b) { a = Mathf.Max(a, 0.01f); b = Mathf.Max(b, 0.01f); float x = Mathf.Min(a, b), y = x / Mathf.Max(a, b); return x * Mathf.Pow(1 + y * y * y, -1f / 3); }   // flies freely first, then held by the air it has swept up: a blunt bell, not a cone
        // The bell is a hollow paraboloid with the engine at its focus, as the booster of CRS-35 filmed it (References/Studies/Space Jellyfish): front = focus ahead of the engine, half width there = 2 x focus. Later it closes again, to about half at its tail
        public static float bellLife = 15;
        internal static float Bulb(ref Node q) { float x = q.age / bellLife; return 2 * Mathf.Sqrt(q.focus * (q.away * q.age + q.focus)) * (1 - 0.62f * Mathf.SmoothStep(0, 1, (x - 0.28f) / 0.72f)); }
        static float Wide(ref Node q) => q.focus > 0 ? Mathf.Min(Bulb(ref q), 30000) : q.gas > 0 ? Mathf.Min(q.r0 + Puff(q.apart * q.age, q.gas * Mathf.Sqrt(q.age)), 30000) : Mathf.Min(q.r0 + Mathf.Min((q.lin > 0 ? q.lin : 32) * q.age, q.grow * Mathf.Pow(q.age, 1f / 3)) + (q.bell > 0.1f ? q.bell * (1 - Mathf.Exp(-q.age * 1100 / Mathf.Max(q.bell, 4))) : 0)+ Spread(ref q) + Fan(q.free, q.age), 2500);
        // where the air is thin nothing stops the particles of a booster: they fly on sideways, so the plume opens into a wide cone and thins out by itself
        internal static float Fan(float free, float age) { if (free <= 0) return 0; float t = 1.2f + 6.8f * free; return 62 * free * t * (1 - Mathf.Exp(-age / t)); }
        // old smoke keeps mixing into the air around it, faster the thinner the air: a line turns into a band of cloud and then into haze
        static float Spread(ref Node q) { if (q.drag > 1000 || q.fall > 0) return 0; float s = q.cond > 0 ? 1.1f + 1.7f * Mathf.Min(q.cond, 1.8f) : q.far > 0 ? 0.30f : 0; return s * q.age * (1 - Mathf.Exp(-q.age / 14)); }
        // thick smoke hides its own thinning, so an exponential fade alone left a solid column standing for minutes: it is gone after 1.6 of its life
        public static float hold = 0.3f;   // share of its time that smoke keeps its full thickness
        // how long smoke lasts says only when and how fast it dissipates, never how thick it leaves the engine (user, 2026-12-24): it used to thin from the first moment, so a shorter life made fresh trails faint
        static float Soot(ref Node q) { float a = q.age * Options.clear, x = a / (1.6f * Mathf.Max(q.sootLife, 0.01f)); if (x >= 1) return 0; if (q.far <= 0) return q.soot * Mathf.Exp(-a / q.sootLife) * (1 - x) * (1 - x); /* dust and the trails of wreckage */ return q.soot * Stay(x); }
        internal static float Stay(float x) { float k = Mathf.SmoothStep(1, 0, (x - hold) / (1 - hold)); return k * k * k; }   // x = share of its time that has passed; the cloud on a launch pad goes the same way (Box.life)
        // A booster's grains glow until they have flown and mixed for a certain way, longer behind a bigger motor: Shuttle launch (KSC-08pd0226), two motors of 12 MN: white-hot for about 165 m, orange to 210, smoke from 230. That is 0.047 m for each root of a newton
        public static float flameLong = 0.047f;
        public static float Heat(ref Node q) { if (q.lit <= 0 || q.glow <= 0) return q.glow * Mathf.Exp(-q.age * q.cool); float z = (Flown(ref q, q.age) + q.pace * q.age) / q.lit; return q.glow * Mathf.SmoothStep(1, 0, (z - 0.55f) / 0.45f); }
        internal static Vector3 Jet(ref Node q) => q.far <= 0 || q.age >= 6 ? Vector3.zero : q.jet * ((1 - q.mixed) * (Flown(ref q, q.age + 0.02f) - Flown(ref q, q.age)) * 50 / Mathf.Max(q.jet.magnitude, 0.01f));   // its speed out of the nozzle
        internal static float Weight(ref Node q) { float r = Radius(ref q); return (Soot(ref q) + q.wet * 0.3f) * 0.05f + r * r; }   // for each metre of trail: mostly the air that it has drawn in
        public static float Ext(ref Node q, float r) { float s = Soot(ref q), w = q.wet * Mathf.Exp(-q.age * Options.clear / q.wetLife) * Wet(ref q), all = (s + w) * q.show * 1.9f / (Mathf.PI * r * r); if (q.cond > 0) all /= 1 + all * r / 5; return all * (q.far > 0 ? q.pace / (q.pace + (Flown(ref q, q.age + 0.02f) - Flown(ref q, q.age)) * 50) : 1); }   // smoke that still races away is stretched thin
        // a re-entry wake is only glowing mist at first; it cools and freezes into cloud a little later
        static float Wet(ref Node q) => q.focus > 0 ? Mathf.SmoothStep(1, 0, (q.age / bellLife - 0.45f) / 0.60f) : q.gas > 0 ? q.apart < 100 ? 1 : 1 - Mathf.Exp(-q.age / 0.7f) /* the vapour takes a moment to freeze */ : q.cond > 0 ? Mathf.SmoothStep(0, 1, (q.age / (q.cond * (0.7f + 0.9f * Mathf.PerlinNoise(q.odo / 900, 11.3f))) - 0.15f) / 3.2f) : Mathf.Clamp01(q.age * 4);
        // how far the exhaust has shot out of the nozzle. A jet blown into passing air (Margason): 1.6 (width x speed ratio)^(2/3) (way of the craft)^(1/3), so fast at first, slower as it drags air along, then only smoke that drifts
        public static float Flown(ref Node q, float age) => q.far <= 0 ? 0 : Mathf.Min(Mathf.Min(2800 * age, q.far * Mathf.Pow(Mathf.Min(age, 6), 1f / 3)), q.jet.magnitude);
        public static Color Tint(ref Node q) { float s = Soot(ref q), w = q.wet * Mathf.Exp(-q.age / q.wetLife) * (q.cond > 0 ? Wet(ref q) : 1); return Color.Lerp(q.ash, q.dye.a > 0 ? q.dye : new Color(0.95f, 0.95f, 0.95f), w / Mathf.Max(s + w, 1e-6f)); }
        float wave; public static float rolls = 1;
        // how strongly the edge curls: nothing at the lip, where the jet is smooth, full once it has begun to break up; later the eddies fall apart into the usual lumps
        internal static float Curl(ref Node q) => q.far <= 0 || q.coil > 0 || q.gas > 0 ? 0 : rolls * Mathf.SmoothStep(0, 1, (Rough(q.mouth, Away(ref q), q.long1) - 0.10f) / 0.5f) * Mathf.Exp(-q.age / 7) * (1 - 0.8f * q.free) * (1 - q.mixed);
        public void Put(Node h, bool on, float gap, float every = 0)
        {
            h.odo = (float)(n.Count > 0 ? odo + Math.Min((n[n.Count - 1].from - h.pos).magnitude, 5000) : odo);
            if (exhaust && on) { var y = h; y.age = 0.35f; float want = Mathf.Clamp(1.9f * Radius(ref y), 2, 220); wave = wave <= 0 ? want : wave + (want - wave) * Mathf.Min(0.02f, 1); h.roll = n.Count > 0 ? n[n.Count - 1].roll + Mathf.Max(h.odo - n[n.Count - 1].odo, 0) * 6.2832f / wave : 0; }   // eddies stand about two radii apart; their row belongs to the smoke, so they travel and grow with it and never boil in place
            head = h; if (!on) { if (live && n.Count > 0) { var e = n[n.Count - 1]; e.link = false; n[n.Count - 1] = e; } live = false; return; }
            bool fresh = !live; live = true; lastSeen = Time.time; if (!fresh && n.Count > 0 && (n[n.Count - 1].from - h.pos).magnitude < gap && (every <= 0 || n[n.Count - 1].age < every)) return;
            odo = h.odo; h.link = true; h.from = h.pos; n.Add(h);
        }
        // a node that is no longer needed glides onto the line between its neighbours first, so old smoke does not jump when it goes
        public bool Drop(int i) { if (i < 1 || i > n.Count - 2 || n[i].leave > 0 || n[i - 1].leave > 0 || n[i + 1].leave > 0 || !n[i].link || !n[i - 1].link) return false; var q = n[i]; q.leave = 0.001f; n[i] = q; return true; }
        // along the trail its detail also wanders slowly to the side, so a straight plume never runs through the same part of the noise twice in step
        internal static float wander = 0.3f; public static Vector3 Wander(float o) { Vector3 w = Vector3.zero; float len = 230; for (int k = 0; k < 3; k++, len *= 2.9f) { float a = o * 6.2832f / len; w += new Vector3(Mathf.Sin(a + k), Mathf.Sin(a * 0.83f + 2 + k * 2), Mathf.Sin(a * 1.21f + 4 + k)) * (0.05f * len); } return w * wander; }
        public Vector3 Carried(int i) { var q = n[i]; if (q.leave <= 0 || i < 1 || i > n.Count - 2) return q.carry; var a = n[i - 1]; var b = n[i + 1]; Vector3d d = b.pos - a.pos; double s = Vector3d.Dot(q.pos - a.pos, d) / Math.Max(d.sqrMagnitude, 1e-6); s = s < 0.02 ? 0.02 : s > 0.98 ? 0.98 : s; return Vector3.Lerp(q.carry, Vector3.Lerp(a.carry + Wander(a.odo), b.carry + Wander(b.odo), (float)s) - Wander(q.odo), Mathf.SmoothStep(0, 1, q.leave)); }   // its sway goes over too (Twin adds its own again), or the detail jumps when the piece is removed
        public void Shown(int i, out Vector3d p, out float r, out float x)
        {
            var q = n[i]; p = q.pos; r = Radius(ref q); x = Ext(ref q, r); if (q.leave <= 0 || i < 1 || i > n.Count - 2) return; var a = n[i - 1]; var b = n[i + 1]; float ra = Radius(ref a), rb = Radius(ref b), u = Mathf.SmoothStep(0, 1, q.leave); Vector3d d = b.pos - a.pos; double s = Vector3d.Dot(p - a.pos, d) / Math.Max(d.sqrMagnitude, 1e-6); s = s < 0.02 ? 0.02 : s > 0.98 ? 0.98 : s;
            p += (a.pos + d * s - p) * u; r = Mathf.Lerp(r, Mathf.Lerp(ra, rb, (float)s), u); x = Mathf.Lerp(x, Mathf.Lerp(Ext(ref a, ra), Ext(ref b, rb), (float)s), u);
        }
        internal static double Sea;   // smoke that is blown down spreads over the water, it does not go in
        public void Step(float dt, int turn, double radius, double time)
        {
            for (int i = 0; i < n.Count; i++)
            {
                if (n[i].gas > 0)   // near space: no wind and no eddies. It keeps its speed until it has swept up air, and falls like anything else
                {
                    var g = n[i]; float a0 = g.age; g.age += dt; float held = (1 + a0 / g.load) / (1 + g.age / g.load); Vector3d go = (Vector3d)g.vel * dt; g.pos += go; g.blown += (Vector3)go; g.vel *= held; g.vel -= (Vector3)(g.pos / g.pos.magnitude) * (g.weight / (1 + g.age / g.load) * dt); n[i] = g; continue;
                }
                var q = n[i]; Vector3d start = q.pos; if (q.far > 0 && q.age < 6) q.pos += (Vector3d)q.jet * ((1 - q.mixed) * (Flown(ref q, q.age + dt) - Flown(ref q, q.age)) / Math.Max(q.jet.magnitude, 0.01f)); q.age += dt; if ((i & 7) == turn) q.wind = q.cond > 0 ? Shear(q.pos, radius, time) : Wind(q.pos, radius, time); float slow = Mathf.Exp(-dt / (q.drag > 0 ? q.drag : 1.2f)); bool still = q.drag > 1000; Vector3d was = q.pos;
                if (heart != null && q.tie > 0.01f) { q.show = Mathf.Lerp(1, heart.left, q.tie); }
                else if (q.host != null) { q.show = Mathf.MoveTowards(q.show, 1 - q.held * (q.host.dead ? 0 : q.host.fade), dt / 2); if (q.host.dead && q.show >= 1) q.host = null; }
                q.pos += (Vector3d)(q.vel + (still ? Vector3.zero : q.wind * Mathf.Clamp01(q.age * 0.5f) + (Vector3)(q.pos / q.pos.magnitude) * (q.lift * Mathf.Clamp01(q.age) * Mathf.Exp(-q.age / 14)))) * dt; q.vel *= slow; if (Sea > 0) { double m0 = q.pos.magnitude; if (m0 < Sea + 0.5) { Vector3 u0 = (Vector3)(q.pos / m0); q.pos *= (Sea + 0.5) / m0; float dn = Vector3.Dot(q.vel, u0); if (dn < 0) q.vel -= u0 * dn; } } q.blown += (Vector3)(q.pos - was); if (q.fall > 0) { double m = q.pos.magnitude; Vector3 up = (Vector3)(q.pos / m); if (m - radius < q.floor) { q.pos *= (radius + q.floor) / m; q.vel = Vector3.zero; q.fall = 0; q.sootLife = Mathf.Min(q.sootLife, 0.5f); } else q.vel -= up * (q.fall * dt); } else if (Feel != null && q.cond <= 0 && !(q.far > 0 && q.age < 6)) { if ((i & 7) == turn && q.age >= q.look) Feel(ref q, Radius(ref q), (Vector3)(q.pos - start) / Mathf.Max(dt, 1e-3f)); if (q.bed != Vector3.zero || q.wall != Vector3.zero) q.laid = true; if (q.bed != Vector3.zero) Yield(ref q, start, q.bed, ref q.sunk, dt); if (q.wall != Vector3.zero) Yield(ref q, start, q.wall, ref q.stuck, dt); } n[i] = q;   // no air: grains fly on, fall and lie still
            }
            for (int i = 1; i < n.Count - 1; i++)   // a sharp corner in a thin trail is pulled straight: eddies would round it off at once
            {
                var q = n[i]; if (!q.link || !n[i - 1].link || q.far > 0 && q.jet.sqrMagnitude > 1600 || q.laid /* spreading over the ground: pulled back into line it stayed a heap */ || q.cond > 0 || q.fall > 0 || q.age < 0.2f) continue; Vector3 mid = (Vector3)((n[i - 1].pos + n[i + 1].pos) * 0.5 - q.pos); float len = (float)(n[i + 1].pos - n[i - 1].pos).magnitude, off = mid.magnitude, least = q.far > 0 ? 0.03f : 0.10f; if (off < least * len || off < (q.far > 0 ? 0.1f : 0.35f) * Radius(ref q)) continue;   // the threads of separation motors are blown about by the main engines: straightened sooner
                Vector3 pull = mid * ((1 - Mathf.Exp(-dt / (q.far > 0 ? 0.12f : 0.6f))) * Mathf.Clamp01((off / Mathf.Max(len, 0.1f) - least) * 5)); q.pos += (Vector3d)pull; q.blown += pull; n[i] = q;
            }
            // the detail travels with the smoke. Where the wind pulls two pieces far apart it may slip a little instead, or it would smear into streaks
            Vector3 slip = Vector3.zero, next = Vector3.zero; float ease = 1 - Mathf.Exp(-dt / 4); for (int i = n.Count - 1; i >= 0; i--) { var q = n[i]; if (i < n.Count - 1) { float len = (float)(q.pos - n[i + 1].pos).magnitude; slip *= Mathf.Exp(-len / (8 * Mathf.Max(Radius(ref q), 1))); Vector3 d = q.blown + slip - next; float most = 0.6f * len, m = d.magnitude; if (m > most) slip += d * (most / m - 1); } next = q.blown + slip; q.slip += (slip - q.slip) * ease; q.carry = q.blown + q.slip; n[i] = q; }   // eased: a piece that is dropped must not move the detail of all older ones at once
            // thin out: drop gone nodes at the old end, and nodes closer together than their own size
            int gone = 0; while (gone < n.Count) { var q = n[gone]; float r = Radius(ref q); if (q.age > 1 && Ext(ref q, r) * r < (q.gas > 0 ? 0.0004f : 0.004f) && q.shine * Mathf.Exp(-q.age * q.dim) < 0.004f || q.age > 900) gone++; else break; } if (gone > 0) n.RemoveRange(0, gone);
            if (turn == 0) for (int i = n.Count - 2; i > 0; i--) { var q = n[i]; if (!n[i - 1].link || !q.link) continue; if ((n[i + 1].pos - n[i - 1].pos).magnitude < 1.1f * Radius(ref q)) Drop(i); }
            for (int i = n.Count - 2; i > 0; i--) if (n[i].leave > 0) { var q = n[i]; q.leave += dt / 1.5f; n[i] = q; if (q.leave >= 1) n.RemoveAt(i); }   // by now it lies exactly on the line between its neighbours
        }
        internal delegate void Feeler(ref Node q, float r, Vector3 speed); internal static Feeler Feel;
        // smoke cannot go into the ground, a hill or a building: what would have gone in runs along the surface instead, each piece to its own side, so a stream that hits the ground spreads out over it
        static void Yield(ref Node q, Vector3d start, Vector3 face, ref float deep, float dt)
        {
            Vector3 go = (Vector3)(q.pos - start); float into = -Vector3.Dot(go, face); Vector3 add = Vector3.zero;
            if (into > 0) { float a = Mathf.PerlinNoise(q.odo * 0.11f, 5.7f) * 25; Vector3 e = Vector3.Cross(face, Mathf.Abs(face.x) < 0.8f ? Vector3.right : Vector3.up).normalized, along = go + face * into, side = (e * Mathf.Cos(a) + Vector3.Cross(face, e) * Mathf.Sin(a)) + along / Mathf.Max(into, 1e-4f) * 0.6f; add = face * into + (q.far > 0 ? Vector3.zero : Vector3.ClampMagnitude(side, 1) * (into * 0.75f));   /* exhaust keeps its line, or the columns of two engines part again */ }
            float v = -Vector3.Dot(q.vel, face); if (v > 0) { q.vel += face * v; if (add != Vector3.zero && q.far <= 0) q.vel += Vector3.ClampMagnitude(add - face * Vector3.Dot(add, face), 1) * (v * 0.6f); q.grow *= 1 + Mathf.Min(v * 0.004f, 0.15f); }
            if (deep > 0 && q.far <= 0) { float up = Mathf.Min(deep, (q.far > 0 ? 0.8f : 3 + deep * 1.5f) * dt); deep -= up; add += face * up; }
            q.pos += (Vector3d)add; q.blown += add;
        }
        // high up the wind turns slowly with height: a long trail leans into wide, soft bends (strong thin layers gave hard zig-zags)
        static float Soft(float x, float y) => (Mathf.PerlinNoise(x, y) - 0.5f) * 2;
        static Vector3 Shear(Vector3d p, double radius, double time)
        {
            double m = p.magnitude; float h = (float)(m - radius), air = Mathf.InverseLerp(70000, 55000, h) * Options.wind; Vector3 up = p / m, e = Vector3.Cross(up, Vector3.forward).normalized, n = Vector3.Cross(up, e); float s = (float)((p.x * 0.8 + p.y * 1.1 + p.z * 0.6 + 4e6) % 200000), t = (float)(time % 9000) / 60;
            float layer = h / 5200, a = Soft(layer, 3.1f + t * 0.3f) * 13 + Soft(layer * 2.3f, s / 9000) * 2.6f + Soft(s / 1900, 41) * 0.7f, b = Soft(layer + 50, 9.4f - t * 0.3f) * 13 + Soft(layer * 2.3f + 70, s / 9000 + 20) * 2.6f + Soft(s / 1900 + 30, 73) * 0.7f, c = Soft(s / 4000, layer + 90) * 1.5f; return (e * a + n * b + up * c) * air + Weather.Local(p, radius) * 0.5f;
        }
        // the wind at that height (Wind.cs) plus slow eddies, so a column bends and breaks up
        static Vector3 Wind(Vector3d p, double radius, double time)
        {
            Vector3 w = Weather.Local(p, radius); float s = w.magnitude;
            float x = (float)((p.x + 7e6) % 9000) / 95, y = (float)((p.y + 7e6) % 9000) / 95, z = (float)((p.z + 7e6) % 9000) / 95, t = (float)(time % 9000) / 22; float g = 0.45f + s * 0.06f;
            // gusts: each part of the trail gets its own strength and heading, in patches of about 500 m and 130 m that drift along
            float a = x * 0.19f, b2 = y * 0.19f, c = z * 0.19f, q = t * 0.8f, big = Mathf.PerlinNoise(a + q, b2 + c) - 0.5f, small = Mathf.PerlinNoise(x * 0.73f - q, y * 0.73f + z * 0.73f + 17) - 0.5f, turn = (Mathf.PerlinNoise(a + 31 - q, b2 - c + 60) - 0.5f) * 44 + (Mathf.PerlinNoise(x * 0.73f + 90, z * 0.73f - y * 0.73f + 160 + q) - 0.5f) * 16;
            Vector3 up = (Vector3)(p / p.magnitude); w = Quaternion.AngleAxis(turn, up) * w * Mathf.Max(0.1f, 1 + big * 0.8f + small * 0.3f) + up * (small * s * 0.12f);
            return w + new Vector3(Mathf.PerlinNoise(x + t, y) - 0.5f, Mathf.PerlinNoise(y + 40, z + t) - 0.5f, Mathf.PerlinNoise(z + 80, x - t) - 0.5f) * 2 * g;
        }
    }
}
