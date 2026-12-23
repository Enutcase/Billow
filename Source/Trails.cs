using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // the cloud of a blast. The trails it threw out hang on it: they start inside its smoke, are left behind there and only fade with it
    class Heart { public Vector3 way; public float stop = 0.5f; public bool loose; public float born = Time.time; public Vector3 ride; public Color ash = new Color(0.46f, 0.455f, 0.45f); public Vector3d at; public Box box; public float r, left = 1; }
    struct Node { public float tie; public Vector3d pos, from; public Vector3 jet, blown, slip, carry; public float far, pace; public Vector3 vel, wind; public float age, r0, grow, soot, wet, sootLife, wetLife, glow, show, lin, cool, drag, lift, shine, dim, leave, bell, cond, gap, coil, odo, turn, fall, floor; public Vector3 split, run; public Color ash, dye; public bool link; }
    // A chain of smoke in the planet's own frame. Each node widens by the momentum the exhaust left in the air: radius = r0 + 0.35 (momentum per metre x time / air density)^(1/3)
    class Trail
    { public float born = -1;   // when it was first drawn: it fades in
       
        public readonly List<Node> n = new List<Node>(); public readonly HashSet<uint> ids = new HashSet<uint>(); public string kind; public Heart heart; public bool live; public Node head; public double odo; public float turn; public float lastSeen;
        public static float Radius(ref Node q) => Mathf.Min(q.r0 + Mathf.Min((q.lin > 0 ? q.lin : 32) * q.age, q.grow * Mathf.Pow(q.age, 1f / 3)) + (q.bell > 0.1f ? q.bell * (1 - Mathf.Exp(-q.age * 1100 / Mathf.Max(q.bell, 4))) : 0)+ Spread(ref q), 2500);
        // old smoke keeps mixing into the air around it, faster the thinner the air: a line turns into a band of cloud and then into haze
        static float Spread(ref Node q) { if (q.drag > 1000 || q.fall > 0) return 0; float s = q.cond > 0 ? 1.1f + 1.7f * Mathf.Min(q.cond, 1.8f) : q.far > 0 ? 0.30f : 0; return s * q.age * (1 - Mathf.Exp(-q.age / 14)); }
        public static float Ext(ref Node q, float r) { float s = q.soot * Mathf.Exp(-q.age / q.sootLife), w = q.wet * Mathf.Exp(-q.age / q.wetLife) * Wet(ref q), all = (s + w) * q.show * 1.9f / (Mathf.PI * r * r); if (q.cond > 0) all /= 1 + all * r / 5; return all * (q.far > 0 ? q.pace / (q.pace + (Flown(ref q, q.age + 0.02f) - Flown(ref q, q.age)) * 50) : 1); }   // smoke that still races away is stretched thin
        // a re-entry wake is only glowing mist at first; it cools and freezes into cloud a little later
        static float Wet(ref Node q) => q.cond > 0 ? Mathf.SmoothStep(0, 1, (q.age / (q.cond * (0.7f + 0.9f * Mathf.PerlinNoise(q.odo / 900, 11.3f))) - 0.15f) / 3.2f) : Mathf.Clamp01(q.age * 4);
        // how far the exhaust has shot out of the nozzle. A jet blown into passing air (Margason): 1.6 (width x speed ratio)^(2/3) (way of the craft)^(1/3), so fast at first, slower as it drags air along, then only smoke that drifts
        public static float Flown(ref Node q, float age) => q.far <= 0 ? 0 : Mathf.Min(Mathf.Min(2800 * age, q.far * Mathf.Pow(Mathf.Min(age, 6), 1f / 3)), q.jet.magnitude);
        public static Color Tint(ref Node q) { float s = q.soot * Mathf.Exp(-q.age / q.sootLife), w = q.wet * Mathf.Exp(-q.age / q.wetLife) * (q.cond > 0 ? Wet(ref q) : 1); return Color.Lerp(q.ash, q.dye.a > 0 ? q.dye : new Color(0.95f, 0.95f, 0.95f), w / Mathf.Max(s + w, 1e-6f)); }
        public void Put(Node h, bool on, float gap)
        {
            h.odo = (float)(n.Count > 0 ? odo + Math.Min((n[n.Count - 1].from - h.pos).magnitude, 5000) : odo); head = h; if (!on) { if (live && n.Count > 0) { var e = n[n.Count - 1]; e.link = false; n[n.Count - 1] = e; } live = false; return; }
            bool fresh = !live; live = true; lastSeen = Time.time; if (!fresh && n.Count > 0 && (n[n.Count - 1].from - h.pos).magnitude < gap) return;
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
                var q = n[i]; if (q.far > 0 && q.age < 6) q.pos += (Vector3d)q.jet * ((Flown(ref q, q.age + dt) - Flown(ref q, q.age)) / Math.Max(q.jet.magnitude, 0.01f)); q.age += dt; if ((i & 7) == turn) q.wind = q.cond > 0 ? Shear(q.pos, radius, time) : Wind(q.pos, radius, time); float slow = Mathf.Exp(-dt / (q.drag > 0 ? q.drag : 1.2f)); bool still = q.drag > 1000; Vector3d was = q.pos;
                if (heart != null && q.tie > 0.01f) { q.show = Mathf.Lerp(1, heart.left, q.tie); }
                q.pos += (Vector3d)(q.vel + (still ? Vector3.zero : q.wind * Mathf.Clamp01(q.age * 0.5f) + (Vector3)(q.pos / q.pos.magnitude) * (q.lift * Mathf.Clamp01(q.age) * Mathf.Exp(-q.age / 14)))) * dt; q.vel *= slow; if (Sea > 0) { double m0 = q.pos.magnitude; if (m0 < Sea + 0.5) { Vector3 u0 = (Vector3)(q.pos / m0); q.pos *= (Sea + 0.5) / m0; float dn = Vector3.Dot(q.vel, u0); if (dn < 0) q.vel -= u0 * dn; } } q.blown += (Vector3)(q.pos - was); if (q.fall > 0) { double m = q.pos.magnitude; Vector3 up = (Vector3)(q.pos / m); if (m - radius < q.floor) { q.pos *= (radius + q.floor) / m; q.vel = Vector3.zero; q.fall = 0; q.sootLife = Mathf.Min(q.sootLife, 0.5f); } else q.vel -= up * (q.fall * dt); } n[i] = q;   // no air: grains fly on, fall and lie still
            }
            // the detail travels with the smoke. Where the wind pulls two pieces far apart it may slip a little instead, or it would smear into streaks
            Vector3 slip = Vector3.zero, next = Vector3.zero; float ease = 1 - Mathf.Exp(-dt / 4); for (int i = n.Count - 1; i >= 0; i--) { var q = n[i]; if (i < n.Count - 1) { float len = (float)(q.pos - n[i + 1].pos).magnitude; slip *= Mathf.Exp(-len / (8 * Mathf.Max(Radius(ref q), 1))); Vector3 d = q.blown + slip - next; float most = 0.6f * len, m = d.magnitude; if (m > most) slip += d * (most / m - 1); } next = q.blown + slip; q.slip += (slip - q.slip) * ease; q.carry = q.blown + q.slip; n[i] = q; }   // eased: a piece that is dropped must not move the detail of all older ones at once
            // thin out: drop gone nodes at the old end, and nodes closer together than their own size
            int gone = 0; while (gone < n.Count) { var q = n[gone]; float r = Radius(ref q); if (q.age > 1 && Ext(ref q, r) * r < 0.004f && q.shine * Mathf.Exp(-q.age * q.dim) < 0.004f || q.age > 400) gone++; else break; } if (gone > 0) n.RemoveRange(0, gone);
            if (turn == 0) for (int i = n.Count - 2; i > 0; i--) { var q = n[i]; if (!n[i - 1].link || !q.link) continue; if ((n[i + 1].pos - n[i - 1].pos).magnitude < 1.1f * Radius(ref q)) Drop(i); }
            for (int i = n.Count - 2; i > 0; i--) if (n[i].leave > 0) { var q = n[i]; q.leave += dt / 1.5f; n[i] = q; if (q.leave >= 1) n.RemoveAt(i); }   // by now it lies exactly on the line between its neighbours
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
