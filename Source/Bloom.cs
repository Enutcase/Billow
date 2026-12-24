using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Near space: with almost no air to hold it, exhaust balloons into a bell many kilometres wide and freezes into ice, which shines where the sun still reaches it while the ground below is dark ("space jellyfish").
    // Each piece of the bell is a slice of gas that flies sideways until it has swept up its own weight of air, then grows like a blast along a line: radius = (energy per metre / air density)^(1/4) x time^(1/2)
    public partial class Core
    {
        internal static bool bloom = true; public static string bloomNote = ""; internal static float bloomIce = 900, bloomFrom = 0.003f, bloomFull = 0.0003f, bloomWide = 3, bloomBell = 6, bloomDay = 2, bloomNight = 60;
        class Spent { public float luck = UnityEngine.Random.value * 100; public Part part; public Vector3 dir, side; public float mdot, ve, since; public Fuel fuel; public bool puffed; public uint id; }
        readonly Dictionary<uint, Spent> spent = new Dictionary<uint, Spent>(); readonly List<uint> over = new List<uint>();
        // 0 in air that holds a plume together, 1 near space
        static float Freed(double pa) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Mathf.Log10(bloomFrom), Mathf.Log10(bloomFull), Mathf.Log10((float)Math.Max(pa / 101325, 1e-9))));
        static float Since(Trail t) { if (t.n.Count == 0 && t.born < 0) t.born = Time.time; return t.born; }   // an engine that lights up there fades in: cut off square, the far end of its bell was a ball
        void Bloom(float dt)
        {
            bloomNote = ""; if (!bloom || dt <= 0) return; double pa;
            foreach (var g in groups)
            {
                double alt = (g[0].pos - (Vector3)origin).magnitude - body.Radius; pa = alt > body.atmosphereDepth ? 0 : body.GetPressure(alt) * 1000; float how = Freed(pa); if (how < 0.01f || Options.noTrail.Contains(g[0].fuel.name)) continue;
                float th = 0, mdot = 0, water = 0; Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var x in g) { th += x.thrust; mdot += x.mdot; p += x.pos * x.thrust; d += x.dir * x.thrust; water += x.mdot * (x.fuel.water + (x.fuel.name == "solid" ? 0.3f : 0)); } p /= th; d.Normalize(); if (mdot < 0.2f) continue; float ve = th / mdot; water /= mdot;
                var ids = new List<uint>(); foreach (var x in g) { ids.Add(x.id); Spent s; if (!spent.TryGetValue(x.id, out s)) spent[x.id] = s = new Spent { id = x.id, part = x.part }; s.dir = x.dir; s.mdot = x.mdot; s.ve = ve; s.fuel = x.fuel; s.since = 0; s.puffed = false; }
                Vector3 vel = Speed(g[0].part); float u = Mathf.Max(vel.magnitude, 60); var t = Find("gas", ids); t.ids.UnionWith(ids);
                float line = mdot / u;
                var q = Gas(p + d * g[0].Out, vel + d * ve * 0.8f, line, ve * 0.6f, alt, Mathf.Pow(0.2f / Mathf.Max(line, 0.2f), 0.85f) /* bigger engines: more ice, but not a solid wall */ * water * how * Mathf.SmoothStep(0.02f, 1, (Time.time - Since(t)) / 1.8f));
                {   // no engine burns perfectly evenly, and no two launches look the same
                    float beat = Time.time * 0.55f + t.seed * 91; q.wet *= 0.62f + 0.55f * Mathf.PerlinNoise(beat, t.seed * 7) + 0.25f * Mathf.PerlinNoise(beat * 4.3f, 3.1f); var rb = g[0].part.rb; if (rb != null) t.turned += Vector3.Dot(rb.angularVelocity, d) * dt; q.roll = t.turned; q.seed = t.seed; }
                q.away = u + 0.8f * ve * q.load / (q.load + 0.5f); q.focus = Mathf.Clamp(bloomBell * q.gas * q.gas / (4 * q.away), 6, 1500 * Mathf.Sqrt(Mathf.Clamp(line / 0.2f, 0.05f, 4))); if (t.n.Count > 0 && t.n[t.n.Count - 1].focus > 0) q.focus = Mathf.Lerp(t.head.focus, q.focus, 1 - Mathf.Exp(-dt / 5f)); q.r0 = 2 * q.focus; { float fly = q.load / (q.load + 0.5f); q.jet = LocalDir((Vector3d)(d * (0.8f * ve * fly) - vel)).normalized; }   /* the front of the bell faces the way the craft moves against the gas, not where its nose points: an engine that burns while it tumbles throws its jet from side to side through a bell that stays on course */ fed.Add(t); t.Put(q, true, Mathf.Clamp(Mathf.Max(u * 0.03f, q.focus * 0.7f), 8, 900) /* few slices: over 44 in one line of sight the picture gets ten times slower */); bloomNote = "bloom " + how.ToString("0.00") + " gas " + q.gas.ToString("0") + " load " + q.load.ToString("0.00") + " s, " + t.n.Count + " pieces";
            }
            // cut-off: what is left in the chamber and the lines comes out unburnt as one puff; then the tanks are vented through a hole in the side, and a stage that spins draws a spiral with it
            over.Clear(); foreach (var e in spent)
            {
                var s = e.Value; s.since += dt; if (s.since <= dt * 1.5f) continue; if (s.part == null || s.part.vessel == null || s.part.vessel.packed || s.since > 32) { over.Add(e.Key); continue; }
                Vector3 at = s.part.transform.position; double alt = (at - (Vector3)origin).magnitude - body.Radius; pa = alt > body.atmosphereDepth ? 0 : body.GetPressure(alt) * 1000; float how = Freed(pa); if (how < 0.05f) { over.Add(e.Key); continue; } Vector3 vel = Speed(s.part), axis = s.part.vessel.transform.up;
                if (!s.puffed) { s.puffed = true; foreach (var o in spent.Values) if (o != s && !o.puffed && o.part != null && o.part.vessel == s.part.vessel && o.since > 0 && Mathf.Abs(o.since - s.since) < 0.3f) { s.mdot += o.mdot; o.mdot = 0; o.puffed = true; }   /* engines that stop together make one cloud and share one vent */ Puffed(s, at, vel, alt, how); s.side = s.part.vessel.transform.InverseTransformDirection((Quaternion.AngleAxis(s.luck * 47, axis) * Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right).normalized + axis * (Mathf.PerlinNoise(s.luck, 1.7f) - 0.5f)).normalized); }
                if (s.fuel.name == "solid" || s.since < 1.5f || s.mdot < 5 || s.part == null) continue; float open = Mathf.SmoothStep(0, 1, (s.since - 1.5f) / 1.5f) * Mathf.SmoothStep(1, 0, (s.since - 22) / 9); { float gulp = Mathf.PerlinNoise(s.since * 0.9f, s.luck) * 1.3f + Mathf.PerlinNoise(s.since * 3.7f, s.luck + 9) * 0.6f; open *= Mathf.SmoothStep(0, 1, (gulp - 0.55f) / 0.7f) * 1.5f; }   /* a tank empties in gulps */ if (open < 0.02f) continue;
                Vector3 way = s.part.vessel.transform.TransformDirection(s.side); var id = new[] { s.id }; var t = Find("vent", id); t.ids.UnionWith(id); var q = Gas(at + way * 1.5f, vel + way * 260, Mathf.Clamp(s.mdot * 0.02f, 0.3f, 8) / 260, 70, alt, how * open * 0.4f); q.r0 = 0.4f; q.wetLife = 30; fed.Add(t); t.Put(q, true, 12, 0.12f);
            }
            foreach (uint k in over) spent.Remove(k);
        }
        // In the dark the eye (and a film camera) opens up: the same cloud that is hardly seen by day glares against a night sky. 1 while the camera itself stands in the sun
        float Night(Vector3d eye) { double far = eye.magnitude; float up = Mathf.Asin(Mathf.Clamp(Vector3.Dot((Vector3)(eye / far), SunLocal), -1, 1)) * Mathf.Rad2Deg, dip = Mathf.Acos(Mathf.Clamp01((float)(body.Radius / Math.Max(far, body.Radius)))) * Mathf.Rad2Deg; return Mathf.Lerp(bloomDay, bloomNight, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, -6, up + dip * Mathf.SmoothStep(0, 1, (float)((far - body.Radius) / body.atmosphereDepth))))); }
        // Gas near space is only seen from outside. At the craft one stands in the middle of it: no edge, no contrast, and a camera set for a sunlit hull. The camera on the second stage of CRS-35 sees black sky and a small glow at the nozzle while the booster, kilometres away, sees the whole bell (user, 2026-12-24). 0 = inside or near, 1 = well clear of it. What is not seen is not drawn, so it costs nothing
        static float Clear(Trail t, Vector3d eye)
        {
            float near = 1e9f, room = 1e9f; int c = t.n.Count, skip = Mathf.Max(1, c / 24);
            for (int i = 0; i <= c; i += skip) { var q = i < c ? t.n[i] : t.live ? t.head : t.n[c - 1]; float way = (float)(q.pos - eye).magnitude; near = Mathf.Min(near, way); room = Mathf.Min(room, way / Mathf.Max(Trail.Radius(ref q), 1)); }
            { var q = t.live ? t.head : t.n[c - 1]; near = Mathf.Min(near, (float)(q.pos - eye).magnitude); }
            return Mathf.SmoothStep(0, 1, (near - 4000) / 7000) * Mathf.SmoothStep(0, 1, (room - 1) / 0.9f);   /* bell, puff and vent alike: up close a vent was a solid white beam out of the engine (user, 2026-12-24) */
        }
        // one slice: mass per metre of path (kg/m), speed at which it flies apart
        Node Gas(Vector3 at, Vector3 vel, float line, float apart, double alt, float ice)
        {
            float rho = Mathf.Max(Rho(alt), 1e-9f), gas = bloomWide * Mathf.Pow(0.5f * line * apart * apart / rho, 0.25f), load = line / (rho * Mathf.PI * gas * gas);
            return new Node { pos = Local(at), vel = LocalDir((Vector3d)vel), gas = gas, apart = apart, load = Mathf.Clamp(load, 0.004f, 1e5f), r0 = 1, wet = line * bloomIce * ice * Options.density, wetLife = 55, sootLife = 1, cool = 1, show = 1, ash = Color.white, dye = new Color(0.74f, 0.90f, 1), laid = true, weight = (float)(body.GeeASL * 9.80665) };
        }
        void Puffed(Spent s, Vector3 at, Vector3 vel, double alt, float how)
        {
            var t = new Trail { kind = "vapour" }; float kg = Mathf.Clamp(s.mdot * 0.8f, 1, 900); Vector3 d = s.dir.normalized; float len = 60;   // a short fat cloud: two slices that fly apart
            for (int i = 0; i < 4; i++) { float k = i / 3f; var q = Gas(at + d * (4 + len * k * 0.2f), vel + d * Mathf.Lerp(330, 560, k), kg / len, 330, alt, how); q.wet *= 0.006f * Mathf.Sin((k * 0.7f + 0.15f) * Mathf.PI); q.r0 = 2; q.wetLife = 40; q.link = i < 3; q.from = q.pos; q.odo = i * 20; t.n.Add(q); } trails.Add(t);
        }
    }
}
