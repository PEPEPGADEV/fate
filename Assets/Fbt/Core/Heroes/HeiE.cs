using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei E: quick assassin dash (stopped by buildings by default; passes through buildings on the 1st dash with
    /// <see cref="HeiTalents.ShadowDouble"/>) that activates a caster-visible 450 u ambush radius
    /// (<see cref="HeiAmbushModifier"/>). Right-clicking / attacking an enemy inside the circle teleports Hei behind
    /// their back and delivers a lethal strike. With <see cref="HeiTalents.ShadowDouble"/>, grants building pass-through
    /// on the 1st dash, a second E dash within the ambush window (stopped by buildings), electrifies conductive street
    /// props Hei passes near while E (ambush or dash) is active, and spawns an opposite-side shadow clone during backstab strikes.
    /// </summary>
    public sealed class HeiE : Ability, IAttackUnitShadowAbility
    {
        public const string Name = "hei_e";

        public const int CueDash = 1;
        public const int CueBackstabFrom = 2;
        public const int CueBackstabHit = 3;
        public const int CueBackstabWindup = 4;
        public const int CueCloneWindup = 5;
        public const int CueCloneHit = 6;
        public const int CueElectrifyProp = 7;

        public int CombatLevel { get; set; } = 1;
        public float DashDistance { get; set; } = 520f;
        public float DashSpeed { get; set; } = 2100f;
        public float AmbushWindow { get; set; } = 2.5f;
        public float AmbushRadius { get; set; } = 450f;
        public float AmbushMoveSpeedBonus { get; set; } = 200f;
        public float StrikeAgiMult { get; set; } = 1.90f;
        public float BackstabWindup { get; set; } = 0.14f;
        public float BackstabHitRange { get; set; } = 320f;
        public float StrikeLock { get; set; } = 0.10f;
        public float BackOffset { get; set; } = 135f;

        public int PendingBackstabTargetId { get; private set; } = -1;
        public float PendingBackstabRemaining { get; private set; }
        public bool PendingCloneActive { get; private set; }
        public Vector2 PendingClonePosition { get; private set; }
        public float SecondDashRemaining { get; private set; }
        public float AmbushExtendBudget { get; private set; }
        public float AmbushExtendCooldown { get; private set; }
        public float PendingAmbushExtend { get; private set; }
        public float LaunchHeight { get; private set; }
        float pendingLaunchHeight;
        byte airStartZone;
        ushort airStartComponent;
        byte pendingAirStartZone;
        ushort pendingAirStartComponent;
        public bool HasSecondDash => SecondDashRemaining > 1e-4f;
        public bool IsBackstabWindingUp => PendingBackstabTargetId >= 0 && PendingBackstabRemaining > 1e-4f;

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        public override bool AimOnHudClick => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool AffectsUnitHeight => true;
        internal override bool GrantsFreePathingActive(Unit caster) =>
            LaunchHeight > 0.5f && caster != null && caster.Casting == this;
        internal override bool HasSnapshotState =>
            PendingBackstabTargetId >= 0 || PendingBackstabRemaining > 1e-4f || PendingCloneActive
            || SecondDashRemaining > 1e-4f || AmbushExtendBudget > 1e-4f || AmbushExtendCooldown > 1e-4f
            || PendingAmbushExtend > 1e-4f || LaunchHeight > 0.5f;

        public static HeiE FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiE
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(data, "CombatLevel", 1f)),
                CastTime = Kv1.Float(v, "custom_cast_time", 0.08f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 15.0f),
                DashDistance = Math.Max(100f, Kv1.Float(v, "dash_distance", 520f)),
                DashSpeed = Math.Max(300f, Kv1.Float(v, "dash_speed", 2100f)),
                AmbushWindow = Math.Max(0.5f, Kv1.Float(v, "ambush_window", 2.5f)),
                AmbushRadius = Math.Max(100f, Kv1.Float(v, "ambush_radius", 450f)),
                AmbushMoveSpeedBonus = Math.Clamp(Kv1.Float(v, "ambush_move_speed_bonus", 200f), 0f, 1000f),
                StrikeAgiMult = Math.Max(0f, Kv1.Float(v, "strike_agi_mult", 1.90f)),
                BackstabWindup = Math.Max(0f, Kv1.Float(v, "backstab_windup", 0.14f)),
                BackstabHitRange = Math.Max(120f, Kv1.Float(v, "backstab_hit_range", 320f)),
                StrikeLock = Math.Max(0f, Kv1.Float(v, "strike_lock", 0.10f)),
                BackOffset = Math.Max(48f, Kv1.Float(v, "back_offset", 135f)),
            };
        }

        public static HeiE Of(Unit unit) => unit?.FindAbility<HeiE>();

        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (HeiTalents.HasShadowStep(caster) ? HeiTalents.ShadowStepDashDistanceBonus : 0f);

        public float EffectiveAmbushRadius(Unit caster) =>
            AmbushRadius + (HeiTalents.HasShadowStep(caster) ? HeiTalents.ShadowStepAmbushRadiusBonus : 0f);

        public float EffectiveAmbushWindow(Unit caster) =>
            AmbushWindow + (HeiTalents.HasShadowStep(caster) ? HeiTalents.ShadowStepDurationBonus : 0f);

        public float RawStrikeDamage(Unit caster) => (caster?.Agility ?? 0f) * StrikeAgiMult;
        public float RawCloneStrikeDamage(Unit caster) => RawStrikeDamage(caster) * HeiTalents.ShadowDoubleDamageRatio;

        public override float AmbientRangeHintFor(Unit caster) =>
            HeiAmbushModifier.Of(caster) is HeiAmbushModifier ambush ? ambush.Radius : 0f;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float ambushWindow = EffectiveAmbushWindow(caster);
            if (HasSecondDash && ambushWindow > 1e-4f)
            {
                remainingSeconds = SecondDashRemaining;
                return Math.Clamp(SecondDashRemaining / ambushWindow, 0f, 1f);
            }
            if (HeiAmbushModifier.Of(caster) is HeiAmbushModifier ambush && ambush.TotalDuration > 0f && ambush.Remaining > 0f)
            {
                remainingSeconds = ambush.Remaining;
                return Math.Clamp(ambush.Remaining / ambush.TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (!HasSecondDash && HeiTalents.HasShadowDouble(caster))
            {
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown)
            {
                SecondDashRemaining = 0f;
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            }
        }

        public static bool CanCastFromW(Unit caster) =>
            HeiW.Of(caster) is HeiW w
            && w.IsAirborne
            && !w.IsGroundPulling
            && w.State != HeiGrappleState.StunFall
            && !w.IsAirComboActive
            && !w.TowSpinActive
            && !w.DaggerDiveActive
            && !w.AirTDropActive;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (CanCastFromW(caster))
                return sim != null && caster != null && caster.IsAlive
                    && !Simulation.IsEffectivelyStunned(caster)
                    && !caster.IsSilenced
                    && !caster.HasModifierActionBlocker
                    && IsReady
                    && CanCast(sim, caster)
                    && !HeiQ.HasNonGrappleActionBlocker(caster, HeiW.Of(caster));
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (sim == null || caster == null || !CanCastFromW(caster))
                return false;

            var w = HeiW.Of(caster);
            if (!IsReady || !CanCast(sim, caster) || !caster.IsAlive
                || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced
                || caster.HasModifierActionBlocker || caster.Casting != null || caster.LockRemaining > 0f
                || HeiQ.HasNonGrappleActionBlocker(caster, w))
            {
                handled = false;
                return true;
            }

            pendingLaunchHeight = MathF.Max(0f, sim.UnitHeight(caster));
            pendingAirStartZone = w.StartZone;
            pendingAirStartComponent = w.StartComponent;
            w.CancelActiveWithoutSettle(sim, caster);
            return false;
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            LaunchHeight = pendingLaunchHeight;
            airStartZone = pendingAirStartZone;
            airStartComponent = pendingAirStartComponent;
            pendingLaunchHeight = 0f;
            pendingAirStartZone = 0;
            pendingAirStartComponent = 0;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var dir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            bool wasAir = LaunchHeight > 0.5f;
            LaunchHeight = 0f;
            pendingLaunchHeight = 0f;
            airStartZone = 0;
            airStartComponent = 0;
            pendingAirStartZone = 0;
            pendingAirStartComponent = 0;
            if (wasAir && sim != null && caster != null && caster.IsAlive
                && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
            {
                caster.Position = sim.FindClearSpace(caster, caster.Position);
                caster.LastTeleportTick = sim.Tick;
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // Cleanly end any residual grapple slide/flight before dashing so ground E starts cleanly.
            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);

            float dashDistance = EffectiveDashDistance(caster);
            float ambushWindow = EffectiveAmbushWindow(caster);

            bool isSecondDash = HasSecondDash;
            if (isSecondDash)
            {
                SecondDashRemaining = 0f;
            }
            else
            {
                AmbushExtendBudget = HeiTalents.ElectricPropSurgeExtendEMaxTotal;
                AmbushExtendCooldown = 0f;
                PendingAmbushExtend = 0f;
                if (HeiTalents.HasShadowDouble(caster))
                    SecondDashRemaining = ambushWindow;
            }

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            if (sim.IsAuthority && caster.IsAlive)
                sim.ApplyModifier<InvisibleModifier>(caster, caster, ambushWindow, isDirect: true);

            bool airborneLaunch = LaunchHeight > 0.5f;
            Vector2 dest = caster.Position + dir * dashDistance;
            if (airborneLaunch && HeiW.Of(caster) is HeiW airW)
                dest = airW.ClampAirPoint(sim, caster.Position, dest);

            var dash = new DashParams
            {
                Duration = DashSpeed > 1f ? dashDistance / DashSpeed + 0.05f : 0.30f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = airborneLaunch
                    ? DashTerrainMode.PassThrough
                    : (!isSecondDash && HeiTalents.HasShadowDouble(caster)
                        ? DashTerrainMode.PassThroughAndSettle
                        : DashTerrainMode.Stop),
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, dest, DashSpeed, dash);

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueDash);

            // If pinned against a wall / arena edge and StartDash could not begin, keep air glide if airborne and grant ambush.
            if (caster.Dash == null)
            {
                float savedAirH = LaunchHeight;
                byte savedZone = airStartZone;
                ushort savedComp = airStartComponent;
                LaunchHeight = 0f;
                airStartZone = 0;
                airStartComponent = 0;
                GrantAmbushWindow(sim, caster);
                if (airborneLaunch)
                    HeiW.Of(caster)?.ResumeAirGlide(sim, caster, savedAirH, Vector2.Zero, 40f, savedZone, savedComp);
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            float airH = LaunchHeight;
            byte zone = airStartZone;
            ushort comp = airStartComponent;
            LaunchHeight = 0f;
            airStartZone = 0;
            airStartComponent = 0;
            if (!caster.IsAlive) return;

            bool completed = reason == DashEnd.Completed || reason == DashEnd.Duration || reason == DashEnd.Blocked;
            if (completed)
                GrantAmbushWindow(sim, caster);

            if (airH > 0.5f)
            {
                if (completed)
                {
                    Vector2 glideDir = dash != null
                        ? Simulation.SafeDirection(dash.From, dash.Destination, caster.Facing, out _)
                        : Simulation.SafeForward(caster);
                    HeiW.Of(caster)?.ResumeAirGlide(sim, caster, airH, glideDir * 520f, velZ: 60f, zone, comp);
                }
                else if (sim != null && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(caster.Position.X, caster.Position.Y))
                {
                    caster.Position = sim.FindClearSpace(caster, caster.Position);
                    caster.LastTeleportTick = sim.Tick;
                }
            }
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || LaunchHeight <= 0.5f) return 0f;
            if (owner.Casting == this) return LaunchHeight;
            if (owner.Dash is DashState d && d.AbilityIndex >= 0
                && d.AbilityIndex < owner.abilities.Count && owner.abilities[d.AbilityIndex] == this)
                return LaunchHeight;
            return 0f;
        }

        void GrantAmbushWindow(Simulation sim, Unit caster)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;
            float pendingBonus = PendingAmbushExtend;
            PendingAmbushExtend = 0f;
            float ambushWindow = MathF.Min(20f, EffectiveAmbushWindow(caster) + pendingBonus);
            float ambushRadius = EffectiveAmbushRadius(caster);
            var mod = sim.ApplyModifier<HeiAmbushModifier>(caster, caster, ambushWindow, isDirect: true);
            if (mod != null)
            {
                mod.TotalDuration = MathF.Min(20f, MathF.Max(ambushWindow, mod.Remaining));
                mod.Radius = ambushRadius;
                mod.BonusMoveSpeed = AmbushMoveSpeedBonus;
            }
            sim.ApplyModifier<InvisibleModifier>(caster, caster, ambushWindow, isDirect: true);
        }

        internal bool ExtendActiveAmbush(Simulation sim, Unit caster, float seconds)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return false;
            if (!(seconds > 1e-4f) || AmbushExtendCooldown > 1e-4f || AmbushExtendBudget <= 1e-4f) return false;

            var ambush = HeiAmbushModifier.Of(caster);
            int selfIdx = caster.abilities.IndexOf(this);
            bool inEDash = caster.Dash != null && selfIdx >= 0 && caster.Dash.AbilityIndex == selfIdx;
            if ((ambush == null || ambush.Remaining <= 1e-4f) && !inEDash) return false;

            float bonus = MathF.Min(seconds, AmbushExtendBudget);
            if (bonus <= 1e-4f) return false;

            AmbushExtendBudget = MathF.Max(0f, AmbushExtendBudget - bonus);
            AmbushExtendCooldown = HeiTalents.ElectricPropSurgeExtendEIcd;

            if (ambush != null && ambush.Remaining > 1e-4f)
            {
                ambush.Remaining = MathF.Min(20f, ambush.Remaining + bonus);
                ambush.TotalDuration = MathF.Min(20f, MathF.Max(ambush.TotalDuration, ambush.Remaining));
            }
            else if (inEDash)
            {
                PendingAmbushExtend = MathF.Min(HeiTalents.ElectricPropSurgeExtendEMaxTotal, PendingAmbushExtend + bonus);
            }

            for (int i = 0; i < caster.modifiers.Count; i++)
            {
                if (caster.modifiers[i] is InvisibleModifier inv && inv.Remaining > 1e-4f)
                    inv.Remaining = MathF.Min(20f, inv.Remaining + bonus);
            }

            if (HasSecondDash)
                SecondDashRemaining = MathF.Min(20f, SecondDashRemaining + bonus);

            return true;
        }

        bool IAttackUnitShadowAbility.TryStartAttackUnitShadow(Simulation sim, Unit caster, Unit target) =>
            TryTriggerBackstab(sim, caster, target);

        void IAttackUnitShadowAbility.CancelShadow(Unit caster) { }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearAllState();
                return;
            }

            if (AmbushExtendCooldown > 0f)
                AmbushExtendCooldown = MathF.Max(0f, AmbushExtendCooldown - dt);

            if (SecondDashRemaining > 0f && caster.Casting != this)
            {
                if (!HeiTalents.HasShadowDouble(caster))
                {
                    SecondDashRemaining = 0f;
                    if (CooldownRemaining <= 0f)
                        CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                }
                else
                {
                    SecondDashRemaining = MathF.Max(0f, SecondDashRemaining - dt);
                    if (SecondDashRemaining <= 1e-4f)
                    {
                        SecondDashRemaining = 0f;
                        if (CooldownRemaining <= 0f)
                            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                    }
                }
            }

            bool inAmbush = HeiAmbushModifier.Of(caster) != null;
            int selfIdx = caster.abilities.IndexOf(this);
            bool inEDash = caster.Dash != null && selfIdx >= 0 && caster.Dash.AbilityIndex == selfIdx;
            if (!inAmbush && !inEDash && !HasSecondDash
                && (AmbushExtendBudget > 0f || AmbushExtendCooldown > 0f || PendingAmbushExtend > 0f))
            {
                AmbushExtendBudget = 0f;
                AmbushExtendCooldown = 0f;
                PendingAmbushExtend = 0f;
            }

            if (HeiTalents.HasShadowDouble(caster) && !sim.Rounds.InBuyPhase && !caster.IsHiddenFromMap)
                StepShadowDoublePropElectrify(sim, caster, inAmbush, inEDash, selfIdx);

            if (PendingBackstabTargetId >= 0)
            {
                if (caster.IsStunned || caster.IsDisarmed)
                {
                    ClearPendingBackstab();
                    return;
                }

                var pendingTarget = sim.GetUnit(PendingBackstabTargetId);
                if (pendingTarget != null && pendingTarget.IsAlive)
                {
                    var faceDir = Simulation.SafeDirection(caster.Position, pendingTarget.Position, caster.Facing, out _);
                    Simulation.Face(caster, faceDir, instant: true);
                }

                PendingBackstabRemaining = Math.Max(0f, PendingBackstabRemaining - dt);
                if (PendingBackstabRemaining <= 1e-4f)
                    CompleteBackstabStrike(sim, caster);
                return;
            }

            // If the player right-clicked an enemy outside 450 u and chased them into range while ambush is active,
            // trigger the backstab blink the instant the target enters the 450 u ring.
            if (caster.AttackWardId < 0) return;
            if (!Simulation.CanAct(caster)) return;
            if (HeiAmbushModifier.Of(caster) == null) return;
            var target = sim.GetUnit(caster.AttackWardId);
            if (target != null)
                TryTriggerBackstab(sim, caster, target);
        }

        internal bool TryTriggerBackstab(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null || !caster.IsAlive) return false;
            if (PendingBackstabTargetId >= 0) return false;
            if (caster.IsDisarmed || caster.IsTeleportLocked || caster.IsAnchored) return false;
            var ambush = HeiAmbushModifier.Of(caster);
            if (ambush == null) return false;
            if (target.Kind == UnitKind.Ward || !target.IsAlive || target.Team == caster.Team
                || !target.IsTargetable || !sim.IsVisibleTo(target, caster))
                return false;

            float radius = ambush.Radius > 0f ? ambush.Radius : EffectiveAmbushRadius(caster);
            var seenPos = sim.SeenPosition(caster, target);
            if (Vector2.DistanceSquared(caster.Position, seenPos) > radius * radius)
                return false;

            BeginBackstab(sim, caster, target);
            return true;
        }

        void BeginBackstab(Simulation sim, Unit caster, Unit target)
        {
            if (HeiW.Of(caster) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, caster);
            var fromPos = caster.Position;
            var targetFwd = Simulation.SafeForward(target);
            var backSpot = FindBackSpot(sim, target, targetFwd, BackOffset);

            // Consume ambush buff on both authority and mirror.
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is HeiAmbushModifier)
                    caster.modifiers.RemoveAt(i);
            AmbushExtendBudget = 0f;
            AmbushExtendCooldown = 0f;
            PendingAmbushExtend = 0f;

            caster.Position = backSpot;
            var strikeDir = Simulation.SafeDirection(backSpot, target.Position, targetFwd, out _);
            Simulation.Face(caster, strikeDir, instant: true);
            caster.LastTeleportTick = sim.Tick;
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.modifiers.RemoveAll(m => m is InvisibleModifier);

            bool spawnClone = HeiTalents.HasShadowDouble(caster);
            Vector2 cloneSpot = default;
            if (spawnClone)
            {
                // Spawn the shadow clone directly on the opposite side of the target from Hei's strike position.
                var oppositeDir = Simulation.SafeDirection(backSpot, target.Position, targetFwd, out _);
                cloneSpot = FindSpotAlongDirection(sim, target.Position, oppositeDir, BackOffset);
            }

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
            {
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: fromPos, secondaryId: CueBackstabFrom);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: target.Position, secondaryId: CueBackstabWindup);
                if (spawnClone)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: cloneSpot, secondaryId: CueCloneWindup);
            }

            PendingCloneActive = spawnClone;
            PendingClonePosition = cloneSpot;

            if (BackstabWindup > 1e-4f)
            {
                PendingBackstabTargetId = target.Id;
                PendingBackstabRemaining = BackstabWindup;
                caster.LockRemaining = Math.Max(caster.LockRemaining, BackstabWindup);
            }
            else
            {
                PendingBackstabTargetId = target.Id;
                PendingBackstabRemaining = 0f;
                CompleteBackstabStrike(sim, caster);
            }
        }

        void CompleteBackstabStrike(Simulation sim, Unit caster)
        {
            int targetId = PendingBackstabTargetId;
            bool hadClone = PendingCloneActive;
            Vector2 clonePos = PendingClonePosition;
            ClearPendingBackstab();

            var target = targetId >= 0 ? sim.GetUnit(targetId) : null;
            Vector2 hitPos = caster.Position + Simulation.SafeForward(caster) * BackOffset;
            Vector2 strikeDir = Simulation.SafeForward(caster);
            bool inReach = target != null && target.IsAlive && target.IsTargetable
                && Vector2.DistanceSquared(caster.Position, target.Position) <= BackstabHitRange * BackstabHitRange;

            if (inReach)
            {
                hitPos = target.Position;
                strikeDir = Simulation.SafeDirection(caster.Position, target.Position, strikeDir, out _);
                Simulation.Face(caster, strikeDir, instant: true);
            }

            if (StrikeLock > 0f)
                caster.LockRemaining = Math.Max(caster.LockRemaining, StrikeLock);

            if (!inReach || !sim.CanAffect(caster, target, isDirect: true))
                return;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
            {
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueBackstabHit);
                if (hadClone)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: hitPos, secondaryId: CueCloneHit);
            }

            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawStrikeDamage(caster);
            ApplyBackstabHit(sim, caster, target, level, clampDelta, rawDmg, strikeDir, caster.Position);

            // Yellow talent (Shadow Double): opposite-side shadow clone executes its own directional strike.
            if (hadClone && target.IsAlive && target.IsTargetable && sim.CanAffect(caster, target, isDirect: true)
                && Vector2.DistanceSquared(clonePos, target.Position) <= BackstabHitRange * BackstabHitRange)
            {
                var cloneStrikeDir = Simulation.SafeDirection(clonePos, target.Position, -strikeDir, out _);
                float cloneDmg = RawCloneStrikeDamage(caster);
                ApplyBackstabHit(sim, caster, target, level, clampDelta, cloneDmg, cloneStrikeDir, clonePos);
            }
        }

        void ApplyBackstabHit(
            Simulation sim,
            Unit caster,
            Unit target,
            int level,
            int clampDelta,
            float rawDmg,
            Vector2 strikeDir,
            Vector2 attackerOrigin)
        {
            float estDmg = sim.EstimateHitDamage(caster, target, rawDmg, magical: true);
            var def = sim.ResolveDefense(target, level, strikeDir, attackerOrigin,
                canParry: true, out _, isProjectile: false, blockedDamage: estDmg,
                attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                return;

            if (sim.IsAuthority && rawDmg > 0f)
            {
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Ability;
                try { sim.ApplyMagicalDamage(caster, target, rawDmg, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }
            }
        }

        void StepShadowDoublePropElectrify(Simulation sim, Unit caster, bool inAmbush, bool inEDash, int selfIdx)
        {
            if (!inAmbush && !inEDash) return;

            int abilityIdx = selfIdx;
            float extraRadius = HeiTalents.ShadowDoubleElectrifyRadius;
            float shockDamage = caster.Agility * HeiTalents.ShadowDoubleElectrifyAgiMult;
            var casterPos = caster.Position;

            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State == DynamicPropState.InFlight || dp.State == DynamicPropState.Broken) continue;
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float reach = dp.Radius + extraRadius;
                if (Vector2.DistanceSquared(casterPos, dp.Position) > reach * reach) continue;
                TryElectrifyNearbyProp(sim, caster, dp.Id, dp.Position, shockDamage, ref abilityIdx);
            }

            var nav = sim.Nav;
            if (nav != null && nav.PropCount > 0)
            {
                bool allowClutter = sim.HasInteractivePropBatter();
                var props = nav.Props;
                foreach (int i in nav.QueryPropsInRadius(casterPos, extraRadius))
                {
                    var pr = props[i];
                    if (!MapPropDef.IsConductiveKind(pr.Kind)) continue;
                    float reach = pr.Radius + extraRadius;
                    if (Vector2.DistanceSquared(casterPos, pr.Position) > reach * reach) continue;
                    if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                    if (sim.FindDynamicProp(pr.Id) != null) continue;
                    TryElectrifyNearbyProp(sim, caster, pr.Id, pr.Position, shockDamage, ref abilityIdx);
                }
            }
        }

        void TryElectrifyNearbyProp(Simulation sim, Unit caster, int propId, Vector2 propPos, float shockDamage, ref int abilityIdx)
        {
            if (sim.TryGetElectrifiedProp(propId, out var ep) && ep.CasterId == caster.Id && ep.Remaining > 0.25f)
                return;
            sim.ElectrifyMapProp(
                propId,
                caster,
                HeiTalents.ShadowDoubleElectrifyDuration,
                HeiTalents.ShadowDoubleElectrifyShockRange,
                shockDamage,
                HeiTalents.ShadowDoubleElectrifyStun,
                shockSlowPercent: HeiTalents.ElectrifiedPropSlowPercent,
                shockSlowDuration: HeiTalents.ElectrifiedPropSlowDuration);
            if (abilityIdx < 0)
                abilityIdx = caster.abilities.IndexOf(this);
            if (abilityIdx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIdx, position: propPos, secondaryId: CueElectrifyProp);
        }

        void ClearPendingBackstab()
        {
            PendingBackstabTargetId = -1;
            PendingBackstabRemaining = 0f;
            PendingCloneActive = false;
            PendingClonePosition = default;
        }

        void ClearAllState()
        {
            ClearPendingBackstab();
            SecondDashRemaining = 0f;
            AmbushExtendBudget = 0f;
            AmbushExtendCooldown = 0f;
            PendingAmbushExtend = 0f;
            LaunchHeight = 0f;
            pendingLaunchHeight = 0f;
            airStartZone = 0;
            airStartComponent = 0;
            pendingAirStartZone = 0;
            pendingAirStartComponent = 0;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearAllState();
        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ClearPendingBackstab();
            LaunchHeight = 0f;
            pendingLaunchHeight = 0f;
            airStartZone = 0;
            airStartComponent = 0;
            pendingAirStartZone = 0;
            pendingAirStartComponent = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingBackstabTargetId);
            w.Write(PendingBackstabRemaining);
            w.Write(PendingCloneActive);
            if (PendingCloneActive)
            {
                w.Write(PendingClonePosition.X);
                w.Write(PendingClonePosition.Y);
            }
            w.Write(SecondDashRemaining);
            w.Write(AmbushExtendBudget);
            w.Write(AmbushExtendCooldown);
            w.Write(PendingAmbushExtend);
            w.Write(LaunchHeight);
            if (LaunchHeight > 0.5f)
            {
                w.Write(airStartZone);
                w.Write(airStartComponent);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingBackstabTargetId = r.ReadInt32();
            PendingBackstabRemaining = r.ReadSingle();
            PendingCloneActive = r.ReadBoolean();
            PendingClonePosition = PendingCloneActive ? new Vector2(r.ReadSingle(), r.ReadSingle()) : default;
            SecondDashRemaining = r.ReadSingle();
            AmbushExtendBudget = r.ReadSingle();
            AmbushExtendCooldown = r.ReadSingle();
            PendingAmbushExtend = r.ReadSingle();
            LaunchHeight = r.ReadSingle();
            pendingLaunchHeight = 0f;
            if (!float.IsFinite(LaunchHeight) || LaunchHeight < 0f || LaunchHeight > 3000f)
                throw new InvalidDataException("Bad HeiE snapshot state.");
            if (LaunchHeight > 0.5f)
            {
                airStartZone = r.ReadByte();
                airStartComponent = r.ReadUInt16();
            }
            else
            {
                airStartZone = 0;
                airStartComponent = 0;
            }
            pendingAirStartZone = 0;
            pendingAirStartComponent = 0;
            if (PendingBackstabTargetId < -1
                || !(PendingBackstabRemaining >= 0f && PendingBackstabRemaining <= 5f)
                || (PendingCloneActive && !Simulation.IsFinite(PendingClonePosition))
                || !(SecondDashRemaining >= 0f && SecondDashRemaining <= 30f)
                || !(AmbushExtendBudget >= 0f && AmbushExtendBudget <= 20f)
                || !(AmbushExtendCooldown >= 0f && AmbushExtendCooldown <= 10f)
                || !(PendingAmbushExtend >= 0f && PendingAmbushExtend <= 20f)
                || airStartZone > MapNavGrid.MaxZoneId)
                throw new InvalidDataException("Bad HeiE snapshot state.");
        }

        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearAllState();
        internal override void ResetSnapshotState() => ClearAllState();

        static Vector2 FindBackSpot(Simulation sim, Unit target, Vector2 targetFwd, float backOffset) =>
            FindSpotAlongDirection(sim, target.Position, -targetFwd, backOffset);

        static Vector2 FindSpotAlongDirection(Simulation sim, Vector2 center, Vector2 dir, float offset)
        {
            var nav = sim.Nav;
            float baseAngle = MathF.Atan2(dir.Y, dir.X);
            if (nav == null || !nav.IsLoaded)
                return center + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * offset;

            ReadOnlySpan<float> offsets = stackalloc float[] { 0f, 0.55f, -0.55f, 1.10f, -1.10f, 1.75f, -1.75f };
            ReadOnlySpan<float> dists = stackalloc float[] { offset, MathF.Min(offset, 95f), MathF.Min(offset, 68f) };
            for (int d = 0; d < dists.Length; d++)
            {
                for (int i = 0; i < offsets.Length; i++)
                {
                    float a = baseAngle + offsets[i];
                    var cand = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dists[d];
                    if (nav.TraceSegment(center, cand, out _))
                        return cand;
                }
            }
            return center;
        }
    }
}
