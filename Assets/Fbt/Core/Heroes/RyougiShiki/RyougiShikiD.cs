using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public struct RyougiShikiGroundKnife
    {
        public int Id;
        public Vector2 Position;
        public float Remaining;
        public float TotalDuration;
        public float ArmRemaining;
        public float FacingAngle;
    }

    /// <summary>
    /// Ryougi Shiki D (<c>ryougi_shiki_d</c>, passive): manages knives left on the ground by her skills.
    /// Knives stay on the ground for <see cref="KnifeLifetime"/> seconds (up to <see cref="MaxKnives"/>).
    /// Moving near a knife or dashing through it with <see cref="RyougiShikiW"/> picks it up, performing
    /// a circular slash around Ryougi and immediately resetting <see cref="RyougiShikiW"/>'s cooldown.
    /// </summary>
    public sealed class RyougiShikiD : Ability
    {
        public const string Name = "ryougi_shiki_d";

        const int HardMaxKnives = 16;

        public int CombatLevel { get; set; } = 1;
        public float KnifeLifetime { get; set; } = 6.0f;
        public int MaxKnives { get; set; } = 6;
        public float PickupRadius { get; set; } = 95f;
        public float PickupSlashRadius { get; set; } = 210f;
        public float PickupSlashAgiMult { get; set; } = 1.15f;

        readonly List<RyougiShikiGroundKnife> knives = new List<RyougiShikiGroundKnife>(8);
        int nextKnifeId;

        public IReadOnlyList<RyougiShikiGroundKnife> Knives => knives;

        public static RyougiShikiD Of(Unit unit) => unit?.FindAbility<RyougiShikiD>();

        public static RyougiShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiD
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 1f))),
                KnifeLifetime = Math.Max(0.5f, Kv1.Float(v, "knife_lifetime", 6.0f)),
                MaxKnives = Math.Clamp((int)MathF.Round(Kv1.Float(v, "max_knives", 6f)), 1, HardMaxKnives),
                PickupRadius = Math.Max(24f, Kv1.Float(v, "pickup_radius", 95f)),
                PickupSlashRadius = Math.Max(40f, Kv1.Float(v, "pickup_slash_radius", 210f)),
                PickupSlashAgiMult = Math.Max(0f, Kv1.Float(v, "pickup_slash_agi_mult", 1.15f)),
            };
        }

        public override bool IsPassive => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float AreaHint => PickupSlashRadius;
        public override (int current, int max) SlotCounter(Unit caster) => (knives.Count, MaxKnives);

        public float RawPickupSlashDamage(Unit caster) => (caster?.Agility ?? 0f) * PickupSlashAgiMult;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        /// <summary>Plants a knife on the ground (settled onto nav when loaded), enforcing <see cref="MaxKnives"/>.</summary>
        internal int SpawnKnife(Simulation sim, Unit caster, Vector2 position, float facingAngle = 0f, float armDelay = 0.06f)
        {
            if (sim == null || caster == null || !float.IsFinite(position.X) || !float.IsFinite(position.Y))
                return -1;
            var settled = sim.Nav != null && sim.Nav.IsLoaded ? sim.SettleOnNav(position) : position;
            int cap = Math.Clamp(MaxKnives, 1, HardMaxKnives);
            while (knives.Count >= cap)
                knives.RemoveAt(0);
            int id = ++nextKnifeId;
            if (id <= 0) { nextKnifeId = 1; id = 1; }
            knives.Add(new RyougiShikiGroundKnife
            {
                Id = id,
                Position = settled,
                Remaining = KnifeLifetime,
                TotalDuration = KnifeLifetime,
                ArmRemaining = Math.Max(0f, armDelay),
                FacingAngle = float.IsFinite(facingAngle) ? facingAngle : 0f,
            });
            EmitCue(sim, caster, RyougiShikiCues.KnifeSpawn, settled);
            return id;
        }

        internal bool TryFindKnifeById(int id, out RyougiShikiGroundKnife found)
        {
            for (int i = 0; i < knives.Count; i++)
            {
                if (knives[i].Id == id)
                {
                    found = knives[i];
                    return true;
                }
            }
            found = default;
            return false;
        }

        /// <summary>Finds the ground knife closest to <paramref name="cursorPos"/> within <paramref name="snapRadius"/> and within <paramref name="maxCastRange"/> of <paramref name="casterPos"/>.</summary>
        public bool TryFindClosestKnife(Vector2 casterPos, Vector2 cursorPos, float maxCastRange, float snapRadius, out RyougiShikiGroundKnife found)
        {
            found = default;
            float rangeSq = maxCastRange * maxCastRange;
            float bestSq = snapRadius * snapRadius;
            bool any = false;
            for (int i = 0; i < knives.Count; i++)
            {
                var k = knives[i];
                if (Vector2.DistanceSquared(casterPos, k.Position) > rangeSq) continue;
                float dSq = Vector2.DistanceSquared(cursorPos, k.Position);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    found = k;
                    any = true;
                }
            }
            return any;
        }

        internal static bool CanPickUpNow(Simulation sim, Unit caster) =>
            sim != null && caster != null && caster.IsAlive && !caster.IsHiddenFromMap && sim.UnitHeight(caster) < 60f;

        /// <summary>Picks up any armed ground knife within <see cref="PickupRadius"/> of <paramref name="center"/>.</summary>
        internal int TryPickupKnivesAt(Simulation sim, Unit caster, Vector2 center, bool ignoreArmDelay = false)
        {
            if (!CanPickUpNow(sim, caster) || knives.Count == 0) return 0;
            float rSq = PickupRadius * PickupRadius;
            int picked = 0;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                if (!ignoreArmDelay && k.ArmRemaining > 1e-5f) continue;
                if (Vector2.DistanceSquared(center, k.Position) > rSq) continue;
                knives.RemoveAt(i);
                TriggerKnifePickup(sim, caster, k);
                picked++;
            }
            return picked;
        }

        /// <summary>Picks up any armed ground knives touched along segment [<paramref name="from"/>, <paramref name="to"/>].</summary>
        internal int TryPickupKnivesAlongSegment(Simulation sim, Unit caster, Vector2 from, Vector2 to, bool ignoreArmDelay = false)
        {
            if (!CanPickUpNow(sim, caster) || knives.Count == 0) return 0;
            float rSq = PickupRadius * PickupRadius;
            var seg = to - from;
            float lenSq = seg.LengthSquared();
            int picked = 0;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                if (!ignoreArmDelay && k.ArmRemaining > 1e-5f) continue;
                float t = lenSq > 1e-6f ? Math.Clamp(Vector2.Dot(k.Position - from, seg) / lenSq, 0f, 1f) : 0f;
                var closest = from + seg * t;
                if (Vector2.DistanceSquared(closest, k.Position) > rSq) continue;
                knives.RemoveAt(i);
                TriggerKnifePickup(sim, caster, k);
                picked++;
            }
            return picked;
        }

        void TriggerKnifePickup(Simulation sim, Unit caster, in RyougiShikiGroundKnife knife)
        {
            EmitCue(sim, caster, RyougiShikiCues.KnifePickup, caster.Position);
            RyougiShikiW.Of(caster)?.OnKnifePickedUp(sim, caster);

            if (caster.ArePassivesDisabled) return;

            int abIdx = caster.abilities.IndexOf(this);
            if (abIdx < 0) return;

            int atkLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float rawDmg = RawPickupSlashDamage(caster);
            var center = caster.Position;
            var units = sim.Units;

            using (sim.Acting(caster, abIdx))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == caster || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    float reach = PickupSlashRadius + u.HullRadius;
                    if (Vector2.DistanceSquared(center, u.Position) > reach * reach) continue;

                    var dir = Simulation.SafeDirection(center, u.Position, caster.Facing, out _);
                    var def = sim.ResolveDefense(u, atkLvl, dir, center, canParry: false, out _,
                        blockedDamage: sim.EstimateHitDamage(caster, u, rawDmg, magical: true),
                        attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    sim.ApplyMagicalDamage(caster, u, rawDmg, isDirect: false);
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            TickKnives(dt);
            TryPickupKnivesAt(sim, caster, caster.Position);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            TickKnives(dt);
        }

        void TickKnives(float dt)
        {
            if (knives.Count == 0 || !(dt > 0f)) return;
            for (int i = knives.Count - 1; i >= 0; i--)
            {
                var k = knives[i];
                k.Remaining -= dt;
                if (k.ArmRemaining > 0f) k.ArmRemaining = Math.Max(0f, k.ArmRemaining - dt);
                if (k.Remaining <= 0f)
                    knives.RemoveAt(i);
                else
                    knives[i] = k;
            }
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            knives.Clear();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            knives.Clear();
            nextKnifeId = 0;
        }

        internal override bool HasSnapshotState => knives.Count > 0 || nextKnifeId != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(nextKnifeId);
            int count = Math.Min(knives.Count, HardMaxKnives);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var k = knives[i];
                w.Write(k.Id);
                w.Write(k.Position.X);
                w.Write(k.Position.Y);
                w.Write(k.Remaining);
                w.Write(k.TotalDuration);
                w.Write(k.ArmRemaining);
                w.Write(k.FacingAngle);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            knives.Clear();
            nextKnifeId = r.ReadInt32();
            byte count = r.ReadByte();
            if (nextKnifeId < 0 || count > HardMaxKnives)
                throw new InvalidDataException($"Corrupt RyougiShikiD state: nextId={nextKnifeId}, count={count}");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                float px = r.ReadSingle();
                float py = r.ReadSingle();
                float rem = r.ReadSingle();
                float total = r.ReadSingle();
                float arm = r.ReadSingle();
                float angle = r.ReadSingle();
                if (id <= 0 || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(rem) || rem < 0f
                    || !float.IsFinite(total) || total <= 0f
                    || !float.IsFinite(arm) || arm < 0f
                    || !float.IsFinite(angle))
                    throw new InvalidDataException("Corrupt RyougiShikiD ground knife entry.");
                knives.Add(new RyougiShikiGroundKnife
                {
                    Id = id,
                    Position = new Vector2(px, py),
                    Remaining = rem,
                    TotalDuration = total,
                    ArmRemaining = arm,
                    FacingAngle = angle,
                });
            }
        }

        internal override void ResetSnapshotState()
        {
            knives.Clear();
            nextKnifeId = 0;
        }
    }
}
