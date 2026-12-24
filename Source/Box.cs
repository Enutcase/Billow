using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering; using Unity.Collections; using Unity.Jobs; using System.Threading.Tasks;
namespace Billow
{
    // The live fluid box at the launch site. It grows (cells get larger) when the smoke reaches its sides.
    class Box
    {
        public Color earth = new Color(0.62f, 0.52f, 0.41f); public float sink, lift1 = 1; public bool bare; public bool vac; public Vector3 fan; public Vector2 tilt; public float speed = 40, ring = 3, rate, gravity = 9.8f, kick, kickLeft; readonly float seed = UnityEngine.Random.value * 50;   // vac: no air here, dust is thrown, not blown
        public const int NX = 128, NY = 64, NZ = 128; internal float pale, still, burned; internal bool open; internal int seed1; internal Vector4 way; internal float peak, mapSide; internal float[] map; internal Vector3d mapAt;   // still: seconds since the last blast or exhaust. The fine detail is renewed quickly only while they tear at the smoke; later that showed as pulsing
        public float cell, fade = 1, born, quiet, mass, blast, fire, cool, age; public Vector3d at; public Vector3d E, U, N; public RenderTexture sA, lit; public Texture3D ground; public PadMap pad; public int grown; public Color soot = Color.gray; public bool dead; public string note = ""; public float grain, mix; public RenderTexture prev; public Vector4 prevAt; public RenderTexture fA, fB; RenderTexture fC; public float gA, gB, seedA, seedB = 3, turnAt; internal static float SlowTurn = 26;   // seconds for one round of fresh detail once the cloud has settled; 3.2 while engines stir it
        // how hard the detail cuts into the smoke. A cloud nobody stirs any more thins out into soft haze; cut as hard as fresh smoke it fell into shreds
        internal Color tint = Color.gray; internal float tintKg, dirt; /* what burnt here, by weight; how much soil the foot of a blast takes up */ internal float life, thinning; /* launch pads: the life of the smoke that the engines on it make, so that cloud and trail go together (user, 2026-12-24). 0 = its own way: dust, blasts */ internal float full = 2.5f; internal static bool trueShade = true; internal static float low = 1, calm = 0.25f; public float Cut => vac ? 0.12f : Mathf.Lerp(blast > 0 ? 0.85f : 0.45f, blast > 0 ? 0.32f : 0.28f, blast > 0 ? age / Mathf.Max(9, blast * 0.22f) : age / 20) * Mathf.Lerp(1, calm, Mathf.SmoothStep(0, 1, (quiet - 3) / 14)) * Mathf.Lerp(1, 0.2f, Mathf.SmoothStep(0, 1, (quiet - 20) / 35));
        public float ShareB => 1 - Mathf.Abs(2 * turnAt - 1); public Vector4 FlowNow => new Vector4(ShareB, gA, gB, seedA);   // A starts afresh at 0.5, when B alone is seen; B at 0
        RenderTexture vA, vB, sB, sC, curl, div, pA, pB; readonly ComputeShader cs; readonly Core core; ComputeBuffer rim; bool asked; float lastGrow, t; int frame; readonly float[] h = new float[64 * 64];
        public Vector3 Size => new Vector3(NX, NY, NZ) * cell; public Vector3d Corner => at - (E * NX + N * NZ) * (cell * 0.5) - U * drop; float drop;
        public Box(Core c, Vector3d local, float cell, Collider under, bool vac = false, Box from = null, bool open = false)
        {
            this.vac = vac; this.open = open; core = c; cs = c.cs; this.cell = cell; at = local; U = at.normalized; N = (new Vector3d(0, 0, 1) - U * U.z).normalized; E = Vector3d.Cross(N, U).normalized; if (Vector3d.Dot(Vector3d.Cross(E, U), N) < 0) E = -E; if (from != null) { E = from.E; U = from.U; N = from.N; } born = Time.time; grain = Mathf.Round(Mathf.Log(cell, 2));
            var f4 = RenderTextureFormat.ARGBHalf; var f1 = RenderTextureFormat.RHalf; vA = T(1, f4); vB = T(1, f4); sA = T(1, f4); sB = T(1, f4); sC = T(1, f4); curl = T(1, f4); div = T(1, f1); pA = T(1, f1); pB = T(1, f1); lit = T(2, f1); fA = T(1, f4); fB = T(1, f4); fC = T(1, f4); gA = gB = grain; rim = new ComputeBuffer(8 + 8192, 4);
            drop = cell; Vector3 w = core.World(at), up = core.Dir(U), e1 = core.Dir(E), n1 = core.Dir(N); for (int i = 0; i < 24; i++) { float a = i * 0.7854f, d = cell * NX * (0.14f + 0.13f * (i / 8)); RaycastHit hit; if (Physics.Raycast(w + (e1 * Mathf.Cos(a) + n1 * Mathf.Sin(a)) * d + up * 30, -up, out hit, 60, 1 << 15, QueryTriggerInteraction.Ignore)) drop = Mathf.Max(drop, hit.distance - 30 + cell); } drop = open ? 0 : Mathf.Min(drop, 15 * cell);
            if (under != null) pad = PadMap.Of(c, under, at, E, U, N); ground = new Texture3D(NX, NY, NZ, TextureFormat.R8, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; foreach (var r in new[] { vA, sA, fA, fB, pA }) { Tex("Clear", "_Out4", r); Go("Clear"); } if (from != null) Take(from); Survey(cell);
        }
        // a new blast next to old smoke: the new volume is laid over both and the old smoke goes on in it, so nothing disappears and the two mix
        void Take(Box o)
        {
            Vector3d d = o.Corner - Corner; var off = new Vector4((float)Vector3d.Dot(d, E), (float)Vector3d.Dot(d, U), (float)Vector3d.Dot(d, N), o.cell); cs.SetVector("_N", new Vector4(NX, NY, NZ, cell)); cs.SetVector("_Old", off);
            foreach (var q in new[] { new[] { o.sA, sA }, new[] { o.vA, vA }, new[] { o.fA, fA }, new[] { o.fB, fB } }) { Tex("Grow", "_Smoke", q[0]); Tex("Grow", "_Out4", q[1]); Go("Grow"); }
            prev = o.sA; o.sA = null; prevAt = off; mix = 1; gA = o.gA; gB = o.gB; seedA = o.seedA; seedB = o.seedB; turnAt = o.turnAt; t = lastGrow = o.t; soot = sootTo = o.soot; earth = o.earth; sink = o.sink; blast = o.blast; pale = o.pale; fade = o.fade; mass = o.mass; burned = o.burned; grown = o.grown; peak = o.peak; life = o.life; tint = o.tint; tintKg = o.tintKg; dirt = o.dirt; brew = o.brew; map = o.map; mapAt = o.mapAt; mapSide = o.mapSide; core.Moved(o, this);
        }
        // where a volume for a blast at l (radius of its own volume own) has to stand to hold this one's smoke as well; 0 = too far apart
        public float Both(Vector3d l, float own, out Vector3d at0)
        {
            at0 = l; if (dead || vac || fade < 0.05f || mass < 4 * cell * cell * cell) return 0; Vector3d d = at - l; Vector3 flat = new Vector3((float)Vector3d.Dot(d, E), 0, (float)Vector3d.Dot(d, N)); float D = flat.magnitude, a = 64 * own, b = 58 * cell, R = Mathf.Max(a, b); if (D + Mathf.Min(a, b) > R) R = (D + a + b) * 0.5f;
            if (R > 64 * Mathf.Min(own * 2.3f, 7) && R > 64 * cell * 1.7f || Mathf.Abs((float)Vector3d.Dot(d, U)) > R * 0.3f) return 0; if (D > 0.1f) at0 = l + (E * (flat.x / D) + N * (flat.z / D)) * (R - a); return R / 64;
        }
        public Color sootTo = Color.gray;
        // making a dozen volumes in the middle of a blast held the game up, so one set always lies ready
        static readonly List<RenderTexture> spare = new List<RenderTexture>(); const int Set = 14;
        static RenderTexture T(int d, RenderTextureFormat f) { for (int i = spare.Count - 1; i >= 0; i--) { var r = spare[i]; if (r == null) { spare.RemoveAt(i); continue; } if (r.width != NX / d || r.format != f) continue; spare.RemoveAt(i); if (!r.IsCreated()) r.Create(); return r; } return Core.T3(NX / d, NY / d, NZ / d, f, TextureWrapMode.Clamp); }
        internal static void Drain() { foreach (var r in spare) if (r != null) { r.Release(); UnityEngine.Object.Destroy(r); } spare.Clear(); }
        internal static void Warm(Core c, Vector3d at) { var b = new Box(c, at, 1, null); b.prev = T(1, RenderTextureFormat.ARGBHalf); b.filling?.Wait(); b.Step(0.02f, Vector3.up, true); b.Free(); }   // at the start of a flight: makes that set and lets the graphics driver prepare the programs
        void Tex(string n, string p, Texture t) => cs.SetTexture(core.k[n], p, t);
        void Go(string n, int d = 1) => cs.Dispatch(core.k[n], (NX / d + 3) / 4, (NY / d + 3) / 4, (NZ / d + 3) / 4);
        public Vector3d Hold(Vector3d local, float m) { Vector3d d = local - Corner; Vector3 s = Size; double x = Vector3d.Dot(d, E), y = Vector3d.Dot(d, U), z = Vector3d.Dot(d, N); return local + E * (Math.Min(Math.Max(x, m), s.x - m) - x) + U * (Math.Min(Math.Max(y, 0), s.y - m) - y) + N * (Math.Min(Math.Max(z, m), s.z - m) - z); }   // the nearest place inside
        public bool Inside(Vector3d local, float margin = 0) { Vector3d d = local - Corner; double x = Vector3d.Dot(d, E), y = Vector3d.Dot(d, U), z = Vector3d.Dot(d, N); Vector3 s = Size; return x > margin && z > margin && y > -cell && x < s.x - margin && z < s.z - margin && y < s.y - margin; }
        // how much smoke is at a place and how it moves (m/s), from the coarse map; false = outside the box or not known yet. After a move to a larger box the old map holds until the next one arrives
        internal bool Smoke(Vector3d l, out float much, out Vector3 v)
        {
            much = 0; v = Vector3.zero; if (map == null || dead) return false; Vector3d d = l - mapAt; float x = (float)Vector3d.Dot(d, E) / mapSide - 0.5f, y = (float)Vector3d.Dot(d, U) / mapSide - 0.5f, z = (float)Vector3d.Dot(d, N) / mapSide - 0.5f; if (x < -0.5f || y < -1.5f || z < -0.5f || x > 15.5f || y > 7.5f || z > 15.5f) return false;
            x = Mathf.Clamp(x, 0, 14.999f); y = Mathf.Clamp(y, 0, 6.999f); z = Mathf.Clamp(z, 0, 14.999f); int a = (int)x, e = (int)y, b = (int)z; float fx = x - a, fy = y - e, fz = z - b; Vector3 s = Vector3.zero;
            for (int k = 0; k < 8; k++) { float w = ((k & 1) > 0 ? fx : 1 - fx) * ((k & 2) > 0 ? fy : 1 - fy) * ((k & 4) > 0 ? fz : 1 - fz); int i = 8 + 4 * (a + (k & 1) + 16 * (e + (k >> 1 & 1) + 8 * (b + (k >> 2 & 1)))); s.x += map[i] * w; s.y += map[i + 1] * w; s.z += map[i + 2] * w; much += map[i + 3] * w; }
            if (float.IsNaN(s.x + s.y + s.z + much)) { much = 0; return false; } v = (Vector3)(E * s.x + U * s.y + N * s.z); return true;
        }
        // the first thick smoke on the way from "from" along d; without any there, the thickest within reach. false = there is none
        internal bool Root(Vector3d from, Vector3 d, float reach, out Vector3d at)
        {
            at = from; float best = 0.10f, much; Vector3 v; for (int i = 0; i <= 8; i++) { Vector3d p = from + (Vector3d)d * (reach * 0.6f * i / 8); if (Smoke(p, out much, out v) && much > best) { if (much > 0.4f) { at = p; return true; } best = much; at = p; } } if (best > 0.10f) return true; if (map == null) return false;
            for (int b = 0; b < 16; b++) for (int e = 0; e < 8; e++) for (int a = 0; a < 16; a++) { much = map[8 + 4 * (a + 16 * (e + 8 * b)) + 3]; if (much <= best) continue; Vector3d p = mapAt + (E * (a + 0.5) + U * (e + 0.5) + N * (b + 0.5)) * mapSide; if ((p - from).magnitude > reach * 1.6f) continue; best = much; at = p; } return best > 0.10f;
        }
        public float High(Vector3d local) => Inside(local) ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(14, 48, (float)Vector3d.Dot(local - at, U))) : 0;
        Task filling; byte[] mask; static readonly System.Collections.Concurrent.ConcurrentBag<byte[]> masks = new System.Collections.Concurrent.ConcurrentBag<byte[]>();
        Vector3d CornerOf(float cell) => at - (E * NX + N * NZ) * (cell * 0.5) - U * drop;
        // once the other thread is done its result goes to the graphics card
        bool Settled() { if (filling == null) return true; if (!filling.IsCompleted) return false; if (filling.IsFaulted) Debug.LogWarning("[Billow] ground: " + filling.Exception); ground.SetPixelData(mask, 0); ground.Apply(false); masks.Add(mask); mask = null; filling = null; return true; }
        void Survey(float cell)   // the shape of the ground, so smoke runs down ramps and round buildings
        {
            Vector3d Corner = CornerOf(cell); Vector3 c = core.World(Corner), e = core.Dir(E), u = core.Dir(U), n = core.Dir(N), s = new Vector3(NX, NY, NZ) * cell; double sea = core.body.ocean ? core.body.Radius : 0;
            var ask = new QueryParameters(1 << 15, false, QueryTriggerInteraction.Ignore, false); var rays = new NativeArray<RaycastCommand>(4096, Allocator.TempJob); var hits = new NativeArray<RaycastHit>(4096, Allocator.TempJob);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) rays[y * 64 + x] = new RaycastCommand(c + e * ((x + 0.5f) / 64 * s.x) + n * ((y + 0.5f) / 64 * s.z) + u * s.y, -u, ask, s.y * 1.5f); RaycastCommand.ScheduleBatch(rays, hits, 128, 1).Complete();
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { Vector3 p = c + e * ((x + 0.5f) / 64 * s.x) + n * ((y + 0.5f) / 64 * s.z); var hit = hits[y * 64 + x]; float v = hit.distance > 0 ? s.y - hit.distance : -5; if (sea > 0) v = Mathf.Max(v, (float)(sea - ((Vector3d)p - core.body.position).magnitude)); h[y * 64 + x] = v; }
            rays.Dispose(); hits.Dispose(); if (vac) Even(); if (!masks.TryTake(out mask)) mask = new byte[NX * NY * NZ]; var to = mask; var tall = (float[])h.Clone(); filling = Task.Run(() => Fill(to, tall, Corner, cell));
        }
        void Fill(byte[] mask, float[] h, Vector3d Corner, float cell)
        {
            var col = new bool[NY]; for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++)
                {
                    bool known = pad != null && pad.Column(Corner + E * ((x + 0.5) * cell) + N * ((z + 0.5) * cell), cell, NY, col); float top = h[z * 64 / NZ * 64 + x * 64 / NX];
                    for (int y = 0; y < NY; y++) mask[(z * NY + y) * NX + x] = (byte)((known ? col[y] : (y + 0.5f) * cell < top) ? 255 : 0);
                }
            // open cells also note which of their neighbours are solid, so the pressure passes need not look each of them up again
            const int DY = NX, DZ = NX * NY; for (int z = 0, i = 0; z < NZ; z++) for (int y = 0; y < NY; y++) for (int x = 0; x < NX; x++, i++)
                    {
                        if (mask[i] == 255) continue; int b = y == 0 ? open ? 0 : 8 : mask[i - DY] == 255 ? 8 : 0; if (x < NX - 1 && mask[i + 1] == 255) b |= 1; if (x > 0 && mask[i - 1] == 255) b |= 2; if (y < NY - 1 && mask[i + DY] == 255) b |= 4; if (z < NZ - 1 && mask[i + DZ] == 255) b |= 16; if (z > 0 && mask[i - DZ] == 255) b |= 32; mask[i] = (byte)b;
                    }
        }
        Texture2D high; static float[] flat = new float[4096], work = new float[4096];
        void Even()   // boulders and debris taken off the ground, then smoothed
        {
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float low = 1e9f; for (int j = -1; j < 2; j++) for (int i = -1; i < 2; i++) low = Mathf.Min(low, h[Mathf.Clamp(y + j, 0, 63) * 64 + Mathf.Clamp(x + i, 0, 63)]); flat[y * 64 + x] = low; }
            for (int k = 0; k < 4; k++) { for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float sum = 0; for (int j = -1; j < 2; j++) for (int i = -1; i < 2; i++) sum += flat[Mathf.Clamp(y + j, 0, 63) * 64 + Mathf.Clamp(x + i, 0, 63)]; work[y * 64 + x] = sum / 9; } var q = flat; flat = work; work = q; }
            if (high == null) high = new Texture2D(64, 64, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; high.SetPixelData(flat, 0); high.Apply(false);
        }
        void Grow(float by)
        {
            float old = cell; Vector3 a = Size; Vector3d c0 = Corner; cell *= by; Vector3d d = c0 - Corner; var off = new Vector4((float)Vector3d.Dot(d, E), (float)Vector3d.Dot(d, U), (float)Vector3d.Dot(d, N), old); cs.SetVector("_N", new Vector4(NX, NY, NZ, cell)); cs.SetVector("_Old", off);
            Tex("Grow", "_Smoke", sA); Tex("Grow", "_Out4", sC); Go("Grow"); Swap(ref sA, ref sC); if (prev == null) prev = T(1, RenderTextureFormat.ARGBHalf); Swap(ref prev, ref sC); prevAt = off; mix = 1; Tex("Grow", "_Smoke", vA); Tex("Grow", "_Out4", vB); Go("Grow"); Swap(ref vA, ref vB); Tex("Grow", "_Smoke", fA); Tex("Grow", "_Out4", fC); Go("Grow"); Swap(ref fA, ref fC); Tex("Grow", "_Smoke", fB); Tex("Grow", "_Out4", fC); Go("Grow"); Swap(ref fB, ref fC); Tex("Grow", "_Smoke", pA); Tex("Grow", "_Out4", pB); Go("Grow"); Swap(ref pA, ref pB); grown++; lastGrow = t;
        }
        static void Swap(ref RenderTexture a, ref RenderTexture b) { var x = a; a = b; b = x; }
        public void Step(float dt, Vector3 sun, bool busy)
        {
            if (!planned && !Settled()) return; t += dt; age += dt; fade = !leaving && fade < 1 && quiet < 1 ? Mathf.Min(1, fade + dt / 3) : fade; if (blast > 0) { sootTo = Color.Lerp(sootTo, Color.Lerp(tint, new Color(0.33f, 0.33f, 0.34f), 0.4f), 1 - Mathf.Exp(-dt / 16)); soot = Color.Lerp(soot, sootTo, 1 - Mathf.Exp(-dt / (blast > 0 ? 4 : 0.8f))); } mix = Mathf.Max(0, mix - dt / 0.4f); quiet = busy ? 0 : quiet + dt; frame++; thinning = 0.045f * Options.clear; if (life > 0 && blast <= 0 && !vac && quiet > 0) { float span = 1.6f * life / Options.clear, x = quiet / span, x0 = Mathf.Max(quiet - dt, 0) / span; thinning = Mathf.Min(Mathf.Log(Mathf.Max(Trail.Stay(x0), 1e-6f) / Mathf.Max(Trail.Stay(x), 1e-6f)) / Mathf.Max(dt, 1e-4f), 3); fade = Mathf.Min(fade, Mathf.Pow(Trail.Stay(x), 1.5f)); /* it is some ten times as deep as the trail: with the same thinning alone it stayed a solid lump until the end */ if (x >= 1) { dead = true; return; } } else if (quiet > 70 / Options.clear || quiet > 12 && mass < 60 * cell * cell * cell) fade -= dt / 8; if (leaving && !(life > 0 && blast <= 0 && !vac)) fade -= dt * Options.clear / 25;   /* the cloud on a launch pad goes with its trail, also when a blast has set it aside */ if (rush) fade -= dt / 0.25f; if (fade <= 0) { dead = true; return; } grain = Mathf.Round(Mathf.Log(cell, 2));
            float was = turnAt; turnAt += dt / Mathf.Lerp(blast > 0 ? Mathf.Lerp(3.2f, 10, Mathf.SmoothStep(0, 1, (still - 0.5f) / 3.5f)) : 3.2f, SlowTurn, Mathf.SmoothStep(0, 1, ((blast > 0 ? Mathf.Max(quiet, still - 9) : quiet) - 1) / 20)); if (was < 0.5f && turnAt >= 0.5f) { gA = grain; seedA = (seedA + 7) % 61; Tex("Clear", "_Out4", fA); Go("Clear"); } if (turnAt >= 1) { turnAt -= 1; gB = grain; seedB = (seedB + 11) % 61; Tex("Clear", "_Out4", fB); Go("Clear"); }
            Vector3 lo = Blow(12), hi = Blow(Size.y * 0.9f);   // wind at the bottom and near the top of the box
            cs.SetVector("_Way", way); cs.SetVector("_Dirt", new Vector4(blast > 0 ? 3 * Mathf.Exp(-age / 3) : 0, dirt, 0, 0)); cs.SetVector("_Old", new Vector4(cool, hi.x, 0, hi.z)); cs.SetVector("_N", new Vector4(NX, NY, NZ, cell)); cs.SetVector("_T", new Vector4(dt, t, fade, 5)); cs.SetVector("_Phys", new Vector4(lift1 * (blast > 0 ? 4.2f * Mathf.Clamp(blast / 7, 1, 4) : 4.2f), bare ? 1.2f : blast > 0 ? 0.12f : 0.35f, (bare ? 0.42f : vac ? 0.022f : blast > 0 ? Mathf.Lerp(0.034f, 0.055f, pale) : thinning / Options.clear) * Options.clear, bare ? 0.9f : blast > 0 ? 0.060f : 0.14f)); cs.SetVector("_Most", new Vector4(low > 0 && !vac ? full : 2.5f, 0, 0, 0)); cs.SetVector("_Low", new Vector4(blast > 0 ? low * 0.35f : low, (blast > 0 ? 0.16f : 1.4f) * low, (blast > 0 ? 0.8f : 1.2f) * low, 0.8f)); cs.SetVector("_Wind", new Vector4(lo.x, 0, lo.z, 0.12f)); cs.SetVector("_Sun", new Vector4(sun.x, sun.y, sun.z, Core.Sigma)); cs.SetVector("_Open", new Vector4(open ? 1 : 0, 0, 0, 0)); cs.SetVector("_Grid", new Vector4(leaving ? 0 : core.jetCount, 1, 0, 1.5f));
            int movers = core.Movers(this, dt); Core.SetMovers(cs, movers); core.SetGusts(cs, this); cs.SetVector("_Earth", new Vector4(earth.r, earth.g, earth.b, sink)); kickLeft -= dt; cs.SetVector("_Fan", new Vector4(fan.x, fan.y, fan.z, vac ? Mathf.Max(speed, 1) : 0)); cs.SetVector("_FanB", new Vector4(ring, leaving ? 0 : rate + (kickLeft > 0 ? kick : 0), gravity, Mathf.Max(1.1f, 1.8f * cell))); cs.SetVector("_FanC", new Vector4(tilt.x, tilt.y, t, seed));
            foreach (string n in new[] { "MoveVel", "Div", "Press", "Project", "Move2", "Fan" }) Tex(n, "_Ground", ground); foreach (string n in new[] { "MoveVel", "Div", "Move2" }) { cs.SetBuffer(core.k[n], "_Jets", core.jets); Tex(n, "_NoiseTex", core.noise); }
            Tex("Move2", "_High", high != null ? high : (Texture)Texture2D.blackTexture); if (vac) { Tex("Fan", "_High", high); Tex("Fan", "_NoiseTex", core.noise); Tex("Fan", "_Out4", vA); Go("Fan"); } else {
            Tex("Curl", "_Vel", vA); Tex("Curl", "_Out4", curl); Go("Curl");
            Tex("MoveVel", "_Vel", vA); Tex("MoveVel", "_Smoke", sA); Tex("MoveVel", "_Aux", curl); Tex("MoveVel", "_Out4", vB); Go("MoveVel");
            Tex("Div", "_Vel", vB); Tex("Div", "_Out1", div); Go("Div"); int passes = Mathf.RoundToInt(Mathf.Lerp(26, 8, Mathf.InverseLerp(2, 8, quiet))); for (int i = 0; i < passes; i++) { Tex("Press", "_Light", pA); Tex("Press", "_Aux", div); Tex("Press", "_Out1", pB); Go("Press"); Swap(ref pA, ref pB); }
            Tex("Project", "_Vel", vB); Tex("Project", "_Light", pA); Tex("Project", "_Out4", vA); Go("Project"); }
            Tex("Move1", "_Vel", vA); Tex("Move1", "_Smoke", sA); Tex("Move1", "_Out4", sB); Go("Move1"); Tex("Move2", "_Vel", vA); Tex("Move2", "_Smoke", sA); Tex("Move2", "_Aux", sB); Tex("Move2", "_Out4", sC); Go("Move2"); Swap(ref sA, ref sC);
            { Tex("Flow", "_Vel", vA); Tex("Flow", "_Aux", fA); Tex("Flow", "_Out4", fC); Go("Flow"); Swap(ref fA, ref fC); Tex("Flow", "_Aux", fB); Tex("Flow", "_Out4", fC); Go("Flow"); Swap(ref fB, ref fC); }
            { cs.SetVector("_Drawn", new Vector4(trueShade ? Cut : -1, 0, 0, 0)); Tex("Shade", "_Smoke", sA); Tex("Shade", "_Out1", lit); Go("Shade", 2); }
            if (!asked && frame % 3 == 0) { asked = true; Vector3d c0 = Corner; float side0 = cell; Tex("Rim", "_Vel", vA); Tex("Rim", "_Smoke", sA); cs.SetBuffer(core.k["Rim"], "_Stats", rim); cs.Dispatch(core.k["Rim"], 1, 1, 1); AsyncGPUReadback.Request(rim, r => { asked = false; if (dead || r.hasError) return; var d = r.GetData<float>(); mass = d[2]; peak = Mathf.Max(peak, mass); if (map == null) map = new float[d.Length]; d.CopyTo(map); mapAt = c0; mapSide = side0 * 8; note = "rim " + d[0].ToString("0.00") + " top " + d[1].ToString("0.00") + " smoke m3 " + d[2].ToString("0") + " bad " + d[3]; if ((d[0] > 0.1f || d[1] > 0.1f) && t - lastGrow > 0.45f && cell < 9 && !vac) want = true; }); }
        }
        Vector3 Blow(float h) { Vector3 w = Weather.Local(at + U * h, core.body.Radius); return new Vector3(Vector3.Dot(w, (Vector3)E), 0, Vector3.Dot(w, (Vector3)N)); }
        public void Fit() { if (dead) return; if (planned) { if (filling != null && !filling.IsCompleted) return; planned = false; Settled(); Grow(1.35f); } else if (want && filling == null) { want = false; planned = true; Survey(cell * 1.35f); } }   // before the jets are placed: growing moves the corner they are measured from
        public Vector3 Turn(Vector3 d) => new Vector3((float)Vector3d.Dot((Vector3d)d, E), (float)Vector3d.Dot((Vector3d)d, U), (float)Vector3d.Dot((Vector3d)d, N));   // a direction, seen from the box
        public Vector3 In(Vector3d local) { Vector3d q = local - Corner; return new Vector3((float)Vector3d.Dot(q, E), (float)Vector3d.Dot(q, U), (float)Vector3d.Dot(q, N)); }
        // what the ground here gives, gliding when a craft moves over to other ground
        // two clouds that touch take on some of each other's colour, the smaller one more (user, 2026-12-24)
        internal static void Blend(Box a, Box b, float dt)
        {
            if (a.dead || b.dead || a.blast <= 0 && b.blast <= 0 || a.vac != b.vac) return; float ra = Mathf.Max(a.blast, a.Size.x * 0.3f), rb = Mathf.Max(b.blast, b.Size.x * 0.3f), over = Mathf.Clamp01(1.2f - (float)(a.at - b.at).magnitude / (ra + rb)); if (over <= 0) return;
            float k = (1 - Mathf.Exp(-0.35f * dt)) * over, ma = Mathf.Max(a.mass, 1), mb = Mathf.Max(b.mass, 1), ka = k * mb / (ma + mb), kb = k * ma / (ma + mb); Color s = a.soot, t = a.sootTo, u = a.tint, e = a.earth; a.soot = Color.Lerp(s, b.soot, ka); a.sootTo = Color.Lerp(t, b.sootTo, ka); a.tint = Color.Lerp(u, b.tint, ka); a.earth = Color.Lerp(e, b.earth, ka); b.soot = Color.Lerp(b.soot, s, kb); b.sootTo = Color.Lerp(b.sootTo, t, kb); b.tint = Color.Lerp(b.tint, u, kb); b.earth = Color.Lerp(b.earth, e, kb);
        }
        public void Soiled(Soil s, float g) { earth = Color.Lerp(earth, Core.deepDust ? Core.Thick(s.colour) * 0.34f : s.colour, age < 0.1f ? 1 : g); }
        // a jet or a blast throws dust outwards from here
        public void Throw(Vector3d local, Vector3 normal, float from, float fast, float g) { fan = In(local); Vector3 n = new Vector3(Vector3.Dot(normal, (Vector3)E), Vector3.Dot(normal, (Vector3)U), Vector3.Dot(normal, (Vector3)N)); tilt = new Vector2(-n.x, -n.z) / Mathf.Max(n.y, 0.5f); ring = Mathf.Max(from, cell * 2); speed = fast; gravity = g; }
        internal float brew;   // 0 to 1: how much of this ground cloud is the smoke of solid boosters. Then its soil is shown as pale as fine dust in smoke is, not as dark as the ground
        internal Color Soil => Color.Lerp(earth, Core.Dirt(this), brew);
        bool want, planned; public bool leaving, rush;   // rush: makes room for a large blast
        public void Free() { dead = true; foreach (var r in new[] { fA, fB, fC, prev, vA, vB, sA, sB, sC, curl, div, pA, pB, lit }) if (r != null) { if (spare.Count < Set) spare.Add(r); else { r.Release(); UnityEngine.Object.Destroy(r); } } rim.Release(); UnityEngine.Object.Destroy(ground); if (high != null) UnityEngine.Object.Destroy(high); }
    }
}
