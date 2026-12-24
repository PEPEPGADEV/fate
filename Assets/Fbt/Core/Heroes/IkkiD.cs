using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed class IkkiD : Ability, IAttackClockCaptor, IPassiveStatsAbility
    {
        public const string Name = "ikki_d_passive";
        public float Radius { get; set; }
        public float SlowPercent { get; set; }
        public float SlowDuration { get; set; }
        public float TalentedPassiveCooldown { get; set; } = 15f;
        public float ActiveCooldown { get; set; } = 45f;
        public float ActiveDuration { get; set; } = 3f;
        public float ActiveProcReduction { get; set; } = 0.5f;
        public long LastProcTick { get; internal set; } = -1;
        /// <summary>Remaining seconds of Yellow 1 clickable D overdrive (no proc CD, -0.5 s per proc).</summary>
        public float ActiveRemaining { get; internal set; }
        /// <summary>Independent passive proc cooldown while Yellow 1 is unlocked (15 s).</summary>
        public float PassiveCooldownRemaining { get; internal set; }

        public bool IsActiveWindow => ActiveRemaining > 1e-4f;
        public override bool IsPassive => true;
        public override bool IsPassiveFor(Unit caster) => !IkkiTalents.HasPhantomStrike(caster);
        internal override bool HasActiveForm => true;
        internal override bool TicksCooldownWhileDead => true;
        internal override bool TicksOrdinaryCooldown => false;
        internal override bool PreservesMoveOnCast => true;
        public float EffectiveRadius(Unit caster) =>
            Radius > 0f ? Radius + (IkkiTalents.HasFirstLevelEye(caster) ? IkkiTalents.FirstLevelEyeDRadiusBonus : 0f) : 0f;
        public float EffectiveSlowDuration(Unit caster) =>
            SlowDuration + (IkkiTalents.HasFirstLevelEye(caster) ? IkkiTalents.FirstLevelEyeDSlowDurationBonus : 0f);
        public override float RangeHint => Radius;
        public override float RangeHintFor(Unit caster) => EffectiveRadius(caster);

        // White talent stat bonuses are inherent hero stats and must never be gated on ArePassivesDisabled.
        float IPassiveStatsAbility.AgilityBonus(Unit owner) =>
            IkkiTalents.HasHonedTechnique(owner) ? IkkiTalents.HonedTechniqueAgilityBonus : 0f;
        float IPassiveStatsAbility.MaxHealthBonus(Unit owner) =>
            IkkiTalents.HasSwordsmanVigor(owner) ? IkkiTalents.SwordsmanVigorMaxHealthBonus : 0f;
        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            IkkiTalents.HasShuraStride(owner) ? IkkiTalents.ShuraStrideMoveSpeedBonus : 0f;

        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster)
                ? (caster != null ? ActiveCooldown * caster.CooldownMultiplier : ActiveCooldown)
                : base.EffectiveCooldown(caster);

        public float EffectivePassiveCooldown(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster) ? TalentedPassiveCooldown : Cooldown;

        public float GetPassiveCooldownRemaining(Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster) ? PassiveCooldownRemaining : CooldownRemaining;

        public bool IsPassiveReady(Simulation sim, Unit caster) =>
            (sim != null && sim.Wtf) || GetPassiveCooldownRemaining(caster) <= 0f;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster) && !IsActiveWindow;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            IkkiTalents.HasPhantomStrike(caster)
                ? (Simulation.CanAct(caster) && IsReady && !IsActiveWindow)
                : IsReady;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsActiveWindow && ActiveDuration > 0f)
            {
                remainingSeconds = ActiveRemaining;
                return Math.Clamp(ActiveRemaining / ActiveDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override (float remaining, float total) ChargeCooldown =>
            PassiveCooldownRemaining > 0f && TalentedPassiveCooldown > 0f
                ? (PassiveCooldownRemaining, TalentedPassiveCooldown)
                : (0f, 0f);

        public static IkkiD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new IkkiD
            {
                Radius = HeroData.Value(Name, "radius"),
                SlowPercent = HeroData.Value(Name, "slow_pct"),
                SlowDuration = HeroData.Value(Name, "slow_duration"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                TalentedPassiveCooldown = Kv1.Float(values, "talented_passive_cooldown", 15f),
                ActiveCooldown = Kv1.Float(values, "active_cooldown", 45f),
                ActiveDuration = Kv1.Float(values, "active_duration", 3f),
                ActiveProcReduction = Kv1.Float(values, "active_proc_reduction", 0.5f),
            };
        }

        public static IkkiD Of(Unit unit) => unit?.FindAbility<IkkiD>();

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            ActiveRemaining = ActiveDuration;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (ActiveRemaining > 0f)
                ActiveRemaining = ActiveRemaining - dt <= 1e-4f ? 0f : ActiveRemaining - dt;
        }

        internal void SyncTalents(Unit caster, int unlockedNodeIndex)
        {
            if (IkkiTalents.HasPhantomStrike(caster))
            {
                if (unlockedNodeIndex == IkkiTalents.PhantomStrike)
                {
                    if (CooldownRemaining > 0f)
                        PassiveCooldownRemaining = Math.Min(CooldownRemaining, TalentedPassiveCooldown);
                    CooldownRemaining = 0f;
                }
            }
            else
            {
                ActiveRemaining = 0f;
                if (PassiveCooldownRemaining > 0f)
                {
                    CooldownRemaining = PassiveCooldownRemaining;
                    PassiveCooldownRemaining = 0f;
                }
                else if (CooldownRemaining > Cooldown)
                {
                    CooldownRemaining = 0f;
                }
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ActiveRemaining = 0f;
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ActiveRemaining = 0f;
            PassiveCooldownRemaining = 0f;
        }

        internal override bool HasSnapshotState =>
            LastProcTick != -1 || ActiveRemaining > 0f || PassiveCooldownRemaining > 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(LastProcTick);
            w.Write(ActiveRemaining);
            w.Write(PassiveCooldownRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            LastProcTick = r.ReadInt64();
            ActiveRemaining = r.ReadSingle();
            PassiveCooldownRemaining = r.ReadSingle();
            if (LastProcTick < -1 || LastProcTick > sim.Tick
                || !(ActiveRemaining >= 0f && ActiveRemaining <= 60f)
                || !(PassiveCooldownRemaining >= 0f && PassiveCooldownRemaining <= 600f))
                throw new InvalidDataException("Bad passive state.");
        }

        internal override void ResetSnapshotState()
        {
            LastProcTick = -1;
            ActiveRemaining = 0f;
            PassiveCooldownRemaining = 0f;
        }
    }

    public sealed partial class Simulation
    {
        int nextAttackId = 1;
        int attackClockCaptorTopologyVersion = -1;
        bool anyAttackClockCaptor;

        bool HasAnyAttackClockCaptor()
        {
            if (attackClockCaptorTopologyVersion != abilityTopologyVersion)
            {
                bool found = false;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i].hasAttackClockCaptor) { found = true; break; }
                }
                anyAttackClockCaptor = found;
                attackClockCaptorTopologyVersion = abilityTopologyVersion;
            }
            return anyAttackClockCaptor;
        }

        bool HasSlowedAttack(int owner)
        {
            foreach (var u in units) if (u.Dash?.Clock.SlowOwnerId == owner) return true;
            foreach (var p in projectiles) if (p.Clock.SlowOwnerId == owner) return true;
            return false;
        }

        Unit ResolveAttackSourceUnit(AttackClock clock, int sourceUnitId)
        {
            if (sourceUnitId >= 0) return GetUnit(sourceUnitId);
            for (int i = 0; i < units.Count; i++)
                if (units[i].Dash?.Clock == clock) return units[i];
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.Clock == clock) return EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
            }
            return null;
        }

        void TrySlowAttack(AttackClock clock, int team, Vector2 position, int sourceUnitId = -1)
        {
            if (clock.SlowImmune || clock.SlowOwnerId >= 0) return;
            Unit attackSource = null;
            bool resolvedSource = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.hasAttackClockCaptor || !u.IsAlive || u.ArePassivesDisabled || u.Id == sourceUnitId || clock.IsCapturedBy(u.Id)) continue;
                if (IsFreeForAll)
                {
                    if (!resolvedSource)
                    {
                        attackSource = ResolveAttackSourceUnit(clock, sourceUnitId);
                        resolvedSource = true;
                    }
                    // Parried dashes pass team < 0 (capturable by anyone except the dasher);
                    // normal attacks in FFA are hostile to every other owner (excluding self and own Stand/Master/summons).
                    if (attackSource != null)
                    {
                        if (team < 0 ? u == attackSource : !AreHostile(u, attackSource)) continue;
                    }
                    else if (u.Team == team) continue;
                }
                else if (u.Team == team)
                {
                    continue;
                }
                var d = IkkiD.Of(u);
                if (d == null) continue;
                float radius = d.EffectiveRadius(u);
                if (radius <= 0f || Vector2.DistanceSquared(u.Position, position) > radius * radius) continue;

                bool talented = IkkiTalents.HasPhantomStrike(u);
                bool activeOverdrive = talented && d.IsActiveWindow;
                if (!activeOverdrive && (!d.IsPassiveReady(this, u) || HasSlowedAttack(u.Id))) continue;

                clock.SlowOwnerId = u.Id;
                clock.Capture(u.Id);
                clock.SlowRemaining = d.EffectiveSlowDuration(u);
                clock.SlowFactor = 1f - d.SlowPercent / 100f;
                if (activeOverdrive)
                {
                    d.ActiveRemaining = d.ActiveRemaining - d.ActiveProcReduction <= Epsilon
                        ? 0f
                        : d.ActiveRemaining - d.ActiveProcReduction;
                }
                else
                {
                    float cd = Wtf ? 0f : d.EffectivePassiveCooldown(u);
                    if (talented) d.PassiveCooldownRemaining = cd;
                    else d.CooldownRemaining = cd;
                }
                d.LastProcTick = Tick;
                return;
            }
        }

        // Intrinsic passives survive death; their cooldowns and captured attack timers keep running.
        void StepPassiveCooldowns()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                uint mask = u.ticksCooldownWhileDeadMask;
                if (mask == 0u && !u.hasOverflowAbilities) continue;
                float dt = TickDt * u.CachedCooldownTimeScale;
                while (mask != 0u)
                {
                    int a = TrailingZeroCount32(mask);
                    mask &= mask - 1u;
                    if (a >= u.abilities.Count) break;
                    var ab = u.abilities[a];
                    if (ab.TicksCooldownWhileDead && ab.CooldownRemaining > 0f)
                        ab.CooldownRemaining = ab.CooldownRemaining - dt <= Epsilon ? 0f : ab.CooldownRemaining - dt;
                    if (ab is IkkiD d && d.PassiveCooldownRemaining > 0f)
                        d.PassiveCooldownRemaining = Wtf || d.PassiveCooldownRemaining - dt <= Epsilon
                            ? 0f
                            : d.PassiveCooldownRemaining - dt;
                }
                if (u.hasOverflowAbilities)
                {
                    for (int a = 32; a < u.abilities.Count; a++)
                    {
                        var ab = u.abilities[a];
                        if (ab.TicksCooldownWhileDead && ab.CooldownRemaining > 0f)
                            ab.CooldownRemaining = ab.CooldownRemaining - dt <= Epsilon ? 0f : ab.CooldownRemaining - dt;
                        if (ab is IkkiD d && d.PassiveCooldownRemaining > 0f)
                            d.PassiveCooldownRemaining = Wtf || d.PassiveCooldownRemaining - dt <= Epsilon
                                ? 0f
                                : d.PassiveCooldownRemaining - dt;
                    }
                }
            }
        }

        // Lua's watched list is in creation order, including non-colliding utility attacks.
        readonly List<(AttackClock clock, int team, Vector2 position, int sourceUnitId)> movingAttacks = new List<(AttackClock, int, Vector2, int)>();
        static readonly Comparison<(AttackClock clock, int team, Vector2 position, int sourceUnitId)> CompareMovingAttacks =
            (a, b) => a.clock.Id.CompareTo(b.clock.Id);

        void CheckMovingAttacks()
        {
            if (!HasAnyAttackClockCaptor()) return;
            bool anyWatcher = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.hasAttackClockCaptor || !u.IsAlive || u.ArePassivesDisabled) continue;
                var d = IkkiD.Of(u);
                if (d == null) continue;
                bool activeOverdrive = IkkiTalents.HasPhantomStrike(u) && d.IsActiveWindow;
                if (activeOverdrive || d.IsPassiveReady(this, u))
                {
                    anyWatcher = true;
                    break;
                }
            }
            if (!anyWatcher) return;

            movingAttacks.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Dash is DashState dash && !dash.Clock.SlowImmune && dash.Clock.SlowOwnerId < 0)
                    movingAttacks.Add((dash.Clock, dash.Parried ? -1 : u.Team, u.Position, u.Id));
            }
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (!p.Clock.SlowImmune && p.Clock.SlowOwnerId < 0)
                {
                    var projAttacker = EffectiveProjectileAttacker(p, GetUnit(p.SourceId));
                    movingAttacks.Add((p.Clock, p.Team, p.Position, projAttacker?.Id ?? -1));
                }
            }
            if (movingAttacks.Count == 0) return;
            if (movingAttacks.Count > 1) movingAttacks.Sort(CompareMovingAttacks);
            for (int i = 0; i < movingAttacks.Count; i++)
            {
                var attack = movingAttacks[i];
                TrySlowAttack(attack.clock, attack.team, attack.position, attack.sourceUnitId);
            }
        }
    }
}
