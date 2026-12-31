using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ShaStage : byte
    {
        Idle = 0,
        DeployHop = 1,
        Chasing = 2,
        Windup = 3,
        Pouncing = 4,
        Fuse = 5,
        RecoilHop = 6,
        Flipped = 7,
        RightingHop = 8,
    }

    /// <summary>
    /// Yoshikage Kira F — Sheer Heart Attack ("Вторая бомба: Sheer Heart Attack!"):
    /// Launches a targetable armored skull-tank bomb (<see cref="UnitKind.Decoy"/>) from Killer Queen's left hand
    /// in a ballistic hop. SHA hunts visible highest-heat targets, crouches to lock a committed landing zone
    /// ("Ко мне смотри!"), leaps in a high parabolic pounce, slams down for a brief ignition fuse, and detonates
    /// (with blast recoil hop).
    /// Counterplay: fully targetable (500 HP, 80% magic resist destructible armor shell); enemy hits >= 30 punt it back in an arc;
    /// stunning, displacing, parrying/blocking the blast, or dealing >= 110 intercept damage during Windup/Pounce/Fuse
    /// cancels the explosion and flips SHA upside-down on its shell (1.25 s) while weighing down Kira's left hand;
    /// respects Fog of War &amp; invisibility; sidestepping after trajectory lock evades the blast.
    /// </summary>
    public sealed class KiraF : Ability, ICastAndItemObserver
    {
        public const string Name = "kira_f";
        public const float DefaultShaMaxHealth = 400f;
        public const float DefaultShaMagicResist = 0.55f;
        const float DeployStartForward = 56f;
        const float DeployLandForward = 210f;
        const float DeployLeftOffset = 22f;
        const float DeployHopDuration = 0.24f;
        const float DeployHopHeight = 78f;
        const float RecastGuardCooldown = 0.35f;
        const float DestroyedBacklashDuration = 1.50f;

        public int CombatLevel { get; set; } = 2;
        public float Duration { get; private set; } = 11.0f;
        public float ShaMaxHealth { get; private set; } = DefaultShaMaxHealth;
        public float ShaMagicResist { get; private set; } = DefaultShaMagicResist;
        public float SearchRadius { get; private set; } = 1200f;
        public float MinMoveSpeed { get; private set; } = 210f;
        public float BaseMoveSpeed { get; private set; } = 460f;
        public float MarkedMoveSpeed { get; private set; } = 545f;
        public float Acceleration { get; private set; } = 175f;
        public float PounceRange { get; private set; } = 360f;
        public float MaxPounceRange { get; private set; } = 400f;
        public float WindupDuration { get; private set; } = 0.42f;
        public float PounceDuration { get; private set; } = 0.38f;
        public float PounceHeight { get; private set; } = 160f;
        public float FuseDuration { get; private set; } = 0.22f;
        public float BlastRadius { get; private set; } = 340f;
        public float BaseDamageMultiplier { get; private set; } = 1.80f;
        public float MarkedBonusMultiplier { get; private set; } = 0.55f;
        public float StunDuration { get; private set; } = 0.30f;
        public float RearmDelay { get; private set; } = 2.0f;
        public float InterceptDamageThreshold { get; private set; } = 90f;
        public float PuntDamageThreshold { get; private set; } = 35f;
        public float FlippedDuration { get; private set; } = 1.25f;
        public float LeftHandSlowPercent { get; private set; } = 28f;

        public float TriggerRadius => PounceRange;
        public float TelegraphDuration => WindupDuration + PounceDuration + FuseDuration;

        public int ActiveShaUnitId { get; internal set; } = -1;
        public int FocusedTargetId { get; internal set; } = -1;
        public float ShaRemaining { get; internal set; }

        public static KiraF Of(Unit owner) => owner?.FindAbility<KiraF>();

        public static KiraF FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            return new KiraF
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 2f)),
                CastTime = Math.Max(0f, F("custom_cast_time", 0.18f)),
                Cooldown = Math.Max(0.5f, F("custom_cooldown", 20.0f)),
                Duration = Math.Clamp(F("duration", 11.0f), 1.0f, 60.0f),
                ShaMaxHealth = Math.Clamp(F("sha_max_health", DefaultShaMaxHealth), 100f, 4000f),
                ShaMagicResist = Math.Clamp(F("sha_magic_resist", DefaultShaMagicResist * 100f) / 100f, 0f, 0.95f),
                SearchRadius = Math.Clamp(F("search_radius", 1200f), 200f, 5000f),
                MinMoveSpeed = Math.Clamp(F("min_move_speed", 210f), 80f, 800f),
                BaseMoveSpeed = Math.Clamp(F("move_speed", 460f), 100f, 1500f),
                MarkedMoveSpeed = Math.Clamp(F("marked_move_speed", 545f), 100f, 1500f),
                Acceleration = Math.Clamp(F("acceleration", 175f), 20f, 1200f),
                PounceRange = Math.Clamp(F("pounce_range", 360f), 80f, 800f),
                MaxPounceRange = Math.Clamp(F("max_pounce_range", 400f), 100f, 900f),
                WindupDuration = Math.Clamp(F("windup_duration", 0.42f), 0.12f, 2.0f),
                PounceDuration = Math.Clamp(F("pounce_duration", 0.38f), 0.14f, 1.5f),
                PounceHeight = Math.Clamp(F("pounce_height", 160f), 40f, 400f),
                FuseDuration = Math.Clamp(F("fuse_duration", 0.22f), 0.05f, 1.0f),
                BlastRadius = Math.Clamp(F("blast_radius", 340f), 60f, 1000f),
                BaseDamageMultiplier = Math.Max(0f, F("base_damage_multiplier", 1.80f)),
                MarkedBonusMultiplier = Math.Max(0f, F("marked_bonus_multiplier", 0.55f)),
                StunDuration = Math.Clamp(F("stun_duration", 0.30f), 0f, 5.0f),
                RearmDelay = Math.Clamp(F("rearm_delay", 2.0f), 0.2f, 15.0f),
                InterceptDamageThreshold = Math.Clamp(F("intercept_damage_threshold", 90f), 20f, 1000f),
                PuntDamageThreshold = Math.Clamp(F("punt_damage_threshold", 35f), 5f, 500f),
                FlippedDuration = Math.Clamp(F("flipped_duration", 1.25f), 0.3f, 5.0f),
                LeftHandSlowPercent = Math.Clamp(F("left_hand_slow_percent", 28f), 0f, 80f),
            };
        }

        public float EffectiveDuration(Unit owner) =>
            Duration + (owner != null && owner.HasTalent(KiraTalents.NoWeaknesses) ? KiraTalents.NoWeaknessesBonusShaDuration : 0f);

        public float EffectiveShaMaxHealth(Unit owner) =>
            ShaMaxHealth
            + (owner != null && owner.HasTalent(KiraTalents.HeavyArmor) ? KiraTalents.HeavyArmorBonusShaHp : 0f)
            + (owner != null && owner.HasTalent(KiraTalents.NoWeaknesses) ? KiraTalents.NoWeaknessesBonusShaHp : 0f);

        public float EffectiveBaseDamageMultiplier(Unit owner) =>
            BaseDamageMultiplier + (owner != null && owner.HasTalent(KiraTalents.HeavyArmor) ? KiraTalents.HeavyArmorBonusShaIntScale : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DelayedCut;
        public override float RangeHint => SearchRadius;
        public override float AreaHint => BlastRadius;
        public override bool AimOnHudClick => false;
        public override bool AimOnHudClickFor(Unit caster) => ShaRemaining > 0f && caster != null && caster.HasTalent(KiraTalents.NoWeaknesses);
        public override bool AllowsOptionalUnitTarget(Unit caster) =>
            ShaRemaining > 0f && caster != null && caster.HasTalent(KiraTalents.NoWeaknesses);
        public override bool AllowsPointTarget(Unit caster) => true;
        public override bool AllowsSelfTarget(Unit caster) => AllowsOptionalUnitTarget(caster);
        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null || (caster != null && target.Unit == caster && AllowsSelfTarget(caster));
        public override bool CanBypassCooldownForSelfCast(Unit caster) =>
            ShaRemaining > 0f && caster != null && caster.HasTalent(KiraTalents.NoWeaknesses);

        internal override bool WouldThreatenProtectedUnit(Simulation sim, Unit caster, CastTarget target, Unit protectedUnit)
        {
            if (sim == null || caster == null || protectedUnit == null || !protectedUnit.IsAlive)
                return false;
            // Deploying SHA (autonomous summon) and recalling SHA (recast without NoWeaknesses or Alt+F with NoWeaknesses)
            // never directly threaten a protected unit; SHA itself skips harm-prevented targets.
            if (ShaRemaining <= 0f || target.Unit == caster || !caster.HasTalent(KiraTalents.NoWeaknesses))
                return false;

            var shaUnit = GetActiveSha(sim);
            var shaAb = SheerHeartAttackAbility.Of(shaUnit);
            if (shaUnit == null || shaAb == null)
                return false;

            bool immediatePounce = shaAb.Stage == ShaStage.Windup
                || (shaAb.Stage != ShaStage.DeployHop && shaAb.Stage != ShaStage.RecoilHop && shaAb.RearmRemaining <= Simulation.Epsilon);
            Vector2 landCenter;
            if (immediatePounce)
            {
                var dir = Simulation.SafeDirection(shaUnit.Position, target.Point, Simulation.SafeForward(shaUnit), out _);
                var clamped = Simulation.ClampPointInRange(shaUnit.Position, target.Point, dir, KiraTalents.NoWeaknessesCommandPounceRange);
                landCenter = sim.ClampBlink(shaUnit.Position, clamped);
            }
            else
            {
                landCenter = sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(shaUnit.Position, target.Point) : target.Point;
            }
            float r = shaAb.EffectiveBlastRadius(caster, this) + Simulation.HullRadius;
            return Vector2.DistanceSquared(landCenter, protectedUnit.Position) <= r * r;
        }
        internal override bool CanInterceptCast(Simulation sim, Unit caster) =>
            ShaRemaining > 0f
            && caster != null
            && caster.IsAlive
            && caster.HasTalent(KiraTalents.NoWeaknesses)
            && !Simulation.IsEffectivelyStunned(caster)
            && !caster.IsSilenced
            && !caster.HasModifierActionBlocker
            && !caster.IsComboProtected
            && !caster.IsComboAnchored;
        static bool IsLockedByBtd(Unit caster) => KiraCombo.Of(caster)?.LocksStand == true;
        public override bool IsLocked(Simulation sim, Unit caster) => IsLockedByBtd(caster);
        public override bool IsReadyFor(Unit caster) => base.IsReadyFor(caster) && !IsLockedByBtd(caster);
        public override bool IsReadyFor(Simulation sim, Unit caster) => base.IsReadyFor(sim, caster) && !IsLockedByBtd(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) => !IsLockedByBtd(caster);
        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) => !IsLockedByBtd(caster);
        public override bool IsToggleOn(Unit caster) => ShaRemaining > 0f;
        public override float CastTimeFor(Unit caster) => ShaRemaining > 0f ? 0f : CastTime;
        protected override float MinCastTime => 0f;
        internal override bool AllowsMovementDuringCast => true;

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (caster == null || target.Unit != caster || ShaRemaining <= 0f || !caster.HasTalent(KiraTalents.NoWeaknesses))
                return false;
            if (!CanInterceptCast(sim, caster))
                return true;

            var existing = GetActiveSha(sim);
            Vector2 recallPos = existing != null ? existing.Position : caster.Position;
            DespawnSha(caster, existing);
            EmitCue(sim, caster, KiraCue.ShaRecall, recallPos);
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            handled = true;
            return true;
        }

        internal void EnrageActiveSha(Simulation sim, Unit caster)
        {
            if (GetActiveSha(sim) is Unit shaUnit && SheerHeartAttackAbility.Of(shaUnit) is SheerHeartAttackAbility shaAb)
                shaAb.EnrageFromSeveredHand(sim, shaUnit, caster, this);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (caster == null || ShaRemaining > 0f) return;
            if (Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out double dist) && dist >= 1.0)
                Simulation.Face(caster, dir, instant: false);
        }

        public Unit GetActiveSha(Simulation sim)
        {
            if (sim == null || ActiveShaUnitId < 0) return null;
            var u = sim.GetUnit(ActiveShaUnitId);
            return u != null && u.Kind == UnitKind.Decoy && u.Loadout == Loadouts.SheerHeartAttack && u.IsAlive
                ? u
                : null;
        }

        public float ComputeShaSpeed(Unit ownerHero, bool targetMarked, bool enraged = false)
        {
            float baseSpd = targetMarked ? MarkedMoveSpeed : BaseMoveSpeed;
            if (ownerHero != null && ownerHero.HasTalent(KiraTalents.HeavyArmor))
                baseSpd += KiraTalents.HeavyArmorBonusShaSpeed;
            if (enraged)
                baseSpd += KiraTalents.SeveredHandShaEnrageSpeedBonus;
            return baseSpd;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float effDur = EffectiveDuration(caster);
            if (ShaRemaining > 0f && effDur > 1e-4f)
            {
                remainingSeconds = ShaRemaining;
                return Math.Clamp(ShaRemaining / effDur, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (ShaRemaining > 0f)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            else
                CooldownRemaining = sim.Wtf ? 0f : RecastGuardCooldown;
        }

        internal void DismissForBtd(Simulation sim, Unit caster)
        {
            if (ShaRemaining <= 0f && ActiveShaUnitId < 0) return;
            DespawnSha(caster, GetActiveSha(sim));
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsLockedByBtd(caster)) return;
            var existing = GetActiveSha(sim);
            if (existing != null || ShaRemaining > 0f)
            {
                // Red 12 (NoWeaknesses): ground recast directs SHA toward cursor on a 3 s cooldown (even if locked on a target); Alt+F recalls SHA.
                if (existing != null && caster.HasTalent(KiraTalents.NoWeaknesses) && target.Unit != caster)
                {
                    var shaAb = SheerHeartAttackAbility.Of(existing);
                    bool accepted = sim.IsAuthority
                        ? shaAb?.TryCommandControl(sim, existing, caster, this, target.Point) == true
                        : shaAb?.CanAcceptCommandControl(existing) == true;
                    CooldownRemaining = sim.Wtf
                        ? 0f
                        : (accepted ? KiraTalents.NoWeaknessesCommandPounceCooldown : RecastGuardCooldown);
                    return;
                }

                Vector2 recallPos = existing != null ? existing.Position : caster.Position;
                DespawnSha(caster, existing);
                EmitCue(sim, caster, KiraCue.ShaRecall, recallPos);
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return;
            }

            ShaRemaining = EffectiveDuration(caster);
            FocusedTargetId = -1;

            var forward = Simulation.SafeDirection(caster.Position, target.Point, Simulation.SafeForward(caster), out double aimDist);
            if (aimDist < 1.0)
                forward = Simulation.SafeForward(caster);
            Simulation.Face(caster, forward, instant: true);
            var left = new Vector2(-forward.Y, forward.X);

            var startPos = sim.ClampBlink(
                caster.Position,
                caster.Position + forward * DeployStartForward + left * DeployLeftOffset);
            var landPos = sim.ClampBlink(
                startPos,
                caster.Position + forward * DeployLandForward + left * DeployLeftOffset);

            var hopFacing = Simulation.SafeDirection(startPos, landPos, forward, out double hopDist);
            if (sim.IsAuthority)
            {
                float initialSpeed = MinMoveSpeed;
                float effMaxHp = EffectiveShaMaxHealth(caster);
                var shaUnit = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.SheerHeartAttack, effMaxHp, initialSpeed);
                if (shaUnit != null)
                {
                    shaUnit.MagicResistance = ShaMagicResist;
                    shaUnit.SnapPosition(startPos, sim.Tick);
                    Simulation.Face(shaUnit, hopDist > 1.0 ? hopFacing : forward, instant: true);
                    ActiveShaUnitId = shaUnit.Id;
                    var shaAb = SheerHeartAttackAbility.Of(shaUnit);
                    if (shaAb != null)
                    {
                        shaAb.Activate(sim, shaUnit, caster, this, startPos, landPos, DeployHopDuration, DeployHopHeight, initialSpeed);
                        FocusedTargetId = shaAb.TargetUnitId;
                    }
                }
            }

            EmitCue(sim, caster, KiraCue.ShaDeploy, startPos);
            CooldownRemaining = sim.Wtf ? 0f : RecastGuardCooldown;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ShaRemaining <= 0f) return;

            var shaUnit = GetActiveSha(sim);
            if (IsLockedByBtd(caster))
            {
                DespawnSha(caster, shaUnit);
                return;
            }
            ShaRemaining = Math.Max(0f, ShaRemaining - dt);
            if (shaUnit != null)
                FocusedTargetId = SheerHeartAttackAbility.Of(shaUnit)?.TargetUnitId ?? -1;

            if (ShaRemaining <= Simulation.Epsilon || (sim.IsAuthority && shaUnit == null))
            {
                DespawnSha(caster, shaUnit);
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
        }

        public void NotifyKiraExplosionNearSha(Simulation sim, Unit owner, Vector2 blastPos)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.HasTalent(KiraTalents.NoWeaknesses))
                return;
            var shaUnit = GetActiveSha(sim);
            if (shaUnit == null) return;
            float r = KiraTalents.NoWeaknessesHeatKiraBlastRadius;
            if (Vector2.DistanceSquared(shaUnit.Position, blastPos) <= r * r)
                SheerHeartAttackAbility.Of(shaUnit)?.AddHeat(KiraTalents.NoWeaknessesHeatPerKiraBlast);
        }

        void ICastAndItemObserver.OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability) =>
            TryAddEnemyCastHeat(sim, owner, caster);

        void ICastAndItemObserver.OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId) =>
            TryAddEnemyCastHeat(sim, owner, user);

        void TryAddEnemyCastHeat(Simulation sim, Unit owner, Unit actor)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.HasTalent(KiraTalents.NoWeaknesses))
                return;
            if (actor == null || actor.Kind != UnitKind.Hero || !owner.IsSkillOpponent(actor))
                return;
            var shaUnit = GetActiveSha(sim);
            if (shaUnit == null) return;
            float r = KiraTalents.NoWeaknessesHeatEnemyCastRadius;
            if (Vector2.DistanceSquared(shaUnit.Position, actor.Position) <= r * r)
                SheerHeartAttackAbility.Of(shaUnit)?.AddHeat(KiraTalents.NoWeaknessesHeatPerEnemyCast);
        }

        internal void NotifyShaDestroyed(Simulation sim, Unit owner, Vector2 deathPos)
        {
            if (owner == null) return;
            ActiveShaUnitId = -1;
            FocusedTargetId = -1;
            ShaRemaining = 0f;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(owner);

            if (sim != null && sim.IsAuthority && owner.IsAlive)
            {
                if (!owner.HasTalent(KiraTalents.NoWeaknesses))
                {
                    var weight = sim.ApplyModifier<KiraLeftHandWeightModifier>(
                        owner, owner, DestroyedBacklashDuration, isDirect: false, bypassInvulnerability: true);
                    if (weight != null)
                        weight.SlowPercent = LeftHandSlowPercent;
                }
                EmitCue(sim, owner, KiraCue.ShaDestroyed, deathPos);
            }
        }

        void DespawnSha(Unit owner, Unit shaUnit)
        {
            if (shaUnit != null)
                SheerHeartAttackAbility.Of(shaUnit)?.Deactivate(shaUnit);
            ActiveShaUnitId = -1;
            FocusedTargetId = -1;
            ShaRemaining = 0f;
            if (owner != null)
                RemoveLeftHandWeight(owner);
        }

        internal static void RemoveLeftHandWeight(Unit owner)
        {
            for (int i = owner.modifiers.Count - 1; i >= 0; i--)
                if (owner.modifiers[i] is KiraLeftHandWeightModifier)
                    owner.modifiers.RemoveAt(i);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => DespawnSha(caster, GetActiveSha(sim));
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => DespawnSha(caster, GetActiveSha(sim));

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            DespawnSha(caster, GetActiveSha(sim));
            CooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            ActiveShaUnitId >= 0 || FocusedTargetId >= 0 || ShaRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(ActiveShaUnitId);
            w.Write(FocusedTargetId);
            w.Write(ShaRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int shaId = r.ReadInt32();
            int focusId = r.ReadInt32();
            float rem = r.ReadSingle();
            if (shaId < -1 || shaId >= sim.Units.Count
                || focusId < -1 || focusId >= sim.Units.Count
                || !float.IsFinite(rem) || rem < 0f || rem > 120f)
                throw new InvalidDataException("Bad KiraF state.");
            ActiveShaUnitId = shaId;
            FocusedTargetId = focusId;
            ShaRemaining = rem;
        }

        internal override void ResetSnapshotState()
        {
            ActiveShaUnitId = -1;
            FocusedTargetId = -1;
            ShaRemaining = 0f;
        }
    }

    /// <summary>
    /// Passive heat-seeking pounce AI attached to <see cref="Loadouts.SheerHeartAttack"/> (<see cref="UnitKind.Decoy"/>).
    /// Drives full ballistic deploy hops, vision-honest thermal stalking, committed lock-on pounces, blast recoil,
    /// physical hit punts, mid-air/windup intercept flips, parry rebounds, and armor-break backlash.
    /// </summary>
    public sealed class SheerHeartAttackAbility : Ability
    {
        const float RepathTargetDelta = 34f;
        const int RecentCombatHeatTicks = 5 * Simulation.TickRate / 2; // 2.5 s
        const float WindupTrackFraction = 0.285f; // first ~0.12 s tracks live, last ~0.30 s locks LandPosition
        const float PounceLandingStopOffset = 45f; // lands right in front of enemy feet, never inside their torso
        const float StalkMinDistance = 145f; // never drives inside enemy while rearming
        const float StalkIdealDistance = 190f;
        const float StalkFarDistance = 240f;
        const float ChaseStopBuffer = 82f;
        const float RecoilHopDuration = 0.24f;
        const float RecoilHopDistance = 88f;
        const float RecoilHopHeight = 56f;
        const float RightingHopDuration = 0.18f;
        const float RightingHopHeight = 46f;
        const float PuntCooldown = 0.22f;
        const float FlipRearmPenalty = 1.40f;
        const float ShaVisionRadius = 550f;
        const float MinMoveAlignDot = 0.94f; // ~20 deg: tank pivots on treads before rolling so it never drifts sideways

        public override bool IsPassive => true;
        internal override bool AffectsUnitHeight => true;

        public ShaStage Stage { get; internal set; }
        public float StageElapsed { get; internal set; }
        public float StageDuration { get; internal set; }
        public float JumpPeakHeight { get; internal set; }
        public Vector2 StartPosition { get; internal set; }
        public Vector2 LandPosition { get; internal set; }
        public int TargetUnitId { get; internal set; } = -1;
        public float RearmRemaining { get; internal set; }
        public float InterceptDamageTaken { get; internal set; }
        public float BurstStaggerDamage { get; internal set; }
        public float BurstStaggerWindowRemaining { get; internal set; }
        public float PuntCooldownRemaining { get; internal set; }
        public bool TrajectoryLocked { get; internal set; }
        public float CurrentChaseSpeed { get; internal set; }
        public float Heat { get; internal set; }
        public float EnrageRemaining { get; internal set; }
        public bool HasCommandPoint { get; internal set; }
        public Vector2 CommandPoint { get; internal set; }
        public float CommandPointRemaining { get; internal set; }

        public float EffectiveBlastRadius(Unit ownerHero, KiraF kiraF) =>
            (kiraF?.BlastRadius ?? 340f)
            + (ownerHero != null && ownerHero.HasTalent(KiraTalents.NoWeaknesses)
                ? (Heat / KiraTalents.NoWeaknessesHeatMax) * KiraTalents.NoWeaknessesMaxRadiusBonus
                : 0f);

        public float EffectiveHeatDamageScale(Unit ownerHero) =>
            ownerHero != null && ownerHero.HasTalent(KiraTalents.NoWeaknesses)
                ? 1f + (Heat / KiraTalents.NoWeaknessesHeatMax) * KiraTalents.NoWeaknessesMaxDamageBonusFraction
                : 1f;

        public void AddHeat(float delta) =>
            Heat = Math.Clamp(Heat + delta, 0f, KiraTalents.NoWeaknessesHeatMax);

        float lastConfiguredBaseSpeed;
        float cachedMinSpeed = 210f;
        float cachedMaxSpeed = 545f;
        Vector2 lastChaseHeading;
        bool isManualDespawn;
        bool suppressOwnDisplace;

        /// <summary>Normalized 0..1 acceleration ratio from heavy crawl (<c>MinMoveSpeed</c>) to full overdrive.</summary>
        public float SpeedFraction =>
            cachedMaxSpeed > cachedMinSpeed + 1f
                ? Math.Clamp((CurrentChaseSpeed - cachedMinSpeed) / (cachedMaxSpeed - cachedMinSpeed), 0f, 1f)
                : 0f;

        public float StageProgress =>
            StageDuration > 1e-4f ? Math.Clamp(StageElapsed / StageDuration, 0f, 1f) : 1f;

        public bool IsAirborneStage =>
            Stage == ShaStage.DeployHop
            || Stage == ShaStage.Pouncing
            || Stage == ShaStage.RecoilHop
            || Stage == ShaStage.RightingHop;

        public bool IsAttackingStage =>
            Stage == ShaStage.Windup || Stage == ShaStage.Pouncing || Stage == ShaStage.Fuse;

        public bool IsFlipped => Stage == ShaStage.Flipped;

        /// <summary>True throughout the Windup -> Pouncing -> Fuse detonation sequence.</summary>
        public bool IsTelegraphing => IsAttackingStage;

        /// <summary>Remaining seconds until detonation across Windup -> Pouncing -> Fuse (0 when not attacking).</summary>
        public float TelegraphRemaining =>
            Stage switch
            {
                ShaStage.Windup => Math.Max(0f, StageDuration - StageElapsed) + cachedPounceDuration + cachedFuseDuration,
                ShaStage.Pouncing => Math.Max(0f, StageDuration - StageElapsed) + cachedFuseDuration,
                ShaStage.Fuse => Math.Max(0f, StageDuration - StageElapsed),
                _ => 0f,
            };

        float cachedPounceDuration = 0.38f;
        float cachedFuseDuration = 0.22f;

        public static SheerHeartAttackAbility Of(Unit unit) => unit?.FindAbility<SheerHeartAttackAbility>();

        public bool IsChasingMarkedTarget(Simulation sim) =>
            TargetUnitId >= 0
            && sim?.GetUnit(TargetUnitId) is Unit t
            && t.IsAlive
            && (KiraHeatMarkModifier.Of(t) != null || t.FindModifier<BurnModifier>() != null);

        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            profile = VisionProfile.Circle(ShaVisionRadius);
            return true;
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || !owner.IsAlive || !IsAirborneStage || JumpPeakHeight <= 0f)
                return 0f;
            float t = StageProgress;
            return 4f * JumpPeakHeight * t * (1f - t);
        }

        internal void Activate(
            Simulation sim,
            Unit shaUnit,
            Unit ownerHero,
            KiraF kiraF,
            Vector2 startPos,
            Vector2 landPos,
            float hopDuration,
            float hopHeight,
            float initialSpeed)
        {
            isManualDespawn = false;
            suppressOwnDisplace = false;
            Stage = ShaStage.DeployHop;
            StageElapsed = 0f;
            StageDuration = Math.Max(0.05f, hopDuration);
            JumpPeakHeight = Math.Max(0f, hopHeight);
            StartPosition = startPos;
            LandPosition = landPos;
            RearmRemaining = 0f;
            InterceptDamageTaken = 0f;
            BurstStaggerDamage = 0f;
            BurstStaggerWindowRemaining = 0f;
            PuntCooldownRemaining = 0f;
            TrajectoryLocked = false;
            CurrentChaseSpeed = initialSpeed;
            Heat = 0f;
            EnrageRemaining = 0f;
            HasCommandPoint = false;
            CommandPoint = default;
            CommandPointRemaining = 0f;
            lastConfiguredBaseSpeed = initialSpeed;
            lastChaseHeading = default;
            cachedMinSpeed = kiraF?.MinMoveSpeed ?? 210f;
            cachedMaxSpeed = kiraF != null ? kiraF.ComputeShaSpeed(ownerHero, targetMarked: true) : 545f;
            cachedPounceDuration = kiraF?.PounceDuration ?? 0.38f;
            cachedFuseDuration = kiraF?.FuseDuration ?? 0.22f;

            var initialTarget = kiraF != null ? SelectHighestHeatTarget(sim, shaUnit, ownerHero, kiraF.SearchRadius) : null;
            TargetUnitId = initialTarget?.Id ?? -1;
        }

        internal void Deactivate(Unit shaUnit)
        {
            isManualDespawn = true;
            Stage = ShaStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            JumpPeakHeight = 0f;
            StartPosition = default;
            LandPosition = default;
            TargetUnitId = -1;
            RearmRemaining = 0f;
            InterceptDamageTaken = 0f;
            BurstStaggerDamage = 0f;
            BurstStaggerWindowRemaining = 0f;
            PuntCooldownRemaining = 0f;
            TrajectoryLocked = false;
            CurrentChaseSpeed = 0f;
            Heat = 0f;
            EnrageRemaining = 0f;
            HasCommandPoint = false;
            CommandPoint = default;
            CommandPointRemaining = 0f;
            lastConfiguredBaseSpeed = 0f;
            lastChaseHeading = default;
            if (shaUnit != null)
            {
                shaUnit.MoveTarget = null;
                shaUnit.moveWaypoints.Clear();
                shaUnit.Dash = null;
                shaUnit.Knockback = null;
                shaUnit.modifiers.Clear();
                shaUnit.Health = 0f;
            }
            isManualDespawn = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        internal override void OnRoundReset(Simulation sim, Unit caster) => Deactivate(caster);

        internal override void OnOwnerKilled(Simulation sim, Unit shaUnit)
        {
            if (isManualDespawn || sim == null || !sim.IsAuthority || shaUnit == null) return;
            var ownerHero = sim.GetUnit(shaUnit.OwnerUnitId);
            var kiraF = KiraF.Of(ownerHero);
            var deathPos = shaUnit.Position;
            Stage = ShaStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            JumpPeakHeight = 0f;
            TargetUnitId = -1;
            TrajectoryLocked = false;
            InterceptDamageTaken = 0f;
            BurstStaggerDamage = 0f;
            BurstStaggerWindowRemaining = 0f;
            HasCommandPoint = false;
            CommandPoint = default;
            CommandPointRemaining = 0f;
            kiraF?.NotifyShaDestroyed(sim, ownerHero, deathPos);
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit shaUnit, Unit source, float damage)
        {
            if (sim == null || !sim.IsAuthority || shaUnit == null || !shaUnit.IsAlive || !(damage > 1e-3f))
                return;
            if (Stage == ShaStage.Idle) return;

            var ownerHero = sim.GetUnit(shaUnit.OwnerUnitId);
            var kiraF = KiraF.Of(ownerHero);
            if (ownerHero == null || kiraF == null) return;
            if (source != null && !sim.AreHostile(shaUnit, source)) return;
            Vector2 pushDir = source != null
                ? Simulation.SafeDirection(source.Position, shaUnit.Position, -Simulation.SafeForward(shaUnit), out _)
                : -Simulation.SafeForward(shaUnit);

            // Red 12 (NoWeaknesses): ignores small damage punts and 90-damage pounce interrupts,
            // but dealing >= 200 damage within 2.0 s overwhelms its armor and flips/stuns SHA.
            if (ownerHero.HasTalent(KiraTalents.NoWeaknesses))
            {
                if (Stage == ShaStage.Flipped) return;
                if (BurstStaggerWindowRemaining <= Simulation.Epsilon)
                {
                    BurstStaggerDamage = damage;
                    BurstStaggerWindowRemaining = KiraTalents.NoWeaknessesBurstStaggerWindow;
                }
                else
                {
                    BurstStaggerDamage += damage;
                }

                if (BurstStaggerDamage + Simulation.Epsilon >= KiraTalents.NoWeaknessesBurstStaggerDamage)
                {
                    FlipSha(sim, shaUnit, ownerHero, kiraF, source, pushDir, kbDist: 185f, kbHeight: 80f,
                        flipDuration: kiraF.FlippedDuration, applyKnockback: shaUnit.Knockback == null);
                }
                return;
            }

            if (IsAttackingStage)
            {
                InterceptDamageTaken += damage;
                if (InterceptDamageTaken >= kiraF.InterceptDamageThreshold)
                {
                    FlipSha(sim, shaUnit, ownerHero, kiraF, source, pushDir, kbDist: 255f, kbHeight: 95f,
                        flipDuration: kiraF.FlippedDuration, applyKnockback: true);
                    return;
                }
                if (damage >= kiraF.PuntDamageThreshold)
                    EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaPunted, shaUnit.Position);
                return;
            }

            if (Stage == ShaStage.Flipped)
            {
                if (damage >= kiraF.PuntDamageThreshold && PuntCooldownRemaining <= Simulation.Epsilon)
                {
                    PuntCooldownRemaining = PuntCooldown;
                    float kbDist = Math.Clamp(95f + damage * 0.70f, 100f, 200f);
                    ApplyInternalKnockback(sim, shaUnit, source, pushDir, kbDist, 0.24f, 52f);
                    EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaPunted, shaUnit.Position);
                }
                return;
            }

            if (damage >= kiraF.PuntDamageThreshold && PuntCooldownRemaining <= Simulation.Epsilon)
            {
                PuntCooldownRemaining = PuntCooldown;
                CurrentChaseSpeed = kiraF.MinMoveSpeed;
                lastChaseHeading = default;
                float kbDist = Math.Clamp(115f + damage * 0.95f, 130f, 250f);
                float kbHeight = Math.Clamp(44f + damage * 0.22f, 48f, 82f);
                if (Stage == ShaStage.DeployHop || Stage == ShaStage.RecoilHop || Stage == ShaStage.RightingHop)
                {
                    Stage = ShaStage.Chasing;
                    StageElapsed = 0f;
                    StageDuration = 0f;
                    JumpPeakHeight = 0f;
                }
                ApplyInternalKnockback(sim, shaUnit, source, pushDir, kbDist, 0.28f, kbHeight);
                ApplyLeftHandWeight(sim, ownerHero, kiraF, duration: 0.45f);
                EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaPunted, shaUnit.Position);
            }
        }

        internal override void OnOwnerStunnedBy(Simulation sim, Unit shaUnit, Unit attacker, Modifier stun)
        {
            if (sim == null || !sim.IsAuthority || shaUnit == null || !shaUnit.IsAlive) return;
            var ownerHero = sim.GetUnit(shaUnit.OwnerUnitId);
            var kiraF = KiraF.Of(ownerHero);
            if (ownerHero == null || kiraF == null) return;

            ApplyLeftHandWeight(sim, ownerHero, kiraF, duration: Math.Max(0.45f, stun?.Remaining ?? 0.45f));
            CurrentChaseSpeed = kiraF.MinMoveSpeed;
            lastChaseHeading = default;

            if (IsAttackingStage)
            {
                Vector2 pushDir = attacker != null
                    ? Simulation.SafeDirection(attacker.Position, shaUnit.Position, -Simulation.SafeForward(shaUnit), out _)
                    : -Simulation.SafeForward(shaUnit);
                float flipDur = Math.Max(kiraF.FlippedDuration, stun?.Remaining ?? 0f);
                FlipSha(sim, shaUnit, ownerHero, kiraF, attacker, pushDir, kbDist: 220f, kbHeight: 85f,
                    flipDuration: flipDur, applyKnockback: shaUnit.Knockback == null);
            }
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (suppressOwnDisplace || owner != displaced || sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive)
                return;
            var ownerHero = sim.GetUnit(owner.OwnerUnitId);
            var kiraF = KiraF.Of(ownerHero);
            if (ownerHero == null || kiraF == null) return;

            ApplyLeftHandWeight(sim, ownerHero, kiraF, duration: 0.55f);

            if (IsAttackingStage)
            {
                FlipSha(sim, owner, ownerHero, kiraF, null, -Simulation.SafeForward(owner),
                    kbDist: 0f, kbHeight: 0f, flipDuration: kiraF.FlippedDuration, applyKnockback: false);
            }
            else if (IsAirborneStage)
            {
                Stage = ShaStage.Chasing;
                StageElapsed = 0f;
                StageDuration = 0f;
                JumpPeakHeight = 0f;
            }
        }

        internal override void StepAbility(Simulation sim, Unit shaUnit, float dt, float cdDt)
        {
            if (shaUnit == null || !shaUnit.IsAlive) return;
            if (!sim.IsAuthority) return;

            var ownerHero = sim.GetUnit(shaUnit.OwnerUnitId);
            var kiraF = KiraF.Of(ownerHero);
            if (ownerHero == null || !ownerHero.IsAlive || kiraF == null || kiraF.ShaRemaining <= 0f)
            {
                Deactivate(shaUnit);
                return;
            }

            cachedPounceDuration = kiraF.PounceDuration;
            cachedFuseDuration = kiraF.FuseDuration;
            cachedMinSpeed = kiraF.MinMoveSpeed;
            cachedMaxSpeed = kiraF.ComputeShaSpeed(ownerHero, targetMarked: true);

            if (RearmRemaining > 0f)
                RearmRemaining = Math.Max(0f, RearmRemaining - dt);
            if (BurstStaggerWindowRemaining > 0f)
            {
                BurstStaggerWindowRemaining = Math.Max(0f, BurstStaggerWindowRemaining - dt);
                if (BurstStaggerWindowRemaining <= Simulation.Epsilon)
                    BurstStaggerDamage = 0f;
            }
            if (PuntCooldownRemaining > 0f)
                PuntCooldownRemaining = Math.Max(0f, PuntCooldownRemaining - dt);
            if (EnrageRemaining > 0f)
                EnrageRemaining = Math.Max(0f, EnrageRemaining - dt);
            if (CommandPointRemaining > 0f)
            {
                CommandPointRemaining = Math.Max(0f, CommandPointRemaining - dt);
                if (CommandPointRemaining <= Simulation.Epsilon)
                    HasCommandPoint = false;
            }

            var curTarget = TargetUnitId >= 0 ? sim.GetUnit(TargetUnitId) : null;
            if (CurrentChaseSpeed < kiraF.MinMoveSpeed)
                CurrentChaseSpeed = kiraF.MinMoveSpeed;

            bool stunned = Simulation.IsEffectivelyStunned(shaUnit);
            bool knocked = shaUnit.Knockback != null;
            bool slowed = shaUnit.CurrentMoveSpeed < shaUnit.MoveSpeed * 0.85f;
            if (stunned || slowed || knocked || Stage == ShaStage.Flipped)
                ApplyLeftHandWeight(sim, ownerHero, kiraF, duration: 0.30f);

            switch (Stage)
            {
                case ShaStage.DeployHop:
                    StepHop(sim, shaUnit, ownerHero, kiraF, dt, easeOut: true, emitLandingImpact: true);
                    return;

                case ShaStage.RecoilHop:
                    StepHop(sim, shaUnit, ownerHero, kiraF, dt, easeOut: true, emitLandingImpact: false);
                    return;

                case ShaStage.RightingHop:
                    StepHop(sim, shaUnit, ownerHero, kiraF, dt, easeOut: false, emitLandingImpact: false);
                    return;

                case ShaStage.Flipped:
                    shaUnit.MoveTarget = null;
                    shaUnit.moveWaypoints.Clear();
                    StageElapsed += dt;
                    if (StageElapsed + Simulation.Epsilon < StageDuration || stunned || knocked)
                        return;
                    Stage = ShaStage.RightingHop;
                    StageElapsed = 0f;
                    StageDuration = RightingHopDuration;
                    JumpPeakHeight = RightingHopHeight;
                    StartPosition = shaUnit.Position;
                    LandPosition = shaUnit.Position;
                    return;

                case ShaStage.Windup:
                    StepWindup(sim, shaUnit, ownerHero, kiraF, curTarget, dt, stunned, knocked);
                    return;

                case ShaStage.Pouncing:
                    StepPouncing(sim, shaUnit, ownerHero, kiraF, dt, stunned, knocked);
                    return;

                case ShaStage.Fuse:
                    StepFuse(sim, shaUnit, ownerHero, kiraF, dt, stunned, knocked);
                    return;

                case ShaStage.Chasing:
                default:
                    StepChasing(sim, shaUnit, ownerHero, kiraF, dt, stunned, knocked);
                    return;
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit shaUnit, float dt)
        {
            if (sim == null || !sim.IsAuthority || shaUnit == null || !shaUnit.IsAlive)
                return false;
            if (Stage != ShaStage.Chasing || shaUnit.Knockback != null || !(shaUnit.MoveTarget is Vector2 stepGoal))
                return false;
            if (!Simulation.TryDirection(shaUnit.Position, stepGoal, out var moveDir, out _))
                return false;
            Simulation.Face(shaUnit, moveDir, instant: false);
            if (shaUnit.CurrentTurnRate < 0.1f)
                return false;
            return Vector2.Dot(Simulation.SafeForward(shaUnit), moveDir) < MinMoveAlignDot;
        }

        void StepHop(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, float dt, bool easeOut, bool emitLandingImpact)
        {
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();
            if (shaUnit.Knockback != null)
            {
                Stage = ShaStage.Chasing;
                StageElapsed = 0f;
                StageDuration = 0f;
                JumpPeakHeight = 0f;
                return;
            }

            StageElapsed += dt;
            float t = StageProgress;
            float moveT = easeOut ? 1f - (1f - t) * (1f - t) : t;
            shaUnit.Position = Vector2.Lerp(StartPosition, LandPosition, moveT);
            if (StageElapsed + Simulation.Epsilon < StageDuration)
                return;

            shaUnit.Position = LandPosition;
            Stage = ShaStage.Chasing;
            StageElapsed = 0f;
            StageDuration = 0f;
            JumpPeakHeight = 0f;
            if (emitLandingImpact)
                EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaImpact, LandPosition);
        }

        void StepWindup(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, Unit curTarget, float dt, bool stunned, bool knocked)
        {
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();
            if (stunned || knocked)
            {
                FlipSha(sim, shaUnit, ownerHero, kiraF, null, -Simulation.SafeForward(shaUnit),
                    kbDist: 0f, kbHeight: 0f, flipDuration: kiraF.FlippedDuration, applyKnockback: false);
                return;
            }

            StageElapsed += dt;
            float trackCutoff = StageDuration * WindupTrackFraction;
            if (!TrajectoryLocked && StageElapsed < trackCutoff)
            {
                if (curTarget != null && curTarget.IsAlive && sim.IsVisibleTo(curTarget, ownerHero))
                {
                    if (sim.IsHarmPrevented(shaUnit, curTarget))
                    {
                        Stage = ShaStage.Chasing;
                        StageElapsed = 0f;
                        StageDuration = 0f;
                        TargetUnitId = -1;
                        kiraF.FocusedTargetId = -1;
                        return;
                    }
                    LandPosition = ClampPounceLand(sim, StartPosition, curTarget.Position, kiraF.MaxPounceRange);
                    if (Simulation.TryDirection(StartPosition, LandPosition, out var aimDir, out _))
                        Simulation.Face(shaUnit, aimDir, instant: false);
                }
            }
            else if (!TrajectoryLocked)
            {
                TrajectoryLocked = true;
                LandPosition = sim.ClampBlink(StartPosition, LandPosition);
                if (Simulation.TryDirection(StartPosition, LandPosition, out var lockDir, out _))
                    Simulation.Face(shaUnit, lockDir, instant: true);
            }

            if (StageElapsed + Simulation.Epsilon < StageDuration)
                return;

            LandPosition = sim.ClampBlink(StartPosition, LandPosition);
            Stage = ShaStage.Pouncing;
            StageElapsed = 0f;
            StageDuration = kiraF.PounceDuration;
            JumpPeakHeight = kiraF.PounceHeight;
            TrajectoryLocked = true;
            if (Simulation.TryDirection(StartPosition, LandPosition, out var leapDir, out _))
                Simulation.Face(shaUnit, leapDir, instant: true);
            EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaPounce, StartPosition);
        }

        void StepPouncing(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, float dt, bool stunned, bool knocked)
        {
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();
            if (stunned || knocked)
            {
                FlipSha(sim, shaUnit, ownerHero, kiraF, null, -Simulation.SafeForward(shaUnit),
                    kbDist: 0f, kbHeight: 0f, flipDuration: kiraF.FlippedDuration, applyKnockback: false);
                return;
            }

            StageElapsed += dt;
            float t = StageProgress;
            shaUnit.Position = Vector2.Lerp(StartPosition, LandPosition, t);
            if (StageElapsed + Simulation.Epsilon < StageDuration)
                return;

            shaUnit.Position = LandPosition;
            Stage = ShaStage.Fuse;
            StageElapsed = 0f;
            StageDuration = kiraF.FuseDuration;
            JumpPeakHeight = 0f;
            EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaImpact, LandPosition);
        }

        void StepFuse(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, float dt, bool stunned, bool knocked)
        {
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();
            if (stunned || knocked)
            {
                FlipSha(sim, shaUnit, ownerHero, kiraF, null, -Simulation.SafeForward(shaUnit),
                    kbDist: 0f, kbHeight: 0f, flipDuration: kiraF.FlippedDuration, applyKnockback: false);
                return;
            }

            StageElapsed += dt;
            if (StageElapsed + Simulation.Epsilon < StageDuration)
                return;

            TrajectoryLocked = false;
            InterceptDamageTaken = 0f;
            RearmRemaining = kiraF.RearmDelay;
            DetonateBlast(sim, shaUnit, ownerHero, kiraF, out bool parriedOrBlocked, out Vector2 recoilDir);

            if (!shaUnit.IsAlive) return;

            if (parriedOrBlocked)
            {
                FlipSha(sim, shaUnit, ownerHero, kiraF, null, recoilDir, kbDist: 260f, kbHeight: 95f,
                    flipDuration: Math.Max(0.95f, kiraF.FlippedDuration * 0.92f), applyKnockback: true);
                return;
            }

            Stage = ShaStage.RecoilHop;
            StageElapsed = 0f;
            StageDuration = RecoilHopDuration;
            JumpPeakHeight = RecoilHopHeight;
            StartPosition = shaUnit.Position;
            LandPosition = sim.ClampBlink(shaUnit.Position, shaUnit.Position + recoilDir * RecoilHopDistance);
        }

        void StepChasing(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, float dt, bool stunned, bool knocked)
        {
            if (stunned || knocked)
            {
                shaUnit.MoveTarget = null;
                shaUnit.moveWaypoints.Clear();
                CurrentChaseSpeed = kiraF.MinMoveSpeed;
                lastChaseHeading = default;
                ApplyShaCruiseSpeed(shaUnit, CurrentChaseSpeed);
                return;
            }

            bool rearming = RearmRemaining > Simulation.Epsilon;
            if (HasCommandPoint && CommandPointRemaining > Simulation.Epsilon)
            {
                TargetUnitId = -1;
                kiraF.FocusedTargetId = -1;
                var toCmd = CommandPoint - shaUnit.Position;
                float cmdDist = toCmd.Length();
                var cmdDir = cmdDist > 1e-3f ? toCmd / cmdDist : Simulation.SafeForward(shaUnit);

                if (!rearming && (cmdDist <= KiraTalents.NoWeaknessesCommandPounceRange || CommandPointRemaining <= 0.15f))
                {
                    var clamped = Simulation.ClampPointInRange(shaUnit.Position, CommandPoint, cmdDir, KiraTalents.NoWeaknessesCommandPounceRange);
                    var plannedLand = sim.ClampBlink(shaUnit.Position, clamped);
                    HasCommandPoint = false;
                    CommandPointRemaining = 0f;
                    BeginWindupTo(sim, shaUnit, ownerHero, kiraF, plannedLand, lockImmediately: true);
                    return;
                }

                float cmdTopSpeed = kiraF.ComputeShaSpeed(ownerHero, targetMarked: true, enraged: EnrageRemaining > Simulation.Epsilon);
                float cmdMinSpeed = Math.Min(kiraF.MinMoveSpeed, cmdTopSpeed);
                if (cmdDist > 14f)
                {
                    CurrentChaseSpeed = Math.Min(cmdTopSpeed, Math.Max(cmdMinSpeed, CurrentChaseSpeed + kiraF.Acceleration * 1.35f * dt));
                    ApplyShaCruiseSpeed(shaUnit, CurrentChaseSpeed);
                    var cmdFinalGoal = shaUnit.moveWaypoints.Count > 0
                        ? shaUnit.moveWaypoints[shaUnit.moveWaypoints.Count - 1]
                        : (shaUnit.MoveTarget ?? shaUnit.Position);
                    if (!shaUnit.MoveTarget.HasValue
                        || Vector2.DistanceSquared(cmdFinalGoal, CommandPoint) > RepathTargetDelta * RepathTargetDelta)
                    {
                        if (!sim.IssueMove(shaUnit, CommandPoint, allowCancel: false))
                        {
                            Simulation.Face(shaUnit, cmdDir, instant: false);
                            float step = Math.Min(cmdDist, shaUnit.CurrentMoveSpeed * dt);
                            shaUnit.Position = sim.ClampBlink(shaUnit.Position, shaUnit.Position + cmdDir * step);
                        }
                    }
                    if (shaUnit.MoveTarget is Vector2 cmdNext
                        && Simulation.TryDirection(shaUnit.Position, cmdNext, out var cmdStepDir, out _))
                        Simulation.Face(shaUnit, cmdStepDir, instant: false);
                    return;
                }

                shaUnit.MoveTarget = null;
                shaUnit.moveWaypoints.Clear();
                if (!rearming)
                {
                    HasCommandPoint = false;
                    CommandPointRemaining = 0f;
                    BeginWindupTo(sim, shaUnit, ownerHero, kiraF, sim.ClampBlink(shaUnit.Position, CommandPoint), lockImmediately: true);
                }
                return;
            }

            var bestTarget = SelectHighestHeatTarget(sim, shaUnit, ownerHero, kiraF.SearchRadius);
            TargetUnitId = bestTarget?.Id ?? -1;
            kiraF.FocusedTargetId = TargetUnitId;
            if (bestTarget == null)
            {
                shaUnit.MoveTarget = null;
                CurrentChaseSpeed = kiraF.MinMoveSpeed;
                lastChaseHeading = default;
                ApplyShaCruiseSpeed(shaUnit, CurrentChaseSpeed);
                return;
            }

            bool targetMarked = KiraHeatMarkModifier.Of(bestTarget) != null || bestTarget.FindModifier<BurnModifier>() != null;
            float topSpeed = kiraF.ComputeShaSpeed(ownerHero, targetMarked, enraged: EnrageRemaining > Simulation.Epsilon);
            float minSpeed = Math.Min(kiraF.MinMoveSpeed, topSpeed);

            var toTarget = bestTarget.Position - shaUnit.Position;
            float dist = toTarget.Length();
            var toDir = dist > 1e-3f ? toTarget / dist : Simulation.SafeForward(shaUnit);

            // Check pounce trigger first when rearmed and in range.
            if (!rearming && dist <= kiraF.PounceRange)
            {
                var plannedLand = ClampPounceLand(sim, shaUnit.Position, bestTarget.Position, kiraF.MaxPounceRange);
                float maxWallGap = kiraF.BlastRadius * 0.72f;
                if (Vector2.DistanceSquared(plannedLand, bestTarget.Position) <= maxWallGap * maxWallGap)
                {
                    Stage = ShaStage.Windup;
                    StageElapsed = 0f;
                    StageDuration = kiraF.WindupDuration;
                    JumpPeakHeight = 0f;
                    StartPosition = shaUnit.Position;
                    LandPosition = plannedLand;
                    TrajectoryLocked = false;
                    InterceptDamageTaken = 0f;
                    CurrentChaseSpeed = minSpeed;
                    lastChaseHeading = default;
                    shaUnit.MoveTarget = null;
                    shaUnit.moveWaypoints.Clear();
                    if (Simulation.TryDirection(shaUnit.Position, bestTarget.Position, out var faceDir, out _))
                        Simulation.Face(shaUnit, faceDir, instant: false);
                    EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaTelegraph, shaUnit.Position);
                    return;
                }
            }

            // Compute pursuit / standoff goal so SHA NEVER drives directly inside the enemy's model!
            Vector2 desiredGoal;
            float targetCruiseSpeed;
            if (rearming)
            {
                // Prowling standoff while bomb recharges: spiral smoothly out if too close, circle nose-first at ~190 u, chase if far.
                float orbitSign = (shaUnit.Id & 1) == 0 ? 1f : -1f;
                var tangent = new Vector2(-toDir.Y * orbitSign, toDir.X * orbitSign);
                if (dist <= StalkFarDistance)
                {
                    Vector2 orbitPos = bestTarget.Position - toDir * StalkIdealDistance + tangent * 120f;
                    desiredGoal = sim.ClampBlink(shaUnit.Position, orbitPos);
                    if (Vector2.DistanceSquared(shaUnit.Position, desiredGoal) < 40f * 40f)
                    {
                        Vector2 altOrbitPos = bestTarget.Position - toDir * StalkIdealDistance - tangent * 120f;
                        var altGoal = sim.ClampBlink(shaUnit.Position, altOrbitPos);
                        if (Vector2.DistanceSquared(shaUnit.Position, altGoal) > Vector2.DistanceSquared(shaUnit.Position, desiredGoal))
                            desiredGoal = altGoal;
                    }
                    targetCruiseSpeed = minSpeed + (topSpeed - minSpeed) * (dist < StalkMinDistance ? 0.35f : 0.28f);
                }
                else
                {
                    desiredGoal = bestTarget.Position - toDir * StalkIdealDistance;
                    targetCruiseSpeed = minSpeed + (topSpeed - minSpeed) * 0.55f;
                }
            }
            else
            {
                // Full aggressive acceleration toward the enemy, stopping cleanly outside their body radius!
                targetCruiseSpeed = topSpeed;
                if (dist > ChaseStopBuffer)
                {
                    desiredGoal = bestTarget.Position - toDir * (ChaseStopBuffer * 0.85f);
                }
                else
                {
                    // Already right next to target (e.g. corner wall blocking pounce): keep a slight separation buffer.
                    desiredGoal = sim.ClampBlink(shaUnit.Position, bestTarget.Position - toDir * StalkMinDistance);
                }
            }

            // Real tank momentum & acceleration: starts slow (210), ramps up smoothly, and bleeds speed on sharp turns!
            var goalDelta = desiredGoal - shaUnit.Position;
            float goalDist = goalDelta.Length();
            if (goalDist > 12f)
            {
                var moveHeading = goalDelta / goalDist;
                if (lastChaseHeading.LengthSquared() > 0.5f)
                {
                    float dot = Vector2.Dot(lastChaseHeading, moveHeading);
                    if (dot < 0.72f)
                    {
                        float turnLoss = (0.72f - Math.Clamp(dot, -1f, 0.72f)) * 150f;
                        CurrentChaseSpeed = Math.Max(minSpeed, CurrentChaseSpeed - turnLoss);
                    }
                }
                lastChaseHeading = moveHeading;

                float accel = kiraF.Acceleration * (targetMarked ? 1.28f : 1.0f);
                if (CurrentChaseSpeed < targetCruiseSpeed)
                    CurrentChaseSpeed = Math.Min(targetCruiseSpeed, CurrentChaseSpeed + accel * dt);
                else
                    CurrentChaseSpeed = Math.Max(targetCruiseSpeed, CurrentChaseSpeed - accel * 1.4f * dt);
            }
            else
            {
                CurrentChaseSpeed = Math.Max(minSpeed, CurrentChaseSpeed - kiraF.Acceleration * 1.6f * dt);
            }
            ApplyShaCruiseSpeed(shaUnit, CurrentChaseSpeed);

            if (goalDist <= 14f)
            {
                shaUnit.MoveTarget = null;
                shaUnit.moveWaypoints.Clear();
                Simulation.Face(shaUnit, toDir, instant: false);
                return;
            }

            var finalGoal = shaUnit.moveWaypoints.Count > 0
                ? shaUnit.moveWaypoints[shaUnit.moveWaypoints.Count - 1]
                : (shaUnit.MoveTarget ?? shaUnit.Position);
            if (!shaUnit.MoveTarget.HasValue
                || Vector2.DistanceSquared(finalGoal, desiredGoal) > RepathTargetDelta * RepathTargetDelta)
            {
                if (!sim.IssueMove(shaUnit, desiredGoal, allowCancel: false))
                {
                    var dir = goalDelta / goalDist;
                    Simulation.Face(shaUnit, dir, instant: false);
                    if (shaUnit.CurrentTurnRate < 0.1f
                        || Vector2.Dot(Simulation.SafeForward(shaUnit), dir) >= MinMoveAlignDot)
                    {
                        float step = Math.Min(goalDist, shaUnit.CurrentMoveSpeed * dt);
                        shaUnit.Position = sim.ClampBlink(shaUnit.Position, shaUnit.Position + dir * step);
                    }
                }
            }

            if (shaUnit.MoveTarget is Vector2 nextStep
                && Simulation.TryDirection(shaUnit.Position, nextStep, out var stepDir, out _))
            {
                Simulation.Face(shaUnit, stepDir, instant: false);
            }
            else if (!shaUnit.MoveTarget.HasValue)
            {
                Simulation.Face(shaUnit, toDir, instant: false);
            }
        }

        void ApplyShaCruiseSpeed(Unit shaUnit, float desiredSpeed)
        {
            if (MathF.Abs(lastConfiguredBaseSpeed - desiredSpeed) > 0.5f)
            {
                if (lastConfiguredBaseSpeed <= 0f || shaUnit.MoveSpeed >= lastConfiguredBaseSpeed - 0.5f)
                    shaUnit.MoveSpeed = desiredSpeed;
                lastConfiguredBaseSpeed = desiredSpeed;
            }
        }

        void FlipSha(
            Simulation sim,
            Unit shaUnit,
            Unit ownerHero,
            KiraF kiraF,
            Unit source,
            Vector2 pushDir,
            float kbDist,
            float kbHeight,
            float flipDuration,
            bool applyKnockback)
        {
            Stage = ShaStage.Flipped;
            StageElapsed = 0f;
            StageDuration = Math.Max(0.40f, flipDuration);
            JumpPeakHeight = 0f;
            TrajectoryLocked = false;
            InterceptDamageTaken = 0f;
            BurstStaggerDamage = 0f;
            BurstStaggerWindowRemaining = 0f;
            CurrentChaseSpeed = kiraF.MinMoveSpeed;
            lastChaseHeading = default;
            RearmRemaining = Math.Max(RearmRemaining, FlipRearmPenalty);
            HasCommandPoint = false;
            CommandPoint = default;
            CommandPointRemaining = 0f;
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();

            if (applyKnockback && kbDist > 1f)
                ApplyInternalKnockback(sim, shaUnit, source, pushDir, kbDist, 0.34f, kbHeight);

            ApplyLeftHandWeight(sim, ownerHero, kiraF, duration: Math.Max(0.45f, StageDuration));
            EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaFlipped, shaUnit.Position);
        }

        void ApplyInternalKnockback(Simulation sim, Unit shaUnit, Unit source, Vector2 pushDir, float distance, float duration, float height)
        {
            suppressOwnDisplace = true;
            try
            {
                sim.ApplyKnockback(shaUnit, source ?? shaUnit, pushDir, distance, duration, height: height, isDirect: false);
            }
            finally
            {
                suppressOwnDisplace = false;
            }
        }

        internal void EnrageFromSeveredHand(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF)
        {
            if (sim == null || !sim.IsAuthority || shaUnit == null || !shaUnit.IsAlive || kiraF == null) return;
            EnrageRemaining = Math.Max(EnrageRemaining, KiraTalents.SeveredHandShaEnrageDuration);
            RearmRemaining = 0f;
            if (Stage == ShaStage.Flipped || Stage == ShaStage.RightingHop)
            {
                Stage = ShaStage.Chasing;
                StageElapsed = 0f;
                StageDuration = 0f;
                JumpPeakHeight = 0f;
            }
            if (Stage == ShaStage.Chasing && !Simulation.IsEffectivelyStunned(shaUnit) && shaUnit.Knockback == null)
            {
                var bestTarget = SelectHighestHeatTarget(sim, shaUnit, ownerHero, kiraF.SearchRadius);
                if (bestTarget != null && Vector2.Distance(shaUnit.Position, bestTarget.Position) <= kiraF.PounceRange)
                {
                    TargetUnitId = bestTarget.Id;
                    var plannedLand = ClampPounceLand(sim, shaUnit.Position, bestTarget.Position, kiraF.MaxPounceRange);
                    BeginWindupTo(sim, shaUnit, ownerHero, kiraF, plannedLand, lockImmediately: false);
                }
            }
        }

        internal bool CanAcceptCommandControl(Unit shaUnit)
        {
            if (shaUnit == null || !shaUnit.IsAlive) return false;
            if (Simulation.IsEffectivelyStunned(shaUnit) || shaUnit.Knockback != null) return false;
            return Stage == ShaStage.Chasing
                || Stage == ShaStage.Windup
                || Stage == ShaStage.DeployHop
                || Stage == ShaStage.RecoilHop;
        }

        internal bool TryCommandControl(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, Vector2 aimPoint)
        {
            if (sim == null || !sim.IsAuthority || kiraF == null || !CanAcceptCommandControl(shaUnit)) return false;
            if (!Simulation.IsFinite(aimPoint)) return false;

            var dir = Simulation.SafeDirection(shaUnit.Position, aimPoint, Simulation.SafeForward(shaUnit), out _);
            var clamped = Simulation.ClampPointInRange(shaUnit.Position, aimPoint, dir, KiraTalents.NoWeaknessesCommandPounceRange);
            var plannedLand = sim.ClampBlink(shaUnit.Position, clamped);

            // Even if SHA is already locked on an enemy target in Windup, redirect the locked pounce immediately.
            if (Stage == ShaStage.Windup)
            {
                TargetUnitId = -1;
                kiraF.FocusedTargetId = -1;
                HasCommandPoint = false;
                CommandPointRemaining = 0f;
                StartPosition = shaUnit.Position;
                LandPosition = plannedLand;
                TrajectoryLocked = true;
                StageElapsed = Math.Min(StageElapsed, StageDuration * 0.35f);
                if (Simulation.TryDirection(shaUnit.Position, plannedLand, out var windDir, out _))
                    Simulation.Face(shaUnit, windDir, instant: true);
                EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaTelegraph, shaUnit.Position);
                return true;
            }

            // During DeployHop / RecoilHop or while rearming, store the manual command point to override target lock cleanly.
            if (Stage == ShaStage.DeployHop || Stage == ShaStage.RecoilHop || RearmRemaining > Simulation.Epsilon)
            {
                TargetUnitId = -1;
                kiraF.FocusedTargetId = -1;
                HasCommandPoint = true;
                CommandPoint = sim.Nav != null && sim.Nav.IsLoaded ? sim.ClampBlink(shaUnit.Position, aimPoint) : aimPoint;
                CommandPointRemaining = KiraTalents.NoWeaknessesCommandMoveDuration;
                return true;
            }

            // Chasing & rearmed: override any target lock and immediately launch a locked pounce toward the aimed point.
            TargetUnitId = -1;
            kiraF.FocusedTargetId = -1;
            HasCommandPoint = false;
            CommandPointRemaining = 0f;
            BeginWindupTo(sim, shaUnit, ownerHero, kiraF, plannedLand, lockImmediately: true);
            return true;
        }

        void BeginWindupTo(Simulation sim, Unit shaUnit, Unit ownerHero, KiraF kiraF, Vector2 plannedLand, bool lockImmediately)
        {
            Stage = ShaStage.Windup;
            StageElapsed = 0f;
            StageDuration = kiraF.WindupDuration;
            JumpPeakHeight = 0f;
            StartPosition = shaUnit.Position;
            LandPosition = plannedLand;
            TrajectoryLocked = lockImmediately;
            InterceptDamageTaken = 0f;
            CurrentChaseSpeed = kiraF.MinMoveSpeed;
            lastChaseHeading = default;
            shaUnit.MoveTarget = null;
            shaUnit.moveWaypoints.Clear();
            if (Simulation.TryDirection(shaUnit.Position, plannedLand, out var faceDir, out _))
                Simulation.Face(shaUnit, faceDir, instant: lockImmediately);
            EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaTelegraph, shaUnit.Position);
        }

        static void ApplyLeftHandWeight(Simulation sim, Unit ownerHero, KiraF kiraF, float duration)
        {
            if (sim == null || !sim.IsAuthority || ownerHero == null || !ownerHero.IsAlive || kiraF == null)
                return;
            if (ownerHero.HasTalent(KiraTalents.NoWeaknesses))
                return;
            var weight = sim.ApplyModifier<KiraLeftHandWeightModifier>(
                ownerHero, ownerHero, duration, isDirect: false, bypassInvulnerability: true);
            if (weight != null)
                weight.SlowPercent = kiraF.LeftHandSlowPercent;
        }

        static void EmitShaCue(Simulation sim, Unit ownerHero, KiraF kiraF, int cueCode, Vector2 pos)
        {
            if (sim == null || ownerHero == null || kiraF == null) return;
            int fIdx = ownerHero.abilities.IndexOf(kiraF);
            if (fIdx >= 0)
                sim.EmitEvent(ownerHero.Id, SimEventKind.AbilityCue, fIdx, position: pos, secondaryId: cueCode);
        }

        static Vector2 ClampPounceLand(Simulation sim, Vector2 start, Vector2 desired, float maxRange)
        {
            var delta = desired - start;
            float dist = delta.Length();
            if (dist > PounceLandingStopOffset + 10f)
            {
                float stopDist = Math.Min(maxRange, dist - PounceLandingStopOffset);
                desired = start + delta * (stopDist / dist);
            }
            else if (dist > 1e-4f)
            {
                // Point-blank hop: jump right next to them rather than clipping inside their torso.
                desired = start + (delta / dist) * Math.Min(20f, dist * 0.35f);
            }
            return sim.ClampBlink(start, desired);
        }

        static Unit SelectHighestHeatTarget(Simulation sim, Unit shaUnit, Unit ownerHero, float searchRadius)
        {
            float searchSq = searchRadius * searchRadius;
            Unit best = null;
            int bestTier = 0;
            float bestDistSq = float.PositiveInfinity;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!enemy.IsAlive || enemy.IsHiddenFromMap || enemy.SharesOwnerHealth) continue;
                if (enemy.Kind == UnitKind.Ward || enemy.Kind == UnitKind.Objective) continue;
                if (!sim.CanHitEnemy(ownerHero, enemy, isDirect: false) || sim.IsHarmPrevented(shaUnit, enemy)) continue;
                if (!sim.IsVisibleTo(enemy, ownerHero)) continue;

                float dSq = Vector2.DistanceSquared(shaUnit.Position, enemy.Position);
                if (dSq > searchSq) continue;

                int tier;
                if (KiraHeatMarkModifier.Of(enemy) != null || enemy.FindModifier<BurnModifier>() != null)
                {
                    tier = 3;
                }
                else if (enemy.Casting != null
                    || enemy.Dash != null
                    || (enemy.LastCastTick >= 0 && sim.Tick - enemy.LastCastTick <= RecentCombatHeatTicks)
                    || (enemy.LastDashEndTick >= 0 && sim.Tick - enemy.LastDashEndTick <= RecentCombatHeatTicks))
                {
                    tier = 2;
                }
                else
                {
                    tier = 1;
                }

                if (tier > bestTier || (tier == bestTier && dSq < bestDistSq - 1e-2f))
                {
                    best = enemy;
                    bestTier = tier;
                    bestDistSq = dSq;
                }
            }
            return best;
        }

        void DetonateBlast(
            Simulation sim,
            Unit shaUnit,
            Unit ownerHero,
            KiraF kiraF,
            out bool parriedOrBlocked,
            out Vector2 recoilDir)
        {
            parriedOrBlocked = false;
            recoilDir = -Simulation.SafeForward(shaUnit);

            EmitShaCue(sim, ownerHero, kiraF, KiraCue.ShaExplode, shaUnit.Position);

            bool noWeaknesses = ownerHero.HasTalent(KiraTalents.NoWeaknesses);
            int attackLvl = kiraF.EffectiveCombatLevel(ownerHero);
            float effBlastRadius = EffectiveBlastRadius(ownerHero, kiraF);
            float blastSq = effBlastRadius * effBlastRadius;
            float baseMult = kiraF.EffectiveBaseDamageMultiplier(ownerHero);
            float heatDmgScale = EffectiveHeatDamageScale(ownerHero);
            var kiraD = KiraD.Of(ownerHero);
            int markedHits = 0;

            using (sim.Acting(ownerHero, kiraF))
            {
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!enemy.IsAlive || enemy.IsHiddenFromMap || enemy.SharesOwnerHealth) continue;
                    if (enemy.IsProtected || enemy.IsComboProtected) continue;
                    if (!sim.CanHitEnemy(ownerHero, enemy, isDirect: false) || sim.IsHarmPrevented(shaUnit, enemy)) continue;
                    if (Vector2.DistanceSquared(shaUnit.Position, enemy.Position) > blastSq) continue;

                    bool hasHeatMark = KiraHeatMarkModifier.Of(enemy) != null;
                    float rawDmg = (baseMult + (hasHeatMark ? kiraF.MarkedBonusMultiplier : 0f))
                        * heatDmgScale
                        * ownerHero.Intelligence
                        * shaUnit.OutgoingDamageMultiplierFor(enemy);
                    var travel = Simulation.SafeDirection(shaUnit.Position, enemy.Position, Simulation.SafeForward(shaUnit), out _);
                    float estBlocked = sim.EstimateHitDamage(ownerHero, enemy, rawDmg, magical: true);
                    var def = sim.ResolveDefense(
                        enemy, attackLvl, travel, shaUnit.Position,
                        canParry: true, out _,
                        blockedDamage: estBlocked,
                        attackerAbility: kiraF,
                        attacker: ownerHero);
                    if (def != DefenseResult.NoDefense && def != DefenseResult.Pierced)
                    {
                        parriedOrBlocked = true;
                        recoilDir = -travel;
                        continue;
                    }

                    float dealt = sim.ApplyMagicalDamage(ownerHero, enemy, rawDmg, isDirect: false);
                    if (sim.WasHitCountered(ownerHero, enemy, dealt) || sim.WasHitIntercepted(ownerHero, enemy))
                    {
                        parriedOrBlocked = true;
                        recoilDir = -travel;
                        continue;
                    }

                    if (hasHeatMark) markedHits++;
                    if (enemy.IsAlive)
                    {
                        if (kiraF.StunDuration > 0f && CanStunBlastTarget(sim, ownerHero, enemy, attackLvl, kiraF))
                            sim.ApplyModifier<StunModifier>(enemy, ownerHero, kiraF.StunDuration, isDirect: false);
                        kiraD?.ApplyHeatMark(sim, ownerHero, enemy, isChainLink: false);
                    }
                }

                if (noWeaknesses)
                {
                    kiraD?.DetonateMinesInRadius(sim, ownerHero, shaUnit.Position, effBlastRadius, Simulation.SafeForward(shaUnit), applyKnockback: true, sourceAbility: kiraF);
                    Heat = Math.Clamp(
                        Heat * KiraTalents.NoWeaknessesPostBlastHeatKeepFraction + markedHits * KiraTalents.NoWeaknessesHeatPerMarkedHit,
                        0f,
                        KiraTalents.NoWeaknessesHeatMax);
                    if (markedHits > 0)
                        RearmRemaining = kiraF.RearmDelay * KiraTalents.NoWeaknessesMarkedRearmScale;
                }
            }
        }

        static bool CanStunBlastTarget(Simulation sim, Unit caster, Unit enemy, int attackLevel, Ability sourceAbility)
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
                int enemyDashLvl = Simulation.BoostLevelAgainst(
                    enemy, caster, enemy.Dash.Params.Level, enemy.Dash.Params.LevelClampDelta, minLevel: 0);
                int myLvl = Simulation.BoostLevelAgainst(caster, enemy, attackLevel, 0, minLevel: 1);
                if (enemyDashLvl > myLvl) return false;
                if (dashAb != null && dashAb.DeflectsClashingAttacks(enemy, enemy.Dash) && enemyDashLvl >= myLvl)
                    return false;
            }
            if (sim != null && sim.IsSkillControlIntercepted(caster, enemy, sourceAbility))
                return false;
            return true;
        }

        internal override bool HasSnapshotState =>
            Stage != ShaStage.Idle
            || StageElapsed > 0f
            || StageDuration > 0f
            || JumpPeakHeight > 0f
            || TargetUnitId >= 0
            || RearmRemaining > 0f
            || InterceptDamageTaken > 0f
            || BurstStaggerDamage > 0f
            || BurstStaggerWindowRemaining > 0f
            || PuntCooldownRemaining > 0f
            || TrajectoryLocked
            || CurrentChaseSpeed > 0f
            || Heat > 0f
            || EnrageRemaining > 0f
            || HasCommandPoint
            || CommandPointRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(StageElapsed);
            w.Write(StageDuration);
            w.Write(JumpPeakHeight);
            Simulation.Write(w, StartPosition);
            Simulation.Write(w, LandPosition);
            w.Write(TargetUnitId);
            w.Write(RearmRemaining);
            w.Write(InterceptDamageTaken);
            w.Write(PuntCooldownRemaining);
            w.Write(TrajectoryLocked);
            w.Write(CurrentChaseSpeed);
            w.Write(Heat);
            w.Write(EnrageRemaining);
            w.Write(HasCommandPoint);
            Simulation.Write(w, CommandPoint);
            w.Write(CommandPointRemaining);
            w.Write(BurstStaggerDamage);
            w.Write(BurstStaggerWindowRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stageByte = r.ReadByte();
            float elapsed = r.ReadSingle();
            float duration = r.ReadSingle();
            float peak = r.ReadSingle();
            Vector2 startPos = Simulation.ReadFiniteVector(r, "SHA start");
            Vector2 landPos = Simulation.ReadFiniteVector(r, "SHA land");
            int targetId = r.ReadInt32();
            float rearmRem = r.ReadSingle();
            float interceptDmg = r.ReadSingle();
            float puntCd = r.ReadSingle();
            bool locked = r.ReadBoolean();
            float chaseSpd = r.ReadSingle();
            float heat = r.ReadSingle();
            float enrage = r.ReadSingle();
            bool hasCmd = r.ReadBoolean();
            Vector2 cmdPt = Simulation.ReadFiniteVector(r, "SHA cmd");
            float cmdRem = r.ReadSingle();
            float burstDmg = r.ReadSingle();
            float burstWin = r.ReadSingle();
            if (stageByte > (byte)ShaStage.RightingHop
                || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 30f
                || !float.IsFinite(duration) || duration < 0f || duration > 30f
                || !float.IsFinite(peak) || peak < 0f || peak > 2000f
                || targetId < -1 || targetId >= sim.Units.Count
                || !float.IsFinite(rearmRem) || rearmRem < 0f || rearmRem > 30f
                || !float.IsFinite(interceptDmg) || interceptDmg < 0f || interceptDmg > 100000f
                || !float.IsFinite(puntCd) || puntCd < 0f || puntCd > 10f
                || !float.IsFinite(chaseSpd) || chaseSpd < 0f || chaseSpd > 3000f
                || !float.IsFinite(heat) || heat < 0f || heat > KiraTalents.NoWeaknessesHeatMax + 1f
                || !float.IsFinite(enrage) || enrage < 0f || enrage > 30f
                || !float.IsFinite(cmdRem) || cmdRem < 0f || cmdRem > 30f
                || !float.IsFinite(burstDmg) || burstDmg < 0f || burstDmg > 100000f
                || !float.IsFinite(burstWin) || burstWin < 0f || burstWin > 30f)
                throw new InvalidDataException("Bad SheerHeartAttackAbility state.");

            Stage = (ShaStage)stageByte;
            StageElapsed = elapsed;
            StageDuration = duration;
            JumpPeakHeight = peak;
            StartPosition = startPos;
            LandPosition = landPos;
            TargetUnitId = targetId;
            RearmRemaining = rearmRem;
            InterceptDamageTaken = interceptDmg;
            PuntCooldownRemaining = puntCd;
            TrajectoryLocked = locked;
            CurrentChaseSpeed = chaseSpd;
            Heat = heat;
            EnrageRemaining = enrage;
            HasCommandPoint = hasCmd;
            CommandPoint = cmdPt;
            CommandPointRemaining = cmdRem;
            BurstStaggerDamage = burstDmg;
            BurstStaggerWindowRemaining = burstWin;
            lastConfiguredBaseSpeed = caster?.MoveSpeed ?? 0f;
            var ownerHero = caster != null ? sim.GetUnit(caster.OwnerUnitId) : null;
            if (KiraF.Of(ownerHero) is KiraF kf)
            {
                cachedPounceDuration = kf.PounceDuration;
                cachedFuseDuration = kf.FuseDuration;
                cachedMinSpeed = kf.MinMoveSpeed;
                cachedMaxSpeed = kf.ComputeShaSpeed(ownerHero, targetMarked: true);
            }
        }

        internal override void ResetSnapshotState()
        {
            Stage = ShaStage.Idle;
            StageElapsed = 0f;
            StageDuration = 0f;
            JumpPeakHeight = 0f;
            StartPosition = default;
            LandPosition = default;
            TargetUnitId = -1;
            RearmRemaining = 0f;
            InterceptDamageTaken = 0f;
            BurstStaggerDamage = 0f;
            BurstStaggerWindowRemaining = 0f;
            PuntCooldownRemaining = 0f;
            TrajectoryLocked = false;
            CurrentChaseSpeed = 0f;
            Heat = 0f;
            EnrageRemaining = 0f;
            HasCommandPoint = false;
            CommandPoint = default;
            CommandPointRemaining = 0f;
            lastConfiguredBaseSpeed = 0f;
            lastChaseHeading = default;
        }
    }
}
