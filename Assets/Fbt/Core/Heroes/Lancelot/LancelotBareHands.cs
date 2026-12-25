using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    // Signature moves stolen from heroes who fight with bare hands: he wears their shape while the move lasts (view only).

    /// <summary>From Li Shuwen: a lunge into a palm strike that throws the first enemy back; a wall adds damage and a stun.</summary>
    public sealed class LancelotPalm : LancelotTechnique
    {
        public const string Name = "lancelot_technique_palm";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }
        public float WallMultiplier { get; private set; }
        public float WallStun { get; private set; }

        public static LancelotPalm FromData()
        {
            var a = new LancelotPalm
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
                WallMultiplier = LancelotCommon.Value(Name, "wall_strength_mult"),
                WallStun = LancelotCommon.Value(Name, "wall_stun"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Distance;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed);
            dash.StopOnHit = true;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, dash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out bool canDisplace)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            if (canDisplace)
                sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), Knockback, KnockbackDuration, source: this);
        }

        protected internal override void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.CanHitEnemy(caster, target)) return;
            EmitCue(sim, caster, LancelotCues.WallHit, target.Position);
            if (LancelotCommon.Damage(sim, caster, target, WallMultiplier, out _) && target.IsAlive)
                sim.ApplyModifier<StunModifier>(target, caster, WallStun);
        }
    }

    /// <summary>From Ricardo: grabs the nearest enemy, drags him forward and hits three times, the last blow throws him off.</summary>
    public sealed class LancelotDrag : LancelotTechnique
    {
        public const string Name = "lancelot_technique_drag";
        const int HitCount = 3;
        // The stun is renewed by every blow and outlives the pause between them only by this much: a broken grab lets go at once.
        const float StunSlack = 0.06f, CarryOffset = Simulation.HullRadius * 3.6f, LeashBreak = 300f;

        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float LastMultiplier { get; private set; }
        public float DragDistance { get; private set; }
        public float DragDuration { get; private set; }
        public float Knockback { get; private set; }
        public float KnockbackDuration { get; private set; }

        /// <summary>The enemy being dragged, or -1.</summary>
        public int VictimId { get; private set; } = -1;
        float elapsed;
        int hitsDone;
        Vector2 direction = Vector2.UnitX;

        internal override bool IsRunning => IsDragging;
        /// <summary>Seconds between two blows.</summary>
        public float HitInterval => DragDuration / (HitCount - 1);
        public bool IsDragging => VictimId >= 0;

        public static LancelotDrag FromData()
        {
            var a = new LancelotDrag
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                LastMultiplier = LancelotCommon.Value(Name, "last_strength_mult"),
                DragDistance = LancelotCommon.Value(Name, "drag_distance"),
                DragDuration = LancelotCommon.Value(Name, "drag_duration"),
                Knockback = LancelotCommon.Value(Name, "knockback"),
                KnockbackDuration = LancelotCommon.Value(Name, "knockback_duration"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;
        internal override bool BlocksActions(Unit caster) => IsRunning;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var victim = LancelotCommon.Nearest(sim, caster, dir, Reach, Angle);
            if (victim == null) return;
            bool canGrab = !caster.IsRooted && CanCarry(sim, caster, victim) && !sim.IsSkillControlIntercepted(caster, victim, this);
            if (!LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, dir, DamageMultiplier, out bool canDisplace)) return;
            bool grabbed = canGrab && canDisplace && victim.IsAlive && Stun(sim, caster, victim);
            if (!grabbed)
            {
                EmitCue(sim, caster, LancelotCues.Hit, victim.Position);
                return;
            }

            victim.MoveTarget = null;
            victim.Knockback = null;
            sim.DisplaceUnit(victim, this);
            caster.MoveTarget = null;
            VictimId = victim.Id;
            direction = dir;
            elapsed = 0f;
            hitsDone = 1;
            EmitCue(sim, caster, LancelotCues.Hit, victim.Position);
        }

        bool Stun(Simulation sim, Unit caster, Unit victim) =>
            !sim.IsAuthority || sim.ApplyModifier<StunModifier>(victim, caster, HitInterval + StunSlack) != null;

        bool CanCarry(Simulation sim, Unit caster, Unit victim) =>
            victim != null && victim.IsTargetable && victim.Kind is UnitKind.Hero or UnitKind.Master
            && Simulation.CanGrabEnemy(sim, caster, victim, EffectiveCombatLevel(caster));

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!IsRunning) return;
            var victim = sim.GetUnit(VictimId);
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || caster.IsRooted || !CanCarry(sim, caster, victim)
                || (sim.IsAuthority && !Simulation.IsEffectivelyStunned(victim))
                || Vector2.DistanceSquared(caster.Position, victim.Position) > LeashBreak * LeashBreak)
            {
                End(sim, caster);
                return;
            }
            int level = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            caster.Position = sim.SlideStep(caster, caster.Position, direction, DragDistance * dt / DragDuration, level, clampDelta);
            Simulation.Face(caster, direction, instant: true);
            var held = caster.Position + direction * CarryOffset;
            victim.Position = sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(victim.Position, held, out var stop) ? stop : held;

            elapsed += dt;
            if (elapsed + 1e-4f < hitsDone * HitInterval) return;
            hitsDone++;
            bool last = hitsDone >= HitCount;
            bool struck = LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, direction, last ? LastMultiplier : DamageMultiplier, out bool canDisplace);
            if (struck) EmitCue(sim, caster, LancelotCues.Hit, victim.Position);
            if (!last && struck && victim.IsAlive && Stun(sim, caster, victim)) return;
            End(sim, caster);
            if (last && struck && canDisplace)
                sim.ApplyKnockback(victim, caster, direction, Knockback, KnockbackDuration, source: this);
        }

        void End(Simulation sim, Unit caster)
        {
            var victim = sim.GetUnit(VictimId);
            ResetSnapshotState();
            Settle(sim, victim);
            Settle(sim, caster);
        }

        static void Settle(Simulation sim, Unit unit)
        {
            if (unit != null && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y))
                unit.Position = sim.SettleOnNav(unit.Position);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsRunning) End(sim, caster);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster)) CancelActive(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (source != this && displaced != null && (displaced == owner || displaced.Id == VictimId)) CancelActive(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => CancelActive(sim, caster);
        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => IsRunning;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(VictimId);
            w.Write(elapsed);
            w.Write((byte)hitsDone);
            w.Write(direction.X);
            w.Write(direction.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            VictimId = r.ReadInt32();
            elapsed = r.ReadSingle();
            hitsDone = r.ReadByte();
            direction = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (VictimId < 0 || VictimId == caster.Id || !(elapsed >= 0f && elapsed <= DragDuration + 1f)
                || hitsDone < 1 || hitsDone >= HitCount || !Simulation.IsFinite(direction))
                throw new InvalidDataException("Bad LancelotDrag state.");
        }

        internal override void ResetSnapshotState()
        {
            VictimId = -1;
            elapsed = 0f;
            hitsDone = 0;
            direction = Vector2.UnitX;
        }
    }

    /// <summary>From Bruno: a dash through walls and enemies. A moment later three lightning rips open on everyone he passed.</summary>
    public sealed class LancelotRift : LancelotTechnique
    {
        public const string Name = "lancelot_technique_rift";
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        public float HitRadius { get; private set; }
        public int RipCount { get; private set; }
        public float RipDelay { get; private set; }
        public float RipInterval { get; private set; }
        public float RipMultiplier { get; private set; }

        public static LancelotRift FromData()
        {
            var a = new LancelotRift
            {
                Distance = LancelotCommon.Value(Name, "distance"),
                Speed = LancelotCommon.Value(Name, "speed"),
                HitRadius = LancelotCommon.Value(Name, "hit_radius"),
                RipCount = Math.Clamp((int)LancelotCommon.Value(Name, "rip_count"), 1, LancelotRiftModifier.MaxRips),
                RipDelay = LancelotCommon.Value(Name, "rip_delay"),
                RipInterval = LancelotCommon.Value(Name, "rip_interval"),
                RipMultiplier = LancelotCommon.Value(Name, "rip_strength_mult"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Distance;

        protected internal override bool CanCast(Simulation sim, Unit caster) => !caster.IsRooted && base.CanCast(sim, caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            var dash = LancelotCommon.Dash(caster, CombatLevel, HitRadius, Distance, Speed);
            dash.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            EmitCue(sim, caster, LancelotCues.Start);
            sim.StartDash(caster, this, caster.Position + dir * Distance, Speed, dash);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Strength * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!LancelotCommon.Damage(sim, caster, target, DamageMultiplier, out _)) return;
            EmitCue(sim, caster, LancelotCues.Hit, target.Position);
            // A second dash opens at once what the first one has left, instead of wiping it.
            if (sim.IsAuthority && target.IsAlive && LancelotCommon.MarkOf<LancelotRiftModifier>(caster, target) is LancelotRiftModifier old)
                while (old.RipsLeft > 0 && target.IsAlive)
                {
                    old.RipsLeft--;
                    Rip(sim, caster, target);
                }
            var rift = target.IsAlive ? sim.ApplyModifier<LancelotRiftModifier>(target, caster, RipDelay + RipInterval * (RipCount - 1)) : null;
            if (rift != null) rift.RipsLeft = RipCount;
        }

        /// <summary>One lightning opens on the marked enemy. Called by the mark on the authority.</summary>
        internal void Rip(Simulation sim, Unit caster, Unit target)
        {
            using (sim.Acting(caster, this))
            {
                EmitCue(sim, caster, LancelotCues.Rip, target.Position);
                sim.ApplyMagicalDamage(caster, target, caster.Strength * RipMultiplier, isDirect: false);
            }
        }
    }

    /// <summary>From Rohan: tears a page out of the nearest enemy, and one random skill of QWER goes with it for a while.</summary>
    public sealed class LancelotPage : LancelotTechnique
    {
        public const string Name = "lancelot_technique_page";
        static readonly int[] HudSlots = { 0, 1, 2, 5 }; // Q, W, E, R
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float DisableDuration { get; private set; }

        public static LancelotPage FromData()
        {
            var a = new LancelotPage
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                DisableDuration = LancelotCommon.Value(Name, "disable_duration"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var victim = LancelotCommon.Nearest(sim, caster, dir, Reach, Angle);
            if (victim == null || !LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, dir, DamageMultiplier, out _)) return;
            EmitCue(sim, caster, LancelotCues.Hit, victim.Position);
            var reader = victim.SharesOwnerHealth ? sim.GetHero(victim) ?? victim : victim;
            if (!sim.IsAuthority || !reader.IsAlive || !TryPick(sim, caster, reader, out int abilityIndex, out int hudSlot)) return;
            var page = sim.ApplyModifier<LancelotTornPageModifier>(reader, caster, DisableDuration);
            if (page == null) return;
            page.AbilityIndex = abilityIndex;
            page.HudSlot = hudSlot;
            page.TotalDuration = DisableDuration;
            page.Remaining = DisableDuration;
        }

        static bool TryPick(Simulation sim, Unit caster, Unit victim, out int abilityIndex, out int hudSlot)
        {
            abilityIndex = hudSlot = -1;
            var slots = Loadouts.Slots(victim.Loadout);
            if (slots == null) return false;
            uint hash = unchecked((uint)sim.Tick * 2654435761u ^ (uint)caster.Id * 40503u ^ (uint)victim.Id * 12289u);
            hash ^= hash >> 15;
            int start = (int)(hash % (uint)HudSlots.Length);
            for (int i = 0; i < HudSlots.Length; i++)
            {
                int slot = HudSlots[(start + i) % HudSlots.Length];
                int index = slot < slots.Count ? slots[slot] : -1;
                if (index < 0 || index >= victim.Abilities.Count) continue;
                var ability = victim.Abilities[index];
                if (ability.IsHiddenSlot(victim) || (ability.IsPassiveFor(victim) && !ability.HasActiveForm)) continue;
                abilityIndex = index;
                hudSlot = slot;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// From Kira: a touch that turns the enemy into a bomb; the second press blows it up wherever the enemy is by then.
    /// The bomb outlives the weapon: Q belongs to it until it is set off or its time runs out.
    /// </summary>
    public sealed class LancelotTouch : LancelotTwoPress
    {
        public const string Name = "lancelot_technique_touch";
        public float Reach { get; private set; }
        public float Angle { get; private set; }
        public float FuseDuration { get; private set; }
        public float BlastRadius { get; private set; }
        public float BlastMultiplier { get; private set; }

        public static LancelotTouch FromData()
        {
            var a = new LancelotTouch
            {
                Reach = LancelotCommon.Value(Name, "reach"),
                Angle = LancelotCommon.Value(Name, "angle"),
                FuseDuration = LancelotCommon.Value(Name, "fuse_duration"),
                BlastRadius = LancelotCommon.Value(Name, "blast_radius"),
                BlastMultiplier = LancelotCommon.Value(Name, "blast_strength_mult"),
            };
            a.LoadTechnique(Name);
            return a;
        }

        /// <summary>The live bomb of this Lancelot, or null.</summary>
        public static LancelotBombModifier BombOf(Unit caster) => LancelotCommon.MarkOf<LancelotBombModifier>(caster);

        public override float RangeHint => Reach;
        public override float ConeAngleHintFor(Unit caster) => Angle;
        public override bool AwaitsSecondPress(Unit caster) => BombOf(caster) != null;
        protected override float WindowLeft(Unit caster) => BombOf(caster)?.Remaining ?? 0f;
        protected override float WindowLength => FuseDuration;
        protected override void ExecuteSecond(Simulation sim, Unit caster, CastTarget target) => Blow(sim, caster, BombOf(caster));

        protected override void ExecuteFirst(Simulation sim, Unit caster, CastTarget target)
        {
            var dir = LancelotCommon.FaceAim(caster, target.Point);
            EmitCue(sim, caster, LancelotCues.Start);
            var victim = LancelotCommon.Nearest(sim, caster, dir, Reach, Angle);
            if (victim == null || !LancelotCommon.Strike(sim, caster, this, victim, CombatLevel, dir, DamageMultiplier, out _)) return;
            EmitCue(sim, caster, LancelotCues.Hit, victim.Position);
            if (victim.IsAlive) sim.ApplyModifier<LancelotBombModifier>(victim, caster, FuseDuration);
        }

        void Blow(Simulation sim, Unit caster, LancelotBombModifier bomb)
        {
            var center = bomb.Parent.Position;
            EmitCue(sim, caster, LancelotCues.Blast, center);
            if (!sim.IsAuthority) return;
            bomb.Parent.modifiers.Remove(bomb);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                float reach = BlastRadius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;
                // The one who carries the bomb is hit from the side of Lancelot, the others from the bomb.
                var from = enemy == bomb.Parent ? caster.Position : center;
                LancelotCommon.Strike(sim, caster, this, enemy, CombatLevel,
                    Simulation.SafeDirection(from, enemy.Position, caster.Facing, out _), BlastMultiplier, out _, from);
            }
        }
    }
}