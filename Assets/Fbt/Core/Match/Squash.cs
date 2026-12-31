using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum SquashStage : byte
    {
        Idle = 0,
        Armed = 1,
        Looking = 2,
        PreLaunch = 3,
        Rising = 4,
        Falling = 5,
        Slammed = 6,
    }

    /// <summary>
    /// PvZ Squash deployable ("Кабачок"), matching Plants vs. Zombies Plant::UpdateSquash and Squash.reanim:
    /// Armed (idle scan within 320 u) -> Looking (0.80 s "Hm?!" stare without jumping) ->
    /// PreLaunch (0.45 s deep coil crouch) -> Rising (0.50 s high arc over target) ->
    /// Falling (0.20 s vertical drop) -> Slammed (1.00 s flattened sit after LVL 2 AoE crush &amp; pancake flatten).
    /// </summary>
    public sealed class SquashAbility : Ability
    {
        public const float ScanInterval = 0.05f;
        public const float InvisibleStalkerHopRangeMultiplier = 0.65f;
        // Fits inside 15 non-negative bits so SimEventKind.ItemEffect's Int16 wire encoding is lossless:
        // bits 0..2 = kind (0..7), bits 3..11 = privateTargetUnitId (0..511),
        // bit 12 = stalkerRevealed, bit 13 = isBigBob, bit 14 = hasPrivateTarget.
        const int EventKindMask = 0x07;
        const int StalkerRevealedEventFlag = 1 << 12;
        const int BigBobEventFlag = 1 << 13;
        const int PrivateEventFlag = 1 << 14;
        const int EventFlagMask = PrivateEventFlag | BigBobEventFlag | StalkerRevealedEventFlag;

        public static int PackEventSecondary(int kind, int privateTargetUnitId, bool isBigBob = false, bool stalkerRevealed = false)
        {
            int packed = kind & EventKindMask;
            if (isBigBob) packed |= BigBobEventFlag;
            if (stalkerRevealed) packed |= StalkerRevealedEventFlag;
            if (privateTargetUnitId >= 0)
                packed |= PrivateEventFlag | ((privateTargetUnitId & 0x1FF) << 3);
            return packed;
        }

        public static void UnpackEventSecondary(int raw, out int kind, out int privateTargetUnitId, out bool isBigBob, out bool stalkerRevealed)
        {
            kind = raw & EventKindMask;
            isBigBob = (raw & BigBobEventFlag) != 0;
            stalkerRevealed = (raw & StalkerRevealedEventFlag) != 0;
            privateTargetUnitId = (raw & PrivateEventFlag) != 0
                ? (raw & ~EventFlagMask) >> 3
                : -1;
        }

        public override bool IsPassive => true;

        public SquashStage Stage { get; private set; }
        public float StageElapsed { get; private set; }
        public float StageDuration { get; private set; }
        public float LifetimeRemaining { get; private set; }
        public float LifetimeDuration { get; private set; }
        public float ScanTimer { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public Vector2 StartPosition { get; private set; }
        public Vector2 LandPosition { get; private set; }
        public bool LaunchedFromChest { get; private set; }
        public bool FallingFromSky { get; private set; }
        public bool IsBigBob { get; private set; }
        public int PrivateTargetUnitId { get; private set; } = -1;
        public bool IsPrivateHallucination => PrivateTargetUnitId >= 0;
        public bool IsInvisibleStalker => IsPrivateHallucination && IsBigBob;
        public float EffectiveBigBobHopRange => IsInvisibleStalker
            ? DuelState.BigBobHopRange * InvisibleStalkerHopRangeMultiplier
            : DuelState.BigBobHopRange;

        public float StageProgress =>
            StageDuration > 1e-4f ? Math.Clamp(StageElapsed / StageDuration, 0f, 1f) : 1f;

        public static float ComputeRiseHorizontalLerp(float riseProgress)
        {
            float t = Math.Clamp(riseProgress, 0f, 1f);
            // Smooth ease-out so Squash finishes horizontal travel right at the apex before falling straight down.
            return 1f - (1f - t) * (1f - t);
        }

        public static SquashAbility Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is SquashAbility s) return s;
            return null;
        }

        internal void Arm(Unit squash, float lifetime = -1f)
        {
            float clampedLife = Math.Max(0.5f, lifetime > 0f ? lifetime : ItemCatalog.SquashLifetime);
            Stage = SquashStage.Armed;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = clampedLife;
            LifetimeDuration = clampedLife;
            ScanTimer = 0.12f;
            TargetUnitId = -1;
            StartPosition = squash.Position;
            LandPosition = squash.Position;
            LaunchedFromChest = false;
            FallingFromSky = false;
            IsBigBob = false;
            PrivateTargetUnitId = -1;
        }

        internal void ArmHallucination(Unit squash, Unit victim, float lifetime)
        {
            float clampedLife = Math.Max(0.5f, lifetime > 0f ? lifetime : ItemCatalog.SquashLifetime);
            Stage = SquashStage.Armed;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = clampedLife;
            LifetimeDuration = clampedLife;
            ScanTimer = 0.12f;
            TargetUnitId = -1;
            StartPosition = squash.Position;
            LandPosition = squash.Position;
            LaunchedFromChest = false;
            FallingFromSky = false;
            IsBigBob = false;
            PrivateTargetUnitId = victim?.Id ?? -1;
        }

        internal void ArmFallingFromSky(Unit squash, Vector2 landPos, float fallDuration)
        {
            float dur = Math.Max(0.15f, fallDuration);
            squash.Position = landPos;
            Stage = SquashStage.Falling;
            StageElapsed = 0f;
            StageDuration = dur;
            LifetimeRemaining = dur + 2f;
            LifetimeDuration = dur + 2f;
            ScanTimer = 0f;
            TargetUnitId = -1;
            StartPosition = landPos;
            LandPosition = landPos;
            LaunchedFromChest = false;
            FallingFromSky = true;
            IsBigBob = false;
            PrivateTargetUnitId = -1;
        }

        internal void ArmBigBob(Unit squash, Vector2 landPos, float introFallDuration, float lifetime = 0f)
        {
            float dur = Math.Max(0.15f, introFallDuration);
            float life = lifetime > 0f ? Math.Max(0.5f, lifetime) : 0f;
            squash.Position = landPos;
            Stage = SquashStage.Falling;
            StageElapsed = 0f;
            StageDuration = dur;
            LifetimeRemaining = life;
            LifetimeDuration = life;
            ScanTimer = 0f;
            TargetUnitId = -1;
            StartPosition = landPos;
            LandPosition = landPos;
            LaunchedFromChest = false;
            FallingFromSky = true;
            IsBigBob = true;
            PrivateTargetUnitId = -1;
        }

        internal void ArmHallucinationBigBob(Unit squash, Unit victim, Vector2 landPos, float introFallDuration, float lifetime = 0f)
        {
            float dur = Math.Max(0.15f, introFallDuration);
            float life = lifetime > 0f ? Math.Max(0.5f, lifetime) : 0f;
            squash.Position = landPos;
            Stage = SquashStage.Falling;
            StageElapsed = 0f;
            StageDuration = dur;
            LifetimeRemaining = life;
            LifetimeDuration = life;
            ScanTimer = 0f;
            TargetUnitId = -1;
            StartPosition = landPos;
            LandPosition = landPos;
            LaunchedFromChest = false;
            FallingFromSky = true;
            IsBigBob = true;
            PrivateTargetUnitId = victim?.Id ?? -1;
        }

        internal void ArmFromChest(Simulation sim, Unit squash, Unit target)
        {
            Stage = SquashStage.PreLaunch;
            StageElapsed = 0f;
            StageDuration = Math.Max(0.05f, ItemCatalog.MegaStrashilkaSquashPopDuration);
            LifetimeRemaining = ItemCatalog.SquashLifetime;
            LifetimeDuration = ItemCatalog.SquashLifetime;
            ScanTimer = 0f;
            TargetUnitId = target?.Id ?? -1;
            StartPosition = squash.Position;
            LandPosition = target != null
                ? ClampJumpDestination(sim, squash.Position, target.Position, ItemCatalog.SquashMaxJumpRange)
                : squash.Position;
            LaunchedFromChest = true;
            FallingFromSky = false;
            IsBigBob = false;
            PrivateTargetUnitId = -1;
            if (target != null && Simulation.TryDirection(squash.Position, target.Position, out var dir, out _))
                Simulation.Face(squash, dir, instant: true);
            sim.EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash, secondaryId: 0, position: squash.Position);
        }

        internal void RemoveNow(Unit squash)
        {
            Stage = SquashStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = 0f;
            LifetimeDuration = 0f;
            ScanTimer = 0f;
            TargetUnitId = -1;
            LaunchedFromChest = false;
            FallingFromSky = false;
            IsBigBob = false;
            PrivateTargetUnitId = -1;
            squash.Health = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);

        internal void Step(Simulation sim, Unit squash, float dt)
        {
            if (!sim.IsAuthority || Stage == SquashStage.Idle || !squash.IsAlive) return;
            if (IsPrivateHallucination)
            {
                var privTarget = sim.GetUnit(PrivateTargetUnitId);
                if (privTarget == null || !privTarget.IsAlive)
                {
                    RemoveNow(squash);
                    return;
                }
            }
            if (IsBigBob && sim.Rounds.Enabled
                && (sim.Rounds.Duel.IsActive ? !sim.Rounds.Duel.IsFighting : (!sim.Rounds.Active || sim.Rounds.InBuyPhase)))
            {
                RemoveNow(squash);
                return;
            }
            if (IsBigBob && LifetimeDuration > 0f)
            {
                LifetimeRemaining -= dt;
                if (LifetimeRemaining <= 1e-4f)
                {
                    RemoveNow(squash);
                    return;
                }
            }

            switch (Stage)
            {
                case SquashStage.Armed:
                {
                    if (IsBigBob)
                    {
                        ScanTimer -= dt;
                        if (ScanTimer > 1e-4f) return;
                        ScanTimer = ScanInterval;

                        var bobTarget = IsPrivateHallucination
                            ? FindPrivateBigBobTarget(sim, squash)
                            : FindBigBobTarget(sim, squash);
                        if (bobTarget == null)
                        {
                            TargetUnitId = -1;
                            return;
                        }

                        bool freshLock = TargetUnitId != bobTarget.Id;
                        Stage = SquashStage.PreLaunch;
                        StageElapsed = 0f;
                        StageDuration = Math.Max(0.05f, DuelState.BigBobPreLaunchDuration);
                        TargetUnitId = bobTarget.Id;
                        StartPosition = squash.Position;
                        LandPosition = ComputeBigBobJumpDestination(sim, StartPosition, bobTarget.Position, EffectiveBigBobHopRange);
                        if (Simulation.TryDirection(squash.Position, bobTarget.Position, out var bDir, out _))
                            Simulation.Face(squash, bDir, instant: true);
                        bool stalkerRevealed = IsInvisibleStalker && Simulation.RevealsInvisibleStalkers(bobTarget);
                        bool emitHmm = IsInvisibleStalker
                            ? stalkerRevealed && (freshLock || Vector2.DistanceSquared(squash.Position, bobTarget.Position) <= 950f * 950f)
                            : freshLock;
                        if (emitHmm)
                            sim.EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash,
                                secondaryId: PackEventSecondary(0, PrivateTargetUnitId, isBigBob: true, stalkerRevealed: stalkerRevealed), position: squash.Position);
                        return;
                    }

                    LifetimeRemaining -= dt;
                    if (LifetimeRemaining <= 1e-4f)
                    {
                        RemoveNow(squash);
                        return;
                    }
                    ScanTimer -= dt;
                    if (ScanTimer > 1e-4f) return;
                    ScanTimer = ScanInterval;

                    float detR = ItemCatalog.SquashDetectionRadius;
                    float detR2 = detR * detR;
                    Unit closest = null;
                    if (IsPrivateHallucination)
                    {
                        var privTarget = sim.GetUnit(PrivateTargetUnitId);
                        if (privTarget != null && privTarget.IsAlive && !privTarget.IgnoresGroundObjectTriggers
                            && !privTarget.IsHiddenFromMap && !privTarget.IsInvisible
                            && !sim.IsBenchedInDuel(privTarget) && !privTarget.IsComboAnchored
                            && (privTarget.Casting == null || !privTarget.Casting.IsComboFor(privTarget))
                            && IsSamePlayZone(sim, privTarget.Position, squash.Position)
                            && Vector2.DistanceSquared(privTarget.Position, squash.Position) <= detR2
                            && sim.CanHitEnemy(squash, privTarget, isDirect: false))
                        {
                            closest = privTarget;
                        }
                    }
                    else
                    {
                        float bestD2 = float.MaxValue;
                        var squashViewer = sim.GetHero(squash) ?? squash;
                        for (int i = 0; i < sim.Units.Count; i++)
                        {
                            var u = sim.Units[i];
                            if (!u.IsAlive || u.IgnoresGroundObjectTriggers || !sim.AreHostile(squash, u) || (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Decoy)) continue;
                            float d2 = Vector2.DistanceSquared(u.Position, squash.Position);
                            if (d2 > detR2 || d2 >= bestD2) continue;
                            if (!sim.CanHitEnemy(squash, u, isDirect: false)) continue;
                            if (!(sim.IsFreeForAll ? sim.IsVisibleTo(u, squashViewer) : sim.IsVisibleToTeam(u, squash.Team))) continue;
                            bestD2 = d2;
                            closest = u;
                        }
                    }

                    if (closest == null) return;

                    Stage = SquashStage.Looking;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.05f, ItemCatalog.SquashLookDuration);
                    TargetUnitId = closest.Id;
                    StartPosition = squash.Position;
                    LandPosition = ClampJumpDestination(sim, StartPosition, closest.Position, ItemCatalog.SquashMaxJumpRange);
                    if (Simulation.TryDirection(squash.Position, closest.Position, out var dir, out _))
                        Simulation.Face(squash, dir, instant: true);
                    bool emitRegularHmm = !IsPrivateHallucination || Simulation.RevealsInvisibleStalkers(closest);
                    if (emitRegularHmm)
                        sim.EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash,
                            secondaryId: PackEventSecondary(0, PrivateTargetUnitId, isBigBob: false, stalkerRevealed: IsPrivateHallucination), position: squash.Position);
                    return;
                }

                case SquashStage.Looking:
                {
                    StageElapsed += dt;
                    TrackTarget(sim, squash);
                    if (StageElapsed + 1e-4f < StageDuration) return;

                    Stage = SquashStage.PreLaunch;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.05f, ItemCatalog.SquashPreLaunchDuration);
                    return;
                }

                case SquashStage.PreLaunch:
                {
                    StageElapsed += dt;
                    TrackTarget(sim, squash);
                    if (StageElapsed + 1e-4f < StageDuration) return;

                    LandPosition = sim.ClampBlink(StartPosition, LandPosition);
                    Stage = SquashStage.Rising;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.05f, IsBigBob ? DuelState.BigBobRiseDuration : ItemCatalog.SquashRiseDuration);
                    bool emitJumpDust = !IsPrivateHallucination || Simulation.RevealsInvisibleStalkers(sim.GetUnit(PrivateTargetUnitId));
                    if (emitJumpDust)
                        sim.EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash,
                            secondaryId: PackEventSecondary(1, PrivateTargetUnitId, isBigBob: IsBigBob, stalkerRevealed: IsPrivateHallucination), position: StartPosition);
                    return;
                }

                case SquashStage.Rising:
                {
                    StageElapsed += dt;
                    float progress = StageDuration > 1e-4f ? Math.Clamp(StageElapsed / StageDuration, 0f, 1f) : 1f;
                    float moveT = ComputeRiseHorizontalLerp(progress);
                    squash.Position = Vector2.Lerp(StartPosition, LandPosition, moveT);
                    if (StageElapsed + 1e-4f < StageDuration) return;

                    squash.Position = LandPosition;
                    Stage = SquashStage.Falling;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.05f, IsBigBob ? DuelState.BigBobFallDuration : ItemCatalog.SquashFallDuration);
                    FallingFromSky = false;
                    return;
                }

                case SquashStage.Falling:
                {
                    StageElapsed += dt;
                    squash.Position = LandPosition;
                    if (StageElapsed + 1e-4f < StageDuration) return;

                    Stage = SquashStage.Slammed;
                    StageElapsed = 0f;
                    StageDuration = Math.Max(0.1f, IsBigBob ? DuelState.BigBobSlamHoldDuration : ItemCatalog.SquashSlamHoldDuration);
                    sim.DetonateSquashImpact(squash, LandPosition);
                    return;
                }

                case SquashStage.Slammed:
                {
                    StageElapsed += dt;
                    if (StageElapsed + 1e-4f < StageDuration) return;
                    if (IsBigBob)
                    {
                        FallingFromSky = false;
                        Stage = SquashStage.Armed;
                        StageElapsed = 0f;
                        StageDuration = 0f;
                        ScanTimer = DuelState.BigBobHopRestDuration;
                        StartPosition = squash.Position;
                        LandPosition = squash.Position;
                        return;
                    }
                    RemoveNow(squash);
                    return;
                }
            }
        }

        static bool IsSamePlayZone(Simulation sim, Vector2 a, Vector2 b)
        {
            if (sim.Nav == null || !sim.Nav.IsLoaded) return true;
            byte za = sim.Nav.ZoneId(a.X, a.Y);
            byte zb = sim.Nav.ZoneId(b.X, b.Y);
            return (za < MapNavGrid.ZoneAotk && zb < MapNavGrid.ZoneAotk) || za == zb;
        }

        Unit FindPrivateBigBobTarget(Simulation sim, Unit squash)
        {
            var priv = sim.GetUnit(PrivateTargetUnitId);
            if (priv == null || !priv.IsAlive || priv.IgnoresGroundObjectTriggers || priv.IsHiddenFromMap || sim.IsBenchedInDuel(priv))
                return null;
            if (!IsSamePlayZone(sim, priv.Position, squash.Position))
                return null;
            return priv;
        }

        static Unit FindBigBobTarget(Simulation sim, Unit squash)
        {
            Unit closest = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.IgnoresGroundObjectTriggers || !sim.AreHostile(squash, u) || (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Decoy)) continue;
                if (u.IsHiddenFromMap || sim.IsBenchedInDuel(u)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, squash.Position);
                if (d2 >= bestD2) continue;
                bestD2 = d2;
                closest = u;
            }
            return closest;
        }

        void TrackTarget(Simulation sim, Unit squash)
        {
            var target = TargetUnitId >= 0 ? sim.GetUnit(TargetUnitId) : null;
            if (target == null || !target.IsAlive || target.IsHiddenFromMap)
                return;
            if (IsBigBob)
            {
                if (sim.IsBenchedInDuel(target))
                    return;
                LandPosition = ComputeBigBobJumpDestination(sim, StartPosition, target.Position, EffectiveBigBobHopRange);
            }
            else if (IsPrivateHallucination)
            {
                if (target.IsInvisible || sim.IsBenchedInDuel(target))
                    return;
                LandPosition = ClampJumpDestination(sim, StartPosition, target.Position, ItemCatalog.SquashMaxJumpRange);
            }
            else
            {
                var squashViewer = sim.GetHero(squash) ?? squash;
                if (!(sim.IsFreeForAll ? sim.IsVisibleTo(target, squashViewer) : sim.IsVisibleToTeam(target, squash.Team)))
                    return;
                LandPosition = ClampJumpDestination(sim, StartPosition, target.Position, ItemCatalog.SquashMaxJumpRange);
            }
            if (Simulation.TryDirection(StartPosition, LandPosition, out var dir, out _))
                Simulation.Face(squash, dir, instant: true);
        }

        static Vector2 ClampJumpDestination(Simulation sim, Vector2 origin, Vector2 desired, float maxRange) =>
            sim.ClampBlink(origin, Simulation.ClampPointInRange(origin, desired, Vector2.UnitX, maxRange));

        static Vector2 ComputeBigBobJumpDestination(Simulation sim, Vector2 origin, Vector2 targetPos, float maxRange)
        {
            var direct = ClampJumpDestination(sim, origin, targetPos, maxRange);
            if (Vector2.DistanceSquared(origin, direct) >= 120f * 120f
                || Vector2.DistanceSquared(origin, targetPos) <= 220f * 220f)
                return direct;

            // A wide building blocked the direct landing point: pick an angled bypass hop closest to target.
            if (!Simulation.TryDirection(origin, targetPos, out var dir, out _))
                return direct;
            float baseAngle = MathF.Atan2(dir.Y, dir.X);
            Vector2 best = direct;
            float bestTargetDistSq = Vector2.DistanceSquared(direct, targetPos);
            ReadOnlySpan<float> offsets = stackalloc float[] { 0.58f, -0.58f, 1.12f, -1.12f, 1.62f, -1.62f };
            for (int i = 0; i < offsets.Length; i++)
            {
                float a = baseAngle + offsets[i];
                var stepDir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                for (int r = 0; r < 2; r++)
                {
                    float hop = r == 0 ? maxRange : maxRange * 0.72f;
                    var cand = sim.ClampBlink(origin, origin + stepDir * hop);
                    if (Vector2.DistanceSquared(origin, cand) < 120f * 120f) continue;
                    float d2 = Vector2.DistanceSquared(cand, targetPos);
                    if (d2 < bestTargetDistSq)
                    {
                        bestTargetDistSq = d2;
                        best = cand;
                    }
                }
            }
            return best;
        }

        internal override bool HasSnapshotState =>
            Stage != SquashStage.Idle || StageElapsed != 0f || StageDuration != 0f || LifetimeRemaining != 0f
            || TargetUnitId >= 0 || LaunchedFromChest || FallingFromSky || IsBigBob || PrivateTargetUnitId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = (byte)((byte)Stage
                | (LaunchedFromChest ? 0x80 : 0)
                | (FallingFromSky ? 0x40 : 0)
                | (IsBigBob ? 0x20 : 0)
                | (IsPrivateHallucination ? 0x10 : 0));
            w.Write(flags);
            w.Write(StageElapsed);
            w.Write(StageDuration);
            w.Write(LifetimeRemaining);
            w.Write(LifetimeDuration);
            w.Write(ScanTimer);
            w.Write(TargetUnitId);
            w.Write(StartPosition.X);
            w.Write(StartPosition.Y);
            w.Write(LandPosition.X);
            w.Write(LandPosition.Y);
            if (IsPrivateHallucination)
                w.Write(PrivateTargetUnitId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte raw = r.ReadByte();
            bool fromChest = (raw & 0x80) != 0;
            bool fromSky = (raw & 0x40) != 0;
            bool bigBob = (raw & 0x20) != 0;
            bool privHallucination = (raw & 0x10) != 0;
            byte st = (byte)(raw & 0x0F);
            StageElapsed = r.ReadSingle();
            StageDuration = r.ReadSingle();
            LifetimeRemaining = r.ReadSingle();
            LifetimeDuration = r.ReadSingle();
            ScanTimer = r.ReadSingle();
            TargetUnitId = r.ReadInt32();
            StartPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            LandPosition = new Vector2(r.ReadSingle(), r.ReadSingle());
            int privTargetId = privHallucination ? r.ReadInt32() : -1;
            if (st > (byte)SquashStage.Slammed
                || !float.IsFinite(StageElapsed) || StageElapsed < 0f || StageElapsed > 60f
                || !float.IsFinite(StageDuration) || StageDuration < 0f || StageDuration > 60f
                || !float.IsFinite(LifetimeRemaining) || LifetimeRemaining < -1f || LifetimeRemaining > 600f
                || !float.IsFinite(LifetimeDuration) || LifetimeDuration < 0f || LifetimeDuration > 600f
                || !float.IsFinite(ScanTimer) || ScanTimer < -1f || ScanTimer > 10f
                || TargetUnitId < -1
                || (privHallucination && privTargetId < 0)
                || !Simulation.IsFinite(StartPosition) || !Simulation.IsFinite(LandPosition))
                throw new InvalidDataException("Bad squash state.");
            Stage = (SquashStage)st;
            LaunchedFromChest = fromChest;
            FallingFromSky = fromSky;
            IsBigBob = bigBob;
            PrivateTargetUnitId = privTargetId;
        }

        internal override void ResetSnapshotState()
        {
            Stage = SquashStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            LifetimeRemaining = 0f;
            LifetimeDuration = 0f;
            ScanTimer = 0f;
            TargetUnitId = -1;
            StartPosition = default;
            LandPosition = default;
            LaunchedFromChest = false;
            FallingFromSky = false;
            IsBigBob = false;
            PrivateTargetUnitId = -1;
        }
    }
}
