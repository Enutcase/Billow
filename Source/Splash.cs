using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // Water thrown up where something hits the sea or goes off in it. Every drop flies its own arc, so the shader can work out from place and age how fast the water there was thrown: column, crown and spikes come from that one rule.
    class Splash { public Vector3d at; public float age, H, R, H1, R1, seed; public double energy; public Vector3 drift, wind; public float skid; /* how many times longer the foam is ahead than to the sides, less one */ public float G; public float V => Mathf.Sqrt(2 * G * H); public float Life => 2 * V / G + 5 * Tune.splashLast.v + H * 0.12f * Tune.splashLast.v; }
    public partial class Core
    {
        const int SN = 6; readonly List<Splash> splashes = new List<Splash>(); readonly Dictionary<uint, float> wetted = new Dictionary<uint, float>(); static readonly string[] snames = { "_SpA", "_SpB", "_SpC", "_SpD", "_SpE" }; static readonly Vector4[][] sv = { new Vector4[SN], new Vector4[SN], new Vector4[SN], new Vector4[SN], new Vector4[SN] }; public static string splashNote = ""; public static int splashCount; public static bool noSpray;   // for tests
        internal double Sea => body != null && body.ocean ? body.Radius : 0;
        // a part enters the water: called by the game once for each part, whether it survives or not
        internal void Enter(Part p) { if (p == null || !Options.splash || cs == null) return; Vector3 v = Speed(p); Vector3 up = (p.transform.position - body.position).normalized; float down = Mathf.Abs(Vector3.Dot(v, up)), along = Vector3.ProjectOnPlane(v, up).magnitude; if (down < 1.5f && along < 12) return; float t; if (wetted.TryGetValue(p.flightID, out t) && Time.time - t < 3) return; if (wetted.Count > 400) wetted.Clear(); wetted[p.flightID] = Time.time; Vector3 b = p.prefabSize; Wet(p.transform.position, v, 500.0 * (p.mass + p.GetResourceMass()) * (down * down + 0.12 * along * along), Mathf.Clamp(Mathf.Min(b.x + b.z, b.y + 0.5f) * 0.4f, 0.3f, 6)); }
        internal void Wet(Vector3 pos, Vector3 vel, double energy, float wide)
        {
            if (!Options.splash || Sea <= 0 || energy < 1500) return; Basis(); Vector3d l = Local(pos); if (Math.Abs(l.magnitude - Sea) > 80) return; Vector3d w = (Vector3d)pos; if (body.TerrainAltitude(body.GetLatitude(w), body.GetLongitude(w), true) > -0.3) return; l = l / l.magnitude * Sea; float g = (float)(body.GeeASL * 9.80665); Vector3 up = (pos - (Vector3)origin).normalized, side = LocalDir((Vector3d)Vector3.ProjectOnPlane(vel, up)) * 0.35f; float along1 = Vector3.ProjectOnPlane(vel, up).magnitude, skid = Mathf.Min(1.1f * along1 / Mathf.Max(Mathf.Abs(Vector3.Dot(vel, up)), 5), 4) * along1 / (along1 + 30);
            foreach (var s in splashes) if (s.age < 1.2f && (s.at - l).magnitude < s.R1 * 2 + s.H1 * 0.12f + wide + side.magnitude * 1.2f) { float share = (float)(energy / (s.energy + energy)); s.energy += energy; s.at += (l - s.at) * share; s.at = s.at / s.at.magnitude * Sea; s.drift = Vector3.ClampMagnitude(Vector3.Lerp(s.drift, side, share), s.V * 0.95f); s.skid = Mathf.Lerp(s.skid, skid, share); Size(s, Mathf.Max(wide, s.R1 * 0.9f)); return; }
            var n = new Splash { at = l, energy = energy, seed = Rnd(0, 50), G = g, wind = Weather.Local(l, body.Radius) }; Size(n, wide); n.H = n.H1; n.R = n.R1; n.drift = Vector3.ClampMagnitude(side, n.V * 0.95f); n.skid = skid;
            if (splashes.Count >= SN) { int k = 0; for (int i = 1; i < SN; i++) if (Worth(splashes[i]) < Worth(splashes[k])) k = i; if (Worth(splashes[k]) > n.H) return; splashes.RemoveAt(k); } splashes.Add(n); splashCount++;
        }
        static float Worth(Splash s) => s.H * (1 - s.age / s.Life);
        // height goes with the fourth root of the energy, as for real impacts and depth charges
        void Size(Splash s, float wide) { s.H1 = Mathf.Clamp(3.4f * Tune.splashHigh.v * Mathf.Pow((float)(s.energy / (1000 * s.G)), 0.25f), 0.8f, 150); s.R1 = Mathf.Clamp(Mathf.Max(wide, s.H1 * 0.10f), 0.35f, s.H1 * 0.35f + 0.4f); splashNote = "energy " + (s.energy / 1e6).ToString("0.00") + " MJ, height " + s.H1.ToString("0.0") + " m, width " + s.R1.ToString("0.0") + " m"; }
        void AgeSplash(float dt) { for (int i = splashes.Count - 1; i >= 0; i--) { var s = splashes[i]; s.age += dt; float k = 1 - Mathf.Exp(-dt * 12); s.H += (s.H1 - s.H) * k; s.R += (s.R1 - s.R) * k; if (s.age > s.Life) splashes.RemoveAt(i); } }
        void SplashVectors(Vector3d corner, Vector3d eye, UnityEngine.Rendering.CommandBuffer cb, Action<string, Vector4> S)
        {
            Vector3 up = F(eye / eye.magnitude); S("_Sea", new Vector4((float)(eye.magnitude - body.Radius), (float)body.Radius, Sea > 0 ? 1 : 0, noSpray ? 0 : splashes.Count)); S("_SeaUp", up);
            for (int i = 0; i < SN; i++) { if (i >= splashes.Count) { for (int j = 0; j < 5; j++) sv[j][i] = Vector4.zero; continue; } var s = splashes[i]; float stay = (1 - Mathf.Exp(-s.age * 0.5f)) / 0.5f; sv[0][i] = V(F(s.at - corner), s.age); sv[1][i] = V(F(s.at / s.at.magnitude), s.H); sv[2][i] = V(F((Vector3d)s.drift), s.R); sv[3][i] = new Vector4(s.G, s.V, s.seed, Mathf.Clamp01((s.Life - s.age) / 3)); sv[4][i] = V(F((Vector3d)(s.drift * (stay * 0.3f) + s.wind * s.age * 0.7f)), s.skid * (1 - Mathf.Exp(-s.age * 1.6f))); }
            if (splashes.Count > 0) for (int j = 0; j < 5; j++) cb.SetComputeVectorArrayParam(cs, snames[j], sv[j]);
        }
    }
}
