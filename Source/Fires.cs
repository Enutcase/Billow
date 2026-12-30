using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Spilled fuel that burns on after a crash, inside the live cloud of the blast: a layer on the ground feeds heat, soot and gas into the fluid (Jets in Billow.hlsl), so the flames roll, pulse and tear as the fluid does.
    // User, 2026-12-30: "burning fuel looks a lot more violent, can we get some fluid sim of a pool and a stretched out fuel of violent burning for a max of 20 seconds". Single flames as trails were tried and turned down (old/).
    // Straight down it lies as a round pool, flat and fast it is a streak along the way the craft went. Looks only: nothing is heated or damaged
    public partial class Core
    {
        const float PoolMost = 20; class Pool { public Vector3d at; public Vector3 way, vel; public float kg, along, wide, last, age, wait, seed; public readonly Lamp[] lamps = new Lamp[3]; public float Now { get { float x = age / last; return x >= 1 || age <= 0 ? 0 : Mathf.SmoothStep(0, 1, age / 0.6f) * (1 - Mathf.SmoothStep(0, 1, (x - 0.6f) / 0.4f)); } } }
        readonly List<Pool> pools = new List<Pool>(); internal int poolsMade; public static string fireNote = "";
        void Spill(Vector3 at, Vector3 up, Vector3 vel, float kg)
        {
            if (Tune.poolMany.v <= 0.01f) return; Vector3d l = Local(at); Pool p = null; foreach (var o in pools) if (o.age < 5 && (o.at - l).magnitude < 25 + 1.3f * o.along) { p = o; break; }   // the tanks of one crash feed one fire
            if (p == null) { if (pools.Count >= 4) return; p = new Pool { at = l, seed = Rnd(0, 40) }; pools.Add(p); poolsMade++; } else p.at = p.at + (l - p.at) * (kg / (p.kg + kg) * 0.6);
            p.kg += kg; Vector3 lv = LocalDir((Vector3d)vel), lu = LocalDir((Vector3d)up); if (lv.magnitude > p.vel.magnitude) p.vel = lv;   // the direction is that of the fastest part: later tanks go off when the wreck has almost stopped
            float into = Mathf.Max(-Vector3.Dot(p.vel, lu), 0); Vector3 flat = Vector3.ProjectOnPlane(p.vel, lu); float fast = flat.magnitude; p.way = fast > 1 ? flat / fast : Vector3.ProjectOnPlane(Mathf.Abs(lu.x) < 0.8f ? Vector3.right : Vector3.up, lu).normalized;
            float longer = Mathf.Clamp(1 + 1.7f * fast / (into + 8) * Mathf.SmoothStep(0, 1, (fast - 10) / 60), 1, 5.5f), whole = Mathf.Clamp(1.05f * Mathf.Pow(p.kg, 1f / 3) * Mathf.Sqrt(Tune.poolMany.v), 1.5f, 30); p.along = whole * Mathf.Sqrt(longer); p.wide = whole / Mathf.Sqrt(longer);
            p.last = Mathf.Min((7 + 0.65f * Mathf.Pow(p.kg, 1f / 3)) * Tune.poolLast.v, PoolMost); fireNote = "along " + fast.ToString("0") + " into " + into.ToString("0") + " m/s, " + p.kg.ToString("0") + " kg, " + (2 * p.along).ToString("0") + " x " + (2 * p.wide).ToString("0") + " m, " + p.last.ToString("0") + " s";
        }
        internal float Blaze { get { float m = 0; foreach (var p in pools) m = Mathf.Max(m, Mathf.SmoothStep(0, 1, (p.age - 1.5f) / 2.5f)); return m; } }   // once the fireball has gone up, flames of the pool cool faster than it did: they are thinner and burn out higher up
        void Fires(float dt)
        {
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                var p = pools[i]; p.age += dt; float s = p.Now; if (p.age >= p.last || !body.atmosphere) { foreach (var x in p.lamps) if (x != null) lamps.Remove(x); pools.RemoveAt(i); continue; }
                int n = p.along > 2.2f * p.wide ? 3 : 1; for (int j = 0; j < n; j++)   // its light on the ground and on the smoke
                {
                    if (p.lamps[j] == null) p.lamps[j] = new Lamp(); var q = p.lamps[j]; Vector3 up = (Vector3)(p.at / p.at.magnitude); q.at = p.at + (Vector3d)(p.way * (n == 1 ? 0 : (j - 1) * 0.62f * p.along) + up * (p.wide * 0.8f + 2)); q.r = p.wide * 2.2f + 5; q.last = 1; q.age = 0; q.drag = 1; q.fire = true; q.power = 0.9f * s; if (!lamps.Contains(q) && lamps.Count < 11) lamps.Add(q);
                }
            }
        }
        internal bool Feeds(Box b) { if (b == null || b.dead) return false; foreach (var p in pools) if (p.Now > 0.01f && b.Inside(p.at)) return true; return false; }
        static readonly Vector4[] poolA = new Vector4[4], poolB = new Vector4[4], poolC = new Vector4[4];
        internal void SetPools(ComputeShader cs, Box b)
        {
            int n = 0; if (!b.leaving && !b.vac) foreach (var p in pools)
            {
                float s = p.Now; if (n >= 4 || s <= 0.01f || !b.Inside(p.at, b.cell * 4)) continue; Vector3 at = b.In(p.at), w = b.Turn(p.way); w.y = 0; w.Normalize(); float wide = Mathf.Max(p.wide, 1.7f * b.cell), along = Mathf.Max(p.along, wide);
                poolA[n] = new Vector4(at.x, at.y, at.z, along); poolB[n] = new Vector4(w.x, w.z, wide, s); poolC[n] = new Vector4(p.seed, Mathf.InverseLerp(1.3f, 3, along / wide), p.age, 0); n++;
            }
            cs.SetVectorArray("_PoolA", poolA); cs.SetVectorArray("_PoolB", poolB); cs.SetVectorArray("_PoolC", poolC); cs.SetVector("_PoolN", new Vector4(n, Tune.poolHard.v, 0, 0));
        }
    }
}
