using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Runtime.CompilerServices; using UnityEngine; using HarmonyLib;
namespace Billow
{
    // The true shape of each piece of a broken part, so its smoke is as wide as the piece looks from the front of its flight, and changes as it tumbles
    class PieceShape
    {
        public float xx, yy, zz, xy, xz, yz, rate, drag; public Vector3 axis, tip;   // spread of its corners about its middle (m2) | how it spins | its far end, which smokes
        public Quaternion Turn(float t) { float x = Mathf.Max(drag, 0) * Mathf.Max(t, 0); return Quaternion.AngleAxis(rate * Mathf.Max(t, 0) * (x < 1e-3f ? 1 : (1 - Mathf.Exp(-x)) / x) * Mathf.Rad2Deg, axis); }
        float Along(Vector3 a, Vector3 b) => a.x * (xx * b.x + xy * b.y + xz * b.z) + a.y * (xy * b.x + yy * b.y + yz * b.z) + a.z * (xz * b.x + yz * b.y + zz * b.z);
        // radius of the round trail that covers as much as the piece does, seen along v
        public float Wide(Quaternion q, Vector3 v)
        {
            Vector3 d = Quaternion.Inverse(q) * v.normalized, a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.8f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(d, a); float aa = Along(a, a), bb = Along(b, b), ab = Along(a, b), half = (aa + bb) * 0.5f, root = Mathf.Sqrt(Mathf.Max(half * half - aa * bb + ab * ab, 0)), big = half + root, thin = Mathf.Max(half - root, big * 0.12f);
            return 1.6f * Mathf.Pow(Mathf.Max(big * thin, 1e-8f), 0.25f);
        }
        public float Mean => 1.6f * Mathf.Sqrt((xx + yy + zz) / 3);

        static readonly ConditionalWeakTable<object, PieceShape[]> known = new ConditionalWeakTable<object, PieceShape[]>(); static bool told;
        public static PieceShape[] Of(object motion) { PieceShape[] s; return motion != null && known.TryGetValue(motion, out s) ? s : null; }
        public static void Link(Harmony h) { var m = AccessTools.Method(AccessTools.TypeByName("VolumetricExplosionFX.Rendering.DebrisField"), "Apply"); if (m == null) throw new Exception("not found"); h.Patch(m, postfix: new HarmonyMethod(typeof(PieceShape), nameof(Made))); }
        static double[] Flat(object a) { var l = (Array)a; if (Marshal.SizeOf(l.GetType().GetElementType()) != 24) throw new Exception("other corners"); var o = new double[l.Length * 3]; if (l.Length == 0) return o; var g = GCHandle.Alloc(l, GCHandleType.Pinned); try { Marshal.Copy(g.AddrOfPinnedObject(), o, 0, o.Length); } finally { g.Free(); } return o; }
        static object F(object o, string n) => AccessTools.Field(o.GetType(), n).GetValue(o);
        static void Made(object __0)
        {
            if (told || !Core.Working || !Options.blasts) return;
            try
            {
                object cut = F(__0, "Cut"), motion = F(__0, "Motion"); if (cut == null || motion == null || Of(motion) != null) return; var mo = (Array)motion; double[] pos = Flat(F(cut, "Positions")), piv = Flat(F(cut, "Pivot")); int[] first = (int[])F(cut, "FirstVertex"), num = (int[])F(cut, "VertexCounts"); var all = new PieceShape[mo.Length];
                for (int i = 0; i < all.Length; i++)
                {
                    var s = new PieceShape(); int n = num[i], step = Mathf.Max(1, n / 120), c = 0; Vector3 mid = Vector3.zero, p0 = new Vector3((float)piv[i * 3], (float)piv[i * 3 + 1], (float)piv[i * 3 + 2]); float far = 0;
                    for (int k = 0; k < n; k += step) { int j = (first[i] + k) * 3; Vector3 v = new Vector3((float)pos[j], (float)pos[j + 1], (float)pos[j + 2]) - p0; mid += v; c++; s.xx += v.x * v.x; s.yy += v.y * v.y; s.zz += v.z * v.z; s.xy += v.x * v.y; s.xz += v.x * v.z; s.yz += v.y * v.z; if (v.sqrMagnitude > far) { far = v.sqrMagnitude; s.tip = v; } }
                    if (c > 0) { mid /= c; s.xx = s.xx / c - mid.x * mid.x; s.yy = s.yy / c - mid.y * mid.y; s.zz = s.zz / c - mid.z * mid.z; s.xy = s.xy / c - mid.x * mid.y; s.xz = s.xz / c - mid.x * mid.z; s.yz = s.yz / c - mid.y * mid.z; }
                    object q = mo.GetValue(i); s.axis = Hooks.Vec(F(q, "SpinAxis")); s.rate = Convert.ToSingle(F(q, "SpinRate")); s.drag = Convert.ToSingle(F(q, "Drag")); all[i] = s;
                }
                known.Add(motion, all);
            }
            catch (Exception e) { told = true; Debug.LogWarning("[Billow] shape of debris: not read, trails keep one width (" + e.Message + ")"); }
        }
    }
}
