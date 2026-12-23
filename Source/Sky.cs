using System; using UnityEngine; using UnityEngine.Rendering;
namespace Billow
{
    // The side of the smoke that is turned from the sun is lit by the sky. The game's own ambient light is one flat grey, so the sky is read from the small picture all round
    // that the game keeps for reflections: with Scatterer that is Scatterer's sky, with its bright side, dark side and sunset. Without such a picture the old estimate stays
    public partial class Core
    {
        static readonly Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        readonly Color[] seenSky = new Color[6], heldSky = new Color[6]; int skyGot, skyWait; float skyNext, skyTrust, skyTold = -99; bool skyOff; ReflectionProbe skyFrom; internal static bool realSky = true; internal string SkyNote => skyOff ? "off" : skyTrust.ToString("0.00");
        void AskSky()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); skyTrust = Mathf.MoveTowards(skyTrust, realSky && !skyOff && Time.unscaledTime - skyTold < 12 ? 1 : 0, dt * 0.8f); for (int i = 0; i < 6; i++) heldSky[i] = Color.Lerp(heldSky[i], seenSky[i], 1 - Mathf.Exp(-dt * 1.2f));
            if (skyOff || !realSky || skyWait > 0 && Time.unscaledTime < skyNext + 5 || Time.unscaledTime < skyNext) return; skyNext = Time.unscaledTime + 2;
            try
            {
                if (!SystemInfo.supportsAsyncGPUReadback) { skyOff = true; return; } if (skyFrom == null || skyFrom.texture == null) { skyFrom = null; foreach (var p in FindObjectsOfType<ReflectionProbe>()) if (p.isActiveAndEnabled && p.mode == ReflectionProbeMode.Realtime && p.texture != null && p.texture.dimension == TextureDimension.Cube) { skyFrom = p; break; } }
                if (skyFrom == null) { skyNext += 8; return; } var t = skyFrom.texture; int mip = Mathf.Max(t.mipmapCount - 3, 0), size = Mathf.Max(t.width >> mip, 1); if (size > 32) { skyOff = true; return; }
                var got = new Color[6]; skyWait = 6; skyGot = 0;
                for (int f = 0; f < 6; f++) { int face = f; AsyncGPUReadback.Request(t, mip, 0, size, 0, size, face, 1, TextureFormat.RGBAFloat, r => { skyWait--; if (r.hasError || this == null) return; var d = r.GetData<Color>(); Color s = Color.clear; foreach (var c in d) s += c; s /= Mathf.Max(d.Length, 1); if (float.IsNaN(s.r + s.g + s.b) || s.maxColorComponent > 50) return; got[face] = s; if (++skyGot == 6) { bool any = false; foreach (var c in got) any |= c.maxColorComponent > 0.002f; if (!any && lumNow > 0.05f) return; if (Time.unscaledTime - skyTold > 60) got.CopyTo(heldSky, 0); got.CopyTo(seenSky, 0); skyTold = Time.unscaledTime; } }); }
            }
            catch (Exception e) { skyOff = true; Debug.LogWarning("[Billow] sky light: " + e.Message); }
        }
        float lumNow; readonly Vector4[] skyAxes = new Vector4[3];
        // the sky as one mean colour and how it changes from side to side; what a rounded, scattering lobe gathers is about two thirds of that change
        void SkyLight(Vector3 up, float lum, ref Color above, ref Color below)
        {
            lumNow = lum; AskSky(); skyAxes[0] = skyAxes[1] = skyAxes[2] = Vector4.zero; if (skyTrust <= 0) return; Color mean = Color.clear, rise = Color.clear; foreach (var c in heldSky) mean += c / 6; Vector3 r = Vector3.zero, g = r, b = r; for (int i = 0; i < 6; i++) { r += faces[i] * (heldSky[i].r * 0.5f); g += faces[i] * (heldSky[i].g * 0.5f); b += faces[i] * (heldSky[i].b * 0.5f); }
            rise = new Color(Vector3.Dot(r, up), Vector3.Dot(g, up), Vector3.Dot(b, up)); r -= up * rise.r; g -= up * rise.g; b -= up * rise.b; const float k = 0.67f; Color floor = new Color(0.024f, 0.026f, 0.032f), hi = floor + mean + rise * k, lo = floor + mean - rise * k; hi.r = Mathf.Max(hi.r, 0); hi.g = Mathf.Max(hi.g, 0); hi.b = Mathf.Max(hi.b, 0);
            hi = Color.Lerp(hi, new Color(hi.grayscale, hi.grayscale, hi.grayscale), 0.38f); above = Color.Lerp(above, hi, skyTrust * 0.9f);   // light that has gone from grain to grain loses some of its blue
            below = Color.Lerp(below, new Color(Mathf.Max(lo.r, 0), Mathf.Max(lo.g, 0), Mathf.Max(lo.b, 0)), skyTrust * 0.4f);   // below, the ground's own light counts for more: the picture shows little of it
            for (int i = 0; i < 3; i++) { Vector3 e = i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward; Vector3 w = Vector3.zero; for (int j = 0; j < 3; j++) { Vector3 a = j == 0 ? Vector3.right : j == 1 ? Vector3.up : Vector3.forward; w += a * Vector3.Dot(F((Vector3d)LocalDir((Vector3d)a)), e); } Color c = new Color(Vector3.Dot(r, w), Vector3.Dot(g, w), Vector3.Dot(b, w)); float m = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; skyAxes[i] = new Vector4(Mathf.Lerp(c.r, m, 0.38f), Mathf.Lerp(c.g, m, 0.38f), Mathf.Lerp(c.b, m, 0.38f), 0) * (k * skyTrust); }
        }
    }
}
