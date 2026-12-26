namespace Fbt.Core
{
    /// <summary>
    /// Shared <see cref="SimEventKind.AbilityCue"/> secondary ids emitted by Ryougi Shiki abilities
    /// so <c>RyougiShikiLoadoutView</c> drives procedural knife/slash VFX on the single <see cref="SimEvent"/> pipeline.
    /// </summary>
    public static class RyougiShikiCues
    {
        // D — Ground knife lifecycle & targeted vault-over
        public const int KnifeSpawn = 1;
        public const int KnifePickup = 2;
        public const int DVault = 3;
        public const int DKnifeDrop = 4;
        public const int DLand = 5;

        // Q — Ricochet knife
        public const int QThrow = 10;
        public const int QRicochetWall = 11;
        public const int QRicochetKnife = 12;
        public const int QHit = 13;

        // W — Knife-reset dash
        public const int WDash = 20;
        public const int WRefresh = 21;

        // E — Backhop knife throw
        public const int EThrow = 30;
        public const int EHit = 31;
        public const int EBackhop = 32;

        // T — Overhead falling knife
        public const int TToss = 40;
        public const int TLand = 41;

        // R — 3 thrusts + launch & air vault + knife throw
        public const int RThrust1 = 50;
        public const int RThrust2 = 51;
        public const int RThrust3 = 52;
        public const int RLaunch = 53;
        public const int RVault = 54;
        public const int RKnifeThrow = 55;
        public const int RKnifeHit = 56;

        // F — Boomerang curved knife throw
        public const int FThrow = 60;
        public const int FTurn = 61;
        public const int FHitOut = 62;
        public const int FHitReturn = 63;
        public const int FArrive = 64;

        // G — Boundary of Emptiness (Void Shiki sky strike realm)
        public const int GBoundaryCast = 70;
        public const int GBoundaryEnter = 71;
        public const int GBoundaryStrike = 72;
        public const int GBoundaryReturn = 73;
    }
}
