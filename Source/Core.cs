using System; using System.IO; using System.Linq; using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering;
[assembly: System.Reflection.AssemblyVersion("1.2.1.0")] [assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")] [assembly: KSPAssembly("Billow", 1, 2, 1)]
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
        bool framed; int turn, nodeCount, tileW, tileH; readonly Vector4[] tw2 = new Vector4[(MaxNodes + 2) * 3], mo = new Vector4[(MaxNodes + 2) * 2], nd = new Vector4[(MaxNodes + 2) * 3], jd = new Vector4[64]; double clock; public string note = "";
        class Gun { public Vector3 pos, dir; public float top, r0, mdot, thrust, lip, rim; public float Wide => (lip > 0 ? lip : r0) * 1.6f;   /* the edge of smoke is soft: started at the rim itself it showed only two thirds as wide as the nozzle */ public float Out => lip > 0 ? rim : r0 * 0.6f;   /* lip = radius of the nozzle mouth, rim = how far below the point of thrust it lies */ public Fuel fuel; public uint id; public uint[] all; public Part part; }
        readonly List<Gun> guns = new List<Gun>(), vents = new List<Gun>(); readonly Dictionary<Vessel, KeyValuePair<int, List<ModuleEngines>>> engines = new Dictionary<Vessel, KeyValuePair<int, List<ModuleEngines>>>(); readonly List<List<Gun>> groups = new List<List<Gun>>();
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
            foreach (string n in "Noise Lobes Soil Clear Curl Fan MoveVel Div Flow Press Project Move1 Move2 Grow Rim Shade NodeLight Bin SunMap Haze March Lay Feel Fade Lee".Split(' ')) { k[n] = c.FindKernel(n); if (!c.IsSupported(k[n])) throw new Exception("kernel " + n + " not supported"); }
            noise = new RenderTexture(64, 64, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = 64, enableRandomWrite = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, useMipMap = true, autoGenerateMips = false }; noise.Create(); c.SetTexture(k["Noise"], "_Out1", noise); c.Dispatch(k["Noise"], 16, 16, 16); noise.GenerateMips(); lobes = new RenderTexture(noise.descriptor) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat }; lobes.Create(); c.SetTexture(k["Lobes"], "_Out1", lobes); c.Dispatch(k["Lobes"], 16, 16, 16); lobes.GenerateMips();
            jets = new ComputeBuffer(64, 16); nodes = new ComputeBuffer(nd.Length, 16); nodeL = new ComputeBuffer(MaxNodes + 2, 16); twin = new ComputeBuffer(tw2.Length, 16); mouths = new ComputeBuffer(mo.Length, 16); tally = new ComputeBuffer(4, 4); sun = Sun.Instance.GetComponent<Light>(); body = FlightGlobals.currentMainBody; Hooks.Apply(); cs = c; Camera.onPreCull += Pre; Debug.Log("[Billow] ready");
        }
        void OnDestroy()
        {
            LeakLinks(false); Camera.onPreCull -= Pre; RockFree(); if (me == this || me == null) StockSmoke.Restore(); if (hung != null && cb != null) hung.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, cb); cb?.Release(); soilB?.Release(); soilB = null; fog?.Release(); fog = null; Ground.waiting = false; box?.Free(); gone?.Free(); gone = null; Box.Drain(); Crash.Clear(); if (noise != null) noise.Release(); if (lobes != null) lobes.Release(); if (map != null) map.Release(); jets?.Release(); nodes?.Release(); nodeL?.Release(); twin?.Release(); mouths?.Release(); tally?.Release(); tiles?.Release(); Hooks.wakes.Clear(); if (me == this) me = null;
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
            guns.Clear(); vents.Clear(); groups.Clear(); var vs = FlightGlobals.VesselsLoaded;
            foreach (var v in vs)
            {
                if (v == null || v.parts == null) continue; KeyValuePair<int, List<ModuleEngines>> e; if (!engines.TryGetValue(v, out e) || e.Key != v.parts.Count) { var l = new List<ModuleEngines>(); foreach (var p in v.parts) l.AddRange(p.FindModulesImplementing<ModuleEngines>()); foreach (var m in l) if (m.thrustTransforms != null && m.thrustTransforms.Count > 0) Nozzle.Of(m.part, m.thrustTransforms, m.maxThrust);   /* measured as the ship loads, not at ignition */ engines[v] = e = new KeyValuePair<int, List<ModuleEngines>>(v.parts.Count, l); }
                int first = groups.Count;
                foreach (var m in e.Value)
                {
                    if (m == null || !m.EngineIgnited || m.finalThrust < 0.5f || m.realIsp < 1 || m.thrustTransforms == null || m.thrustTransforms.Count == 0) continue; Fuel f = Fuel.Of(m); if (f == null) continue;
                    Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var t in m.thrustTransforms) { p += t.position; d += t.forward; } int c = m.thrustTransforms.Count; float th = m.finalThrust * 1000;
                    var g = new Gun { pos = p / c, dir = d.normalized, thrust = th, mdot = th / (m.realIsp * 9.80665f), r0 = Mathf.Sqrt(th / 1.6e6f), fuel = f, id = m.part.persistentId, part = m.part, top = m.maxThrust }; guns.Add(g); Vents(m, g);
                    // nozzles of one fuel that sit close together make one plume
                    List<Gun> home = null; for (int i = first; i < groups.Count && home == null; i++) if (groups[i][0].fuel == f && Vector3.Dot(groups[i][0].dir, g.dir) > 0.8f) foreach (var o in groups[i]) if (Vector3.ProjectOnPlane(o.pos - g.pos, g.dir).magnitude < 2.6f + 3 * (o.r0 + g.r0)) { home = groups[i]; break; }
                    if (home == null) groups.Add(home = new List<Gun>()); home.Add(g);
                }
            }
        }
        // Every nozzle of an engine by itself, with its share of the thrust. The middle between them, where the smoke used to start, is empty space
        void Vents(ModuleEngines m, Gun g)
        {
            var tt = m.thrustTransforms; var mouth = Nozzle.Of(m.part, tt, m.maxThrust); float whole = 0; foreach (var q in mouth) whole += q.r * q.r; if (mouth[0].r > 0) { g.lip = Mathf.Sqrt(whole); g.rim = mouth[0].end; } int first = vents.Count, c = tt.Count; var by = m.thrustTransformMultipliers; bool own = by != null && by.Count == c; float sum = 0; if (own) foreach (float x in by) sum += x; if (sum <= 0) own = false;
            if (c > 1 && c <= 24) for (int i = 0; i < c; i++)
                {
                    float part = own ? by[i] / sum : 1f / c; if (part < 0.01f || tt[i] == null) continue; Vector3 p = tt[i].position, d = tt[i].forward; float th = g.thrust * part, r = Mathf.Sqrt(th / 1.6e6f); Gun near = null;
                    for (int k = first; k < vents.Count; k++) if ((vents[k].pos - p).magnitude < 0.9f * (vents[k].r0 + r) && Vector3.Dot(vents[k].dir, d) > 0.9f) { near = vents[k]; break; }   // several outlets in one nozzle, as on aerospikes
                    if (near != null) { float a = near.thrust + th; near.pos = (near.pos * near.thrust + p * th) / a; near.dir = (near.dir * near.thrust + d * th).normalized; near.thrust = a; near.mdot += g.mdot * part; near.r0 = Mathf.Sqrt(a / 1.6e6f); near.lip = Mathf.Sqrt(near.lip * near.lip + mouth[i].r * mouth[i].r); continue; }
                    vents.Add(new Gun { pos = p, dir = d, thrust = th, mdot = g.mdot * part, r0 = r, lip = mouth[i].r, rim = mouth[i].end, fuel = g.fuel, id = g.id + (uint)i * 2654435761u, part = g.part, top = g.top });
                }
            if (vents.Count == first || vents.Count - first > 12) { vents.RemoveRange(first, vents.Count - first); vents.Add(g); }
            g.all = new uint[vents.Count - first]; for (int i = 0; i < g.all.Length; i++) g.all[i] = vents[first + i].id;
        }
        Trail Find(string kind, IEnumerable<uint> ids) { foreach (var t in trails) if (t.kind == kind && t.live && t.lastSeen < Time.time + 1 && t.ids.Overlaps(ids)) return t; var n = new Trail { kind = kind }; trails.Add(n); return n; }
        readonly List<Heart> hearts = new List<Heart>(); internal void Moved(Box a, Box b) { foreach (var h in hearts) if (h.box == a) h.box = b; foreach (var t in trails) if (t.exhaust) for (int i = 0; i < t.n.Count; i++) if (t.n[i].host == a) { var q = t.n[i]; q.host = b; t.n[i] = q; } }
        // how far the camera moves past things in a thirtieth of a second. A camera that stands still or drifts gives nothing, a jump to another view does not count
        Vector3d eyeWas; Vector3 eyeVel; float eyeTime = -1;
        float Hurry(Vector3d eye) { float dt = Time.time - eyeTime; if (dt > 0) { Vector3 v = (Vector3)((eye - eyeWas) / Mathf.Max(dt, 1e-3f)); if (eyeTime >= 0 && dt < 0.5f && v.magnitude < 6000) eyeVel = Vector3.Lerp(eyeVel, v, 1 - Mathf.Exp(-dt / 0.2f)); eyeWas = eye; eyeTime = Time.time; } return Past(Vector3.zero); }
        float Past(Vector3 vel) { return Options.hurry ? Mathf.Max((eyeVel - vel).magnitude - 60, 0) / 30 : 0; }
        void Beat(float dt)
        {
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i]; h.at += (Vector3d)h.ride * dt; h.ride *= Mathf.Exp(-dt / h.stop); var b = h.box; if (h.loose || h.free) { bool on = Time.time - h.born < 3; foreach (var t in trails) if (t.heart == h) { on = true; break; } if (!on) hearts.RemoveAt(i); continue; } if (b == null) { h.box = b = box; continue; } bool used = false; foreach (var t in trails) if (t.heart == h) { used = true; break; } if (!used && b.dead) { hearts.RemoveAt(i); continue; }
                if (b.dead) { if (h.left < 0.2f) h.left = Mathf.MoveTowards(h.left, 0, dt / 3); continue; }   /* a cloud that had to make room did not thin out: its trails go on and fade by their own age */ { h.left = Mathf.MoveTowards(h.left, b.fade * Mathf.SmoothStep(0, 1, b.mass / Mathf.Max(b.peak, 1) / 0.3f), dt / 2); }
            }
        }
        ComputeBuffer mouths; internal static bool cone = true;   // for each piece: a point on the rim of its nozzle and how lumpy it is | which way the nozzle blows, its radius: nothing is drawn round the engine behind the rim
        void Mouth(int n, float near, Vector3 rim, Vector3 way, float rough) { mo[n * 2] = V(rim, cone ? rough : 1); mo[n * 2 + 1] = V(way, cone ? near : 0); }
        internal static bool storm = true; ComputeBuffer fog;   // the dust storm round the camera, see Haze in the shader
        ComputeBuffer soilB;
        readonly HashSet<Trail> fed = new HashSet<Trail>();
        void Feed(Trail t, Vector3 pos, Vector3 vel, Vector3 jet, float r0, float momentum, float soot, float wet, float sootLife, float wetLife, float glow, Color ash, float shine, IEnumerable<uint> ids, float dim = 1, float bell = 0, float room = 0, Vector3 split = default(Vector3), float cond = 0, float gap = 0, float coil = 0, Color dye = default(Color), float rate = 0, float cool = 12, float carry = 0.03f, float apart = 0.035f, bool whole = false, Heart heart = null, float flame = 0, float mouth = 0, float slim = 0, float free = 0, float long1 = 1)   // room: how far the exhaust may shoot out, 0 = it does not
        {
            if (Sea > 0 && Local(pos).magnitude < Sea - 0.4) return;   // under water nothing smokes
            fed.Add(t); if (t.exhaust && t.n.Count > 0 && !t.ids.SetEquals(ids)) { t.past = new HashSet<uint>(t.ids); t.cut = t.n[t.n.Count - 1]; t.split = Time.time; } t.ids.Clear(); t.ids.UnionWith(ids); Vector3d l = Local(pos); double alt = l.magnitude - body.Radius; double rho = Math.Max(body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)), 2e-5); float u = vel.magnitude;
            t.heart = heart; float reach = heart != null ? (float)(l - heart.at).magnitude / (1.6f * Mathf.Max(heart.r, 1)) : 0; var q = new Node { tie = heart != null && (heart.box != null || heart.loose || heart.free) ? Mathf.Exp(-0.7f * reach * reach) : 0, pos = l, vel = LocalDir(vel * (carry > 0.03f ? Mathf.Min(carry, 22 / Mathf.Max(u, 1)) : carry) + jet * 25 * (1 - Mathf.Clamp01(u / 500))), r0 = r0, grow = 0.46f * Mathf.Pow((float)(momentum / rho), 1f / 3), soot = soot * Options.density, wet = wet * Options.density, sootLife = sootLife, wetLife = wetLife, glow = glow, cool = cool, shine = shine, dim = dim, bell = bell, ash = ash, show = 1 }; if (!whole && box != null && Options.pad) { q.held = box.High(l) * (box.pad != null ? 1 : 0.12f);   /* only the cloud of a launch pad is made of this exhaust. Over open ground it is dust, and hiding the plume there left a pale gap between the two */ q.show = 1 - q.held; if (q.held > 0.01f) q.host = box; }
            if (heart != null && q.tie > 0.05f) { float wide = r0 + 0.10f * Mathf.Min(heart.r, 60) * q.tie * q.tie * q.tie; q.soot *= Mathf.Pow(wide / Mathf.Max(r0, 0.05f), 1.1f); q.r0 = wide; q.ash = Color.Lerp(ash, heart.ash, q.tie); }   // the foot of a trail is a tongue of the cloud itself: broad where it leaves it, then drawn out thin
            q.vel *= 1 - q.tie; q.sootLife *= 1 + 2.2f * q.tie;   // near the cloud a trail lasts as long as the cloud
            q.mouth = mouth; q.slim = slim; q.free = free; q.long1 = long1; if (room > 0) { q.far = 3.77f * 0.46f * Mathf.Pow((float)(momentum / rho), 1f / 3) * 0.85f; q.jet = LocalDir((Vector3d)jet) * room; q.pace = Mathf.Max(u, 45); q.lit = flame; if (flame > 0) q.shine = -1e-6f; /* tells the shader: booster flame */ }
            if (coil > 0.001f) { t.turn += rate * Mathf.Min(Time.deltaTime, 0.25f); q.coil = coil; q.run = LocalDir((Vector3d)vel) / Mathf.Max(u, 1); } q.turn = t.turn;
            if (cond > 0) { q.wetLife *= 2.2f; q.cond = cond; q.gap = gap; q.dye = dye; q.split = LocalDir((Vector3d)split); q.run = LocalDir((Vector3d)vel) / Mathf.Max(u, 1); } float later = r0 + q.grow * 0.8f; t.Put(q, true, Mathf.Max(1.5f, Mathf.Max(u * (cond > 0 ? 0.06f : apart), Mathf.Min(later * 0.45f, 60))) * (t.exhaust || cond > 0 ? 1 : 1 + 2.5f * crowd));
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
            if (leaks.Count > 0) Leaking(dt); Hooks.FarBlasts(); Unhold(); if (Options.engines) Gather(); Pad(dt); if (Options.engines && body.atmosphere) { Plumes(); foreach (var g in plumes) Engine(g); } if (Options.engines && body.atmosphere) Bloom(dt);
            nears.Clear(); if (Options.air && body.atmosphere) Entry();
            Weather.Refresh(this, body);
            Sound.Tick(this); if (dt > 0) { Chunks(dt); Fly(dt); if (Options.dust) Treads(dt); if (Options.engines) Shove(dt); Wakes(dt); }
            Beat(dt); Merge(dt); Mingle(box, dt); Mingle(gone, dt); Trail.Feel = Feel; foreach (var t in trails) { if (!fed.Contains(t)) t.Put(t.head, false, 0); Trail.Sea = Sea; t.Step(dt, turn, body.Radius, clock); } fed.Clear(); trails.RemoveAll(t => !t.live && t.n.Count == 0); Sweep(); Trim();
        }
        // the gas swells until its push matches the air around it: radius = sqrt(share of thrust / (pi x pressure)), a needle at the pad, a wide bell near space
        static float Bell(float thrust, double pa) => Mathf.Min(Mathf.Sqrt(0.55f * thrust / Mathf.PI * Mathf.Max((float)(1 / Math.Max(pa, 0.5) - 1 / 101325.0), 0)), 260);
        // a running engine blows away the smoke another stage left behind it
        // Speed of a jet on its middle line, s metres behind the nozzle: a round jet hands its push on to the air it draws in, so it slows as 1 / distance
        static float Core1(float th, float rho) => 6.8f * Mathf.Sqrt(th / Mathf.Max(rho, 0.004f));
        float Rho(double alt) => body.atmosphere ? (float)body.GetDensity(body.GetPressure(alt), body.GetTemperature(alt)) : 0;
        // How far it gets: to where it is no faster than the craft flies away from it (a hovering one drills deep, a fast one leaves only a wake), or down to 8 m/s
        float Drill(Gun g, float rho) => Mathf.Min(Core1(g.thrust, rho) / Mathf.Max(8, 0.8f * Mathf.Max(0, -Vector3.Dot(Speed(g.part), g.dir))), 700);
        internal static bool bore = true; public static string boreNote = "";
        // An engine that is too high to feed the cloud still blows through it: push alone, no smoke, steam or heat. It used to do nothing at all there (user, 2026-12-24)
        void Bore(Gun g, Vector3d l, Vector3d q)
        {
            if (!bore || !body.atmosphere || jetCount >= 12 || g.part == null || g.thrust < 5000) return; float rho = Rho(l.magnitude - body.Radius); if (rho < 0.004f) return; float reach = Drill(g, rho), run = Core1(g.thrust, rho); if (reach < 6) return;
            Vector3 p = new Vector3((float)Vector3d.Dot(q, box.E), (float)Vector3d.Dot(q, box.U), (float)Vector3d.Dot(q, box.N)), d = Into(box, g.dir), size = box.Size; float t0 = 0, t1 = reach, wide = 0.1f * reach;
            for (int a = 0; a < 3; a++) { if (Mathf.Abs(d[a]) < 1e-4f) { if (p[a] < -wide || p[a] > size[a] + wide) return; continue; } float x = (-wide - p[a]) / d[a], y = (size[a] + wide - p[a]) / d[a]; t0 = Mathf.Max(t0, Mathf.Min(x, y)); t1 = Mathf.Min(t1, Mathf.Max(x, y)); } if (t0 >= t1) return;   // it does not get to the cloud
            int i = jetCount++ * 4; jd[i] = new Vector4(p.x, p.y, p.z, g.r0); jd[i + 1] = new Vector4(d.x, d.y, d.z, reach); jd[i + 2] = new Vector4(62, 0, run, -1); jd[i + 3] = new Vector4(0, 0, 0, 1); boreNote = "bore " + reach.ToString("0") + " m, " + Mathf.Min(62, run / Mathf.Max(t0, 1)).ToString("0") + " m/s where it enters";
        }
        readonly Dictionary<uint, float> burnt = new Dictionary<uint, float>();
        // An engine that lights gives the air one knock, like a weak blast; the smoke around swings and comes back
        void Knock()
        {
            if (!body.atmosphere) return; foreach (var g in guns) { float last; bool was = burnt.TryGetValue(g.id, out last) && Time.time - last < 1; burnt[g.id] = Time.time; if (was || g.thrust < 60000) continue; Vector3d l = Local(g.pos + g.dir * g.r0 * 2); float rho = Rho(l.magnitude - body.Radius); if (rho > 0.05f) Push(l, 2.5f + 0.004f * Mathf.Sqrt(g.thrust), Mathf.Clamp01(rho / 1.2f) * 0.5f); }
            if (burnt.Count > 400) burnt.Clear();
        }
        void Shove(float dt)
        {
            Blow(dt); Knock();
            foreach (var g in groups)
            {
                float th = g.Sum(x => x.thrust); if (th < 5000) continue; float rhoG = Rho((g[0].pos - (Vector3)origin).magnitude - body.Radius), run = Core1(th, rhoG), thin = Mathf.InverseLerp(0.12f, 0.004f, rhoG); Vector3d at = Local(g[0].pos); Vector3 d = LocalDir((Vector3d)g[0].dir); float wide = Bell(th, body.GetPressure(at.magnitude - body.Radius) * 1000) + 2, reach = Mathf.Min(8 * wide + 0.05f * Mathf.Sqrt(th), 900);
                foreach (var t in trails)
                {
                    if (t.n.Count == 0 || g.Any(x => t.ids.Overlaps(x.all)) || (t.n[t.n.Count - 1].pos - at).magnitude > reach + 600) continue;
                    for (int i = t.n.Count - 1; i >= 0 && i > t.n.Count - 60; i--)
                    {
                        var q = t.n[i]; if (q.far > 0 && Vector3.Dot(q.jet, d) > 0.5f * q.jet.magnitude) continue;   /* plumes that flow side by side draw each other in: pushed apart, the smoke of dropped boosters flew off sideways as a wide skirt */ Vector3 v = (Vector3)(q.pos - at); float s = Vector3.Dot(v, d); if (s < 0 || s > reach) continue; Vector3 side = v - d * s; float m = side.magnitude, lim = wide * 0.6f + 0.35f * s; if (m > lim) continue;
                        if (q.far > 0)   // the smoke of another engine: a jet draws in what is beside it and takes it along. Pushed outward it bent the thin trails of separation motors into loops that kept changing (user, 2026-12-24)
                        {
                            float mid = wide * 0.6f + 0.12f * s, inside = Mathf.Clamp01(1.4f - m / Mathf.Max(mid, 0.1f)), left = 1 - s / reach; Vector3 want = d * (70 * inside * left) - side / Mathf.Max(m, 0.1f) * (5 * (1 - inside) * left * Mathf.Clamp01(m)); q.vel += (want - q.vel) * ((1 - Mathf.Exp(-dt * (0.6f + 2.4f * inside))) * left); t.n[i] = q; continue;
                        } if (thin < 1)   // smoke of blasts and dust in thick air: the jet carries it along and draws in what lies beside it. Blown straight outward, as before, is right only where the air is too thin to hold the plume together
                        {
                            float mid = wide * 0.6f + 0.12f * s, inside = Mathf.Clamp01(1.4f - m / Mathf.Max(mid, 0.1f)), left = 1 - s / reach, fast = Mathf.Min(run / Mathf.Max(s, 1), 160); Vector3 want = d * (fast * inside * left) + side / Mathf.Max(m, 0.1f) * (inside * 0.10f * fast - 6 * (1 - inside)) * left; q.vel += (want - q.vel) * ((1 - Mathf.Exp(-dt * (0.6f + 5 * inside))) * left * (1 - thin));
                        } float k = (1 - m / lim) * (1 - s / reach) * thin; q.vel += (d * 0.7f + side / Mathf.Max(m, 0.1f)) * (600 * k * dt); q.vel = Vector3.ClampMagnitude(q.vel, 350); t.n[i] = q;
                    }
                }
            }
        }
        // Exhaust that hits ground or sea turns and runs out along it: a wind that carries off the smoke and dust lying around, its own trail apart. On a launch pad it goes down the flame trench instead
        struct Gust { public Vector3d at; public Vector3 up; public float force, down; } readonly List<Gust> gusts = new List<Gust>(); readonly Vector4[] gu0 = new Vector4[4], gu1 = new Vector4[4]; public static string windy = "";
        internal void SetGusts(ComputeShader c, Box b) { for (int i = 0; i < 4; i++) if (i < gusts.Count) { gu0[i] = V(b.In(gusts[i].at), gusts[i].force); gu1[i] = V(b.Turn(gusts[i].up), gusts[i].down); } else gu0[i] = Vector4.zero; c.SetFloat("_Breath", 1 - 0.85f * Mathf.Clamp01(b.fire)); c.SetVector("_GustK", b.blast > 0 ? new Vector4(2.5f, 38, 0, 0) : new Vector4(10, 75, 0, 0)); c.SetVectorArray("_Gust", gu0); c.SetVectorArray("_GustN", gu1); }
        void Blow(float dt)
        {
            gusts.Clear(); int moved = 0; foreach (var g in groups)
            {
                if (gusts.Count == 4) break; float th = g.Sum(x => x.thrust); if (th < 1200) continue; Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var x in g) { p += x.pos * x.thrust; d += x.dir * x.thrust; } p /= th; d = d.normalized; Vector3 up = (p - (Vector3)origin).normalized; if (Vector3.Dot(d, up) > -0.3f) continue;
                double high = (p - (Vector3)origin).magnitude - body.Radius; float thick = body.atmosphere ? (float)body.GetDensity(body.GetPressure(high), body.GetTemperature(high)) / 1.2f : Bare; if (thick < 0.008f || !body.atmosphere && !Options.dust) continue; float force = 1.2f * Mathf.Sqrt(th / Mathf.Max(thick, 0.02f)), look = Mathf.Min(force / 6, 150); RaycastHit hit; bool land = Physics.Raycast(p, d, out hit, look, 1 << 15, QueryTriggerInteraction.Ignore); float far = land ? hit.distance : 1e9f;
                if (body.ocean) { float sea = (float)high / -Vector3.Dot(d, up); if (sea > 0 && sea < Mathf.Min(far, look)) { far = sea; land = false; } } if (far > look || land && Launch(hit.collider)) continue; var w = new Gust { at = Local(p + d * far), up = LocalDir((Vector3d)(land ? hit.normal : up)), force = force, down = Mathf.Max(far, 1) }; gusts.Add(w);
                float most = Mathf.Min(force / 6 - w.down, 140); if (most <= 0) continue; foreach (var t in trails)
                {
                    if (t.n.Count == 0 || g.Any(x => t.ids.Overlaps(x.all))) continue; for (int i = t.n.Count - 1; i >= 0; i--)
                    {
                        var q = t.n[i]; Vector3 v = (Vector3)(q.pos - w.at); if (v.sqrMagnitude > most * most) continue; float h = Vector3.Dot(v, w.up); v -= w.up * h; float away = Mathf.Max(v.magnitude, 0.1f), lim = 1.5f + 0.13f * away + Trail.Radius(ref q); if (h > lim || h < -6) continue;
                        float u = Mathf.Clamp(force / (w.down + away) - 2, 0, 38) * (1 - Mathf.Max(h, 0) / lim) * Mathf.Clamp01(away / (0.3f * w.down + 1)), now = Vector3.Dot(q.vel, v / away); if (u < 2 || now >= u) continue; q.vel += v / away * ((u - now) * (1 - Mathf.Exp(-dt * 2.5f))); t.n[i] = q; moved++;
                    }
                }
            }
            windy = gusts.Count == 0 ? "calm" : gusts.Count + " winds, " + (gusts[0].force / (gusts[0].down + 10)).ToString("0") + " m/s at 10 m, " + moved + " pieces moved";
        }
        // over the ground, from the part itself': a stage that has just come loose still reports 0 for its craft, and its smoke would pile up in one spot
        Vector3 Speed(Part p)
        {
            if (p == null || p.vessel == null) return Vector3.zero; if (p.vessel.packed || p.rb == null) return p.vessel.srf_velocity;
            Vector3d v = (Vector3d)p.rb.velocity + Krakensbane.GetFrameVelocity(); return Planetarium.FrameIsRotating() ? (Vector3)v : (Vector3)(v - body.getRFrmVel(p.transform.position));
        }
        // an engine near its heat limit burns its own copper lining: the exhaust goes green
        static Color Dying(List<Gun> g, Color ash) { float hot = 0; foreach (var x in g) if (x.part != null) hot = Mathf.Max(hot, (float)Math.Max(x.part.temperature / x.part.maxTemp, x.part.skinTemperature / x.part.skinMaxTemp)); return Color.Lerp(ash, new Color(0.35f, 0.85f, 0.55f), Rules.dying * Mathf.InverseLerp(0.85f, 0.98f, hot)); }
        internal bool Burning(string fuel) { foreach (var g in groups) if (g[0].fuel.name == fuel) return true; return false; }
        internal void Drop(string fuel) { trails.RemoveAll(t => t.kind == fuel); }   // its trails, when the player switches them off
        // Exhausts of engines that sit side by side and point the same way mix within a few metres: one plume with the smoke, vapour, colour and push of all of them, whatever they burn.
        // Engines that are angled apart, or too far apart for their plumes to meet, keep a trail each. Once joined they stay so through a little steering
        bool Joined(Gun a, Gun b)
        {
            if (a.part == null || b.part == null || a.part.vessel != b.part.vessel) return false;
            Vector3 way = (a.dir * a.thrust + b.dir * b.thrust).normalized, to = b.pos - a.pos; float along = Vector3.Dot(to, way), wide = (to - way * along).magnitude; float side = Vector3.Dot(a.dir, b.dir), most = 2.6f + 3 * (a.r0 + b.r0); if (side <= 0.95f || wide >= most * 1.3f || Mathf.Abs(along) >= 30) return false; if (side > 0.978f && wide < most) return true;
            foreach (var t in trails) if (t.exhaust && t.live && t.ids.Contains(a.id) && t.ids.Contains(b.id)) return true; return false;
        }
        readonly List<List<Gun>> plumes = new List<List<Gun>>();
        void Plumes()
        {
            plumes.Clear(); foreach (var g in vents)
            {
                if (Options.noTrail.Contains(g.fuel.name)) continue; List<Gun> home = null;
                for (int i = 0; i < plumes.Count; i++) { bool meets = false; foreach (var o in plumes[i]) if (Joined(o, g)) { meets = true; break; } if (!meets) continue; if (home == null) { home = plumes[i]; home.Add(g); } else { home.AddRange(plumes[i]); plumes.RemoveAt(i--); } }
                if (home == null) plumes.Add(new List<Gun> { g });
            }
        }
        Trail Plume(string fuel, IEnumerable<uint> ids) { foreach (var t in trails) if (t.exhaust && t.live && t.lastSeen < Time.time + 1 && !fed.Contains(t) && t.ids.Overlaps(ids)) { t.kind = fuel; return t; } var n = new Trail { kind = fuel, exhaust = true }; foreach (var t in trails) if (t.exhaust && t.past != null && Time.time - t.split < 0.5f && t.past.Overlaps(ids)) { n.n.Add(t.cut); n.odo = t.cut.odo; n.live = n.seeded = true; n.lastSeen = Time.time; break; } trails.Add(n); return n; }   // engines that part from a plume carry on from its last piece, or a gap showed there
        public static string plumeNote = "";
        void Engine(List<Gun> g)
        {
            float th = 0; Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var x in g) { th += x.thrust; p += x.pos * x.thrust; d += x.dir * x.thrust; } p /= th; d = d.normalized; float r = 0, area = 0, one = 0, rim = 0, slim = 0; foreach (var x in g) { float off = Vector3.ProjectOnPlane(x.pos - p, d).magnitude; slim = Mathf.Max(slim, off + x.r0); r = Mathf.Max(r, off); area += x.Wide * x.Wide; one = Mathf.Max(one, x.Wide); rim += x.Out * x.thrust; } rim /= th; r = Mathf.Sqrt(area) + 0.5f * r;
            double alt = (p - (Vector3)origin).magnitude - body.Radius; if (alt > body.atmosphereDepth) return; Vector3 vel = Speed(g[0].part);
            float u = Mathf.Sqrt(vel.sqrMagnitude + 45 * 45); double pa = body.GetPressure(alt) * 1000, temp = body.GetTemperature(alt); float left = Options.Left(pa / 101325), leftS = Options.Left(pa / 1013.25), rocky = 0; bool grains = false; foreach (var x in g) grains |= x.fuel.name == "solid"; /* the particles of a solid booster are seen up to a hundredth of that pressure */ if (Mathf.Max(left, grains ? leftS : 0) < 0.002f) return;   // almost no air: nothing holds the smoke together, only the flame is left
            float damp = Mathf.InverseLerp(5000, 11000, (float)pa) * Mathf.InverseLerp(52000, 34000, (float)pa), high = Mathf.Lerp(1, 3.2f, Mathf.InverseLerp(3.7f, 1.7f, Mathf.Log10((float)Math.Max(pa, 1)))), strong = 0;
            float soot = 0, wet = 0, life = 0, wl = 0, glow = 0, top = -1, burn = 0; Color ash = Color.clear; Fuel f = g[0].fuel; bool small = true;
            foreach (var x in g)
            {
                var o = x.fuel; bool solid = o.name == "solid"; float ice = o.Ice(pa, temp), few = 1, last = o.sootLife; if (solid) { few = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 190, x.top)); last = Mathf.Lerp(7, last, few); few = Mathf.Lerp(0.05f, 1, few); strong = Mathf.Max(strong, x.top); } else small = false;   // separation motors: a light puff that is soon gone, not the pillar of a booster
                float s = x.mdot * o.soot * (solid ? few * leftS : Mathf.Lerp(2.4f, 1, (float)pa / 40000) * left) / u; if (solid) rocky += s;   // thin air: less of the soot burns off
                float w = x.mdot * o.water * 9 * Mathf.Pow(75f / 9, ice) * high / u * left * few; if (o.soot < 1) w *= Mathf.Lerp(o.soot > 0 ? 0.15f : 0.05f, 1, ice);   /* clean fuels: in warm air their water stays vapour, which cannot be seen (Schmidt-Appleman, as for the trail) */ if (solid) burn += x.thrust; soot += s; wet += w; float by = s + 1e-6f; life += last * by; ash += o.ash * by; wl += 0.9f * Mathf.Pow(Mathf.Lerp(7, 60, damp) / 0.9f, ice) * (w + 1e-6f); glow += o.glow * x.thrust / th; if (s > top) { top = s; f = o; }
            }
            float full = Mathf.Clamp(r / Mathf.Max(slim, 0.1f), 1, 2.5f); soot *= full; plumeNote = "wide " + r.ToString("0.00") + " was " + slim.ToString("0.00") + " full " + full.ToString("0.00");   // a plume as wide as its nozzles must look as thick as the narrow one did: the same smoke spread wider was a third fainter from the first metre (user, 2026-12-24)
            float all = soot / full + 1e-6f * g.Count; life *= Mathf.Lerp(1, 1.8f, Mathf.InverseLerp(4.78f, 3.9f, Mathf.Log10((float)Math.Max(pa, 1)))) / all;   /* the air near the ground is stirred all day; from about 0.6 down to 0.08 atm it grows calm, and trails hang longer */ ash /= all; ash.a = 1; wl /= wet + 1e-6f * g.Count;
            // Solid boosters: so dense that taking smoke away did not show until it was nearly gone, a full column up to 25 km and nothing at 31 (user, 2026-12-24). So the air pressure sets how much is seen THROUGH the plume, and it changes from a billowing column to a smooth, faint cone
            float free = 0; if (rocky > 0) { free = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1, -3.5f, Mathf.Log10((float)Math.Max(pa / 101325, 1e-7)))) * rocky * full / soot; float wide2 = r + Bell(th, pa) + Trail.Fan(free, 2) + 0.58f * Mathf.Pow((float)(th / u / Math.Max(body.GetDensity(pa / 1000, temp), 2e-5)), 1f / 3), most = Veil(pa / 101325) * Mathf.PI * wide2 / 3.8f; soot -= rocky * full * (1 - Mathf.Min(1, most / (rocky * full))); life *= Mathf.Lerp(1, 0.4f, free); }
            float room = Mathf.Lerp(600, 2500, free), down = -Vector3.Dot(d, (p - (Vector3)origin).normalized); var home = g[0].part != null ? g[0].part.vessel : null; if (down > 0.05f && home != null && home.heightFromTerrain >= 0) room = Mathf.Clamp(home.heightFromTerrain / down * 0.9f, 0.5f, 600);   // not into the ground
            { RaycastHit block; if (down < 0.5f && Physics.Raycast(p + d * (r + 1), d, out block, room, 1 << 15, QueryTriggerInteraction.Ignore)) room = Mathf.Max(Mathf.Min(room, block.distance * 0.9f), 0.5f); if (small) room = Mathf.Min(room, Mathf.Lerp(14, 600, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 190, strong)))); }   // nor into a hill or a building; a separation motor blows only a few metres: on a tumbling booster its long jet drew a zigzag
            float spin = home != null && !home.packed && home.rootPart != null && home.rootPart.rb != null ? Vector3.Dot(home.rootPart.rb.angularVelocity, d) : 0, twist = Rules.Coil(spin); var ids = g.Select(x => x.id).ToArray();
            var plume = Plume(f.name, ids); float ease = 1 - Mathf.Exp(-Time.deltaTime / 0.8f); if (plume.wide <= 0) { plume.wide = r; plume.push = th; plume.reach = room; } else { plume.wide += (r - plume.wide) * ease; plume.push += (th - plume.push) * ease; plume.reach = Mathf.Min(room, plume.reach + 200 * Time.deltaTime); } r = plume.wide; room = plume.reach;   // engines that join, stop or fall away change a plume gradually: it used to jump from thin to fat and back
            if (plume.seeded) { plume.seeded = false; var c = plume.n[0]; c.soot = soot * Options.density; c.wet = wet * Options.density; plume.n[0] = c; }
            Necks(plume, g, p, d, one, room, pa, temp);
            Color own = Dying(g, ash); if (box != null && !box.dead && !box.vac && box.pad == null && box.blast <= 0 && down > 0.3f && home != null && box.quiet < 2) { float sucked = 0.8f * Mathf.Exp(-Mathf.Max(home.heightFromTerrain, 0) / 320f); Color e1 = Dirt(box); e1.a = own.a; own = Color.Lerp(own, e1, sucked); if (sucked > 0.02f) plume.dusty = true; }   // the jet draws the dust in from all round while it still blows on the ground
            Feed(plume, p + d * rim, vel, d, r, plume.push / u, soot, wet, life, wl, glow, own, 0, ids, 1, Bell(th, pa), room, default(Vector3), 0, 0, twist * Rules.exhaust, default(Color), Rules.Rate(spin, u), flame: Trail.flameLong * Mathf.Sqrt(burn), mouth: r / 1.6f, slim: g.Count == 1 && g[0].lip > 0 ? r - g[0].lip : 0, free: free, long1: 1 + 1.6f * Mathf.InverseLerp(0, -2.5f, Mathf.Log10((float)Math.Max(pa / 101325, 1e-6))));
        }
        // optical depth through the middle of a solid booster's plume two seconds behind it, by air pressure (atm, as powers of ten). On Kerbin: 99 % opaque at 15 km, 90 at 20, 70 at 25, 35 at 31, 10 at 45, nothing from about 58
        static readonly float[] veilAt = { -0.8f, -1.18f, -1.6f, -2.01f, -2.48f, -3.44f, -4.2f }, veilOf = { 40, 4.3f, 1.9f, 0.95f, 0.34f, 0.085f, 0.02f };
        internal static float Veil(double atm) { float x = Mathf.Log10((float)Math.Max(atm, 1e-9)); if (x >= veilAt[0]) return 1e6f; for (int i = 1; i < veilAt.Length; i++) if (x >= veilAt[i]) return veilOf[i] * Mathf.Pow(veilOf[i - 1] / veilOf[i], (x - veilAt[i]) / (veilAt[i - 1] - veilAt[i])); return veilOf[veilOf.Length - 1]; }
        static float Calm(float free) => 1 - 0.7f * free;   // thin air has no eddies to make lumps
        readonly List<Gun> outlets = new List<Gun>();
        void Necks(Trail t, List<Gun> g, Vector3 p, Vector3 d, float one, float room, double pa, double temp)
        {
            t.necks.Clear(); if (g.Count < 2) return; outlets.Clear();
            if (g.Count <= 16) outlets.AddRange(g); else foreach (var x in g) { Gun o = null; foreach (var y in outlets) if (y.part == x.part) { o = y; break; } if (o == null) { outlets.Add(new Gun { pos = x.pos, dir = x.dir, thrust = x.thrust, mdot = x.mdot, fuel = x.fuel, part = x.part, r0 = x.r0, lip = x.lip, rim = x.rim }); continue; } float a = o.thrust + x.thrust; o.pos = (o.pos * o.thrust + x.pos * x.thrust) / a; o.thrust = a; o.mdot += x.mdot; o.r0 = Mathf.Sqrt(a / 1.6e6f); o.lip = Mathf.Sqrt(o.lip * o.lip + x.lip * x.lip); }
            if (outlets.Count > 40) return; while (outlets.Count > 16)   // still too many to draw one by one: the closest pairs share a stream
            {
                int a0 = 0, b0 = 1; float best = float.MaxValue; for (int i = 0; i < outlets.Count; i++) for (int k = i + 1; k < outlets.Count; k++) { float m = (outlets[i].pos - outlets[k].pos).sqrMagnitude; if (m < best) { best = m; a0 = i; b0 = k; } }
                Gun x = outlets[a0], y = outlets[b0]; float a = x.thrust + y.thrust; outlets[a0] = new Gun { pos = (x.pos * x.thrust + y.pos * y.thrust) / a, dir = x.dir, thrust = a, mdot = x.mdot + y.mdot, fuel = x.fuel, part = x.part, r0 = Mathf.Sqrt(a / 1.6e6f), lip = Mathf.Sqrt(x.lip * x.lip + y.lip * y.lip), rim = x.rim }; outlets.RemoveAt(b0);
            }
            if (outlets.Count < 2) return; float off = 0, sum = 0; foreach (var x in outlets) { off = Mathf.Max(off, Vector3.ProjectOnPlane(x.pos - p, d).magnitude); sum += Mass(x, pa, temp); }
            if (off < 0.35f * one || sum <= 0) return; t.meet = off; foreach (var x in outlets) { float share = Mass(x, pa, temp) / sum; if (share > 0.001f) t.necks.Add(new Trail.Neck { pos = Local(x.pos + x.dir * x.Out), r0 = x.Wide, share = share }); }
        }
        static float Mass(Gun x, double pa, double temp) => x.mdot * (x.fuel.soot + x.fuel.water * 9 * Mathf.Pow(75f / 9, x.fuel.Ice(pa, temp)));   // what each of them puts into the plume
        // The first metres of a plume from several nozzles: a stream from each, which flow into one. Drawn from the state of the newest piece alone, so it does not jump when a piece is added
        public static string streamNote = "";
        bool Streams(Trail t, int start, ref int n, Vector3d corner, Vector3d eye)
        {
            var h = t.head; if (t.necks.Count < 2 || h.far <= 0 || n + t.necks.Count * 12 + 2 > MaxNodes) return false; int cuts = t.necks.Count > 8 ? 6 : 10; float jet = h.jet.magnitude, lim = Mathf.Min(60, Mathf.Min(0.6f * h.far, 0.5f * jet)), meet = lim, wide0 = Trail.Radius(ref h), slim = 0; foreach (var o in t.necks) slim += o.r0 * o.r0; float extra = Mathf.Max(0, h.r0 - Mathf.Sqrt(slim) - 0.5f * t.meet);
            for (int i = 1; i <= 16; i++) { var e = h; float way1 = lim * i / 16; e.age = Mathf.Max(way1 / 2800, Mathf.Pow(way1 / h.far, 3)); if (Trail.Radius(ref e) - extra >= 2 * t.meet) { meet = way1; break; } } streamNote = "meet " + meet.ToString("0.0") + " of " + lim.ToString("0.0") + " wide " + wide0.ToString("0.00") + " extra " + extra.ToString("0.00") + " tie " + h.tie.ToString("0.00");   // they are one where they have grown into each other, not before
            if (meet < 0.1f || meet < (h.pos - eye).magnitude * 0.004f) return false;   // too far to tell them apart
            Vector3d way = (Vector3d)h.jet / jet, end = h.pos + way * meet; Vector3 tip = F(h.pos - corner), dir = F(way); while (n > start && Vector3.Dot((Vector3)nd[(n - 1) * 3] - tip, dir) < meet * 1.05f && ((Vector3)nd[(n - 1) * 3] - tip).magnitude < meet * 3) n--;
            var m = h; m.age = Mathf.Max(meet / 2800, Mathf.Pow(meet / h.far, 3)); float rm = Trail.Radius(ref m), xm = Trail.Ext(ref m, rm); Color a = Trail.Tint(ref m); float hot0 = h.glow, hot1 = Trail.Heat(ref m); Vector4 tint = new Vector4(a.r, a.g, a.b, h.shine < 0 ? h.shine : 0);
            nd[n * 3] = V(F(end - corner), rm); nd[n * 3 + 1] = new Vector4(xm, hot1, m.age, 0); nd[n * 3 + 2] = tint; Twin(ref m, n, t.n.Count); Mouth(n, h.mouth, tip, dir, Trail.Rough(h.mouth, meet, h.long1) * Calm(h.free)); n++;
            foreach (var o in t.necks) for (int k = cuts; k >= 0; k--)
                {
                    float s = Mathf.Pow(k / (float)cuts, 1.8f), z = meet * s, last = Mathf.SmoothStep(0, 1, (s - 0.5f) / 0.5f); var q = h; q.age = Mathf.Max(z / 2800, Mathf.Pow(z / h.far, 3)); float lip = o.r0 / 1.6f, r = Mathf.Lerp(Mathf.Min(rm, o.r0 - (cone ? Trail.Cone(o.r0 - lip, lip, z) : 0) + (Trail.Radius(ref q) - wide0) * Mathf.Pow(o.share, 1f / 3)), rm, last), x = xm * o.share * rm * rm / (r * r); Vector3d along = way * Vector3d.Dot(end - o.pos, way), at = o.pos + along * s + (end - o.pos - along) * last;   // each keeps to its own line and only widens, as real jets side by side do
                    nd[n * 3] = V(F(at - corner), r); nd[n * 3 + 1] = new Vector4(x, Mathf.Lerp(hot0, hot1, s), q.age, k > 0 ? 1 : 0); nd[n * 3 + 2] = tint; Twin(ref q, n, t.n.Count); Mouth(n, lip, F(o.pos - corner), dir, Mathf.Lerp(Trail.Rough(lip, z, h.long1), Trail.Rough(h.mouth, meet, h.long1), last) * Calm(h.free)); n++;
                }
            return true;
        }
        public static string airNote = ""; public static string windNote => Weather.note;
        float crowd;   // 0 to 1: how near the limit all pieces of trail are. Trails of debris then get fewer of them
        readonly List<Trail> line = new List<Trail>(); readonly List<Trail> many = new List<Trail>(); static readonly Comparison<Trail> Longest = (a, b) => b.n.Count.CompareTo(a.n.Count);
        // Keep within what the graphics card is given. Debris pays first, a little from every trail: the longest trail is nearly always that of the engines, and cutting its old end took the whole column out of the sky when a rocket broke up (user, 2026-12-24)
        void Trim()
        {
            int all = 0, own = 0; foreach (var t in trails) { all += t.n.Count + 1; if (t.exhaust) own += t.n.Count + 1; } crowd = Mathf.Clamp01((all - 600) / 800f);
            int over = all - MaxNodes * 3 / 4; if (over > 0 && Time.frameCount % 6 == 0) { int cut = Mathf.Max(2, over / 5); Thin(false, 5, ref cut); if (own > MaxNodes * 5 / 8) { cut = Mathf.Max(2, (own - MaxNodes * 5 / 8) / 5); Thin(true, 24, ref cut); } }
            for (int guard = 0; all > MaxNodes * 2 && guard < 60; guard++)   // far too many at once: every second piece goes from one trail after the other, no trail loses an end
            {
                Trail big = null; foreach (var t in trails) if (!t.exhaust && t.n.Count > 4 && (big == null || t.n.Count > big.n.Count)) big = t; if (big == null) foreach (var t in trails) if (t.n.Count > 4 && (big == null || t.n.Count > big.n.Count)) big = t; if (big == null) break;
                for (int i = big.n.Count - 2; i > 0; i -= 2) if (big.n[i].link && big.n[i - 1].link) { big.n.RemoveAt(i); all--; }
            }
        }
        void Thin(bool exhaust, int least, ref int cut)
        {
            many.Clear(); foreach (var t in trails) if (t.exhaust == exhaust && t.n.Count > least) many.Add(t); many.Sort(Longest);
            foreach (var t in many) { int some = Mathf.Max(1, t.n.Count / 5); for (int i = t.n.Count - 2 - Time.frameCount / 6 % 3; i > 0 && some > 0 && cut > 0; i -= 4) if (t.Drop(i)) { some--; cut--; } if (cut <= 0) break; }
        }
        // smoke that is no longer simulated in detail: it stays on screen and thins out over 12 s instead of vanishing
        bool warm, painted; /* the first picture of a flight is drawn even if it is empty: the graphics driver takes a tenth of a second for it */ Box gone; ComputeBuffer noTiles; static float Shows(Box b) => b.fade * Mathf.Pow(Mathf.Max(b.mass, 1), 1f / 3); internal void Retire() { if (box != null && !box.dead && gone != null && !gone.dead && !gone.rush && !(box.blast > 0 && box.age < 6) && Shows(gone) > 1.6f * Shows(box)) { Leave(box, true); box.Free(); box = null; return; }   /* only two fit: the one that shows less goes */ if (box != null && !box.dead) { if (gone != null && !gone.rush) Leave(gone, true); gone?.Free(); gone = box; gone.leaving = true; } else box?.Free(); box = null; }
        void Pad(float dt)
        {
            AgeShocks(dt); AgeFilm(dt); AgeSplash(dt); if (gone != null && box != null && dt > 0) Box.Blend(box, gone, dt); if (gone != null && dt > 0) { gone.Fit(); Vector3 s0 = SunLocal; gone.Step(Mathf.Min(dt, 0.05f),  new Vector3((float)Vector3d.Dot(s0, gone.E), (float)Vector3d.Dot(s0, gone.U), (float)Vector3d.Dot(s0, gone.N)), false); if (gone.dead) { gone.Free(); gone = null; } }
            float best = 0, vent = 0, all = 0; Vector3 mid = Vector3.zero; float lift = 0, down = 0; Soil soil = default(Soil); Vector3 slope = Vector3.up; double altC = cam != null ? (Local(cam.transform.position).magnitude - body.Radius) : 0; Vector3 spot = Vector3.zero, up = Vector3.up; float reach0 = 0;
            deepDust = body.atmosphere && !body.isHomeWorld; Rays(dt); if (box != null && wetPad == 0 && Options.dust && Ground.Known(body, box.at)) box.earth = Color.Lerp(box.earth, body.atmosphere ? Thick(Ground.Shade) * 0.34f : Ground.Shade, 1 - Mathf.Exp(-dt * 5)); if (body.atmosphere && Options.pad && Options.engines) foreach (var g in groups)
                {
                    float th = g.Sum(x => x.thrust), reach = 4 + 0.06f * Mathf.Sqrt(th); if (th < (Options.dust ? 1200 : 15000)) continue; Vector3 p = Vector3.zero, d = Vector3.zero; foreach (var x in g) { p += x.pos * x.thrust; d += x.dir * x.thrust; } p /= th; d = d.normalized;   /* engines tilted apart: straight down between them, not along the first */ up = (p - (Vector3)origin).normalized; if (Vector3.Dot(d, up) > -0.3f) continue; RaycastHit hit; float sea = body.ocean ? (float)((p - (Vector3)origin).magnitude - body.Radius) : 1e9f; double high = (p - (Vector3)origin).magnitude - body.Radius; float thick = body.atmosphere ? (float)body.GetDensity(body.GetPressure(high), body.GetTemperature(high)) / 1.2f : Bare; bool bare = thick < 0.008f; float dig = !Options.dust ? 0 : bare ? Mathf.Clamp(8 * Mathf.Sqrt(th / 1000), 10, 110) : Mathf.Min(3.5f * Mathf.Sqrt(th / Mathf.Max(thick, 0.02f)) / 30, 4.5f * Mathf.Sqrt(th / 1000)), look = bare ? dig : Mathf.Max(reach, dig);   // how far down its breath still lifts soil
                    bool land = Physics.Raycast(p, d, out hit, look, 1 << 15, QueryTriggerInteraction.Ignore);
                    float far = land ? hit.distance : 1e9f; bool water = sea > 0 && sea < far && sea < reach; if (water) far = sea; if (far > look) continue; bool onPad = land && !water && Launch(hit.collider); if (onPad) { RaycastHit deck; if (Physics.Raycast(p - d * 9, d, out deck, 9, 1 << 15, QueryTriggerInteraction.Ignore) && Launch(deck.collider) && Vector3.Dot(deck.normal, up) > 0.7f) { far = deck.distance - 9; hit = deck; } } Soil under = default(Soil); float raise = 0; if (land && !water && !onPad && Options.dust) { under = Ground.Under(body, hit.point, hit.normal, hit.collider); raise = bare ? under.loose * Mathf.Pow(1 - far / look, 1.3f) : Ground.Lift(ref under, Ground.Gust(th, far, thick)); } if (raise < 0.015f && (far > reach || th < 15000 || bare)) continue; vent = Mathf.Max(vent, Mathf.Clamp01(1.25f * (1 - far / reach)) * Mathf.Clamp01(th / 350000 + 0.2f)); if (!onPad && !water && land) { float wt = th * raise; all += wt; mid += (p + d * far) * wt; } if (th > best) { best = th; spot = p + d * far; reach0 = reach; wetPad = water ? 1 : onPad ? 2 : 0; padHit = hit.collider; lift = raise; soil = under; down = far; slope = hit.normal; airless = bare; digs = dig; thickNow = thick; }
                }
            bool away = box != null && !box.Inside(Local(spot), box.cell * 12), start = away && wetPad == 2 && box.pad == null;   // an engine lighting on a launch pad does not wait for a blast somewhere else
            if (start && gone != null && !gone.dead && !gone.rush && gone.pad != null && gone.blast <= 0 && gone.Inside(Local(spot), gone.cell * 12)) { var other = box; box = gone; gone = other; box.leaving = false; gone.leaving = true; start = away = false; }   // the cloud of this launch is still there, only set aside by a blast nearby: go on with it. A new one wiped it out within a second
            if (best > 0 && (start || !(box != null && box.blast > 0 && box.age < 20) && (box == null || box.dead || away && box.quiet > 3))) { Retire(); box = new Box(this, Local(spot), wetPad == 2 ? Mathf.Clamp(reach0 / 45, 0.6f, 1.5f) : airless ? Mathf.Clamp(digs * 1.7f / 64, 0.6f, 1.4f) : Mathf.Clamp(reach0 / 54, best < 60000 ? 0.3f : 0.5f, 1.05f), wetPad == 2 ? padHit : null, airless && wetPad == 0); if (wetPad == 0 && Options.dust) box.earth = soil.colour; }
            if (box == null) return; if (dt > 0) box.Fit(); Vector3d corner = box.Corner; bool busy = false; jetCount = 0; Vector3 c = Vector3.zero; float padLife = 0, padBy = 0; if (best > 0 && wetPad == 0 && Options.dust && box.Inside(Local(spot))) { box.Soiled(soil, 1 - Mathf.Exp(-dt / 0.6f)); if (box.vac) box.Throw(Local(all > 0 && (mid / all - spot).sqrMagnitude < 400 ? mid / all : spot), LocalDir((Vector3d)slope), 1.2f + 0.16f * down + 0.004f * Mathf.Sqrt(best), Mathf.Clamp(26 + 0.05f * Mathf.Sqrt(best), 28, 70), (float)(body.GeeASL * 9.80665)); } else lift = 0; box.rate = box.vac ? 130 * lift : 0; box.sink = Mathf.Max(Mathf.Clamp01(1 - Mathf.Pow(Mathf.Clamp01(thickNow > 0 ? thickNow : 1), 0.3f)), best > 0 && wetPad == 0 && box.blast <= 0 ? 0.65f : 0);   /* grains are heavy: they keep to the ground and climb only where a strong wash, a slope or a wall sends them up */ groundNote = (best > 0 ? soil.name + " lift " + lift.ToString("0.00") + " at " + down.ToString("0") + " m" : "off") + (box.vac ? " no air" : " sink " + box.sink.ToString("0.00")); IEnumerable<Gun> src = guns; if (guns.Count > 8) src = groups.Select(g => { float th = g.Sum(x => x.thrust); Vector3 p = Vector3.zero; foreach (var x in g) p += x.pos * x.thrust; return new Gun { pos = p / th, dir = g[0].dir, thrust = th, mdot = g.Sum(x => x.mdot), r0 = Mathf.Sqrt(th / 1.6e6f) * 1.4f, fuel = g[0].fuel }; });
            if (best > 0 && box.blast <= 0) box.full = wetPad == 0 ? 0.6f : 2.5f; float whole = guns.Sum(x => x.thrust);
            {   // where the jets land: when that is well apart, each digs in its own spot; closer than their own width they dig as one
                float apart = 1e9f, wide1 = 0; if (wetPad == 0 && down > 0) { var feet = guns.Take(16).ToList(); foreach (var a in feet) { wide1 = Mathf.Max(wide1, Mathf.Max(a.r0, box.cell * 0.8f) + 0.085f * down); foreach (var o in feet) if (o != a) apart = Mathf.Min(apart, (a.pos + a.dir * down - o.pos - o.dir * down).magnitude); } }
                float foot = apart > 1e8f || apart < 2 * wide1 ? 0.55f : Mathf.Clamp(5.2f * wide1 / apart, 0.55f, 1.5f); cs.SetVector("_Foot", new Vector4(foot, Mathf.Sqrt(foot / 0.55f), 0, 0)); footNote = " jets land " + (apart > 1e8f ? "alone" : apart.ToString("0.0") + " m apart, width " + wide1.ToString("0.0")) + " foot " + foot.ToString("0.00");
            }
            foreach (var g in src.OrderByDescending(x => x.thrust).Take(8))
            {
                Vector3d l = Local(g.pos); float near = Mathf.InverseLerp(box.Size.x + 200, box.Size.x + 60, (float)(l - box.at).magnitude); float reach = 4 + 0.06f * Mathf.Sqrt(Mathf.Max(g.thrust, whole * 0.6f)); if (wetPad == 0 && lift > 0) { RaycastHit own; float to = down; if (Physics.Raycast(g.pos, g.dir, out own, down * 3 + 10, 1 << 15, QueryTriggerInteraction.Ignore)) to = own.distance; reach = Mathf.Max(reach, Mathf.Max(to, down) * 1.6f); }   /* each engine by its own distance: on a craft that leans the higher side dug nothing and its wind swept that side bare */ Vector3d q = l - corner; float wide = g.r0 + 0.06f * reach, vol = Mathf.PI * wide * wide * reach; float up1 = Mathf.Max(0, (float)Vector3d.Dot(l - box.at, box.U)), feed = near * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.3f * reach, 0.85f * reach, up1)); if (feed <= 0 && dt > 0 && lift <= 0) { Bore(g, l, q); continue; }   /* breath that no longer gets down to the ground belongs to the trail alone. It went on filling this cloud, which grew after the rocket: 300 m up the plume was suddenly fat, then thin again */ float pow = Mathf.Clamp01(g.thrust / 180000 + 0.25f);
                float soot = Mathf.Min(g.mdot * g.fuel.soot / (Sigma * vol), 11); float steam = (wetPad == 2 ? 3.6f : wetPad == 1 ? 6 : 0.05f) * pow + (wetPad == 0 ? 3 * soil.frost * lift : 0), dust = wetPad == 0 ? 0.42f * lift : wetPad == 2 ? 0.25f * pow : 0; if (wetPad == 0 && best > 0) { soot *= g.fuel.name == "solid" ? 0.65f : 0.3f; if (body.atmosphere && Options.dust) dust = Mathf.Max(dust, 0.9f * Mathf.Max(lift, 0.5f) * soot); if (g.fuel.name == "solid") box.brew = Mathf.MoveTowards(box.brew, 1, Time.deltaTime / 0.6f); }   /* a big booster in thick air put many times more smoke than soil into the cloud: white dust on purple Eve */   /* over open ground it is the soil that shows, not the exhaust */ if (!body.atmosphere) { soot = steam = 0; dust *= box.vac ? 1 : 1.1f; }   /* no air: the exhaust itself is invisible, only the ground it stirs shows */ if (box.Inside(l + (Vector3d)LocalDir(g.dir) * reach * 0.5)) busy = true;
                SetJet(jetCount++, new Vector3((float)Vector3d.Dot(q, box.E), (float)Vector3d.Dot(q, box.U), (float)Vector3d.Dot(q, box.N)), Into(box, g.dir), g, reach, soot * feed, steam * feed, dust * near); if (wetPad == 2 && feed > 0) { float by = g.mdot * (g.fuel.soot + 0.01f); padLife += g.fuel.sootLife * by; padBy += by; box.life = padLife / padBy; } if (g.fuel.soot > 0 && near > 0) box.soot = wetPad == 2 && g.fuel.name == "solid" ? new Color(0.89f, 0.86f, 0.81f) : g.fuel.ash;   /* the white steam in it makes up for the darker tone: the cloud on the pad ends up like the trail above it */
            }
            if (box.pad != null && vent > 0.02f && guns.Count > 0) foreach (var m in box.pad.Mouths())
                {
                    if (jetCount >= 14) break; Vector3d q = m.at - corner; Vector3 p = new Vector3((float)Vector3d.Dot(q, box.E), (float)Vector3d.Dot(q, box.U), (float)Vector3d.Dot(q, box.N)), d = new Vector3((float)Vector3d.Dot(m.dir, box.E), (float)Vector3d.Dot(m.dir, box.U), (float)Vector3d.Dot(m.dir, box.N)); float surge = vent * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5, jetCount * 3.7f)); int j = jetCount++ * 4; Color f = guns[0].fuel.flame * (0.5f * vent);
                    jd[j] = new Vector4(p.x, p.y, p.z, m.wide); jd[j + 1] = new Vector4(d.x, d.y, d.z, 16 + 44 * vent); jd[j + 2] = new Vector4(100 * surge, -16 * surge, 0, 0); jd[j + 3] = new Vector4(f.r, f.g, f.b, 7);
                }
            bool stirred2 = busy; foreach (var bm in booms) if (bm.age < 1.2f) stirred2 = true; box.still = stirred2 ? 0 : box.still + dt; if (Bursts(corner, dt) > 0) busy = true; jets.SetData(jd); if (dt > 0) { Vector3 s = SunLocal; box.Step(Mathf.Min(dt, 0.05f),  new Vector3((float)Vector3d.Dot(s, box.E), (float)Vector3d.Dot(s, box.U), (float)Vector3d.Dot(s, box.N)), busy); }
            if (box.dead || cam != null && ((Vector3d)cam.transform.position - World(box.at)).magnitude > 40000) { box.Free(); box = null; }
        }
        const float Bare = 0.12f;   // dust on a moon without air behaves as in the air of Duna (its density against Kerbin)
        internal string footNote = ""; int wetPad; Collider padHit; bool airless; float digs, thickNow = 1; public static string groundNote = ""; static bool Launch(Collider c) { for (var t = c.transform; t != null; t = t.parent) { string n = t.name; if (n.IndexOf("launchpad", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("LaunchPad", StringComparison.OrdinalIgnoreCase) >= 0) return true; } return false; }
        Vector3 Into(Box b, Vector3 world) { Vector3d l = (Vector3d)LocalDir(world); return new Vector3((float)Vector3d.Dot(l, b.E), (float)Vector3d.Dot(l, b.U), (float)Vector3d.Dot(l, b.N)); }
        // bright smoke round a flame goes nearly white in real footage, not orange: many bounces and an over-bright picture
        static Color Whiter(Color c) { float m = c.grayscale * 1.05f; return Color.Lerp(c, new Color(m, m, m), 0.5f); }
        void SetJet(int i, Vector3 p, Vector3 d, Gun g, float reach, float soot, float steam, float dust)
        {
            float flick = 0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 11, i * 7.3f), lamp = 6 + 0.018f * Mathf.Sqrt(g.thrust); float thin = Mathf.Lerp(0.3f, 1, Mathf.Sqrt(Mathf.Clamp01((float)(body.GetPressure((g.pos - (Vector3)origin).magnitude - body.Radius) / 101.3)))); Color c = Whiter(g.fuel.flame) * flick * thin * Mathf.Clamp01(g.thrust / 60000); jd[i * 4] = new Vector4(p.x, p.y, p.z, g.r0); jd[i * 4 + 1] = new Vector4(d.x, d.y, d.z, reach); jd[i * 4 + 2] = new Vector4(62, soot, steam, dust); jd[i * 4 + 3] = new Vector4(c.r, c.g, c.b, lamp);
        }
        // feels for the ground below a piece of smoke and for hills and buildings in its way. Smoke far above everything is only asked again when it could have got there
        void Feel(ref Node q, float r, Vector3 speed)
        {
            Vector3 w = (Vector3)World(q.pos), up = (w - (Vector3)origin).normalized, go = Dir((Vector3d)speed); float fast = go.magnitude, rest = q.far > 0 ? Mathf.Min(r * 0.12f, 5) : Mathf.Min(r * 0.45f, 40), clear = 300; RaycastHit hit; const int solid = 1 << 15;
            float over = Mathf.Min(25, 6 + r); bool roof = Physics.Raycast(w, up, out hit, over, solid, QueryTriggerInteraction.Ignore); if (roof) over = Mathf.Max(hit.distance - 0.2f, 0.1f);
            if (Physics.Raycast(w + up * over, -up, out hit, over + 300, solid, QueryTriggerInteraction.Ignore)) { float h = hit.distance - over; clear = h - rest; if (clear < fast * 0.35f + 1) { q.bed = LocalDir((Vector3d)hit.normal); q.sunk = Mathf.Max(-clear, 0); } else { q.bed = Vector3.zero; q.sunk = 0; } } else { q.bed = Vector3.zero; q.sunk = 0; }
            Vector3 old = q.wall; q.wall = Vector3.zero; q.stuck = 0; if (old != Vector3.zero || fast > 0.3f) for (int k = old != Vector3.zero ? 0 : 1; k < 2 && q.wall == Vector3.zero; k++) { if (k == 1 && fast <= 0.3f) break; Vector3 d = k == 0 ? -Dir((Vector3d)old) : go / fast; float ahead = rest + fast * 0.35f; if (Physics.Raycast(w, d, out hit, ahead, solid, QueryTriggerInteraction.Ignore)) { if (Vector3.Dot(hit.normal, up) < 0.7f) { q.wall = LocalDir((Vector3d)hit.normal); q.stuck = Mathf.Clamp(rest + Vector3.Dot(d, hit.normal) * hit.distance, 0, rest); } clear = 0; } }
            q.look = q.age + (clear < 5 ? 0.12f : Mathf.Clamp((clear - 5) / (fast + 12), 0.12f, 1.5f));
        }
        internal void Wipe() { Unray(); queued.Clear(); victim = null; splashes.Clear(); wetted.Clear(); treads.Clear(); trails.Clear(); lamps.Clear(); chunks.Clear(); streaks.Clear(); hearts.Clear(); streakLeft = 0; streakTime = -9; Sound.Clear(); booms.Clear(); shocks.Clear(); pushes.Clear(); Unfilm(); recentAir.Clear(); bits.Clear(); leaks.Clear(); hulls.Clear(); moving.Clear(); spent.Clear(); burnt.Clear(); box?.Free(); box = null; gone?.Free(); gone = null; nodeCount = 0; Hooks.wakes.Clear(); framed = false; }

        float lampTh; Vessel lampOf; Vector3d lampAt; Vector3 lampDir; Color lampCol; Vector4 glowAt, glowCol, glowDir; RenderTexture map; Vector3d mapAt; Vector3 mapSun; int mapRow; float sunMost = 0.9f; CelestialBody sunOf; const float MapHalf = 2500; static float dayRise = 2.5f, dayLow = 0.32f, dusk = 3f;   // how much sky light smoke gets with the sun near the horizon
        static readonly int A = Shader.PropertyToID("_BillowA"), B = Shader.PropertyToID("_BillowB"), C = Shader.PropertyToID("_BillowC"), Z = Shader.PropertyToID("_BillowZ");
        static Vector4 V(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);
        void Pre(Camera c) { if (FlightCamera.fetch == null || c != FlightCamera.fetch.mainCamera) return; watch.Restart(); try { Paint(c); } finally { cpu += watch.Elapsed.TotalMilliseconds; } }
        void Paint(Camera c)
        {
            if (FlightCamera.fetch == null || c != FlightCamera.fetch.mainCamera || cs == null) return; cam = c; if (hung != cam) { if (hung != null && cb != null) hung.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, cb); if (cb == null) cb = new CommandBuffer { name = "Billow" }; cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cb); hung = cam; } cb.Clear();
            if (hide || !Options.on || body == null || MapView.MapIsEnabled || trails.Count == 0 && splashes.Count == 0 && nears.Count == 0 && box == null && gone == null && shocks.Count == 0 && !Filmed && !Raying && painted) return; painted = true; Basis(); cam.depthTextureMode |= DepthTextureMode.Depth;
            Vector3d eye = Local(cam.transform.position); if (box != null) { fE = box.E; fU = box.U; fN = box.N; fAt = box.at; framed = true; } else if (!framed || (eye - fAt).magnitude > 300000) { fAt = eye; fU = eye.normalized; fN = (new Vector3d(0, 0, 1) - fU * fU.z).normalized; fE = Vector3d.Cross(fN, fU).normalized; if (Vector3d.Dot(Vector3d.Cross(fE, fU), fN) < 0) fE = -fE; framed = true; }
            if (!held || trails.Count == 0) { nE = fE; nU = fU; nN = fN; nAt = fAt; held = true; } Vector3d corner = box != null ? box.Corner : eye; Vector3 sunF = F((Vector3d)SunLocal);
            // trails: newest end is tied to the nozzle
            line.Clear(); foreach (var t in trails) if (t.exhaust) line.Add(t); foreach (var t in trails) if (!t.exhaust) line.Add(t);   // engines first: if there is no room for all, a wisp of debris is missing, not the trail of the rocket
            int n = 0; float thinnest = 2.4f * 2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(Options.Small(Screen.height), 100); Vector3 heat = Vector3.zero; foreach (var t in line)
            {
                if (t.n.Count == 0) continue; float clear = t.n[t.n.Count - 1].gas > 0 ? Clear(t, eye) : 1; if (clear < 0.01f) continue; float into = t.kind == "bit" ? 0.45f : t.kind == "puff" ? 0.16f : 0; if (into > 0) { if (t.born < 0) t.born = Time.time; into = Mathf.SmoothStep(0, 1, (Time.time - t.born + 0.02f) / into); } else into = 1; int last = -1, run = 0, start = n; Vector3d lp = Vector3d.zero; Vector3 lc = Vector3.zero; float lr = 0, lx = 0;
                for (int i = 0; i <= t.n.Count && n < MaxNodes; i++)
                {
                    bool tip = i == t.n.Count; if (tip && !t.live) break; if (tip && Streams(t, start, ref n, corner, eye)) break; var q = tip ? t.head : t.n[i]; Vector3d wp; float r, x; if (tip) { q.age = 0; wp = q.pos; r = Trail.Radius(ref q); x = Trail.Ext(ref q, r); } else { t.Shown(i, out wp, out r, out x); q.carry = t.Carried(i); } x *= into * clear; if (q.gas > 0) { float least = (float)(wp - eye).magnitude * thinnest; if (r < least) { x *= r * r / (least * least); r = least; } }   /* gas near space is seen from very far: thinner than a pixel it broke up into dots. It is drawn as wide as that, and fainter */
                    // seen from here, does this node change anything? If it sits on the line between the last one drawn and the next, leave it out
                    if (last >= 0 && i < t.n.Count - 2 && run < 30 && q.link && t.n[i + 1].link && q.age > 1.5f && (q.shine <= 0 || q.cond > 0 && Glow(ref q) < 0.004f) && q.glow * Mathf.Exp(-q.age * q.cool) > -0.05f && (q.lit <= 0 || Trail.Heat(ref q) < 0.02f)) { Vector3d b; float br, bx2; t.Shown(i + 1, out b, out br, out bx2); Vector3d ab = b - lp; double s = Vector3d.Dot(wp - lp, ab) / Math.Max(ab.sqrMagnitude, 1e-6); if (s > 0 && s < 1) { double off = (lp + ab * s - wp).magnitude, see = Math.Max((wp - eye).magnitude, 1); float rs = Mathf.Lerp(lr, br, (float)s), xs = Mathf.Lerp(lx, bx2, (float)s), bow = Mathf.Max(1, (run + 2f) * (run + 2) / (4 * (run + 1f)));   /* how much further the middle of the whole stretch left out lies from the line than this last piece of it: without it a far trail that curves was drawn as straight pieces with corners */
                        if (off * bow < see * 0.0006 + r * 0.01 && Mathf.Abs(rs - r) * bow < see * 0.0006 + r * 0.02f && Mathf.Abs(xs - x) * bow < x * 0.08f && (Vector3.Lerp(lc, t.Carried(i + 1) + Trail.Wander(t.n[i + 1].odo), (float)s) - q.carry - Trail.Wander(q.odo)).magnitude * bow < see * 0.0006 + r * 0.01f) { run++; continue; } } }
                    last = i; run = 0; lp = wp; lr = r; lx = x; lc = q.carry + Trail.Wander(q.odo); float hot = Trail.Heat(ref q); Vector3 p = F(wp - corner); Color a = Trail.Tint(ref q); nd[n * 3] = V(p, r); nd[n * 3 + 1] = new Vector4(x, hot, Past(q.vel), tip || i == t.n.Count - 1 && !t.live || !q.link ? 0 : t.kind == "dust" ? 0.7f : t.kind == "puff" ? 0.6f : 1); nd[n * 3 + 2] = new Vector4(a.r, a.g, a.b, q.shine > 0 ? Glow(ref q) / r : q.shine); Twin(ref q, n, i); { bool fresh = t.live && t.exhaust && q.far > 0 && q.age < 1.2f; Mouth(n, fresh ? t.head.mouth : 0, fresh ? F(t.head.pos - corner) : Vector3.zero, fresh ? F((Vector3d)t.head.jet).normalized : Vector3.up, q.gas > 0 ? q.focus > 0 ? -2 - 0.95f * Mathf.Exp(-q.age / 0.5f) : -1 - 0.8f * Mathf.SmoothStep(0, 1, q.age / 1.6f) : Trail.Rough(q.mouth, Trail.Away(ref q), q.long1) * Calm(q.free)); } n++;
                    if (tip && q.focus > 0 && n < MaxNodes - 11)
                    {
                        nd[(n - 1) * 3 + 1].w = 1; Vector3 ahead = -F((Vector3d)q.jet).normalized; Vector4 y0 = nd[(n - 1) * 3 + 1], c0 = nd[(n - 1) * 3 + 2]; for (int j = 1; j <= 9; j++) { float z = 1 - (1 - j / 9.2f) * (1 - j / 9.2f), rj = 2 * q.focus * Mathf.Sqrt(1 - z); nd[n * 3] = V(p + ahead * (z * q.focus), rj); nd[n * 3 + 1] = new Vector4(x, 0, y0.z, j < 9 ? 1 : 0); nd[n * 3 + 2] = c0; Twin(ref q, n, i); Mouth(n, 0, Vector3.zero, Vector3.up, -2 - 0.95f * (1 - z)); n++; }
                        continue;
                    }
                    // fresh exhaust widens many times over between two pieces, so its density must not be drawn as a straight line: put in the steps between, each with its own age
                    if (q.far <= 0 || !q.link || tip || i == t.n.Count - 1 && !t.live || i < t.n.Count - 1 && t.n[i + 1].age > 0.35f) continue; var e = i == t.n.Count - 1 ? t.head : t.n[i + 1]; float e0 = i == t.n.Count - 1 ? 0 : e.age; Vector3d drift = q.pos - q.from - (Vector3d)q.jet * (Trail.Flown(ref q, q.age) / Mathf.Max(q.jet.magnitude, 0.01f)); int most = e0 <= 0 ? 10 : 2; bool tipEnd = i == t.n.Count - 1; Vector3d drift0 = tipEnd ? Vector3d.zero : e.pos - e.from - (Vector3d)e.jet * (Trail.Flown(ref e, e.age) / Mathf.Max(e.jet.magnitude, 0.01f));   // both ends have drifted: leaving out the newer one bunched the smoke up at every piece
                    for (int j = most; j > 0 && n < MaxNodes - 2; j--)
                    {
                        float f = Mathf.Pow(j / (most + 1f), e0 <= 0 ? 2.3f : 1); var m = q; m.age = Mathf.Lerp(e0, q.age, f); Vector3d at = (i == t.n.Count - 1 ? e.pos : e.from) * (1 - f) + q.from * f + drift0 * (1 - f) + drift * f + (Vector3d)q.jet * (Trail.Flown(ref m, m.age) / Mathf.Max(q.jet.magnitude, 0.01f)); float mr = Trail.Radius(ref m); Color mc = Trail.Tint(ref m);
                        nd[n * 3] = V(F(at - corner), mr); nd[n * 3 + 1] = new Vector4(Trail.Ext(ref m, mr), Trail.Heat(ref m), m.age, 1); nd[n * 3 + 2] = new Vector4(mc.r, mc.g, mc.b, m.shine > 0 ? m.shine * Mathf.Exp(-m.age * m.dim) / mr : m.shine); m.turn = Mathf.Lerp(e.turn, q.turn, f); m.odo = Mathf.Lerp(e.odo, q.odo, f); m.roll = Mathf.Lerp(e.roll, q.roll, f); m.carry = Vector3.Lerp(tipEnd ? Vector3.zero : e.carry, q.carry, f); m.coil = Mathf.Lerp(e.coil, q.coil, f); Twin(ref m, n, i); { bool fresh = t.live && t.exhaust && m.age < 1.2f; Mouth(n, fresh ? t.head.mouth : 0, fresh ? F(t.head.pos - corner) : Vector3.zero, fresh ? F((Vector3d)t.head.jet).normalized : Vector3.up, Trail.Rough(m.mouth, Trail.Away(ref m), m.long1) * Calm(m.free)); } n++;
                    }
                }
                nd[(n - 1) * 3 + 1].w = 0;
            }
            // a trail thinner than a point of the picture is drawn a point wide and fainter by as much: rays used to miss it here and there, so far trails were dotted and flickered
            { float px = 1.3f * 2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(Options.Small(cam.pixelHeight), 1); Vector3 ce = F(eye - corner); for (int i = 0; i < n; i++) { Vector4 e = nd[i * 3]; float r = e.w, need = px * ((Vector3)e - ce).magnitude; if (r >= need || r <= 0) continue; float s = r / need, tau = 2 * r * nd[i * 3 + 1].x, k2 = s * s; nd[i * 3].w = need; nd[i * 3 + 1].x *= k2 * (tau > 0.01f ? (1 - Mathf.Exp(-tau)) / tau : 1); if (nd[i * 3 + 2].w > 0) nd[i * 3 + 2].w *= k2; } }
            nodeCount = n; nd[n * 3] = box != null ? V(new Vector3(0.5f, 0.6f, 0.5f).Times(box.Size), 1) : Vector4.zero; nd[n * 3 + 1] = Vector4.zero; nd[n * 3 + 2] = Vector4.zero; nodes.SetData(nd, 0, 0, (n + 1) * 3); tw2[n * 3] = tw2[n * 3 + 2] = Vector4.zero; tw2[n * 3 + 1] = new Vector4(0, 0, 0, 1); twin.SetData(tw2, 0, 0, (n + 1) * 3); cb.SetComputeBufferParam(cs, k["March"], "_Twin", twin); Mouth(n, 0, Vector3.zero, Vector3.up, 1); mouths.SetData(mo, 0, 0, (n + 1) * 2); cb.SetComputeBufferParam(cs, k["March"], "_Mouth", mouths); int near = NearVectors(corner, eye); cb.SetComputeVectorParam(cs, "_Wk", new Vector4(near, haze, 0, 0)); cb.SetComputeVectorArrayParam(cs, "_WkA", wkA); cb.SetComputeVectorArrayParam(cs, "_WkB", wkB); cb.SetComputeVectorArrayParam(cs, "_WkC", wkC); cb.SetComputeVectorArrayParam(cs, "_WkD", wkD); cb.SetComputeVectorArrayParam(cs, "_WkE", wkE); cb.SetComputeTextureParam(cs, k["Lay"], "_NoiseTex", noise);
            {   // the light of the strongest craft's engines. Not the middle of all engines that burn: a dropped booster would pull it away from the rocket
                Vessel most = null; float top = 0; foreach (var g in guns) { var v = g.part != null ? g.part.vessel : null; if (v == null || v == most) continue; float sum = 0; foreach (var o in guns) if (o.part != null && o.part.vessel == v) sum += o.thrust; if (v == FlightGlobals.ActiveVessel) sum *= 1.5f; if (sum > top) { top = sum; most = v; } }
                float th = 0; Vector3 at = Vector3.zero, along = Vector3.zero; Color gc = Color.black; foreach (var g in guns) if (g.part != null && g.part.vessel == most) { th += g.thrust; at += (g.pos + g.dir * (1.5f + 0.006f * Mathf.Sqrt(g.thrust))) * g.thrust; gc += g.fuel.flame * g.thrust; along += g.dir * g.thrust; }
                bool burns = th > 8000; if (burns && most != lampOf && lampTh > Mathf.Max(8000, 0.12f * th)) burns = false;   /* another craft takes over only once the old light has faded: with the main engine off it hopped to a booster far away */ if (burns) { lampOf = most; lampAt = Local(at / th); lampCol = gc / th; lampDir = LocalDir((Vector3d)along.normalized); } if (!burns) th = 0; lampTh += (th - lampTh) * (1 - Mathf.Exp(-Time.deltaTime / (th > lampTh ? 0.6f : 1.6f))); th = lampTh;   // boosters that leave or engines that stop took half the light off the smoke within one picture: it went from flat white to dark with shadows
                if (th > 8000) { at = (Vector3)World(lampAt); gc = lampCol; float flick = 0.88f + 0.24f * Mathf.PerlinNoise(Time.time * 13, 3.3f), thin = Mathf.Lerp(0.3f, 1, Mathf.Sqrt(Mathf.Clamp01((float)(body.GetPressure((at - (Vector3)origin).magnitude - body.Radius) / 101.3)))); glowAt = V(F(Local(at) - corner), 25 + 0.15f * Mathf.Sqrt(th)); gc = Whiter(gc); glowCol = new Vector4(gc.r, gc.g, gc.b, 0) * (0.9f * flick * thin * Mathf.Clamp01(th / 150000)); glowCol.w = 1; float flame = 8 + 0.035f * Mathf.Sqrt(th); if (most != null && most.heightFromTerrain >= 0) flame = Mathf.Min(flame, Mathf.Max(most.heightFromTerrain * 0.8f, 1)); glowDir = V(F((Vector3d)lampDir), flame); } else glowCol = Vector4.zero;
            }
            if (box == null) { jetCount = 0; foreach (var g in guns.OrderByDescending(x => x.thrust).Take(4)) SetJet(jetCount++, F(Local(g.pos) - corner), F((Vector3d)LocalDir(g.dir)), g, 1, 0, 0, 0); } int lamp = jetCount; Lamps(corner, ref lamp); jets.SetData(jd);
            int w = cam.pixelWidth, h = cam.pixelHeight, w2 = Options.Small(w), h2 = Options.Small(h); PictureW = w2; PictureH = h2; int tw = (w2 + 15) / 16, thh = (h2 + 15) / 16; if (tiles == null || tw != tileW || thh != tileH) { tiles?.Release(); tiles = new ComputeBuffer(tw * thh * 1002, 4); tileW = tw; tileH = thh; }
            // rays from the camera's rotation and lens only: going through world positions rounds differently every frame and the whole picture shakes
            var lens = cam.projectionMatrix; var lookM = cam.worldToCameraMatrix;   // the matrix, not the transform: camera shake lives only there
            Vector3 cf = F(LocalDir(-(Vector3)lookM.GetRow(2))), cr = F(LocalDir((Vector3)lookM.GetRow(0))), cu = F(LocalDir((Vector3)lookM.GetRow(1))); Func<float, float, Vector3> R = (x, y) => cf + cr * ((2 * x - 1 + lens.m02) / lens.m00) + cu * ((2 * y - 1 + lens.m12) / lens.m11); Vector3 r0 = R(0, 0), rx = R(1, 0) - r0, ry = R(0, 1) - r0; float tileTan = 11.5f * ry.magnitude / h2;
            var cloudAt = Hooks.CloudDistance(cam); bool count = Report.Counting(this); if (count) cb.SetBufferData(tally, new uint[4]);
            Action<string, Vector4> S = (a, v) => cb.SetComputeVectorParam(cs, a, v); Vector3 up = (Dir(eye)).normalized;
            Action BoxVectors = () => {
            S("_N", new Vector4(Box.NX, Box.NY, Box.NZ, box != null ? box.cell : 1)); S("_T", new Vector4(0, 0, box != null ? box.fade : 1, box != null ? box.fire : 0)); S("_Grid", new Vector4(jetCount, box != null ? 1 : 0, n, 0)); S("_Sun", V(sunF, Sigma)); S("_Open", new Vector4(box != null && box.open ? 1 : 0, gone != null && gone.open ? 1 : 0, Night(eye), 0)); S("_Cam", V(F(eye - corner), cam.nearClipPlane)); S("_Ray0", V(r0, cam.farClipPlane)); S("_RayX", rx); S("_RayY", ry); S("_Img", new Vector4(w2, h2, Options.Limit, box != null ? box.grain : 0)); S("_Qual", new Vector4(Options.Step, count ? 1 : 0, cloudAt != null ? 1 : 0, Hurry(eye))); S("_Full", new Vector4(w, h, tw, tileTan)); S("_Earth", box != null ? (Vector4)box.Soil : Vector4.one); S("_Old", box != null ? (Vector4)box.soot : Vector4.one);
            Vector3d no = corner - fAt; Vector3 nf = new Vector3(Mod(Vector3d.Dot(no, fE)), Mod(Vector3d.Dot(no, fU)), Mod(Vector3d.Dot(no, fN))); S("_Noise", V(nf, (float)(clock % 4096))); for (int i = 0; i < 3; i++) { Vector3d sk = nE * skew[i].x + nU * skew[i].y + nN * skew[i].z; S("_Skew" + i, V(F(sk), Mod(Vector3d.Dot(corner - nAt, sk)))); } S("_Planet", V(F(-corner), (float)body.Radius)); }; BoxVectors();
            // the game dims the sun for the whole scene once it has set at the camera; smoke high up still sees all of it
            if (sunOf != body) { sunOf = body; sunMost = 0.9f; } if (Vector3.Dot(-sun.transform.forward, up) > 0) sunMost = sun.intensity; Color sc = sun.color * sunMost * 0.95f;
            S("_Glow", glowAt); S("_GlowCol", glowCol); S("_GlowDir", glowDir); S("_Air", new Vector4(body.atmosphere ? (float)(body.atmospherePressureSeaLevel / 101.3) : 0, body.atmosphere ? (float)(body.atmosphereDepth / 12) : 1, Options.shadows ? 0.85f * Mathf.Clamp01(sun.intensity / sunMost) : 0, body.atmosphere && body.atmosphereContainsOxygen ? 1 : 0)); S("_SunCol", sc); var amb = new Color[2]; RenderSettings.ambientProbe.Evaluate(new[] { up, -up }, amb); float mu = Vector3.Dot(-sun.transform.forward, up), low = Mathf.SmoothStep(0, 1, (mu + 0.12f) / 0.14f) * Mathf.SmoothStep(0, 1, (0.26f - mu) / 0.22f), day = Mathf.Clamp01(mu * Mathf.Lerp(2, dayRise, low) + Mathf.Lerp(0.15f, dayLow, low)), lum = (sun.color * sun.intensity).grayscale * day; Color skyc = new Color(0.026f, 0.028f, 0.035f) + amb[0] + Color.Lerp(new Color(0.30f, 0.34f, 0.41f), new Color(0.35f, 0.345f, 0.36f), low) * lum; Color gndc = new Color(0.022f, 0.024f, 0.03f) + amb[1] + new Color(0.15f, 0.15f, 0.12f) * lum; SkyLight(up, lum, ref skyc, ref gndc); { Color g = Ground.Lit(body) * (sun.color * (sun.intensity * Mathf.Clamp01(mu))); gndc += g * 0.9f; skyc += g * 0.45f; } S("_SkyX", skyAxes[0]); S("_SkyY", skyAxes[1]); S("_SkyZ", skyAxes[2]); S("_SkyCol", new Vector4(skyc.r, skyc.g, skyc.b, 1 + dusk * low * (1 - 0.8f * skyTrust))); S("_GndCol", gndc);
            var vol = Shader.GetGlobalTexture("lightVolume"); bool has = vol != null && vol.dimension == TextureDimension.Tex3D; float i1 = Shader.GetGlobalFloat("innerLightVolumeRadius"), i2 = Shader.GetGlobalFloat("outerLightVolumeRadius"); has &= i1 > body.Radius * 0.9 && i2 > i1 && i1 < body.Radius * 1.2;
            if (has) { Matrix4x4 m = Shader.GetGlobalMatrix("worldToParaboloid"); Vector3 o = (Vector3)World(corner) - (Vector3)Shader.GetGlobalVector("paraboloidPosition"), e2 = m.MultiplyVector(Dir(fE)), u2 = m.MultiplyVector(Dir(fU)), n2 = m.MultiplyVector(Dir(fN)), q = m.MultiplyVector(o); for (int i = 0; i < 3; i++) S("_Cloud" + i, new Vector4(e2[i], u2[i], n2[i], q[i])); } S("_Cloud3", new Vector4(i1, i2, 0, has ? 1 : 0));
            var ct = has ? Hooks.CloudPicture(cam) : null; bool deck = ct != null; S("_Deck", new Vector4((float)body.Radius + 1500, (float)body.Radius + 5000, deck ? 1 : 0, deck ? ct.width : 1));
            Texture cv = has ? vol : noise; RenderTargetIdentifier depth = cam.actualRenderingPath == RenderingPath.DeferredShading ? new RenderTargetIdentifier(BuiltinRenderTextureType.ResolvedDepth) : new RenderTargetIdentifier(BuiltinRenderTextureType.Depth), tgt = BuiltinRenderTextureType.CameraTarget; int kl = k["NodeLight"], kb = k["Bin"], km = k["March"], ky = k["Lay"];
            cb.SetComputeBufferParam(cs, kl, "_Nodes", nodes); cb.SetComputeBufferParam(cs, kl, "_OutL", nodeL); cb.SetComputeTextureParam(cs, kl, "_CloudVol", cv); cb.DispatchCompute(cs, kl, (n + 64) / 64, 1, 1);
            cb.SetComputeBufferParam(cs, kb, "_Nodes", nodes); cb.SetComputeBufferParam(cs, kb, "_OutTiles", tiles); cb.DispatchCompute(cs, kb, (tw + 7) / 8, (thh + 7) / 8, 1);
            if (cam.actualRenderingPath == RenderingPath.DeferredShading && (!Ground.waiting || Time.time - Ground.probed > 2) && Time.time - Ground.askedAt < 1 && Time.time - Ground.probed > 0.4f)
            {
                Ground.probed = Time.time; Ground.waiting = true; Vector3 c0 = (Vector3)World(Ground.asked), un = Ground.askedUp, u1 = Vector3.Cross(un, Mathf.Abs(un.y) < 0.9f ? Vector3.up : Vector3.right).normalized, u2 = Vector3.Cross(un, u1); var pts = new Vector4[16]; float spin = UnityEngine.Random.value * 6.28f;
                for (int i = 0; i < 16; i++) { float a = spin + i * 2.4f, away = 9 + i * 2.2f; RaycastHit hs; if (Physics.Raycast(c0 + (u1 * Mathf.Cos(a) + u2 * Mathf.Sin(a)) * away + un * 25, -un, out hs, 50, 1 << 15, QueryTriggerInteraction.Ignore)) pts[i] = V(F(Local(hs.point) - corner), 1); }
                if (soilB == null) soilB = new ComputeBuffer(4, 4); int kg = k["Soil"]; cb.SetComputeVectorArrayParam(cs, "_SoilAt", pts); cb.SetComputeTextureParam(cs, kg, "_Depth", depth); cb.SetComputeTextureParam(cs, kg, "_Skin", BuiltinRenderTextureType.GBuffer0); cb.SetComputeBufferParam(cs, kg, "_Stats", soilB); cb.DispatchCompute(cs, kg, 1, 1, 1); var bodyNow = body; Vector3d atNow = Ground.asked; cb.RequestAsyncReadback(soilB, q => Ground.Seen(bodyNow, atNow, q.hasError ? null : q.GetData<float>().ToArray()));
            }
            RockPass(cb, corner, S, depth, w, h);
            if (fog == null) { fog = new ComputeBuffer(2, 16); fog.SetData(new Vector4[2]); } { int kh = k["Haze"]; bool both = deck && cloudAt != null; S("_FogT", new Vector4(1 - Mathf.Exp(-Time.unscaledDeltaTime / 0.4f), both && storm ? 1 : 0, 0, 0)); cb.SetComputeBufferParam(cs, kh, "_FogOut", fog); cb.SetComputeTextureParam(cs, kh, "_Depth", depth); cb.SetComputeTextureParam(cs, kh, "_Clouds", deck ? ct : Texture2D.whiteTexture); cb.SetComputeTextureParam(cs, kh, "_CloudAt", both ? cloudAt : Texture2D.whiteTexture); cb.DispatchCompute(cs, kh, 1, 1, 1); cb.SetComputeBufferParam(cs, km, "_FogIn", fog); cb.SetComputeBufferParam(cs, ky, "_FogIn", fog); }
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
            bool pair = gone != null && !gone.dead; if (pair) { Vector3d gc = gone.Corner, go = gc - gone.at; Vector3 gs = gone.Size, mid = F(gc + gone.E * (gs.x * 0.5) + gone.U * (gs.y * 0.5) + gone.N * (gs.z * 0.5) - corner); S("_B2", V(mid - gs * 0.5f, gone.cell)); S("_B2n", V(new Vector3(Mod(Vector3d.Dot(go, gone.E)), Mod(Vector3d.Dot(go, gone.U)), Mod(Vector3d.Dot(go, gone.N))), gone.grain)); Vector4 gk = gone.soot; gk.w = gone.Cut; S("_B2c", gk); S("_Earth2", gone.Soil); S("_B2t", new Vector4(gone.fade, gone.fire, 0, 0)); } else S("_B2", Vector4.zero);
            cb.SetComputeTextureParam(cs, km, "_Smoke2", pair ? gone.sA : noise); cb.SetComputeTextureParam(cs, km, "_Light2", pair ? gone.lit : noise); cb.SetComputeTextureParam(cs, km, "_Flow2A", pair ? gone.fA : noise); cb.SetComputeTextureParam(cs, km, "_Flow2B", pair ? gone.fB : noise); cb.SetComputeTextureParam(cs, km, "_FlowA", box != null ? box.fA : noise); cb.SetComputeTextureParam(cs, km, "_FlowB", box != null ? box.fB : noise);
            S("_Flow", box != null ? box.FlowNow : Vector4.zero); S("_Flow2", pair ? gone.FlowNow : Vector4.zero); S("_Seed", new Vector4(box != null ? box.seedB : 0, pair ? gone.seedB : 0, box != null ? box.pale : 0, pair ? gone.pale : 0));
            FilmVectors(corner, cb, (name, val) => S(name, val)); RayVectors(corner, cb, S); SplashVectors(corner, eye, cb, S); int waves = Shocks(corner); if (waves > 0) { cb.SetComputeVectorArrayParam(cs, "_Shock0", sh0); cb.SetComputeVectorArrayParam(cs, "_Shock1", sh1); }
            Action Main = () => { S("_Grid", new Vector4(lamp, box != null ? 1 : 0, n, waves)); Draw(box, tiles); };
            Main(); if (count) Report.Read(cb, tally);
            cb.ReleaseTemporaryRT(A); cb.ReleaseTemporaryRT(B); cb.ReleaseTemporaryRT(C); cb.ReleaseTemporaryRT(Z);
        }
        static float Mod(double v) { v %= 16384; return (float)(v < 0 ? v + 16384 : v); }
    }
    static class Ext { public static Vector3 Times(this Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
}
