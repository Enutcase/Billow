using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // The launch pad as smoke sees it. KSP's collision shape has the flame tunnels walled up, so this reads the visible model: every triangle is dropped onto
    // a 0.5 m grid of columns; surfaces facing up start solid matter, surfaces facing down end it. The grate over the flame trench is left out, so exhaust falls through.
    class PadMap
    {
        const int S = 280; const float C = 0.5f; public Vector3d at, E, U, N;
        static readonly string[] skip = { "grate", "decal", "pole", "flag", "pipe", "tower", "ladder", "roost" };
        public static PadMap Of(Core core, Collider hit, Vector3d at, Vector3d E, Vector3d U, Vector3d N)
        {
            var root = hit.transform; while (root.parent != null && root.name != "Facility") root = root.parent; if (root.name != "Facility") return null; var m = new PadMap { at = at, E = E, U = U, N = N }; Vector3 o = core.World(at), e = core.Dir(E), u = core.Dir(U), n = core.Dir(N); float hand = Vector3.Dot(Vector3.Cross(e, u), n) < 0 ? -1 : 1; int used = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<Renderer>(); var mesh = f.sharedMesh; if (r == null || !r.enabled || mesh == null || !mesh.isReadable || mesh.vertexCount > 20000) continue; string nm = f.name.ToLowerInvariant(); bool no = false; foreach (string s in skip) no |= nm.Contains(s); if (no) continue;
                var v = mesh.vertices; var t = f.transform; var p = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) { Vector3 w = t.TransformPoint(v[i]) - o; p[i] = new Vector3(Vector3.Dot(w, e), Vector3.Dot(w, u), Vector3.Dot(w, n)); }
                float flip = t.localToWorldMatrix.determinant < 0 ? -1 : 1; var x = mesh.triangles; used++; for (int i = 0; i + 2 < x.Length; i += 3) m.Drop(p[x[i]], p[x[i + 1]], p[x[i + 2]], flip * hand);
            }
            if (used == 0) return null; Debug.Log("[Billow] launch pad read from " + used + " models"); m.Order(); return m;
        }
        struct Ev { public float y; public bool up; } readonly List<Ev>[] ev = new List<Ev>[S * S];
        void Drop(Vector3 a, Vector3 b, Vector3 c, float sign)
        {
            float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z); if (Mathf.Abs(area) < 1e-5f) return; bool up = Vector3.Cross(b - a, c - a).y * sign > 0; float h = S * C * 0.5f;
            int x0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) + h) / C - 0.5f)), x1 = Mathf.Min(S - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + h) / C - 0.5f)), z0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) + h) / C - 0.5f)), z1 = Mathf.Min(S - 1, Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + h) / C - 0.5f));
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float px = (x + 0.5f) * C - h, pz = (z + 0.5f) * C - h, w1 = ((px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z)) / area, w2 = ((b.x - a.x) * (pz - a.z) - (px - a.x) * (b.z - a.z)) / area; if (w1 < 0 || w2 < 0 || w1 + w2 > 1) continue; int i = z * S + x; if (ev[i] == null) ev[i] = new List<Ev>(); ev[i].Add(new Ev { y = a.y + w1 * (b.y - a.y) + w2 * (c.y - a.y), up = up }); }
        }
        void Order() { foreach (var l in ev) l?.Sort((a, b) => b.y.CompareTo(a.y)); }
        int At(Vector3d local) { Vector3d d = local - at; int x = (int)Math.Floor(Vector3d.Dot(d, E) / C + S * 0.5), z = (int)Math.Floor(Vector3d.Dot(d, N) / C + S * 0.5); return x < 0 || z < 0 || x >= S || z >= S ? -1 : z * S + x; }
        // fills solid[] for one column of cells; false where the model has nothing to say
        public bool Column(Vector3d foot, float cell, int ny, bool[] solid)
        {
            int i = At(foot); if (i < 0 || ev[i] == null || ev[i].Count == 0) return false; var l = ev[i]; float y0 = (float)Vector3d.Dot(foot - at, U); int k = 0; bool inside = false;
            for (int y = ny - 1; y >= 0; y--) { float h = y0 + (y + 0.5f) * cell; while (k < l.Count && l[k].y > h) { inside = l[k].up; k++; } solid[y] = inside; } return true;
        }
        // Where the flame tunnels open to the outside: spread out from the trench under the grate, through everything roofed over, until there is sky above
        public struct Mouth { public Vector3d at, dir; public float wide; } List<Mouth> mouths;
        public List<Mouth> Mouths()
        {
            if (mouths != null) return mouths; mouths = new List<Mouth>(); const int R = 24, L = 10, D = 2 * R + 1; const float H = 0.6f; var open = new bool[D * D * L]; var roof = new bool[D * D * L]; var seen = new bool[D * D * L]; var col = new bool[L]; var one = new bool[1]; var todo = new Queue<int>();
            for (int z = 0; z < D; z++) for (int x = 0; x < D; x++) { Vector3d f = at + E * (x - R) + N * (z - R); if (!Column(f - U * (L * H + 0.3), H, L, col)) continue; Column(f - U * 0.25, 0.1f, 1, one); bool r = one[0]; for (int y = L - 1; y >= 0; y--) { int i = (z * D + x) * L + y; open[i] = !col[y]; roof[i] = r; r |= col[y]; if (open[i] && !roof[i] && (x - R) * (x - R) + (z - R) * (z - R) < 10) { seen[i] = true; todo.Enqueue(i); } } }
            var hit = new List<Vector3>(); var way = new List<Vector3>(); int[] dx = { 1, -1, 0, 0, 0, 0 }, dz = { 0, 0, 1, -1, 0, 0 }, dy = { 0, 0, 0, 0, 1, -1 };
            while (todo.Count > 0) { int i = todo.Dequeue(), y = i % L, x = i / L % D, z = i / L / D; for (int k = 0; k < 6; k++) { int a = x + dx[k], b = y + dy[k], c = z + dz[k]; if (a < 0 || c < 0 || b < 0 || a >= D || c >= D || b >= L) continue; int j = (c * D + a) * L + b; if (!open[j] || seen[j]) continue; seen[j] = true; float far = new Vector2(a - R, c - R).magnitude; if (!roof[j] && far > 7) { hit.Add(new Vector3(a - R, (b + 0.5f) * H - L * H - 0.3f, c - R)); way.Add(new Vector3(dx[k], 0, dz[k])); continue; } todo.Enqueue(j); } }
            var used = new bool[hit.Count]; for (int i = 0; i < hit.Count; i++) { if (used[i]) continue; Vector3 s = Vector3.zero, w = Vector3.zero; int n = 0; for (int j = i; j < hit.Count; j++) if (!used[j] && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(hit[i].x, hit[i].z) * 57.3f, Mathf.Atan2(hit[j].x, hit[j].z) * 57.3f)) < 75) { used[j] = true; s += hit[j]; w += way[j]; n++; } if (n < 4) continue; s /= n; Vector3 flat = new Vector3(s.x, 0, s.z).normalized, d = (w / n + flat).normalized; mouths.Add(new Mouth { at = at + E * s.x + U * s.y + N * s.z, dir = E * d.x + N * d.z, wide = Mathf.Clamp(Mathf.Sqrt(n * H / Mathf.PI), 1.2f, 4.5f) }); note += "mouth " + s.ToString("0.0") + " towards " + d.ToString("0.00") + " cells " + n + "; "; }
            float most = 0; foreach (var m in mouths) most = Mathf.Max(most, m.wide); mouths.RemoveAll(m => m.wide < most * 0.7f);   // side gaps
            Debug.Log("[Billow] flame tunnels: " + mouths.Count + " " + note); return mouths;
        }
        public string note = "";
        public string Slice(bool ns) { var s = new System.Text.StringBuilder(); for (float y = 2; y >= -7; y -= 0.5f) { for (int q = -40; q <= 40; q++) { var a = new bool[1]; bool ok = Column(at + (ns ? N : E) * (q * 0.5) + U * (y - 0.05), 0.1f, 1, a); s.Append(!ok ? '?' : a[0] ? '#' : '.'); } s.Append(" " + y + "\n"); } return s.ToString(); }
    }
}
