using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Li Shuwen D passive (li_shuwen_d_passive): standing still enters Meditation, restoring Health per second.
    /// Moving, casting, dashing, knockback, stun, or passive break ends Meditation immediately.
    /// </summary>
    public sealed class LiShuwenD : Ability
    {
        public const string Name = "li_shuwen_d_passive";

        public float StandDelay { get; private set; } = 0.5f;
        public float HealPerSecond { get; private set; } = 50f;

        public float StillTime { get; private set; }
        public bool IsMeditating { get; private set; }
        public bool HasLastPosition { get; private set; }
        public Vector2 LastPosition { get; private set; }

        public override bool IsPassive => true;

        public static LiShuwenD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new LiShuwenD
            {
                StandDelay = Math.Max(0f, Kv1.Float(values, "stand_delay", 0.5f)),
                HealPerSecond = Math.Max(0f, Kv1.Float(values, "heal_per_second", 50f)),
            };
        }

        public static LiShuwenD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LiShuwen && unit.Abilities.Count > 5 && unit.Abilities[5] is LiShuwenD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LiShuwenD found) return found;
            return null;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster == null || !caster.IsAlive)
            {
                ClearState();
                return;
            }

            bool moved = HasLastPosition && Vector2.DistanceSquared(caster.Position, LastPosition) > 1e-2f;
            LastPosition = caster.Position;
            HasLastPosition = true;

            bool canMeditate = !caster.ArePassivesDisabled
                && !caster.IsStunned
                && caster.Dash == null
                && caster.Knockback == null
                && caster.Casting == null
                && !caster.MoveTarget.HasValue
                && !caster.HasPendingCast
                && !caster.HasPendingItem
                && caster.AttackSwingRemaining <= 0f
                && caster.AttackWardId < 0
                && !caster.HasActionBlocker
                && !moved;

            if (!canMeditate)
            {
                StillTime = 0f;
                IsMeditating = false;
                return;
            }

            if (!IsMeditating)
            {
                StillTime += dt;
                if (StillTime >= StandDelay - 1e-4f)
                {
                    StillTime = StandDelay;
                    IsMeditating = true;
                }
            }

            if (IsMeditating && sim.IsAuthority && HealPerSecond > 0f)
                sim.Heal(caster, HealPerSecond * dt);
        }

        void ClearState()
        {
            StillTime = 0f;
            IsMeditating = false;
            HasLastPosition = false;
            LastPosition = default;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            StillTime = 0f;
            IsMeditating = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearState();
        internal override void OnRoundReset(Simulation sim, Unit caster) => ClearState();
        internal override void ResetSnapshotState() => ClearState();

        internal override bool HasSnapshotState => StillTime > 0f || IsMeditating || HasLastPosition;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(StillTime);
            w.Write(IsMeditating);
            w.Write(HasLastPosition);
            w.Write(LastPosition.X);
            w.Write(LastPosition.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            StillTime = r.ReadSingle();
            IsMeditating = r.ReadBoolean();
            HasLastPosition = r.ReadBoolean();
            float px = r.ReadSingle(), py = r.ReadSingle();
            if (!(StillTime >= 0f && StillTime <= 60f) || !float.IsFinite(px) || !float.IsFinite(py))
                throw new InvalidDataException("Bad LiShuwenD state.");
            LastPosition = new Vector2(px, py);
        }
    }
}
