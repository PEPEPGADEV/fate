using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vespa Hwando active D (vespa_d_hwando — Whirling Deflect, unlocked by the <see cref="VespaTalents.Hwando"/> red talent):
    /// after a short 0.15s windup, Vespa spins 360 degrees in place for 0.28s with a LVL 3 defensive reflect aura
    /// (+1 LVL while Shin is active), pushing back all nearby enemies, stunning every hit enemy for 0.5s, and
    /// reflecting incoming enemy projectiles within the slash radius. 25s cooldown.
    /// </summary>
    public sealed class VespaHwandoD : Ability
    {
        public const string Name = "vespa_d_hwando";

        public int DefenseLevel { get; private set; } = 3;
        public float DefenseAngle { get; private set; } = 360f;
        public float SpinDuration { get; private set; } = 0.28f;
        public float Radius { get; private set; } = 380f;
        public float KnockbackDistance { get; private set; } = 420f;
        public float KnockbackDuration { get; private set; } = 0.28f;
        public float KnockbackHeight { get; private set; } = 40f;
        public float StunDuration { get; private set; } = 0.5f;
        public VespaD Primary { get; internal set; }

        public bool SpinActive { get; private set; }
        public float SpinRemaining { get; private set; }
        public long LastHitTick { get; private set; } = -1;
        public long LastReflectTick { get; private set; } = -1;

        public static VespaHwandoD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.Vespa && unit.Abilities.Count > 13 && unit.Abilities[13] is VespaHwandoD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is VespaHwandoD found) return found;
            return null;
        }

        public static VespaHwandoD FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new VespaHwandoD
            {
                CastTime = Kv1.Float(values, "custom_cast_time", 0.15f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 25f),
                DefenseLevel = Math.Max(1, (int)Kv1.Float(values, "defense_level", 3f)),
                DefenseAngle = Kv1.Float(values, "defense_angle", 360f),
                SpinDuration = Math.Max(0.05f, Kv1.Float(values, "spin_duration", 0.28f)),
                Radius = Math.Max(50f, Kv1.Float(values, "radius", 380f)),
                KnockbackDistance = Math.Max(0f, Kv1.Float(values, "knockback_distance", 420f)),
                KnockbackDuration = Math.Max(0.05f, Kv1.Float(values, "knockback_duration", 0.28f)),
                KnockbackHeight = Math.Max(0f, Kv1.Float(values, "knockback_height", 40f)),
                StunDuration = Math.Max(0f, Kv1.Float(values, "stun_duration", 0.5f)),
            };
        }

        public int EffectiveDefenseLevel(Unit caster) =>
            Simulation.BoostDefenseLevel(caster, DefenseLevel + (ShinModifier.Of(caster)?.ShieldLevelBonus ?? 0));

        public override int BaseCombatLevel => DefenseLevel;
        public override int EffectiveCombatLevel(Unit caster) => EffectiveDefenseLevel(caster);
        public override float RangeHint => Radius;
        internal override bool BlocksActions(Unit caster) => SpinActive;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            VespaTalents.HasHwando(caster) && !SpinActive;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (SpinActive && SpinDuration > 0f)
            {
                remainingSeconds = SpinRemaining;
                return Math.Clamp(SpinRemaining / SpinDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            caster.MoveTarget = null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MoveTarget = null;
            SpinActive = true;
            SpinRemaining = SpinDuration;

            int defLevel = EffectiveDefenseLevel(caster);
            sim.ApplyDefense(caster, caster, defLevel, SpinDuration, DefenseAngle, ParryKind.ReflectProjectiles, source: this);

            if (!sim.IsAuthority) return;

            ReflectNearbyProjectiles(sim, caster, defLevel);

            float hitReach = Radius + Simulation.HullRadius;
            var fallbackDir = Simulation.SafeForward(caster);
            bool hitAny = false;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, u);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > hitReach) continue;

                var pushDir = dist > 1e-4f ? offset / dist : fallbackDir;
                var def = sim.ResolveDefense(u, defLevel, pushDir, caster.Position, canParry: false, out _, seen);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                if (KnockbackDistance > 0f && KnockbackDuration > 0f)
                    sim.ApplyKnockback(u, caster, pushDir, KnockbackDistance, KnockbackDuration, height: KnockbackHeight, isDirect: false, source: this);
                if (StunDuration > 0f)
                    sim.ApplyModifier<StunModifier>(u, caster, StunDuration, isDirect: false);
                hitAny = true;
            }

            if (hitAny)
                LastHitTick = sim.Tick;
        }

        void ReflectNearbyProjectiles(Simulation sim, Unit caster, int defLevel)
        {
            if (!sim.IsAuthority || caster == null || !caster.IsAlive) return;
            var projs = sim.Projectiles;
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                if (i >= projs.Count) continue;
                var p = projs[i];
                if (p == null || p.PendingEnd != null || !p.Params.HitUnits || p.Team == caster.Team || p.Params.Level <= 0)
                    continue;
                if (p.Params.Level > defLevel) continue;

                float reach = Radius + p.Params.Radius;
                if (DistSqToSegment(caster.Position, p.From, p.Position) > reach * reach) continue;

                var normal = p.Direction.LengthSquared() > 1e-6f ? -p.Direction : Simulation.SafeDirection(caster.Position, p.Position, caster.Facing, out _);
                if (sim.ParryProjectile(p, caster.Team, normal, caster))
                    LastReflectTick = sim.Tick;
            }
        }

        static float DistSqToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-8f) return Vector2.DistanceSquared(point, b);
            float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
            return Vector2.DistanceSquared(point, a + ab * t);
        }

        void SyncActiveDefense(Simulation sim, Unit caster, int targetLevel)
        {
            if (!sim.IsAuthority || caster == null || !SpinActive) return;
            int myIndex = caster.abilities.IndexOf(this);
            int clamped = Math.Min(6, targetLevel);
            for (int i = 0; i < caster.modifiers.Count; i++)
            {
                if (caster.modifiers[i] is DefenseModifier d && !d.Persistent && d.SourceAbility == myIndex)
                {
                    d.Level = clamped;
                    d.Remaining = Math.Max(0.01f, SpinRemaining);
                    return;
                }
            }
        }

        void EndSpin(Simulation sim, Unit caster)
        {
            if (SpinActive)
            {
                SpinActive = false;
                SpinRemaining = 0f;
            }
            if (caster != null)
                sim?.RemoveDefense(caster, this);
        }

        protected internal override void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried)
        {
            if (!SpinActive || caster == null || !caster.IsAlive) return;
            if (parried) LastReflectTick = sim.Tick;
        }

        protected internal override void OnDefensePierced(Simulation sim, Unit caster) => EndSpin(sim, caster);
        protected internal override void OnDefenseEnded(Simulation sim, Unit caster) => EndSpin(sim, caster);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!SpinActive) return;
            if (!caster.IsAlive || caster.IsStunned || !VespaTalents.HasHwando(caster))
            {
                EndSpin(sim, caster);
                return;
            }
            int defLevel = EffectiveDefenseLevel(caster);
            ReflectNearbyProjectiles(sim, caster, defLevel);
            SpinRemaining -= dt;
            if (SpinRemaining <= 1e-4f)
            {
                EndSpin(sim, caster);
                return;
            }
            SyncActiveDefense(sim, caster, defLevel);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) => EndSpin(sim, caster);
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => EndSpin(sim, caster);
        internal override void CancelActive(Simulation sim, Unit caster) => EndSpin(sim, caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            EndSpin(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState =>
            SpinActive || SpinRemaining > 0f || LastHitTick >= 0 || LastReflectTick >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(SpinActive);
            w.Write(SpinRemaining);
            w.Write(LastHitTick);
            w.Write(LastReflectTick);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            SpinActive = r.ReadBoolean();
            SpinRemaining = r.ReadSingle();
            LastHitTick = r.ReadInt64();
            LastReflectTick = r.ReadInt64();
            if (!(SpinRemaining >= 0f && SpinRemaining <= 10f)
                || (!SpinActive && SpinRemaining > 1e-4f)
                || LastHitTick < -1 || LastHitTick > sim.Tick
                || LastReflectTick < -1 || LastReflectTick > sim.Tick)
                throw new InvalidDataException("Bad VespaHwandoD state.");
        }

        internal override void ResetSnapshotState()
        {
            SpinActive = false;
            SpinRemaining = 0f;
            LastHitTick = -1;
            LastReflectTick = -1;
        }
    }
}
