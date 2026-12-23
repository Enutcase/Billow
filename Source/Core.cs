using System; using System.IO; using System.Linq; using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering;
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")] [assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")] [assembly: KSPAssembly("Billow", 1, 2, 0)]
namespace Billow
{
    [KSPAddon(KSPAddon.Startup.Flight, false)] [DefaultExecutionOrder(9000)]
    public partial class Core : MonoBehaviour
    {
        internal const float Sigma = 0.42f; const int MaxNodes = 1600;
        internal static Core me; internal static bool Working => me != null && me.cs != null && Options.on; static ComputeShader loaded; static string folder;
        internal ComputeShader cs; internal readonly Dictionary<string, int> k = new Dictionary<string, int>(); internal RenderTexture noise, lobes; internal ComputeBuffer jets, nodes, nodeL, tiles, twin, tally; internal bool hide; internal int PictureW, PictureH; internal int Pieces => nodeCount; internal double cpu; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch(); internal int jetCount; internal CelestialBody body; internal Box box; internal readonly List<Trail> trails = new List<Trail>();
        CommandBuffer cb; Camera cam, hung; Light sun; Vector3d bx, by, bz, origin; Vector3d fE, fU, fN, fAt; Vector3d nE, nU, nN, nAt; bool held;   // the detail of the trails is tied to these axes for as long as there are trails: with those of the box all of it jumped whenever a new cloud began
        static readonly Vector3d[] skew = { new Vector3d(-0.2567006, 0.3707441, 0.8925545), new Vector3d(0.2862859, 0.9112235, -0.2961623), new Vector3d(-0.9231171, 0.1795008, -0.3400505) };   // the noise repeats along its own axes, so a straight trail must not run along one of them
        bool framed; int turn, nodeCount, tileW, tileH; readonly Vector4[] tw2 = new Vector4[(MaxNodes + 2) * 3], nd = new Vector4[(MaxNodes + 2) * 3], jd = new Vector4[64]; double clock; public string note = "";
        class Gun { public Vector3 pos, dir; public float r0, mdot, thrust; public Fuel fuel; public uint id; public Part part; }
        readonly List<Gun> guns = new List<Gun>(); readonly Dictionary<Vessel, KeyValuePair<int, List<ModuleEngines>>> engines = new Dictionary<Vessel, KeyValuePair<int, List<ModuleEngines>>>(); readonly List<List<Gun>> groups = new List<List<Gun>>();
        internal static RenderTexture T3(int x, int y, int z, RenderTextureFormat f, TextureWrapMode w) { var r = new RenderTexture(x, y, 0, f, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = z, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = w, useMipMap = false }; r.Create(); return r; }
        void Awake() { me = this; Options.Load(); }
        void Start()
        {
            LeakLinks(true);
            try
            {
                if (loaded == null) { folder = KSPUtil.ApplicationRootPath + "GameData/Billow/"; var b = AssetBundle.LoadFromFile(folder + "Shaders/billow.bundle"); if (b == null) throw new Exception("shader file missing"); loaded = b.LoadAllAssets<ComputeShader>()[0]; b.Unload(false); }
                Ready(loaded);
            }
            catch (Exception e) { Debug.LogError("[Billow] cannot start: " + e); cs = null; }
        }
        internal void Ready(ComputeShader c)
        {
            if (!SystemInfo.supportsComputeShaders) throw new Exception("no compute shaders on this graphics card");
            foreach (string n in "Noise Lobes Clear Curl Fan MoveVel Div Flow Press Project Move1 Move2 Grow Rim Shade NodeLight Bin SunMap March Lay".Split(' ')) { k[n] = c.FindKernel(n); if (!c.IsSupported(k[n])) throw new Exception("kernel " + n + " not supported"); }
            noise = new RenderTexture(64, 64, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = 64, enableRandomWrite = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, useMipMap = true, autoGenerateMips = false }; noise.Create(); c.SetTexture(k["Noise"], "_Out1", noise); c.Dispatch(k["Noise"], 16, 16, 16); noise.GenerateMips(); lobes = new RenderTexture(noise.descriptor) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat }; lobes.Create(); c.SetTexture(k["Lobes"], "_Out1", lobes); c.Dispatch(k["Lobes"], 16, 16, 16); lobes.GenerateMips();
            jets = new ComputeBuffer(64, 16); nodes = new ComputeBuffer(nd.Length, 16); nodeL = new ComputeBuffer(MaxNodes + 2, 16); twin = new ComputeBuffer(tw2.Length, 16); tally = new ComputeBuffer(4, 4); sun = Sun.Instance.GetComponent<Light>(); body = FlightGlobals.currentMainBody; Hooks.Apply(); cs = c; Camera.onPreCull += Pre; Debug.Log("[Billow] ready");
        }
        void OnDestroy()
        {
            LeakLinks(false); Camera.onPreCull -= Pre; if (me == this || me == null) StockSmoke.Restore(); if (hung != null && cb != null) hung.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, cb); cb?.Release(); box?.Free(); gone?.Free(); gone = null; Box.Drain(); Crash.Clear(); if (noise != null) noise.Release(); if (lobes != null) lobes.Release(); if (map != null) map.Release(); jets?.Release(); nodes?.Release(); nodeL?.Release(); twin?.Release(); tally?.Release(); tiles?.Release(); Hooks.wakes.Clear(); if (me == this) me = null;
        }
        // planet frame <-> world (the world origin jumps, the planet frame does not)
        internal void Basis() { origin = body.position; bx = body.GetSurfaceNVector(0, 0); by = body.GetSurfaceNVector(0, 90); bz = body.GetSurfaceNVector(90, 0); }
        internal Vector3d Local(Vector3d w) { w -= origin; return new Vector3d(Vector3d.Dot(w, bx), Vector3d.Dot(w, by), Vector3d.Dot(w, bz)); }
        internal Vector3 LocalDir(Vector3d w) => new Vector3((float)Vector3d.Dot(w, bx), (float)Vector3d.Dot(w, by), (float)Vector3d.Dot(w, bz));
        internal Vector3d World(Vector3d l) => origin + bx * l.x + by * l.y + bz * l.z; internal Vector3 Dir(Vector3d l) => bx * l.x + by * l.y + bz * l.z;
        Vector3 F(Vector3d l) => new Vector3((float)Vector3d.Dot(l, fE), (float)Vector3d.Dot(l, fU), (float)Vector3d.Dot(l, fN));   // planet frame -> picture frame
        Vector3 SunLocal => LocalDir(-(Vector3d)sun.transform.forward);

        void Gather()
        {
            guns.Clear(); groups.Clear(); var vs = FlightGlobals.VesselsLoaded;
            foreach (var v in vs)
            {
                if (v == null || v.parts == null) continue; KeyValuePair<int, List<ModuleEngines>> e; if (!engines.TryGetValue(v, out e) || e.Key != v.parts.Count) { var l = new List<ModuleEngines>(); foreach (var p in v.parts) l.AddRange(p.FindModulesImplementing<ModuleEngines>()); engines[v] = e = new KeyValuePair<int, List<ModuleEngines>>(v.parts.Count, l); }
                int first = groups.Count;
                foreach (var m in e.Value)
                {
                    if (m == null || !m.EngineIgnited || m.finalThrust < 0.5f || m.realIsp < 1 || m.thrustTransforms == null || m.thrustTransforms.Count == 0) continue; Fuel f = Fuel.Of(m); if (f == null) continue;
                    Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var t in m.thrustTransforms) { p += t.position; d += t.forward; } int c = m.thrustTransforms.Count; float th = m.finalThrust * 1000;
                    var g = new Gun { pos = p / c, dir = d.normalized, thrust = th, mdot = th / (m.realIsp * 9.80665f), r0 = Mathf.Sqrt(th / 1.6e6f), fuel = f, id = m.part.persistentId, part = m.part }; guns.Add(g);
                    // nozzles of one fuel that sit close together make one plume
                    List<Gun> home = null; for (int i = first; i < groups.Count && home == null; i++) if (groups[i][0].fuel == f && Vector3.Dot(groups[i][0].dir, g.dir) > 0.8f) foreach (var o in groups[i]) if (Vector3.ProjectOnPlane(o.pos - g.pos, g.dir).magnitude < 2.6f + 3 * (o.r0 + g.r0)) { home = groups[i]; break; }
                    if (home == null) groups.Add(home = new List<Gun>()); home.Add(g);
                }
            }
        }
        Trail Find(string kind, IEnumerable<uint> ids) { foreach (var t in trails) if (t.kind == kind && t.live && t.lastSeen < Time.time + 1 && t.ids.Overlaps(ids)) return t; var n = new Trail { kind = kind }; trails.Add(n); return n; }
        readonly List<Heart> hearts = new List<Heart>(); internal void Moved(Box a, Box b) { foreach (var h in hearts) if (h.box == a) h.box = b; }
        // how far the camera moves past things in a thirtieth of a second. A camera that stands still or drifts gives nothing, a jump to another view does not count
        Vector3d eyeWas; Vector3 eyeVel; float eyeTime = -1;
        float Hurry(Vector3d eye) { float dt = Time.time - eyeTime; if (dt > 0) { Vector3 v = (Vector3)((eye - eyeWas) / Mathf.Max(dt, 1e-3f)); if (eyeTime >= 0 && dt < 0.5f && v.magnitude < 6000) eyeVel = Vector3.Lerp(eyeVel, v, 1 - Mathf.Exp(-dt / 0.2f)); eyeWas = eye; eyeTime = Time.time; } return Past(Vector3.zero); }
        float Past(Vector3 vel) { return Options.hurry ? Mathf.Max((eyeVel - vel).magnitude - 60, 0) / 30 : 0; }
        void Beat(float dt)
        {
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i]; h.at += (Vector3d)h.ride * dt; h.ride *= Mathf.Exp(-dt / h.stop); var b = h.box; if (h.loose) { bool on = Time.time - h.born < 3; foreach (var t in trails) if (t.heart == h) { on = true; break; } if (!on) hearts.RemoveAt(i); continue; } if (b == null) { h.box = b = box; continue; } bool used = false; foreach (var t in trails) if (t.heart == h) { used = true; break; } if (!used && b.dead) { hearts.RemoveAt(i); continue; }
                if (b.dead) { h.left = Mathf.MoveTowards(h.left, 0, dt / 3); continue; } { h.left = Mathf.MoveTowards(h.left, b.fade * Mathf.SmoothStep(0, 1, b.mass / Mathf.Max(b.peak, 1) / 0.3f), dt / 2); }
            }
        }
        readonly HashSet<Trail> fed = new HashSet<Trail>();
        void Feed(Trail t, Vector3 pos, Vector3 vel, Vector3 jet, float r0, float momentum, float soot, float wet, float sootLife, float wetLife, float glow, Color ash, float shine, IEnumerable<uint> ids, float dim = 1, float bell = 0, float room = 0, Vector3 split = default(Vector3), float cond = 0, float gap = 0, float coil = 0, Color dye = default(Color), float rate = 0, float cool = 12, float carry = 0.03f, float apart = 0.035f, bool whole = false, Heart heart = null)   // room: how far the exhaust may shoot out, 0 = it does not
        {
            if (Sea > 0 && Local(pos).magnitude < Sea - 0.4) return;   // under water nothing smokes
            fed.Add(t); t.ids.Clear(); t.ids.UnionWith(ids); Vector3d l = Local(pos); double alt = l.magnitude - body.Radius; double rho = Math.Max(body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), 2e-5); float u = vel.magnitude;
            t.heart = heart; float reach = heart != null ? (float)(l - heart.at).magnitude / (1.6f * Mathf.Max(heart.r, 1)) : 0; var q = new Node { tie = heart != null && (heart.box != null || heart.loose) ? Mathf.Exp(-0.7f * reach * reach) : 0, pos = l, vel = LocalDir(vel * (carry > 0.03f ? Mathf.Min(carry, 22 / Mathf.Max(u, 1)) : carry) + jet * 25 * (1 - Mathf.Clamp01(u / 500))), r0 = r0, grow = 0.46f * Mathf.Pow((float)(momentum / rho), 1f / 3), soot = soot * Options.density, wet = wet * Options.density, sootLife = sootLife, wetLife = wetLife, glow = glow, cool = cool, shine = shine, dim = dim, bell = bell, ash = ash, show = !whole && box != null && Options.pad ? 1 - box.High(l) : 1 };
            if (heart != null && q.tie > 0.05f) { float wide = r0 + 0.10f * Mathf.Min(heart.r, 60) * q.tie * q.tie * q.tie; q.soot *= Mathf.Pow(wide / Mathf.Max(r0, 0.05f), 1.1f); q.r0 = wide; q.ash = Color.Lerp(ash, heart.ash, q.tie); }   // the foot of a trail is a tongue of the cloud itself: broad where it leaves it, then drawn out thin
            q.vel *= 1 - q.tie; q.sootLife *= 1 + 2.2f * q.tie;   // near the cloud a trail lasts as long as the cloud
            if (room > 0) { q.far = 3.77f * q.grow; q.jet = LocalDir((Vector3d)jet) * room; q.pace = Mathf.Max(u, 45); }
            if (coil > 0.001f) { t.turn += rate * Mathf.Min(Time.deltaTime, 0.25f); q.coil = coil; q.run = LocalDir((Vector3d)vel) / Mathf.Max(u, 1); } q.turn = t.turn;
            if (cond > 0) { q.wetLife *= 2.2f; q.cond = cond; q.gap = gap; q.dye = dye; q.split = LocalDir((Vector3d)split); q.run = LocalDir((Vector3d)vel) / Mathf.Max(u, 1); } float later = r0 + q.grow * 0.8f; t.Put(q, true, Mathf.Max(1.5f, Mathf.Max(u * (cond > 0 ? 0.06f : apart), Mathf.Min(later * 0.45f, 60))));
        }
        void FixedUpdate() { if (Working) LeakPush(); }
        void Update() { try { Crash.Tick(); } catch (Exception e) { Debug.LogWarning("[Billow] crash: " + e); } }
        void LateUpdate() { watch.Restart(); try { Tick(); StockSmoke.Tick(); } finally { cpu = watch.Elapsed.TotalMilliseconds; } }   // cpu: what this frame has cost the processor so far; Pre adds its share
        void Tick()
        {
            Camera.onPreCull -= Pre; Camera.onPreCull += Pre;   // last in line, after anything that shakes the camera
            if (Input.GetKeyDown(KeyCode.F9) && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))) { Options.on = !Options.on; ScreenMessages.PostScreenMessage("Billow smoke " + (Options.on ? "on" : "off"), 2); if (!Options.on) Wipe(); Options.Save(); }
            if (!Working) return; if (FlightGlobals.currentMainBody != body) { Wipe(); body = FlightGlobals.currentMainBody; } if (body == null) return; if (TimeWarp.CurrentRate > 4.5f && TimeWarp.WarpMode == TimeWarp.Modes.HIGH) { Wipe(); return; }
            float dt = Time.deltaTime; Basis(); if (!warm && FlightGlobals.ActiveVessel != null) { warm = true; Vector3 w0 = FlightGlobals.ActiveVessel.CoMD; Box.Warm(this, Local(w0)); Ground.Under(body, w0, (w0 - (Vector3)origin).normalized, null); } if (dt <= 0) return; dt = Mathf.Min(dt, 0.25f); clock += dt; turn = (turn + 1) & 7; guns.Clear(); jetCount = 0;
            if (leaks.Count > 0) Leaking(dt); Hooks.FarBlasts(); if (Options.engines) Gather(); Pad(dt); if (Options.engines && body.atmosphere) foreach (var g in groups) Engine(g);
            nears.Clear(); if (Options.air && body.atmosphere) Entry();
            Weather.Refresh(this, body);
            Sound.Tick(this); if (dt > 0) { Chunks(dt); Fly(dt); if (Options.dust) Treads(dt); if (Options.engines) Shove(dt); Wakes(dt); }
            Beat(dt); foreach (var t in trails) { if (!fed.Contains(t)) t.Put(t.head, false, 0); Trail.Sea = Sea; t.Step(dt, turn, body.Radius, clock); } fed.Clear(); trails.RemoveAll(t => !t.live && t.n.Count == 0); Sweep(); Trim();
        }
        // the gas swells until its push matches the air around it: radius = sqrt(share of thrust / (pi x pressure)), a needle at the pad, a wide bell near space
        static float Bell(float thrust, double pa) => Mathf.Min(Mathf.Sqrt(0.55f * thrust / Mathf.PI * Mathf.Max((float)(1 / Math.Max(pa, 0.5) - 1 / 101325.0), 0)), 260);
        // a running engine blows away the smoke another stage left behind it
        void Shove(float dt)
        {
            foreach (var g in groups)
            {
                float th = g.Sum(x => x.thrust); if (th < 5000) continue; Vector3d at = Local(g[0].pos); Vector3 d = LocalDir((Vector3d)g[0].dir); float wide = Bell(th, body.GetPressure(at.magnitude - body.Radius) * 1000) + 2, reach = Mathf.Min(8 * wide + 0.05f * Mathf.Sqrt(th), 900);
                foreach (var t in trails)
                {
                    if (t.n.Count == 0 || g.Any(x => t.ids.Contains(x.id)) || (t.n[t.n.Count - 1].pos - at).magnitude > reach + 600) continue;
                    for (int i = t.n.Count - 1; i >= 0 && i > t.n.Count - 60; i--)
                    {
                        var q = t.n[i]; Vector3 v = (Vector3)(q.pos - at); float s = Vector3.Dot(v, d); if (s < 0 || s > reach) continue; Vector3 side = v - d * s; float m = side.magnitude, lim = wide * 0.6f + 0.35f * s; if (m > lim) continue; float k = (1 - m / lim) * (1 - s / reach); q.vel += (d * 0.7f + side / Mathf.Max(m, 0.1f)) * (600 * k * dt); q.vel = Vector3.ClampMagnitude(q.vel, 350); t.n[i] = q;
                    }
                }
            }
        }
        // over the ground, from the part itself: a stage that has just come loose still reports 0 for its craft, and its smoke would pile up in one spot
        Vector3 Speed(Part p)
        {
            if (p == null || p.vessel == null) return Vector3.zero; if (p.vessel.packed || p.rb == null) return p.vessel.srf_velocity;
            Vector3d v = (Vector3d)p.rb.velocity + Krakensbane.GetFrameVelocity(); return Planetarium.FrameIsRotating() ? (Vector3)v : (Vector3)(v - body.getRFrmVel(p.transform.position));
        }
        // an engine near its heat limit burns its own copper lining: the exhaust goes green
        static Color Dying(List<Gun> g, Color ash) { float hot = 0; foreach (var x in g) if (x.part != null) hot = Mathf.Max(hot, (float)Math.Max(x.part.temperature / x.part.maxTemp, x.part.skinTemperature / x.part.skinMaxTemp)); return Color.Lerp(ash, new Color(0.35f, 0.85f, 0.55f), Rules.dying * Mathf.InverseLerp(0.85f, 0.98f, hot)); }
        internal bool Burning(string fuel) { foreach (var g in groups) if (g[0].fuel.name == fuel) return true; return false; }
        internal void Drop(string fuel) { trails.RemoveAll(t => t.kind == fuel); }   // its trails, when the player switches them off
        void Engine(List<Gun> g)
        {
            Fuel f = g[0].fuel; if (Options.noTrail.Contains(f.name)) return; float th = 0, md = 0; Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var x in g) { th += x.thrust; md += x.mdot; p += x.pos * x.thrust; d += x.dir * x.thrust; } p /= th; d = d.normalized; float r = 0; foreach (var x in g) r = Mathf.Max(r, Vector3.ProjectOnPlane(x.pos - p, d).magnitude + x.r0);
            double alt = (p - (Vector3)origin).magnitude - body.Radius; if (alt > body.atmosphereDepth) return; Vector3d wp = p; Vector3 vel = Speed(g[0].part);
            float u = Mathf.Sqrt(vel.sqrMagnitude + 45 * 45); double pa = body.GetPressure(alt) * 1000, temp = body.GetTemperature(alt); float ice = f.Ice(pa, temp), left = Options.Left(pa / 101325); if (left < 0.002f) return;   // almost no air: nothing holds the smoke together, only the flame is left
            float damp = Mathf.InverseLerp(5000, 11000, (float)pa) * Mathf.InverseLerp(52000, 34000, (float)pa); float wet = md * f.water * 9 * Mathf.Pow(75f / 9, ice) * Mathf.Lerp(1, 3.2f, Mathf.InverseLerp(3.7f, 1.7f, Mathf.Log10((float)Math.Max(pa, 1)))) / u, wl = 0.9f * Mathf.Pow(Mathf.Lerp(9, 95, damp) / 0.9f, ice); float burn = f.name == "solid" ? 1 : Mathf.Lerp(2.4f, 1, (float)pa / 40000);   // thin air: less of the soot burns off
            float room = 600, down = -Vector3.Dot(d, (p - (Vector3)origin).normalized); var home = g[0].part != null ? g[0].part.vessel : null; if (down > 0.05f && home != null && home.heightFromTerrain >= 0) room = Mathf.Clamp(home.heightFromTerrain / down * 0.9f, 0.5f, 600);   // not into the ground
            float spin = home != null && !home.packed && home.rootPart != null && home.rootPart.rb != null ? Vector3.Dot(home.rootPart.rb.angularVelocity, d) : 0, twist = Rules.Coil(spin);
            Feed(Find(f.name, g.Select(x => x.id)), p + d * (r * 0.6f), vel, d, r, th / u, md * f.soot * burn / u * left, wet * left, f.sootLife, wl, f.glow, Dying(g, f.ash), 0, g.Select(x => x.id), 1, Bell(th, pa), room, default(Vector3), 0, 0, twist * Rules.exhaust, default(Color), Rules.Rate(spin, u));
        }
        public static string airNote = ""; public static string windNote => Weather.note;
        void Trim()   // keep within what the graphics card is given
        {
            int all = trails.Sum(t => t.n.Count + 1); if (all > MaxNodes * 3 / 4 && Time.frameCount % 6 == 0) { var big = trails.OrderByDescending(t => t.n.Count).First(); int cut = Mathf.Max(2, big.n.Count / 30); for (int i = big.n.Count * 2 / 3; i > 1 && cut > 0; i -= 3) if (big.Drop(i)) cut--; }
            int guard = 0; while (all > MaxNodes * 2 && guard++ < 400) { var big = trails.OrderByDescending(t => t.n.Count).First(); int cut = Mathf.Max(1, big.n.Count / 12); big.n.RemoveRange(0, Mathf.Min(cut, big.n.Count)); all = trails.Sum(t => t.n.Count + 1); }   // only if everything else failed
        }
        // smoke that is no longer simulated in detail: it stays on screen and thins out over 12 s instead of vanishing
        bool warm, painted; /* the first picture of a flight is drawn even if it is empty: the graphics driver takes a tenth of a second for it */ Box gone; ComputeBuffer noTiles; internal void Retire() { if (box != null && !box.dead) { gone?.Free(); gone = box; gone.leaving = true; } else box?.Free(); box = null; }
        void Pad(float dt)
        {
            AgeShocks(dt); AgeFilm(dt); AgeSplash(dt); if (gone != null && dt > 0) { gone.Fit(); Vector3 s0 = SunLocal; gone.Step(Mathf.Min(dt, 0.05f),  new Vector3((float)Vector3d.Dot(s0, gone.E), (float)Vector3d.Dot(s0, gone.U), (float)Vector3d.Dot(s0, gone.N)), false); if (gone.dead) { gone.Free(); gone = null; } }
            float best = 0, vent = 0, all = 0; Vector3 mid = Vector3.zero; float lift = 0, down = 0; Soil soil = default(Soil); Vector3 slope = Vector3.up; double altC = cam != null ? (Local(cam.transform.position).magnitude - body.Radius) : 0; Vector3 spot = Vector3.zero, up = Vector3.up; float reach0 = 0;
            if ((body.atmosphere || Options.dust) && Options.pad && Options.engines) foreach (var g in groups)
                {
                    float th = g.Sum(x => x.thrust), reach = 4 + 0.06f * Mathf.Sqrt(th); if (th < (Options.dust ? 1200 : 15000)) continue; Vector3 p = Vector3.zero, d = g[0].dir; foreach (var x in g) p += x.pos * x.thrust; p /= th; up = (p - (Vector3)origin).normalized; if (Vector3.Dot(d, up) > -0.3f) continue; RaycastHit hit; float sea = body.ocean ? (float)((p - (Vector3)origin).magnitude - body.Radius) : 1e9f; double high = (p - (Vector3)origin).magnitude - body.Radius; float thick = body.atmosphere ? (float)body.GetDensity(body.GetPressure(high), body.GetTemperature(high)) / 1.2f : 0; bool bare = thick < 0.008f; float dig = !Options.dust ? 0 : bare ? Mathf.Clamp(8 * Mathf.Sqrt(th / 1000), 10, 110) : Mathf.Min(3.5f * Mathf.Sqrt(th / Mathf.Max(thick, 0.02f)) / 30, 4.5f * Mathf.Sqrt(th / 1000)), look = bare ? dig : Mathf.Max(reach, dig);   // how far down its breath still lifts soil
                    bool land = Physics.Raycast(p, d, out hit, look, 1 << 15, QueryTriggerInteraction.Ignore);
                    float far = land ? hit.distance : 1e9f; bool water = sea > 0 && sea < far && sea < reach; if (water) far = sea; if (far > look) continue; bool onPad = land && !water && Launch(hit.collider); Soil under = default(Soil); float raise = 0; if (land && !water && !onPad && Options.dust) { under = Ground.Under(body, hit.point, hit.normal, hit.collider); raise = bare ? under.loose * Mathf.Pow(1 - far / look, 1.3f) : Ground.Lift(ref under, Ground.Gust(th, far, thick)); } if (raise < 0.015f && (far > reach || th < 15000 || bare)) continue; vent = Mathf.Max(vent, Mathf.Clamp01(1.25f * (1 - far / reach)) * Mathf.Clamp01(th / 350000 + 0.2f)); if (!onPad && !water && land) { float wt = th * raise; all += wt; mid += (p + d * far) * wt; } if (th > best) { best = th; spot = p + d * far; reach0 = reach; wetPad = water ? 1 : onPad ? 2 : 0; padHit = hit.collider; lift = raise; soil = under; down = far; slope = hit.normal; airless = bare; digs = dig; thickNow = thick; }
                }
            bool away = box != null && !box.Inside(Local(spot), box.cell * 12), start = away && wetPad == 2 && box.pad == null;   // an engine lighting on a launch pad does not wait for a blast somewhere else
            if (best > 0 && (start || !(box != null && box.blast > 0 && box.age < 20) && (box == null || box.dead || away && box.quiet > 3))) { Retire(); box = new Box(this, Local(spot), wetPad == 2 ? Mathf.Clamp(reach0 / 45, 0.6f, 1.5f) : airless ? Mathf.Clamp(digs * 1.7f / 64, 0.6f, 1.4f) : Mathf.Clamp(reach0 / 54, best < 60000 ? 0.3f : 0.5f, 1.05f), wetPad == 2 ? padHit : null, airless && wetPad == 0); if (wetPad == 0 && Options.dust) box.earth = soil.colour; }
            if (box == null) return; if (dt > 0) box.Fit(); Vector3d corner = box.Corner; bool busy = false; jetCount = 0; Vector3 c = Vector3.zero; if (best > 0 && wetPad == 0 && Options.dust && box.Inside(Local(spot))) { box.Soiled(soil, 1 - Mathf.Exp(-dt / 0.6f)); if (box.vac) box.Throw(Local(all > 0 && (mid / all - spot).sqrMagnitude < 400 ? mid / all : spot), LocalDir((Vector3d)slope), 1.2f + 0.16f * down + 0.004f * Mathf.Sqrt(best), Mathf.Clamp(26 + 0.05f * Mathf.Sqrt(best), 28, 70), (float)(body.GeeASL * 9.80665)); } else lift = 0; box.rate = box.vac ? 130 * lift : 0; box.sink = box.vac || !body.atmosphere ? 0 : Mathf.Clamp01(1 - Mathf.Pow(Mathf.Clamp01(thickNow > 0 ? thickNow : 1), 0.3f)); groundNote = (best > 0 ? soil.name + " lift " + lift.ToString("0.00") + " at " + down.ToString("0") + " m" : "off") + (box.vac ? " no air" : " sink " + box.sink.ToString("0.00")); IEnumerable<Gun> src = guns; if (guns.Count > 8) src = groups.Select(g => { float th = g.Sum(x => x.thrust); Vector3 p = Vector3.zero; foreach (var x in g) p += x.pos * x.thrust; return new Gun { pos = p / th, dir = g[0].dir, thrust = th, mdot = g.Sum(x => x.mdot), r0 = Mathf.Sqrt(th / 1.6e6f) * 1.4f, fuel = g[0].fuel }; });
            if (best > 0 && box.blast <= 0) box.full = wetPad == 0 ? 0.6f : 2.5f; float whole = guns.Sum(x => x.thrust);
            foreach (var g in src.OrderByDescending(x => x.thrust).Take(8))
            {
                Vector3d l = Local(g.pos); float near = Mathf.InverseLerp(box.Size.x + 200, box.Size.x + 60, (float)(l - box.at).magnitude); float reach = 4 + 0.06f * Mathf.Sqrt(Mathf.Max(g.thrust, whole * 0.6f)); if (wetPad == 0 && lift > 0) reach = Mathf.Max(reach, down * 1.3f); Vector3d q = l - corner; float wide = g.r0 + 0.06f * reach, vol = Mathf.PI * wide * wide * reach; float pow = Mathf.Clamp01(g.thrust / 180000 + 0.25f);
                float soot = Mathf.Min(g.mdot * g.fuel.soot / (Sigma * vol), 11); float steam = (wetPad == 2 ? 5.5f : wetPad == 1 ? 6 : 0.4f) * pow + (wetPad == 0 ? 3 * soil.frost * lift : 0), dust = wetPad == 0 ? (box.vac ? 5 : 3.1f) * lift : wetPad == 2 ? 0.25f * pow : 0; if (box.Inside(l + (Vector3d)LocalDir(g.dir) * reach * 0.5)) busy = true;
                SetJet(jetCount++, new Vector3((float)Vector3d.Dot(q, box.E), (float)Vector3d.Dot(q, box.U), (float)Vector3d.Dot(q, box.N)), Into(box, g.dir), g, reach, soot * near, steam * near, dust * near); if (g.fuel.soot > 0 && near > 0) box.soot = g.fuel.ash;
            }
            if (box.pad != null && vent > 0.02f && guns.Count > 0) foreach (var m in box.pad.Mouths())
                {
                    if (jetCount >= 14) break; Vector3d q = m.at - corner; Vector3 p = new Vector3((float)Vector3d.Dot(q, box.E), (float)Vector3d.Dot(q, box.U), (float)Vector3d.Dot(q, box.N)), d = new Vector3((float)Vector3d.Dot(m.dir, box.E), (float)Vector3d.Dot(m.dir, box.U), (float)Vector3d.Dot(m.dir, box.N)); float surge = vent * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5, jetCount * 3.7f)); int j = jetCount++ * 4; Color f = guns[0].fuel.flame * (0.5f * vent);
                    jd[j] = new Vector4(p.x, p.y, p.z, m.wide); jd[j + 1] = new Vector4(d.x, d.y, d.z, 16 + 44 * vent); jd[j + 2] = new Vector4(100 * surge, -16 * surge, 0, 0); jd[j + 3] = new Vector4(f.r, f.g, f.b, 7);
                }
            bool stirred2 = busy; foreach (var bm in booms) if (bm.age < 1.2f) stirred2 = true; box.still = stirred2 ? 0 : box.still + dt; if (Bursts(corner, dt) > 0) busy = true; jets.SetData(jd); if (dt > 0) { Vector3 s = SunLocal; box.Step(Mathf.Min(dt, 0.05f),  new Vector3((float)Vector3d.Dot(s, box.E), (float)Vector3d.Dot(s, box.U), (float)Vector3d.Dot(s, box.N)), busy); }
            if (box.dead || cam != null && ((Vector3d)cam.transform.position - World(box.at)).magnitude > 40000) { box.Free(); box = null; }
        }
        int wetPad; Collider padHit; bool airless; float digs, thickNow = 1; public static string groundNote = ""; static bool Launch(Collider c) { for (var t = c.transform; t != null; t = t.parent) { string n = t.name; if (n.IndexOf("launchpad", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("LaunchPad", StringComparison.OrdinalIgnoreCase) >= 0) return true; } return false; }
        Vector3 Into(Box b, Vector3 world) { Vector3d l = (Vector3d)LocalDir(world); return new Vector3((float)Vector3d.Dot(l, b.E), (float)Vector3d.Dot(l, b.U), (float)Vector3d.Dot(l, b.N)); }
        // bright smoke round a flame goes nearly white in real footage, not orange: many bounces and an over-bright picture
        static Color Whiter(Color c) { float m = c.grayscale * 1.05f; return Color.Lerp(c, new Color(m, m, m), 0.5f); }
        void SetJet(int i, Vector3 p, Vector3 d, Gun g, float reach, float soot, float steam, float dust)
        {
            float flick = 0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 11, i * 7.3f), lamp = 6 + 0.018f * Mathf.Sqrt(g.thrust); float thin = Mathf.Lerp(0.3f, 1, Mathf.Sqrt(Mathf.Clamp01((float)(body.GetPressure((g.pos - (Vector3)origin).magnitude - body.Radius) / 101.3)))); Color c = Whiter(g.fuel.flame) * flick * thin * Mathf.Clamp01(g.thrust / 60000); jd[i * 4] = new Vector4(p.x, p.y, p.z, g.r0); jd[i * 4 + 1] = new Vector4(d.x, d.y, d.z, reach); jd[i * 4 + 2] = new Vector4(62, soot, steam, dust); jd[i * 4 + 3] = new Vector4(c.r, c.g, c.b, lamp);
        }
        internal void Wipe() { splashes.Clear(); wetted.Clear(); treads.Clear(); trails.Clear(); lamps.Clear(); chunks.Clear(); streaks.Clear(); hearts.Clear(); streakLeft = 0; streakTime = -9; Sound.Clear(); booms.Clear(); shocks.Clear(); pushes.Clear(); Unfilm(); recentAir.Clear(); bits.Clear(); leaks.Clear(); hulls.Clear(); moving.Clear(); box?.Free(); box = null; gone?.Free(); gone = null; nodeCount = 0; Hooks.wakes.Clear(); framed = false; }

        Vector4 glowAt, glowCol, glowDir; RenderTexture map; Vector3d mapAt; Vector3 mapSun; int mapRow; float sunMost = 0.9f; CelestialBody sunOf; const float MapHalf = 2500; static float dayRise = 2.5f, dayLow = 0.32f, dusk = 3f;   // how much sky light smoke gets with the sun near the horizon
        static readonly int A = Shader.PropertyToID("_BillowA"), B = Shader.PropertyToID("_BillowB"), C = Shader.PropertyToID("_BillowC"), Z = Shader.PropertyToID("_BillowZ");
        static Vector4 V(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);
        void Pre(Camera c) { if (FlightCamera.fetch == null || c != FlightCamera.fetch.mainCamera) return; watch.Restart(); try { Paint(c); } finally { cpu += watch.Elapsed.TotalMilliseconds; } }
        void Paint(Camera c)
        {
            if (FlightCamera.fetch == null || c != FlightCamera.fetch.mainCamera || cs == null) return; cam = c; if (hung != cam) { if (hung != null && cb != null) hung.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, cb); if (cb == null) cb = new CommandBuffer { name = "Billow" }; cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cb); hung = cam; } cb.Clear();
            if (hide || !Options.on || body == null || MapView.MapIsEnabled || trails.Count == 0 && splashes.Count == 0 && nears.Count == 0 && box == null && gone == null && shocks.Count == 0 && !Filmed && painted) return; painted = true; Basis(); cam.depthTextureMode |= DepthTextureMode.Depth;
            Vector3d eye = Local(cam.transform.position); if (box != null) { fE = box.E; fU = box.U; fN = box.N; fAt = box.at; framed = true; } else if (!framed || (eye - fAt).magnitude > 300000) { fAt = eye; fU = eye.normalized; fN = (new Vector3d(0, 0, 1) - fU * fU.z).normalized; fE = Vector3d.Cross(fN, fU).normalized; if (Vector3d.Dot(Vector3d.Cross(fE, fU), fN) < 0) fE = -fE; framed = true; }
            if (!held || trails.Count == 0) { nE = fE; nU = fU; nN = fN; nAt = fAt; held = true; } Vector3d corner = box != null ? box.Corner : eye; Vector3 sunF = F((Vector3d)SunLocal);
            // trails: newest end is tied to the nozzle
            int n = 0; Vector3 heat = Vector3.zero; foreach (var t in trails)
            {
                if (t.n.Count == 0) continue; float into = t.kind == "bit" ? 0.45f : t.kind == "puff" ? 0.16f : 0; if (into > 0) { if (t.born < 0) t.born = Time.time; into = Mathf.SmoothStep(0, 1, (Time.time - t.born + 0.02f) / into); } else into = 1; int last = -1, run = 0; Vector3d lp = Vector3d.zero; Vector3 lc = Vector3.zero; float lr = 0, lx = 0;
                for (int i = 0; i <= t.n.Count && n < MaxNodes; i++)
                {
                    bool tip = i == t.n.Count; if (tip && !t.live) break; var q = tip ? t.head : t.n[i]; Vector3d wp; float r, x; if (tip) { q.age = 0; wp = q.pos; r = Trail.Radius(ref q); x = Trail.Ext(ref q, r); } else { t.Shown(i, out wp, out r, out x); q.carry = t.Carried(i); } x *= into;
                    // seen from here, does this node change anything? If it sits on the line between the last one drawn and the next, leave it out
                    if (last >= 0 && i < t.n.Count - 2 && run < 30 && q.link && t.n[i + 1].link && q.age > 1.5f && (q.shine <= 0 || q.cond > 0 && Glow(ref q) < 0.004f) && q.glow * Mathf.Exp(-q.age * q.cool) > -0.05f) { Vector3d b; float br, bx2; t.Shown(i + 1, out b, out br, out bx2); Vector3d ab = b - lp; double s = Vector3d.Dot(wp - lp, ab) / Math.Max(ab.sqrMagnitude, 1e-6); if (s > 0 && s < 1) { double off = (lp + ab * s - wp).magnitude, see = Math.Max((wp - eye).magnitude, 1); float rs = Mathf.Lerp(lr, br, (float)s), xs = Mathf.Lerp(lx, bx2, (float)s), bow = Mathf.Max(1, (run + 2f) * (run + 2) / (4 * (run + 1f)));   /* how much further the middle of the whole stretch left out lies from the line than this last piece of it: without it a far trail that curves was drawn as straight pieces with corners */
                        if (off * bow < see * 0.0006 + r * 0.01 && Mathf.Abs(rs - r) * bow < see * 0.0006 + r * 0.02f && Mathf.Abs(xs - x) * bow < x * 0.08f && (Vector3.Lerp(lc, t.Carried(i + 1) + Trail.Wander(t.n[i + 1].odo), (float)s) - q.carry - Trail.Wander(q.odo)).magnitude * bow < see * 0.0006 + r * 0.01f) { run++; continue; } } }
                    last = i; run = 0; lp = wp; lr = r; lx = x; lc = q.carry + Trail.Wander(q.odo); float hot = q.glow * Mathf.Exp(-q.age * q.cool); Vector3 p = F(wp - corner); Color a = Trail.Tint(ref q); nd[n * 3] = V(p, r); nd[n * 3 + 1] = new Vector4(x, hot, Past(q.vel), tip || i == t.n.Count - 1 && !t.live || !q.link ? 0 : t.kind == "dust" ? 0.7f : t.kind == "puff" ? 0.6f : 1); nd[n * 3 + 2] = new Vector4(a.r, a.g, a.b, q.shine > 0 ? Glow(ref q) / r : q.shine); Twin(ref q, n, i); n++;
                    // fresh exhaust widens many times over between two pieces, so its density must not be drawn as a straight line: put in the steps between, each with its own age
                    if (q.far <= 0 || !q.link || tip || i == t.n.Count - 1 && !t.live || i < t.n.Count - 1 && t.n[i + 1].age > 0.35f) continue; var e = i == t.n.Count - 1 ? t.head : t.n[i + 1]; float e0 = i == t.n.Count - 1 ? 0 : e.age; Vector3d drift = q.pos - q.from - (Vector3d)q.jet * (Trail.Flown(ref q, q.age) / Mathf.Max(q.jet.magnitude, 0.01f)); int most = e0 <= 0 ? 7 : 2; bool tipEnd = i == t.n.Count - 1; Vector3d drift0 = tipEnd ? Vector3d.zero : e.pos - e.from - (Vector3d)e.jet * (Trail.Flown(ref e, e.age) / Mathf.Max(e.jet.magnitude, 0.01f));   // both ends have drifted: leaving out the newer one bunched the smoke up at every piece
                    for (int j = most; j > 0 && n < MaxNodes - 2; j--)
                    {
                        float f = Mathf.Pow(j / (most + 1f), e0 <= 0 ? 1.7f : 1); var m = q; m.age = Mathf.Lerp(e0, q.age, f); Vector3d at = (i == t.n.Count - 1 ? e.pos : e.from) * (1 - f) + q.from * f + drift0 * (1 - f) + drift * f + (Vector3d)q.jet * (Trail.Flown(ref m, m.age) / Mathf.Max(q.jet.magnitude, 0.01f)); float mr = Trail.Radius(ref m); Color mc = Trail.Tint(ref m);
                        nd[n * 3] = V(F(at - corner), mr); nd[n * 3 + 1] = new Vector4(Trail.Ext(ref m, mr), m.glow * Mathf.Exp(-m.age * m.cool), m.age, 1); nd[n * 3 + 2] = new Vector4(mc.r, mc.g, mc.b, m.shine > 0 ? m.shine * Mathf.Exp(-m.age * m.dim) / mr : m.shine); m.turn = Mathf.Lerp(e.turn, q.turn, f); m.odo = Mathf.Lerp(e.odo, q.odo, f); m.carry = Vector3.Lerp(tipEnd ? Vector3.zero : e.carry, q.carry, f); m.coil = Mathf.Lerp(e.coil, q.coil, f); Twin(ref m, n, i); n++;
                    }
                }
                nd[(n - 1) * 3 + 1].w = 0;
            }
            // a trail thinner than a point of the picture is drawn a point wide and fainter by as much: rays used to miss it here and there, so far trails were dotted and flickered
            { float px = 1.3f * 2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(Options.Small(cam.pixelHeight), 1); Vector3 ce = F(eye - corner); for (int i = 0; i < n; i++) { Vector4 e = nd[i * 3]; float r = e.w, need = px * ((Vector3)e - ce).magnitude; if (r >= need || r <= 0) continue; float s = r / need, tau = 2 * r * nd[i * 3 + 1].x, k2 = s * s; nd[i * 3].w = need; nd[i * 3 + 1].x *= k2 * (tau > 0.01f ? (1 - Mathf.Exp(-tau)) / tau : 1); if (nd[i * 3 + 2].w > 0) nd[i * 3 + 2].w *= k2; } }
            nodeCount = n; nd[n * 3] = box != null ? V(new Vector3(0.5f, 0.6f, 0.5f).Times(box.Size), 1) : Vector4.zero; nd[n * 3 + 1] = Vector4.zero; nd[n * 3 + 2] = Vector4.zero; nodes.SetData(nd, 0, 0, (n + 1) * 3); tw2[n * 3] = tw2[n * 3 + 2] = Vector4.zero; tw2[n * 3 + 1] = new Vector4(0, 0, 0, 1); twin.SetData(tw2, 0, 0, (n + 1) * 3); cb.SetComputeBufferParam(cs, k["March"], "_Twin", twin); int near = NearVectors(corner, eye); cb.SetComputeVectorParam(cs, "_Wk", new Vector4(near, haze, 0, 0)); cb.SetComputeVectorArrayParam(cs, "_WkA", wkA); cb.SetComputeVectorArrayParam(cs, "_WkB", wkB); cb.SetComputeVectorArrayParam(cs, "_WkC", wkC); cb.SetComputeVectorArrayParam(cs, "_WkD", wkD); cb.SetComputeVectorArrayParam(cs, "_WkE", wkE); cb.SetComputeTextureParam(cs, k["Lay"], "_NoiseTex", noise);
            {   // the light of the strongest craft's engines. Not the middle of all engines that burn: a dropped booster would pull it away from the rocket
                Vessel most = null; float top = 0; foreach (var g in guns) { var v = g.part != null ? g.part.vessel : null; if (v == null || v == most) continue; float sum = 0; foreach (var o in guns) if (o.part != null && o.part.vessel == v) sum += o.thrust; if (v == FlightGlobals.ActiveVessel) sum *= 1.5f; if (sum > top) { top = sum; most = v; } }
                float th = 0; Vector3 at = Vector3.zero, along = Vector3.zero; Color gc = Color.black; foreach (var g in guns) if (g.part != null && g.part.vessel == most) { th += g.thrust; at += (g.pos + g.dir * (1.5f + 0.006f * Mathf.Sqrt(g.thrust))) * g.thrust; gc += g.fuel.flame * g.thrust; along += g.dir * g.thrust; }
                if (th > 8000) { at /= th; gc /= th; float flick = 0.88f + 0.24f * Mathf.PerlinNoise(Time.time * 13, 3.3f), thin = Mathf.Lerp(0.3f, 1, Mathf.Sqrt(Mathf.Clamp01((float)(body.GetPressure((at - (Vector3)origin).magnitude - body.Radius) / 101.3)))); glowAt = V(F(Local(at) - corner), 25 + 0.15f * Mathf.Sqrt(th)); gc = Whiter(gc); glowCol = new Vector4(gc.r, gc.g, gc.b, 0) * (0.9f * flick * thin * Mathf.Clamp01(th / 150000)); glowCol.w = 1; float flame = 8 + 0.035f * Mathf.Sqrt(th); if (most.heightFromTerrain >= 0) flame = Mathf.Min(flame, Mathf.Max(most.heightFromTerrain * 0.8f, 1)); glowDir = V(F((Vector3d)LocalDir((Vector3d)along.normalized)), flame); } else glowCol = Vector4.zero;
            }
            if (box == null) { jetCount = 0; foreach (var g in guns.OrderByDescending(x => x.thrust).Take(4)) SetJet(jetCount++, F(Local(g.pos) - corner), F((Vector3d)LocalDir(g.dir)), g, 1, 0, 0, 0); } int lamp = jetCount; Lamps(corner, ref lamp); jets.SetData(jd);
            int w = cam.pixelWidth, h = cam.pixelHeight, w2 = Options.Small(w), h2 = Options.Small(h); PictureW = w2; PictureH = h2; int tw = (w2 + 15) / 16, thh = (h2 + 15) / 16; if (tiles == null || tw != tileW || thh != tileH) { tiles?.Release(); tiles = new ComputeBuffer(tw * thh * 1002, 4); tileW = tw; tileH = thh; }
            // rays from the camera's rotation and lens only: going through world positions rounds differently every frame and the whole picture shakes
            var lens = cam.projectionMatrix; var lookM = cam.worldToCameraMatrix;   // the matrix, not the transform: camera shake lives only there
            Vector3 cf = F(LocalDir(-(Vector3)lookM.GetRow(2))), cr = F(LocalDir((Vector3)lookM.GetRow(0))), cu = F(LocalDir((Vector3)lookM.GetRow(1))); Func<float, float, Vector3> R = (x, y) => cf + cr * ((2 * x - 1 + lens.m02) / lens.m00) + cu * ((2 * y - 1 + lens.m12) / lens.m11); Vector3 r0 = R(0, 0), rx = R(1, 0) - r0, ry = R(0, 1) - r0; float tileTan = 11.5f * ry.magnitude / h2;
            var cloudAt = Hooks.CloudDistance(cam); bool count = Report.Counting(this); if (count) cb.SetBufferData(tally, new uint[4]);
            Action<string, Vector4> S = (a, v) => cb.SetComputeVectorParam(cs, a, v); Vector3 up = (Dir(eye)).normalized;
            Action BoxVectors = () => {
            S("_N", new Vector4(Box.NX, Box.NY, Box.NZ, box != null ? box.cell : 1)); S("_T", new Vector4(0, 0, box != null ? box.fade : 1, box != null ? box.fire : 0)); S("_Grid", new Vector4(jetCount, box != null ? 1 : 0, n, 0)); S("_Sun", V(sunF, Sigma)); S("_Open", new Vector4(box != null && box.open ? 1 : 0, gone != null && gone.open ? 1 : 0, 0, 0)); S("_Cam", V(F(eye - corner), cam.nearClipPlane)); S("_Ray0", V(r0, cam.farClipPlane)); S("_RayX", rx); S("_RayY", ry); S("_Img", new Vector4(w2, h2, Options.Limit, box != null ? box.grain : 0)); S("_Qual", new Vector4(Options.Step, count ? 1 : 0, cloudAt != null ? 1 : 0, Hurry(eye))); S("_Full", new Vector4(w, h, tw, tileTan)); S("_Earth", box != null ? (Vector4)box.earth : Vector4.one); S("_Old", box != null ? (Vector4)box.soot : Vector4.one);
            Vector3d no = corner - fAt; Vector3 nf = new Vector3(Mod(Vector3d.Dot(no, fE)), Mod(Vector3d.Dot(no, fU)), Mod(Vector3d.Dot(no, fN))); S("_Noise", V(nf, (float)(clock % 4096))); for (int i = 0; i < 3; i++) { Vector3d sk = nE * skew[i].x + nU * skew[i].y + nN * skew[i].z; S("_Skew" + i, V(F(sk), Mod(Vector3d.Dot(corner - nAt, sk)))); } S("_Planet", V(F(-corner), (float)body.Radius)); }; BoxVectors();
            // the game dims the sun for the whole scene once it has set at the camera; smoke high up still sees all of it
            if (sunOf != body) { sunOf = body; sunMost = 0.9f; } if (Vector3.Dot(-sun.transform.forward, up) > 0) sunMost = sun.intensity; Color sc = sun.color * sunMost * 0.95f;
            S("_Glow", glowAt); S("_GlowCol", glowCol); S("_GlowDir", glowDir); S("_Air", new Vector4(body.atmosphere ? (float)(body.atmospherePressureSeaLevel / 101.3) : 0, body.atmosphere ? (float)(body.atmosphereDepth / 12) : 1, Options.shadows ? 0.85f * Mathf.Clamp01(sun.intensity / sunMost) : 0, 0)); S("_SunCol", sc); var amb = new Color[2]; RenderSettings.ambientProbe.Evaluate(new[] { up, -up }, amb); float mu = Vector3.Dot(-sun.transform.forward, up), low = Mathf.SmoothStep(0, 1, (mu + 0.12f) / 0.14f) * Mathf.SmoothStep(0, 1, (0.26f - mu) / 0.22f), day = Mathf.Clamp01(mu * Mathf.Lerp(2, dayRise, low) + Mathf.Lerp(0.15f, dayLow, low)), lum = (sun.color * sun.intensity).grayscale * day; Color skyc = new Color(0.026f, 0.028f, 0.035f) + amb[0] + Color.Lerp(new Color(0.30f, 0.34f, 0.41f), new Color(0.35f, 0.345f, 0.36f), low) * lum; Color gndc = new Color(0.022f, 0.024f, 0.03f) + amb[1] + new Color(0.15f, 0.15f, 0.12f) * lum; SkyLight(up, lum, ref skyc, ref gndc); S("_SkyX", skyAxes[0]); S("_SkyY", skyAxes[1]); S("_SkyZ", skyAxes[2]); S("_SkyCol", new Vector4(skyc.r, skyc.g, skyc.b, 1 + dusk * low * (1 - 0.8f * skyTrust))); S("_GndCol", gndc);
            var vol = Shader.GetGlobalTexture("lightVolume"); bool has = vol != null && vol.dimension == TextureDimension.Tex3D; float i1 = Shader.GetGlobalFloat("innerLightVolumeRadius"), i2 = Shader.GetGlobalFloat("outerLightVolumeRadius"); has &= i1 > body.Radius * 0.9 && i2 > i1 && i1 < body.Radius * 1.2;
            if (has) { Matrix4x4 m = Shader.GetGlobalMatrix("worldToParaboloid"); Vector3 o = (Vector3)World(corner) - (Vector3)Shader.GetGlobalVector("paraboloidPosition"), e2 = m.MultiplyVector(Dir(fE)), u2 = m.MultiplyVector(Dir(fU)), n2 = m.MultiplyVector(Dir(fN)), q = m.MultiplyVector(o); for (int i = 0; i < 3; i++) S("_Cloud" + i, new Vector4(e2[i], u2[i], n2[i], q[i])); } S("_Cloud3", new Vector4(i1, i2, 0, has ? 1 : 0));
            var ct = has ? Hooks.CloudPicture(cam) : null; bool deck = ct != null; S("_Deck", new Vector4((float)body.Radius + 1500, (float)body.Radius + 5000, deck ? 1 : 0, deck ? ct.width : 1));
            Texture cv = has ? vol : noise; RenderTargetIdentifier depth = cam.actualRenderingPath == RenderingPath.DeferredShading ? new RenderTargetIdentifier(BuiltinRenderTextureType.ResolvedDepth) : new RenderTargetIdentifier(BuiltinRenderTextureType.Depth), tgt = BuiltinRenderTextureType.CameraTarget; int kl = k["NodeLight"], kb = k["Bin"], km = k["March"], ky = k["Lay"];
            cb.SetComputeBufferParam(cs, kl, "_Nodes", nodes); cb.SetComputeBufferParam(cs, kl, "_OutL", nodeL); cb.SetComputeTextureParam(cs, kl, "_CloudVol", cv); cb.DispatchCompute(cs, kl, (n + 64) / 64, 1, 1);
            cb.SetComputeBufferParam(cs, kb, "_Nodes", nodes); cb.SetComputeBufferParam(cs, kb, "_OutTiles", tiles); cb.DispatchCompute(cs, kb, (tw + 7) / 8, (thh + 7) / 8, 1);
            // the trails as the sun sees them, for their shadow on the ground: an eighth of the picture each frame
            Vector3 sl = SunLocal; bool shade = Options.shadows && n > 1 && eye.magnitude - body.Radius < 30000;
            if (shade)
            {
                bool all = false; if (map == null) { map = new RenderTexture(1024, 1024, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; map.Create(); all = true; }
                if ((eye - mapAt).magnitude > MapHalf * 0.25 || Vector3.Angle(sl, mapSun) > 0.1f) { mapAt = eye; mapSun = sl; all = true; } sl = mapSun; Vector3 sa = Vector3.Cross(sl, Mathf.Abs(sl.z) < 0.9f ? Vector3.forward : Vector3.right).normalized, sb = Vector3.Cross(sl, sa); int ks = k["SunMap"];
                S("_MapC", V(F(mapAt - corner), MapHalf)); S("_MapB", V(F((Vector3d)sb), 1)); cb.SetComputeBufferParam(cs, ks, "_Nodes", nodes); cb.SetComputeTextureParam(cs, ks, "_OutPic", map);
                for (int q = 0; q < (all ? 8 : 1); q++) { mapRow = (mapRow + 1) & 7; S("_MapA", V(F((Vector3d)sa), mapRow * 128)); cb.DispatchCompute(cs, ks, 128, 16, 1); }
            }
            else S("_MapB", Vector4.zero);
            cb.GetTemporaryRT(A, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); cb.GetTemporaryRT(B, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, 1, true); cb.GetTemporaryRT(C, w2, h2, 0, FilterMode.Point, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, 1, true);
            cb.GetTemporaryRT(Z, w2, h2, 0, FilterMode.Point, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear, 1, true); int felt = Pushes(corner); cb.SetComputeVectorArrayParam(cs, "_Push0", pu0); cb.SetComputeVectorArrayParam(cs, "_Push1", pu1); Action<Box, ComputeBuffer> Draw = (bx, tl) => {
            cb.SetComputeBufferParam(cs, km, "_Tally", tally); cb.SetComputeBufferParam(cs, km, "_Nodes", nodes); cb.SetComputeBufferParam(cs, km, "_NodeL", nodeL); cb.SetComputeBufferParam(cs, km, "_Tiles", tl); cb.SetComputeBufferParam(cs, km, "_Jets", jets); cb.SetComputeTextureParam(cs, km, "_Smoke", bx != null ? bx.sA : noise); cb.SetComputeTextureParam(cs, km, "_Prev", bx != null && bx.prev != null ? bx.prev : (Texture)noise); cb.SetComputeVectorParam(cs, "_PrevAt", bx != null ? bx.prevAt : Vector4.zero); cb.SetComputeVectorParam(cs, "_PrevMix", new Vector4(bx != null && bx.prev != null ? bx.mix : 0, bx != null ? bx.Cut : 1, felt, 0)); cb.SetComputeTextureParam(cs, km, "_Light", bx != null ? bx.lit : noise); cb.SetComputeTextureParam(cs, km, "_NoiseTex", noise); cb.SetComputeTextureParam(cs, km, "_Lobes", lobes); cb.SetComputeTextureParam(cs, km, "_Depth", depth); if (deck) cb.SetComputeTextureParam(cs, km, "_Clouds", ct); else cb.SetComputeTextureParam(cs, km, "_Clouds", Texture2D.whiteTexture); cb.SetComputeTextureParam(cs, km, "_CloudAt", cloudAt != null ? cloudAt : Texture2D.whiteTexture); cb.SetComputeTextureParam(cs, km, "_OutPic", C); cb.SetComputeTextureParam(cs, km, "_OutFar", Z); cb.DispatchCompute(cs, km, (w2 + 7) / 8, (h2 + 7) / 8, 1);
            cb.Blit(tgt, A); cb.SetComputeTextureParam(cs, ky, "_Pic", A); cb.SetComputeTextureParam(cs, ky, "_Small", C); cb.SetComputeTextureParam(cs, ky, "_Far", Z); cb.SetComputeBufferParam(cs, ky, "_NodeL", nodeL); cb.SetComputeBufferParam(cs, ky, "_Jets", jets); cb.SetComputeTextureParam(cs, ky, "_Light", bx != null ? bx.lit : noise); cb.SetComputeTextureParam(cs, ky, "_Light2", gone != null && !gone.dead ? gone.lit : noise); cb.SetComputeTextureParam(cs, ky, "_SunMap", map != null ? map : (Texture)Texture2D.blackTexture); cb.SetComputeTextureParam(cs, ky, "_Depth", depth); cb.SetComputeTextureParam(cs, ky, "_OutPic", B); cb.DispatchCompute(cs, ky, (w + 7) / 8, (h + 7) / 8, 1); cb.Blit(B, tgt); };
            bool pair = gone != null && !gone.dead; if (pair) { Vector3d gc = gone.Corner, go = gc - gone.at; Vector3 gs = gone.Size, mid = F(gc + gone.E * (gs.x * 0.5) + gone.U * (gs.y * 0.5) + gone.N * (gs.z * 0.5) - corner); S("_B2", V(mid - gs * 0.5f, gone.cell)); S("_B2n", V(new Vector3(Mod(Vector3d.Dot(go, gone.E)), Mod(Vector3d.Dot(go, gone.U)), Mod(Vector3d.Dot(go, gone.N))), gone.grain)); Vector4 gk = gone.soot; gk.w = gone.Cut; S("_B2c", gk); S("_Earth2", gone.earth); S("_B2t", new Vector4(gone.fade, gone.fire, 0, 0)); } else S("_B2", Vector4.zero);
            cb.SetComputeTextureParam(cs, km, "_Smoke2", pair ? gone.sA : noise); cb.SetComputeTextureParam(cs, km, "_Light2", pair ? gone.lit : noise); cb.SetComputeTextureParam(cs, km, "_Flow2A", pair ? gone.fA : noise); cb.SetComputeTextureParam(cs, km, "_Flow2B", pair ? gone.fB : noise); cb.SetComputeTextureParam(cs, km, "_FlowA", box != null ? box.fA : noise); cb.SetComputeTextureParam(cs, km, "_FlowB", box != null ? box.fB : noise);
            S("_Flow", box != null ? box.FlowNow : Vector4.zero); S("_Flow2", pair ? gone.FlowNow : Vector4.zero); S("_Seed", new Vector4(box != null ? box.seedB : 0, pair ? gone.seedB : 0, box != null ? box.pale : 0, pair ? gone.pale : 0));
            FilmVectors(corner, cb, (name, val) => S(name, val)); SplashVectors(corner, eye, cb, S); int waves = Shocks(corner); if (waves > 0) { cb.SetComputeVectorArrayParam(cs, "_Shock0", sh0); cb.SetComputeVectorArrayParam(cs, "_Shock1", sh1); }
            Action Main = () => { S("_Grid", new Vector4(lamp, box != null ? 1 : 0, n, waves)); Draw(box, tiles); };
            Main(); if (count) Report.Read(cb, tally);
            cb.ReleaseTemporaryRT(A); cb.ReleaseTemporaryRT(B); cb.ReleaseTemporaryRT(C); cb.ReleaseTemporaryRT(Z);
        }
        static float Mod(double v) { v %= 16384; return (float)(v < 0 ? v + 16384 : v); }
    }
    static class Ext { public static Vector3 Times(this Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
}
