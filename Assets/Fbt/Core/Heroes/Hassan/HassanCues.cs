namespace Fbt.Core
{
    public enum HassanForm : byte
    {
        Cloaked = 0,
        Uncloaked = 1,
        Shaytan = 2,
    }

    /// <summary>
    /// Shared <see cref="SimEventKind.AbilityCue"/> secondary IDs emitted by Hassan of the Cursed Arm abilities
    /// for <c>HassanLoadoutView</c> on the unified <see cref="SimEvent"/> pipeline.
    /// </summary>
    public static class HassanCues
    {
        public const int EnterStealth = 1;
        public const int BreakStealth = 2;
        public const int ShadowThrowFlash = 3;
        public const int DirkThrow = 4;
        public const int TransplantUnseal = 6;
        public const int DirkHit = 7;
        public const int DirkBackstabHit = 8;
        public const int LeapStart = 9;
        public const int WallPerch = 10;
        public const int ReboundLeap = 11;
        public const int TransplantClawCarve = 12;
        public const int TransplantShotgunThrow = 13;
        public const int TransplantFinisherSlash = 14;
        public const int ReclaimCloak = 15;
        public const int ShaytanClawHit = 18;
        public const int DecoyPoisonBurst = 19;
        public const int SandCloudCast = 20;
        public const int ZabaniyaLash = 25;
        public const int ZabaniyaLinkMolded = 26;
        public const int ZabaniyaLinkBroken = 27;
        public const int ZabaniyaCrush = 28;
        public const int ZabaniyaExecute = 29;
        public const int DelusionStalkStart = 30;
        public const int DelusionPossessStart = 31;
        public const int DelusionFinaleStart = 32;
        public const int DelusionHeartPierce = 33;
        public const int DropCloak = 34;
        public const int HideInCloak = 35;
        public const int DirkFanThrow = 36;
        public const int TrapPlaced = 37;
        public const int TrapTriggered = 38;
        public const int TrapDestroyed = 39;
        public const int ZabaniyaCastStart = 40;
        public const int ZabaniyaArmMiss = 41;
        public const int ZabaniyaHeartReady = 42;
        public const int ReboundSlashHit = 43;
        public const int FormDropCloak = 44;
        public const int TransplantStitchEnd = 45;
        public const int ZabaniyaCrushStart = 46;
    }
}
