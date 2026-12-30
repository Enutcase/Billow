using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // An engine's own particle smoke (stock, and what other mods put in its EFFECTS) is not drawn while Billow draws the trail of its fuel. Flames, sparks and the parts' configs stay as they are.
    static class StockSmoke
    {
        static readonly string[] smoke = { "smoke", "contrail", "fume" }, keep = { "flame", "fire", "spark", "glow", "flare", "shock", "blaze" };
        static readonly Dictionary<ParticleSystemRenderer, ModuleEngines> found = new Dictionary<ParticleSystemRenderer, ModuleEngines>(); static readonly HashSet<ParticleSystemRenderer> hidden = new HashSet<ParticleSystemRenderer>(); static readonly List<ParticleSystemRenderer> list = new List<ParticleSystemRenderer>(); static float next; static bool told;
        internal static int Hidden => hidden.Count;
        static bool Has(string s, string[] words) { foreach (string w in words) if (s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        // the nearest name that says what it is decides; "smokePoint" and the like are only places on the engine, and sparks hang there too
        static bool IsSmoke(Transform t, Transform part)
        {
            for (; t != null && t != part; t = t.parent) { string n = t.name; if (Has(n, keep)) return false; if (Has(n, smoke) && n.IndexOf("point", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("transform", StringComparison.OrdinalIgnoreCase) < 0) return true; } return false;
        }
        static void Scan()
        {
            found.Clear(); foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.parts == null) continue; foreach (var p in v.parts)
                {
                    if (p == null) continue; ModuleEngines e = null; for (int i = 0; i < p.Modules.Count; i++) { var m = p.Modules[i] as ModuleEngines; if (m != null && (e == null || m.EngineIgnited && !e.EngineIgnited)) e = m; } if (e == null) continue;   // of two modes, the one that burns
                    p.GetComponentsInChildren(true, list); foreach (var r in list) if (!found.ContainsKey(r) && IsSmoke(r.transform, p.transform) && r.GetComponentInParent<Part>() == p) found[r] = e;
                }
            }
            list.Clear(); hidden.RemoveWhere(r => r == null);
        }
        // The game's own launch pads puff flat white smoke that no light reaches: at night it shone beside Billow's cloud (user, 2026-12-28). Ground FX takes it away as well, but not everybody has that
        static readonly HashSet<ParticleSystemRenderer> pads = new HashSet<ParticleSystemRenderer>(); static float padNext;
        static void Pads()
        {
            if (!Core.Working || !Options.pad) { PadsBack(); return; } if (Time.unscaledTime < padNext) return; padNext = Time.unscaledTime + 3;
            pads.RemoveWhere(r => r == null); foreach (var fx in UnityEngine.Object.FindObjectsOfType<LaunchPadFX>()) foreach (var r in fx.GetComponentsInChildren<ParticleSystemRenderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; pads.Add(r); }
        }
        static void PadsBack() { foreach (var r in pads) if (r != null) r.forceRenderingOff = false; pads.Clear(); padNext = 0; }
        static bool Ours(ModuleEngines e) { if (e == null) return false; Fuel f = Fuel.Of(e); return f != null && !Options.noTrail.Contains(f.name); }
        public static void Tick()
        {
            try
            {
                Pads(); if (!Core.Working || !Options.engines) { Engines(); return; } if (Time.unscaledTime >= next) { next = Time.unscaledTime + 0.5f; Scan(); }
                foreach (var q in found) { var r = q.Key; if (r == null) continue; if (Ours(q.Value)) { if (!r.forceRenderingOff) r.forceRenderingOff = true; hidden.Add(r); } else if (hidden.Remove(r)) r.forceRenderingOff = false; }
            }
            catch (Exception e) { if (!told) { told = true; Debug.LogWarning("[Billow] engines' own smoke: " + e); } }
        }
        public static void Restore() { PadsBack(); Engines(); }
        static void Engines() { foreach (var r in hidden) if (r != null) r.forceRenderingOff = false; hidden.Clear(); found.Clear(); next = 0; }
    }
}
