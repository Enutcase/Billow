using System; using System.Collections.Generic; using System.Reflection; using HarmonyLib; using UnityEngine;
namespace Billow
{
    // One wind for all smoke. Near the ground: the live wind of Volumetric Ground FX (its own dust uses it too). Up high: the drift of this planet's cloud layers. In between it strengthens and turns, as real wind does.
    static class Weather
    {
        static CelestialBody of; static readonly List<Vector2> layers = new List<Vector2>(); static Vector2 ground; static float sign = 1, next; static MethodInfo field; static bool looked; public static string note = "";
        static void Clouds(CelestialBody b)
        {
            layers.Clear(); foreach (var top in GameDatabase.Instance.GetConfigNodes("EVE_CLOUDS")) foreach (var o in top.GetNodes("OBJECT"))
                {
                    if (o.GetValue("body") != b.bodyName || (o.GetValue("speedMode") ?? "").IndexOf("Linear", StringComparison.Ordinal) < 0) continue; float alt; Vector3 v; if (!float.TryParse(o.GetValue("altitude"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out alt)) continue; try { v = ConfigNode.ParseVector3(o.GetValue("speed")); } catch { continue; }
                    layers.Add(new Vector2(Mathf.Max(alt, 800), v.y));   // positive = towards the east, measured against the sky
                }
            layers.Sort((x, y) => x.x.CompareTo(y.x));
        }
        public static void Refresh(Core c, CelestialBody b)
        {
            if (b != of) { of = b; Clouds(b); next = 0; } if (Time.time < next && next - Time.time < 1) return; next = Time.time + 0.5f; if (!looked) { looked = true; field = AccessTools.Method(AccessTools.TypeByName("GroundBlastFx.Core.WindField"), "At"); }
            var cam = FlightCamera.fetch.mainCamera; if (cam == null) return; Vector3 p = cam.transform.position, up = (p - (Vector3)b.position).normalized, n = Vector3.ProjectOnPlane(b.transform.up, up).normalized, e = Vector3.Cross(up, n); Vector3 lu = c.LocalDir(up); sign = Vector3.Dot(c.LocalDir(e), Vector3.Cross(lu, Vector3.forward)) < 0 ? -1 : 1;
            Vector3 w = Vector3.zero; bool got = false; if (field != null && b.atmosphere) try { w = (Vector3)field.Invoke(null, new object[] { b, p }); got = true; } catch { field = null; } ground = got ? new Vector2(Vector3.Dot(w, e), Vector3.Dot(w, n)) : new Vector2(1.6f, 0.8f); ground = Vector2.ClampMagnitude(ground * Tune.windLow.v, 5) * Options.wind; if (Tune.windOwn.v > 0.5f && b.atmosphere) { float a = Tune.windTo.v * Mathf.Deg2Rad; ground = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Tune.windSpeed.v; }
            float top = At(3000).magnitude; note = "wind ground " + ground.magnitude.ToString("0.0") + " m/s towards " + ((Mathf.Atan2(ground.x, ground.y) * 57.3f + 360) % 360).ToString("0") + " deg" + (got ? "" : " (own)") + ", 100 m " + At(100).magnitude.ToString("0.0") + ", 500 m " + At(500).magnitude.ToString("0.0") + ", 3 km " + top.ToString("0.0") + ", cloud layers " + layers.Count;
        }
        // east and north, m/s, h = metres above sea level
        public static Vector2 At(float h)
        {
            if (of == null || !of.atmosphere) return Vector2.zero; float air = Mathf.Clamp01((float)((of.atmosphereDepth - h) / (0.35 * of.atmosphereDepth))); Vector2 low = ground * Mathf.Pow(Mathf.Clamp(h, 10, 400) / 10, 0.16f); float first = layers.Count > 0 ? layers[0].x : 2000, high;
            if (layers.Count == 0) high = Mathf.Min(6 + h * 0.001f, 26); else { high = layers[layers.Count - 1].y; for (int i = 0; i < layers.Count; i++) if (h < layers[i].x) { high = i == 0 ? layers[0].y : Mathf.Lerp(layers[i - 1].y, layers[i].y, Mathf.InverseLerp(layers[i - 1].x, layers[i].x, h)); break; } }
            float t = Mathf.Pow(Mathf.InverseLerp(60, first, h), 0.75f); return Vector2.Lerp(low, new Vector2(Mathf.Clamp(high * Tune.windHigh.v, -11, 11) * Options.wind, 0), t) * air;
        }
        public static Vector3 Local(Vector3d p, double radius) { double r = p.magnitude; Vector3 up = p / r, e = Vector3.Cross(up, Vector3.forward).normalized, n = Vector3.Cross(e, up); if (Vector3.Dot(n, Vector3.forward) < 0) n = -n; Vector2 w = At((float)(r - radius)); return e * (sign * w.x) + n * w.y; }
    }
}
