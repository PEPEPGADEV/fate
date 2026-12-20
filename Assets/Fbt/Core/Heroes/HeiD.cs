using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hei D: passive hides Hei's health bar from enemies as a black '?' bar. With yellow talent
    /// <see cref="HeiTalents.FakeDeath"/>, D also becomes an active trigger: while armed, incoming enemy damage
    /// is intercepted, Hei fakes his own death to enemies (corpse, fake kill feed, dead top bar), and leaps away
    /// in chameleon camouflage.
    /// </summary>
    public sealed class HeiD : Ability, IPassiveStatsAbility
    {
        public const string Name = "hei_d";

        public override bool IsCounterAbility(Unit caster) => HeiTalents.HasFakeDeath(caster);

        public const int CueArm = 1;
        public const int CueFakeDeath = 2;

        public float ArmDuration { get; set; } = HeiTalents.FakeDeathArmDuration;
        public float InvisDuration { get; set; } = HeiTalents.FakeDeathInvisDuration;
        public float LeapDistance { get; set; } = HeiTalents.FakeDeathLeapDistance;
        public float LeapSpeed { get; set; } = HeiTalents.FakeDeathLeapSpeed;
        public float MoveSpeedBonusPercent { get; set; } = HeiTalents.FakeDeathMoveSpeedBonusPercent;

        public float ArmedRemaining { get; private set; }
        public long LastFakeDeathTick { get; private set; } = -1;
        public bool IsArmed => ArmedRemaining > 1e-4f;

        public override bool IsPassive => true;
        public override bool IsPassiveFor(Unit caster) => !HeiTalents.HasFakeDeath(caster);
        public override bool AimOnHudClick => false;
        public override bool IsToggleOn(Unit caster) => IsArmed;
        public override bool CanUseWhileStunned => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => true;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner) => LastFakeDeathTick == sim.Tick;
        internal override bool HasSnapshotState => ArmedRemaining > 1e-4f;

        public static HeiD FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            return new HeiD
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0.0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", HeiTalents.FakeDeathCooldown),
                ArmDuration = Math.Max(0.5f, Kv1.Float(v, "arm_duration", HeiTalents.FakeDeathArmDuration)),
                InvisDuration = Math.Max(0.5f, Kv1.Float(v, "invis_duration", HeiTalents.FakeDeathInvisDuration)),
                LeapDistance = Math.Max(80f, Kv1.Float(v, "leap_distance", HeiTalents.FakeDeathLeapDistance)),
                LeapSpeed = Math.Max(300f, Kv1.Float(v, "leap_speed", HeiTalents.FakeDeathLeapSpeed)),
                MoveSpeedBonusPercent = Math.Max(0f, Kv1.Float(v, "move_speed_bonus_pct", HeiTalents.FakeDeathMoveSpeedBonusPercent)),
            };
        }

        public static HeiD Of(Unit unit) => unit?.FindAbility<HeiD>();

        public bool HidesHealthFromEnemies(Unit owner) => owner != null && !owner.ArePassivesDisabled;

        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            HeiTalents.HasContractorAgility(owner) ? HeiTalents.ContractorAgilityBonus : 0f;

        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            HeiTalents.HasBulletproofCoat(owner) ? HeiTalents.BulletproofCoatMaxHealthBonus : 0f;

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            HeiTalents.HasBulletproofCoat(owner) ? HeiTalents.BulletproofCoatMoveSpeedBonus : 0f;

        float IPassiveStatsAbility.VisionRadiusBonus(Unit owner) =>
            HeiTalents.HasNightEyes(owner) ? HeiTalents.NightEyesVisionBonus : 0f;

        float IPassiveStatsAbility.VisionRadiusBonus(Simulation sim, Unit owner)
        {
            float bonus = HeiTalents.HasNightEyes(owner) ? HeiTalents.NightEyesVisionBonus : 0f;
            if (sim != null && sim.IsNight && owner != null && !owner.ArePassivesDisabled)
                bonus += HeiTalents.NightPassiveVisionBonus;
            return bonus;
        }

        internal override bool CanAbsorbElectrifiedPropShock(Unit owner) => owner != null && owner.IsAlive;

        internal override void OnElectrifiedPropShock(Simulation sim, Unit owner, int propId, Vector2 propPos)
        {
            if (sim == null || !sim.IsAuthority || owner == null || !owner.IsAlive) return;
            float dur = HeiTalents.ElectricPropSurgeDuration
                + (HeiTalents.HasConductiveOverload(owner) ? HeiTalents.ConductiveOverloadPropSurgeDurationBonus : 0f);
            var existing = HeiShadowExitHasteModifier.Of(owner);
            bool keepShadowExit = existing != null
                && existing.SourceKind == HeiShadowExitHasteModifier.SourceShadowExit
                && existing.Remaining > dur;
            var haste = sim.ApplyModifier<HeiShadowExitHasteModifier>(owner, owner, dur, isDirect: false);
            if (haste != null)
            {
                haste.SpeedAbsolute = HeiTalents.ElectricPropSurgeMoveSpeed;
                if (!keepShadowExit)
                {
                    haste.TotalDuration = MathF.Max(haste.Remaining, dur);
                    haste.SourceKind = HeiShadowExitHasteModifier.SourceElectricSurge;
                }
            }
            HeiE.Of(owner)?.ExtendActiveAmbush(sim, owner, HeiTalents.ElectricPropSurgeExtendEDuration);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            HeiTalents.HasFakeDeath(caster) && !IsArmed;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            HeiTalents.HasFakeDeath(caster)
            && caster != null
            && caster.IsAlive
            && !caster.IsSilenced
            && !caster.HasModifierActionBlocker
            && IsReady
            && CanCast(sim, caster)
            && !(HeiR.Of(caster)?.BlocksActions(caster) == true);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (sim == null || caster == null || !HeiTalents.HasFakeDeath(caster))
                return false;
            bool stunned = caster.IsStunned
                || Simulation.IsEffectivelyStunned(caster)
                || HeiW.Of(caster)?.State == HeiGrappleState.StunFall;
            if (!stunned)
                return false;
            if (!CanUseInCurrentState(sim, caster))
                return false;

            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is InvisibleModifier)
                    caster.modifiers.RemoveAt(i);

            int idx = caster.abilities.IndexOf(this);
            ApplyCompleteCooldown(sim, caster);
            if (idx >= 0)
                sim.RecordCastStart(caster, idx);
            sim.NotifyCastObservers(caster, this);
            sim.TriggerBleedOnSkillCast(caster);
            if (!caster.IsAlive)
            {
                handled = true;
                return true;
            }
            if (idx >= 0)
                sim.RecordCastExecute(caster, idx);
            Execute(sim, caster, target);
            handled = true;
            return true;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsArmed && ArmDuration > 1e-4f)
            {
                remainingSeconds = ArmedRemaining;
                return Math.Clamp(ArmedRemaining / ArmDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!HeiTalents.HasFakeDeath(caster)) return;
            ArmedRemaining = ArmDuration;
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueArm);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsArmed) return;
            if (caster == null || !caster.IsAlive || !HeiTalents.HasFakeDeath(caster))
            {
                ArmedRemaining = 0f;
                return;
            }
            ArmedRemaining = MathF.Max(0f, ArmedRemaining - dt);
        }

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (!IsArmed || owner == null || !owner.IsAlive || !HeiTalents.HasFakeDeath(owner)) return false;
            if (!(amount > 0f) || source == null || source == owner || source.Team == owner.Team) return false;

            ArmedRemaining = 0f;
            LastFakeDeathTick = sim.Tick;

            var deathPos = owner.Position;
            var preFacing = Simulation.SafeForward(owner);
            var attackerHero = source.Kind == UnitKind.Hero ? source : sim.GetHero(source);
            int abilityCode = sim.activeDamageAbilityCode != int.MinValue
                ? sim.activeDamageAbilityCode
                : source == attackerHero && source.Dash != null ? source.Dash.AbilityIndex
                : source == attackerHero && source.LastExecuteTick == sim.Tick ? source.LastExecuteAbility
                : -1;

            if (owner.Casting != null)
                sim.CancelCast(owner, startCooldown: false);
            if (HeiW.Of(owner) is HeiW w && w.State != HeiGrappleState.Idle)
                w.CancelActive(sim, owner);
            HeiF.Of(owner)?.CancelActive(sim, owner);
            HeiT.Of(owner)?.CancelActive(sim, owner);
            HeiE.Of(owner)?.CancelActive(sim, owner);
            if (owner.Dash != null)
                sim.EndDash(owner, DashEnd.Interrupted);

            owner.Knockback = null;
            owner.MoveTarget = null;
            owner.AttackWardId = -1;
            owner.AttackSwingRemaining = 0f;
            owner.ClearPendingCast();
            owner.ClearPendingItem();

            sim.Dispel(owner, strong: false, buffs: false, debuffs: true);
            var fake = sim.ApplyModifier<HeiFakeDeathModifier>(owner, owner, InvisDuration, isDirect: true);
            if (fake != null)
            {
                fake.TotalDuration = InvisDuration;
                fake.BonusMoveSpeedPercent = MoveSpeedBonusPercent;
            }

            var leapDir = Simulation.SafeDirection(source.Position, deathPos, -preFacing, out _);
            Simulation.Face(owner, leapDir, instant: true);

            var dash = new DashParams
            {
                Duration = LeapSpeed > 1f ? LeapDistance / LeapSpeed + 0.04f : 0.30f,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            sim.StartDash(owner, this, deathPos + leapDir * LeapDistance, LeapSpeed, dash);

            sim.EmitEvent(
                owner.Id,
                SimEventKind.FakeHeroKilled,
                abilityCode,
                secondaryId: attackerHero != null ? attackerHero.Id : -1);

            int idx = owner.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, idx, position: deathPos, secondaryId: CueFakeDeath);

            return true;
        }

        void ClearState()
        {
            ArmedRemaining = 0f;
            LastFakeDeathTick = -1;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearState();
        internal override void CancelActive(Simulation sim, Unit caster) => ClearState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearState();

        internal override void WriteState(BinaryWriter w) => w.Write(ArmedRemaining);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ArmedRemaining = r.ReadSingle();
            if (!(ArmedRemaining >= 0f && ArmedRemaining <= 30f))
                throw new InvalidDataException("Bad HeiD snapshot state.");
        }

        internal override void ResetSnapshotState() => ClearState();
    }
}
