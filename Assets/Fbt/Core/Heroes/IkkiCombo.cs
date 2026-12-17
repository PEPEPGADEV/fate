using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ikki G combo (ikki_g.lua): requires active Combat Boost (F); refreshes F on cast start, anchors Ikki
    /// against stun/displacement while pushing nearby enemies away over the 5 s cast, then applies
    /// <see cref="IkkiComboTimeSlowModifier"/> (20 s global time slow scaling 1:1 with missing HP, capped at
    /// 50% base or 65% with <see cref="IkkiTalents.CursedShura"/>, 1.5% max HP/s drain, Q cooldown reduction,
    /// and spends F when it ends).
    /// </summary>
    // shortcut: G is available whenever F is active until the relic/item unlock and round systems exist.
    public sealed class IkkiCombo : Ability
    {
        public const string Name = "ikki_combo";
        public const float BaseSlowCap = 50f;
        public const float CursedShuraSlowCap = 65f;

        public static float SlowCapFor(Unit caster) =>
            IkkiTalents.HasCursedShura(caster) ? CursedShuraSlowCap : BaseSlowCap;

        public float BuffDuration { get; set; }
        public float HealthLossPctPerSecond { get; set; }
        public float MaxSlowPct { get; set; }
        public float MaxSlowHealthPct { get; set; }
        public float PushRadius { get; set; }
        public float PushInterval { get; set; }
        public float PushDistance { get; set; }
        public float PushDuration { get; set; }

        public int CastEvent { get; private set; }
        public int ActivateEvent { get; private set; }
        public bool LastCastAborted { get; private set; }
        float pushTimer;

        public static IkkiCombo FromData() => new IkkiCombo
        {
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            BuffDuration = HeroData.Value(Name, "buff_duration"),
            HealthLossPctPerSecond = HeroData.Value(Name, "health_loss_pct_per_second"),
            MaxSlowPct = HeroData.Value(Name, "max_slow_pct"),
            MaxSlowHealthPct = HeroData.Value(Name, "max_slow_health_pct"),
            PushRadius = HeroData.Value(Name, "push_radius"),
            PushInterval = HeroData.Value(Name, "push_interval"),
            PushDistance = HeroData.Value(Name, "push_distance"),
            PushDuration = HeroData.Value(Name, "push_duration"),
        };

        public static IkkiCombo Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is IkkiCombo combo) return combo;
            return null;
        }

        public override bool IsCombo => true;
        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, CastTime, includeDrainPenalty: false);
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, CastTime, includeDrainPenalty: false);
        protected override float MinCastTime => MathF.Max(0.02f, CastTime - IkkiTalents.CursedShuraCastReduction);
        public override float RangeHint => PushRadius;
        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.IkkiRelic));
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            IkkiCommon.Boosted(caster) && (!sim.Rounds.Enabled || caster.HasItem(ItemId.IkkiRelic));
        internal override bool IsComboAnchoredActive(Unit caster) => caster.IsAlive && caster.Casting == this;

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) sim.CancelCast(caster, startCooldown: false);
            if (caster.modifiers.RemoveAll(m => m is IkkiComboTimeSlowModifier) > 0)
            {
                caster.modifiers.RemoveAll(m => m is CombatBoostModifier b && !b.IsPermanent);
                sim.SyncTimeScales();
            }
        }
        internal override void OnRoundReset(Simulation sim, Unit caster) => ForceEndCombo(sim, caster);
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IkkiComboTimeSlowModifier.Of(caster) is IkkiComboTimeSlowModifier slow && BuffDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, slow.Remaining);
                return Math.Clamp(remainingSeconds / BuffDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            CooldownRemaining = sim.Wtf ? 0f : Cooldown;
            if (CombatBoostModifier.Of(caster) is CombatBoostModifier boost)
                boost.RefreshDuration(boost.TotalDuration);
            caster.Knockback = null;
            LastCastAborted = false;
            CastEvent++;
            PushEnemies(sim, caster);
            sim.RepelEnemyProjectiles(caster, caster.Position, PushRadius);
            pushTimer = PushInterval;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            pushTimer = 0f;
            LastCastAborted = true;
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (!startCooldown) CooldownRemaining = 0f;
            else if (beforeCastStart) CooldownRemaining = sim.Wtf ? 0f : Cooldown;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (caster.Casting == this) LastCastAborted = true;
            pushTimer = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // Cooldown started on cast start (custom_cooldown_on_start = true); preserve elapsed cast time.
            CooldownRemaining = sim.Wtf ? 0f : Math.Max(0f, Cooldown - CastTimeFor(caster));
            pushTimer = 0f;
            LastCastAborted = false;
            ActivateEvent++;

            if (sim.IsAuthority && IkkiTalents.HasCursedShura(caster)
                && IkkiShuraDrainModifier.Of(caster) is IkkiShuraDrainModifier drain)
            {
                drain.Stacks /= 2;
                if (drain.Stacks <= 0)
                    caster.modifiers.RemoveAll(m => m is IkkiShuraDrainModifier);
            }

            float pinned = Math.Max(1f, caster.BaseTimeScale);
            var mod = sim.ApplyModifier<IkkiComboTimeSlowModifier>(caster, caster, BuffDuration);
            if (mod != null)
            {
                mod.SourceAbility = caster.abilities.IndexOf(this);
                mod.PinnedScale = pinned;
                mod.HealthLossElapsed = 0f;
                mod.HealthLossTicks = 0;
                mod.RecomputeSlow();
                sim.SyncTimeScales();
            }
        }

        internal void Step(Simulation sim, Unit caster, float dt)
        {
            if (!caster.IsAlive || caster.Casting != this) return;
            sim.RepelEnemyProjectiles(caster, caster.Position, PushRadius);
            pushTimer -= dt;
            while (pushTimer <= 1e-4f && caster.CastRemaining > dt + 1e-4f)
            {
                pushTimer += PushInterval;
                PushEnemies(sim, caster);
            }
        }

        void PushEnemies(Simulation sim, Unit caster)
        {
            float r2 = PushRadius * PushRadius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                var delta = sim.SeenPosition(caster, enemy) - caster.Position;
                if (delta.LengthSquared() > r2) continue;
                sim.ApplyKnockback(enemy, caster, delta, PushDistance, PushDuration);
            }
        }

        internal override bool HasSnapshotState => pushTimer != 0f || CastEvent != 0 || ActivateEvent != 0 || LastCastAborted;
        internal override void WriteState(BinaryWriter w)
        {
            w.Write(pushTimer);
            w.Write(CastEvent);
            w.Write(ActivateEvent);
            w.Write(LastCastAborted);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            pushTimer = r.ReadSingle();
            CastEvent = r.ReadInt32();
            ActivateEvent = r.ReadInt32();
            LastCastAborted = r.ReadBoolean();
            if (!float.IsFinite(pushTimer) || pushTimer < -1f || pushTimer > Math.Max(1f, PushInterval * 2f)
                || CastEvent < 0 || ActivateEvent < 0 || ActivateEvent > CastEvent)
                throw new InvalidDataException("Bad Ikki combo state.");
        }

        internal override void ResetSnapshotState()
        {
            pushTimer = 0f;
            CastEvent = ActivateEvent = 0;
            LastCastAborted = false;
        }
    }

    /// <summary>
    /// Lua modifier_ikki_combo_time_slow: pins Ikki's own clock, slows global simulation time by Ikki's
    /// missing health, drains max HP once per second on Ikki's clock (non-lethal), disables healing, and
    /// removes Combat Boost on end.
    /// </summary>
    public sealed class IkkiComboTimeSlowModifier : Modifier, IGlobalTimeSlowModifier
    {
        public int SourceAbility { get; internal set; }
        public float PinnedScale { get; internal set; } = 1f;
        public float SlowPercent { get; internal set; }
        public float HealthLossElapsed { get; internal set; }
        public int HealthLossTicks { get; internal set; }

        public IkkiCombo Combo => (IkkiCombo)Parent.Abilities[SourceAbility];
        public float TotalDuration => Combo.BuffDuration;
        public int SlowPercentRounded => (int)MathF.Floor(SlowPercent + 0.5f);
        public float GlobalFactor => Math.Max(0.0001f, 1f - SlowPercent / 100f);
        float IGlobalTimeSlowModifier.GlobalTimeFactor => GlobalFactor;
        float IGlobalTimeSlowModifier.PinnedOwnerTimeScale => PinnedScale;
        public override bool DisablesHealing => !IkkiTalents.HasEternalShura(Parent);
        public bool DrainsHealth => !IkkiTalents.HasEternalShura(Parent);

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                SpendHealthThrough(sim, TotalDuration);
                unit.modifiers.RemoveAll(x => x is CombatBoostModifier b && !b.IsPermanent);
                syncTime = true;
                return true;
            }
            float before = GlobalFactor;
            StepHealthLoss(sim, dt);
            RecomputeSlow();
            if (MathF.Abs(GlobalFactor - before) > 1e-6f) syncTime = true;
            return false;
        }

        public static IkkiComboTimeSlowModifier Of(Unit unit)
        {
            if (unit != null)
                foreach (var m in unit.modifiers)
                    if (m is IkkiComboTimeSlowModifier s) return s;
            return null;
        }

        internal void RecomputeSlow()
        {
            var combo = Combo;
            float missing = 1f - Math.Clamp(Parent.Health / Parent.MaxHealth, 0f, 1f);
            float denom = Math.Max(1e-4f, 1f - combo.MaxSlowHealthPct / 100f);
            float cap = Math.Min(combo.MaxSlowPct, IkkiCombo.SlowCapFor(Parent));
            SlowPercent = Math.Clamp(combo.MaxSlowPct * missing / denom, 0f, cap);
        }

        internal void StepHealthLoss(Simulation sim, float dt)
        {
            HealthLossElapsed += dt;
            SpendHealthThrough(sim, HealthLossElapsed);
        }

        internal void SpendHealthThrough(Simulation sim, float elapsed)
        {
            var combo = Combo;
            float clamped = Math.Min(elapsed, combo.BuffDuration);
            int ticks = (int)MathF.Floor(clamped + 1e-6f);
            int newTicks = ticks - HealthLossTicks;
            if (newTicks <= 0) return;
            HealthLossTicks = ticks;
            if (sim.IsAuthority && Parent.IsAlive && DrainsHealth)
            {
                float lossPerTick = MathF.Floor(Parent.MaxHealth * combo.HealthLossPctPerSecond / 100f + 0.5f);
                Parent.Health = Math.Max(1f, Parent.Health - lossPerTick * newTicks);
            }
            RecomputeSlow();
            sim.SyncTimeScales();
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(SourceAbility);
            w.Write(PinnedScale);
            w.Write(SlowPercent);
            w.Write(HealthLossElapsed);
            w.Write(HealthLossTicks);
        }

        internal override void Read(BinaryReader r)
        {
            SourceAbility = r.ReadInt32();
            PinnedScale = r.ReadSingle();
            SlowPercent = r.ReadSingle();
            HealthLossElapsed = r.ReadSingle();
            HealthLossTicks = r.ReadInt32();
            if (SourceAbility < 0 || SourceAbility >= Parent.Abilities.Count || !(Parent.Abilities[SourceAbility] is IkkiCombo)
                || !(PinnedScale > 0f) || float.IsInfinity(PinnedScale)
                || !(SlowPercent >= 0f && SlowPercent <= 100f)
                || !(HealthLossElapsed >= 0f) || float.IsInfinity(HealthLossElapsed)
                || HealthLossTicks < 0 || HealthLossTicks > 1000)
                throw new InvalidDataException("Bad Ikki combo time slow modifier.");
        }
    }
}
