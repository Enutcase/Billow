using System; using UnityEngine;
namespace Billow
{
    // A strong blast's shock wave shakes a thin sheet of dust off the ground as it runs out: a low film right behind the front, weaker the further it gets.
    // The ground around the blast is sampled once (height and how loose it is), so the film follows hills, stops at water and barely shows on concrete.
    public partial class Core
    {
        class Film { public float hop, pull; /* no air: how fast the ground throws its dust up close by, and the local gravity; 0 = there is air */ public Vector3d at, E, U, N; public float r, reach, age, power, lo, hi; public Color earth; public float Left => power * r * Mathf.Exp(-age * 0.5f); }
        const int FS = 33, FN = 4; readonly Film[] films = new Film[FN]; Texture2D filmMap; static readonly Color[] fpx = new Color[FS * FS]; public static string filmNote = ""; static readonly Vector4[][] fv = { new Vector4[FN], new Vector4[FN], new Vector4[FN], new Vector4[FN], new Vector4[FN], new Vector4[FN] };
        static readonly string[] fnames = { "_FilmA", "_FilmB", "_FilmC", "_FilmD", "_FilmE", "_FilmF" };
        static float Front(float r, float t) => r * 0.35f + 340 * t + r * 0.9f * (1 - Mathf.Exp(-t * 9));   // the same front that bends the light
        bool Filmed { get { foreach (var f in films) if (f != null) return true; return false; } }
        void Shake(Vector3d l, float r, float punch, Color earth, bool still = false)
        {
            punch *= Tune.shaken.v; if (punch <= 0) return; int slot = 0; for (int i = 0; i < FN; i++) { var o = films[i]; if (o != null && o.age < 0.8f && (o.at - l).magnitude < o.r && o.r > r * 0.75f) return; if (o == null ? films[slot] != null : films[slot] != null && o.Left < films[slot].Left) slot = i; }   // one wreck, one sheet; a new one takes a free place, or that of the faintest
            if (filmMap == null) filmMap = new Texture2D(FS * FN, FS, TextureFormat.RGFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float reach = Mathf.Clamp(r * 4.2f, 50, 480); Vector3d U = l / l.magnitude, E = Vector3d.Cross(U, Math.Abs(U.y) > 0.95 ? Vector3d.right : Vector3d.up).normalized, N = Vector3d.Cross(E, U).normalized; float base0 = 0, lo = 0, hi = 0; Vector3 up = Dir(U);
            for (int k = -1; k < FS * FS; k++)
            {
                int c = k < 0 ? FS * FS / 2 : k; float x = (c % FS / (FS - 1f) * 2 - 1) * reach, z = (c / FS / (FS - 1f) * 2 - 1) * reach; Vector3 p = (Vector3)World(l + E * x + N * z); RaycastHit h; float y = base0, loose = 0;
                if (Physics.Raycast(p + up * 150, -up, out h, 400, 1 << 15, QueryTriggerInteraction.Ignore)) { y = 150 - h.distance; bool wet = body.ocean && (h.point - (Vector3)origin).magnitude - body.Radius < 0.2; loose = wet ? 0 : Ground.Under(body, h.point, h.normal, h.collider).loose; }
                if (k < 0) { base0 = y; continue; } y = Mathf.Clamp(y, base0 - 60, base0 + 60); lo = k == 0 ? y : Mathf.Min(lo, y); hi = k == 0 ? y : Mathf.Max(hi, y); fpx[k] = new Color(y, loose, 0, 0);
            }
            filmMap.SetPixels(slot * FS, 0, FS, FS, fpx); filmMap.Apply(false); films[slot] = new Film { at = l, E = E, U = U, N = N, r = r, reach = reach, power = punch, earth = earth, lo = lo, hi = hi }; if (still) { var f0 = films[slot]; f0.pull = (float)(body.gMagnitudeAtCenter / l.sqrMagnitude); f0.hop = Mathf.Min(2.9f * Mathf.Sqrt(Mathf.Clamp(r / 19, 0.4f, 2.5f)), Mathf.Sqrt(2 * f0.pull * Mathf.Clamp(r * 0.075f, 0.5f, 2.5f))); } filmNote = "sheet " + slot + " r " + r.ToString("0") + " reach " + reach.ToString("0") + " ground " + lo.ToString("0.0") + ".." + hi.ToString("0.0");
        }
        void Unfilm() { for (int i = 0; i < FN; i++) films[i] = null; }
        void AgeFilm(float dt) { for (int i = 0; i < FN; i++) if (films[i] != null && (films[i].age += dt) > 8) films[i] = null; }
        void FilmVectors(Vector3d corner, UnityEngine.Rendering.CommandBuffer cb, Action<string, Vector4> S)
        {
            int top = 0; for (int i = 0; i < FN; i++)
            {
                var f = films[i]; if (f == null) { for (int j = 0; j < 6; j++) fv[j][i] = new Vector4(0, 0, 0, 0.001f); continue; } top = i + 1; float tail = Mathf.Clamp01((8 - f.age) / 3);
                fv[0][i] = V(F(f.at - corner), f.reach); fv[1][i] = V(F(f.E), Mathf.Min(Front(f.r, f.age), f.reach * 1.3f)); fv[2][i] = V(F(f.U), f.age); fv[3][i] = V(F(f.N), f.r); fv[4][i] = new Vector4(f.earth.r, f.earth.g, f.earth.b, f.power * tail * Options.density * 3.5f); if (f.hop > 0) { fv[1][i].w = Mathf.Min(f.r * 0.35f + 95 * f.age, f.reach * 1.3f); fv[4][i].w = f.power * tail * Options.density; fv[5][i] = new Vector4(f.lo, f.hi, -f.pull, f.hop); continue; } fv[5][i] = new Vector4(f.lo, f.hi, Mathf.Lerp(1.1f, 2.8f, f.r / 80), Mathf.Min(f.r * 0.3f + 1500 * f.age, f.reach * 1.3f));
            }
            S("_FilmN", new Vector4(top, 0, 0, 0)); if (top > 0) for (int j = 0; j < 6; j++) cb.SetComputeVectorArrayParam(cs, fnames[j], fv[j]); cb.SetComputeTextureParam(cs, k["Lay"], "_FilmMap", filmMap != null ? filmMap : (Texture)Texture2D.blackTexture);
        }
    }
}
