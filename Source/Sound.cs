using System; using System.Collections.Generic; using HarmonyLib; using UnityEngine;
namespace Billow
{
    // The game plays an explosion the moment it happens, however far away. Here its sound travels: it is kept back until the front reaches the camera, loses its high notes on the way, and is not heard through empty space.
    static class Sound
    {
        class Bang { public AudioClip clip; public float vol, blend, min, max, pitch, born, first; public AudioRolloffMode roll; public UnityEngine.Audio.AudioMixerGroup mix; public Vector3d at; }
        static readonly List<Bang> on = new List<Bang>(); static int inside;
        public static void Link(Harmony h)
        {
            var into = new HarmonyMethod(typeof(Sound), nameof(In)); var outof = new HarmonyMethod(typeof(Sound), nameof(Out)); h.Patch(AccessTools.Method(typeof(FXMonger), "LateUpdate"), prefix: into, finalizer: outof); h.Patch(AccessTools.Method(typeof(FXMonger), "Splash"), prefix: into, finalizer: outof);
            h.Patch(AccessTools.Method(typeof(AudioSource), "PlayOneShot", new[] { typeof(AudioClip), typeof(float) }), prefix: new HarmonyMethod(typeof(Sound), nameof(Hold)));
        }
        static void In() { inside++; } static void Out() { inside = Math.Max(inside - 1, 0); }
        static bool Air(CelestialBody b, Vector3 p) => b.atmosphere && b.GetPressure(b.GetAltitude(p)) > 0.05;
        static float Speed(CelestialBody b, Vector3 p) { double alt = Math.Max(b.GetAltitude(p), 0), k = b.GetPressure(alt); return Mathf.Clamp((float)b.GetSpeedOfSound(k, b.GetDensity(k, b.GetTemperature(alt))), 120, 1500) * Tune.soundSpeed.v; }
        static bool Hold(AudioSource __instance, AudioClip __0, float __1)
        {
            if (inside == 0 || !Core.Working || !Options.lateSound || __0 == null || __instance == null) return true;
            try
            {
                var cam = FlightCamera.fetch.mainCamera; var b = Core.me.body; Vector3 p = __instance.transform.position, e = cam.transform.position; float far = (p - e).magnitude; var v = FlightGlobals.ActiveVessel; bool own = v != null && (v.CoM - (Vector3d)p).magnitude < 60;
                if (!Air(b, p) || !Air(b, e)) return own || Tune.silence.v < 0.5f; if (far < Tune.soundFrom.v) return true;   // through the hull you still hear your own craft
                if (on.Count > 40) on.RemoveAt(0); on.Add(new Bang { clip = __0, vol = __1, blend = __instance.spatialBlend, min = __instance.minDistance, max = __instance.maxDistance, pitch = __instance.pitch, roll = __instance.rolloffMode, mix = __instance.outputAudioMixerGroup, at = Core.me.Local(p), born = Time.time, first = far }); return false;
            }
            catch { return true; }
        }
        public static void Tick(Core c)
        {
            if (on.Count == 0) return; var cam = FlightCamera.fetch.mainCamera; if (cam == null) return; Vector3 e = cam.transform.position; for (int i = on.Count - 1; i >= 0; i--)
            {
                var g = on[i]; Vector3 p = (Vector3)c.World(g.at); float far = (p - e).magnitude, late = Time.time - g.born, speed = (Speed(c.body, p) + Speed(c.body, e)) * 0.5f; if (late > 90) { on.RemoveAt(i); continue; } if (late * speed < far) continue;
                on.RemoveAt(i); if (!Air(c.body, e) && Tune.silence.v > 0.5f) continue;
                var o = new GameObject("Billow bang"); o.transform.position = p; var s = o.AddComponent<AudioSource>(); s.spatialBlend = g.blend; s.minDistance = g.min; s.maxDistance = g.max; s.rolloffMode = g.roll; s.pitch = g.pitch; s.outputAudioMixerGroup = g.mix; s.dopplerLevel = 0; o.AddComponent<AudioLowPassFilter>().cutoffFrequency = Mathf.Clamp(22000 * Mathf.Exp(-far / 1500), 500, 22000);
                s.PlayOneShot(g.clip, g.vol * (g.blend < 0.5f ? Mathf.Clamp(600 / Mathf.Max(far, 1), 0.06f, 1) : 1)); UnityEngine.Object.Destroy(o, g.clip.length + 1);
            }
        }
        public static void Clear() => on.Clear();
    }
}
