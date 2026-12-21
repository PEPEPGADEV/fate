using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira D (kira_d — First Bomb: Vector Switch):
    /// Instant 0 s cast-while-moving vector trigger over planted Contact Bombs, Coins, Stray Cat Bubbles, and Mined Props.
    /// Drives 360-degree vector launches, physical Pinball chain detonations, Vector Blast Jump self-mobility,
    /// Bubble Billiards / Stray Cat Vacuum shots, and projectile shoot-down counterplay.
    /// </summary>
    public sealed class KiraD : Ability, IVectorBounceAbility, ISpatialBarrierAbility, IPlacementLinkPreviewAbility, ISlotHighlightAbility
    {
        public const string Name = "kira_d";
        public const float MaxDetonateRange = 1600f;
        public const float MineShootDownRadius = 56f;
        public const float CoinAlertRadius = 140f;
        public const float BubbleBilliardsExtraRadius = 60f;
        public const float PinballWindowDuration = 0.85f;
        public const int DirectionalCueFlag = 0x4000;
        const float DefaultPushedBubbleSpeed = 1480f;
        const float DefaultPushedBubbleDistance = 920f;
        const float DefaultBubbleHitRadius = 74f;
        const int MaxPinballStates = 16;
        const int MaxPendingCascades = 16;

        struct PinballChainState
        {
            public int VictimId;
            public byte ChainCount;
            public byte RefundsUsed;
            public float Remaining;
            public Vector2 OutDir;
        }

        struct PendingCascadeBlast
        {
            public int VictimId;
            public byte RemainingBlasts;
            public bool IsVacuumSecondBlast;
            public float Timer;
            public Vector2 BlastDir;
        }

        public int CombatLevel { get; set; } = 1;
        public int MaxMines { get; set; } = 5;
        public float MinMineSpacing { get; set; } = 180f;
        public float VectorPreviewLength { get; set; } = 380f;
        public float AnchorSnapRadius { get; set; } = 280f;
        public float BlastRadius { get; set; } = 235f;
        public float PropBlastRadius { get; set; } = 275f;
        public float ContactDamageMultiplier { get; set; } = 1.10f;
        public float MineDamageMultiplier { get; set; } = 1.40f;
        public float PropDamageMultiplier { get; set; } = 1.65f;
        public float ChainBonusPercent { get; set; } = 15f;
        public float KnockbackDistance { get; set; } = 380f;
        public float KnockbackDuration { get; set; } = 0.42f;
        public float KnockbackHeight { get; set; } = 135f;
        public float MicroStunDuration { get; set; } = 0.24f;
        public float BlastJumpDistance { get; set; } = 350f;
        public float BlastJumpSpeed { get; set; } = 1650f;
        public float BlastJumpHeight { get; set; } = 115f;
        public float ContactCascadeInterval { get; set; } = 0.18f;
        public float PinballCollisionRadius { get; set; } = 95f;
        public float HeatMarkDuration { get; set; } = 6.0f;

        readonly List<KiraMine> mines = new List<KiraMine>(8);
        readonly List<PinballChainState> pinballStates = new List<PinballChainState>(4);
        readonly List<PendingCascadeBlast> pendingCascades = new List<PendingCascadeBlast>(4);
        int nextMineId = 1;

        public IReadOnlyList<KiraMine> Mines => mines;
        public Vector2 LastBlastDirection { get; private set; } = Vector2.UnitX;

        public static int PackDirectionalCue(int cue, Vector2 dir)
        {
            if ((uint)cue > 0x3Fu || !Simulation.IsFinite(dir) || dir.LengthSquared() <= 1e-6f)
                return cue;
            var n = Vector2.Normalize(dir);
            float rad = MathF.Atan2(n.Y, n.X);
            float norm = (rad + MathF.PI) / (MathF.PI * 2f);
            int q = (int)MathF.Round(norm * 256f) & 0xFF;
            return DirectionalCueFlag | (q << 6) | (cue & 0x3F);
        }

        public static int UnpackCue(int secondaryId) =>
            (secondaryId & DirectionalCueFlag) != 0 ? (secondaryId & 0x3F) : secondaryId;

        public static bool TryUnpackCueDirection(int secondaryId, out Vector2 dir)
        {
            if ((secondaryId & DirectionalCueFlag) == 0)
            {
                dir = default;
                return false;
            }
            int q = (secondaryId >> 6) & 0xFF;
            float rad = -MathF.PI + (q / 256f) * (MathF.PI * 2f);
            dir = new Vector2(MathF.Cos(rad), MathF.Sin(rad));
            return true;
        }

        void EmitDirectionalCue(Simulation sim, Unit caster, int cue, Vector2 position, Vector2 dir)
        {
            var safeDir = Simulation.SafeForwardOr(dir, caster != null ? Simulation.SafeForward(caster) : Vector2.UnitX);
            LastBlastDirection = safeDir;
            EmitCue(sim, caster, PackDirectionalCue(cue, safeDir), position);
        }

        public static KiraD Of(Unit owner) => owner?.FindAbility<KiraD>();

        public static KiraD FromData()
        {
            var d = new KiraD
            {
                CombatLevel = 1,
                CastTime = 0f,
                Cooldown = 0.18f,
            };
            if (HeroData.HasAbility(Name))
            {
                var kv = HeroData.Ability(Name);
                var v = Kv1.Block(kv, "AbilityValues");
                d.CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f);
                d.CastTime = Kv1.Float(v, "custom_cast_time", 0f);
                d.Cooldown = Kv1.Float(v, "custom_cooldown", 0.18f);
                d.MaxMines = Math.Clamp((int)Kv1.Float(v, "max_mines", 5f), 1, 16);
                d.MinMineSpacing = Math.Max(40f, Kv1.Float(v, "min_mine_spacing", 180f));
                d.VectorPreviewLength = Math.Max(80f, Kv1.Float(v, "vector_preview_length", 380f));
                d.AnchorSnapRadius = Math.Max(40f, Kv1.Float(v, "anchor_snap_radius", 280f));
                d.BlastRadius = Math.Max(50f, Kv1.Float(v, "blast_radius", 235f));
                d.PropBlastRadius = Math.Max(50f, Kv1.Float(v, "prop_blast_radius", 275f));
                d.ContactDamageMultiplier = Kv1.Float(v, "contact_damage_multiplier", 1.10f);
                d.MineDamageMultiplier = Kv1.Float(v, "mine_damage_multiplier", 1.40f);
                d.PropDamageMultiplier = Kv1.Float(v, "prop_damage_multiplier", 1.65f);
                d.ChainBonusPercent = Kv1.Float(v, "chain_bonus_percent", 15f);
                d.KnockbackDistance = Kv1.Float(v, "knockback_distance", 380f);
                d.KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.42f));
                d.KnockbackHeight = Kv1.Float(v, "knockback_height", 135f);
                d.MicroStunDuration = Kv1.Float(v, "micro_stun_duration", 0.24f);
                d.BlastJumpDistance = Kv1.Float(v, "blast_jump_distance", 350f);
                d.BlastJumpSpeed = Math.Max(200f, Kv1.Float(v, "blast_jump_speed", 1650f));
                d.BlastJumpHeight = Kv1.Float(v, "blast_jump_height", 115f);
                d.ContactCascadeInterval = Math.Max(0.04f, Kv1.Float(v, "contact_cascade_interval", 0.18f));
                d.PinballCollisionRadius = Math.Max(30f, Kv1.Float(v, "pinball_collision_radius", 95f));
                d.HeatMarkDuration = Math.Max(0.5f, Kv1.Float(v, "heat_mark_duration", 6.0f));
            }
            return d;
        }

        public float EffectiveVectorDistance(Unit caster) =>
            VectorPreviewLength + (caster != null && caster.HasTalent(KiraTalents.VectorForce) ? KiraTalents.BonusVectorDistance : 0f);

        public float EffectiveKnockbackDist(Unit caster) =>
            KnockbackDistance + (caster != null && caster.HasTalent(KiraTalents.VectorForce) ? KiraTalents.BonusVectorDistance : 0f);

        public float EffectiveBlastJumpDist(Unit caster) =>
            BlastJumpDistance + (caster != null && caster.HasTalent(KiraTalents.VectorForce) ? KiraTalents.BonusVectorDistance : 0f);

        public float EffectivePropBlastRadius(Unit caster) =>
            PropBlastRadius + (caster != null && caster.HasTalent(KiraTalents.Demolitionist) ? KiraTalents.BonusPropBlastRadius : 0f);

        public float EffectivePropDamageMultiplier(Unit caster) =>
            PropDamageMultiplier + (caster != null && caster.HasTalent(KiraTalents.Demolitionist) ? KiraTalents.BonusPropDamageIntScale : 0f);

        public float EffectiveChainBonus(Unit caster) =>
            (ChainBonusPercent + (caster != null && caster.HasTalent(KiraTalents.PinballMomentum) ? KiraTalents.BonusChainPercent : 0f)) * 0.01f;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxDetonateRange;
        public override float AreaHint => BlastRadius;
        public override bool AimOnHudClick => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;
        public override bool EnablesProceduralMapClutter(Unit caster) => true;

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool IsToggleOn(Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool CanBypassCooldown(Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool AimOnHudClickFor(Unit caster) => KiraT.Of(caster)?.IsExecutionActive != true && base.AimOnHudClickFor(caster);

        public override (int current, int max) SlotCounter(Unit caster)
        {
            var t = KiraT.Of(caster);
            return t != null && t.IsExecutionActive ? (t.BlastsRemaining, t.JuggleBlasts) : (0, 0);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var t = KiraT.Of(caster);
            if (t != null && t.IsExecutionActive)
                return t.ActiveWindowFraction(sim, caster, out remainingSeconds);
            remainingSeconds = 0f;
            return -1f;
        }

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            var t = KiraT.Of(caster);
            if (t != null && t.IsExecutionActive)
            {
                t.GetDisplayedCooldown(sim, caster, out remaining, out total);
                return;
            }
            base.GetDisplayedCooldown(sim, caster, out remaining, out total);
        }

        public override bool IsReadyFor(Unit caster) =>
            KiraT.Of(caster)?.IsExecutionActive == true || (IsReady && HasValidDetonationAnchor(caster?.ownerSim, caster));

        public override bool IsReadyFor(Simulation sim, Unit caster) =>
            KiraT.Of(caster)?.IsExecutionActive == true || (IsReady && HasValidDetonationAnchor(sim ?? caster?.ownerSim, caster));

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            var t = KiraT.Of(caster);
            if (t != null && t.IsExecutionActive)
                return caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this));
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            KiraT.Of(caster)?.IsExecutionActive == true || HasValidDetonationAnchor(sim, caster);

        // ── IVectorBounceAbility ────────────────────────────────────────────

        public bool AlwaysEngagesVector => true;
        public bool VectorPreviewStartsAtHit => true;
        public bool CanVectorCast(Unit caster) => KiraT.Of(caster)?.IsExecutionActive != true;

        public bool ComputeVectorRoute(
            Simulation sim,
            Unit caster,
            Vector2 aimPoint,
            float? bounceAngle,
            out Vector2 firstHit,
            out Vector2 hitNormal,
            out Vector2 secondEnd)
        {
            var evalSim = sim ?? caster?.ownerSim;
            if (!TryFindBestAnchor(evalSim, caster, aimPoint, out var anchorPos, out var contactEnemy, out int mineIdx))
            {
                firstHit = aimPoint;
                hitNormal = Vector2.UnitX;
                secondEnd = aimPoint;
                return false;
            }

            firstHit = anchorPos;
            var defaultDir = ResolveSmartDefaultDirection(evalSim, caster, anchorPos, contactEnemy, mineIdx);
            hitNormal = defaultDir;
            var outDir = bounceAngle.HasValue
                ? Simulation.SafeForwardOr(new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value)), defaultDir)
                : defaultDir;
            secondEnd = firstHit + outDir * EffectiveVectorDistance(caster);
            return true;
        }

        // ── Heat Mark, BTD Recording & Contact Stacks (ZERO BurnModifier) ───

        public void ApplyHeatMark(Simulation sim, Unit caster, Unit victim, bool isChainLink)
        {
            if (sim == null || !sim.IsAuthority || caster == null || victim == null || !victim.IsAlive) return;
            float dur = HeatMarkDuration;
            bool heatTraceProc = isChainLink && caster.HasTalent(KiraTalents.HeatTrace);
            if (heatTraceProc)
                dur += KiraTalents.HeatTraceBonusDuration;
            sim.ApplyModifier<KiraHeatMarkModifier>(victim, caster, dur, isDirect: false);
            if (heatTraceProc)
                KiraF.Of(caster)?.NotifyHeatTraceProc(sim, caster);
        }

        public void RecordExplosionForBtd(Simulation sim, Unit caster, Unit victim)
        {
            if (sim == null || caster == null || victim == null) return;
            KiraCombo.Of(caster)?.RecordVictimExplosion(sim.Tick, victim.Id);
        }

        public void ApplyHeatMarkAndRecordBtd(Simulation sim, Unit caster, Unit victim, bool isChainLink = false)
        {
            ApplyHeatMark(sim, caster, victim, isChainLink);
            RecordExplosionForBtd(sim, caster, victim);
        }

        public void ApplyContactStacks(Simulation sim, Unit caster, Unit target, int stacksToAdd, float duration)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !target.IsAlive) return;
            if (stacksToAdd <= 0 || !(duration > 0f)) return;

            var existing = KiraContactBombModifier.Of(target);
            int prevStacks = existing != null ? existing.Stacks : 0;
            int nextStacks = Math.Clamp(prevStacks + stacksToAdd, 1, KiraContactBombModifier.MaxStacks);
            float nextDur = existing != null ? Math.Max(existing.Remaining, duration) : duration;

            var mod = sim.ApplyModifier<KiraContactBombModifier>(target, caster, nextDur, isDirect: true);
            if (mod != null)
                mod.Stacks = nextStacks;
            else if (existing != null)
            {
                existing.Stacks = nextStacks;
                existing.Remaining = nextDur;
            }
        }

        // ── Mine Placement & Hovering Bubble Launch ─────────────────────────

        public bool CanPlaceMineAt(Unit caster, Vector2 point)
        {
            float minSq = MinMineSpacing * MinMineSpacing - 1e-2f;
            for (int i = 0; i < mines.Count; i++)
            {
                if (mines[i].IsLaunchedProjectile) continue;
                if (Vector2.DistanceSquared(mines[i].Position, point) < minSq)
                    return false;
            }
            return true;
        }

        public int TryAddMine(
            Simulation sim,
            Unit caster,
            KiraMineKind kind,
            Vector2 pos,
            float duration,
            float armDelay = 0f,
            int propId = -1,
            Vector2 velocity = default) =>
            TryAddMine(sim, caster, kind, pos, duration, out _, armDelay, propId, velocity);

        public int TryAddMine(
            Simulation sim,
            Unit caster,
            KiraMineKind kind,
            Vector2 pos,
            float duration,
            out Vector2 placedPosition,
            float armDelay = 0f,
            int propId = -1,
            Vector2 velocity = default)
        {
            placedPosition = pos;
            if (kind == KiraMineKind.None || !(duration > 0f) || !Simulation.IsFinite(pos))
                return -1;

            bool isMoving = velocity.LengthSquared() > 1e-4f;
            if (kind == KiraMineKind.Prop)
            {
                if (propId < 0) return -1;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (mines[i].Kind == KiraMineKind.Prop && mines[i].PropId == propId)
                        return -1;
                }
                if (!CanPlaceMineAt(caster, pos))
                    return -1;
            }
            else if (!isMoving && !CanPlaceMineAt(caster, pos))
            {
                pos = NudgeMinePosition(sim, caster, pos);
            }

            if (mines.Count >= MaxMines)
            {
                int evictIdx = -1;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (!mines[i].IsLaunchedProjectile)
                    {
                        evictIdx = i;
                        break;
                    }
                }
                mines.RemoveAt(evictIdx >= 0 ? evictIdx : 0);
            }

            int id = nextMineId++;
            if (nextMineId <= 0) nextMineId = 1;
            placedPosition = pos;

            mines.Add(new KiraMine
            {
                Id = id,
                Kind = kind,
                Position = pos,
                Velocity = isMoving ? velocity : default,
                Remaining = duration,
                ArmRemaining = Math.Max(0f, armDelay),
                PropId = kind == KiraMineKind.Prop ? propId : -1,
                AlertTriggered = false,
                IsLaunchedProjectile = isMoving,
                IsVacuumShot = false,
            });
            return id;
        }

        Vector2 NudgeMinePosition(Simulation sim, Unit caster, Vector2 desired)
        {
            var fallbackDir = caster != null
                ? Simulation.SafeDirection(caster.Position, desired, Simulation.SafeForward(caster), out _)
                : Vector2.UnitX;
            var pos = desired;
            for (int iter = 0; iter < 4; iter++)
            {
                bool moved = false;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (mines[i].IsLaunchedProjectile) continue;
                    var delta = pos - mines[i].Position;
                    float distSq = delta.LengthSquared();
                    if (distSq < MinMineSpacing * MinMineSpacing - 1e-2f)
                    {
                        var dir = distSq > 1e-4f ? delta / MathF.Sqrt(distSq) : fallbackDir;
                        pos = mines[i].Position + dir * (MinMineSpacing + 2f);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            if (sim?.Nav != null && sim.Nav.IsLoaded)
                pos = sim.SettleOnNav(pos);
            return pos;
        }

        public bool LaunchHoveringBubble(Simulation sim, Unit caster, int mineIdOrIndex, Vector2 dir, float speed, bool vacuumMode, float maxDistance = -1f)
        {
            int idx = -1;
            for (int i = 0; i < mines.Count; i++)
            {
                if (mines[i].Id == mineIdOrIndex && mines[i].Kind == KiraMineKind.AirBubble)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0 && mineIdOrIndex >= 0 && mineIdOrIndex < mines.Count && mines[mineIdOrIndex].Kind == KiraMineKind.AirBubble)
                idx = mineIdOrIndex;
            if (idx < 0) return false;

            var mine = mines[idx];
            if (mine.IsVacuumShot) return false;

            var safeDir = Simulation.SafeForwardOr(dir, caster != null ? Simulation.SafeForward(caster) : Vector2.UnitX);
            var kiraE = KiraE.Of(caster);
            float effSpeed = speed > 0f
                ? speed
                : (vacuumMode ? KiraTalents.VacuumShotSpeed : (kiraE?.PushedSpeed ?? DefaultPushedBubbleSpeed));
            float maxTravel = maxDistance > 0f ? maxDistance : (kiraE?.PushedDistance ?? DefaultPushedBubbleDistance);
            float flightLife = Math.Max(0.20f, maxTravel / Math.Max(100f, effSpeed));

            mine.IsLaunchedProjectile = true;
            mine.IsVacuumShot = vacuumMode;
            mine.Velocity = safeDir * effSpeed;
            mine.ArmRemaining = 0f;
            mine.Remaining = Math.Min(mine.Remaining, flightLife);
            mines[idx] = mine;
            return true;
        }

        internal void DetonateDriftingBubbleImpact(Simulation sim, Unit caster, Vector2 impactPos, Vector2 dir, Ability sourceAbility = null)
        {
            if (sim == null || caster == null) return;
            var safeDir = Simulation.SafeForwardOr(dir, Simulation.SafeForward(caster));
            EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, impactPos, safeDir);
            DetonateExplosionArea(
                sim,
                caster,
                impactPos,
                BlastRadius,
                MineDamageMultiplier * caster.Intelligence,
                safeDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: false,
                sourceAbility: sourceAbility ?? KiraE.Of(caster) ?? (Ability)this);
        }

        // ── Anchor Search & Detonation Execution ────────────────────────────

        bool IsMineDetonatable(Unit caster, in KiraMine mine)
        {
            if (mine.Kind == KiraMineKind.None || mine.IsVacuumShot) return false;
            if (caster != null && Vector2.DistanceSquared(caster.Position, mine.Position) > MaxDetonateRange * MaxDetonateRange)
                return false;
            if (mine.Kind == KiraMineKind.Coin && mine.ArmRemaining > 0f)
            {
                if (caster == null) return false;
                float jumpReach = BlastRadius + caster.HullRadius;
                return Vector2.DistanceSquared(caster.Position, mine.Position) <= jumpReach * jumpReach;
            }
            return true;
        }

        public bool HasValidDetonationAnchor(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive) return false;
            for (int i = 0; i < mines.Count; i++)
            {
                if (IsMineDetonatable(caster, mines[i]))
                    return true;
            }
            if (sim != null)
            {
                float maxSq = MaxDetonateRange * MaxDetonateRange;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    if (KiraContactBombModifier.Of(u) == null) continue;
                    if (Vector2.DistanceSquared(caster.Position, u.Position) <= maxSq)
                        return true;
                }
            }
            return false;
        }

        bool TryFindBestAnchor(
            Simulation sim,
            Unit caster,
            Vector2 aimPoint,
            out Vector2 anchorPos,
            out Unit contactEnemy,
            out int mineIndex)
        {
            anchorPos = default;
            contactEnemy = null;
            mineIndex = -1;
            if (caster == null || !caster.IsAlive) return false;

            var evalAim = Simulation.IsFinite(aimPoint) ? aimPoint : caster.Position;
            float maxRangeSq = MaxDetonateRange * MaxDetonateRange;
            float snapSq = AnchorSnapRadius * AnchorSnapRadius;

            float bestSnapDistSq = float.PositiveInfinity;
            Unit snapEnemy = null;
            int snapMineIdx = -1;
            Vector2 snapPos = default;

            float bestFallbackDistSq = float.PositiveInfinity;
            Unit fallbackEnemy = null;
            int fallbackMineIdx = -1;
            Vector2 fallbackPos = default;

            if (sim != null)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    if (KiraContactBombModifier.Of(u) == null) continue;
                    if (Vector2.DistanceSquared(caster.Position, u.Position) > maxRangeSq) continue;

                    float aimDistSq = Vector2.DistanceSquared(u.Position, evalAim);
                    if (aimDistSq <= snapSq && aimDistSq < bestSnapDistSq)
                    {
                        bestSnapDistSq = aimDistSq;
                        snapEnemy = u;
                        snapMineIdx = -1;
                        snapPos = u.Position;
                    }
                    if (aimDistSq < bestFallbackDistSq)
                    {
                        bestFallbackDistSq = aimDistSq;
                        fallbackEnemy = u;
                        fallbackMineIdx = -1;
                        fallbackPos = u.Position;
                    }
                }
            }

            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (!IsMineDetonatable(caster, m)) continue;

                float aimDistSq = Vector2.DistanceSquared(m.Position, evalAim);
                if (aimDistSq <= snapSq && aimDistSq < bestSnapDistSq)
                {
                    bestSnapDistSq = aimDistSq;
                    snapEnemy = null;
                    snapMineIdx = i;
                    snapPos = m.Position;
                }
                if (aimDistSq < bestFallbackDistSq)
                {
                    bestFallbackDistSq = aimDistSq;
                    fallbackEnemy = null;
                    fallbackMineIdx = i;
                    fallbackPos = m.Position;
                }
            }

            if (snapEnemy != null || snapMineIdx >= 0)
            {
                anchorPos = snapPos;
                contactEnemy = snapEnemy;
                mineIndex = snapMineIdx;
                return true;
            }
            if (fallbackEnemy != null || fallbackMineIdx >= 0)
            {
                anchorPos = fallbackPos;
                contactEnemy = fallbackEnemy;
                mineIndex = fallbackMineIdx;
                return true;
            }
            return false;
        }

        Vector2 ResolveSmartDefaultDirection(
            Simulation sim,
            Unit caster,
            Vector2 anchorPos,
            Unit contactEnemy,
            int mineIdx)
        {
            var awayFromKira = caster != null
                ? Simulation.SafeDirection(caster.Position, anchorPos, Simulation.SafeForward(caster), out _)
                : Vector2.UnitX;
            if (sim == null || caster == null)
                return awayFromKira;

            bool isPropMine = mineIdx >= 0 && mineIdx < mines.Count && mines[mineIdx].Kind == KiraMineKind.Prop;
            float blastRad = isPropMine ? EffectivePropBlastRadius(caster) : BlastRadius;

            Unit primaryVictim = contactEnemy;
            if (primaryVictim == null && mineIdx >= 0 && mineIdx < mines.Count)
            {
                float bestEnemySq = float.PositiveInfinity;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    if (u.IsProtected || u.IsComboProtected) continue;
                    float reach = blastRad + u.HullRadius;
                    float dSq = Vector2.DistanceSquared(anchorPos, u.Position);
                    if (dSq <= reach * reach && dSq < bestEnemySq)
                    {
                        bestEnemySq = dSq;
                        primaryVictim = u;
                    }
                }
            }

            if (primaryVictim != null)
            {
                // Quick-tap assists only forward-cone armed pinball mines (never flips unexpectedly backward).
                float maxPinballDist = EffectiveKnockbackDist(caster) + PinballCollisionRadius + 75f;
                float maxPinballSq = maxPinballDist * maxPinballDist;
                int bestPinIdx = -1;
                float bestPinScore = float.PositiveInfinity;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (i == mineIdx) continue;
                    var m = mines[i];
                    if (m.IsLaunchedProjectile || m.ArmRemaining > 0f || m.Kind == KiraMineKind.None) continue;
                    var toMine = m.Position - primaryVictim.Position;
                    float dSq = toMine.LengthSquared();
                    if (dSq < 20f * 20f || dSq > maxPinballSq) continue;
                    var dir = toMine / MathF.Sqrt(dSq);
                    if (Vector2.Dot(dir, awayFromKira) < 0.35f) continue;
                    if (dSq < bestPinScore)
                    {
                        bestPinScore = dSq;
                        bestPinIdx = i;
                    }
                }
                if (bestPinIdx >= 0)
                    return Simulation.SafeDirection(primaryVictim.Position, mines[bestPinIdx].Position, awayFromKira, out _);

                if (contactEnemy == null)
                {
                    var throughEnemy = Simulation.SafeDirection(anchorPos, primaryVictim.Position, awayFromKira, out double enemyDist);
                    if (enemyDist > 16.0)
                        return throughEnemy;
                }
                return awayFromKira;
            }

            // Self Blast Jump: if Kira is inside his own Coin/AirBubble blast radius with no enemy inside, launch away/forward.
            if (!isPropMine && Vector2.Distance(caster.Position, anchorPos) <= BlastRadius + caster.HullRadius)
                return awayFromKira;

            // Only seek distant visible enemies when a hovering AirBubble is actually within Bubble Billiards reach.
            bool hasBubbleForBilliards = false;
            float billiardsReachSq = (BlastRadius + 60f) * (BlastRadius + 60f);
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m.Kind == KiraMineKind.AirBubble && !m.IsLaunchedProjectile
                    && (i == mineIdx || Vector2.DistanceSquared(anchorPos, m.Position) <= billiardsReachSq))
                {
                    hasBubbleForBilliards = true;
                    break;
                }
            }
            if (hasBubbleForBilliards)
            {
                float nearestEnemySq = float.PositiveInfinity;
                Vector2 nearestEnemyPos = default;
                float seekSq = (MaxDetonateRange * 0.65f) * (MaxDetonateRange * 0.65f);
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    float dSq = Vector2.DistanceSquared(anchorPos, u.Position);
                    if (dSq > 16f * 16f && dSq <= seekSq && dSq < nearestEnemySq)
                    {
                        nearestEnemySq = dSq;
                        nearestEnemyPos = u.Position;
                    }
                }
                if (nearestEnemySq < float.PositiveInfinity)
                    return Simulation.SafeDirection(anchorPos, nearestEnemyPos, awayFromKira, out _);
            }

            return awayFromKira;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            if (KiraT.Of(caster) is KiraT kiraT && kiraT.IsExecutionActive)
            {
                kiraT.TriggerManualBlast(sim, caster, target.Point);
                CooldownRemaining = 0f;
                return;
            }
            if (!TryFindBestAnchor(sim, caster, target.Point, out var anchorPos, out var contactEnemy, out int mineIdx))
                return;

            var smartDefaultDir = ResolveSmartDefaultDirection(sim, caster, anchorPos, contactEnemy, mineIdx);
            Vector2 blastDir;
            if (target.IsVector)
            {
                blastDir = Simulation.SafeForwardOr(new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle)), smartDefaultDir);
            }
            else
            {
                var toTarget = Simulation.SafeDirection(anchorPos, target.Point, smartDefaultDir, out double aimDist);
                blastDir = aimDist > AnchorSnapRadius ? toTarget : smartDefaultDir;
            }
            LastBlastDirection = blastDir;

            EmitCue(sim, caster, KiraCue.ThumbClick, caster.Position);
            if (KiraStandController.Of(caster) is KiraStandController standCtrl
                && !standCtrl.IsStandLockedByBtd(caster)
                && standCtrl.GetActiveStand(sim) is Unit stand)
            {
                KiraStandCore.Of(stand)?.SetAction(KiraStandAction.ThumbClick, 0.28f, anchorPos);
            }

            // Case A: Enemy with KiraContactBombModifier
            if (contactEnemy != null)
            {
                var mod = KiraContactBombModifier.Of(contactEnemy);
                int stacks = Math.Clamp(mod?.Stacks ?? 1, 1, KiraContactBombModifier.MaxStacks);
                if (sim.IsAuthority)
                    RemoveContactBombModifiers(contactEnemy);

                ExecuteContactBlast(sim, caster, contactEnemy, blastDir, isFinalStack: stacks <= 1, isCascadeFollowUp: false);
                if (stacks > 1)
                    QueueCascadeBlasts(contactEnemy.Id, (byte)(stacks - 1), ContactCascadeInterval, blastDir, isVacuumSecondBlast: false);
                return;
            }

            // Case B: KiraMine
            if (mineIdx < 0 || mineIdx >= mines.Count) return;
            var mine = mines[mineIdx];

            if (caster.HasTalent(KiraTalents.StrayCatVacuum)
                && mine.Kind == KiraMineKind.AirBubble
                && target.IsVector)
            {
                if (LaunchHoveringBubble(sim, caster, mine.Id, blastDir, KiraTalents.VacuumShotSpeed, vacuumMode: true))
                    EmitCue(sim, caster, KiraCue.BubbleVacuumLaunch, mine.Position);
                return;
            }

            mines.RemoveAt(mineIdx);
            bool isProp = mine.Kind == KiraMineKind.Prop;
            bool isUnarmedCoin = mine.Kind == KiraMineKind.Coin && mine.ArmRemaining > 0f;
            var minePos = mine.Position;

            EmitDirectionalCue(sim, caster, isProp ? KiraCue.PropDetonated : KiraCue.VectorExplosion, minePos, blastDir);
            if (isProp && mine.PropId >= 0)
                sim.BreakMapProp(mine.PropId);

            float radius = isProp ? EffectivePropBlastRadius(caster) : BlastRadius;
            float dmgMult = isProp ? EffectivePropDamageMultiplier(caster) : MineDamageMultiplier;
            DetonateExplosionArea(
                sim,
                caster,
                minePos,
                radius,
                dmgMult * caster.Intelligence,
                blastDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: !isUnarmedCoin);

            // Bubble Billiards: push other hovering AirBubble mines within BlastRadius + 60f along blastDir.
            float billiardReachSq = (BlastRadius + BubbleBilliardsExtraRadius) * (BlastRadius + BubbleBilliardsExtraRadius);
            float pushedSpeed = KiraE.Of(caster)?.PushedSpeed ?? DefaultPushedBubbleSpeed;
            for (int i = 0; i < mines.Count; i++)
            {
                var other = mines[i];
                if (other.Kind != KiraMineKind.AirBubble || other.IsLaunchedProjectile) continue;
                if (Vector2.DistanceSquared(other.Position, minePos) <= billiardReachSq)
                    LaunchHoveringBubble(sim, caster, other.Id, blastDir, pushedSpeed, vacuumMode: false);
            }

            // Vector Blast Jump on Kira (Coin & AirBubble only; zero damage to Kira).
            if (!isProp && Vector2.Distance(caster.Position, minePos) <= BlastRadius + caster.HullRadius)
            {
                if (!caster.IsAnchored
                    && !caster.IsComboAnchored
                    && !caster.IsRooted
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !sim.IsKnockbackBlocked(caster, caster))
                {
                    float jumpDist = EffectiveBlastJumpDist(caster);
                    float jumpDur = Math.Max(0.10f, jumpDist / Math.Max(200f, BlastJumpSpeed));
                    sim.ApplyKnockback(caster, caster, blastDir, jumpDist, jumpDur, BlastJumpHeight, isDirect: true, source: this);
                    EmitDirectionalCue(sim, caster, KiraCue.BlastJump, caster.Position, blastDir);

                    if (caster.HasTalent(KiraTalents.ReactiveTailoring))
                    {
                        if (KiraQ.Of(caster) is KiraQ q && q.CooldownRemaining > 0f)
                            q.CooldownRemaining = Math.Max(0f, q.CooldownRemaining - KiraTalents.BlastJumpQCooldownRefund);
                        if (sim.IsAuthority)
                        {
                            var stride = sim.ApplyModifier<KiraTailoredStrideModifier>(
                                caster, caster, KiraTalents.TailoredStrideDuration, isDirect: true);
                            if (stride != null)
                                stride.BonusPercent = KiraTalents.TailoredStrideSpeedPercent;
                        }
                    }
                }
            }
        }

        static void RemoveContactBombModifiers(Unit target)
        {
            if (target == null) return;
            for (int i = target.modifiers.Count - 1; i >= 0; i--)
            {
                if (target.modifiers[i] is KiraContactBombModifier)
                    target.modifiers.RemoveAt(i);
            }
        }

        void QueueCascadeBlasts(int victimId, byte remainingBlasts, float interval, Vector2 blastDir, bool isVacuumSecondBlast)
        {
            if (victimId < 0 || remainingBlasts == 0) return;
            for (int i = 0; i < pendingCascades.Count; i++)
            {
                if (pendingCascades[i].VictimId == victimId && pendingCascades[i].IsVacuumSecondBlast == isVacuumSecondBlast)
                {
                    pendingCascades[i] = new PendingCascadeBlast
                    {
                        VictimId = victimId,
                        RemainingBlasts = remainingBlasts,
                        IsVacuumSecondBlast = isVacuumSecondBlast,
                        Timer = interval,
                        BlastDir = blastDir,
                    };
                    return;
                }
            }
            if (pendingCascades.Count >= MaxPendingCascades)
                pendingCascades.RemoveAt(0);
            pendingCascades.Add(new PendingCascadeBlast
            {
                VictimId = victimId,
                RemainingBlasts = remainingBlasts,
                IsVacuumSecondBlast = isVacuumSecondBlast,
                Timer = interval,
                BlastDir = blastDir,
            });
        }

        void ExecuteContactBlast(
            Simulation sim,
            Unit caster,
            Unit victim,
            Vector2 blastDir,
            bool isFinalStack,
            bool isCascadeFollowUp)
        {
            if (sim == null || caster == null || victim == null || !victim.IsAlive) return;
            EmitDirectionalCue(
                sim,
                caster,
                isCascadeFollowUp ? KiraCue.ContactCascadeExplosion : KiraCue.VectorExplosion,
                victim.Position,
                blastDir);
            if (!sim.IsAuthority || !sim.CanHitEnemy(caster, victim, isDirect: true)) return;

            int lvl = EffectiveCombatLevel(caster);
            float raw = ContactDamageMultiplier * caster.Intelligence;
            var def = sim.ResolveDefense(
                victim,
                lvl,
                blastDir,
                victim.Position,
                canParry: false,
                out _,
                victim.Position,
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: true),
                attackerAbility: this,
                attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, victim, raw, isDirect: true);
            if (sim.WasHitCountered(caster, victim, dealt) || sim.WasHitIntercepted(caster, victim)) return;

            ApplyHeatMark(sim, caster, victim, isChainLink: false);
            RecordExplosionForBtd(sim, caster, victim);

            if (isFinalStack && victim.IsAlive && CanInterruptOrPushEnemy(sim, caster, victim, lvl, this))
            {
                if (MicroStunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(victim, caster, MicroStunDuration, isDirect: true);
                if (victim.IsAlive
                    && !victim.IsAnchored
                    && !victim.IsComboAnchored
                    && !sim.IsKnockbackBlocked(victim, caster))
                {
                    sim.ApplyKnockback(
                        victim,
                        caster,
                        blastDir,
                        EffectiveKnockbackDist(caster),
                        KnockbackDuration,
                        KnockbackHeight,
                        isDirect: true,
                        source: this);
                    if (victim.Knockback != null)
                        RegisterOrUpdatePinballState(victim.Id, chainCount: 1, refundsUsed: 0, blastDir);
                }
            }
        }

        void DetonateExplosionArea(
            Simulation sim,
            Unit caster,
            Vector2 center,
            float radius,
            float baseRawDamage,
            Vector2 blastDir,
            bool isChainLink,
            float chainMultiplier,
            bool applyKnockback,
            Ability sourceAbility = null)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var hitAbility = sourceAbility ?? this;
            int lvl = hitAbility.EffectiveCombatLevel(caster);
            float raw = baseRawDamage * chainMultiplier;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (enemy.IsProtected || enemy.IsComboProtected) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                var hitDir = Simulation.SafeForwardOr(blastDir, Simulation.SafeDirection(center, enemy.Position, Vector2.UnitX, out _));
                var def = sim.ResolveDefense(
                    enemy,
                    lvl,
                    hitDir,
                    center,
                    canParry: false,
                    out _,
                    enemy.Position,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, raw, magical: true),
                    attackerAbility: hitAbility,
                    attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (sim.WasHitCountered(caster, enemy, dealt) || sim.WasHitIntercepted(caster, enemy)) continue;

                ApplyHeatMark(sim, caster, enemy, isChainLink);
                RecordExplosionForBtd(sim, caster, enemy);

                if (applyKnockback && enemy.IsAlive && CanInterruptOrPushEnemy(sim, caster, enemy, lvl, this))
                {
                    if (MicroStunDuration > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, MicroStunDuration, isDirect: false);
                    if (enemy.IsAlive
                        && !enemy.IsAnchored
                        && !enemy.IsComboAnchored
                        && !sim.IsKnockbackBlocked(enemy, caster))
                    {
                        sim.ApplyKnockback(
                            enemy,
                            caster,
                            hitDir,
                            EffectiveKnockbackDist(caster),
                            KnockbackDuration,
                            KnockbackHeight,
                            isDirect: false,
                            source: hitAbility);
                        if (enemy.Knockback != null && !isChainLink)
                            RegisterOrUpdatePinballState(enemy.Id, chainCount: 1, refundsUsed: 0, hitDir);
                    }
                }
            }
        }

        internal static bool CanInterruptOrPushEnemy(Simulation sim, Unit caster, Unit enemy, int attackLevel, Ability sourceAbility)
        {
            if (enemy == null || !enemy.IsAlive) return false;
            if (enemy.IsProtected || enemy.IsComboProtected || enemy.IsComboAnchored || enemy.IsAnchored)
                return false;
            if (Simulation.IgnoresActiveStun(enemy) || ReactionCharmModifier.IsStunGuarded(enemy))
                return false;
            if (enemy.Casting != null && (enemy.Casting.IsComboFor(enemy) || enemy.Casting.IgnoresStunDuringCast(enemy)))
                return false;
            if (enemy.Dash != null)
            {
                if (Simulation.IsRootImmuneDash(enemy, enemy.Dash)) return false;
                Ability dashAb = enemy.Dash.AbilityIndex >= 0 && enemy.Dash.AbilityIndex < enemy.abilities.Count
                    ? enemy.abilities[enemy.Dash.AbilityIndex]
                    : null;
                if (dashAb != null && (dashAb.IsComboFor(enemy) || dashAb.IgnoresStunDuringDash(enemy, enemy.Dash)))
                    return false;
                int enemyDashLvl = Simulation.BoostLevelAgainst(enemy, caster, enemy.Dash.Params.Level, enemy.Dash.Params.LevelClampDelta, minLevel: 0);
                int myLvl = Simulation.BoostLevelAgainst(caster, enemy, attackLevel, 0, minLevel: 1);
                if (enemyDashLvl > myLvl) return false;
                if (dashAb != null && dashAb.DeflectsClashingAttacks(enemy, enemy.Dash) && enemyDashLvl >= myLvl)
                    return false;
            }
            if (sim != null && sim.IsSkillControlIntercepted(caster, enemy, sourceAbility))
                return false;
            return true;
        }

        internal void RegisterExternalPinballFlight(int victimId, Vector2 outDir) =>
            RegisterOrUpdatePinballState(victimId, chainCount: 1, refundsUsed: 0, outDir);

        void RegisterOrUpdatePinballState(int victimId, byte chainCount, byte refundsUsed, Vector2 outDir)
        {
            for (int i = 0; i < pinballStates.Count; i++)
            {
                if (pinballStates[i].VictimId == victimId)
                {
                    pinballStates[i] = new PinballChainState
                    {
                        VictimId = victimId,
                        ChainCount = chainCount,
                        RefundsUsed = refundsUsed,
                        Remaining = PinballWindowDuration,
                        OutDir = Simulation.SafeForwardOr(outDir, Vector2.UnitX),
                    };
                    return;
                }
            }
            if (pinballStates.Count >= MaxPinballStates)
                pinballStates.RemoveAt(0);
            pinballStates.Add(new PinballChainState
            {
                VictimId = victimId,
                ChainCount = chainCount,
                RefundsUsed = refundsUsed,
                Remaining = PinballWindowDuration,
                OutDir = Simulation.SafeForwardOr(outDir, Vector2.UnitX),
            });
        }

        // ── Physical Pinball Chain & Mine Ticking ───────────────────────────

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            float dt = Simulation.TickDt * caster.TimeScale;
            float projDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Projectile);

            StepPinballTimers(sim, dt);
            StepPendingCascades(sim, caster, dt);
            StepMines(sim, caster, dt, projDt);
            StepPinballCollisions(sim, caster);
        }

        void StepPinballTimers(Simulation sim, float dt)
        {
            for (int i = pinballStates.Count - 1; i >= 0; i--)
            {
                var st = pinballStates[i];
                var victim = sim.GetUnit(st.VictimId);
                st.Remaining -= dt;
                if (victim == null || !victim.IsAlive || st.Remaining <= 0f)
                {
                    pinballStates.RemoveAt(i);
                }
                else
                {
                    pinballStates[i] = st;
                }
            }
        }

        void StepPendingCascades(Simulation sim, Unit caster, float dt)
        {
            for (int i = pendingCascades.Count - 1; i >= 0; i--)
            {
                var c = pendingCascades[i];
                var victim = sim.GetUnit(c.VictimId);
                if (victim == null || !victim.IsAlive || !caster.IsAlive)
                {
                    pendingCascades.RemoveAt(i);
                    continue;
                }

                c.Timer -= dt;
                if (c.Timer > 1e-4f)
                {
                    pendingCascades[i] = c;
                    continue;
                }

                if (c.IsVacuumSecondBlast)
                {
                    pendingCascades.RemoveAt(i);
                    EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, victim.Position, c.BlastDir);
                    DetonateExplosionArea(
                        sim,
                        caster,
                        victim.Position,
                        BlastRadius,
                        MineDamageMultiplier * caster.Intelligence,
                        c.BlastDir,
                        isChainLink: true,
                        chainMultiplier: 1f,
                        applyKnockback: true);
                    continue;
                }

                c.RemainingBlasts--;
                bool final = c.RemainingBlasts == 0;
                ExecuteContactBlast(sim, caster, victim, c.BlastDir, isFinalStack: final, isCascadeFollowUp: true);
                if (final)
                {
                    pendingCascades.RemoveAt(i);
                }
                else
                {
                    c.Timer = ContactCascadeInterval;
                    pendingCascades[i] = c;
                }
            }
        }

        void StepMines(Simulation sim, Unit caster, float dt, float projDt)
        {
            float bubbleHitRadius = KiraE.Of(caster)?.BubbleRadius ?? DefaultBubbleHitRadius;
            float alertRadiusSq = CoinAlertRadius * CoinAlertRadius;

            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                m.Remaining -= m.IsLaunchedProjectile ? projDt : dt;
                if (m.ArmRemaining > 0f)
                    m.ArmRemaining = Math.Max(0f, m.ArmRemaining - dt);

                if (m.Kind == KiraMineKind.Prop)
                {
                    if (!sim.IsMapPropAvailable(m.PropId)
                        || (sim.TryGetMapPropInfo(m.PropId, out _, out var livePos, out _, out bool isAirborne)
                            && (isAirborne || Vector2.DistanceSquared(livePos, m.Position) > 40f * 40f)))
                    {
                        mines.RemoveAt(i);
                        continue;
                    }
                }

                if (m.IsLaunchedProjectile)
                {
                    var from = m.Position;
                    var desired = from + m.Velocity * projDt;
                    Vector2 safePos = desired;
                    bool hitWall = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, desired, out safePos);
                    var to = hitWall ? safePos : desired;
                    var flyDir = Simulation.SafeForwardOr(m.Velocity, Simulation.SafeForward(caster));

                    Unit hitEnemy = FindClosestEnemyAlongSegment(sim, caster, from, to, bubbleHitRadius);
                    if (m.IsVacuumShot)
                    {
                        if (hitEnemy != null)
                        {
                            mines.RemoveAt(i);
                            ResolveVacuumShotImpact(sim, caster, hitEnemy, flyDir);
                            continue;
                        }
                        if (hitWall || m.Remaining <= 0f)
                        {
                            mines.RemoveAt(i);
                            EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, to, flyDir);
                            DetonateExplosionArea(
                                sim,
                                caster,
                                to,
                                BlastRadius,
                                MineDamageMultiplier * caster.Intelligence,
                                flyDir,
                                isChainLink: false,
                                chainMultiplier: 1f,
                                applyKnockback: true);
                            continue;
                        }
                    }
                    else
                    {
                        if (hitEnemy != null || hitWall || m.Remaining <= 0f)
                        {
                            var blastCenter = hitEnemy != null ? hitEnemy.Position : to;
                            mines.RemoveAt(i);
                            EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, blastCenter, flyDir);
                            DetonateExplosionArea(
                                sim,
                                caster,
                                blastCenter,
                                BlastRadius,
                                MineDamageMultiplier * caster.Intelligence,
                                flyDir,
                                isChainLink: false,
                                chainMultiplier: 1f,
                                applyKnockback: true);
                            continue;
                        }
                    }

                    m.Position = to;
                    mines[i] = m;
                    continue;
                }

                if (m.Remaining <= 0f)
                {
                    mines.RemoveAt(i);
                    continue;
                }

                if (m.Kind == KiraMineKind.Coin && !m.AlertTriggered && m.ArmRemaining <= 0f)
                {
                    for (int uIdx = 0; uIdx < sim.Units.Count; uIdx++)
                    {
                        var u = sim.Units[uIdx];
                        if (!sim.CanHitEnemy(caster, u)) continue;
                        if (Vector2.DistanceSquared(m.Position, u.Position) <= alertRadiusSq)
                        {
                            m.AlertTriggered = true;
                            EmitCue(sim, caster, KiraCue.CoinAlert, m.Position);
                            break;
                        }
                    }
                }

                mines[i] = m;
            }
        }

        static Unit FindClosestEnemyAlongSegment(Simulation sim, Unit caster, Vector2 from, Vector2 to, float radius)
        {
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsProtected || u.IsComboProtected) continue;
                float reach = radius + u.HullRadius;
                if (Simulation.DistanceToSegment(u.Position, from, to) > reach) continue;
                float dSq = Vector2.DistanceSquared(from, u.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }

        void ResolveVacuumShotImpact(Simulation sim, Unit caster, Unit hitEnemy, Vector2 flyDir)
        {
            EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, hitEnemy.Position, flyDir);
            DetonateExplosionArea(
                sim,
                caster,
                hitEnemy.Position,
                BlastRadius,
                MineDamageMultiplier * caster.Intelligence,
                flyDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: false);

            if (!sim.IsAuthority || !hitEnemy.IsAlive) return;
            int lvl = EffectiveCombatLevel(caster);
            if (!CanInterruptOrPushEnemy(sim, caster, hitEnemy, lvl, this)) return;
            if (sim.IsKnockbackBlocked(hitEnemy, caster)) return;

            sim.ApplyKnockback(
                hitEnemy,
                caster,
                flyDir,
                KiraTalents.VacuumCarryDistance,
                KiraTalents.VacuumSecondBlastDelay,
                height: 65f,
                isDirect: true,
                source: this);
            if (hitEnemy.Knockback != null)
            {
                RegisterOrUpdatePinballState(hitEnemy.Id, chainCount: 1, refundsUsed: 0, flyDir);
                QueueCascadeBlasts(hitEnemy.Id, remainingBlasts: 1, KiraTalents.VacuumSecondBlastDelay, flyDir, isVacuumSecondBlast: true);
            }
        }

        void StepPinballCollisions(Simulation sim, Unit caster)
        {
            if (mines.Count == 0 || !caster.IsAlive) return;

            for (int uIdx = 0; uIdx < sim.Units.Count; uIdx++)
            {
                var u = sim.Units[uIdx];
                if (u.Knockback == null || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsProtected || u.IsComboProtected) continue;

                float hitReach = PinballCollisionRadius + u.HullRadius;
                float hitReachSq = hitReach * hitReach;
                Vector2 kbVec = u.Knockback.End - u.Knockback.Start;
                bool hasKbDir = kbVec.LengthSquared() > 1e-4f;
                Vector2 kbDir = hasKbDir ? Vector2.Normalize(kbVec) : default;

                int hitMineIdx = -1;
                float bestMineDistSq = float.PositiveInfinity;
                for (int mIdx = 0; mIdx < mines.Count; mIdx++)
                {
                    var m = mines[mIdx];
                    if (m.IsLaunchedProjectile || m.ArmRemaining > 0f) continue;
                    if (hasKbDir && Vector2.Dot(m.Position - u.Knockback.Start, kbDir) <= 0f) continue;
                    float dSq = Vector2.DistanceSquared(u.Position, m.Position);
                    if (dSq <= hitReachSq && dSq < bestMineDistSq)
                    {
                        bestMineDistSq = dSq;
                        hitMineIdx = mIdx;
                    }
                }
                if (hitMineIdx < 0) continue;

                var mine = mines[hitMineIdx];
                mines.RemoveAt(hitMineIdx);

                int stateIdx = -1;
                for (int s = 0; s < pinballStates.Count; s++)
                {
                    if (pinballStates[s].VictimId == u.Id)
                    {
                        stateIdx = s;
                        break;
                    }
                }

                byte prevChain = stateIdx >= 0 ? pinballStates[stateIdx].ChainCount : (byte)1;
                byte refundsUsed = stateIdx >= 0 ? pinballStates[stateIdx].RefundsUsed : (byte)0;
                Vector2 incomingDir = Simulation.SafeForwardOr(
                    u.Knockback.End - u.Knockback.Start,
                    stateIdx >= 0 ? pinballStates[stateIdx].OutDir : Simulation.SafeForward(caster));

                // Preserve forward vector momentum when striking the front hemisphere of a mine so lined-up mines chain forward.
                Vector2 radial = u.Position - mine.Position;
                float radialLen = radial.Length();
                Vector2 redirectDir = radialLen > 1e-3f && Vector2.Dot(radial, incomingDir) > 0.15f * radialLen
                    ? Simulation.SafeForwardOr(incomingDir + (radial / radialLen) * 0.55f, incomingDir)
                    : incomingDir;

                bool isProp = mine.Kind == KiraMineKind.Prop;
                if (isProp && mine.PropId >= 0)
                    sim.BreakMapProp(mine.PropId);

                EmitDirectionalCue(sim, caster, KiraCue.PinballChainExplosion, mine.Position, redirectDir);

                float chainMult = 1f + prevChain * EffectiveChainBonus(caster);
                float radius = isProp ? EffectivePropBlastRadius(caster) : BlastRadius;
                float dmgMult = isProp ? EffectivePropDamageMultiplier(caster) : MineDamageMultiplier;

                DetonateExplosionArea(
                    sim,
                    caster,
                    mine.Position,
                    radius,
                    dmgMult * caster.Intelligence,
                    redirectDir,
                    isChainLink: true,
                    chainMultiplier: chainMult,
                    applyKnockback: true);

                byte nextChain = (byte)Math.Min(byte.MaxValue, prevChain + 1);
                if (caster.HasTalent(KiraTalents.PerfectKillGeometry)
                    && refundsUsed < KiraTalents.MaxGeometryRefundsPerChain)
                {
                    refundsUsed++;
                    KiraW.Of(caster)?.RefundCharge(1, caster);
                    CooldownRemaining = 0f;
                }

                RegisterOrUpdatePinballState(u.Id, nextChain, refundsUsed, redirectDir);
                if (mines.Count == 0) break;
            }
        }

        // ── Fair Counterplay: Enemy Projectiles Shoot Down Coins & Bubbles ──

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null || mines.Count == 0) return;

            for (int pIdx = 0; pIdx < sim.Projectiles.Count; pIdx++)
            {
                var p = sim.Projectiles[pIdx];
                if (p == null || p.PendingEnd != null || p.Team == owner.Team) continue;
                if (!p.Params.HitUnits) continue;

                float hitR = MineShootDownRadius + p.EffectiveCollisionRadius;
                for (int mIdx = mines.Count - 1; mIdx >= 0; mIdx--)
                {
                    var m = mines[mIdx];
                    if (m.Kind != KiraMineKind.Coin && m.Kind != KiraMineKind.AirBubble) continue;
                    if (Simulation.DistanceToSegment(m.Position, p.From, p.Position) <= hitR)
                    {
                        var shotPos = m.Position;
                        mines.RemoveAt(mIdx);
                        EmitCue(sim, owner, KiraCue.MineShotDown, shotPos);
                    }
                }
                if (mines.Count == 0) break;
            }
        }

        // ── IPlacementLinkPreviewAbility ────────────────────────────────────

        public int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors)
        {
            if (caster == null || !caster.IsAlive || mines.Count == 0) return 0;
            int stationaryCount = 0;
            for (int i = 0; i < mines.Count; i++)
                if (!mines[i].IsLaunchedProjectile) stationaryCount++;

            bool willEvictFirst = mines.Count >= MaxMines && stationaryCount > 0;
            bool markedEvict = false;
            float linkR = EffectiveKnockbackDist(caster);
            int written = 0;

            for (int i = 0; i < mines.Count && written < anchors.Length; i++)
            {
                var m = mines[i];
                if (m.IsLaunchedProjectile) continue;
                bool evict = willEvictFirst && !markedEvict;
                if (evict) markedEvict = true;
                anchors[written++] = new PlacementLinkAnchor(
                    m.Position,
                    linkR,
                    willEvict: evict,
                    evictMarkerRadius: 56f,
                    minSpacingRadius: MinMineSpacing);
            }
            return written;
        }

        // ── Lifecycle & Deterministic Snapshot Serialization ────────────────

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            pendingCascades.Clear();
            pinballStates.Clear();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            mines.Clear();
            pendingCascades.Clear();
            pinballStates.Clear();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            mines.Count > 0 || nextMineId != 1 || pinballStates.Count > 0 || pendingCascades.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(nextMineId);
            w.Write((byte)mines.Count);
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                w.Write(m.Id);
                w.Write((byte)m.Kind);
                w.Write(m.Position.X);
                w.Write(m.Position.Y);
                w.Write(m.Velocity.X);
                w.Write(m.Velocity.Y);
                w.Write(m.Remaining);
                w.Write(m.ArmRemaining);
                w.Write(m.PropId);
                byte flags = 0;
                if (m.AlertTriggered) flags |= 1 << 0;
                if (m.IsLaunchedProjectile) flags |= 1 << 1;
                if (m.IsVacuumShot) flags |= 1 << 2;
                w.Write(flags);
            }

            w.Write((byte)pinballStates.Count);
            for (int i = 0; i < pinballStates.Count; i++)
            {
                var p = pinballStates[i];
                w.Write(p.VictimId);
                w.Write(p.ChainCount);
                w.Write(p.RefundsUsed);
                w.Write(p.Remaining);
                w.Write(p.OutDir.X);
                w.Write(p.OutDir.Y);
            }

            w.Write((byte)pendingCascades.Count);
            for (int i = 0; i < pendingCascades.Count; i++)
            {
                var c = pendingCascades[i];
                w.Write(c.VictimId);
                w.Write(c.RemainingBlasts);
                w.Write(c.IsVacuumSecondBlast);
                w.Write(c.Timer);
                w.Write(c.BlastDir.X);
                w.Write(c.BlastDir.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int nextId = r.ReadInt32();
            byte mineCount = r.ReadByte();
            if (nextId < 1 || mineCount > 16)
                throw new InvalidDataException("Bad KiraD mine header.");

            var nextMines = new List<KiraMine>(mineCount);
            for (int i = 0; i < mineCount; i++)
            {
                int id = r.ReadInt32();
                byte kind = r.ReadByte();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float vx = r.ReadSingle();
                float vy = r.ReadSingle();
                float rem = r.ReadSingle();
                float arm = r.ReadSingle();
                int propId = r.ReadInt32();
                byte flags = r.ReadByte();

                if (id < 1
                    || kind == 0 || kind > (byte)KiraMineKind.Prop
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(vx) || !float.IsFinite(vy)
                    || !float.IsFinite(rem) || rem < -1f || rem > 120f
                    || !(arm >= 0f && arm <= 30f)
                    || propId < -1 || propId > MapNavGrid.MaxProps + Simulation.MaxTemporaryDynamicProps
                    || (flags & ~0x07) != 0)
                    throw new InvalidDataException("Bad KiraD mine entry.");

                nextMines.Add(new KiraMine
                {
                    Id = id,
                    Kind = (KiraMineKind)kind,
                    Position = new Vector2(px, py),
                    Velocity = new Vector2(vx, vy),
                    Remaining = rem,
                    ArmRemaining = arm,
                    PropId = propId,
                    AlertTriggered = (flags & (1 << 0)) != 0,
                    IsLaunchedProjectile = (flags & (1 << 1)) != 0,
                    IsVacuumShot = (flags & (1 << 2)) != 0,
                });
            }

            byte pinCount = r.ReadByte();
            if (pinCount > MaxPinballStates)
                throw new InvalidDataException("Bad KiraD pinball count.");
            var nextPins = new List<PinballChainState>(pinCount);
            for (int i = 0; i < pinCount; i++)
            {
                int victimId = r.ReadInt32();
                byte chain = r.ReadByte();
                byte refunds = r.ReadByte();
                float rem = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                if (victimId < 0 || victimId >= sim.Units.Count
                    || refunds > KiraTalents.MaxGeometryRefundsPerChain + 2
                    || !float.IsFinite(rem) || rem < -1f || rem > 10f
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad KiraD pinball entry.");
                nextPins.Add(new PinballChainState
                {
                    VictimId = victimId,
                    ChainCount = chain,
                    RefundsUsed = refunds,
                    Remaining = rem,
                    OutDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX),
                });
            }

            byte cascCount = r.ReadByte();
            if (cascCount > MaxPendingCascades)
                throw new InvalidDataException("Bad KiraD cascade count.");
            var nextCasc = new List<PendingCascadeBlast>(cascCount);
            for (int i = 0; i < cascCount; i++)
            {
                int victimId = r.ReadInt32();
                byte remBlasts = r.ReadByte();
                bool isVac = r.ReadBoolean();
                float timer = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                if (victimId < 0 || victimId >= sim.Units.Count
                    || remBlasts == 0 || remBlasts > KiraContactBombModifier.MaxStacks
                    || !float.IsFinite(timer) || timer < -1f || timer > 5f
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad KiraD cascade entry.");
                nextCasc.Add(new PendingCascadeBlast
                {
                    VictimId = victimId,
                    RemainingBlasts = remBlasts,
                    IsVacuumSecondBlast = isVac,
                    Timer = timer,
                    BlastDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX),
                });
            }

            nextMineId = nextId;
            mines.Clear();
            mines.AddRange(nextMines);
            pinballStates.Clear();
            pinballStates.AddRange(nextPins);
            pendingCascades.Clear();
            pendingCascades.AddRange(nextCasc);
        }

        internal override void ResetSnapshotState()
        {
            nextMineId = 1;
            mines.Clear();
            pinballStates.Clear();
            pendingCascades.Clear();
        }
    }
}
