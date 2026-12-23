namespace Fbt.View
{
    /// <summary>
    /// Lossless 48 kHz mono Tsukihime Remake / MBTL (<c>TohnoEX</c>) voice line constants
    /// shared across <see cref="Fbt.Core.TohnoEvolution.Satsujinki"/> presentation views
    /// for both Tohno and Nanaya stances.
    /// </summary>
    internal static class TohnoShikiAudio
    {
        // Satsujinki Tohno stance (Q / W / E / R / G)
        public const string SajuTohnoQ1 = "TohnoShiki/TohnoEX4-2-4";        // "Nigasu ka!"
        public const string SajuTohnoQ2 = "TohnoShiki/TohnoEX4-2-3";        // "Ha!"
        public const string SajuTohnoQ3 = "TohnoShiki/TohnoEX1";            // "Kocchi ka!"
        public const string SajuTohnoW1 = "TohnoShiki/TohnoEX4-2-1";        // "Ichi!"
        public const string SajuTohnoW2 = "TohnoShiki/TohnoEX4-2-2";        // "Ni!"
        public const string SajuTohnoELaunch = "TohnoShiki/TohnoEX2-3";     // "Omae wa!"
        public const string SajuTohnoESlam = "TohnoShiki/TohnoEX2-4";       // "Ochiro!"
        public const string SajuTohnoKill1 = "TohnoShiki/TohnoEX5kill_1";   // "Kore ga..."
        public const string SajuTohnoKill2 = "TohnoShiki/TohnoEX5kill_2";   // "mono wo korosu to iu koto da!"

        // Satsujinki Nanaya stance (Q / W / E / R / Q2 / E2)
        public const string SajuNanayaQ1 = "TohnoShiki/TohnoEX4-3-2";
        public const string SajuNanayaQ2 = "TohnoShiki/TohnoEX4-1-1";
        public const string SajuNanayaQ3 = "TohnoShiki/TohnoEX4-3-1";
        public const string SajuNanayaWBack1 = "TohnoShiki/TohnoEX6-2";
        public const string SajuNanayaWBack2 = "TohnoShiki/TohnoEX3-2";
        public const string SajuNanayaWPass = "TohnoShiki/TohnoEX3-1";
        public const string SajuNanayaE1 = "TohnoShiki/TohnoEX2-1";
        public const string SajuNanayaE2 = "TohnoShiki/TohnoEX2-2";
        public const string SajuNanayaRHold = "TohnoShiki/TohnoEX6-1";
        public const string SajuNanayaRFinish = "TohnoShiki/TohnoEX6-3";
    }
}
