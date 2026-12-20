using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>A blade pass of Valencina: a straight dash through every enemy on the line, struck as one strike of <see cref="ValencinaD"/>.</summary>
    public abstract class ValencinaPass : Ability, IUnbreakableAttack, IDashTargetFilter, IDashStopFilter
    {
        public int CombatLevel { get; private set; } = 1;
        public float DashDistance { get; private set; } = 350f;
        public float DashSpeed { get; private set; } = 1800f;
        public float HitRadius { get; private set; } = 110f;
        public float CollisionRadius { get; private set; } = 100f;
        public float DamageMultiplier { get; private set; } = 1.5f;
        /// <summary>The pass fires a round on any press, golden or not.</summary>
        public bool Shoots { get; private set; }
        /// <summary>Damage of a shooting pass with an empty drum: only the blade hits.</summary>
        public float DryDamageMultiplier { get; private set; }
        /// <summary>The pass ends at the first enemy it hits instead of running through.</summary>
        public bool StopsOnHit { get; private set; }
        /// <summary>How far the fired round pushes the target ahead.</summary>
        public float Push { get; private set; }
        public float PushDuration { get; private set; } = 0.15f;
        /// <summary>Tremor Bursts on a hit: 0, 1, or 2 = a double one.</summary>
        public int TremorBursts { get; private set; }
        /// <summary>Those Bursts (the triple one of G too) also set off Scorch.</summary>
        public bool Scorch { get; private set; }
        /// <summary>Neither a lost clash nor a stun ends the pass, with any drum.</summary>
        public bool AlwaysUnbreakable { get; private set; }
        /// <summary>The last strike of its skill: it tears an open Incision (<see cref="ValencinaIncisionModifier"/>).</summary>
        public bool Tears { get; private set; }

        /// <summary>The pass fires every round left in the drum; they add no Burn.</summary>
        public bool EmptiesDrum { get; private set; }
        /// <summary>The blade stays in the target and holds it stunned until the series ends.</summary>
        public bool Pins { get; private set; }

        /// <summary>The series this pass is a strike of, or null.</summary>
        private protected virtual ValencinaSeries OwnSeries => null;

        /// <summary>The running cast was pressed in the rhythm zone, or the running pass is golden.</summary>
        public bool Golden { get; internal set; }
        /// <summary>The first strike of its skill: it gives AF without any press on the beat.</summary>
        private protected virtual bool Opens => false;
        internal bool Spent { get; set; }
        /// <summary>Its golden press came from a backward scale (Contrattempo): it hits twice.</summary>
        internal bool Doubled { get; set; }
        internal bool Unbreakable { get; set; }

        private protected void LoadPass(Dictionary<string, object> kv, Dictionary<string, object> v)
        {
            CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", CombatLevel));
            CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.15f));
            Cooldown = Kv1.Float(v, "custom_cooldown", 0f);
            DashDistance = Math.Max(1f, Kv1.Float(v, "dash_distance", DashDistance));
            DashSpeed = Math.Max(1f, Kv1.Float(v, "dash_speed", DashSpeed));
            HitRadius = Math.Max(1f, Kv1.Float(v, "hit_radius", HitRadius));
            CollisionRadius = Math.Max(1f, Kv1.Float(v, "collision_radius", CollisionRadius));
            DamageMultiplier = Kv1.Float(v, "damage_multiplier", DamageMultiplier);
            Shoots = Kv1.Float(v, "shoots", 0f) > 0f;
            DryDamageMultiplier = Kv1.Float(v, "dry_damage_multiplier", DamageMultiplier);
            StopsOnHit = Kv1.Float(v, "stop_on_hit", 0f) > 0f;
            Push = Math.Max(0f, Kv1.Float(v, "push", 0f));
            PushDuration = Math.Max(0.01f, Kv1.Float(v, "push_duration", PushDuration));
            TremorBursts = Math.Clamp((int)Kv1.Float(v, "tremor_bursts", 0f), 0, 2);
            Scorch = Kv1.Float(v, "scorch", 0f) > 0f;
            AlwaysUnbreakable = Kv1.Float(v, "unbreakable", 0f) > 0f;
            EmptiesDrum = Kv1.Float(v, "empties_drum", 0f) > 0f;
            Pins = Kv1.Float(v, "pins", 0f) > 0f;
            Tears = Kv1.Float(v, "tears_incision", 0f) > 0f;
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => ValencinaD.Of(caster)?.StrikeLevel(caster, CombatLevel, Golden, out _) ?? CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        internal override float CastRateMultiplier(Unit caster) => ValencinaD.CastRate(caster);

        float StrikeDamage(Unit caster, Unit target)
        {
            float multiplier = Shoots && !Spent ? DryDamageMultiplier : DamageMultiplier;
            return OwnSeries?.DamageOf(this, multiplier, caster, target) ?? multiplier;
        }

        /// <summary>Spends the round and starts the dash; false when she could not move.</summary>
        private protected bool StartPass(Simulation sim, Unit caster, Vector2 dir, float distance, ValencinaCue cue, float minSpeed = 0f)
        {
            float speed = Math.Max(DashSpeed, minSpeed);
            var d = ValencinaD.Of(caster);
            if (d == null || caster.IsComboAnchored)
            {
                if (d != null) d.MissPending = false; // no strike, no price
                ClearPass();
                return false;
            }
            var strike = d.BeginStrike(caster, CombatLevel, Golden, Shoots, Opens);
            Golden = strike.Golden;
            Spent = strike.Spent;
            Doubled = strike.Doubled;
            Unbreakable = strike.Unbreakable || AlwaysUnbreakable;
            caster.Knockback = null;
            d.Cue(sim, caster, cue, strike.Golden, strike.Spent || (EmptiesDrum && d.Drum > 0));
            if (EmptiesDrum) d.Drum = 0;
            sim.StartDash(caster, this, caster.Position + dir * distance, speed, new DashParams
            {
                Duration = distance / speed, HitRadius = HitRadius, ForwardRadius = -1f, CollisionRadius = CollisionRadius,
                Level = strike.Level, LevelClampDelta = (sbyte)strike.ClampDelta, TerrainMode = DashTerrainMode.Slide,
                StopOnHit = StopsOnHit,
            });
            if (caster.Dash == null)
            {
                d.MissPending = false;
                ClearPass();
                return false;
            }
            caster.Dash.ClashDamageScale = strike.Scale;
            return true;
        }

        ValencinaD.Strike PassStrike(Unit caster) => new ValencinaD.Strike
        {
            Level = caster.Dash?.Params.Level ?? CombatLevel, Opener = Opens, Golden = Golden, Spent = Spent, Doubled = Doubled, Unbreakable = Unbreakable, Tears = Tears,
            Scale = caster.Dash?.ClashDamageScale ?? 1f,
        };

        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => AlwaysUnbreakable;
        bool IDashTargetFilter.DashCanHit(Simulation sim, Unit caster, DashState dash, Unit target) => ValencinaT.CanPursue(caster, target);
        bool IDashStopFilter.DashStopsAt(Unit caster, DashState dash, Unit target) => OwnSeries?.HeroesOnly != true || target.Kind == UnitKind.Hero;
        bool IUnbreakableAttack.IsUnbreakable(Unit caster, DashState dash) => Unbreakable;
        float IUnbreakableAttack.LostClashDamageScale(Unit caster, DashState dash) => ValencinaD.Of(caster)?.LostClashScale ?? 1f;

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            ValencinaD.Of(caster) is ValencinaD d
                ? sim.EstimateHitDamage(caster, target, d.RawDamage(caster, d.WithTear(sim, caster, target, StrikeDamage(caster, target), PassStrike(caster)), PassStrike(caster)), magical: true) : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            var strike = PassStrike(caster);
            if (!(ValencinaD.Of(caster) is ValencinaD d) || !d.DealStrike(sim, caster, this, target, StrikeDamage(caster, target), strike)) return;
            if (!target.IsAlive || OwnSeries?.OnStrikeLanded(sim, caster, target, this) == true) return;
            // A lost clash leaves an unbreakable pass its damage but takes its control.
            if (strike.Scale < 1f) return;
            if (Push > 0f && strike.Spent) sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), Push, PushDuration, source: this);
            if (TremorBursts > 0) d.StartBursts(sim, caster, target, this, TremorBursts, d.BurstMaxStun, Scorch);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            ClearPass();
            ValencinaD.Of(caster)?.PayMiss(sim, caster);
        }

        // Broken by control or system resets before it struck, a missed press costs nothing; called off by her own order, it does.
        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ClearPass();
            if (!(ValencinaD.Of(caster) is ValencinaD d)) return;
            d.PressDoubled = false;
            if (!caster.IsAlive || caster.IsHiddenFromMap || (sim != null && sim.Rounds.Enabled && !sim.Rounds.Active)
                || Simulation.IsEffectivelyStunned(caster) || caster.IsSilenced || caster.IsRooted
                || (sim != null && sim.IsBenchedInDuel(caster)))
                d.MissPending = false;
            else d.PayMiss(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ClearPass();
            if (ValencinaD.Of(caster) is ValencinaD d)
            {
                d.MissPending = false;
                d.PressDoubled = false;
            }
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        // A death drops the dash without OnDashFinish.
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearPass();

        // ---- Snapshot: one byte of flags ----

        private protected byte PassFlags => (byte)((Golden ? 1 : 0) | (Spent ? 2 : 0) | (Unbreakable ? 4 : 0) | (Doubled ? 8 : 0));
        private protected void ReadPassFlags(byte flags)
        {
            if (flags > 15) throw new System.IO.InvalidDataException("Bad Valencina pass snapshot state.");
            Golden = (flags & 1) != 0;
            Spent = (flags & 2) != 0;
            Unbreakable = (flags & 4) != 0;
            Doubled = (flags & 8) != 0;
        }

        private protected void ClearPass() => Golden = Spent = Doubled = Unbreakable = false;

        internal override bool HasSnapshotState => PassFlags != 0;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(PassFlags);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster) => ReadPassFlags(r.ReadByte());
        internal override void ResetSnapshotState() => ClearPass();
    }
}
