using System; using System.Collections.Generic; using UnityEngine;
namespace Billow
{
    // What each kind of engine leaves in the air. Areas are square metres of light-blocking particles per kg of exhaust, after the flame has burnt most of the soot.
    class Fuel
    {
        public string name; public float soot, water, glow, sootLife, contrail; public Color ash, flame;
        static Fuel F(string n, float soot, float water, float contrail, float life, float glow, Color ash, Color flame) => new Fuel { name = n, soot = soot, water = water, contrail = contrail, sootLife = life, glow = glow, ash = ash, flame = flame }.Keep();
        // three layers: the values above, the rules file, the menu. "soot0" and "water0" are what the file says; the menu multiplies them
        Fuel code; public float soot0, water0; bool marked; public bool dyed; Fuel Keep() { code = (Fuel)MemberwiseClone(); return this; }
        internal static readonly string[] Names = { "solid", "kerolox", "methalox", "hydrolox", "hypergolic", "jet" };
        internal void Plain() { soot = code.soot; water = code.water; sootLife = code.sootLife; glow = code.glow; ash = code.ash; flame = code.flame; } internal void Mark() { soot0 = soot; water0 = water; marked = true; }
        public float Natural => marked ? soot0 : soot;   // what kind of fuel it is does not change with the slider: methane smoking four times as much is still a clean fuel
        static readonly Dictionary<string, Fuel> all = new Dictionary<string, Fuel>
        {
            // aluminium oxide: dense and white, the slowest to go
            { "solid", F("solid", 230, 0.25f, 7.0e-5f, 42, 1.6f, new Color(0.93f, 0.91f, 0.88f), new Color(2.6f, 1.45f, 0.62f)) },
            // kerosene: thin brown-grey soot, a contrail only where the air is cold enough
            { "kerolox", F("kerolox", 2.4f, 0.28f, 4.7e-5f, 24, 0.5f, new Color(0.40f, 0.36f, 0.32f), new Color(1.9f, 1.05f, 0.42f)) },
            { "methalox", F("methalox", 0.35f, 0.45f, 5.5e-5f, 20, 0, new Color(0.62f, 0.62f, 0.62f), new Color(0.75f, 0.6f, 0.85f)) },
            // hydrogen: only water, so clear until it condenses
            { "hydrolox", F("hydrolox", 0, 0.95f, 1.2e-4f, 14, 0, Color.white, new Color(0.55f, 0.42f, 0.5f)) },
            { "hypergolic", F("hypergolic", 0.5f, 0.35f, 5.5e-5f, 16, 0, new Color(0.72f, 0.56f, 0.42f), new Color(0.6f, 0.45f, 0.35f)) },
            { "jet", F("jet", 0.25f, 1.25f, 6.6e-5f, 10, 0, new Color(0.45f, 0.44f, 0.43f), new Color(0.35f, 0.2f, 0.1f)) },
            { "none", null }, { "nuclear", null }
        };
        public static Fuel Named(string n) => all[n];
        static Dictionary<string, string> parts;
        public static Fuel Of(ModuleEngines e)
        {
            if (parts == null)
            {
                parts = new Dictionary<string, string>(); foreach (string kind in new[] { "RPT_ENGINE", "BILLOW_ENGINE" }) foreach (var n in GameDatabase.Instance.GetConfigNodes(kind)) { string v = n.GetValue("plume"); if (v != null) foreach (string p in n.GetValues("part")) parts[p.Replace('_', '.')] = v.Trim(); }
            }
            Fuel f; string k; if (e.part.partInfo != null && parts.TryGetValue(e.part.partInfo.name.Replace('_', '.'), out k) && all.TryGetValue(k, out f)) return f;
            bool lf = false, ox = false, h2 = false, ch4 = false, air = false, solid = false, mono = false;
            Rules.Load(); foreach (var p in e.propellants) switch (p.name)
                {
                    default: Burns b; if (ModFuels.Breathes(p.name)) air = true; if (Burn.ox.Contains(p.name)) ox = true; if (Burn.what.TryGetValue(p.name, out b)) switch (b.fuel) { case "kerolox": lf = true; break; case "methalox": ch4 = true; break; case "hydrolox": h2 = true; break; case "solid": solid = true; break; case "hypergolic": mono = true; break; } break;   // ethanol, aniline, Tonka ... of RealFuels: their engines had no smoke at all (GitHub issues 3 and 4)
                    case "SolidFuel": case "PSPC": case "HTPB": case "PBAN": case "HNIW": solid = true; break; case "LiquidFuel": case "Kerosene": lf = true; break; case "Oxidizer": case "LqdOxygen": ox = true; break;
                    case "LqdHydrogen": h2 = true; break; case "LqdMethane": ch4 = true; break; case "IntakeAir": case "IntakeAtm": air = true; break; case "MonoPropellant": case "Hydrazine": case "Aerozine50": case "MMH": case "UDMH": mono = true; break;
                }
            return all[solid ? "solid" : air ? "jet" : h2 && ox ? "hydrolox" : ch4 && ox ? "methalox" : lf && ox ? "kerolox" : mono ? "hypergolic" : "none"];
        }
        // Schmidt-Appleman: is the air cold enough for exhaust water to freeze into a visible trail? (pressure Pa, temperature K)
        public bool Freezes(double pa, double kelvin) => Ice(pa, kelvin) > 0.5f;
        // 0 to 1: eddies mix differently, so the trail turns white over a band of about 36 degrees (wider than real air, so it reads as gradual at rocket speed), not at one height
        public float Ice(double pa, double kelvin) { double g = contrail * pa - 0.053, t = g <= 0.004 ? -75 : -46.46 + 9.43 * Math.Log(g) + 0.72 * Math.Log(g) * Math.Log(g); return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(20, -16, (float)(kelvin - 273.15 - t))); }
    }
}
