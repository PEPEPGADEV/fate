using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira D (kira_d — First Bomb: Vector Switch):
    /// Instant 0 s cast-while-moving vector trigger over planted Contact Bombs, Coins, Stray Cat Bubbles, and Mined Props.
    /// Stationary coins, hovering bubbles, and mined props never auto-detonate on proximity — they explode by manual D press.
    /// Mined props carried or launched by other heroes stay armed along their live path (manual D at any time), auto-detonate
    /// on hitting an enemy of Kira, and remain armed at their new landing spot on a miss.
    /// Manual D blasts striking an enemy within the post-launch chain window escalate chain bonus damage (+15% / +25%)
    /// and trigger chain talents, alongside Vector Blast Jump, Bubble Billiards, Stray Cat Vacuum, and shoot-down.
    /// </summary>
    public sealed class KiraD : Ability, IVectorBounceAbility, ISpatialBarrierAbility, IPlacementLinkPreviewAbility, ISlotHighlightAbility, IMapPropImpactListener
    {
        public const string Name = "kira_d";
        public const float MaxDetonateRange = 1600f;
        public const float MineShootDownRadius = 56f;
        public const float CoinAlertRadius = 140f;
        public const float BubbleBilliardsExtraRadius = 60f;
        public const float PinballWindowDuration = 1.50f;
        public const byte MaxManualChainStacks = 3;
        public const int DirectionalCueFlag = 0x4000;
        const float DefaultPushedBubbleSpeed = 1480f;
        const float DefaultPushedBubbleDistance = 920f;
        const float DefaultBubbleHitRadius = 74f;
        const int MaxPinballStates = 16;
        const int MaxPendingCascades = 16;
        const int MaxPendingMineChains = 16;

        struct PinballChainState
        {
            public int VictimId;
            public byte ChainCount;
            public float Remaining;
            public Vector2 OutDir;
        }

        struct PendingCascadeBlast
        {
            public int VictimId;
            public byte RemainingBlasts;
            public bool IsVacuumSecondBlast;
            public bool IsPureDamage;
            public float Timer;
            public Vector2 BlastDir;
        }

        struct PendingMineChain
        {
            public int MineId;
            public float Timer;
            public byte Depth;
            public Vector2 BlastDir;
        }

        public int CombatLevel { get; set; } = 1;
        public int MaxMines { get; set; } = 5;
        public float MinMineSpacing { get; set; } = 225f;
        public float VectorPreviewLength { get; set; } = 380f;
        public float AnchorSnapRadius { get; set; } = 280f;
        public float BlastRadius { get; set; } = 220f;
        public float PropBlastRadius { get; set; } = 275f;
        public float ContactDamageMultiplier { get; set; } = 1.15f;
        public float MineDamageMultiplier { get; set; } = 1.25f;
        public float PropDamageMultiplier { get; set; } = 1.65f;
        public float ChainBonusPercent { get; set; } = 15f;
        public float KnockbackDistance { get; set; } = 380f;
        public float KnockbackDuration { get; set; } = 0.42f;
        public float KnockbackHeight { get; set; } = 135f;
        public float BlastJumpDistance { get; set; } = 350f;
        public float BlastJumpSpeed { get; set; } = 1650f;
        public float BlastJumpHeight { get; set; } = 115f;
        public float BlastJumpCooldown { get; set; } = 5.5f;
        public float ContactCascadeInterval { get; set; } = 0.18f;
        public float PinballCollisionRadius { get; set; } = 95f;
        public float HeatMarkDuration { get; set; } = 6.0f;

        public float BlastJumpCooldownRemaining { get; internal set; }
        public bool CanBlastJump(Unit caster) => caster != null && BlastJumpCooldownRemaining <= Simulation.Epsilon && caster.Knockback == null;

        readonly List<KiraMine> mines = new List<KiraMine>(8);
        readonly List<PinballChainState> pinballStates = new List<PinballChainState>(4);
        readonly List<PendingCascadeBlast> pendingCascades = new List<PendingCascadeBlast>(4);
        readonly List<PendingMineChain> pendingMineChains = new List<PendingMineChain>(4);
        int nextMineId = 1;

        public IReadOnlyList<KiraMine> Mines => mines;
        public Vector2 LastBlastDirection { get; private set; } = Vector2.UnitX;

        public bool HasLaunchedAirBubble
        {
            get
            {
                for (int i = 0; i < mines.Count; i++)
                    if (mines[i].Kind == KiraMineKind.AirBubble && mines[i].IsLaunchedProjectile)
                        return true;
                return false;
            }
        }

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
                d.MinMineSpacing = Math.Max(40f, Kv1.Float(v, "min_mine_spacing", 225f));
                d.VectorPreviewLength = Math.Max(80f, Kv1.Float(v, "vector_preview_length", 380f));
                d.AnchorSnapRadius = Math.Max(40f, Kv1.Float(v, "anchor_snap_radius", 280f));
                d.BlastRadius = Math.Max(50f, Kv1.Float(v, "blast_radius", 220f));
                d.PropBlastRadius = Math.Max(50f, Kv1.Float(v, "prop_blast_radius", 275f));
                d.ContactDamageMultiplier = Kv1.Float(v, "contact_damage_multiplier", 1.15f);
                d.MineDamageMultiplier = Kv1.Float(v, "mine_damage_multiplier", 1.25f);
                d.PropDamageMultiplier = Kv1.Float(v, "prop_damage_multiplier", 1.65f);
                d.ChainBonusPercent = Kv1.Float(v, "chain_bonus_percent", 15f);
                d.KnockbackDistance = Kv1.Float(v, "knockback_distance", 380f);
                d.KnockbackDuration = Math.Max(0.05f, Kv1.Float(v, "knockback_duration", 0.42f));
                d.KnockbackHeight = Kv1.Float(v, "knockback_height", 135f);
                d.BlastJumpDistance = Kv1.Float(v, "blast_jump_distance", 350f);
                d.BlastJumpSpeed = Math.Max(200f, Kv1.Float(v, "blast_jump_speed", 1650f));
                d.BlastJumpHeight = Kv1.Float(v, "blast_jump_height", 115f);
                d.BlastJumpCooldown = Math.Max(0f, Kv1.Float(v, "blast_jump_cooldown", 5.5f));
                d.ContactCascadeInterval = Math.Max(0.04f, Kv1.Float(v, "contact_cascade_interval", 0.18f));
                d.PinballCollisionRadius = Math.Max(30f, Kv1.Float(v, "pinball_collision_radius", 95f));
                d.HeatMarkDuration = Math.Max(0.5f, Kv1.Float(v, "heat_mark_duration", 6.0f));
            }
            return d;
        }

        public int EffectiveMaxMines(Unit caster) =>
            Math.Clamp(
                MaxMines
                + (caster != null && caster.HasTalent(KiraTalents.BlastJumpShield) ? KiraTalents.BlastJumpExtraMaxMines : 0)
                + (caster != null && caster.HasTalent(KiraTalents.AlreadyTouched) ? KiraTalents.AlreadyTouchedExtraMaxMines : 0),
                1,
                16);

        public float EffectiveMinMineSpacing(Unit caster) =>
            caster != null && caster.HasTalent(KiraTalents.AlreadyTouched)
                ? KiraTalents.AlreadyTouchedMinMineSpacing
                : MinMineSpacing;

        public float EffectiveVectorDistance(Unit caster) => VectorPreviewLength;

        public float EffectiveKnockbackDist(Unit caster) => KnockbackDistance;

        public float EffectiveBlastJumpDist(Unit caster) =>
            BlastJumpDistance + (caster != null && caster.HasTalent(KiraTalents.BlastJumpShield) ? KiraTalents.BlastJumpBonusDistance : 0f);

        public float EffectivePropBlastRadius(Unit caster) => PropBlastRadius;

        public float EffectivePropDamageMultiplier(Unit caster) =>
            PropDamageMultiplier + (caster != null && caster.HasTalent(KiraTalents.Demolitionist) ? KiraTalents.DemolitionistBonusPropIntScale : 0f);

        public float EffectiveMineDamageMultiplier(Unit caster, KiraMineKind kind) => kind switch
        {
            KiraMineKind.Prop => EffectivePropDamageMultiplier(caster),
            KiraMineKind.SeveredHand => KiraTalents.SeveredHandMineDamageMultiplier,
            KiraMineKind.AirBubble => MineDamageMultiplier + (caster != null && caster.HasTalent(KiraTalents.CompressedAir) ? KiraTalents.CompressedAirBonusIntScale : 0f),
            _ => MineDamageMultiplier,
        };

        public float EffectiveChainBonus(Unit caster) => ChainBonusPercent * 0.01f;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostWeakCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => MaxDetonateRange;
        public override float AreaHint => BlastRadius;
        public override bool AimOnHudClick => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        internal override bool PreservesAirArcOnWallHit => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;
        public override bool EnablesProceduralMapClutter(Unit caster) => true;

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool IsToggleOn(Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool CanBypassCooldown(Unit caster) => KiraT.Of(caster)?.IsExecutionActive == true;
        public override bool AimOnHudClickFor(Unit caster) => KiraT.Of(caster)?.IsExecutionActive != true && base.AimOnHudClickFor(caster);

        public override (int current, int max) SlotCounter(Unit caster)
        {
            var t = KiraT.Of(caster);
            return t != null && t.IsExecutionActive ? (t.BlastsRemaining, t.EffectiveMaxBlasts) : (0, 0);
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
            if (!TryFindBestAnchor(evalSim, caster, aimPoint, out var anchorPos, out var contactEnemy, out var allyBombUnit, out int mineIdx))
            {
                if (caster != null && KiraAirShieldModifier.Of(caster) != null)
                {
                    firstHit = caster.Position;
                    var fallbackDir = Simulation.SafeForward(caster);
                    hitNormal = fallbackDir;
                    var outAirDir = bounceAngle.HasValue
                        ? Simulation.SafeForwardOr(new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value)), fallbackDir)
                        : fallbackDir;
                    secondEnd = firstHit + outAirDir * KiraTalents.AirShieldSelfLeapDistance;
                    return true;
                }
                firstHit = aimPoint;
                hitNormal = Vector2.UnitX;
                secondEnd = aimPoint;
                return false;
            }

            var victim = FindPrimaryVictimInBlast(evalSim, caster, anchorPos, contactEnemy, allyBombUnit, mineIdx);

            // Anchor the preview vector right on the enemy inside the blast so the player sees the exact launch trajectory.
            firstHit = victim != null ? victim.Position : anchorPos;
            var defaultDir = ResolveSmartDefaultDirection(evalSim, caster, anchorPos, contactEnemy, allyBombUnit, mineIdx);
            hitNormal = defaultDir;
            Vector2 outDir;
            if (bounceAngle.HasValue)
            {
                var rawDir = Simulation.SafeForwardOr(new Vector2(MathF.Cos(bounceAngle.Value), MathF.Sin(bounceAngle.Value)), defaultDir);
                outDir = victim != null ? ApplyShaVectorMagnet(evalSim, caster, victim.Position, rawDir) : rawDir;
            }
            else
            {
                outDir = defaultDir;
            }
            secondEnd = firstHit + outDir * EffectiveVectorDistance(caster);
            return true;
        }

        // ── Heat Mark & Contact Stacks (ZERO BurnModifier) ───

        public void ApplyHeatMark(Simulation sim, Unit caster, Unit victim, bool isChainLink = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || victim == null || !victim.IsAlive) return;
            sim.ApplyModifier<KiraHeatMarkModifier>(victim, caster, HeatMarkDuration, isDirect: false);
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
            float spacing = EffectiveMinMineSpacing(caster);
            float minSq = spacing * spacing - 1e-2f;
            for (int i = 0; i < mines.Count; i++)
            {
                if (mines[i].IsLaunchedProjectile || mines[i].Kind == KiraMineKind.SeveredHand) continue;
                if (Vector2.DistanceSquared(mines[i].Position, point) < minSq)
                    return false;
            }
            return true;
        }

        public int TryAddSeveredHandMine(Simulation sim, Unit caster, Vector2 pos)
        {
            if (!Simulation.IsFinite(pos)) return -1;
            var spawnPos = sim?.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(pos) : pos;
            if (mines.Count >= 16)
                mines.RemoveAt(0);
            int id = nextMineId++;
            if (nextMineId <= 0) nextMineId = 1;
            mines.Add(new KiraMine
            {
                Id = id,
                Kind = KiraMineKind.SeveredHand,
                Position = spawnPos,
                Velocity = Simulation.SafeForward(caster),
                Remaining = KiraTalents.SeveredHandMineDuration,
                ArmRemaining = 0.15f,
                PropId = -1,
                AlertTriggered = false,
                IsLaunchedProjectile = false,
                IsVacuumShot = false,
            });
            return id;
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
            else if (kind != KiraMineKind.SeveredHand && !isMoving && !CanPlaceMineAt(caster, pos))
            {
                pos = NudgeMinePosition(sim, caster, pos);
            }

            int cap = EffectiveMaxMines(caster);
            int standardCount = 0;
            for (int i = 0; i < mines.Count; i++)
                if (mines[i].Kind != KiraMineKind.SeveredHand) standardCount++;
            if (standardCount >= cap || mines.Count >= 16)
            {
                int evictIdx = -1;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (!mines[i].IsLaunchedProjectile && mines[i].Kind != KiraMineKind.SeveredHand)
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
            float spacing = EffectiveMinMineSpacing(caster);
            var fallbackDir = caster != null
                ? Simulation.SafeDirection(caster.Position, desired, Simulation.SafeForward(caster), out _)
                : Vector2.UnitX;
            var pos = desired;
            for (int iter = 0; iter < 4; iter++)
            {
                bool moved = false;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (mines[i].IsLaunchedProjectile || mines[i].Kind == KiraMineKind.SeveredHand) continue;
                    var delta = pos - mines[i].Position;
                    float distSq = delta.LengthSquared();
                    if (distSq < spacing * spacing - 1e-2f)
                    {
                        var dir = distSq > 1e-4f ? delta / MathF.Sqrt(distSq) : fallbackDir;
                        pos = mines[i].Position + dir * (spacing + 2f);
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
                EffectiveMineDamageMultiplier(caster, KiraMineKind.AirBubble) * caster.Intelligence,
                safeDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: false,
                sourceAbility: sourceAbility ?? KiraE.Of(caster) ?? (Ability)this);
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, impactPos);
        }

        // ── Anchor Search & Detonation Execution ────────────────────────────

        static Vector2 ResolveMinePosition(Simulation sim, in KiraMine mine)
        {
            if (mine.Kind == KiraMineKind.Prop && sim != null
                && sim.TryGetLiveMapPropPosition(mine.PropId, out var livePos, out _))
                return livePos;
            return mine.Position;
        }

        int FindPropMineIndex(int propId)
        {
            if (propId < 0) return -1;
            for (int i = 0; i < mines.Count; i++)
                if (mines[i].Kind == KiraMineKind.Prop && mines[i].PropId == propId)
                    return i;
            return -1;
        }

        void SyncPropMines(Simulation sim)
        {
            if (sim == null || mines.Count == 0) return;
            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                if (m.Kind != KiraMineKind.Prop) continue;
                if (!sim.TryGetLiveMapPropPosition(m.PropId, out var livePos, out _))
                {
                    mines.RemoveAt(i);
                    continue;
                }
                if (m.Position != livePos)
                {
                    m.Position = livePos;
                    mines[i] = m;
                }
            }
        }

        bool IsMineDetonatable(Simulation sim, Unit caster, in KiraMine mine)
        {
            if (mine.Kind == KiraMineKind.None || mine.IsVacuumShot) return false;
            if (mine.Kind == KiraMineKind.Prop && sim != null && !sim.IsMapPropIntact(mine.PropId))
                return false;
            var minePos = ResolveMinePosition(sim, mine);
            if (caster != null && Vector2.DistanceSquared(caster.Position, minePos) > MaxDetonateRange * MaxDetonateRange)
                return false;
            if (mine.Kind == KiraMineKind.Coin && mine.ArmRemaining > 0f)
            {
                if (!CanBlastJump(caster)) return false;
                float jumpReach = BlastRadius + caster.HullRadius;
                return Vector2.DistanceSquared(caster.Position, minePos) <= jumpReach * jumpReach;
            }
            return true;
        }

        public bool HasValidDetonationAnchor(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive) return false;
            if (KiraAirShieldModifier.Of(caster) != null)
                return true;
            for (int i = 0; i < mines.Count; i++)
            {
                if (IsMineDetonatable(sim, caster, mines[i]))
                    return true;
            }
            if (sim != null)
            {
                float maxSq = MaxDetonateRange * MaxDetonateRange;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (Vector2.DistanceSquared(caster.Position, u.Position) > maxSq) continue;
                    if (u.Team == caster.Team && u.IsAlive && KiraAllyBombModifier.Of(u, caster) != null)
                        return true;
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    if (KiraContactBombModifier.Of(u) != null)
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
            out Unit allyBombUnit,
            out int mineIndex)
        {
            anchorPos = default;
            contactEnemy = null;
            allyBombUnit = null;
            mineIndex = -1;
            if (caster == null || !caster.IsAlive) return false;

            var evalAim = Simulation.IsFinite(aimPoint) ? aimPoint : caster.Position;
            float maxRangeSq = MaxDetonateRange * MaxDetonateRange;
            float snapSq = AnchorSnapRadius * AnchorSnapRadius;

            float bestSnapDistSq = float.PositiveInfinity;
            Unit snapEnemy = null;
            Unit snapAlly = null;
            int snapMineIdx = -1;
            Vector2 snapPos = default;

            float bestFallbackDistSq = float.PositiveInfinity;
            Unit fallbackEnemy = null;
            Unit fallbackAlly = null;
            int fallbackMineIdx = -1;
            Vector2 fallbackPos = default;

            if (sim != null)
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (Vector2.DistanceSquared(caster.Position, u.Position) > maxRangeSq) continue;

                    bool isAllyBomb = u.Team == caster.Team && u.IsAlive && KiraAllyBombModifier.Of(u, caster) != null;
                    bool isContactEnemy = !isAllyBomb && sim.CanHitEnemy(caster, u) && sim.IsVisibleTo(u, caster) && KiraContactBombModifier.Of(u) != null;
                    if (!isAllyBomb && !isContactEnemy) continue;

                    float aimDistSq = Vector2.DistanceSquared(u.Position, evalAim);
                    if (aimDistSq <= snapSq && aimDistSq < bestSnapDistSq)
                    {
                        bestSnapDistSq = aimDistSq;
                        snapEnemy = isContactEnemy ? u : null;
                        snapAlly = isAllyBomb ? u : null;
                        snapMineIdx = -1;
                        snapPos = u.Position;
                    }
                    if (aimDistSq < bestFallbackDistSq)
                    {
                        bestFallbackDistSq = aimDistSq;
                        fallbackEnemy = isContactEnemy ? u : null;
                        fallbackAlly = isAllyBomb ? u : null;
                        fallbackMineIdx = -1;
                        fallbackPos = u.Position;
                    }
                }
            }

            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (!IsMineDetonatable(sim, caster, m)) continue;

                var mPos = ResolveMinePosition(sim, m);
                float aimDistSq = Vector2.DistanceSquared(mPos, evalAim);
                if (aimDistSq <= snapSq && aimDistSq < bestSnapDistSq)
                {
                    bestSnapDistSq = aimDistSq;
                    snapEnemy = null;
                    snapAlly = null;
                    snapMineIdx = i;
                    snapPos = mPos;
                }
                if (aimDistSq < bestFallbackDistSq)
                {
                    bestFallbackDistSq = aimDistSq;
                    fallbackEnemy = null;
                    fallbackAlly = null;
                    fallbackMineIdx = i;
                    fallbackPos = mPos;
                }
            }

            if (snapEnemy != null || snapAlly != null || snapMineIdx >= 0)
            {
                anchorPos = snapPos;
                contactEnemy = snapEnemy;
                allyBombUnit = snapAlly;
                mineIndex = snapMineIdx;
                return true;
            }
            if (fallbackEnemy != null || fallbackAlly != null || fallbackMineIdx >= 0)
            {
                anchorPos = fallbackPos;
                contactEnemy = fallbackEnemy;
                allyBombUnit = fallbackAlly;
                mineIndex = fallbackMineIdx;
                return true;
            }
            return false;
        }

        Unit FindPrimaryVictimInBlast(
            Simulation sim,
            Unit caster,
            Vector2 anchorPos,
            Unit contactEnemy,
            Unit allyBombUnit,
            int mineIdx)
        {
            if (contactEnemy != null) return contactEnemy;
            if (sim == null || caster == null) return null;

            float blastRad;
            if (allyBombUnit != null)
            {
                blastRad = KiraTalents.AlreadyTouchedAllyBombRadius;
            }
            else if (mineIdx >= 0 && mineIdx < mines.Count)
            {
                var mine = mines[mineIdx];
                if (mine.Kind == KiraMineKind.Coin && mine.ArmRemaining > 0f) return null;
                blastRad = mine.Kind == KiraMineKind.Prop ? EffectivePropBlastRadius(caster) : BlastRadius;
            }
            else
            {
                return null;
            }

            Unit primary = null;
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
                    primary = u;
                }
            }
            return primary;
        }

        static bool TryGetShaAssistTarget(
            Simulation sim,
            Unit caster,
            out Vector2 targetPos,
            out bool isAttacking,
            out bool isRecoilHop,
            out float blastRadius)
        {
            targetPos = default;
            isAttacking = false;
            isRecoilHop = false;
            blastRadius = 0f;
            if (sim == null || caster == null) return false;
            var kiraF = KiraF.Of(caster);
            var sha = kiraF?.GetActiveSha(sim);
            var shaAb = SheerHeartAttackAbility.Of(sha);
            if (sha == null || !sha.IsAlive || shaAb == null
                || shaAb.Stage == ShaStage.Idle || shaAb.Stage == ShaStage.Flipped)
                return false;

            isAttacking = shaAb.IsAttackingStage;
            isRecoilHop = shaAb.Stage == ShaStage.RecoilHop;
            blastRadius = kiraF.BlastRadius;
            targetPos = (isAttacking || shaAb.Stage == ShaStage.DeployHop) ? shaAb.LandPosition : sha.Position;
            return true;
        }

        Vector2 ApplyShaVectorMagnet(Simulation sim, Unit caster, Vector2 victimPos, Vector2 rawDir)
        {
            const float ShaMagnetMinDot = 0.94f; // ~20 deg half-angle magnetic lock onto SHA / locked blast zone
            if (!TryGetShaAssistTarget(sim, caster, out var shaPos, out bool isAttacking, out _, out float shaBlastRad))
                return rawDir;
            var toSha = shaPos - victimPos;
            float dSq = toSha.LengthSquared();
            float maxDist = EffectiveKnockbackDist(caster) + (isAttacking ? shaBlastRad * 0.85f : 240f);
            if (dSq < 35f * 35f || dSq > maxDist * maxDist)
                return rawDir;
            var dirToSha = toSha / MathF.Sqrt(dSq);
            return Vector2.Dot(rawDir, dirToSha) >= ShaMagnetMinDot ? dirToSha : rawDir;
        }

        Vector2 ResolveSmartDefaultDirection(
            Simulation sim,
            Unit caster,
            Vector2 anchorPos,
            Unit contactEnemy,
            Unit allyBombUnit,
            int mineIdx,
            bool isSelfCast = false)
        {
            var awayFromKira = caster != null
                ? Simulation.SafeDirection(caster.Position, anchorPos, Simulation.SafeForward(caster), out _)
                : Vector2.UnitX;
            if (sim == null || caster == null)
                return awayFromKira;

            bool isPropMine = mineIdx >= 0 && mineIdx < mines.Count && mines[mineIdx].Kind == KiraMineKind.Prop;

            // Alt+D (Self-Cast) on Kira's own nearby Coin/AirBubble always blast-jumps forward along Kira's facing/movement
            // direction instead of flipping backward toward a coin behind him.
            if (isSelfCast && mineIdx >= 0 && mineIdx < mines.Count && !isPropMine
                && Vector2.Distance(caster.Position, anchorPos) <= BlastRadius + caster.HullRadius)
            {
                return Simulation.SafeForward(caster);
            }

            Unit primaryVictim = FindPrimaryVictimInBlast(sim, caster, anchorPos, contactEnemy, allyBombUnit, mineIdx);

            if (primaryVictim != null)
            {
                // 1. Highest priority quick-tap: toss enemy directly into an actively attacking SHA's locked blast zone (360 deg).
                bool hasSha = TryGetShaAssistTarget(sim, caster, out var shaTargetPos, out bool shaAttacking, out bool shaRecoil, out float shaBlastRad);
                if (hasSha && shaAttacking)
                {
                    var toSha = shaTargetPos - primaryVictim.Position;
                    float dSq = toSha.LengthSquared();
                    float maxShaDist = EffectiveKnockbackDist(caster) + shaBlastRad * 0.80f;
                    if (dSq >= 45f * 45f && dSq <= maxShaDist * maxShaDist)
                        return toSha / MathF.Sqrt(dSq);
                }

                // 2. Quick-tap assists forward-cone armed pinball mines (never flips unexpectedly backward).
                float maxPinballDist = EffectiveKnockbackDist(caster) + PinballCollisionRadius + 75f;
                float maxPinballSq = maxPinballDist * maxPinballDist;
                int bestPinIdx = -1;
                float bestPinScore = float.PositiveInfinity;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (i == mineIdx) continue;
                    var m = mines[i];
                    if (m.IsLaunchedProjectile || m.ArmRemaining > 0f || m.Kind == KiraMineKind.None) continue;
                    var toMine = ResolveMinePosition(sim, m) - primaryVictim.Position;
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
                    return Simulation.SafeDirection(primaryVictim.Position, ResolveMinePosition(sim, mines[bestPinIdx]), awayFromKira, out _);

                // 3. Active chasing/deploying SHA within reach (360 deg — SHA deploys from Kira's hand so it is often between Kira and the enemy).
                if (hasSha && !shaAttacking && !shaRecoil)
                {
                    var toSha = shaTargetPos - primaryVictim.Position;
                    float dSq = toSha.LengthSquared();
                    float maxShaDist = EffectiveKnockbackDist(caster) + 220f;
                    if (dSq >= 45f * 45f && dSq <= maxShaDist * maxShaDist)
                        return toSha / MathF.Sqrt(dSq);
                }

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

            bool isSelfCast = !target.IsVector && Vector2.DistanceSquared(target.Point, caster.Position) <= 1f;
            if (isSelfCast && KiraAirShieldModifier.Of(caster) != null)
            {
                EmitCue(sim, caster, KiraCue.ThumbClick, caster.Position);
                KiraE.Of(caster)?.TryDetonateAirShield(sim, caster, Simulation.SafeForward(caster));
                return;
            }

            if (!TryFindBestAnchor(sim, caster, target.Point, out var anchorPos, out var contactEnemy, out var allyBombUnit, out int mineIdx))
            {
                if (KiraAirShieldModifier.Of(caster) != null)
                {
                    var airDir = target.IsVector
                        ? Simulation.SafeForwardOr(new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle)), Simulation.SafeForward(caster))
                        : Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out _);
                    EmitCue(sim, caster, KiraCue.ThumbClick, caster.Position);
                    KiraE.Of(caster)?.TryDetonateAirShield(sim, caster, airDir);
                }
                return;
            }

            var primaryVictim = FindPrimaryVictimInBlast(sim, caster, anchorPos, contactEnemy, allyBombUnit, mineIdx);
            var smartDefaultDir = ResolveSmartDefaultDirection(sim, caster, anchorPos, contactEnemy, allyBombUnit, mineIdx, isSelfCast);
            Vector2 blastDir;
            if (target.IsVector)
            {
                var rawDir = Simulation.SafeForwardOr(new Vector2(MathF.Cos(target.Angle), MathF.Sin(target.Angle)), smartDefaultDir);
                blastDir = primaryVictim != null ? ApplyShaVectorMagnet(sim, caster, primaryVictim.Position, rawDir) : rawDir;
            }
            else
            {
                var aimOrigin = primaryVictim != null ? primaryVictim.Position : anchorPos;
                var toTarget = Simulation.SafeDirection(aimOrigin, target.Point, smartDefaultDir, out double aimDist);
                double anchorDist = Vector2.Distance(anchorPos, target.Point);
                if (anchorDist > AnchorSnapRadius && aimDist > 16.0)
                    blastDir = primaryVictim != null ? ApplyShaVectorMagnet(sim, caster, primaryVictim.Position, toTarget) : toTarget;
                else
                    blastDir = smartDefaultDir;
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
                bool pureThreeStack = stacks >= KiraContactBombModifier.MaxStacks && caster.HasTalent(KiraTalents.AlreadyTouched);
                if (sim.IsAuthority)
                    RemoveContactBombModifiers(contactEnemy);

                ExecuteContactBlast(sim, caster, contactEnemy, blastDir, isFinalStack: stacks <= 1, isCascadeFollowUp: false, isPureDamage: pureThreeStack);
                if (stacks > 1)
                    QueueCascadeBlasts(contactEnemy.Id, (byte)(stacks - 1), ContactCascadeInterval, blastDir, isVacuumSecondBlast: false, isPureDamage: pureThreeStack);
                return;
            }

            // Case B: Live bomb planted on allied Hero or Kira's own Master (Red 13: AlreadyTouched)
            if (allyBombUnit != null)
            {
                DetonateAllyBomb(sim, caster, allyBombUnit, blastDir);
                return;
            }

            // Case C: KiraMine
            if (mineIdx < 0 || mineIdx >= mines.Count) return;
            var mine = mines[mineIdx];
            mines.RemoveAt(mineIdx);
            bool isProp = mine.Kind == KiraMineKind.Prop;
            bool isUnarmedCoin = mine.Kind == KiraMineKind.Coin && mine.ArmRemaining > 0f;
            var minePos = ResolveMinePosition(sim, mine);

            if (isProp)
            {
                DetonatePropMine(sim, caster, mine, minePos, blastDir, allowManualChain: true, chainDepth: 0);
                return;
            }

            float radius = BlastRadius;
            float dmgMult = EffectiveMineDamageMultiplier(caster, mine.Kind);
            bool hasChainedVictim = !isUnarmedCoin && HasChainedEnemyInRadius(sim, caster, minePos, radius);
            int detCue = hasChainedVictim ? KiraCue.PinballChainExplosion : KiraCue.VectorExplosion;

            EmitDirectionalCue(sim, caster, detCue, minePos, blastDir);

            // Unarmed coins inside self-reach only permit emergency Blast Jump (zero enemy damage / push / bubble kick).
            if (!isUnarmedCoin)
            {
                DetonateExplosionArea(
                    sim,
                    caster,
                    minePos,
                    radius,
                    dmgMult * caster.Intelligence,
                    blastDir,
                    isChainLink: false,
                    chainMultiplier: 1f,
                    applyKnockback: true,
                    allowManualChain: true);
                KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, minePos);
                PushHoveringBubblesFromBlast(sim, caster, minePos, blastDir);
                QueueAdjacentMineChains(sim, caster, minePos, radius, blastDir, nextDepth: 1);
            }

            // Vector Blast Jump on Kira (Coin & AirBubble only; zero damage to Kira; gated by BlastJumpCooldown).
            if (mine.Kind != KiraMineKind.SeveredHand
                && CanBlastJump(caster)
                && Vector2.Distance(caster.Position, minePos) <= BlastRadius + caster.HullRadius)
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
                    BlastJumpCooldownRemaining = sim.Wtf ? 0f : BlastJumpCooldown * caster.CooldownMultiplier;
                    EmitDirectionalCue(sim, caster, KiraCue.BlastJump, caster.Position, blastDir);

                    if (sim.IsAuthority && caster.HasTalent(KiraTalents.BlastJumpShield))
                    {
                        int defLvl = Simulation.BoostDefenseLevel(caster, KiraTalents.BlastJumpShieldLevel);
                        if (defLvl > 0)
                            sim.ApplyDefense(caster, caster, defLvl, jumpDur + KiraTalents.BlastJumpShieldExtraDuration, 360f, ParryKind.None, source: this);
                    }
                }
            }
        }

        void DetonateAllyBomb(Simulation sim, Unit caster, Unit allyUnit, Vector2 blastDir)
        {
            if (sim.IsAuthority)
            {
                for (int i = allyUnit.modifiers.Count - 1; i >= 0; i--)
                    if (allyUnit.modifiers[i] is KiraAllyBombModifier m && m.Caster == caster)
                        allyUnit.modifiers.RemoveAt(i);
            }

            var blastPos = allyUnit.Position;
            float radius = KiraTalents.AlreadyTouchedAllyBombRadius;
            EmitDirectionalCue(sim, caster, KiraCue.AllyBombDetonate, blastPos, blastDir);

            DetonateExplosionArea(
                sim,
                caster,
                blastPos,
                radius,
                KiraTalents.AlreadyTouchedAllyBombDamageMult * caster.Intelligence,
                blastDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: true,
                allowManualChain: true);

            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);
            PushHoveringBubblesFromBlast(sim, caster, blastPos, blastDir);
            QueueAdjacentMineChains(sim, caster, blastPos, radius, blastDir, nextDepth: 1);
        }

        void DetonatePropMine(Simulation sim, Unit caster, in KiraMine mine, Vector2 blastPos, Vector2 blastDir, bool allowManualChain, byte chainDepth = 0)
        {
            float radius = EffectivePropBlastRadius(caster);
            float dmgMult = EffectivePropDamageMultiplier(caster);

            EmitDirectionalCue(sim, caster, KiraCue.PropDetonated, blastPos, blastDir);
            if (mine.PropId >= 0)
                sim.BreakMapProp(mine.PropId);

            DetonateExplosionArea(
                sim,
                caster,
                blastPos,
                radius,
                dmgMult * caster.Intelligence,
                blastDir,
                isChainLink: chainDepth > 0,
                chainMultiplier: chainDepth > 0 ? 1f + Math.Min(chainDepth, (byte)3) * EffectiveChainBonus(caster) : 1f,
                applyKnockback: true,
                allowManualChain: allowManualChain);

            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);
            PushHoveringBubblesFromBlast(sim, caster, blastPos, blastDir);
            QueueAdjacentMineChains(sim, caster, blastPos, radius, blastDir, (byte)(chainDepth + 1));
        }

        void PushHoveringBubblesFromBlast(Simulation sim, Unit caster, Vector2 center, Vector2 blastDir)
        {
            // Bubble Billiards: push other hovering AirBubble mines within BlastRadius + 60f along blastDir.
            // With Yellow 9 (StrayCatVacuum), pushed bubbles launch as fast Vacuum Shots instead of normal billiard shots.
            float billiardReachSq = (BlastRadius + BubbleBilliardsExtraRadius) * (BlastRadius + BubbleBilliardsExtraRadius);
            bool vacuum = caster != null && caster.HasTalent(KiraTalents.StrayCatVacuum);
            float pushedSpeed = vacuum ? KiraTalents.VacuumShotSpeed : (KiraE.Of(caster)?.PushedSpeed ?? DefaultPushedBubbleSpeed);
            float maxDist = vacuum ? KiraTalents.VacuumShotDistance : -1f;
            for (int i = 0; i < mines.Count; i++)
            {
                var other = mines[i];
                if (other.Kind != KiraMineKind.AirBubble || other.IsLaunchedProjectile) continue;
                if (Vector2.DistanceSquared(other.Position, center) <= billiardReachSq)
                {
                    if (LaunchHoveringBubble(sim, caster, other.Id, blastDir, pushedSpeed, vacuumMode: vacuum, maxDistance: maxDist) && vacuum)
                        EmitDirectionalCue(sim, caster, KiraCue.BubbleVacuumLaunch, other.Position, blastDir);
                }
            }
        }

        void QueueAdjacentMineChains(Simulation sim, Unit caster, Vector2 center, float blastRadius, Vector2 blastDir, byte nextDepth)
        {
            if (sim == null || caster == null || !caster.HasTalent(KiraTalents.AlreadyTouched)) return;
            if (nextDepth > KiraTalents.AlreadyTouchedMaxChainDepth || mines.Count == 0) return;

            float reach = blastRadius + 55f;
            float reachSq = reach * reach;
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m.IsLaunchedProjectile || m.Kind == KiraMineKind.None) continue;
                if (m.Kind == KiraMineKind.Coin && m.ArmRemaining > 0f) continue;
                var mPos = ResolveMinePosition(sim, m);
                if (Vector2.DistanceSquared(center, mPos) > reachSq) continue;
                if (IsMineQueuedForChain(m.Id)) continue;
                if (pendingMineChains.Count >= MaxPendingMineChains) break;
                pendingMineChains.Add(new PendingMineChain
                {
                    MineId = m.Id,
                    Timer = KiraTalents.AlreadyTouchedChainDelay,
                    Depth = nextDepth,
                    BlastDir = Simulation.SafeDirection(center, mPos, blastDir, out _),
                });
            }
        }

        bool IsMineQueuedForChain(int mineId)
        {
            for (int i = 0; i < pendingMineChains.Count; i++)
                if (pendingMineChains[i].MineId == mineId)
                    return true;
            return false;
        }

        public int DetonateMinesInRadius(
            Simulation sim,
            Unit caster,
            Vector2 center,
            float radius,
            Vector2 fallbackDir,
            bool applyKnockback = false,
            Ability sourceAbility = null)
        {
            if (sim == null || caster == null || mines.Count == 0) return 0;
            float reach = radius + 45f;
            float reachSq = reach * reach;
            int detonated = 0;
            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                if (m.IsLaunchedProjectile || m.Kind == KiraMineKind.None) continue;
                var mPos = ResolveMinePosition(sim, m);
                if (Vector2.DistanceSquared(center, mPos) > reachSq) continue;

                mines.RemoveAt(i);
                detonated++;
                var dir = Simulation.SafeDirection(center, mPos, fallbackDir, out _);
                if (m.Kind == KiraMineKind.Prop)
                {
                    DetonatePropMine(sim, caster, m, mPos, dir, allowManualChain: true, chainDepth: 1);
                }
                else
                {
                    float dmgMult = EffectiveMineDamageMultiplier(caster, m.Kind);
                    EmitDirectionalCue(sim, caster, KiraCue.PinballChainExplosion, mPos, dir);
                    DetonateExplosionArea(
                        sim,
                        caster,
                        mPos,
                        BlastRadius,
                        dmgMult * caster.Intelligence,
                        dir,
                        isChainLink: true,
                        chainMultiplier: 1f,
                        applyKnockback: applyKnockback,
                        sourceAbility: sourceAbility ?? this,
                        allowManualChain: true);
                    KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, mPos);
                    PushHoveringBubblesFromBlast(sim, caster, mPos, dir);
                    QueueAdjacentMineChains(sim, caster, mPos, BlastRadius, dir, nextDepth: 1);
                }
            }
            return detonated;
        }

        void IMapPropImpactListener.OnMapPropUnitImpact(
            Simulation sim,
            Unit owner,
            int propId,
            Unit hitTarget,
            Vector2 impactPos,
            Vector2 travelDir)
        {
            if (sim == null || owner == null || !owner.IsAlive || propId < 0 || hitTarget == null)
                return;
            if (hitTarget.Kind == UnitKind.Ward || !owner.IsSkillOpponent(hitTarget))
                return;
            if (hitTarget.IsAlive && (!sim.CanAffect(owner, hitTarget, isDirect: false) || hitTarget.IsProtected || hitTarget.IsComboProtected))
                return;

            int mineIdx = FindPropMineIndex(propId);
            if (mineIdx < 0) return;

            var mine = mines[mineIdx];
            mines.RemoveAt(mineIdx);

            var blastPos = Simulation.IsFinite(impactPos) ? impactPos : ResolveMinePosition(sim, mine);
            var fallbackDir = Simulation.SafeDirection(owner.Position, blastPos, Simulation.SafeForward(owner), out _);
            var blastDir = Simulation.SafeForwardOr(travelDir, fallbackDir);

            DetonatePropMine(sim, owner, mine, blastPos, blastDir, allowManualChain: true);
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

        void QueueCascadeBlasts(int victimId, byte remainingBlasts, float interval, Vector2 blastDir, bool isVacuumSecondBlast, bool isPureDamage = false)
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
                        IsPureDamage = isPureDamage,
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
                IsPureDamage = isPureDamage,
                Timer = interval,
                BlastDir = blastDir,
            });
        }

        void TryApplyAlreadyTouchedExecute(Simulation sim, Unit caster, Unit enemy)
        {
            if (sim == null || !sim.IsAuthority || caster == null || enemy == null || !enemy.IsAlive) return;
            if (!caster.HasTalent(KiraTalents.AlreadyTouched)) return;
            if (enemy.Kind != UnitKind.Hero || enemy.IsProtected || enemy.IsComboProtected) return;
            if (!(enemy.MaxHealth > 0f)) return;
            if (enemy.Health > enemy.MaxHealth * KiraTalents.AlreadyTouchedExecuteThresholdFraction) return;

            float execDmg = enemy.Health + enemy.Barrier + 1f;
            sim.ApplyDamage(caster, enemy, execDmg, preResistanceAmount: execDmg, isDirect: false);
            EmitCue(sim, caster, KiraCue.VaporizeExecute, enemy.Position);
        }

        void ExecuteContactBlast(
            Simulation sim,
            Unit caster,
            Unit victim,
            Vector2 blastDir,
            bool isFinalStack,
            bool isCascadeFollowUp,
            bool isPureDamage = false)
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
                blockedDamage: sim.EstimateHitDamage(caster, victim, raw, magical: !isPureDamage),
                attackerAbility: this,
                attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = isPureDamage
                ? sim.ApplyDamage(caster, victim, raw, preResistanceAmount: raw, isDirect: true)
                : sim.ApplyMagicalDamage(caster, victim, raw, isDirect: true);
            if (sim.WasHitCountered(caster, victim, dealt) || sim.WasHitIntercepted(caster, victim)) return;

            ApplyHeatMark(sim, caster, victim, isChainLink: false);
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, victim.Position);
            TryApplyAlreadyTouchedExecute(sim, caster, victim);

            if (isFinalStack && victim.IsAlive && TryLaunchEnemyFromBlast(
                sim,
                caster,
                victim,
                lvl,
                blastDir,
                EffectiveKnockbackDist(caster),
                KnockbackDuration,
                KnockbackHeight,
                isDirect: true,
                sourceAbility: this))
            {
                RegisterOrUpdatePinballState(victim.Id, chainCount: 1, blastDir);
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
            Ability sourceAbility = null,
            bool allowManualChain = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            var hitAbility = sourceAbility ?? this;
            int lvl = hitAbility.EffectiveCombatLevel(caster);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (enemy.IsProtected || enemy.IsComboProtected) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                int pinIdx = allowManualChain ? FindPinballStateIndex(enemy.Id) : -1;
                bool manualChainHit = pinIdx >= 0;
                byte prevChain = manualChainHit ? Math.Min(MaxManualChainStacks, pinballStates[pinIdx].ChainCount) : (byte)0;
                bool effectiveChainLink = isChainLink || manualChainHit;
                float effectiveMult = manualChainHit
                    ? (1f + prevChain * EffectiveChainBonus(caster))
                    : chainMultiplier;
                float raw = baseRawDamage * effectiveMult;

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

                ApplyHeatMark(sim, caster, enemy, effectiveChainLink);
                TryApplyAlreadyTouchedExecute(sim, caster, enemy);

                if (applyKnockback && enemy.IsAlive && TryLaunchEnemyFromBlast(
                    sim,
                    caster,
                    enemy,
                    lvl,
                    hitDir,
                    EffectiveKnockbackDist(caster),
                    KnockbackDuration,
                    KnockbackHeight,
                    isDirect: false,
                    sourceAbility: hitAbility))
                {
                    if (manualChainHit)
                    {
                        byte nextChain = (byte)Math.Min(MaxManualChainStacks, prevChain + 1);
                        RegisterOrUpdatePinballState(enemy.Id, nextChain, hitDir);
                    }
                    else if (!isChainLink)
                    {
                        RegisterOrUpdatePinballState(enemy.Id, chainCount: 1, hitDir);
                    }
                }
            }
        }

        int FindPinballStateIndex(int victimId)
        {
            for (int i = 0; i < pinballStates.Count; i++)
                if (pinballStates[i].VictimId == victimId)
                    return i;
            return -1;
        }

        bool HasChainedEnemyInRadius(Simulation sim, Unit caster, Vector2 center, float radius)
        {
            if (sim == null || caster == null || pinballStates.Count == 0) return false;
            for (int i = 0; i < pinballStates.Count; i++)
            {
                var u = sim.GetUnit(pinballStates[i].VictimId);
                if (u == null || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (u.IsProtected || u.IsComboProtected) continue;
                float reach = radius + u.HullRadius;
                if (Vector2.DistanceSquared(center, u.Position) <= reach * reach)
                    return true;
            }
            return false;
        }

        static RootModifier FindRootFromCaster(Unit unit, Unit caster)
        {
            if (unit == null || caster == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is RootModifier r && r.Caster == caster)
                    return r;
            return null;
        }

        bool TryLaunchEnemyFromBlast(
            Simulation sim,
            Unit caster,
            Unit enemy,
            int attackLevel,
            Vector2 dir,
            float dist,
            float duration,
            float height,
            bool isDirect,
            Ability sourceAbility)
        {
            if (sim == null || !sim.IsAuthority || caster == null || enemy == null || !enemy.IsAlive || !(duration > 0f))
                return false;
            if (!CanInterruptOrPushEnemy(sim, caster, enemy, attackLevel, sourceAbility))
                return false;
            if (enemy.IsAnchored || enemy.IsComboAnchored || sim.IsKnockbackBlocked(enemy, caster))
                return false;

            var existingRoot = FindRootFromCaster(enemy, caster);
            bool hadRoot = existingRoot != null;
            float prevRemaining = hadRoot ? existingRoot.Remaining : 0f;

            // Block walking and stop dashes during explosion flight without stunning (like Hei's web trap / Bruno's root).
            // Apply before ApplyKnockback so any stoppable in-flight dash ends and settles cleanly before the launch arc begins.
            var root = sim.ApplyModifier<RootModifier>(enemy, caster, duration, isDirect: isDirect);
            if (!enemy.IsAlive)
                return false;

            sim.ApplyKnockback(
                enemy,
                caster,
                dir,
                dist,
                duration,
                height,
                isDirect: isDirect,
                source: sourceAbility);

            if (enemy.Knockback == null)
            {
                if (root != null)
                {
                    if (!hadRoot) enemy.modifiers.Remove(root);
                    else root.Remaining = prevRemaining;
                }
                return false;
            }

            return true;
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null) return;
            var root = FindRootFromCaster(target, caster);
            if (root != null)
                target.modifiers.Remove(root);
        }

        void SyncFlightRoots(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;
            int selfIdx = caster.abilities.IndexOf(this);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || u.modifiers.Count == 0) continue;
                var root = FindRootFromCaster(u, caster);
                if (root == null) continue;
                var kb = u.Knockback;
                if (kb == null || kb.ClockOwnerId != caster.Id || (selfIdx >= 0 && kb.SourceAbilityIndex != selfIdx))
                {
                    u.modifiers.Remove(root);
                    continue;
                }
                float kbRem = kb.Duration - kb.Elapsed;
                if (kbRem > Simulation.Epsilon && caster.TimeScale > 1e-3f)
                {
                    float expectedRem = (kbRem / caster.TimeScale) * u.TimeScale;
                    if (root.Remaining < expectedRem)
                        root.Remaining = Math.Min(expectedRem, 10f);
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
            RegisterOrUpdatePinballState(victimId, chainCount: 1, outDir);

        void RegisterOrUpdatePinballState(int victimId, byte chainCount, Vector2 outDir)
        {
            for (int i = 0; i < pinballStates.Count; i++)
            {
                if (pinballStates[i].VictimId == victimId)
                {
                    pinballStates[i] = new PinballChainState
                    {
                        VictimId = victimId,
                        ChainCount = chainCount,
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
                Remaining = PinballWindowDuration,
                OutDir = Simulation.SafeForwardOr(outDir, Vector2.UnitX),
            });
        }

        // ── Manual Chain Window & Mine Ticking (ZERO auto-detonation on contact) ─

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return;
            float dt = Simulation.TickDt * caster.TimeScale;
            float projDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Projectile);
            if (BlastJumpCooldownRemaining > 0f)
                BlastJumpCooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, BlastJumpCooldownRemaining - Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));

            SyncFlightRoots(sim, caster);
            StepPinballTimers(sim, dt);
            StepPendingCascades(sim, caster, dt);
            StepPendingMineChains(sim, caster, dt);
            StepMines(sim, caster, dt, projDt);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster) => SyncPropMines(sim);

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
                        EffectiveMineDamageMultiplier(caster, KiraMineKind.AirBubble) * caster.Intelligence,
                        c.BlastDir,
                        isChainLink: true,
                        chainMultiplier: 1f,
                        applyKnockback: true);
                    KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, victim.Position);
                    continue;
                }

                c.RemainingBlasts--;
                bool final = c.RemainingBlasts == 0;
                ExecuteContactBlast(sim, caster, victim, c.BlastDir, isFinalStack: final, isCascadeFollowUp: true, isPureDamage: c.IsPureDamage);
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

        void StepPendingMineChains(Simulation sim, Unit caster, float dt)
        {
            if (pendingMineChains.Count == 0) return;
            for (int i = pendingMineChains.Count - 1; i >= 0; i--)
            {
                var ch = pendingMineChains[i];
                if (!caster.IsAlive)
                {
                    pendingMineChains.RemoveAt(i);
                    continue;
                }
                ch.Timer -= dt;
                if (ch.Timer > 1e-4f)
                {
                    pendingMineChains[i] = ch;
                    continue;
                }
                pendingMineChains.RemoveAt(i);

                int mIdx = -1;
                for (int k = 0; k < mines.Count; k++)
                {
                    if (mines[k].Id == ch.MineId && !mines[k].IsLaunchedProjectile)
                    {
                        mIdx = k;
                        break;
                    }
                }
                if (mIdx < 0) continue;

                var m = mines[mIdx];
                mines.RemoveAt(mIdx);
                var mPos = ResolveMinePosition(sim, m);
                using (sim.Acting(caster, this))
                {
                    if (m.Kind == KiraMineKind.Prop)
                    {
                        DetonatePropMine(sim, caster, m, mPos, ch.BlastDir, allowManualChain: true, chainDepth: ch.Depth);
                    }
                    else
                    {
                        float dmgMult = EffectiveMineDamageMultiplier(caster, m.Kind);
                        float chainMult = 1f + Math.Min(ch.Depth, (byte)3) * EffectiveChainBonus(caster);
                        EmitDirectionalCue(sim, caster, KiraCue.PinballChainExplosion, mPos, ch.BlastDir);
                        DetonateExplosionArea(
                            sim,
                            caster,
                            mPos,
                            BlastRadius,
                            dmgMult * caster.Intelligence,
                            ch.BlastDir,
                            isChainLink: true,
                            chainMultiplier: chainMult,
                            applyKnockback: true,
                            allowManualChain: true);
                        KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, mPos);
                        PushHoveringBubblesFromBlast(sim, caster, mPos, ch.BlastDir);
                        QueueAdjacentMineChains(sim, caster, mPos, BlastRadius, ch.BlastDir, (byte)(ch.Depth + 1));
                    }
                }
            }
        }

        void StepMines(Simulation sim, Unit caster, float dt, float projDt)
        {
            float bubbleHitRadius = KiraE.Of(caster)?.BubbleRadius ?? DefaultBubbleHitRadius;
            float alertRadiusSq = CoinAlertRadius * CoinAlertRadius;
            bool mathMode = caster.HasTalent(KiraTalents.StrayCatMath);
            Vector2? cursorAim = null;
            if (mathMode && KiraE.Of(caster) is KiraE ke && ke.TryGetSteerPoint(out var sp))
                cursorAim = sp;

            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                m.Remaining -= m.IsLaunchedProjectile ? projDt : dt;
                if (m.ArmRemaining > 0f)
                    m.ArmRemaining = Math.Max(0f, m.ArmRemaining - dt);

                if (m.Kind == KiraMineKind.Prop)
                {
                    if (!sim.TryGetLiveMapPropPosition(m.PropId, out var livePos, out _))
                    {
                        mines.RemoveAt(i);
                        continue;
                    }
                    m.Position = livePos;
                }

                if (m.Kind == KiraMineKind.SeveredHand)
                {
                    if (m.Remaining <= 0f)
                    {
                        mines.RemoveAt(i);
                        continue;
                    }
                    // Crawl toward nearest visible enemy hero and auto-detonate on proximity once armed.
                    Unit chaseEnemy = null;
                    float bestEnemySq = 750f * 750f;
                    for (int uIdx = 0; uIdx < sim.Units.Count; uIdx++)
                    {
                        var u = sim.Units[uIdx];
                        if (!sim.CanHitEnemy(caster, u, isDirect: false) || !sim.IsVisibleTo(u, caster)) continue;
                        if (u.IsProtected || u.IsComboProtected) continue;
                        float dSq = Vector2.DistanceSquared(m.Position, u.Position);
                        if (dSq < bestEnemySq)
                        {
                            bestEnemySq = dSq;
                            chaseEnemy = u;
                        }
                    }
                    if (chaseEnemy != null)
                    {
                        var dir = Simulation.SafeDirection(m.Position, chaseEnemy.Position, Vector2.UnitX, out double dist);
                        m.Velocity = dir * KiraTalents.SeveredHandMineSpeed;
                        float step = Math.Min((float)dist, KiraTalents.SeveredHandMineSpeed * dt);
                        var desired = m.Position + dir * step;
                        if (sim.Nav != null && sim.Nav.IsLoaded)
                            m.Position = sim.Nav.TraceDashSegment(m.Position, desired, out var safe) ? desired : safe;
                        else
                            m.Position = desired;

                        float trigR = KiraTalents.SeveredHandMineTriggerRadius + chaseEnemy.HullRadius;
                        if (m.ArmRemaining <= 0f && Vector2.DistanceSquared(m.Position, chaseEnemy.Position) <= trigR * trigR)
                        {
                            var blastPos = m.Position;
                            mines.RemoveAt(i);
                            using (sim.Acting(caster, this))
                            {
                                EmitDirectionalCue(sim, caster, KiraCue.VectorExplosion, blastPos, dir);
                                DetonateExplosionArea(
                                    sim,
                                    caster,
                                    blastPos,
                                    BlastRadius,
                                    EffectiveMineDamageMultiplier(caster, KiraMineKind.SeveredHand) * caster.Intelligence,
                                    dir,
                                    isChainLink: false,
                                    chainMultiplier: 1f,
                                    applyKnockback: true,
                                    allowManualChain: true);
                                KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastPos);
                                PushHoveringBubblesFromBlast(sim, caster, blastPos, dir);
                                QueueAdjacentMineChains(sim, caster, blastPos, BlastRadius, dir, nextDepth: 1);
                            }
                            continue;
                        }
                    }
                    mines[i] = m;
                    continue;
                }

                if (m.IsLaunchedProjectile)
                {
                    var from = m.Position;
                    float speed = m.Velocity.Length();
                    var flyDir = Simulation.SafeForwardOr(m.Velocity, Simulation.SafeForward(caster));
                    if (mathMode && m.Kind == KiraMineKind.AirBubble && speed > 1f)
                    {
                        flyDir = KiraE.SteerBubbleDirection(sim, caster, from, flyDir, projDt, cursorAim);
                        m.Velocity = flyDir * speed;
                    }
                    var desired = from + m.Velocity * projDt;
                    Vector2 safePos = desired;
                    bool ignoreWalls = mathMode && m.Kind == KiraMineKind.AirBubble;
                    bool hitWall = !ignoreWalls && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, desired, out safePos);
                    var to = hitWall ? safePos : desired;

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
                                EffectiveMineDamageMultiplier(caster, m.Kind) * caster.Intelligence,
                                flyDir,
                                isChainLink: false,
                                chainMultiplier: 1f,
                                applyKnockback: true);
                            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, to);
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
                                EffectiveMineDamageMultiplier(caster, m.Kind) * caster.Intelligence,
                                flyDir,
                                isChainLink: false,
                                chainMultiplier: 1f,
                                applyKnockback: true);
                            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, blastCenter);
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
                EffectiveMineDamageMultiplier(caster, KiraMineKind.AirBubble) * caster.Intelligence,
                flyDir,
                isChainLink: false,
                chainMultiplier: 1f,
                applyKnockback: false);
            KiraF.Of(caster)?.NotifyKiraExplosionNearSha(sim, caster, hitEnemy.Position);

            if (!sim.IsAuthority || !hitEnemy.IsAlive) return;
            int lvl = EffectiveCombatLevel(caster);
            if (TryLaunchEnemyFromBlast(
                sim,
                caster,
                hitEnemy,
                lvl,
                flyDir,
                KiraTalents.VacuumCarryDistance,
                KiraTalents.VacuumSecondBlastDelay,
                height: 65f,
                isDirect: true,
                sourceAbility: this))
            {
                RegisterOrUpdatePinballState(hitEnemy.Id, chainCount: 1, flyDir);
                QueueCascadeBlasts(hitEnemy.Id, remainingBlasts: 1, KiraTalents.VacuumSecondBlastDelay, flyDir, isVacuumSecondBlast: true);
            }
        }

        // ── Fair Counterplay: Enemy Projectiles Shoot Down Coins & Bubbles ──

        void ISpatialBarrierAbility.ResolveSpatialBarrier(Simulation sim, Unit owner)
        {
            if (sim == null || owner == null || mines.Count == 0) return;
            bool vacuumCounter = owner.HasTalent(KiraTalents.StrayCatVacuum);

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

                        if (vacuumCounter)
                        {
                            var blastDir = Simulation.SafeForwardOr(-p.Direction, Simulation.SafeForward(owner));
                            EmitDirectionalCue(sim, owner, KiraCue.VectorExplosion, shotPos, blastDir);
                            if (sim.IsAuthority)
                            {
                                using (sim.Acting(owner, this))
                                {
                                    DetonateExplosionArea(
                                        sim,
                                        owner,
                                        shotPos,
                                        BlastRadius,
                                        EffectiveMineDamageMultiplier(owner, m.Kind) * owner.Intelligence,
                                        blastDir,
                                        isChainLink: false,
                                        chainMultiplier: 1f,
                                        applyKnockback: true);
                                }
                                KiraF.Of(owner)?.NotifyKiraExplosionNearSha(sim, owner, shotPos);
                                if (p.Params.Level <= KiraTalents.VacuumProjectileInterceptMaxLevel)
                                {
                                    p.PendingEnd = ProjectileEnd.Blocked;
                                    break;
                                }
                            }
                        }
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
            int standardCount = 0;
            for (int i = 0; i < mines.Count; i++)
            {
                if (mines[i].Kind != KiraMineKind.SeveredHand) standardCount++;
                if (!mines[i].IsLaunchedProjectile && mines[i].Kind != KiraMineKind.SeveredHand) stationaryCount++;
            }

            bool willEvictFirst = standardCount >= EffectiveMaxMines(caster) && stationaryCount > 0;
            bool markedEvict = false;
            float linkR = EffectiveKnockbackDist(caster);
            float spacing = EffectiveMinMineSpacing(caster);
            int written = 0;

            for (int i = 0; i < mines.Count && written < anchors.Length; i++)
            {
                var m = mines[i];
                if (m.IsLaunchedProjectile || m.Kind == KiraMineKind.SeveredHand) continue;
                bool evict = willEvictFirst && !markedEvict;
                if (evict) markedEvict = true;
                anchors[written++] = new PlacementLinkAnchor(
                    ResolveMinePosition(caster.ownerSim, m),
                    linkR,
                    willEvict: evict,
                    evictMarkerRadius: 56f,
                    minSpacingRadius: spacing);
            }
            return written;
        }

        // ── Lifecycle & Deterministic Snapshot Serialization ────────────────

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            pendingCascades.Clear();
            pendingMineChains.Clear();
            pinballStates.Clear();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            mines.Clear();
            pendingCascades.Clear();
            pendingMineChains.Clear();
            pinballStates.Clear();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState =>
            mines.Count > 0 || nextMineId != 1 || pinballStates.Count > 0 || pendingCascades.Count > 0 || pendingMineChains.Count > 0 || BlastJumpCooldownRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(nextMineId);
            w.Write(BlastJumpCooldownRemaining);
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
                byte cFlags = 0;
                if (c.IsVacuumSecondBlast) cFlags |= 1 << 0;
                if (c.IsPureDamage) cFlags |= 1 << 1;
                w.Write(cFlags);
                w.Write(c.Timer);
                w.Write(c.BlastDir.X);
                w.Write(c.BlastDir.Y);
            }

            w.Write((byte)pendingMineChains.Count);
            for (int i = 0; i < pendingMineChains.Count; i++)
            {
                var ch = pendingMineChains[i];
                w.Write(ch.MineId);
                w.Write(ch.Timer);
                w.Write(ch.Depth);
                w.Write(ch.BlastDir.X);
                w.Write(ch.BlastDir.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int nextId = r.ReadInt32();
            float nextJumpCd = r.ReadSingle();
            byte mineCount = r.ReadByte();
            if (nextId < 1 || mineCount > 16 || !float.IsFinite(nextJumpCd) || nextJumpCd < 0f || nextJumpCd > 60f)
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
                    || kind == 0 || kind > (byte)KiraMineKind.SeveredHand
                    || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(vx) || !float.IsFinite(vy)
                    || !float.IsFinite(rem) || rem < -1f || rem > 120f
                    || !(arm >= 0f && arm <= 30f)
                    || propId < -1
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
                float rem = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                if (victimId < 0 || victimId >= sim.Units.Count
                    || !float.IsFinite(rem) || rem < -1f || rem > 10f
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad KiraD pinball entry.");
                nextPins.Add(new PinballChainState
                {
                    VictimId = victimId,
                    ChainCount = chain,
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
                byte cFlags = r.ReadByte();
                float timer = r.ReadSingle();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                if (victimId < 0 || victimId >= sim.Units.Count
                    || remBlasts == 0 || remBlasts > KiraContactBombModifier.MaxStacks
                    || (cFlags & ~0x03) != 0
                    || !float.IsFinite(timer) || timer < -1f || timer > 5f
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad KiraD cascade entry.");
                nextCasc.Add(new PendingCascadeBlast
                {
                    VictimId = victimId,
                    RemainingBlasts = remBlasts,
                    IsVacuumSecondBlast = (cFlags & (1 << 0)) != 0,
                    IsPureDamage = (cFlags & (1 << 1)) != 0,
                    Timer = timer,
                    BlastDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX),
                });
            }

            byte chainCount = r.ReadByte();
            if (chainCount > MaxPendingMineChains)
                throw new InvalidDataException("Bad KiraD mine chain count.");
            var nextChains = new List<PendingMineChain>(chainCount);
            for (int i = 0; i < chainCount; i++)
            {
                int mineId = r.ReadInt32();
                float timer = r.ReadSingle();
                byte depth = r.ReadByte();
                float dx = r.ReadSingle();
                float dy = r.ReadSingle();
                if (mineId < 1 || depth > KiraTalents.AlreadyTouchedMaxChainDepth + 2
                    || !float.IsFinite(timer) || timer < -1f || timer > 5f
                    || !float.IsFinite(dx) || !float.IsFinite(dy))
                    throw new InvalidDataException("Bad KiraD mine chain entry.");
                nextChains.Add(new PendingMineChain
                {
                    MineId = mineId,
                    Timer = timer,
                    Depth = depth,
                    BlastDir = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX),
                });
            }

            nextMineId = nextId;
            BlastJumpCooldownRemaining = nextJumpCd;
            mines.Clear();
            mines.AddRange(nextMines);
            pinballStates.Clear();
            pinballStates.AddRange(nextPins);
            pendingCascades.Clear();
            pendingCascades.AddRange(nextCasc);
            pendingMineChains.Clear();
            pendingMineChains.AddRange(nextChains);
        }

        internal override void ResetSnapshotState()
        {
            nextMineId = 1;
            BlastJumpCooldownRemaining = 0f;
            mines.Clear();
            pinballStates.Clear();
            pendingCascades.Clear();
            pendingMineChains.Clear();
        }
    }
}
