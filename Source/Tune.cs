using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using UnityEngine;
namespace Billow
{
    enum Section { Smoke, Engines, Fuels, Blasts, Wrecks, Dust, Soil, Entry, Materials, Space, Light, Air, Limits, Rest, Lean }   // sections of the page "Advanced", in this order
    enum When { Live, New }         // Live: also smoke already in the air. New: only smoke made from now on
    enum Kind { Slider, Switch, Key }
    // One advanced setting. "v" is what the rest of the code reads: a plain number, ready at any time.
    class Knob
    {
        public string name, label, note; public Section part; public When when; public int digits;
        public float std, low, high, min, max;   // standard value, ends of the slider, hard limits
        public float v, own; public bool changed;
        // a setting that changes a value of the rules (SmokeRules.cfg): "get" reads what code and file say, that is its standard; "put" writes the value that counts
        internal Func<float> get; internal Action<float> put; internal float code; internal bool field;
        public Kind kind; public string head;                      // the fuel or material it belongs to
        public Knob[] group; public string gname;   // red, green and blue of one colour; they change and go back together
        public bool slow, gone; public bool First => group == null || group[0] == this;
        internal void Refresh() { v = changed && Tune.Counts ? own : std; }
        public void Set(float x)
        {
            if (float.IsNaN(x) || float.IsInfinity(x)) return; own = Mathf.Abs(x - std) < 0.5f * Mathf.Pow(10, -digits) ? std : (float)Math.Round(Mathf.Clamp(x, min, max), digits);
            if (group == null) changed = own != std; else { bool any = false; foreach (var k in group) any |= k.own != k.std; foreach (var k in group) { k.changed = any; k.Refresh(); } } Refresh(); if (put != null && !Tune.many) Rules.Apply();
        }
        public void Back() { foreach (var k in group ?? new[] { this }) { k.own = k.std; k.changed = false; k.Refresh(); } if (put != null && !Tune.many) Rules.Apply(); }
        // the standard has been read again. A value of the player's stays
        internal void Standard(float x) { std = x; if (!changed) own = x; Refresh(); }
        public string Text => own.ToString(digits == 0 ? "0" : "0." + new string('#', digits), CultureInfo.InvariantCulture);
    }
    // Every advanced setting, in one table: menu, file and limits are made from it. A new setting is one line here and the place that reads its "v".
    // With the standard value the picture must be exactly the one without the setting: billow/tests/advanced/same.py checks that.
    static class Tune
    {
        public static readonly List<Knob> All = new List<Knob>(); static readonly Dictionary<string, Knob> byName = new Dictionary<string, Knob>();
        static Knob N(string name, Section part, string label, float std, float low, float high, float min, float max, When when, string note, int digits = 2) { var k = new Knob { name = name, part = part, label = label, std = std, own = std, v = std, low = low, high = high, min = min, max = max, when = when, note = note, digits = digits }; All.Add(k); byName.Add(name, k); return k; }

        //                                      name in the file        section     label                       now    slider    hard limits
        public static readonly Knob sun    = N("light.sun",        Section.Light, "Sunlight on smoke",        1,     0.2f, 2,  0, 5,  When.Live, "How bright the sunny side is.");
        public static readonly Knob sky    = N("light.sky",        Section.Light, "Light from the sky",       1,     0.2f, 2,  0, 5,  When.Live, "Brightens the shaded side from above.");
        public static readonly Knob soil   = N("light.ground",     Section.Light, "Light from the ground",    1,     0,    3,  0, 8,  When.Live, "Brightens the underside.");
        public static readonly Knob dayLow = N("light.lowSun",     Section.Light, "Sky light with a low sun", 0.32f, 0,    1,  0, 2,  When.Live, "How bright shaded smoke stays at sunrise and sunset.");
        public static readonly Knob dusk   = N("light.dusk",       Section.Light, "Colours of dusk",          3,     0,    6,  0, 12, When.Live, "How strongly the bright side of an evening sky colours the smoke.", 1);
        public static readonly Knob flames = N("light.flames",     Section.Light, "Engine flames light the smoke", 1, 0,   3,  0, 8,  When.Live, "Best seen at night.");
        public static readonly Knob glow   = N("light.glow",       Section.Light, "Glow of hot smoke",        1,     0,    2,  0, 4,  When.Live, "Behind the nozzle. Turn it down if a contrasty TUFX profile bleaches the plume to white.");
        public static readonly Knob shadow = N("light.shadow",     Section.Light, "Shadow of smoke",          0.85f, 0,    1,  0, 1,  When.Live, "How dark smoke makes the ground. Needs the switch Smoke shadows.");

        // ----- smoke in general -----
        public static readonly Knob trailThick = N("smoke.trails",   Section.Smoke, "All trails, thickness",     1, 0,    3, 0, 10,    When.Live, "Everything that is drawn as a trail, also what already hangs in the air.");
        public static readonly Knob cloudThick = N("smoke.clouds",   Section.Smoke, "Clouds, thickness",         1, 0.2f, 3, 0.05f, 10, When.Live, "The clouds on the ground and of explosions.");
        public static readonly Knob lumps      = N("smoke.lumps",    Section.Smoke, "Lumps in trails",           1, 0,    1.5f, 0, 2,  When.Live, "0: smooth.");
        public static readonly Knob billows    = N("smoke.billows",  Section.Smoke, "Rough folds of plumes",     1, 0,    3, 0, 10,    When.Live, "0: nearly even. High: rough from the nozzle on.");
        public static readonly Knob crisp      = N("smoke.crisp",    Section.Smoke, "Crisp folds in clouds",     1, 0,    1.3f, 0, 3,  When.Live, "Low: soft haze.");
        public static readonly Knob folds      = N("smoke.folds",    Section.Smoke, "Size of the folds",         0, -1,   1, -2, 2,     When.Live, "-1 fine, 0 standard, 1 coarse. Clouds change over a few seconds.", 0);
        public static readonly Knob spread     = N("smoke.spread",   Section.Smoke, "Old trails spread",         1, 0,    3, 0, 10,    When.Live, "How wide they grow as they age.");
        // ----- engines -----
        public static readonly Knob engineThick = N("engine.thick",  Section.Engines, "Smoke of engines, thickness", 1, 0, 3, 0, 10,    When.New,  "Also of burning wreckage.");
        public static readonly Knob engineLife  = N("engine.lasts",  Section.Engines, "It lasts",                1, 0.2f, 5, 0.05f, 20, When.New, "For every fuel. Changes how fast it clears, not how thick it starts.");
        public static readonly Knob plumeWide   = N("engine.wide",   Section.Engines, "Width of plumes",         1, 0.5f, 2, 0.2f, 5,  When.Live, "Wider ones are thinner: it is the same smoke.");
        public static readonly Knob reach       = N("engine.reach",  Section.Engines, "Reach of the exhaust",    1, 0.3f, 2, 0.1f, 4, When.New,  "How far an engine throws its smoke before the air stops it. 1 follows from its thrust, the speed and the air.");
        public static readonly Knob join        = N("engine.join",   Section.Engines, "Several engines: smoke joins after", 1, 0.3f, 3, 0.1f, 6, When.Live, "High: each engine keeps its own stream for longer.");
        public static readonly Knob smooth      = N("engine.smooth", Section.Engines, "Smooth stretch",          1, 0.3f, 4, 0.1f, 20, When.Live, "How far behind the nozzle the plume stays smooth.");
        public static readonly Knob bell        = N("engine.open",   Section.Engines, "Plumes open in thin air", 1, 0,    2, 0, 5,     When.New,  "How much wider they get high up.");
        public static readonly Knob veil        = N("engine.veil",   Section.Engines, "Booster smoke in thin air", 1, 0.2f, 4, 0, 20,  When.New,  "Its thickness above about 10 km. Never more than the booster makes.");
        public static readonly Knob fan         = N("engine.fan",    Section.Engines, "Booster smoke high up spreads", 1, 0, 2, 0, 5,  When.Live, "Above about 15 km.");
        public static readonly Knob rise        = N("engine.rise",   Section.Engines, "Hot smoke rises",         1, 0,    3, 0, 10,    When.New,  "Also of burning wreckage.");
        // ----- explosions -----
        public static readonly Knob firstPuff   = N("engine.first",  Section.Engines, "First puff of an engine",  1, 0,    2, 0, 5,     When.New,  "Soot for half a second when it lights. Clean fuels show little.");
        public static readonly Knob wisp        = N("engine.wisp",   Section.Engines, "Last wisp of an engine",   1, 0,    3, 0, 8,     When.New,  "Smoke from the nozzle after cut-off, for some two seconds.");
        public static readonly Knob frost       = N("engine.frost",  Section.Engines, "Cold tanks vent",          1, 0,    3, 0, 8,     When.New,  "White mist from tanks with oxidizer, hydrogen or methane while the craft stands. Stops when its engines light.");
        public static readonly Knob shed        = N("engine.shed",   Section.Engines, "Frost shaken off at lift-off", 1, 0, 3, 0, 8,     When.New,  "Mist and flakes of ice from cold tanks that have stood on the pad.");
        public static readonly Knob thruster    = N("engine.rcs",    Section.Engines, "Puffs of control thrusters", 1, 0,  3, 0, 8,     When.New,  "RCS.");
        public static readonly Knob blastSize  = N("blast.size",     Section.Blasts, "Size",                     1, 0.3f, 2, 0.1f, 4,  When.New,  "Only the look: what breaks stays the same.");
        public static readonly Knob blastLast  = N("blast.lasts",    Section.Blasts, "Fire lasts",               1, 0.3f, 3, 0.1f, 6,  When.New,  "");
        public static readonly Knob fireBright = N("blast.fire",     Section.Blasts, "Brightness of the fire",   1, 0,    2, 0, 4,     When.New,  "0: only smoke.");
        public static readonly Knob climb      = N("blast.climbs",   Section.Blasts, "Fireball climbs",          1, 0,    2, 0, 4,     When.Live, "");
        public static readonly Knob blastClear = N("blast.clears",   Section.Blasts, "Cloud clears",             1, 0.2f, 4, 0.05f, 20, When.Live, "Higher: gone sooner.");
        public static readonly Knob puffThick  = N("blast.puffs",    Section.Blasts, "Smoke of puffs, thickness", 1, 0,   3, 0, 10,    When.New,  "Explosions too far, too fast or too many for a cloud of their own.");
        public static readonly Knob puffLife   = N("blast.puffLast", Section.Blasts, "Smoke of puffs lasts",     1, 0.2f, 4, 0.05f, 15, When.New, "");
        public static readonly Knob streaks    = N("blast.trails",   Section.Blasts, "Flying trails",            1, 0,    2, 0, 4,     When.New,  "Smoking bits and burning lumps that are thrown out.");
        public static readonly Knob earthUp    = N("blast.earth",    Section.Blasts, "Earth thrown up",          1, 0,    2, 0, 4,     When.New,  "How high.");
        public static readonly Knob lumpsUp    = N("blast.lumps",    Section.Blasts, "Lumps of earth",           1, 0,    2, 0, 4,     When.New,  "How many fly out, each with its trail of dirt. Needs air.");
        public static readonly Knob curtain    = N("blast.curtain",  Section.Blasts, "Curtain of dirt, thickness", 1, 0,  3, 0, 10,    When.New,  "The sheet of earth that bursts out, with and without air.");
        public static readonly Knob dirtLast   = N("blast.dustLast", Section.Blasts, "Fine dust hangs",          1, 0.2f, 4, 0.05f, 15, When.New, "The dust that is left when the dirt has come down.");
        public static readonly Knob blastDust  = N("blast.dustThick", Section.Blasts, "Dust kicked up",          1, 0,    2.5f, 0, 5,  When.New,  "How much soil the foot of an explosion takes along.");
        public static readonly Knob shaken     = N("blast.shaken",   Section.Blasts, "Dust shaken off the ground", 1, 0,  3, 0, 10,    When.New,  "The thin sheet behind the shock wave of a strong blast.");
        public static readonly Knob flash      = N("blast.flash",    Section.Blasts, "Flash and sparks without air", 1, 0, 2, 0, 4,    When.New,  "How bright.");
        // ----- wreckage -----
        public static readonly Knob burnChance = N("wreck.chance",   Section.Wrecks, "Torn tanks burn, chance",  1, 0,    1.25f, 0, 2,  When.New,  "0: never.");
        public static readonly Knob burnMost   = N("wreck.most",     Section.Wrecks, "Burn at once, at most",    40, 0,   40, 0, 40,    When.New,  "Never more than 10, or 40 with Keep all smoke.", 0);
        public static readonly Knob burnLast   = N("wreck.lasts",    Section.Wrecks, "They burn for",            1, 0.3f, 3, 0.1f, 10, When.New,  "Longer also means a weaker jet: it is the same fuel.");
        public static readonly Knob burnForce  = N("wreck.force",    Section.Wrecks, "How hard it shoots out",   1, 0.2f, 3, 0.1f, 6,  When.Live, "Speed of what leaves a torn tank. More also pushes loose wreckage harder.");
        public static readonly Knob burnPush   = N("wreck.push",     Section.Wrecks, "Push of the jet",          1, 0,    2, 0, 5,     When.New,  "CHANGES THE FLIGHT: moves loose wreckage, never a craft you can fly.");
        public static readonly Knob burnBlow   = N("wreck.blows",    Section.Wrecks, "Chance that they blow up", 1, 0,    1.5f, 0, 3,  When.New,  "CHANGES THE FLIGHT: destroys loose wreckage, never a craft you can fly.");
        public static readonly Knob poolMany   = N("wreck.fires",    Section.Wrecks, "Burning fuel on the ground", 1, 0,  2, 0, 4,     When.New,  "How large the burning pool or streak is after a crash. 0: none.");
        public static readonly Knob poolLast   = N("wreck.firesLast", Section.Wrecks, "It burns for",           1, 0.2f, 2, 0.05f, 3, When.New, "At 1: 8 to 20 seconds, by how much fuel there was. Never longer than 20.");
        public static readonly Knob poolHard   = N("wreck.firesHard", Section.Wrecks, "How violently it burns", 1, 0.3f, 2, 0.1f, 4,  When.Live, "");
        public static readonly Knob crashMs    = N("wreck.frame",    Section.Wrecks, "Crash time in one frame, ms", 8, 2, 30, 1, 200,  When.Live, "Lower: smoother, parts break a little later. Needs Smooth crashes.", 0);
        // ----- dust and water -----
        public static readonly Knob dust       = N("dust.thick",     Section.Dust, "Dust of wheels and slides", 1, 0,    3, 0, 10,    When.New,  "Also touchdowns, and what blasts throw up where there is no air.");
        public static readonly Knob dustLast   = N("dust.lasts",     Section.Dust, "It lasts",                  1, 0.2f, 4, 0.05f, 20, When.New, "");
        public static readonly Knob engineDust = N("dust.engines",   Section.Dust, "Dust under engines",        1, 0,    2, 0, 4,     When.New,  "How much they dig up.");
        public static readonly Knob splashHigh = N("water.high",     Section.Dust, "Height of splashes",        1, 0.3f, 2, 0.1f, 4,  When.New,  "");
        public static readonly Knob splashLast = N("water.lasts",    Section.Dust, "Foam lasts",                1, 0.5f, 2, 0, 6,     When.Live, "");
        // ----- wind and sound -----
        public static readonly Knob windLow   = N("wind.low",        Section.Air, "Wind near the ground",       0.30f, 0, 1, 0, 3,     When.Live, "Share of the measured wind that moves smoke.");
        public static readonly Knob windHigh  = N("wind.high",       Section.Air, "Wind high up",               0.12f, 0, 0.5f, 0, 1,  When.Live, "Share of the speed of the clouds.");
        public static readonly Knob windOwn   = N("wind.own",        Section.Air, "My own wind",                0, 0,    1, 0, 1,      When.Live, "Near the ground, instead of the measured one.", 0);
        public static readonly Knob windSpeed = N("wind.speed",      Section.Air, "My wind, m/s",               3, 0,    20, 0, 60,    When.Live, "", 1);
        public static readonly Knob windTo    = N("wind.towards",    Section.Air, "My wind blows towards",      90, 0,   360, 0, 360,  When.Live, "0 north, 90 east, 180 south, 270 west.", 0);
        public static readonly Knob soundFrom = N("sound.from",      Section.Air, "Late sound starts at, m",    25, 0,   500, 0, 100000, When.New, "Nearer explosions are heard at once. Needs Late explosion sound.", 0);
        public static readonly Knob soundSpeed = N("sound.speed",    Section.Air, "Speed of sound",             1, 0.3f, 3, 0.1f, 20,  When.New,  "1 is the real one.");
        public static readonly Knob silence   = N("sound.space",     Section.Air, "Silence across space",       1, 0,    1, 0, 1,      When.New,  "Off: explosions without air are heard at once.", 0);
        // ----- limits. Only Budget.cs reads them -----
        public static readonly Knob picture   = N("limit.picture",   Section.Limits, "Size of the smoke picture",  1, 0.5f, 2, 0.3f, 3,    When.Live, "Sharper or softer, on top of Picture quality. Never more than the screen has.");
        public static readonly Knob stride    = N("limit.step",      Section.Limits, "Length of the steps",        1, 0.6f, 2, 0.4f, 3,    When.Live, "Through the smoke, on top of Picture quality. Low: finer and slower.");
        public static readonly Knob rays      = N("limit.rays",      Section.Limits, "Rays for a dot of a far cloud", 4, 1, 4, 1, 4,       When.Live, "Fewer: faster, but far clouds look grainy.", 0);
        public static readonly Knob pieces    = N("limit.pieces",    Section.Limits, "Pieces of trail drawn",      2048, 400, 8192, 200, 8192, When.Live, "With more smoke than this, the least visible goes. Keep all smoke always takes 8192.", 0);
        public static readonly Knob extras    = N("limit.trails",    Section.Limits, "Trails that effects may add", 1, 0.25f, 2, 0, 8,     When.New,  "With many trails in the air, blasts, dust and re-entry add fewer of their own.");
        public static readonly Knob pressBusy = N("limit.pressBusy", Section.Limits, "Pressure rounds, stirred clouds", 11, 6, 26, 6, 40,  When.Live, "While engines or blasts stir a cloud. More: it flows round things more exactly.", 0);
        public static readonly Knob pressCalm = N("limit.pressCalm", Section.Limits, "Pressure rounds, calm clouds", 8, 6, 26, 6, 40,      When.Live, "", 0);
        // ----- what Performance mode leaves alone. Only Budget.cs reads them -----
        static Knob P(string name, string label, string note) { var k = N("performance." + name, Section.Lean, label, 0, 0, 1, 0, 1, When.Live, note, 0); k.kind = Kind.Switch; return k; }
        public static readonly Knob keepPicture = P("picture", "Keep the sharp picture", "Uses your Picture quality for its size.");
        public static readonly Knob keepSteps   = P("steps",   "Keep fine folds",        "Uses your Picture quality for the steps through the smoke.");
        public static readonly Knob keepShade   = P("shade",   "Keep soft shadows",      "Smoother shadows of smoke, and a finer space jellyfish.");
        public static readonly Knob keepFar     = P("far",     "Keep far clouds smooth", "All rays for each dot of a far cloud.");
        public static readonly Knob keepPieces  = P("pieces",  "Keep long trails whole", "As many pieces of trail as without Performance mode.");
        public static readonly Knob keepTrails  = P("trails",  "Keep small trails",      "Debris, dirt and sparks of many blasts at once.");
        public static readonly Knob keepFlow    = P("flow",    "Keep the full swirl",    "Clouds flow round things as exactly as without Performance mode.");
        // ----- behaviour -----
        public static readonly Knob warp      = N("rest.warp",       Section.Rest, "Smoke cleared above time warp", 4.5f, 1, 10, 1, 100, When.Live, "Not in physics warp.", 1);
        public static readonly Knob oldest    = N("rest.oldest",     Section.Rest, "Oldest smoke, seconds",     900, 60, 3600, 10, 20000, When.Live, "Older trails go in any case.", 0);
        public static readonly Knob key       = N("rest.key",        Section.Rest, "Billow on and off: Alt and", (int)KeyCode.F9, 8, 319, 8, 319, When.Live, "Click, then press the new key. Esc: leave it.", 0);
        public static readonly Knob entryGlow  = N("entry.glow",  Section.Entry, "Glow round the craft",     1,     0,    2,  0, 5,  When.Live, "Only Billow's own glow; Firefly draws its flames itself.");
        public static readonly Knob entryCloud = N("entry.cloud", Section.Entry, "Cloud it leaves",          1,     0,    3,  0, 8,  When.New,  "How thick the trail behind it is.");

        // ----- values of the rules. The standard is what SmokeRules.cfg says, so the numbers here only count when the file has no such line -----
        static Knob R(Section part, string name, string label, Func<float> get, Action<float> put, float low, float high, float min, float max, When when, string note, int digits = 2, bool slow = false) { var k = N(name, part, label, get(), low, high, min, max, when, note, digits); k.get = get; k.put = put; k.code = k.std; k.field = true; k.slow = slow; return k; }
        static Knob Own(string name, Section part, string head, string label, Func<float> get, Action<float> put, float low, float high, float min, float max, When when, string note, int digits = 2, bool slow = false) { Knob k; if (byName.TryGetValue(name, out k)) { k.get = get; k.put = put; k.gone = false; return k; } k = N(name, part, label, get(), low, high, min, max, when, note, digits); k.get = get; k.put = put; k.head = head; k.slow = slow; return k; }
        static void Colour(string name, Section part, string head, string label, Func<Color> get, Action<Color> put, float high, float max, When when, string note, Func<Color> cur = null, int digits = 2)   // cur: the colour in use, where it is not what "get" gives (the standard)
        {
            cur = cur ?? get; var g = new Knob[3]; string[] ch = { "red", "green", "blue" }, text = { "Red", "Green", "Blue" }; bool old = byName.ContainsKey(name + ".red");
            for (int i = 0; i < 3; i++) { int c = i; g[i] = Own(name + "." + ch[i], part, head, text[i], () => get()[c], x => { var q = cur(); q[c] = x; put(q); }, 0, high, 0, max, when, note, digits); } if (!old) foreach (var k in g) { k.group = g; k.gname = label; }
        }
        static Tune()
        {
            windOwn.kind = silence.kind = Kind.Switch; key.kind = Kind.Key; engineLife.slow = puffLife.slow = streaks.slow = oldest.slow = picture.slow = pieces.slow = extras.slow = pressBusy.slow = pressCalm.slow = true;
            R(Section.Smoke,   "smoke.renew",    "Calm clouds change, seconds", () => Box.SlowTurn,    x => Box.SlowTurn = x,    10, 90, 4, 600, When.Live, "Time for one round of new detail.", 0);
            R(Section.Engines, "engine.hold",    "Full thickness, share of its life", () => Trail.hold, x => Trail.hold = x,    0, 0.6f, 0, 0.9f, When.Live, "After that it begins to clear.");
            R(Section.Engines, "engine.flame",   "Glowing stretch of boosters", () => Trail.flameLong, x => Trail.flameLong = x, 0, 0.12f, 0, 0.5f, When.New, "Metres for each root of a newton: 0.047 is 165 m behind a Shuttle.", 3);
            R(Section.Engines, "engine.pillar",  "Pillar under a hovering craft", () => Trail.cone,    x => Trail.cone = x,      0.05f, 0.3f, 0.02f, 1, When.Live, "Its width.");
            R(Section.Engines, "engine.flow", "Folds move with the exhaust", () => Trail.flow, x => Trail.flow = x, 0, 1, 0, 1, When.New, "0: they hang in the air where the engine passed. 1: as fast as the gas, near the nozzle drawn out into threads.");
            R(Section.Engines, "bda.trail", "BDArmory missiles, smoke", () => Bda.trail, x => Bda.trail = x, 0, 2, 0, 4, When.New, "0: BDArmory draws its own trail.");
            R(Section.Blasts, "bda.blast", "BDArmory warheads, size", () => Bda.blast, x => Bda.blast = x, 0, 2, 0, 3, When.New, "0: Volumetric Explosion FX draws them. Nuclear ones it always draws.");
            R(Section.Engines, "engine.eddies",  "Eddies along the edge",       () => Trail.rolls,     x => Trail.rolls = x,     0, 2, 0, 4, When.Live, "Curls that roll up where the plume meets the air.");
            R(Section.Engines, "engine.through", "Thrust blows through smoke",  () => Core.bore ? 1 : 0, x => Core.bore = x > 0.5f, 0, 1, 0, 1, When.Live, "Also from engines high above the cloud.", 0).kind = Kind.Switch;
            R(Section.Smoke,   "smoke.mix",      "Trails mix where they touch", () => Core.merge ? 1 : 0, x => Core.merge = x > 0.5f, 0, 1, 0, 1, When.Live, "Off: they pass through each other.", 0).kind = Kind.Switch;
            R(Section.Smoke,   "smoke.pushed",   "Craft push smoke aside",      () => Core.wakes ? 1 : 0, x => Core.wakes = x > 0.5f, 0, 1, 0, 1, When.Live, "", 0).kind = Kind.Switch;
            R(Section.Dust,    "dust.storm",     "Haze of dust storms",         () => Core.storm ? 1 : 0, x => Core.storm = x > 0.5f, 0, 1, 0, 1, When.Live, "Smoke fades into a storm like everything else.", 0).kind = Kind.Switch;
            R(Section.Limits,  "limit.sparse",   "Fewer rays where smoke is even", () => Core.choose ? 1 : 0, x => { Core.choose = x > 0.5f; if (!Core.choose) Core.sparse = false; }, 0, 1, 0, 1, When.Live, "Billow does this by itself when smoke fills the view. Off: slower crashes.", 0).kind = Kind.Switch;
            R(Section.Space,   "space.dome",     "Size of the dome",            () => Core.bloomBell,  x => Core.bloomBell = x,  2, 12, 1, 30, When.New, "", 1);
            R(Section.Space,   "space.stage",    "Next stage lights up brighter", () => Core.bloomStage, x => Core.bloomStage = x, 0, 6, 0, 20, When.New, "For some ten seconds after staging. 0: not brighter.", 1);
            R(Section.Space,   "space.vents",    "Puffs and vents after cut-off", () => Core.bloomVents, x => Core.bloomVents = x, 0, 3, 0, 10, When.New, "What a stage blows off when its engines have stopped.", 1);
            R(Section.Space,   "space.relight",  "Glow of a booster that relights", () => Core.bloomRelight, x => Core.bloomRelight = x, 0, 3, 0, 10, When.Live, "Orange light inside the old dome.", 1);
            R(Section.Engines, "engine.dying",   "Green exhaust of a dying engine", () => Rules.dying, x => Rules.dying = x,     0, 1, 0, 1, When.New, "Needs the switch Coloured smoke.");
            R(Section.Blasts,  "blast.colour",   "Colour from the part that broke", () => Rules.blasts, x => Rules.blasts = x,   0, 1, 0, 1, When.New, "Needs the switch Coloured smoke.");
            R(Section.Blasts,  "blast.bend",     "Shock wave bends the picture", () => Core.bendAir,   x => Core.bendAir = x,    0, 0.02f, 0, 0.1f, When.Live, "", 4);
            R(Section.Blasts,  "blast.nudge",    "Shock wave pushes smoke",     () => Core.nudge,      x => Core.nudge = x,      0, 0.4f, 0, 1, When.Live, "");
            R(Section.Dust,    "dust.sheet",     "Sheet along the ground",      () => Core.rayShow,    x => Core.rayShow = x,    0, 3, 0, 10, When.Live, "The dust that races away from under an engine.");
            R(Section.Dust,    "dust.sheetHome", "Its brightness on Kerbin",    () => Core.rayHome,    x => Core.rayHome = x,    0.1f, 2, 0, 5, When.Live, "");
            R(Section.Dust,    "dust.sheetAir",  "On other planets with air",   () => Core.rayLight,   x => Core.rayLight = x,   0.2f, 2, 0, 5, When.Live, "");
            R(Section.Dust,    "dust.sheetBare", "Without air",                 () => Core.rayLightVac, x => Core.rayLightVac = x, 0.2f, 2, 0, 5, When.Live, "");
            R(Section.Space,   "space.on",       "Exhaust in near space",       () => Core.bloom ? 1 : 0, x => Core.bloom = x > 0.5f, 0, 1, 0, 1, When.New, "The space jellyfish.", 0).kind = Kind.Switch;
            R(Section.Space,   "space.near",     "Seen from this distance on, km", () => Core.bloomNear, x => Core.bloomNear = x, 0, 12, 0, 50, When.Live, "0: also from beside the craft. Below 4: slower.", 1);
            R(Section.Space,   "space.day",      "Brightness by day",           () => Core.bloomDay,   x => Core.bloomDay = x,   0, 10, 0, 100, When.Live, "", 1);
            R(Section.Space,   "space.night",    "Brightness by night",         () => Core.bloomNight, x => Core.bloomNight = x, 0, 200, 0, 1000, When.Live, "Seen from the dark side.", 0);
            R(Section.Space,   "space.ice",      "How much freezes",            () => Core.bloomIce,   x => Core.bloomIce = x,   0, 3000, 0, 20000, When.New, "", 0);
            R(Section.Space,   "space.wide",     "Width",                       () => Core.bloomWide,  x => Core.bloomWide = x,  1, 6, 0.5f, 12, When.New, "", 1);
            R(Section.Space,   "space.lasts",    "Lasts, seconds",              () => Trail.bellLife,  x => Trail.bellLife = x,  5, 60, 2, 200, When.Live, "", 0, true);
            R(Section.Space,   "space.from",     "Starts at pressure (atm)",    () => Core.bloomFrom,  x => Core.bloomFrom = x,  0.0001f, 0.02f, 0.00002f, 0.1f, When.New, "Higher: lower down.", 5);
            R(Section.Space,   "space.full",     "Is full at pressure (atm)",   () => Core.bloomFull,  x => Core.bloomFull = x,  0.00001f, 0.002f, 0.00001f, 0.05f, When.New, "Always below the value before.", 5);
            R(Section.Entry, "entry.halo",     "Pink halo in thin air",       () => Rules.halo,      x => Rules.halo = x,      0, 2, 0, 5, When.Live, "Seen above the thicker air, before the flames.");
            R(Section.Entry, "entry.shimmer",  "Shimmer",                     () => Rules.haze,      x => Rules.haze = x,      0, 2, 0, 4, When.Live, "Hot air that bends the picture.");
            R(Section.Entry, "entry.pulse",    "Pulsing of a tumbling craft", () => Rules.flicker,   x => Rules.flicker = x,   0, 2, 0, 3, When.Live, "Flares when it turns its flat side to the wind.");
            R(Section.Entry, "entry.puffs",    "Bursts when parts break off", () => Rules.puffs,     x => Rules.puffs = x,     0, 2, 0, 4, When.New,  "White puffs.");
            R(Section.Entry, "entry.ribbons",  "Two ribbons behind a blunt craft", () => Rules.twin, x => Rules.twin = x,      0, 1, 0, 2, When.New,  "0: one ribbon.");
            R(Section.Entry, "entry.streams",  "Streams from parts, at most", () => Rules.streams,   x => Rules.streams = Mathf.RoundToInt(x), 0, 8, 0, 8, When.New, "Separate trails from parts that stick out.", 0, true);
            R(Section.Entry, "entry.steel",    "Cloud from steel and tiles",  () => Rules.bare,      x => Rules.bare = x,      0, 1, 0, 1, When.New,  "From what does not burn.");
            R(Section.Entry, "entry.wingCloud","Cloud from wings",            () => Rules.wingCloud, x => Rules.wingCloud = x, 0, 1, 0, 1, When.New,  "While they lift.");
            R(Section.Entry, "entry.heatStart","Colour starts at heat",       () => Rules.startsAt,  x => Rules.startsAt = x,  0.1f, 1, 0, 1, When.New, "Share of the heat a part can take.");
            R(Section.Entry, "entry.heatFull", "Colour is full at heat",     () => Rules.fullAt,    x => Rules.fullAt = x,    0.1f, 1, 0.01f, 1.5f, When.New, "Always above the value before.");
            R(Section.Entry, "screw.start",    "Corkscrew starts at spin",    () => Rules.spin0,     x => Rules.spin0 = x,     0, 6, 0, 20, When.New, "Radians a second; 6.3 is one turn a second.");
            R(Section.Entry, "screw.full",     "Corkscrew is full at spin",   () => Rules.spin1,     x => Rules.spin1 = x,     0, 6, 0.01f, 30, When.New, "Always above the value before.");
            R(Section.Entry, "screw.turn",     "Corkscrew, metres for a turn",() => Rules.pitch,     x => Rules.pitch = x,     60, 2000, 20, 5000, When.New, "At one radian a second. Faster spin: tighter.", 0);
            R(Section.Entry, "screw.wings",    "Corkscrew of wingtips",       () => Rules.wings,     x => Rules.wings = x,     0, 2, 0, 4, When.New, "Needs the switch Corkscrews, page Look.");
            R(Section.Entry, "screw.debris",   "Corkscrew of loose parts",    () => Rules.debris,    x => Rules.debris = x,    0, 2, 0, 4, When.New, "Needs the switch Corkscrews, page Look.");
            R(Section.Entry, "screw.engines",  "Corkscrew of engine smoke",   () => Rules.exhaust,   x => Rules.exhaust = x,   0, 2, 0, 4, When.New, "Behind a spinning rocket. Needs the switch Corkscrews.");
            Colour("light.shadowColour", Section.Light, null, "Colour of the shadow", () => Core.Dim, c => Core.dim = c, 1, 1, When.Live, "", () => Core.dim, 3);
            Colour("light.fireEdge", Section.Light, null, "Fire, edge", () => Core.FireEdge, c => Core.fireEdge = c, 1, 2, When.Live, "", () => Core.fireEdge, 3);
            Colour("light.fireMiddle", Section.Light, null, "Fire, middle", () => Core.FireMid, c => Core.fireMid = c, 1, 2, When.Live, "", () => Core.fireMid, 3);
            Colour("light.fireCore", Section.Light, null, "Fire, core", () => Core.FireCore, c => Core.fireCore = c, 1, 2, When.Live, "", () => Core.fireCore, 3);
            string[] title = { "Solid fuel", "Kerosene", "Methane", "Hydrogen", "Hypergolic", "Jet" };
            for (int i = 0; i < 6; i++)
            {
                var f = Fuel.Named(Fuel.Names[i]); string n = "fuel." + f.name + ".", h = title[i]; f.Mark(); bool none = f.soot <= 0;
                Colour(n + "colour", Section.Fuels, h, "Colour of the smoke", () => f.ash, c => { f.ash = c; f.dyed = Named(n + "colour.red").changed && Counts; }, 1, 1, When.New, "");
                Own(n + "smoke", Section.Fuels, h, "Smoke", () => none ? 0 : 1, x => f.soot = none ? f.soot0 + x : f.soot0 * x, 0, none ? 5 : 4, 0, none ? 50 : 20, When.New, none ? "It makes none of its own." : "How much. 1 is standard.");
                Own(n + "steam", Section.Fuels, h, "Steam and contrail", () => 1, x => f.water = f.water0 * x, 0, 4, 0, 20, When.New, "How much. 1 is standard.");
                Own(n + "lasts", Section.Fuels, h, "Smoke lasts, seconds", () => f.sootLife, x => f.sootLife = x, 2, 120, 1, 600, When.New, "Changes how fast it clears, not how thick it starts.", 0, true);
                Own(n + "glow", Section.Fuels, h, "Glow in the smoke", () => f.glow, x => f.glow = x, 0, 3, 0, 6, When.New, "The hot stretch behind the nozzle.");
                Colour(n + "light", Section.Fuels, h, "Light of the flame", () => f.flame, c => f.flame = c, 3, 8, When.Live, "");
            }
        }
        static Knob Named(string n) => byName[n];
        // called for every material of the rules file, again after each reading
        internal static void Material(Stuff s)
        {
            string id = new string(s.name.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray()); if (id == "" || !seen.Add(id)) return; string n = "material." + id + ".", h = char.ToUpperInvariant(s.name[0]) + s.name.Substring(1);
            Colour(n + "colour", Section.Materials, h, "Colour", () => s.colour, c => s.colour = c, 1, 1, When.New, ""); Own(n + "strength", Section.Materials, h, "Strength of the colour", () => s.strength, x => s.strength = x, 0, 1, 0, 1, When.New, "How much it colours the smoke."); Own(n + "cloud", Section.Materials, h, "Cloud", () => s.cloud, x => s.cloud = x, 0, 1, 0, 1, When.New, "How much cloud it leaves.");
        }
        // the planets are known only once the game has built them, later than the menu. Called when a flight starts and by the menu
        static bool soils; internal static void Soils()
        {
            if (soils || FlightGlobals.fetch == null || FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return; soils = true; int from = All.Count;
            foreach (var b in FlightGlobals.Bodies) { if (b == null || !b.hasSolidSurface) continue; string id = new string(b.bodyName.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray()), n = "soil." + id + "."; if (id == "" || byName.ContainsKey(n + "loose")) continue; var m = Ground.Own(b.bodyName); Colour(n + "colour", Section.Soil, b.bodyName, "Colour of the dust", () => m.listed, c => { m.colour = c; m.dyed = Named(n + "colour.red").changed && Counts; }, 1, 1, When.New, "", () => m.colour); Own(n + "loose", Section.Soil, b.bodyName, "How loose the ground is", () => 1, x => m.loose = x, 0, 3, 0, 10, When.New, "How much dust there is to raise."); }
            for (int i = from; i < All.Count; i++) Adopt(All[i]); Rules.Apply();
        }
        // a value that the file had before its setting was known
        static void Adopt(Knob k) { float f; int i = strange.FindIndex(x => x.Key == k.name); if (i >= 0 && Number(strange[i].Value, out f)) { strange.RemoveAt(i); k.Set(f); } }
        static readonly HashSet<string> seen = new HashSet<string>();
        // around the reading of the rules file: first the values of the code, afterwards what is in the fields now is the standard
        internal static void Code() { foreach (var k in All) { if (k.field) k.put(k.code); if (k.part == Section.Materials) k.gone = true; } seen.Clear(); }
        internal static void FromFile() { foreach (var k in All) if (k.get != null && !k.gone) { k.Standard(k.get()); Adopt(k); } }
        internal static void Push() { foreach (var k in All) if (k.put != null && !k.gone) k.put(k.v); }

        // ----- switches of the page itself -----
        public static bool show;          // the tab "Advanced" is there. Only the menu: changed values count either way
        public static bool use = true;    // off: everything standard, your values are kept
        public static bool peek;         // "Hold to compare": standard for as long as the button is held. Never saved
        internal static bool many;       // several settings change at once: the rules are applied once, at the end
        internal static bool Counts => use && !peek;
        public static void Peek(bool x) { if (peek == x) return; peek = x; Use(use); }
        public static int Changed { get { int n = 0; foreach (var k in All) if (k.changed && k.First) n++; return n; } }
        public static void Use(bool x) { use = x; foreach (var k in All) k.Refresh(); Rules.Apply(); }

        // ----- file: only what differs from the standard. Billow.cfg would lose it, because older versions rewrite that file with the names they know -----
        const int Format = 1; static bool read; static readonly List<KeyValuePair<string, string>> strange = new List<KeyValuePair<string, string>>();   // names this version does not know, kept for the newer one that wrote them
        static string Place => KSPUtil.ApplicationRootPath + "GameData/Billow/PluginData/Advanced.cfg";
        public static bool Number(string s, out float x) { x = 0; return s != null && float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && !float.IsNaN(x) && !float.IsInfinity(x); }
        public static void Load()
        {
            if (read) return; read = true; Rules.Load();   // the standards must be known first
            try
            {
                if (!File.Exists(Place)) return; var n = ConfigNode.Load(Place)?.GetNode("ADVANCED");
                if (n == null) { if (new FileInfo(Place).Length > 0) { File.Copy(Place, Place + ".unreadable", true); Debug.LogWarning("[Billow] Advanced.cfg could not be read, standard settings used; a copy is in Advanced.cfg.unreadable"); } return; }
                foreach (ConfigNode.Value x in n.values)
                {
                    Knob k; float f; if (x.name == "format") continue; if (x.name == "show") { bool.TryParse(x.value, out show); continue; } if (x.name == "use") { bool b; use = !bool.TryParse(x.value, out b) || b; continue; }
                    if (!byName.TryGetValue(x.name, out k)) strange.Add(new KeyValuePair<string, string>(x.name, x.value)); else if (Number(x.value, out f)) k.Set(f); else Debug.LogWarning("[Billow] Advanced.cfg: " + x.name + " is not a number, standard used");
                }
            }
            catch (Exception e) { Debug.LogWarning("[Billow] Advanced.cfg not read: " + e.Message); }
            Use(use);
        }
        public static void Save()
        {
            if (!File.Exists(Place) && !show && use && Changed == 0) return;   // nobody touched it: no file
            var s = new StringBuilder("// Billow: advanced settings, written by the menu in the game (Look, Advanced settings). Only what differs from the standard is listed.\nADVANCED\n{\n\tformat = " + Format + "\n\tshow = " + show + "\n\tuse = " + use + "\n");
            Lines(s, true); foreach (var x in strange) s.Append("\t" + x.Key + " = " + x.Value + "\n"); s.Append("}\n");
            string t = Place + ".new"; File.WriteAllText(t, s.ToString()); if (File.Exists(Place)) File.Delete(Place); File.Move(t, Place);
        }
        static void Lines(StringBuilder s, bool all) { foreach (var k in All) if (k.changed && (all || k != key)) s.Append("\t" + k.name + " = " + k.Text + "\n"); }

        // ----- the changed settings as text, for presets and for sharing. The key stays out: it belongs to the player, not to a look -----
        public static string Give() { var s = new StringBuilder("// Billow: advanced settings. To use them: copy this text, then in the game Look, Advanced settings, Presets, Paste.\nADVANCED\n{\n\tformat = " + Format + "\n"); Lines(s, false); return s.Append("}\n").ToString(); }
        // takes such a text: everything it does not name goes to standard. Only known names and numbers count, each number is kept inside its hard limits. False: nothing in it, nothing was changed
        public static bool Take(string text, out string said)
        {
            var got = new List<KeyValuePair<Knob, float>>(); int odd = 0, bad = 0; bool ours = false; if (text == null) text = ""; if (text.Length > 200000) text = text.Substring(0, 200000);
            foreach (string line in text.Split('\n', '\r'))
            {
                int c = line.IndexOf("//", StringComparison.Ordinal), e; string s = c >= 0 ? line.Substring(0, c) : line; if ((e = s.IndexOf('=')) < 1) continue; string name = s.Substring(0, e).Trim(); name = name.Substring(name.LastIndexOfAny(new[] { ' ', '\t' }) + 1);   /* a list mark or words of a chat may stand before it */ if (name == "format") ours = true;
                if (name == key.name || name.IndexOf('.') < 1 || !name.All(x => char.IsLetterOrDigit(x) || x == '.' || x == '_' || x == '-')) continue; Knob k; float f; if (!byName.TryGetValue(name, out k) || k.gone) odd++; else if (!Number(s.Substring(e + 1), out f)) bad++; else got.Add(new KeyValuePair<Knob, float>(k, f));
            }
            string rest = (odd > 0 ? ", " + odd + " unknown" : "") + (bad > 0 ? ", " + bad + " not a number" : ""); if (got.Count == 0 && (!ours || odd + bad > 0)) { said = "No settings found" + rest + ". Nothing changed."; return false; }
            many = true; try { foreach (var k in All) if (k != key) k.Back(); foreach (var g in got) g.Key.Set(g.Value); } finally { many = false; } Use(true); said = got.Count == 0 ? "Everything standard." : got.Count + (got.Count == 1 ? " value read" : " values read") + rest + "."; return true;
        }
        static string Shelf => KSPUtil.ApplicationRootPath + "GameData/Billow/PluginData/Presets/"; const string Tail = ".cfg";
        // a name that Windows takes as a file, whatever was typed
        public static string Name(string s) { s = new string((s ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_').ToArray()).Trim(); if (s.Length > 32) s = s.Substring(0, 32).Trim(); string u = s.ToUpperInvariant(); return u == "CON" || u == "PRN" || u == "AUX" || u == "NUL" || u.Length == 4 && (u.StartsWith("COM") || u.StartsWith("LPT")) ? s + "_" : s; }
        public static List<string> Presets() { try { if (Directory.Exists(Shelf)) return Directory.GetFiles(Shelf, "*" + Tail).Select(Path.GetFileNameWithoutExtension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Take(200).ToList(); } catch (Exception e) { Debug.LogWarning("[Billow] presets not listed: " + e.Message); } return new List<string>(); }
        public static string Keep(string name) { try { Directory.CreateDirectory(Shelf); File.WriteAllText(Shelf + name + Tail, Give()); return "Saved as " + name + "."; } catch (Exception e) { Debug.LogWarning("[Billow] preset not saved: " + e.Message); return "Could not be saved: " + e.Message; } }
        public static string Fetch(string name) { try { string said; Take(File.ReadAllText(Shelf + name + Tail), out said); return name + ": " + said; } catch (Exception e) { Debug.LogWarning("[Billow] preset not read: " + e.Message); return "Could not be read: " + e.Message; } }
        public static string Drop(string name) { try { File.Delete(Shelf + name + Tail); return name + " deleted."; } catch (Exception e) { return "Could not be deleted: " + e.Message; } }
        // for the report: otherwise testers would report looks that come from their own sliders
        public static string Told() { int n = Changed; if (n == 0) return "Advanced settings: all standard\n"; var s = new StringBuilder("Advanced settings: " + n + " changed" + (use ? "" : ", but switched off (\"Use standard\")") + "\n"); foreach (var k in All) if (k.changed) s.Append("  " + k.name + " = " + k.Text + " (standard " + k.std.ToString("0.#####", CultureInfo.InvariantCulture) + ")\n"); return s.ToString(); }
    }
}
