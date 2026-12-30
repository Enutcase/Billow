using System; using System.Collections.Generic; using System.IO; using System.Linq; using UnityEngine;
namespace Billow
{
    // Fuels of other mods that Billow does not know (user, 2026-12-30: "detect mod fuels and ask user to set it up, otherwise default to something"; GitHub issue 3).
    // Looks through the engines of all installed parts, also through the mixtures that RealFuels lets one choose, and lists what keeps an engine from being recognised. Each gets a guess that counts at once; the player's own choice wins and is kept in PluginData/Fuels.cfg
    static class ModFuels
    {
        internal class Entry { public string name, title, guess, choice, example; public int engines; public bool sure; public string As => choice ?? guess; }
        internal static readonly string[] kinds = { "kerolox", "methalox", "hydrolox", "hypergolic", "solid", "oxidizer", "nothing" }, labels = { "Dark smoke, as kerosene", "Little smoke, as methane", "White steam, as hydrogen", "Light haze, monopropellant", "Thick white, solid fuel", "Oxidizer, burns with others", "No smoke" };
        internal static string Label(string k) { int i = Array.IndexOf(kinds, k); return i < 0 ? k : labels[i]; }
        internal static readonly List<Entry> list = new List<Entry>(); static readonly HashSet<string> asked = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, string> chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); static bool scanned, read; internal static string note = "";
        static string Place => KSPUtil.ApplicationRootPath + "GameData/Billow/PluginData/Fuels.cfg";
        // never a fuel that smokes, whatever it is mixed with
        static readonly string[] quiet = { "electric", "xenon", "argon", "krypton", "neon", "helium", "lithium", "uranium", "plutonium", "thorium", "tritium", "antimatter", "antiproton", "plasma", "fusion", "nuclear", "nuk", "fission", "charge", "nitrogen", "carbondioxide", "water", "steam", "iodine", "mercury", "caesium", "ptfe", "teflon", "vacuum", "exotic", "photon", "pressur", "coolant", "he3", "co2", "compressedair" };
        static bool Any(string s, params string[] w) => w.Any(x => s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
        internal static string Guess(string name, string title, bool withOx, bool electric, float density, out bool sure)
        {
            string s = name + " " + title; sure = true; if (electric) return "nothing";
            if (Any(s, "peroxide", "oxidi", "oxygen", "lox", "fluor", "nitricacid", "nitric acid", "fuming", "irfna", "iwfna", "tetroxide", "nitrous", "perchlor", "n2o4", "chlorine")) return "oxidizer"; if (Any(s, "hydrazin", "mmh", "udmh", "aerozine", "monoprop", "alumizine")) return "hypergolic";
            if (Any(s, "solid", "apcp", "htpb", "pban", "ngnc", "propellantgrain", "powder", "thermite", "alumin")) return "solid"; if (Any(s, "nitromethane")) return "kerolox"; if (Any(s, "lqdmethane", "methane", "lng", "ethane", "ethylene", "naturalgas", "natural gas")) return "methalox"; if (Any(s, quiet)) return "nothing"; if (Any(s, "hydrogen", "lqdhydrogen", "lh2", "deuter", "ammonia")) return "hydrolox";
            if (Any(s, "keros", "rp-1", "rp1", "diesel", "gasoline", "petrol", "avgas", "oil", "alcohol", "ethanol", "methanol", "propan", "butan", "octane", "nitromethane", "jetfuel", "jet fuel", "biofuel", "syntin", "hydyne", "aniline", "furfuryl", "turpentine", "tonka", "benzene", "toluene", "pentaborane", "diborane")) return "kerolox";
            sure = false; if (withOx) return "kerolox"; return density > 0 && density < 1e-4f ? "nothing" : "hypergolic";   // nobody knows: something that burns with an oxidizer smokes like kerosene, a liquid on its own leaves a light haze, a gas nothing
        }
        // air from an intake, whatever the mod calls it: the engine is a jet
        internal static bool Breathes(string x) => x == "IntakeAir" || x == "IntakeAtm" || Any(x, "intake") && Any(x, "air", "atm", "oxygen");
        static void Collect(ConfigNode n, bool engine, List<List<string>> to)
        {
            string mod = n.name == "MODULE" ? n.GetValue("name") ?? "" : null; if (mod != null) engine = mod.IndexOf("Engine", StringComparison.OrdinalIgnoreCase) >= 0; if (engine) { var l = n.GetNodes("PROPELLANT").Select(p => p.GetValue("name")).Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Trim()).ToList(); if (l.Count > 0) to.Add(l); }
            foreach (ConfigNode c in n.nodes) if (c.name != "PROPELLANT" && c.name != "RESOURCE") Collect(c, engine, to);
        }
        static void Scan()
        {
            if (scanned || PartLoader.LoadedPartsList == null || PartLoader.LoadedPartsList.Count == 0 || PartResourceLibrary.Instance == null) return; scanned = true; var found = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase); var with = new Dictionary<string, bool[]>(StringComparer.OrdinalIgnoreCase); int parts = 0;
            foreach (var a in PartLoader.LoadedPartsList)
            {
                if (a == null || a.partPrefab == null) continue; var sets = new List<List<string>>(); try { if (a.partConfig != null) Collect(a.partConfig, false, sets); foreach (var e in a.partPrefab.FindModulesImplementing<ModuleEngines>()) if (e.propellants != null) sets.Add(e.propellants.Select(p => p.name).ToList()); } catch { continue; } if (sets.Count == 0) continue; parts++; var here = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in sets)
                {
                    bool air = s.Any(Breathes), ox = s.Any(Burn.ox.Contains), self = false, burns = false; foreach (string x in s) { Burns b; if (Burn.what.TryGetValue(x, out b)) { burns = true; self |= b.self; } } if (air || self || burns && ox) continue;   // recognised
                    bool electric = s.Contains("ElectricCharge"); foreach (string x in s)
                    {
                        if (x == "ElectricCharge" || Burn.what.ContainsKey(x) || Burn.ox.Contains(x) || PartResourceLibrary.Instance.GetDefinition(x) == null) continue; bool[] w; if (!with.TryGetValue(x, out w)) with[x] = w = new[] { false, true }; w[0] |= ox || s.Any(y => y != x && Any(y, "oxid", "oxygen", "lox", "fluor", "nitric")); w[1] &= electric;
                        Entry e; if (!found.TryGetValue(x, out e)) found[x] = e = new Entry { name = x, example = a.title }; if (here.Add(x)) e.engines++;
                    }
                }
            }
            foreach (var e in found.Values) { var d = PartResourceLibrary.Instance.GetDefinition(e.name); e.title = string.IsNullOrEmpty(d.displayName) || d.displayName.StartsWith("#") ? e.name : d.displayName; e.guess = Guess(e.name, e.title, with[e.name][0], with[e.name][1], d.density, out e.sure); }
            list.Clear(); list.AddRange(found.Values.OrderBy(e => e.guess == "nothing").ThenBy(e => e.title, StringComparer.OrdinalIgnoreCase)); note = parts + " engines looked at, " + list.Count + " unknown fuels"; Debug.Log("[Billow] " + note + (list.Count > 0 ? ": " + string.Join(", ", list.Select(e => e.name + " = " + e.guess + (e.sure ? "" : " (not sure)"))) : ""));
        }
        static void Read()
        {
            if (read) return; read = true; try { var n = File.Exists(Place) ? ConfigNode.Load(Place)?.GetNode("BILLOW_FUELS") : null; if (n == null) return; foreach (var f in n.GetNodes("FUEL")) { string a = f.GetValue("name"), b = f.GetValue("as"); if (a != null && b != null && kinds.Contains(b.Trim())) chosen[a.Trim()] = b.Trim(); } foreach (string s in n.GetValues("asked")) asked.Add(s.Trim()); } catch (Exception e) { Debug.LogWarning("[Billow] Fuels.cfg not read: " + e.Message); }
        }
        // after the rules file has been read, and after each choice
        internal static void Apply()
        {
            try { Scan(); Read(); foreach (var e in list) { string c; e.choice = chosen.TryGetValue(e.name, out c) ? c : null; Burn.what.Remove(e.name); Burn.ox.Remove(e.name); if (e.As == "oxidizer") Burn.ox.Add(e.name); else if (e.As != "nothing") Burn.what[e.name] = new Burns { fuel = e.As, self = e.As == "solid" || e.As == "hypergolic" }; } }
            catch (Exception e) { Debug.LogWarning("[Billow] fuels of other mods: " + e); }
        }
        internal static void Choose(Entry e, string kind) { if (kind == null || kind == e.guess) chosen.Remove(e.name); else chosen[e.name] = kind; asked.Add(e.name); Apply(); Save(); }
        // asks only for what could smoke; engines that run on electricity or bare gas are listed, but are no question
        internal static List<Entry> Open { get { return list.Where(e => e.guess != "nothing" && !asked.Contains(e.name) && !chosen.ContainsKey(e.name)).ToList(); } }
        internal static void Asked() { foreach (var e in list) asked.Add(e.name); Save(); }
        static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Place)); var n = new ConfigNode(); var b = n.AddNode("BILLOW_FUELS"); foreach (var c in chosen) { var f = b.AddNode("FUEL"); f.AddValue("name", c.Key); f.AddValue("as", c.Value); } foreach (string s in asked.OrderBy(x => x)) b.AddValue("asked", s); n.Save(Place, "Billow: fuels of other mods, written by the menu in the game (page Fuels). as = " + string.Join(", ", kinds));
            }
            catch (Exception e) { Debug.LogWarning("[Billow] Fuels.cfg not saved: " + e.Message); }
        }
    }
}
