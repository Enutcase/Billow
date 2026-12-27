using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Smoke that meets other smoke becomes one with it (user, 2026-12-24: two trails went past each other and parted again at the far end). Where trails overlap they share their momentum by weight, so a jet that runs into a cloud is
    // caught by it and drifts on with it; tone and life even out as well. The faster they cross, the harder they churn. Trails that already move alike are left alone: engines side by side must not pull at each other
    public partial class Core
    {
        struct Bit { public Vector3 go; public float m, life; public Color ash; }
        const int Pack = 12; Vector4[] ball = new Vector4[2048], pack = new Vector4[512]; Bit[] bit = new Bit[2048]; int[] from1 = new int[64], packs = new int[64]; Vector4[] whole = new Vector4[64]; readonly System.Diagnostics.Stopwatch mergeWatch = new System.Diagnostics.Stopwatch();
        // The dust that a landing or a launch raises lives in the simulated cloud, the plume is a trail: they stood in each other with a hard edge between them (user, Duna, 2026-12-24).
        // Where the plume runs through that cloud it takes up its dust and moves with it, and eddies carry the colour on up the column. On a launch pad there is no dust: there the two already match
        internal static Color Dirt(Box b) { Color c = b.blast > 0 ? Color.Lerp(b.soot, b.earth, 0.45f) : Pale(b.earth); c.a = 1; return c; }
        // the same hue for dust inside a thick plume, as bright as fine dust in the air really is. With the dark tone, right for thin dust over the ground, the foot of a white column was charcoal (user, 2026-12-25)
        internal static Color Lofted(Box b) { Color c = Dirt(b); if (b.blast > 0) return c; c *= Mathf.Max(1, 0.68f / Mathf.Max(c.maxColorComponent, 0.02f)); c.a = 1; return c; }
        static Color Pale(Color e) { float top = Mathf.Max(e.maxColorComponent, 0.02f); Color c = e * (Mathf.Clamp(top * 1.5f, 0.25f, 0.33f) / top); float g = c.grayscale; return Color.Lerp(Color.Lerp(c, new Color(g, g, g), 0.22f), new Color(0.88f, 0.86f, 0.83f), 0.07f); }   // the cloud is soil and exhaust together, so it looks paler than the soil alone, but the hue is that of the soil: purple on Eve (user, 2026-12-24)
        void Mingle(Box b, float dt)
        {
            if (!merge || b == null || b.dead || b.vac || b.pad != null || b.map == null || b.fade < 0.05f) return; float step = Mathf.Min(dt * 8, 0.4f); Color dirt = Lofted(b);
            foreach (var t in trails)
            {
                if (!t.exhaust || t.n.Count == 0) continue; int c = t.n.Count;
                for (int i = turn; i < c; i += 8)
                {
                    var q = t.n[i]; if (q.age < 0.15f) continue; float much; Vector3 v; if (b.Smoke(q.pos, out much, out v) && much > 0.03f) { float k = 1 - Mathf.Exp(-Mathf.Min(much, 1.5f) * 1.6f * step); q.ash = Color.Lerp(q.ash, dirt, k * b.fade); if (q.age > 1.5f) q.vel += (Vector3.ClampMagnitude(v, 25) - q.vel) * (k * 0.5f); q.grow *= 1 + 0.06f * k; t.dusty = true; }
                    if (t.dusty) { Color near = q.ash; float w = 1; if (i > 0 && t.n[i - 1].link) { near += t.n[i - 1].ash * 1.4f; w += 1.4f; } if (i < c - 1 && q.link) { near += t.n[i + 1].ash; w += 1; } near /= w; near.a = 1; q.ash = Color.Lerp(q.ash, near, 1 - Mathf.Exp(-1.6f * step)); }
                    t.n[i] = q;
                }
            }
        }
        // engines mix with each other and with loose dust and puffs of blasts; those among themselves are left as they are
        static bool Mixes(Trail t) => t.exhaust || t.kind == "dust" || t.kind == "puff";
        internal static bool merge = true; public static string mergeNote = "";
        void Merge(float dt)
        {
            mergeNote = "off"; if (!merge || trails.Count < 2) return; int many = 0, all = 0; Vector3d o = Vector3d.zero; bool engines = false; foreach (var t in trails) if (Mixes(t) && t.n.Count > 1) { engines |= t.exhaust; if (many++ == 0) o = t.n[t.n.Count - 1].pos; all += t.n.Count; } if (many < 2 || !engines) return; mergeWatch.Restart();
            int T = trails.Count; if (from1.Length < T) { from1 = new int[T + 32]; packs = new int[T + 32]; whole = new Vector4[T + 32]; } if (ball.Length < all) { ball = new Vector4[all + 512]; bit = new Bit[all + 512]; } if (pack.Length < all / Pack + T + 1) pack = new Vector4[all / Pack + T + 64]; int nb = 0, np = 0;
            for (int j = 0; j < T; j++)   // where each trail is as a whole: most pairs are ruled out by that alone
            {
                var t = trails[j]; from1[j] = nb; packs[j] = np; whole[j].w = -1; if (!Mixes(t) || t.n.Count < 2) continue; Vector3 lo = Vector3.one * 1e9f, hi = -lo; float most = 0; int c = t.n.Count;
                for (int i = 0; i < c; i++) { var q = t.n[i]; Vector3 at = (Vector3)(q.pos - o); float r = Trail.Radius(ref q); ball[nb++] = new Vector4(at.x, at.y, at.z, r); lo = Vector3.Min(lo, at); hi = Vector3.Max(hi, at); most = Mathf.Max(most, r); }
                whole[j] = Ball(lo, hi, most);
            }
            for (int j = 0; j < T; j++)   // the rest only for trails that touch another
            {
                packs[j] = np; if (whole[j].w < 0) continue; bool near = false, t0 = trails[j].exhaust; for (int k = 0; k < T && !near; k++) near = k != j && whole[k].w >= 0 && (t0 || trails[k].exhaust) && Touch(whole[j], whole[k]); if (!near) { whole[j].w = -1; continue; } var t = trails[j]; int c = t.n.Count;
                for (int g = 0; g < c; g += Pack) { Vector3 lo = Vector3.one * 1e9f, hi = -lo; float most = 0; for (int i = g; i < c && i < g + Pack; i++) { var q = t.n[i]; int b = from1[j] + i; bit[b] = new Bit { go = q.vel + Trail.Jet(ref q), m = q.age > 0.03f && q.cond <= 0 ? Trail.Weight(ref q) : 0, life = q.sootLife, ash = q.ash }; Vector3 at = ball[b]; lo = Vector3.Min(lo, at); hi = Vector3.Max(hi, at); most = Mathf.Max(most, ball[b].w); } pack[np++] = Ball(lo, hi, most); }
            }
            int met = 0, tests = 0; float step = Mathf.Min(dt * 8, 0.3f); for (int j = 0; j < T; j++)
            {
                if (whole[j].w < 0) continue; var t = trails[j]; int cj = t.n.Count;
                for (int i = turn; i < cj; i += 8)   // an eighth of the pieces each time
                {
                    int ia = from1[j] + i; Vector4 A = ball[ia]; float am = bit[ia].m; if (am <= 0) continue; Vector3 ago = bit[ia].go; float m = 0, top = 0, size = 0, life = 0; Vector3 go = Vector3.zero; Color ash = Color.clear; int takes = -1, whose = -1; float heavy = 0;
                    for (int k = 0; k < T; k++)
                    {
                        if (k == j || whole[k].w < 0 || !t.exhaust && !trails[k].exhaust || t.exhaust && trails[k].exhaust && (t.torn || trails[k].torn) /* one blows the other away: Shove does that */ || !Touch(A, whole[k])) continue; int c = trails[k].n.Count, f = from1[k], pk = packs[k];
                        for (int g = 0; g < c; g += Pack, pk++)
                        {
                            if (!Touch(A, pack[pk])) continue; int e = Mathf.Min(g + Pack, c); tests += e - g;
                            for (int l = f + g; l < f + e; l++) { float bm = bit[l].m; if (bm <= 0) continue; float dx = ball[l].x - A.x, dy = ball[l].y - A.y, dz = ball[l].z - A.z, lim = 0.85f * (A.w + ball[l].w), s = dx * dx + dy * dy + dz * dz; if (s >= lim * lim) continue; float w = 1 - Mathf.Sqrt(s) / lim, wm = w * bm; m += wm; if (wm > heavy) { heavy = wm; takes = l - f; whose = k; } if (w > top) top = w; go += bit[l].go * wm; size += ball[l].w * wm; life += bit[l].life * wm; ash += bit[l].ash * wm; }
                        }
                    }
                    if (m <= 0) continue; go /= m; size /= m; life /= m; ash /= m; float share = m / (m + am), apart = (ago - go).magnitude, rate = 1.6f * Mathf.Max(apart - 3, 0) / Mathf.Max(A.w + size, 1), k1 = (1 - Mathf.Exp(-Mathf.Min(rate, 8) * step)) * share * Mathf.Clamp01(top * 2), calm = (1 - Mathf.Exp(-0.35f * step)) * share * top;
                    var q = t.n[i]; Vector3 jet = Trail.Jet(ref q), want = ago + (go - ago) * k1; float was = 1 - q.mixed; q.mixed += (1 - q.mixed) * k1; if (was > 1e-4f) jet *= (1 - q.mixed) / was; q.vel = want - jet; q.grow *= 1 + 0.10f * k1; { float lost = 0.8f * share * share * Mathf.Max(k1, calm); if (whose >= 0) { var o1 = trails[whose].n[takes]; if (o1.soot + o1.wet < 0.1f * (q.soot + q.wet)) lost = 0; }   /* exhaust that cannot be seen takes up no smoke: it hung as a cloud in the middle of the jet (user, 2026-12-24) */ if (whose >= 0) { var o2 = trails[whose].n[takes]; o2.soot += q.soot * lost; o2.wet += q.wet * lost; trails[whose].n[takes] = o2; } q.soot *= 1 - lost; q.wet *= 1 - lost; }   /* a thin trail in a big plume is taken up by it, it does not come out again at the far side */ q.ash = Color.Lerp(q.ash, ash, Mathf.Max(k1, calm)); q.sootLife = Mathf.Lerp(q.sootLife, Mathf.Max(life, q.sootLife * 0.6f), calm); t.n[i] = q; if (k1 > 0.01f) met++;
                }
            }
            mergeNote = many + " trails of " + all + ", " + met + " caught, " + tests + " tests, " + mergeWatch.Elapsed.TotalMilliseconds.ToString("0.00") + " ms";
        }
        static Vector4 Ball(Vector3 lo, Vector3 hi, float most) { Vector3 c = (lo + hi) * 0.5f; return new Vector4(c.x, c.y, c.z, (hi - lo).magnitude * 0.5f + most); }
        static bool Touch(Vector4 a, Vector4 b) { float x = a.x - b.x, y = a.y - b.y, z = a.z - b.z, r = a.w + b.w; return x * x + y * y + z * z < r * r; }
    }
}
