using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // In air the same sheet is the wash close to the engines; further out it slows and rolls up, which is the live cloud's part.
    // Landing where there is no air: nothing carries dust along or lets it billow. The jet throws the grains out flat and fast, they fly in straight lines and are gone
    // seconds after the engine stops (Apollo 15, Blue Ghost). So this is no smoke: straight streaks that race out over the ground from the point under each engine, in the colour of that ground.
    public partial class Core
    {
        const int RS = 33, RN = 8, RP = 16; const float RStep = 0.1f; Texture2D rayMap; static readonly Color[] rpx = new Color[RS * RS]; static readonly float[] rays0 = new float[3];
        class RaySpot { public Vector3d at; public float power, wide, fast, pulse; public Vector3 lean; public uint id; public readonly float[] past = new float[RP]; }   // past = how hard it blew, newest first, a tenth of a second apart
        readonly List<RaySpot> spots = new List<RaySpot>(); Vector3d rayAt, rayE, rayU, rayN; float rayReach, rayLo, rayHi, rayTick, rayMade = -9; bool rayHas; Color rayEarth, raySoil; static readonly Vector4[] rs0 = new Vector4[RN], rs1 = new Vector4[RN], rsP = new Vector4[RN * 4]; public static string rayNote = "off";
        bool Raying => spots.Count > 0;
        // light that bounces from grain to grain takes on their colour again each time: a sheet in air is as deep in colour as the cloud it feeds
        public static float rayLight = 1.1f, rayPlain = 0.35f, rayHome = 0.38f, rayLightVac = 0.9f, rayShow = 1; internal static bool deepDust; internal static Color Thick(Color c) { var d = new Color(Mathf.Pow(c.r, 2.3f), Mathf.Pow(c.g, 2.3f), Mathf.Pow(c.b, 2.3f)); return d * (c.grayscale / Mathf.Max(d.grayscale, 0.01f)); }
        // a crash: one hard blow in all directions
        void Pulse(Vector3d l, float r, Soil soil)
        {
            RaySpot s = null; foreach (var o in spots) if (o.pulse > 0 && (o.at - l).magnitude < r) s = o; if (s == null) { if (spots.Count >= RN) return; spots.Add(s = new RaySpot { id = (uint)(Time.frameCount * 7 + spots.Count) | 0x80000000u, at = l }); }
            s.pulse = Mathf.Min(1.6f, Mathf.Max(s.pulse, 0) + 0.42f * soil.loose); s.wide = Mathf.Max(s.wide, 0.35f * r); s.fast = Mathf.Max(s.fast, Mathf.Clamp(26 + 1.3f * r, 30, 100)); s.lean = Vector3.zero; raySoil = rayEarth = soil.colour;
        }
        void Unray() { spots.Clear(); rayHas = false; }
        // once a frame, after the engines were collected
        void Rays(float dt)
        {
            if (body == null || !Options.dust || !Options.pad || !Options.engines) { if (spots.Count > 0) Unray(); rayNote = "off"; return; }
            if (dt <= 0) return; float far = 0; foreach (var s in spots) { s.power = s.pulse; if (s.pulse > 0) far = Mathf.Max(far, Mathf.Min(s.fast * 1.5f, 160)); s.pulse = s.pulse > 0.02f ? s.pulse * Mathf.Exp(-dt / 0.35f) : 0; } Vector3d mid = Vector3d.zero; int n = 0;
            foreach (var g in vents.Count > 0 && vents.Count <= RN ? vents : guns)
            {
                if (g.thrust < 300) continue; Vector3 up = (g.pos - (Vector3)origin).normalized; if (Vector3.Dot(g.dir, up) > -0.3f) continue; double high = (g.pos - (Vector3)origin).magnitude - body.Radius; float thick = body.atmosphere ? (float)body.GetDensity(body.GetPressure(high), body.GetTemperature(high)) / 1.2f : 0; bool air = thick > 0.008f; float force = air ? 1.2f * Mathf.Sqrt(g.thrust / Mathf.Max(thick, 0.02f)) : 0, look = air ? Mathf.Min(3.5f * Mathf.Sqrt(g.thrust / Mathf.Max(thick, 0.02f)) / 30, 4.5f * Mathf.Sqrt(g.thrust / 1000)) : Mathf.Clamp(5 * Mathf.Sqrt(g.thrust / 1000), 8, 90); RaycastHit h;
                if (!Physics.Raycast(g.pos, g.dir, out h, look, 1 << 15, QueryTriggerInteraction.Ignore) || Launch(h.collider)) continue; var soil = Ground.Under(body, h.point, h.normal, h.collider); if (body.ocean && Local(h.point).magnitude < body.Radius) continue; float p = air ? 0.7f * Ground.Lift(ref soil, Ground.Gust(g.thrust, h.distance, thick)) : soil.loose * Mathf.Pow(1 - h.distance / look, 1.3f) * Tune.engineDust.v; p *= Landed(g, h.distance, thick); if (p < 0.01f) continue;
                float wide = Mathf.Max(g.r0, 0.15f) + 0.12f * h.distance; Vector3d at = Local(h.point); RaySpot s = null, near = null; foreach (var o in spots) { if (o.id == g.id && o.power <= 0) s = o; if (o.power > 0 && (o.at - at).magnitude < 1.2f * (o.wide + wide)) near = o; }
                if (near != null) { near.power = Mathf.Min(1.4f, Mathf.Sqrt(near.power * near.power + p * p)); continue; }   // jets that land on one another dig as one
                if (s == null) { if (spots.Count >= RN) continue; spots.Add(s = new RaySpot { id = g.id, at = at }); } s.at = at; s.power = p; s.lean = LocalDir((Vector3d)Vector3.ProjectOnPlane(g.dir, h.normal)); s.wide = wide; s.fast = air ? Mathf.Clamp(force / (h.distance + 10), 18, 80) : Mathf.Clamp(38 + 0.16f * Mathf.Sqrt(g.thrust), 45, 110); raySoil = soil.colour; rayEarth = air ? Thick(soil.colour) : soil.colour; far = Mathf.Max(far, air ? Mathf.Clamp(force / 11, 18, 75) : Mathf.Clamp(30 + 0.30f * Mathf.Sqrt(g.thrust), 40, 160)); 
            }
            rayTick += dt; while (rayTick >= RStep) { rayTick -= RStep; foreach (var s in spots) { for (int i = RP - 1; i > 0; i--) s.past[i] = s.past[i - 1]; s.past[0] = s.power; } }
            for (int i = spots.Count - 1; i >= 0; i--) { float most = spots[i].power; foreach (float q in spots[i].past) most = Mathf.Max(most, q); if (most < 0.004f) spots.RemoveAt(i); } if (spots.Count == 0) { rayHas = false; rayNote = "none"; return; }
            foreach (var s in spots) if (s.power > 0) { mid += s.at; n++; } if (n == 0) { rayNote = "dying away"; return; } mid = mid / n;
            if (!rayHas || (mid - rayAt).magnitude > rayReach * 0.12f && Time.time - rayMade > 0.5f || far > rayReach * 1.15f) RayGround(mid, Mathf.Max(far, rayHas ? rayReach : 0)); rayNote = "sun " + Vector3.Dot(-sun.transform.forward, Dir(rayU)).ToString("0.00") + " " + spots.Count + " stars, reach " + rayReach.ToString("0") + " m, power " + spots[0].power.ToString("0.00") + ", " + spots[0].fast.ToString("0") + " m/s";
        }
        // rocks (and all else that stands on the ground) as the picture shows them; see Feel, Fade and Lee in the shader
        ComputeBuffer rockN; RenderTexture lee; double rockOf; int rockTurn; public static bool noRocks;
        void RockPass(UnityEngine.Rendering.CommandBuffer cb, Vector3d corner, Action<string, Vector4> S, UnityEngine.Rendering.RenderTargetIdentifier depth, int w, int h)
        {
            if (!rayHas || spots.Count == 0) return; if (rockN == null) rockN = new ComputeBuffer(65536, 4); if (lee == null) { lee = new RenderTexture(256, 512, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; lee.Create(); rockOf = -1; }
            bool fresh = rockOf != rayMade; if (!fresh && Time.frameCount % 2 != 0) return; rockOf = rayMade; RayVectors(corner, cb, S); var v = FlightGlobals.ActiveVessel; Vector3d at = v != null ? Local(v.CoM) - rayAt : Vector3d.zero; float wide = 2.5f; if (v != null && v.parts != null) foreach (var p in v.parts) if (p != null) wide = Mathf.Max(wide, Vector3.ProjectOnPlane(p.transform.position - v.CoM, Dir(rayU)).magnitude + 2.3f);
            rockTurn = (rockTurn + 1) % 9; S("_RockC", new Vector4(fresh ? 1 : 0, noRocks ? 1 : 0, 0, 0)); S("_RockAt", new Vector4((float)Vector3d.Dot(at, rayE), (float)Vector3d.Dot(at, rayN), Mathf.Min(wide, 12), rockTurn));
            int fade = k["Fade"], feel = k["Feel"], cast = k["Lee"]; cb.SetComputeBufferParam(cs, fade, "_RockN", rockN); cb.DispatchCompute(cs, fade, 8, 8, 1); cb.SetComputeBufferParam(cs, feel, "_RockN", rockN); cb.SetComputeTextureParam(cs, feel, "_Depth", depth); cb.SetComputeTextureParam(cs, feel, "_RayMap", rayMap); cb.DispatchCompute(cs, feel, (w / 3 + 8) / 8, (h / 3 + 8) / 8, 1);
            cb.SetComputeBufferParam(cs, cast, "_RockIn", rockN); cb.SetComputeTextureParam(cs, cast, "_OutRock", lee); cb.DispatchCompute(cs, cast, 4, Mathf.Min(spots.Count, RN), 1);
        }
        void RockFree() { rockN?.Release(); rockN = null; if (lee != null) lee.Release(); lee = null; }
        void RayGround(Vector3d l, float reach)
        {
            if (rayMap == null) rayMap = new Texture2D(RS, RS, TextureFormat.RGFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Vector3d U = l / l.magnitude, E = rayHas ? (rayE - U * Vector3d.Dot(rayE, U)).normalized : Vector3d.Cross(U, Math.Abs(U.y) > 0.95 ? Vector3d.right : Vector3d.up).normalized, N = Vector3d.Cross(E, U).normalized; Vector3 up = Dir(U); float lo = 1e9f, hi = -1e9f;
            for (int k = 0; k < RS * RS; k++)
            {
                float x = (k % RS / (RS - 1f) * 2 - 1) * reach, z = (k / RS / (RS - 1f) * 2 - 1) * reach; Vector3 p = (Vector3)World(l + E * x + N * z); RaycastHit h; float y = 0, there = 0;
                if (Physics.Raycast(p + up * 100, -up, out h, 250, 1 << 15, QueryTriggerInteraction.Ignore)) { y = Mathf.Clamp(100 - h.distance, -40, 40); there = 1; } lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); rpx[k] = new Color(y, there, 0, 0);
            }
            rayMap.SetPixels(0, 0, RS, RS, rpx); rayMap.Apply(false); rayAt = l; rayE = E; rayU = U; rayN = N; rayReach = reach; rayLo = lo; rayHi = hi; rayHas = true; rayMade = Time.time;
        }
        void RayVectors(Vector3d corner, UnityEngine.Rendering.CommandBuffer cb, Action<string, Vector4> S)
        {
            int n = rayHas ? Mathf.Min(spots.Count, RN) : 0; S("_RayC", V(F(rayAt - corner), Mathf.Max(rayReach, 1))); S("_RayH", new Vector4(rayLo, rayHi, n, (float)(clock % 1000))); cb.SetComputeTextureParam(cs, k["Lay"], "_RayMap", rayMap != null ? rayMap : (Texture)Texture2D.blackTexture); cb.SetComputeTextureParam(cs, k["Lay"], "_RayRock", lee != null ? lee : (Texture)Texture2D.blackTexture); if (n == 0) return;
            S("_RayE", V(F(rayE), rayTick)); S("_RayU", F(rayU)); cb.SetComputeFloatParam(cs, "_RayMix", body.atmosphere ? 1 : 0.6f); S("_RayN", V(F(rayN), !body.atmosphere ? rayLightVac : deepDust ? rayLight : rayHome)); Color rc = deepDust ? Color.Lerp(rayEarth, raySoil, rayPlain) : rayEarth; S("_RayCol", new Vector4(rc.r, rc.g, rc.b, rayShow * Options.density * (body.atmosphere ? 0.2f : 0.45f)));
            for (int i = 0; i < RN; i++) { if (i >= n) { rs0[i] = rs1[i] = Vector4.zero; continue; } var s = spots[i]; Vector3d d = s.at - rayAt; rs0[i] = new Vector4((float)Vector3d.Dot(d, rayE), (float)Vector3d.Dot(d, rayN), s.wide, s.fast); rs1[i] = new Vector4(s.id % 97 * 0.137f, (float)Vector3d.Dot(s.lean, rayE), s.power, (float)Vector3d.Dot(s.lean, rayN)); for (int j = 0; j < 4; j++) rsP[i * 4 + j] = new Vector4(s.past[j * 4], s.past[j * 4 + 1], s.past[j * 4 + 2], s.past[j * 4 + 3]); }
            cb.SetComputeVectorArrayParam(cs, "_RayS", rs0); cb.SetComputeVectorArrayParam(cs, "_RayT", rs1); cb.SetComputeVectorArrayParam(cs, "_RayP", rsP);
        }
    }
}
