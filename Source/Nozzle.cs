using System; using System.Collections.Generic; using System.Linq; using UnityEngine;
namespace Billow
{
    // How wide the mouth of a nozzle is, measured on the part's own model: the last ring of its mesh that closes around the line of thrust. Works for any engine mod, model variant and scale
    static class Nozzle
    {
        public struct Mouth { public float r, end; }   // radius, and how far below the point of thrust the rim lies (m); r 0 = not found, then the size comes from the thrust
        static readonly Dictionary<string, Mouth[]> known = new Dictionary<string, Mouth[]>();
        public static Mouth[] Of(Part part, List<Transform> tt, float most)
        {
            if (part == null) return new Mouth[tt.Count]; Vector3 sc = tt[0] != null ? tt[0].lossyScale : Vector3.one; string key = (part.partInfo != null ? part.partInfo.name : part.name) + "|" + (part.variants != null && part.variants.SelectedVariant != null ? part.variants.SelectedVariant.Name : "") + "|" + sc.x.ToString("0.00") + "|" + tt.Count; Mouth[] m;
            if (known.TryGetValue(key, out m)) return m[0].r > 0 ? m : Again(key, m, part, tt); try { m = Measure(part, tt, 0.25f * Mathf.Sqrt(most * 1000 / tt.Count / 1.6e6f)); } catch (Exception e) { Debug.LogWarning("[Billow] nozzle of " + key + " not measured: " + e.Message); m = new Mouth[tt.Count]; } return known[key] = m;
        }
        // no rim on the model: the flame that Waterfall builds for this engine, whichever mod wrote its config, starts as wide as the nozzle. It only exists some time after the part has loaded, so it is asked for a few times
        static readonly Dictionary<string, Vector2> tries = new Dictionary<string, Vector2>();
        static Mouth[] Again(string key, Mouth[] old, Part part, List<Transform> tt)
        {
            Vector2 t; if (!tries.TryGetValue(key, out t)) t = new Vector2(0, -9); if (t.x >= 8 || Time.time - t.y < 1) return old; tries[key] = new Vector2(t.x + 1, Time.time);
            try { var f = Flame(part, tt); if (f[0].r > 0) return known[key] = f; } catch (Exception e) { Debug.LogWarning("[Billow] flame of " + key + " not measured: " + e.Message); tries[key] = new Vector2(8, 0); } return old;
        }
        internal static Mouth[] Flame(Part part, List<Transform> tt)
        {
            var res = new Mouth[tt.Count]; var wide = new List<Vector2>[tt.Count]; for (int i = 0; i < tt.Count; i++) wide[i] = new List<Vector2>();
            foreach (var r in part.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.sharedMaterial == null || r.sharedMaterial.shader == null || !r.sharedMaterial.shader.name.Contains("Waterfall")) continue; var f = r.GetComponent<MeshFilter>(); var m = f != null ? f.sharedMesh : null; if (m == null || !m.isReadable) continue; var v = m.vertices; if (v.Length < 3) continue; for (int i = 0; i < v.Length; i++) v[i] = r.transform.TransformPoint(v[i]);
                int own = -1; float best = 1e9f; for (int i = 0; i < tt.Count; i++) if (tt[i] != null) { float s = float.MaxValue; Vector3 c = Vector3.zero; int n = 0; Start(v, tt[i], ref s, ref c, ref n); float off = Vector3.ProjectOnPlane(c - tt[i].position, tt[i].forward).magnitude; if (off < best) { best = off; own = i; } }
                if (own < 0) continue; { float s = float.MaxValue; Vector3 c = Vector3.zero; int n = 0; float q = Start(v, tt[own], ref s, ref c, ref n); if (q > 0.02f && best < q) wide[own].Add(new Vector2(q, s)); }
            }
            for (int i = 0; i < tt.Count; i++) if (wide[i].Count > 0) { wide[i].Sort((a, c) => a.x.CompareTo(c.x)); var q = wide[i][(wide[i].Count - 1) / 2]; res[i] = new Mouth { r = q.x, end = q.y }; } return res;   // the middle one of its layers: some are cores, some halos
        }
        static float Start(Vector3[] v, Transform t, ref float s0, ref Vector3 mid, ref int n)
        {
            Vector3 d = t.forward, o = t.position; float s1 = float.MinValue; foreach (var p in v) { float s = Vector3.Dot(p - o, d); s0 = Mathf.Min(s0, s); s1 = Mathf.Max(s1, s); } float lim = s0 + 0.03f * (s1 - s0) + 0.001f, q = 0; foreach (var p in v) if (Vector3.Dot(p - o, d) < lim) { mid += p; n++; } mid /= Mathf.Max(n, 1);
            foreach (var p in v) if (Vector3.Dot(p - o, d) < lim) q = Mathf.Max(q, Vector3.ProjectOnPlane(p - mid, d).magnitude); return q;
        }
        static bool Skip(Transform t, Transform root, HashSet<string> covers)   // covers that drop off, flames and lights are not the nozzle
        {
            for (; t != null && t != root; t = t.parent) { if (!t.gameObject.activeSelf || covers.Contains(t.name)) return true; string n = t.name.ToLowerInvariant(); if (n.Contains("waterfall") || n.Contains("plume") || n.Contains("flame") || n.Contains("shroud") || n.Contains("fairing") || n.StartsWith("fx")) return true; } return false;
        }
        static Mouth[] Measure(Part part, List<Transform> tt, float least)
        {
            var covers = new HashSet<string>(part.Modules.OfType<ModuleJettison>().SelectMany(j => (j.jettisonName ?? "").Split(',')).Select(s => s.Trim()).Where(s => s.Length > 0)); var pts = new List<Vector3>(); Transform root = part.transform, model = root.Find("model") ?? root;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true)) { var r = f.GetComponent<MeshRenderer>(); if (r != null && r.enabled) Add(f.sharedMesh, f.transform, r, root, covers, pts); }
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.enabled) Add(r.sharedMesh, r.transform, r, root, covers, pts);
            var res = new Mouth[tt.Count]; for (int i = 0; i < tt.Count; i++) if (tt[i] != null)
            {
                Vector3 o = tt[i].position, d = tt[i].forward; float lim = 6; for (int j = 0; j < tt.Count; j++) if (j != i && tt[j] != null) { float a = Vector3.ProjectOnPlane(tt[j].position - o, d).magnitude; if (a > 0.04f) lim = Mathf.Min(lim, a * 0.55f); } res[i] = Ring(pts, o, d, lim, least);
            }
            return res;
        }
        static void Add(Mesh m, Transform t, Renderer r, Transform root, HashSet<string> covers, List<Vector3> pts)
        {
            if (m == null || !m.isReadable || m.vertexCount > 60000 || Skip(t, root, covers)) return; var s = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : ""; if (s.Contains("Waterfall") || s.Contains("Particle") || s.Contains("Additive") || s.Contains("Unlit")) return;
            foreach (var v in m.vertices) pts.Add(t.TransformPoint(v));
        }
        static Mouth Ring(List<Vector3> pts, Vector3 o, Vector3 d, float lim, float least)
        {
            Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(d, a); const float step = 0.04f; const int bins = 150, low = 50; const int around = 12; var near = new float[bins, around]; var full = new bool[bins, around];
            foreach (var p in pts) { Vector3 v = p - o; float s = Vector3.Dot(v, d), x = Vector3.Dot(v, a), y = Vector3.Dot(v, b), q = Mathf.Sqrt(x * x + y * y); int k = Mathf.FloorToInt(s / step) + low; if (k < 0 || k >= bins || q > lim || q < 0.02f) continue; int w = (int)((Mathf.Atan2(y, x) / (2 * Mathf.PI) + 1) * around) % around; if (!full[k, w] || q < near[k, w]) { full[k, w] = true; near[k, w] = q; } }
            for (int k = bins - 1; k >= 25; k--)   // from below: the first ring that closes and is round
            {
                var q = new List<float>(); for (int w = 0; w < around; w++) { float best = 1e9f; for (int j = Mathf.Max(k - 1, 0); j <= k; j++) if (full[j, w]) best = Mathf.Min(best, near[j, w]); if (best < 1e8f) q.Add(best); }
                if (q.Count < around * 2 / 3) continue; q.Sort(); float mid = q[q.Count / 2]; if (mid < least /* a pipe or a pin on the axis */ || q[q.Count * 5 / 6] > mid * 1.2f || q[q.Count / 6] < mid * 0.8f) continue; return new Mouth { r = mid, end = (k - low + 0.5f) * step };
            }
            return default(Mouth);
        }
    }
}
