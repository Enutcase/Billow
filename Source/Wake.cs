using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // What flies through smoke pushes it aside and drags some along: every craft and loose piece of one near the smoke, whoever made its parts. In the live cloud each is a moving solid (Movers in the shader); trails are pushed piece by piece
    public partial class Core
    {
        class Hull { public Vessel v; public int parts; public float low, high, r, checkedAt; public readonly HashSet<uint> ids = new HashSet<uint>(); public Vector3d mid; public Vector3 half, vel; public float speed; }
        readonly Dictionary<Vessel, Hull> hulls = new Dictionary<Vessel, Hull>(); readonly List<Hull> moving = new List<Hull>(); bool wakeFault; internal int stirred; internal static bool wakes = true; static readonly Vector4[] mo0 = new Vector4[8], mo1 = new Vector4[8], mo2 = new Vector4[8]; const int MostMovers = 8;
        void Wakes(float dt)
        {
            moving.Clear(); if (!wakes || wakeFault || trails.Count == 0 && box == null) return;
            try { Hulls(); if (moving.Count > 0) Stir(dt); } catch (Exception e) { wakeFault = true; moving.Clear(); Debug.LogWarning("[Billow] smoke pushed by craft switched off: " + e); }
        }
        void Hulls()
        {
            if (hulls.Count > 60) hulls.Clear();
            foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.packed || v.rootPart == null || v.vesselType == VesselType.Flag) continue; Vector3 w = Speed(v.rootPart); float s = w.magnitude; if (s < 3) continue;
                Hull h; if (!hulls.TryGetValue(v, out h)) hulls[v] = h = new Hull { v = v, parts = -1 }; var t = v.transform;
                if (h.parts != v.parts.Count && Time.time - h.checkedAt > 0.15f || h.parts < 0)
                {
                    h.parts = v.parts.Count; h.checkedAt = Time.time; h.ids.Clear(); float lo = 1e9f, hi = -1e9f, wide = 0, n = 0;
                    foreach (var p in v.parts) { if (p == null) continue; h.ids.Add(p.flightID); Vector3 q = t.InverseTransformPoint(p.transform.position); float size = Mathf.Clamp(Mathf.Max(p.prefabSize.x, Mathf.Max(p.prefabSize.y, p.prefabSize.z)) * 0.5f, 0.2f, 20), thin = Mathf.Clamp(Mathf.Min(p.prefabSize.x, p.prefabSize.z) * 0.5f, 0.15f, 10), kg = Mathf.Max(p.mass + p.resourceMass, 0.01f); lo = Mathf.Min(lo, q.y - size); hi = Mathf.Max(hi, q.y + size); wide += kg * (new Vector2(q.x, q.z).magnitude + thin); n += kg; }
                    h.r = Mathf.Clamp(wide / Mathf.Max(n, 0.01f), 0.4f, 9); h.low = lo + Mathf.Min(h.r, (hi - lo) * 0.5f); h.high = hi - Mathf.Min(h.r, (hi - lo) * 0.5f);
                }
                h.mid = Local(t.TransformPoint(new Vector3(0, (h.low + h.high) * 0.5f, 0))); h.half = LocalDir((Vector3d)t.up) * ((h.high - h.low) * 0.5f); h.vel = LocalDir((Vector3d)w); h.speed = s; moving.Add(h);
            }
            if (moving.Count > MostMovers) { moving.Sort((a, b) => (b.r * b.r * b.speed).CompareTo(a.r * a.r * a.speed)); moving.RemoveRange(MostMovers, moving.Count - MostMovers); }
        }
        void Stir(float dt)
        {
            foreach (var h in moving)
            {
                Vector3 way = h.vel / h.speed, back = -h.vel * dt; float reach = 2.5f * h.r + 1, len = h.half.magnitude + h.speed * dt, turn = 1 - Mathf.Exp(-dt * h.speed / (2 * h.r));
                foreach (var t in trails)
                {
                    int c = t.n.Count; if (c == 0 || t.ids.Overlaps(h.ids)) continue;
                    for (int i = 0; i < c; i++)
                    {
                        var q = t.n[i]; if (q.age < 0.4f || q.drag > 1000) continue; Vector3 v = (Vector3)(q.pos - h.mid); float m = v.sqrMagnitude, far = len + reach; if (m > far * far) { if (m > far * far * 16 && i + 4 < c && (t.n[i + 4].pos - q.pos).sqrMagnitude < m * 0.25f) i += 3; continue; }
                        Vector3 on = h.half * Mathf.Clamp(Vector3.Dot(v, h.half) / Mathf.Max(h.half.sqrMagnitude, 0.01f), -1, 1); Vector3 d = v - on; d -= back * Mathf.Clamp01(Vector3.Dot(d, back) / Mathf.Max(back.sqrMagnitude, 1e-6f)); float a = d.magnitude; if (a > reach) continue;
                        float size = Trail.Radius(ref q), k = 1 - a / reach, share = Mathf.Min(1, 2.2f * h.r / Mathf.Max(size, 0.1f)); k *= k * share * share * turn; Vector3 side = Vector3.ProjectOnPlane(d, way); side /= Mathf.Max(side.magnitude, 0.3f);   // a small part does not move a big cloud as a whole
                        Vector3 want = (way * 0.45f + side * 0.35f) * Mathf.Min(h.speed, 120); q.vel += (want - q.vel) * Mathf.Clamp01(k); t.n[i] = q; stirred++;
                    }
                }
            }
        }
        internal static void SetMovers(ComputeShader c, int n) { c.SetVectorArray("_Mov0", mo0); c.SetVectorArray("_Mov1", mo1); c.SetVectorArray("_Mov2", mo2); c.SetVector("_Movers", new Vector4(n, 0, 0, 0)); }
        // the same for the live cloud: centre and radius | half its length, on or off | speed
        internal int Movers(Box b, float dt)
        {
            int n = 0; Vector3 s = b.Size; foreach (var h in moving)
            {
                Vector3 c = b.In(h.mid), a = b.Turn(h.half), v = b.Turn(h.vel); float far = a.magnitude + h.r + h.speed * dt; if (c.x < -far || c.y < -far || c.z < -far || c.x > s.x + far || c.y > s.y + far || c.z > s.z + far) continue;
                mo0[n] = new Vector4(c.x, c.y, c.z, Mathf.Max(h.r, b.cell * 0.8f)); mo1[n] = new Vector4(a.x, a.y, a.z, Mathf.Min(1, h.r / (b.cell * 0.8f))); v = Vector3.ClampMagnitude(v, 100); mo2[n] = new Vector4(v.x, v.y, v.z, h.speed * dt); n++;
            }
            for (int i = n; i < MostMovers; i++) mo0[i] = mo1[i] = mo2[i] = Vector4.zero; return n;
        }
    }
}
