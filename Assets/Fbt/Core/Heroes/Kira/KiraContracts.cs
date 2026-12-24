using System.Numerics;

namespace Fbt.Core
{
    public enum KiraStandAction : byte
    {
        Idle = 0,
        Summon = 1,
        Returning = 2,
        TouchStrike = 3,
        BubbleRelease = 4,
        StandRushBarrage = 5,
        StandRushFinisher = 6,
        SuperUppercut = 7,
        SuperDetonating = 8,
        ThumbClick = 9,
        RushDash = 10,
    }

    public enum KiraMineKind : byte
    {
        None = 0,
        Coin = 1,
        AirBubble = 2,
        Prop = 3,
        SeveredHand = 4,
    }

    public enum KiraBtdStage : byte
    {
        None = 0,
        Implanted = 1,
        FateLoop = 2,
        Cinematic = 3,
    }

    public struct KiraMine
    {
        public int Id;
        public KiraMineKind Kind;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Remaining;
        public float ArmRemaining;
        public float GroundAge;
        public int PropId;
        public bool AlertTriggered;
        public bool IsLaunchedProjectile;
        public bool IsVacuumShot;
    }

    /// <summary>Read-only snapshot of an airborne tossed 100-yen coin exposed by <see cref="KiraW"/> for parabolic 3D View rendering.</summary>
    public struct KiraCoinFlightView
    {
        public Vector2 StartPosition;
        public Vector2 Position;
        public Vector2 Direction;
        public float TotalDistance;
        public float RemainingDistance;
        public bool Ricocheted;
    }

    /// <summary>Read-only snapshot of a drifting Stray Cat air bubble exposed by <see cref="KiraE"/> prior to settling as a hovering mine.</summary>
    public struct KiraDriftingBubbleView
    {
        public Vector2 StartPosition;
        public Vector2 Position;
        public Vector2 Direction;
        public float TotalDistance;
        public float RemainingDistance;
    }

    /// <summary>Shared <see cref="SimEventKind.AbilityCue"/> codes emitted by Yoshikage Kira's abilities for View/SFX.</summary>
    public static class KiraCue
    {
        public const int StandSummon = 1;
        public const int StandDismiss = 2;
        public const int StandRecallAfterStun = 3;
        public const int StandTeleportSync = 4;
        public const int StandBasicHit = 5;

        public const int ThumbClick = 10;
        public const int VectorExplosion = 11;
        public const int PinballChainExplosion = 12;
        public const int BlastJump = 13;
        public const int ContactCascadeExplosion = 14;
        public const int PropDetonated = 15;
        public const int MineShotDown = 16;
        public const int AllyBombDetonate = 17;
        public const int VaporizeExecute = 18;
        public const int WallBlast = 19;

        public const int TouchPlant = 20;
        public const int PropArmed = 21;
        public const int BubbleKicked = 22;
        public const int TouchLungeStart = 23;
        public const int TouchWhiff = 24;
        public const int AllyBombPlant = 25;

        public const int CoinToss = 30;
        public const int CoinRicochet = 31;
        public const int CoinLand = 32;
        public const int CoinAlert = 33;

        public const int BubbleSpawn = 40;
        public const int BubbleHover = 41;
        public const int BubbleVacuumLaunch = 42;
        public const int AirShieldCast = 43;
        public const int AirShieldBurst = 44;

        public const int ShaDeploy = 50;
        public const int ShaTelegraph = 51;
        public const int ShaExplode = 52;
        public const int ShaRecall = 53;
        public const int ShaPounce = 54;
        public const int ShaImpact = 55;
        public const int ShaFlipped = 56;
        public const int ShaPunted = 57;
        public const int ShaDestroyed = 58;
        public const int SeveredHandEscape = 59;

        public const int BarrageStart = 60;
        public const int BarrageTick = 61;
        public const int BarrageFinisher = 62;
        public const int BarrageDashStart = 63;
        public const int BarrageGrabHit = 64;
        public const int BarrageClash = 65;
        public const int BarrageFinisherWindup = 66;

        public const int SuperGrabHit = 70;
        public const int SuperJuggleBlast = 71;
        public const int SuperVectorFinisher = 72;
        public const int SuperDashStart = 73;
        public const int SuperThumbClick = 74;

        public const int BtdImplant = 80;
        public const int BtdTriggerEye = 81;
        public const int BtdWorldRewound = 82;
        public const int BtdFinalExplosion = 84;
        public const int BtdLoopBroken = 85;
        public const int BtdCancel = 86;
        public const int BtdCinematicStart = 87;
        public const int BtdRewindTrailBase = 1000;

        public static int PackRewindTrail(int rewoundUnitId) => BtdRewindTrailBase + rewoundUnitId;

        public static bool TryUnpackRewindTrail(int secondaryId, out int rewoundUnitId)
        {
            if (secondaryId >= BtdRewindTrailBase && secondaryId < BtdRewindTrailBase + 512)
            {
                rewoundUnitId = secondaryId - BtdRewindTrailBase;
                return true;
            }
            rewoundUnitId = -1;
            return false;
        }
    }
}
