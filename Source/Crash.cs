using System; using System.Collections.Generic; using System.Diagnostics; using HarmonyLib; using UnityEngine;
namespace Billow
{
    // A crash destroys dozens of parts in one physics step, and the game stood still for a third of a second. Here they wait in line and go within a small share of each frame.
    // Outer parts first: a part that dies with others still attached makes a new craft out of each of them, only for that to die as well.
    // The same goes for joints that snap: the part is loose at once, but making a craft of its own out of it waits, and is not done at all if the part is about to blow up
    static class Crash
    {
        class Due { public Part part; public float offset, since; public bool drown; public double high; }
        // a part that waits in line goes on sinking, and a blast deep under water is small: the blast counts from where the part was when it was due
        class Sunk { public Vector3d at; public float by, time; } static readonly List<Sunk> sunk = new List<Sunk>(); static double High(Part p) => p.vessel.mainBody.GetAltitude(p.transform.position);
        static void Sank(Due d) { var b = d.part.vessel != null ? d.part.vessel.mainBody : null; if (b == null || !b.ocean) return; double now = High(d.part); sunk.RemoveAll(s => Time.time - s.time > 2); if (now < 0 && d.high > now + 0.5) sunk.Add(new Sunk { at = b.GetRelSurfacePosition(d.part.transform.position), by = (float)(d.high - now), time = Time.time }); }
        // fuel (kg) in the parts that the sea has broken and that still wait
        internal static float Waiting() { double m = 0; foreach (var q in due) if (q.part != null && q.part.State != PartStates.DEAD && (q.drown || q.high < 5)) m += q.part.resourceMass; return (float)(m * 1000); }
        internal static float Sank(CelestialBody b, Vector3 pos) { if (sunk.Count == 0) return 0; Vector3d l = b.GetRelSurfacePosition(pos); double near = 40; float by = 0; foreach (var s in sunk) { double q = (s.at - l).magnitude; if (Time.time - s.time < 2 && q < near) { near = q; by = s.by; } } return by; }
        static readonly List<Due> due = new List<Due>(), loose = new List<Due>(); static readonly HashSet<Part> waiting = new HashSet<Part>(), snapped = new HashSet<Part>(); static bool now; static readonly Stopwatch watch = new Stopwatch();
        public static int queued, splits, most; public static float longest; public static double spent, worst; public static string slow = "";   // for tests
        // Safety: a game that does not need this is left alone. Parts go the normal way until a frame has spent its share on them; what waits goes at once before the game is saved;
        // after a few errors, or beside a multiplayer mod (which must see every part die in its own frame), it is off for the rest of the session
        static double Free => Tune.crashMs.v; static int faults, frame = -1, deep; static double used, start; static bool off; static readonly Stopwatch clock = Stopwatch.StartNew(); static bool On => Options.smooth && !off && Core.Working;
        static double Used { get { if (frame != Time.frameCount) { frame = Time.frameCount; used = 0; } return used; } }
        static void Begin(out bool __state) { __state = deep++ == 0; if (__state) start = clock.Elapsed.TotalMilliseconds; }
        static void End(bool __state) { deep = Math.Max(deep - 1, 0); if (__state) { deep = 0; double u = Used; used = u + clock.Elapsed.TotalMilliseconds - start; } }
        static void Fault(Exception e) { UnityEngine.Debug.LogWarning("[Billow] crash: " + e); if (++faults >= 3 && !off) { off = true; UnityEngine.Debug.LogWarning("[Billow] smooth crashes switched off for this session"); Flush(); } }
        public static void Flush() { if (due.Count + loose.Count > 0) Work(true); Late(true); Resume(); }
        static void Late(bool all)   // what was put off until the crash is over
        {
            if (scans.Count > 0) { var l = new List<KeyValuePair<object, System.Reflection.MethodBase>>(scans); scans.Clear(); bool was = now; now = true; try { foreach (var q in l) if (!(q.Key is UnityEngine.Object) || (UnityEngine.Object)q.Key != null) try { q.Value.Invoke(q.Key, null); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] " + q.Value.Name + ": " + e.Message); } } finally { now = was; } }
            while (old.Count > 0) { Guid g = Guid.Empty; foreach (var q in old) { g = q; break; } old.Remove(g); try { files.Invoke(null, new object[] { g }); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] flight data: " + e.Message); } if (!all) break; }
        }
        public static void Link(Harmony h)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { string n = a.GetName().Name; if (n == "LmpClient" || n == "LunaClient" || n == "DarkMultiPlayer") { off = true; UnityEngine.Debug.Log("[Billow] multiplayer: crashes run the normal way"); return; } }
            var made = AccessTools.Constructor(typeof(FlightState), new Type[0]); if (made == null) throw new Exception("no save hook"); h.Patch(made, prefix: new HarmonyMethod(typeof(Crash), nameof(Saving))); GameEvents.onGameSceneLoadRequested.Add(new Door().Shut);
            var m = AccessTools.Method(typeof(Part), "explode", new[] { typeof(float) }); var j = AccessTools.Method(typeof(Part), "OnPartJointBreak"); if (m == null || j == null) throw new Exception("not found");
            h.Patch(m, prefix: new HarmonyMethod(typeof(Crash), nameof(Wait)) { priority = Priority.First }); sees = true; h.Patch(j, prefix: new HarmonyMethod(typeof(Crash), nameof(Snap)) { priority = Priority.First }); foreach (var q in new[] { m, j }) h.Patch(q, prefix: new HarmonyMethod(typeof(Crash), nameof(Begin)) { priority = Priority.First - 1 }, finalizer: new HarmonyMethod(typeof(Crash), nameof(End)));
            var u = AccessTools.Method(typeof(Vessel), "Unload"); if (u != null) h.Patch(u, prefix: new HarmonyMethod(typeof(Crash), nameof(Leaves))); var w = AccessTools.Method(typeof(PartBuoyancy), "FixedUpdate"); if (w != null) try { h.Patch(w, transpiler: new HarmonyMethod(typeof(Crash), nameof(Sea))); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] crashes into water run the normal way: " + e.Message); }
            var hit = AccessTools.Method(typeof(Part), "OnCollisionEnter"); if (hit != null) try { h.Patch(hit, prefix: new HarmonyMethod(typeof(Core), nameof(Core.Bump))); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] hard hits: " + e.Message); }
            // Dynamic Battery Storage counts the whole power supply of every craft again each time any craft changes: only the one that changed, and once per frame, is enough
            var t = AccessTools.TypeByName("DynamicBatteryStorage.VesselDataManager"); m = t == null ? null : AccessTools.Method(t, "RefreshVesselData", new[] { typeof(Vessel) }); if (m != null) { again = m; h.Patch(m, prefix: new HarmonyMethod(typeof(Crash), nameof(Count))); }
            m = AccessTools.Method(typeof(KSP.IO.IOUtils), "RemoveFlightData"); if (m != null && m.IsStatic && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Guid)) { files = m; h.Patch(m, prefix: new HarmonyMethod(typeof(Crash), nameof(File))); }
            // two mods search the whole scene again whenever a craft changes (launch pad effects, window materials): in a crash that is every frame. Once at the end will do
            foreach (var q in new[] { new[] { "GroundBlastFx.", "RequestScan" }, new[] { "ShineFix", "RequestMaterialScan" } }) foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name.StartsWith(q[0].TrimEnd('.'))) try { foreach (var c in a.GetTypes()) { m = c.IsGenericType ? null : AccessTools.DeclaredMethod(c, q[1], new Type[0]); if (m != null && !m.IsAbstract) h.Patch(m, prefix: new HarmonyMethod(typeof(Crash), nameof(Scan))); } } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] " + q[1] + ": " + e.Message); }
        }
        static void Saving() { if (now) return; try { Flush(); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] before saving: " + e); } } class Door { public void Shut(GameScenes s) { try { Clear(); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] leaving: " + e); } } }   // the game's events only take methods of an object
        static bool Ours(Part p) { if (now || !On || due.Count + loose.Count == 0 && Used < Free || p == null || p.State == PartStates.DEAD) return false; var v = p.vessel; return v != null && !v.packed && v.loaded && !v.isEVA && v.vesselType != VesselType.SpaceObject; }
        // A dropped booster whose nose breaks off first becomes a new craft in the game's eyes. It starts that craft frozen, with no speed, so the booster stood there unharmed (or was removed without a blast when far away).
        // What burns in unmanned wreckage that has hit the ground this fast goes up all the same
        class Fate { public Part part; public float time; public bool air; } static readonly List<Fate> fated = new List<Fate>(); const float TooFast = 60; public static int fates;
        static bool Low(Part p) { var b = p.vessel.mainBody; Vector3 at = p.transform.position, up = (at - (Vector3)b.position).normalized; RaycastHit h; return Physics.Raycast(at + up * 30, -up, out h, 55, 1 << 15, QueryTriggerInteraction.Ignore) && !(b.ocean && b.GetAltitude(h.point) < 0); }
        static void Doom(Part p)
        {
            try
            {
                if (!Options.leaks || !Core.Working || p == null || p.State == PartStates.DEAD) return; var v = p.vessel; if (v == null || v == FlightGlobals.ActiveVessel || !v.loaded || v.packed || v.vesselType != VesselType.Debris || v.srfSpeed < TooFast || v.parts.Count < 2 || v.GetCrewCount() > 0 || !Low(p)) return;
                Mix m; bool self, solid; foreach (var q in v.parts) if (q != p && q != null && q.State != PartStates.DEAD && q.resourceMass > 0.05f && !fated.Exists(f => f.part == q) && Burn.In(q, out m, out self, out solid) > 50) fated.Add(new Fate { part = q, time = Time.time });
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] wreckage: " + e.Message); }
        }
        internal static bool Condemned(Part p) => waiting.Contains(p);   // the crash itself has destroyed it, it only waits for its turn
        internal static void Blow(Part p, float wait) { if (p != null && !fated.Exists(f => f.part == p)) fated.Add(new Fate { part = p, time = Time.time + wait - 0.12f, air = true }); }   // wreckage of a hard hit, wherever it is
        static void Fates(Vessel v)   // v: only this craft, at once (the game is about to remove it)
        {
            for (int i = fated.Count - 1; i >= 0; i--)
            {
                if (i >= fated.Count) continue; var f = fated[i]; var p = f.part; if (p == null || p.State == PartStates.DEAD || p.vessel == null) { fated.RemoveAt(i); continue; } if (v != null ? p.vessel != v : Time.time - f.time < 0.12f) continue;
                fated.RemoveAt(i); if (waiting.Contains(p) || p.vessel == FlightGlobals.ActiveVessel || p.vessel.GetCrewCount() > 0 || (f.air ? p.vessel.IsControllable || CheatOptions.NoCrashDamage : !Low(p))) continue; fates++; bool was = now; if (v != null) now = true; try { p.explode(); } finally { now = was; }
            }
        }
        static bool Leaves(Vessel __instance) { if (fated.Count == 0) return true; try { Fates(__instance); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] wreckage: " + e.Message); } return __instance != null && __instance.state != Vessel.State.DEAD && __instance.parts.Count > 0; }
        static readonly HashSet<int> blasted = new HashSet<int>(); static bool sees; internal static bool Blasted(Part p) => !sees || blasted.Contains(p.GetInstanceID());   // it exploded, and was not just taken away. If the hook is missing, every part counts
        static bool Wait(Part __instance, float __0)
        {
            if (__instance != null) { if (blasted.Count > 500) blasted.Clear(); blasted.Add(__instance.GetInstanceID()); } Doom(__instance);
            if (!Ours(__instance)) return true; if (!waiting.Add(__instance)) { foreach (var q in due) if (q.part == __instance && q.drown) { q.drown = false; q.offset = __0; } return false; }
            due.Add(new Due { part = __instance, offset = __0, high = High(__instance), since = Time.unscaledTime }); queued++; most = Mathf.Max(most, due.Count); return false;
        }
        // The sea kills a part that hits it too hard at once and without an explosion, all parts of a rocket in one physics step: they wait in the same line. The game asks again each step until the part is gone
        public static void Drown(Part p)
        {
            if (waiting.Contains(p) && !now && On) return; if (!Ours(p)) { bool s; Begin(out s); try { p.Die(); } finally { End(s); } return; }
            waiting.Add(p); due.Add(new Due { part = p, drown = true, high = High(p), since = Time.unscaledTime }); queued++; most = Mathf.Max(most, due.Count);
        }
        static IEnumerable<CodeInstruction> Sea(IEnumerable<CodeInstruction> code) { var die = AccessTools.Method(typeof(Part), "Die"); foreach (var c in code) { if (die != null && Equals(c.operand, die)) { c.opcode = System.Reflection.Emit.OpCodes.Call; c.operand = AccessTools.Method(typeof(Crash), nameof(Drown)); } yield return c; } }
        static bool Snap(Part __instance, float __0)
        {
            if (!Ours(__instance)) return true; if (waiting.Contains(__instance) || !snapped.Add(__instance)) return false; loose.Add(new Due { part = __instance, offset = __0, since = Time.unscaledTime }); return false;
        }
        static System.Reflection.MethodInfo again; static readonly HashSet<VesselModule> stale = new HashSet<VesselModule>();
        static bool Count(VesselModule __instance, Vessel __0) { if (!On || !Busy) return true; if (__0 != null && __0 != __instance.Vessel) return false; if (!now) return true; stale.Add(__instance); return false; }
        // for every part that dies the game goes to the disk to delete what plugins saved for its craft: once for each craft, after the crash
        static System.Reflection.MethodInfo files; static readonly HashSet<Guid> old = new HashSet<Guid>(); static bool File(Guid __0) { if (!now) return true; old.Add(__0); return false; }
        static readonly Dictionary<object, System.Reflection.MethodBase> scans = new Dictionary<object, System.Reflection.MethodBase>(); static float quiet = -9; static bool Busy => due.Count + loose.Count > 0 || Time.unscaledTime - quiet < 0.25f;
        static bool Scan(object __instance, System.Reflection.MethodBase __originalMethod) { if (!Busy || now && due.Count + loose.Count == 0 || !On || Time.unscaledTime - busySince > 4) return true; scans[__instance] = __originalMethod; return false; }
        // full tanks go before struts and fins, so the fireball is there at once; what stands in the way of a full tank counts as one
        static float Fuel(Part p) { float f = 0; for (int up = 0; up < 5 && p != null && (up == 0 || waiting.Contains(p)); up++, p = p.parent) f = Mathf.Max(f, (float)p.resourceMass / (1 + up)); return f; }
        static int Held(Part p) { int n = 0; foreach (var c in p.children) if (c != null && c.physicalSignificance == Part.PhysicalSignificance.FULL) n++; return n; }
        // memory is not cleaned up in the middle of a crash (that alone takes up to a tenth of a second), but at the latest 4 s after it began
        static float paused = -1; static void Resume() { if (paused < 0) return; paused = -1; UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Enabled; }   // spreading it over frames with CollectIncremental was tried: two stalls of 250 ms instead of one of 120
        static float busySince;
        public static void Tick() { try { if (fated.Count > 0) Fates(null); Work(false); } catch (Exception e) { now = false; Resume(); Fault(e); } }
        // A wreck whose root part is gone already: the game looks for a cabin from the root on and stops with an error, half way through the death of the next part. It gets a living one first
        static void Rooted(Vessel v) { if (v == null || v.parts == null || v.rootPart != null && v.rootPart.State != PartStates.DEAD) return; foreach (var p in v.parts) if (p != null && p.State != PartStates.DEAD) { v.rootPart = p; return; } }
        // An error of the game over one part is no fault of the queue. Three of them switched smooth crashes off until the next start (2026-12-27)
        static int stumbles; static void Stumble(Exception e) { if (stumbles++ < 3) UnityEngine.Debug.Log("[Billow] a part of a wreck could not be destroyed cleanly: " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
        static void Work(bool all)
        {
            if (paused >= 0 && (Time.unscaledTime - paused > 4 || Time.unscaledTime - quiet > 1.5f)) Resume();
            if (due.Count + loose.Count == 0) { if (!Busy) { busySince = Time.unscaledTime; Late(false); } return; } quiet = Time.unscaledTime; if (!all && !off && SystemInfo.systemMemorySize > 12000 && UnityEngine.Scripting.GarbageCollector.GCMode == UnityEngine.Scripting.GarbageCollector.Mode.Enabled) { UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled; paused = Time.unscaledTime; } watch.Restart(); float since = due.Count > 0 ? due[0].since : loose[0].since; double share = all || Time.unscaledTime - since > 3 ? 1e9 : Math.Max(Free + 6 * (Time.unscaledTime - since) - Used, 2); now = true;
            try
            {
                while (due.Count > 0 && watch.Elapsed.TotalMilliseconds < share)
                {
                    int best = -1, least = int.MaxValue; float rich = -1; for (int i = due.Count - 1; i >= 0; i--) { var p = due[i].part; if (p == null || p.State == PartStates.DEAD) { due.RemoveAt(i); best--; continue; } int n = Held(p); float f = Fuel(p); if (n < least || n == least && f >= rich) { least = n; rich = f; best = i; } }
                    if (best < 0) break; var d = due[best]; due.RemoveAt(best); longest = Mathf.Max(longest, Time.unscaledTime - d.since); string nm = d.part.name; double t0 = watch.Elapsed.TotalMilliseconds; try { Sank(d); Rooted(d.part.vessel); if (d.drown) d.part.Die(); else d.part.explode(d.offset); } catch (Exception e) { Stumble(e); } t0 = watch.Elapsed.TotalMilliseconds - t0; if (t0 > 15 && slow.Length < 900) slow += nm + " " + t0.ToString("0") + " ms, held " + least + "; ";
                }
                while (due.Count == 0 && loose.Count > 0 && watch.Elapsed.TotalMilliseconds < share) { var d = loose[0]; loose.RemoveAt(0); var p = d.part; if (p == null || p.State == PartStates.DEAD || p.vessel == null || p.parent == null) continue; splits++; try { Rooted(p.vessel); p.OnPartJointBreak(d.offset); } catch (Exception e) { Stumble(e); } }
            }
            finally
            {
                now = false; if (due.Count == 0) waiting.Clear(); if (loose.Count == 0) snapped.Clear();
                foreach (var m in stale) if (m != null && m.Vessel != null && m.Vessel.state != Vessel.State.DEAD) try { again.Invoke(m, new object[] { m.Vessel }); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Billow] power count: " + e.Message); } stale.Clear(); double ms = watch.Elapsed.TotalMilliseconds; spent += ms; worst = Math.Max(worst, ms);
            }
        }
        public static void Clear() { Resume(); fated.Clear(); scans.Clear(); Late(true); sunk.Clear(); due.Clear(); loose.Clear(); waiting.Clear(); snapped.Clear(); stale.Clear(); scans.Clear(); }
    }
}
