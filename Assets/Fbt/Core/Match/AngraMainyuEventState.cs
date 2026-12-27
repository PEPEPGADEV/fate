using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Cue secondary IDs emitted on <see cref="SimEventKind.AngraCue"/>.</summary>
    public static class AngraCueKind
    {
        public const int StageUp = 1;
        public const int Stage3Awaken = 2;
        public const int Stage5RitualReady = 3;
        public const int EventIntro = 4;
        public const int Phase2Awaken = 5;
        public const int GiantSummon = 6;
        public const int GiantSlam = 7;
        public const int MudErupt = 8;
        public const int OrbVolley = 9;
        public const int OrbHit = 10;
        public const int ShockwaveCharge = 11;
        public const int ShockwaveBlast = 12;
        public const int BossDefeated = 13;
        public const int SakuraPullStart = 14;
        public const int SakuraAbsorbed = 15;
        public const int GrailVictory = 16;
        public const int Phase3Awaken = 17;
    }

    public struct AngraGiantStrike
    {
        public bool Active;
        public bool SlamDone;
        public Vector2 Center;
        public Vector2 Facing;
        public float Elapsed;
        public float Radius;
    }

    public struct AngraMudPool
    {
        public bool Active;
        public Vector2 Center;
        public float Elapsed;
        public float Duration;
        public float Radius;
    }

    public struct AngraCurseOrb
    {
        public bool Active;
        public Vector2 Position;
        public Vector2 Direction;
        public float Traveled;
        public float Speed;
        public float Radius;
        public ulong HitMask;
    }

    /// <summary>
    /// Gradual heal-over-time granted to Dark Sakura's owner hero after she devours a fallen hero's corpse (R):
    /// restores 50% of the hero's maximum health smoothly over <see cref="TotalDuration"/> seconds.
    /// Registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class DarkSakuraDevourHealModifier : Modifier
    {
        public float HealPerSecond { get; internal set; }
        public float TotalDuration { get; internal set; } = 5f;

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public static DarkSakuraDevourHealModifier Of(Unit u) => u?.FindModifier<DarkSakuraDevourHealModifier>();

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            if (Caster != null && Caster.Kind == UnitKind.Master
                && DarkSakuraDevourCorpse.Of(Caster) is DarkSakuraDevourCorpse ab)
            {
                int idx = Caster.abilities.IndexOf(ab);
                if (idx >= 0)
                {
                    kind = ModifierSourceKind.MasterAbility;
                    index = (short)idx;
                    return true;
                }
            }
            kind = ModifierSourceKind.None;
            index = -1;
            return false;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            float rem = MathF.Max(0f, Remaining);
            bool finishing = rem - dt <= 1e-4f;
            float step = finishing ? rem : dt;
            if (sim.IsAuthority && step > 0f && HealPerSecond > 0f)
                sim.Heal(unit, HealPerSecond * step);
            Remaining = rem - dt;
            return finishing;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(HealPerSecond);
            w.Write(TotalDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float hps = r.ReadSingle();
            float dur = r.ReadSingle();
            if (!float.IsFinite(hps) || hps < 0f || hps > 50000f
                || !float.IsFinite(dur) || dur <= 0f || dur > 60f)
                throw new InvalidDataException("Bad DarkSakuraDevourHealModifier.");
            HealPerSecond = hps;
            TotalDuration = dur;
        }
    }

    /// <summary>
    /// Marks the summoned Greater Grail / Angra Mainyu boss (<see cref="Loadouts.AngraGrail"/>) during the
    /// Stage 5 Dark Sakura special event: anchored, untargetable by displacement/CC, always visible through fog,
    /// attackable by both teams, and carries live presentation progress for View.
    /// Registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class AngraGrailBossModifier : Modifier
    {
        public bool Phase2 { get; internal set; }
        public bool Phase3 { get; internal set; }
        public float IntroProgress { get; internal set; }
        public float ShockwaveProgress { get; internal set; }
        public byte AbsorbedSakuraCount { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool Anchors => true;
        public override bool BlocksActions => true;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool GrantsProtection => IntroProgress < 0.98f;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => true;

        public static AngraGrailBossModifier Of(Unit u) => u?.FindModifier<AngraGrailBossModifier>();

        internal override void Write(BinaryWriter w)
        {
            byte phaseFlags = 0;
            if (Phase2) phaseFlags |= 1 << 0;
            if (Phase3) phaseFlags |= 1 << 1;
            w.Write(phaseFlags);
            w.Write(IntroProgress);
            w.Write(ShockwaveProgress);
            w.Write(AbsorbedSakuraCount);
        }

        internal override void Read(BinaryReader r)
        {
            byte phaseFlags = r.ReadByte();
            float intro = r.ReadSingle();
            float sw = r.ReadSingle();
            byte absorbed = r.ReadByte();
            if ((phaseFlags & ~0x03) != 0
                || !float.IsFinite(intro) || intro < 0f || intro > 1.1f
                || !float.IsFinite(sw) || sw < 0f || sw > 1.1f
                || absorbed > 32)
                throw new InvalidDataException("Bad AngraGrailBossModifier.");
            Phase2 = (phaseFlags & (1 << 0)) != 0;
            Phase3 = (phaseFlags & (1 << 1)) != 0;
            IntroProgress = intro;
            ShockwaveProgress = sw;
            AbsorbedSakuraCount = absorbed;
        }
    }

    /// <summary>
    /// Applied to heroes paired with Master Dark Sakura during the Angra Mainyu event:
    /// crimson shadow tendrils lift and drag the hero across Fuyuki straight into the Greater Grail,
    /// consuming them on arrival to permanently empower the boss for the round.
    /// Registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class AngraGrailAbsorbModifier : Modifier
    {
        public Vector2 StartPos { get; internal set; }
        public Vector2 TargetPos { get; internal set; }
        public float Elapsed { get; internal set; }
        public float PullDuration { get; internal set; } = 2.0f;

        public float Progress => PullDuration > 1e-4f ? Math.Clamp(Elapsed / PullDuration, 0f, 1f) : 1f;

        public override bool BlocksActions => true;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool Anchors => true;
        public override bool GrantsProtection => true;
        public override bool RevokesMasterAbilities => true;
        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;
        public override float VerticalOffset => MathF.Sin(Progress * MathF.PI) * 185f;

        public static AngraGrailAbsorbModifier Of(Unit u) => u?.FindModifier<AngraGrailAbsorbModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            var ev = sim.Rounds.AngraMainyu;
            if (!ev.Active || !ev.BossAlive)
            {
                if (sim.IsAuthority)
                    MasterCore.SnapUnit(sim, unit, sim.FindClearSpace(unit, unit.Position));
                return true;
            }

            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < sim.Units.Count ? sim.Units[ev.BossUnitId] : null;
            TargetPos = boss != null && boss.IsAlive ? boss.Position : ev.ArenaCenter;
            Elapsed += dt;
            float t = Progress;
            float eased = t * t * (0.35f + 0.65f * t);
            var nextPos = Vector2.Lerp(StartPos, TargetPos, eased);
            unit.Position = nextPos;
            var dir = TargetPos - nextPos;
            if (dir.LengthSquared() > 1e-4f)
                Simulation.Face(unit, Vector2.Normalize(dir), instant: true);

            Remaining = MathF.Max(0.05f, PullDuration - Elapsed);
            if (Elapsed >= PullDuration - Simulation.Epsilon)
            {
                if (sim.IsAuthority)
                    sim.CompleteAngraSakuraAbsorption(unit);
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(StartPos.X);
            w.Write(StartPos.Y);
            w.Write(TargetPos.X);
            w.Write(TargetPos.Y);
            w.Write(Elapsed);
            w.Write(PullDuration);
        }

        internal override void Read(BinaryReader r)
        {
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float tx = r.ReadSingle(), ty = r.ReadSingle();
            float el = r.ReadSingle(), dur = r.ReadSingle();
            if (!float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(tx) || !float.IsFinite(ty)
                || !float.IsFinite(el) || el < 0f || el > 30f
                || !float.IsFinite(dur) || dur <= 0f || dur > 30f)
                throw new InvalidDataException("Bad AngraGrailAbsorbModifier.");
            StartPos = new Vector2(sx, sy);
            TargetPos = new Vector2(tx, ty);
            Elapsed = el;
            PullDuration = dur;
        }
    }

    /// <summary>
    /// Move-speed slow debuff applied to heroes wading through Angra Mainyu's boiling Grail Mud pools.
    /// Registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class AngraMudSlowModifier : Modifier
    {
        public override float MoveSpeedPercent => -AngraMainyuEventState.MudSlowPercent;
        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }
    }

    /// <summary>
    /// Authoritative shared Dark Sakura 5-stage evolution tracker (persists across the match) and
    /// Stage 5 Special Event state («Призыв Ангра Майнью» — PvPvE Greater Grail eruption on Fuyuki).
    /// Serialized behind <see cref="RoundState"/> header bit 3 so it round-trips even in bare sandbox matches.
    /// </summary>
    public sealed class AngraMainyuEventState
    {
        /// <summary>Reference number of Dark Sakura Masters for <see cref="StageThresholds"/> (1 Sakura = 1× baseline).</summary>
        public const int ReferenceSakuraCount = 1;
        public const int InitialStage = 1;
        /// <summary>Baseline shared damage thresholds for 1-based stages 1..5 per Dark Sakura Master in the match (multiplied by Sakura count).</summary>
        public static readonly float[] StageThresholds = { 0f, 5_000f, 15_000f, 25_000f, 65_000f };
        public const int MaxStage = 5;
        public const int ShadowGiantUnlockStage = 2;
        public const int SakuraModelUnlockStage = 3;
        public const int GrailCorruptionUnlockStage = 3;
        public const int GrailCorruptionCooldownReductionStage = 4;
        public const int CrestWormUnlockStage = 4;
        /// <summary>Starting stage for Dark Sakura in Polygon / Sandbox mode (<see cref="RoundState.UniversalShop"/>).</summary>
        public const int SandboxInitialStage = 4;
        /// <summary>When false, Stage 5 does not auto-trigger the Angra Mainyu event in regular matches; launch manually via F10 in Polygon.</summary>
        public const bool AutoSpawnInMatchesEnabled = false;

        public const float AbsorbStartDelay = 0.45f;
        public const float AbsorbMinPullDuration = 1.55f;
        public const float AbsorbMaxPullDuration = 2.75f;
        public const float AbsorbPullSpeed = 1350f;
        public const float AbsorbHpBonusPct = 0.25f;
        public const float AbsorbDamageBonusPct = 0.25f;
        public const float AbsorbCooldownStep = 0.15f;
        public const float AbsorbMinCooldownScale = 0.55f;
        public const int AbsorbBonusOrbsPerStack = 2;
        public const int KillRewardGrailShards = 1;

        public const float IntroDuration = 8.0f;
        public const int Phase2RequiredDevouredBodies = 25;
        public const int Phase3RequiredDevouredBodies = 50;
        public const float Phase2TimeTrigger = 45.0f;
        public const float Phase3TimeTrigger = 75.0f;
        public const float Phase3HpFraction = 0.25f;
        public const float Phase2MoveSpeed = 195f;
        public const float Phase3MoveSpeed = 230f;
        public const float AbsorbMoveSpeedBonus = 20f;
        public const float Phase2MaxMoveSpeed = 275f;
        public const float Phase3MaxMoveSpeed = 305f;
        public const float Phase2StopDistance = 165f;
        public const float Phase2TurnRateRad = 2.6f;
        public const float GrailWinConfirmDuration = 3.0f;
        public const float BossBaseHp = 4000f;
        public const float BossHpPerHero = 2000f;
        public const float BossHullRadius = 185f;
        public const float BossMagicResistance = 0.15f;

        public const int GiantCombatLevel = 2;
        public const float GiantTelegraphDuration = 1.35f;
        public const float GiantLingerDuration = 0.80f;
        public const float GiantTotalDuration = GiantTelegraphDuration + GiantLingerDuration;
        public const float GiantRadius = 280f;
        public const float GiantDamage = 240f;
        public const float GiantStunDuration = 0.80f;
        public const float GiantKnockupHeight = 220f;
        public const float GiantKnockupDuration = 0.70f;
        public const float GiantCooldownP1 = 7.5f;
        public const float GiantCooldownP2 = 5.2f;
        public const float GiantCooldownP3 = 4.0f;

        public const float MudTelegraphDuration = 1.05f;
        public const float MudActiveDuration = 9.0f;
        public const float MudTotalDuration = MudTelegraphDuration + MudActiveDuration;
        public const float MudRadius = 260f;
        public const float MudDps = 65f;
        public const float MudSlowPercent = 30f;
        public const float MudCooldownP1 = 5.5f;
        public const float MudCooldownP2 = 3.8f;
        public const float MudCooldownP3 = 2.8f;

        public const int OrbCombatLevel = 1;
        public const float OrbSpeed = 520f;
        public const float OrbMaxDistance = 1650f;
        public const float OrbRadius = 72f;
        public const float OrbDamage = 180f;
        public const float OrbCooldownP1 = 6.5f;
        public const float OrbCooldownP2 = 4.6f;
        public const float OrbCooldownP3 = 3.6f;

        public const int ShockwaveCombatLevel = 2;
        public const float ShockwaveTelegraphDuration = 1.50f;
        public const float ShockwaveRadius = 560f;
        public const float ShockwaveDamage = 280f;
        public const float ShockwaveKnockbackDistance = 360f;
        public const float ShockwaveKnockbackDuration = 0.55f;
        public const float ShockwaveCooldownP2 = 10.5f;
        public const float ShockwaveCooldownP3 = 8.2f;

        public const int MaxGiantStrikes = 4;
        public const int MaxMudPools = 8;
        public const int MaxCurseOrbs = 12;

        // --- Persistent across rounds (reset on match start / rematch) ---
        public float SharedSakuraDamage { get; internal set; }
        public ushort SharedDevouredCorpses { get; internal set; }
        public byte SakuraStage { get; internal set; } = InitialStage;
        /// <summary>Cached count of <see cref="Loadouts.DarkSakura"/> Masters in the match (derived from <see cref="Simulation.Units"/>, not serialized separately).</summary>
        public byte SakuraCount { get; internal set; }
        public bool EventPending { get; internal set; }
        public bool EventConsumed { get; internal set; }

        // --- Active special event round ---
        public bool Active { get; internal set; }
        public bool BossAlive { get; internal set; }
        public bool BossDefeated { get; internal set; }
        public bool Phase2 { get; internal set; }
        public bool Phase3 { get; internal set; }
        public int BossUnitId { get; internal set; } = -1;
        public Vector2 ArenaCenter { get; internal set; }
        public Vector2 Phase3Origin { get; internal set; }
        public float Elapsed { get; internal set; }
        public float Phase3Elapsed { get; internal set; }
        public float IntroRemaining { get; internal set; }
        public bool ShockwaveActive { get; internal set; }
        public float ShockwaveElapsed { get; internal set; }
        public byte AbsorbedSakuraCount { get; internal set; }
        public ulong AbsorbedHeroMask { get; internal set; }
        public float BaseBossMaxHp { get; internal set; }
        public sbyte KillerTeam { get; internal set; } = -1;
        public int KillerUnitId { get; internal set; } = -1;

        public readonly AngraGiantStrike[] GiantStrikes = new AngraGiantStrike[MaxGiantStrikes];
        public readonly AngraMudPool[] MudPools = new AngraMudPool[MaxMudPools];
        public readonly AngraCurseOrb[] CurseOrbs = new AngraCurseOrb[MaxCurseOrbs];

        internal float GiantCooldown;
        internal float MudCooldown;
        internal float OrbCooldown;
        internal float ShockwaveCooldown;
        internal uint RngState = 0xA96A1337u;

        public bool IsShadowGiantUnlocked => SakuraStage >= ShadowGiantUnlockStage;
        public bool IsDarkSakuraModelUnlocked => SakuraStage >= SakuraModelUnlockStage;
        public bool IsGrailCorruptionUnlocked => SakuraStage >= GrailCorruptionUnlockStage;
        public bool IsGrailCorruptionCooldownReduced => SakuraStage >= GrailCorruptionCooldownReductionStage;
        public bool IsCrestWormUnlocked => SakuraStage >= CrestWormUnlockStage;
        public bool IsPhase2Unlocked => SharedDevouredCorpses >= Phase2RequiredDevouredBodies;
        public bool IsPhase3Unlocked => SharedDevouredCorpses >= Phase3RequiredDevouredBodies;
        public float DamageMultiplier => 1f + AbsorbedSakuraCount * AbsorbDamageBonusPct;
        public float CooldownMultiplier => MathF.Max(AbsorbMinCooldownScale, 1f - AbsorbedSakuraCount * AbsorbCooldownStep);
        public int EffectiveOrbCount => Math.Min(MaxCurseOrbs, (Phase3 ? 10 : Phase2 ? 8 : 6) + AbsorbedSakuraCount * AbsorbBonusOrbsPerStack);
        public float EffectivePhase2MoveSpeed => Phase3
            ? MathF.Min(Phase3MaxMoveSpeed, Phase3MoveSpeed + AbsorbedSakuraCount * AbsorbMoveSpeedBonus)
            : MathF.Min(Phase2MaxMoveSpeed, Phase2MoveSpeed + AbsorbedSakuraCount * AbsorbMoveSpeedBonus);
        public bool IsHeroAbsorbed(int unitId) => (uint)unitId < 64u && (AbsorbedHeroMask & (1UL << unitId)) != 0UL;

        public int EffectiveSakuraCount => Math.Max(1, (int)SakuraCount);

        public static float ThresholdScaleFor(int sakuraCount) =>
            Math.Max(1, sakuraCount) / (float)ReferenceSakuraCount;

        /// <summary>
        /// Permanent bonus max Command Seals granted by Dark Sakura's stage:
        /// Stage 1 = +0 (base 5), Stage 2 = +1 (6), Stage 3 = +2 (7), Stage 4 = +3 (8), Stage 5 = +5 (+2 at Stage 5, total 10).
        /// </summary>
        public static int SealBonusForStage(int stage) => stage switch
        {
            <= InitialStage => 0,
            2 => 1,
            3 => 2,
            4 => 3,
            _ => 5,
        };

        public int CurrentSealBonus => SealBonusForStage(SakuraStage);

        /// <summary>Returns the damage threshold for 1-based <paramref name="stage"/> (1..5) scaled by <paramref name="sakuraCount"/>.</summary>
        public static float StageThresholdFor(int stage, int sakuraCount)
        {
            int idx = Math.Clamp(stage - 1, 0, StageThresholds.Length - 1);
            return MathF.Round(StageThresholds[idx] * ThresholdScaleFor(sakuraCount));
        }

        public float StageThreshold(int stage) => StageThresholdFor(stage, EffectiveSakuraCount);

        public static byte ComputeStage(float totalDamage, int sakuraCount = ReferenceSakuraCount)
        {
            byte stage = InitialStage;
            for (int i = InitialStage; i < StageThresholds.Length; i++)
                if (totalDamage + 1e-3f >= StageThresholdFor(i + 1, sakuraCount))
                    stage = (byte)(i + 1);
            return stage;
        }

        public byte ComputeStageForCurrentCount(float totalDamage) =>
            ComputeStage(totalDamage, EffectiveSakuraCount);

        public float NextStageThreshold =>
            SakuraStage < StageThresholds.Length ? StageThreshold(Math.Max(InitialStage, (int)SakuraStage) + 1) : StageThreshold(MaxStage);

        public float CurrentStageFloor =>
            SakuraStage >= InitialStage && SakuraStage <= StageThresholds.Length ? StageThreshold(SakuraStage) : 0f;

        internal bool HasSnapshotState =>
            SharedSakuraDamage != 0f || SharedDevouredCorpses != 0 || SakuraStage != InitialStage || EventPending || EventConsumed || Active || BossDefeated;

        internal uint NextRng()
        {
            uint x = RngState == 0u ? 0xA96A1337u : RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x;
            return x;
        }

        internal float NextFloat01() => (NextRng() & 0xFFFFFFu) / (float)0x1000000u;

        internal void ClearHazards()
        {
            Array.Clear(GiantStrikes, 0, GiantStrikes.Length);
            Array.Clear(MudPools, 0, MudPools.Length);
            Array.Clear(CurseOrbs, 0, CurseOrbs.Length);
            ShockwaveActive = false;
            ShockwaveElapsed = 0f;
        }

        internal void ClearActive()
        {
            Active = false;
            BossAlive = false;
            BossDefeated = false;
            Phase2 = false;
            Phase3 = false;
            BossUnitId = -1;
            ArenaCenter = default;
            Phase3Origin = default;
            Elapsed = 0f;
            Phase3Elapsed = 0f;
            IntroRemaining = 0f;
            GiantCooldown = 0f;
            MudCooldown = 0f;
            OrbCooldown = 0f;
            ShockwaveCooldown = 0f;
            AbsorbedSakuraCount = 0;
            AbsorbedHeroMask = 0UL;
            BaseBossMaxHp = 0f;
            KillerTeam = -1;
            KillerUnitId = -1;
            ClearHazards();
        }

        internal void Reset()
        {
            SharedSakuraDamage = 0f;
            SharedDevouredCorpses = 0;
            SakuraStage = InitialStage;
            SakuraCount = 0;
            EventPending = false;
            EventConsumed = false;
            RngState = 0xA96A1337u;
            ClearActive();
        }

        internal void Write(BinaryWriter w)
        {
            byte flags = 0;
            if (EventPending) flags |= 1 << 0;
            if (EventConsumed) flags |= 1 << 1;
            if (Active) flags |= 1 << 2;
            if (BossAlive) flags |= 1 << 3;
            if (BossDefeated) flags |= 1 << 4;
            if (Phase2) flags |= 1 << 5;
            if (ShockwaveActive) flags |= 1 << 6;
            if (Phase3) flags |= 1 << 7;
            w.Write(flags);
            w.Write(SakuraStage);
            w.Write(SharedSakuraDamage);
            w.Write(SharedDevouredCorpses);
            if (!Active) return;

            w.Write((short)BossUnitId);
            w.Write(ArenaCenter.X);
            w.Write(ArenaCenter.Y);
            w.Write(Elapsed);
            w.Write(IntroRemaining);
            if (Phase3)
            {
                w.Write(Phase3Elapsed);
                w.Write(Phase3Origin.X);
                w.Write(Phase3Origin.Y);
            }
            if (ShockwaveActive) w.Write(ShockwaveElapsed);
            w.Write(GiantCooldown);
            w.Write(MudCooldown);
            w.Write(OrbCooldown);
            w.Write(ShockwaveCooldown);
            w.Write(RngState);
            w.Write(AbsorbedSakuraCount);
            w.Write(AbsorbedHeroMask);
            w.Write(BaseBossMaxHp);
            w.Write(KillerTeam);
            w.Write((short)KillerUnitId);

            byte gMask = 0;
            for (int i = 0; i < MaxGiantStrikes; i++) if (GiantStrikes[i].Active) gMask |= (byte)(1 << i);
            w.Write(gMask);
            for (int i = 0; i < MaxGiantStrikes; i++)
            {
                if (!GiantStrikes[i].Active) continue;
                ref var g = ref GiantStrikes[i];
                w.Write(g.SlamDone);
                w.Write(g.Center.X); w.Write(g.Center.Y);
                w.Write(g.Facing.X); w.Write(g.Facing.Y);
                w.Write(g.Elapsed);
                w.Write(g.Radius);
            }

            byte mMask = 0;
            for (int i = 0; i < MaxMudPools; i++) if (MudPools[i].Active) mMask |= (byte)(1 << i);
            w.Write(mMask);
            for (int i = 0; i < MaxMudPools; i++)
            {
                if (!MudPools[i].Active) continue;
                ref var m = ref MudPools[i];
                w.Write(m.Center.X); w.Write(m.Center.Y);
                w.Write(m.Elapsed);
                w.Write(m.Duration);
                w.Write(m.Radius);
            }

            ushort oMask = 0;
            for (int i = 0; i < MaxCurseOrbs; i++) if (CurseOrbs[i].Active) oMask |= (ushort)(1 << i);
            w.Write(oMask);
            for (int i = 0; i < MaxCurseOrbs; i++)
            {
                if (!CurseOrbs[i].Active) continue;
                ref var o = ref CurseOrbs[i];
                w.Write(o.Position.X); w.Write(o.Position.Y);
                w.Write(o.Direction.X); w.Write(o.Direction.Y);
                w.Write(o.Traveled);
                w.Write(o.Speed);
                w.Write(o.Radius);
                w.Write(o.HitMask);
            }
        }

        internal void Read(BinaryReader r)
        {
            byte flags = r.ReadByte();
            byte stage = r.ReadByte();
            float dmg = r.ReadSingle();
            ushort devoured = r.ReadUInt16();
            if (stage < InitialStage || stage > MaxStage || !float.IsFinite(dmg) || dmg < 0f || dmg > 100_000_000f)
                throw new InvalidDataException("Bad Sakura evolution state.");

            ClearActive();
            EventPending = (flags & (1 << 0)) != 0;
            EventConsumed = (flags & (1 << 1)) != 0;
            Active = (flags & (1 << 2)) != 0;
            BossAlive = (flags & (1 << 3)) != 0;
            BossDefeated = (flags & (1 << 4)) != 0;
            Phase2 = (flags & (1 << 5)) != 0;
            ShockwaveActive = (flags & (1 << 6)) != 0;
            Phase3 = (flags & (1 << 7)) != 0;
            SakuraStage = stage;
            SharedSakuraDamage = dmg;
            SharedDevouredCorpses = devoured;
            if (!Active) return;

            int bossId = r.ReadInt16();
            float ax = r.ReadSingle(), ay = r.ReadSingle();
            float elapsed = r.ReadSingle();
            float introRem = r.ReadSingle();
            float p3Elapsed = Phase3 ? r.ReadSingle() : 0f;
            float p3x = Phase3 ? r.ReadSingle() : 0f;
            float p3y = Phase3 ? r.ReadSingle() : 0f;
            float swElapsed = ShockwaveActive ? r.ReadSingle() : 0f;
            float gCd = r.ReadSingle();
            float mCd = r.ReadSingle();
            float oCd = r.ReadSingle();
            float sCd = r.ReadSingle();
            uint rng = r.ReadUInt32();
            byte absorbedCount = r.ReadByte();
            ulong absorbedMask = r.ReadUInt64();
            float baseBossHp = r.ReadSingle();
            sbyte killerTeam = r.ReadSByte();
            int killerUnitId = r.ReadInt16();

            if (bossId < -1 || bossId > 4096
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 3600f
                || !float.IsFinite(introRem) || introRem < 0f || introRem > 30f
                || !float.IsFinite(p3Elapsed) || p3Elapsed < 0f || p3Elapsed > 3600f
                || !float.IsFinite(p3x) || !float.IsFinite(p3y)
                || !float.IsFinite(swElapsed) || swElapsed < 0f || swElapsed > 30f
                || !float.IsFinite(gCd) || gCd < 0f || gCd > 60f
                || !float.IsFinite(mCd) || mCd < 0f || mCd > 60f
                || !float.IsFinite(oCd) || oCd < 0f || oCd > 60f
                || !float.IsFinite(sCd) || sCd < 0f || sCd > 60f
                || absorbedCount > 32
                || !float.IsFinite(baseBossHp) || baseBossHp < 0f || baseBossHp > 1_000_000f
                || killerTeam < -1 || killerTeam > 1
                || killerUnitId < -1 || killerUnitId > 4096)
                throw new InvalidDataException("Bad AngraMainyu active state.");

            BossUnitId = bossId;
            ArenaCenter = new Vector2(ax, ay);
            Elapsed = elapsed;
            IntroRemaining = introRem;
            Phase3Elapsed = p3Elapsed;
            Phase3Origin = new Vector2(p3x, p3y);
            ShockwaveElapsed = swElapsed;
            GiantCooldown = gCd;
            MudCooldown = mCd;
            OrbCooldown = oCd;
            ShockwaveCooldown = sCd;
            RngState = rng;
            AbsorbedSakuraCount = absorbedCount;
            AbsorbedHeroMask = absorbedMask;
            BaseBossMaxHp = baseBossHp;
            KillerTeam = killerTeam;
            KillerUnitId = killerUnitId;

            byte gMask = r.ReadByte();
            if ((gMask & ~((1 << MaxGiantStrikes) - 1)) != 0) throw new InvalidDataException("Bad Angra giant mask.");
            for (int i = 0; i < MaxGiantStrikes; i++)
            {
                if ((gMask & (1 << i)) == 0) continue;
                bool done = r.ReadBoolean();
                float cx = r.ReadSingle(), cy = r.ReadSingle();
                float fx = r.ReadSingle(), fy = r.ReadSingle();
                float ge = r.ReadSingle();
                float gr = r.ReadSingle();
                if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(fx) || !float.IsFinite(fy)
                    || !float.IsFinite(ge) || ge < 0f || ge > 30f || !float.IsFinite(gr) || gr <= 0f || gr > 2000f)
                    throw new InvalidDataException("Bad Angra giant strike.");
                var fv = new Vector2(fx, fy);
                float fLen2 = fv.LengthSquared();
                if (fLen2 > 4f) throw new InvalidDataException("Bad Angra giant facing.");
                GiantStrikes[i] = new AngraGiantStrike
                {
                    Active = true,
                    SlamDone = done,
                    Center = new Vector2(cx, cy),
                    Facing = fLen2 > 1e-6f ? (MathF.Abs(fLen2 - 1f) > 1e-3f ? Vector2.Normalize(fv) : fv) : Vector2.UnitX,
                    Elapsed = ge,
                    Radius = gr,
                };
            }

            byte mMask = r.ReadByte();
            for (int i = 0; i < MaxMudPools; i++)
            {
                if ((mMask & (1 << i)) == 0) continue;
                float cx = r.ReadSingle(), cy = r.ReadSingle();
                float me = r.ReadSingle(), md = r.ReadSingle(), mr = r.ReadSingle();
                if (!float.IsFinite(cx) || !float.IsFinite(cy)
                    || !float.IsFinite(me) || me < 0f || me > 60f
                    || !float.IsFinite(md) || md <= 0f || md > 60f
                    || !float.IsFinite(mr) || mr <= 0f || mr > 2000f)
                    throw new InvalidDataException("Bad Angra mud pool.");
                MudPools[i] = new AngraMudPool
                {
                    Active = true,
                    Center = new Vector2(cx, cy),
                    Elapsed = me,
                    Duration = md,
                    Radius = mr,
                };
            }

            ushort oMask = r.ReadUInt16();
            if ((oMask & ~((1 << MaxCurseOrbs) - 1)) != 0) throw new InvalidDataException("Bad Angra orb mask.");
            for (int i = 0; i < MaxCurseOrbs; i++)
            {
                if ((oMask & (1 << i)) == 0) continue;
                float px = r.ReadSingle(), py = r.ReadSingle();
                float dx = r.ReadSingle(), dy = r.ReadSingle();
                float tr = r.ReadSingle(), sp = r.ReadSingle(), rad = r.ReadSingle();
                ulong hm = r.ReadUInt64();
                if (!float.IsFinite(px) || !float.IsFinite(py) || !float.IsFinite(dx) || !float.IsFinite(dy)
                    || !float.IsFinite(tr) || tr < 0f || tr > 10000f
                    || !float.IsFinite(sp) || sp < 0f || sp > 5000f
                    || !float.IsFinite(rad) || rad <= 0f || rad > 1000f)
                    throw new InvalidDataException("Bad Angra curse orb.");
                var dv = new Vector2(dx, dy);
                float dLen2 = dv.LengthSquared();
                if (dLen2 > 4f) throw new InvalidDataException("Bad Angra orb direction.");
                CurseOrbs[i] = new AngraCurseOrb
                {
                    Active = true,
                    Position = new Vector2(px, py),
                    Direction = dLen2 > 1e-6f ? (MathF.Abs(dLen2 - 1f) > 1e-3f ? Vector2.Normalize(dv) : dv) : Vector2.UnitX,
                    Traveled = tr,
                    Speed = sp,
                    Radius = rad,
                    HitMask = hm,
                };
            }
        }
    }
}
