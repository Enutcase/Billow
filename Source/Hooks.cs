using System; using System.Linq; using System.Collections; using System.Collections.Generic; using System.Reflection; using HarmonyLib; using UnityEngine;
namespace Billow
{
    // Other mods stay installed and unchanged on disk; these only stop the smoke that Billow draws instead
    static class Hooks
    {
        static bool done; static FieldInfo rate, fx, parts, sys, bound, still; public static readonly Dictionary<Vessel, Vector3> wakes = new Dictionary<Vessel, Vector3>();   // rate, size, time
        public static void Apply()
        {
            if (done) return; done = true; var h = new Harmony("Billow");
            Try("Raymarched Plume Trails", () => h.Patch(AccessTools.Method(AccessTools.TypeByName("RaymarchedPlumeTrails.LaunchSmokeController"), "FixedUpdate"), prefix: new HarmonyMethod(typeof(Hooks), nameof(NoTrail))));
            Try("Volumetric Ground FX", () => h.Patch(AccessTools.Method(AccessTools.TypeByName("GroundBlastFx.Rendering.RenderCore"), "PackCluster"), prefix: new HarmonyMethod(typeof(Hooks), nameof(PadOff)), finalizer: new HarmonyMethod(typeof(Hooks), nameof(PadBack))));
            Try("Volumetric Ground FX, other craft as ground", () =>
            {
                var t = AccessTools.TypeByName("GroundBlastFx.Surface.SurfaceProbe"); var jh = AccessTools.TypeByName("GroundBlastFx.Contracts.JetHit") ?? AccessTools.Method(t, "Complete").GetParameters()[1].ParameterType.GetElementType(); hitOn = AccessTools.Field(jh, "Hit"); hitWhat = AccessTools.Field(jh, "Surface"); hitPart = AccessTools.Field(jh, "AnchorTransform");
                if (hitOn == null || hitWhat == null || hitPart == null) throw new Exception("fields changed"); h.Patch(AccessTools.Method(t, "Complete"), postfix: new HarmonyMethod(typeof(Hooks), nameof(NoDeck)));
            });
            Try("Volumetric Explosion FX", () => LinkBlasts(h)); Try("splashes", () => { var m = AccessTools.Method(typeof(PartBuoyancy), "ReportSplashDown"); if (m == null) throw new Exception("not found"); h.Patch(m, prefix: new HarmonyMethod(typeof(Hooks), nameof(Entered))); }); Try("explosion sounds", () => Sound.Link(h));
            Try("Firefly", () =>
            {
                var t = AccessTools.TypeByName("Firefly.AtmoFxModule"); rate = AccessTools.Field(t, "desiredRate"); fx = AccessTools.Field(t, "fxVessel"); var v = AccessTools.TypeByName("Firefly.AtmoFxVessel"); parts = AccessTools.Field(v, "allParticles"); bound = AccessTools.Field(v, "vesselBoundRadius"); still = AccessTools.Field(v, "areParticlesKilled"); sys = AccessTools.Field(AccessTools.TypeByName("Firefly.FxParticleSystem"), "system");
                if (rate == null || fx == null || parts == null || sys == null || bound == null) throw new Exception("fields changed"); h.Patch(AccessTools.Method(t, "UpdateParticleSystems"), postfix: new HarmonyMethod(typeof(Hooks), nameof(Wake)));
            });
        }
        // the finished cloud picture of the volumetric clouds mod: alpha is how much still shows through
        static Component clouds; static Camera of; static FieldInfo hist, flip, far; static MethodInfo item; static float again; static bool told;
        public static Texture CloudPicture(Camera c)
        {
            try
            {
                if (clouds == null || of != c) { if (Time.unscaledTime < again && of == c) return null; again = Time.unscaledTime + 2; of = c; var t = AccessTools.TypeByName("Atmosphere.DeferredRaymarchedVolumetricCloudsRenderer"); if (t == null) return null; clouds = c.GetComponent(t); if (clouds == null) return null; hist = AccessTools.Field(t, "historyRT"); flip = AccessTools.Field(t, "useFlipUpscalingBuffer"); far = AccessTools.Field(t, "historyDistanceRT"); item = hist.FieldType.GetMethod("get_Item", new[] { typeof(bool), typeof(bool), typeof(int) }); }
                object h = hist.GetValue(clouds); return h == null ? null : item.Invoke(h, new object[] { flip.GetValue(clouds), false, 0 }) as Texture;
            }
            catch (Exception e) { if (!told) { told = true; Debug.LogWarning("[Billow] clouds in front of smoke: off (" + (e.InnerException ?? e) + ")"); } clouds = null; return null; }
        }
        // and how far away those clouds are, for each pixel (null: this version of the clouds mod does not say, and their height is guessed)
        public static Texture CloudDistance(Camera c)
        {
            try { if (CloudPicture(c) == null || far == null) return null; object h = far.GetValue(clouds); return h == null ? null : item.Invoke(h, new object[] { flip.GetValue(clouds), false, 0 }) as Texture; }
            catch (Exception e) { far = null; Debug.LogWarning("[Billow] distance of the clouds: not read, their height is guessed (" + (e.InnerException ?? e).Message + ")"); return null; }
        }
        // Volumetric Explosion FX keeps what it does well (cutting the real parts into pieces, flash, scorch marks, water columns, warheads); its clouds, fire and debris smoke are ours
        public static bool vefx; static Type evt; static MethodInfo whereM; static FieldInfo batches, bOn, bRoot, bMotion, bAge, bG, bFire, bSmoke, bFlames, mBurn, mLand; static object V(object o, string n) => AccessTools.Field(o.GetType(), n)?.GetValue(o) ?? AccessTools.Property(o.GetType(), n)?.GetValue(o, null);
        static Vector3 Vec(object v) => new Vector3(Convert.ToSingle(V(v, "X")), Convert.ToSingle(V(v, "Y")), Convert.ToSingle(V(v, "Z")));
        static void LinkBlasts(Harmony h)
        {
            var t = AccessTools.TypeByName("VolumetricExplosionFX.Rendering.FxInstance"); h.Patch(AccessTools.Method(t, "Begin"), prefix: new HarmonyMethod(typeof(Hooks), nameof(BlastIn)), postfix: new HarmonyMethod(typeof(Hooks), nameof(BlastOut)));
            var d = AccessTools.TypeByName("VolumetricExplosionFX.Rendering.DebrisField"); var b = AccessTools.Inner(d, "Batch"); batches = AccessTools.Field(d, "batches"); bOn = AccessTools.Field(b, "Active"); bRoot = AccessTools.Field(b, "Root"); bMotion = AccessTools.Field(b, "Motion"); bAge = AccessTools.Field(b, "Age"); bG = AccessTools.Field(b, "Gravity"); bFire = AccessTools.Field(b, "Fire"); bSmoke = AccessTools.Field(b, "Smoke"); bFlames = AccessTools.Field(b, "Flames"); var m = AccessTools.TypeByName("VolumetricExplosionFX.Core.FragmentMotion"); mBurn = AccessTools.Field(m, "BurnTime"); mLand = AccessTools.Field(m, "LandTime"); whereM = AccessTools.Method(AccessTools.TypeByName("VolumetricExplosionFX.Core.DebrisPlanner"), "Where");
            if (whereM == null || batches == null || bMotion == null || mBurn == null) throw new Exception("debris fields changed"); h.Patch(AccessTools.Method(d, "Tick"), postfix: new HarmonyMethod(typeof(Hooks), nameof(Pieces))); vefx = true;
        }
        static void BlastIn(object cluster, object fx, ref bool allowVolume, ref bool allowDistortion, ref bool allowFireVolume, ref int __state)
        {
            __state = 0; if (!Core.Working || !Options.blasts) return;
            try
            {
                if (V(fx, "Warhead").ToString() != "None") return; object rep = V(cluster, "Representative"), part = V(rep, "Part"); string kind = V(rep, "Kind").ToString(); bool water = kind == "WaterImpact"; if (!water || Options.splash) { allowVolume = false; allowDistortion = false; allowFireVolume = false; __state = 1; }
                if ((string)V(part, "Name") == "fire trail") return; bool ground = (bool)V(cluster, "Ground"); float kg = Mathf.Max(Convert.ToSingle(V(cluster, "BurnableKg")), Convert.ToSingle(V(fx, "BurnableKg"))); 
                Core.me.Explode(Vec(V(cluster, ground ? "GroundPoint" : "Position")), Vec(V(part, "SurfaceVelocity")), kg * 0.8f, Convert.ToSingle(V(fx, "Radius")) * 0.75f, Tally(part), water, Rules.Of((string)V(part, "Name")), Mathf.Clamp(Vec(V(part, "Dimensions")).magnitude * 0.3f, 0.5f, 12));
            }
            catch (Exception e) { if (!told2) { told2 = true; Debug.LogWarning("[Billow] explosion: " + e); } }
        }
        static Mix Tally(object part)
        {
            var m = new Mix(); float all = 0, need = 0, ox = 0; var l = V(part, "Resources") as Array; if (l == null) return m; foreach (object q in l)
            {
                float kg = Convert.ToSingle(V(q, "MassKg")); switch ((string)V(q, "Name"))
                {
                    case "LiquidFuel": case "Kerosene": case "RP-1": need += kg * 1.22f; m.wants += kg; break; case "LqdHydrogen": case "LH2": m.h2 += kg; need += kg * 5; m.wants += kg; break; case "LqdMethane": case "Methane": m.ch4 += kg; need += kg * 3; m.wants += kg; break; case "Oxidizer": case "LqdOxygen": case "LOX": case "NTO": case "MON3": ox += kg; continue; case "SolidFuel": case "PSPC": case "HTPB": case "PBAN": case "HNIW": m.solid += kg; break;
                    case "MonoPropellant": case "Hydrazine": case "MMH": case "UDMH": case "Aerozine50": m.mono += kg; break; default: continue;   // oxidizer and the rest do not colour it
                }
                all += kg;
            }
            if (need > 0) m.has = Mathf.Clamp01(ox / need); if (all > 0) { m.wants /= all; m.h2 /= all; m.ch4 /= all; m.solid /= all; m.mono /= all; } return m;
        }
        static bool told2;
        static void BlastOut(object __instance, int __state)
        {
            if (__state == 1 && Options.splash) { var sv = V(__instance, "splashVolume"); if (sv != null) AccessTools.Method(sv.GetType(), "Clear")?.Invoke(sv, null); }
            foreach (string n in new[] { "Root", "DebrisRoot" }) { var go = V(__instance, n) as GameObject; if (go == null) continue; foreach (var r in go.GetComponentsInChildren<ParticleSystemRenderer>(true)) r.forceRenderingOff = __state == 1 && r.name.IndexOf("spark", StringComparison.OrdinalIgnoreCase) < 0; }
        }
        static void Pieces(object __instance) { try { Pieces2(__instance); } catch (Exception e) { if (!told2) { told2 = true; Debug.LogWarning("[Billow] debris smoke: " + e); } } }
        static void Pieces2(object __instance)
        {
            if (!Core.Working || !Options.blasts) return; var l = (Array)batches.GetValue(__instance); foreach (object b in l)
            {
                if (b == null || !(bool)bOn.GetValue(b)) continue; foreach (var f in new[] { bFire, bSmoke, bFlames }) { var ps = f?.GetValue(b) as ParticleSystem; if (ps != null) { var r = ps.GetComponent<ParticleSystemRenderer>(); if (r != null) r.forceRenderingOff = true; } }
                var m = (Array)bMotion.GetValue(b); if (m == null) continue; var root = ((GameObject)bRoot.GetValue(b)).transform; float age = (float)bAge.GetValue(b); double g = (double)bG.GetValue(b);
                float lit = Core.me.Piece(m, m.Length, i => root.TransformPoint(Vec(whereM.Invoke(null, new object[] { m.GetValue(i), g, (double)age }))), i => { object q = m.GetValue(i); return Mathf.Min(Mathf.Max(Convert.ToSingle(mBurn.GetValue(q)), 1.4f), Mathf.Max(Convert.ToSingle(mLand.GetValue(q)), 0.4f)); }, age, g > 0.01 && FlightGlobals.getStaticPressure(root.position) > 0.3); if (lit < 0) continue;
                foreach (var r in root.GetComponentsInChildren<ParticleSystemRenderer>()) if (r.name.IndexOf("trail", StringComparison.OrdinalIgnoreCase) >= 0) r.forceRenderingOff = lit < 0.5f;   // no oxygen: no flames on the pieces
            }
        }
        static void Try(string n, Action a) { try { a(); Debug.Log("[Billow] " + n + ": linked"); } catch (Exception e) { Debug.LogWarning("[Billow] " + n + ": not linked, left as it is (" + e.GetType().Name + " " + e.Message + ")"); } }
        static void Entered(PartBuoyancy __instance) { try { if (Core.Working) Core.me.Enter(__instance.GetComponent<Part>()); } catch (Exception e) { if (!told2) { told2 = true; Debug.LogWarning("[Billow] splash: " + e); } } }
        static bool NoTrail() => !(Core.Working && Options.engines);
        // Ground FX: its dust and steam are switched off only inside this one call, so its saved settings never change
        static FieldInfo dust, steam, thrown;
        static void PadOff(object settings, ref int __state) { __state = 0; if (!(Core.Working && Options.pad && (Core.me.box != null || Options.dust))) return; if (dust == null) { thrown = AccessTools.Field(settings.GetType(), "EnableVacuumEjecta"); dust = AccessTools.Field(settings.GetType(), "EnableDust"); steam = AccessTools.Field(settings.GetType(), "EnablePadSteam"); } __state = 1 + ((bool)dust.GetValue(settings) ? 2 : 0) + ((bool)steam.GetValue(settings) ? 4 : 0) + ((bool)thrown.GetValue(settings) ? 8 : 0); if (Options.dust) { dust.SetValue(settings, false); if (Core.me.box != null ? Core.me.box.vac : Core.me.body != null && !Core.me.body.atmosphere) thrown.SetValue(settings, false); } if (Core.me.box != null) steam.SetValue(settings, false); }
        // it takes any other craft in front of an engine for a floor and piles smoke up on it, so a stage lighting above the one just dropped got a ball of smoke that flew along. Only a craft that stands or floats counts
        static FieldInfo hitOn, hitWhat, hitPart;
        static void NoDeck(Array __1)
        {
            if (!(Core.Working && Options.pad) || __1 == null) return; for (int i = 0; i < __1.Length; i++)
            {
                object q = __1.GetValue(i); var t = hitPart.GetValue(q) as Transform; if (t == null || !(bool)hitOn.GetValue(q) || hitWhat.GetValue(q).ToString() != "VesselDeck") continue; var p = FlightGlobals.GetPartUpwardsCached(t.gameObject); if (p != null && p.vessel != null && p.vessel.LandedOrSplashed) continue;
                hitOn.SetValue(q, false); hitPart.SetValue(q, null); hitWhat.SetValue(q, Enum.ToObject(hitWhat.FieldType, 0)); __1.SetValue(q, i);
            }
        }
        static void PadBack(object settings, int __state) { if (__state == 0) return; dust.SetValue(settings, (__state & 2) != 0); steam.SetValue(settings, (__state & 4) != 0); thrown.SetValue(settings, (__state & 8) != 0); }
        static void Wake(object __instance)
        {
            if (!Core.Working || !Options.air) return; var m = (VesselModule)__instance; float r = (float)rate.GetValue(__instance); object f = fx.GetValue(__instance); if (f == null) return;
            var d = (IDictionary)parts.GetValue(f); if (!d.Contains("Smoke")) return; var ps = sys.GetValue(d["Smoke"]) as ParticleSystem; if (ps == null) return; var em = ps.emission; em.rateOverTime = 0; if (still != null && (bool)still.GetValue(f)) { wakes.Remove(m.Vessel); return; }   // too cool for Firefly: it stops there and leaves its last rate standing, which kept a climbing rocket "hot" up to space
            if (r > 0.004f) wakes[m.Vessel] = new Vector3(r, (float)bound.GetValue(f), Time.time);
        }
    }
    static class Options
    {
        public static bool on = true, engines = true, pad = true, air = true, blasts = true, shadows = true, lateSound = true, colours = true, screws = true, dust = true, splash = true; static bool read; public static float density = 1, wind = 1, thin = 0.003f; public static int steps = 150; public static readonly System.Collections.Generic.HashSet<string> noTrail = new System.Collections.Generic.HashSet<string>(); static string File => KSPUtil.ApplicationRootPath + "GameData/Billow/PluginData/Billow.cfg";
        public static void Load() { if (read) return; read = true; var n = ConfigNode.Load(File)?.GetNode("BILLOW"); if (n == null) return; n.TryGetValue("engineSmoke", ref engines); n.TryGetValue("launchPadSmoke", ref pad); n.TryGetValue("airTrail", ref air); n.TryGetValue("explosions", ref blasts); n.TryGetValue("smokeShadows", ref shadows); n.TryGetValue("explosionSoundDelay", ref lateSound); n.TryGetValue("density", ref density); n.TryGetValue("wind", ref wind); n.TryGetValue("engineSmokeGoneAt", ref thin); thin = Mathf.Clamp(thin, 0, 0.1f); n.TryGetValue("steps", ref steps); steps = Mathf.Clamp(steps, 40, 200); n.TryGetValue("on", ref on); n.TryGetValue("colouredSmoke", ref colours); n.TryGetValue("corkscrews", ref screws); n.TryGetValue("groundDust", ref dust); n.TryGetValue("waterSplashes", ref splash); string off = n.GetValue("noTrail"); if (off != null) foreach (string f in off.Split(',')) if (f.Trim() != "") noTrail.Add(f.Trim()); }
        public static void Reset() { on = engines = pad = air = blasts = shadows = lateSound = colours = screws = dust = splash = true; density = wind = 1; thin = 0.003f; steps = 150; noTrail.Clear(); }
        // how much engine smoke is left at this air pressure (atmospheres): all of it at ten times "thin", none at "thin". 0 = it stays up to the edge of space
        public static float Left(double atm) => thin <= 0 ? 1 : Mathf.SmoothStep(0, 1, Mathf.Log10((float)Math.Max(atm, 1e-9) / thin));
        // picture quality: 150 is the standard look. Lower: longer steps through the smoke and a smaller picture. Higher: shorter steps and a larger picture, up to every pixel of the screen at 200
        public static float Step => steps <= 150 ? Mathf.Lerp(1.5f, 1, (steps - 60) / 90f) : Mathf.Lerp(1, 0.6f, (steps - 150) / 50f);
        public static int Limit => Mathf.RoundToInt(150 / Step);
        public static float Share => steps <= 150 ? Mathf.Lerp(0.4f, 0.5f, (steps - 60) / 90f) : Mathf.Lerp(0.5f, 1, (steps - 150) / 50f);
        public static int Small(int n) => steps == 150 ? (n + 1) / 2 : Mathf.Clamp(Mathf.CeilToInt(n * Share), 16, n);
        static string Nr(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        public static void Save()
        {
            System.IO.File.WriteAllText(File, "// Billow: live volumetric smoke, explosions and re-entry trails. Alt+F9 in flight turns it on and off. The menu in the game writes this file.\nBILLOW\n{\n"
                + "\ton = " + on + "                   // off: the other mods draw all of their own smoke\n\tengineSmoke = " + engines + "          // off: Raymarched Plume Trails draws the engine smoke again\n\tlaunchPadSmoke = " + pad + "       // off: Volumetric Ground FX draws the pad dust and steam again\n\tairTrail = " + air + "             // off: Firefly draws its own smoke trail again\n\texplosions = " + blasts + "           // off: the explosion mod draws its own blasts again\n"
                + "\tsmokeShadows = " + shadows + "         // smoke throws shadows on the ground and the rocket\n\texplosionSoundDelay = " + lateSound + "  // a far explosion is heard later, at the speed of sound, and not at all across space\n\tcolouredSmoke = " + colours + "        // smoke takes the colour of the metal that burns\n\tcorkscrews = " + screws + "           // behind spinning craft and lifting wings\n\tgroundDust = " + dust + "           // engines, wheels, wrecks and blasts raise dust; off: Volumetric Ground FX draws it again\n\twaterSplashes = " + splash + "        // water thrown up by crashes, splashdowns and blasts in the sea; off: Volumetric Explosion FX draws it\n"
                + "\twind = " + Nr(wind) + "                    // how strongly wind moves the smoke, 0 = none\n\tdensity = " + Nr(density) + "                 // thickness of the trails\n\tengineSmokeGoneAt = " + thin.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "   // air pressure in atmospheres at which engine smoke is gone; it starts to fade at ten times this. 0 = never\n\tsteps = " + steps + "                 // picture quality, 40 to 200; 150 is the standard look, lower is faster, above it is sharper and much slower\n\tnoTrail = " + string.Join(", ", noTrail) + "                  // fuels that leave no trail: solid, kerolox, methalox, hydrolox, hypergolic, jet\n}\n");
        }
    }
}
