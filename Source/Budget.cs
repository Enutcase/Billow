using UnityEngine;
namespace Billow
{
    // Every limit on how much Billow may do in a frame, in one place: the standard look, Performance mode ("lean"), and "keep all smoke" for strong graphics cards (user, 2026-12-25: smoke is only taken away to save time, so who has time to spare may keep it). A new effect takes its limit from here, with a value for each.
    // Costs are measured with billow/tests/speed (see "Billow - Plan - Speed and Performance Mode" in the vault).
    static class Budget
    {
        static bool Keep => Options.keep && !Options.lean;   // Performance mode wins over the page Advanced, "Limits and speed"; that page only feeds the numbers here
        // Performance mode, apart from what the player wants to keep (page Advanced, Performance): each limit below asks for its own switch
        static bool Cut(Knob kept) => Options.lean && kept.v < 0.5f;
        internal static bool KeepsQuality => !Cut(Tune.keepPicture) || !Cut(Tune.keepSteps);   // the slider Picture quality still does something
        internal static bool Cuts(Knob k) => Options.lean && (k == Tune.picture ? Cut(Tune.keepPicture) : k == Tune.stride ? Cut(Tune.keepSteps) : k == Tune.rays ? Cut(Tune.keepFar) : k == Tune.pieces ? Cut(Tune.keepPieces) : k == Tune.extras ? Cut(Tune.keepTrails) : k == Tune.pressBusy || k == Tune.pressCalm ? Cut(Tune.keepFlow) : false);
        internal static bool SmallPicture => Cut(Tune.keepPicture);
        internal const int MostPieces = 8192;                          // size of the buffers, a multiple of 32; the same number stands in SunMap
        internal static int Pieces => Cut(Tune.keepPieces) ? 800 : Keep ? MostPieces : Mathf.RoundToInt(Tune.pieces.v);         // pieces of trail given to the graphics card
        internal static int Room => Mathf.Max(Pieces, 2048);           // where drawing stops at the latest, in-between pieces included
        internal static int Trails(int usual) => Cut(Tune.keepTrails) ? usual / 2 : Mathf.RoundToInt((Keep ? usual * 4 : usual) * Tune.extras.v);   // effects ask "are there more trails than this?" before they add one of their own
        internal static int Press(bool busy) => busy ? Cut(Tune.keepFlow) ? 8 : Mathf.RoundToInt(Tune.pressBusy.v) : Cut(Tune.keepFlow) ? 6 : Mathf.RoundToInt(Tune.pressCalm.v);   // rounds of the pressure step while engines or blasts stir the cloud, and once it is calm
        internal static int Leaks => Mathf.Min(Keep ? 40 : 10, Mathf.RoundToInt(Tune.burnMost.v));                   // pieces of wreckage that burn at once
        internal static int Tile(int squares) => Room > 2048 ? Mathf.Clamp(40000000 / Mathf.Max(squares, 1), 1002, 4002) : 1002;   // room for the pieces that one square of 16 x 16 dots can hold, and one more. Never over 160 MB in all, however sharp the picture
        // the picture of the smoke
        internal static float Share(float usual, int high) => Auto.Share * Share0(usual, high); static float Share0(float usual, int high) => Cut(Tune.keepPicture) ? Mathf.Min(0.34f, 360f / Mathf.Max(high, 1)) : Mathf.Min(usual * Tune.picture.v, 1);   // of the screen; in Performance mode never more than 360 rows, so a larger screen costs no more smoke
        internal static float Step(float usual) => Mathf.Min(Auto.Step * Step0(usual), Mathf.Max(2.4f, Step0(usual))); static float Step0(float usual) => Cut(Tune.keepSteps) ? 1.9f : Mathf.Max(usual * Tune.stride.v, 0.5f);   // shorter ones could keep the graphics card busy so long that Windows restarts it
        internal static Vector4 Shader(int room) => new Vector4(Cut(Tune.keepShade) ? 1 : 0, Cut(Tune.keepFar) ? 2 : Tune.rays.v, room, 0);   // simpler shadows; rays for each point of a far cloud; room in a square
    }
}
