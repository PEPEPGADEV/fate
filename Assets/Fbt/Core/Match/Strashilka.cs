using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum StrashilkaMineStage : byte
    {
        Idle = 0,
        Armed = 1,
        Opening = 2,
    }

    public enum StrashilkaHunterStage : byte
    {
        Idle = 0,
        Dash = 1,
        Combo = 2,
    }

    /// <summary>
    /// Strashilka trap chest (items/strashilka.lua): checks enemy heroes every 0.1 s within 300 u,
    /// stuns + revokes seals for a duration scaling with how long the bait lay armed before proccing
    /// (min 0.5 s up to 4.5 s over 20 s), opens the chest, and summons Bashenan behind the closest victim.
    /// </summary>
    public sealed class StrashilkaMineAbility : Ability, IPassiveStatsAbility
    {
        public const float CheckInterval = 0.1f;
        public const float OpenDuration = 3f;

        public override bool IsPassive => true;
        bool IPassiveStatsAbility.GrantsPersistentInvisibility(Unit owner) => Stage == StrashilkaMineStage.Armed;
        public StrashilkaMineStage Stage { get; private set; }
        public float Timer { get; private set; }
        public float ArmedElapsed { get; private set; }
        public int OpenEvent { get; private set; }
        public bool HasSquashPayload { get; private set; }

        public float CurrentStunDuration => ComputeStunDuration(ArmedElapsed);

        public static float ComputeStunDuration(float armedSeconds)
        {
            float min = ItemCatalog.StrashilkaMinStunDuration;
            float max = Math.Max(min, ItemCatalog.StrashilkaStunDuration);
            float ramp = ItemCatalog.StrashilkaRampDuration;
            if (ramp <= 1e-4f) return max;
            float t = Math.Clamp(armedSeconds / ramp, 0f, 1f);
            return min + (max - min) * t;
        }

        public static StrashilkaMineAbility Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is StrashilkaMineAbility m) return m;
            return null;
        }

        internal void Arm(bool hasSquashPayload = false)
        {
            Stage = StrashilkaMineStage.Armed;
            Timer = CheckInterval;
            ArmedElapsed = 0f;
            HasSquashPayload = hasSquashPayload;
        }

        internal void RemoveNow(Unit mine)
        {
            Stage = StrashilkaMineStage.Idle;
            Timer = 0f;
            ArmedElapsed = 0f;
            HasSquashPayload = false;
            mine.Health = 0f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);

        internal void Step(Simulation sim, Unit mine, float dt)
        {
            if (!sim.IsAuthority || Stage == StrashilkaMineStage.Idle || !mine.IsAlive) return;
            if (Stage == StrashilkaMineStage.Armed)
                ArmedElapsed = Math.Min(ItemCatalog.StrashilkaRampDuration, ArmedElapsed + dt);
            Timer -= dt;
            if (Timer > 1e-4f) return;

            if (Stage == StrashilkaMineStage.Opening)
            {
                RemoveNow(mine);
                return;
            }

            float radius = ItemCatalog.StrashilkaRadius;
            float radiusSq = radius * radius;
            Unit closest = null;
            float closestDistSq = float.MaxValue;
            var ownerHero = sim.GetHero(mine);
            float stunDur = CurrentStunDuration;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(mine, u, isDirect: false)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, mine.Position);
                if (d2 <= radiusSq && d2 < closestDistSq)
                {
                    closestDistSq = d2;
                    closest = u;
                }
            }

            if (closest == null)
            {
                Timer = CheckInterval;
                return;
            }

            Stage = StrashilkaMineStage.Opening;
            Timer = OpenDuration;
            OpenEvent++;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!sim.CanHitEnemy(mine, u, isDirect: false)) continue;
                if (Vector2.DistanceSquared(u.Position, mine.Position) > radiusSq) continue;
                sim.ApplyModifier<StunModifier>(u, ownerHero, stunDur, isDirect: false);
                if (u.Kind == UnitKind.Hero)
                {
                    var rev = sim.ApplyModifier<RevokeModifier>(u, ownerHero, stunDur, isDirect: false);
                    if (rev != null) rev.TotalDuration = stunDur;
                }
            }

            if (ownerHero != null)
            {
                sim.SummonStrashilkaHunter(ownerHero, mine, closest);
                if (HasSquashPayload)
                    sim.SummonStrashilkaSquash(ownerHero, mine, closest);
            }
        }

        internal override bool HasSnapshotState => Stage != StrashilkaMineStage.Idle || Timer != 0f || ArmedElapsed != 0f || OpenEvent != 0 || HasSquashPayload;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)((byte)Stage | (HasSquashPayload ? 0x80 : 0)));
            w.Write(Timer);
            w.Write(ArmedElapsed);
            w.Write(OpenEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte raw = r.ReadByte();
            bool squashPayload = (raw & 0x80) != 0;
            byte st = (byte)(raw & 0x7F);
            Timer = r.ReadSingle();
            ArmedElapsed = r.ReadSingle();
            OpenEvent = r.ReadInt32();
            if (st > (byte)StrashilkaMineStage.Opening || !float.IsFinite(Timer)
                || !float.IsFinite(ArmedElapsed) || ArmedElapsed < 0f || ArmedElapsed > 600f
                || OpenEvent < 0)
                throw new InvalidDataException("Bad strashilka mine state.");
            Stage = (StrashilkaMineStage)st;
            HasSquashPayload = squashPayload;
        }

        internal override void ResetSnapshotState()
        {
            Stage = StrashilkaMineStage.Idle;
            Timer = 0f;
            ArmedElapsed = 0f;
            OpenEvent = 0;
            HasSquashPayload = false;
        }
    }

    /// <summary>
    /// Bashenan hunter summoned by Strashilka (items/strashilka.lua): dashes 1800 u from behind the
    /// victim over 2.5 s, then executes the 9-step combo (7 hits × 35 dmg + 1 s stun/revoke) and
    /// finishes with the 2.72 s throw (75 dmg, 500 u knockback, 300 u height, 1.2 s stun/revoke).
    /// </summary>
    public sealed class StrashilkaHunterAbility : Ability
    {
        public const float SpawnBehind = 1800f;
        public const float WaitDuration = 2.5f;
        public const float DashRadius = 96f;
        public const float Linger = 1.5f;
        public const float ThrowTime = 2.72f;
        public const float ThrowHeight = 300f;
        public const float ThrowDuration = 1.2f;
        public const float ComboLeashRange = 450f;

        public readonly struct ComboStep
        {
            public readonly float Time;
            public readonly string Sequence;
            public readonly int CloneIndex;
            public readonly bool Hit;
            public readonly string[] Sounds;

            public ComboStep(float time, string sequence, int cloneIndex, bool hit, params string[] sounds)
            {
                Time = time;
                Sequence = sequence;
                CloneIndex = cloneIndex;
                Hit = hit;
                Sounds = sounds;
            }
        }

        public static readonly ComboStep[] ComboSteps =
        {
            new ComboStep(0.00f, "strashilka_one", -1, false, "Items/Strashilka/BS-F2", "Items/Strashilka/K-UW-F2Hit"),
            new ComboStep(0.20f, "strashilka_two", 31, true, "Items/Strashilka/K-UW-F2Hit2"),
            new ComboStep(0.42f, "strashilka_two", 31, true, "Items/Strashilka/BS-Hit"),
            new ComboStep(0.66f, "strashilka_three", 32, true),
            new ComboStep(0.92f, "strashilka_four", 33, true, "Items/Strashilka/BS-F3"),
            new ComboStep(1.20f, "strashilka_five", 34, true),
            new ComboStep(1.50f, "strashilka_six", 35, true),
            new ComboStep(1.82f, "spell_six", 36, true, "Items/Strashilka/BS-F4"),
            new ComboStep(2.22f, "spell_slam_one", -1, false, "Items/Strashilka/K-UW-W2ZQ"),
        };

        public static float TotalComboDuration => ComboSteps[ComboSteps.Length - 1].Time + Linger;

        public override bool IsPassive => true;
        public StrashilkaHunterStage Stage { get; private set; }
        public int MineUnitId { get; private set; } = -1;
        public int VictimUnitId { get; private set; } = -1;
        public Vector2 DashDirection { get; private set; } = Vector2.UnitX;
        public float ComboElapsed { get; private set; }
        public int NextStepIndex { get; private set; }
        public bool ThrowDone { get; private set; }
        public int SpawnEvent { get; private set; }
        public int StepEvent { get; private set; }
        public int LastStepIndex { get; private set; } = -1;
        public int ThrowEvent { get; private set; }

        public static StrashilkaHunterAbility Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.Abilities.Count; i++)
                    if (unit.Abilities[i] is StrashilkaHunterAbility h) return h;
            return null;
        }

        internal void StartHunt(Simulation sim, Unit hunter, Unit mine, Unit victim)
        {
            MineUnitId = mine?.Id ?? -1;
            VictimUnitId = -1;
            ComboElapsed = 0f;
            NextStepIndex = 0;
            LastStepIndex = -1;
            ThrowDone = false;

            var dest = victim.Position;
            var dir = MasterCore.SafeDirection(hunter.Position, dest, victim.Facing);
            float dist = Vector2.Distance(hunter.Position, dest);
            float speed = Math.Max(1f, dist / WaitDuration);

            DashDirection = dir;
            Simulation.Face(hunter, dir, instant: true);
            Stage = StrashilkaHunterStage.Dash;
            SpawnEvent++;

            var p = new DashParams
            {
                Duration = WaitDuration + 0.5f,
                HitRadius = DashRadius,
                ForwardRadius = -1f,
                CollisionRadius = DashRadius,
                Level = 0,
                StopOnHit = true,
                TerrainMode = DashTerrainMode.PassThrough,
            };
            sim.StartDash(hunter, this, dest, speed, p, slowImmune: false);
            if (hunter.Dash == null)
            {
                if (MineUnitId >= 0 && sim.GetUnit(MineUnitId) is Unit m)
                    StrashilkaMineAbility.Of(m)?.RemoveNow(m);
                Despawn(hunter);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) => Step(sim, caster, dt);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!sim.IsAuthority || Stage != StrashilkaHunterStage.Dash) return;
            VictimUnitId = target.Id;
            var owner = sim.GetHero(caster);
            float stun = ItemCatalog.StrashilkaHitStun;
            sim.ApplyModifier<StunModifier>(target, owner, stun, isDirect: false);
            if (target.Kind == UnitKind.Hero)
            {
                var rev = sim.ApplyModifier<RevokeModifier>(target, owner, stun, isDirect: false);
                if (rev != null) rev.TotalDuration = stun;
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!sim.IsAuthority) return;
            if (MineUnitId >= 0 && sim.GetUnit(MineUnitId) is Unit mine)
                StrashilkaMineAbility.Of(mine)?.RemoveNow(mine);
            MineUnitId = -1;

            if (VictimUnitId >= 0 && sim.GetUnit(VictimUnitId) != null)
            {
                Stage = StrashilkaHunterStage.Combo;
                ComboElapsed = 0f;
                NextStepIndex = 0;
                ThrowDone = false;
                ExecuteComboStep(sim, caster, 0);
                if (Stage == StrashilkaHunterStage.Combo) NextStepIndex = 1;
            }
            else
            {
                Despawn(caster);
            }
        }

        internal void Step(Simulation sim, Unit hunter, float dt)
        {
            if (!sim.IsAuthority || Stage != StrashilkaHunterStage.Combo || !hunter.IsAlive) return;
            ComboElapsed += dt;

            while (NextStepIndex < ComboSteps.Length && ComboElapsed >= ComboSteps[NextStepIndex].Time - 1e-4f)
            {
                ExecuteComboStep(sim, hunter, NextStepIndex);
                if (Stage != StrashilkaHunterStage.Combo) return;
                NextStepIndex++;
            }

            if (!ThrowDone && ComboElapsed >= ThrowTime - 1e-4f)
            {
                ThrowDone = true;
                ExecuteThrow(sim, hunter);
                if (Stage != StrashilkaHunterStage.Combo) return;
            }

            if (ComboElapsed >= TotalComboDuration - 1e-4f)
                Despawn(hunter);
        }

        void ExecuteComboStep(Simulation sim, Unit hunter, int stepIdx)
        {
            var victim = VictimUnitId >= 0 ? sim.GetUnit(VictimUnitId) : null;
            if (victim != null && victim.IsAlive && Vector2.Distance(hunter.Position, victim.Position) > ComboLeashRange)
            {
                Despawn(hunter);
                return;
            }

            LastStepIndex = stepIdx;
            StepEvent++;

            var step = ComboSteps[stepIdx];
            if (!step.Hit) return;

            var owner = sim.GetHero(hunter) ?? hunter;
            if (victim != null && victim.IsAlive && victim.IsTargetable)
            {
                var prevSource = sim.activeDamageSource;
                int prevCode = sim.activeDamageAbilityCode;
                bool prevMaster = sim.activeDamageFromMaster;
                sim.activeDamageSource = DamageSourceKind.Item;
                sim.activeDamageAbilityCode = -(int)ItemId.Strashilka - 2;
                sim.activeDamageFromMaster = false;
                try { sim.ApplyMagicalDamage(owner, victim, ItemCatalog.StrashilkaHitDamage, isDirect: false); }
                finally { sim.activeDamageAbilityCode = prevCode; sim.activeDamageFromMaster = prevMaster; sim.activeDamageSource = prevSource; }
                if (victim.IsAlive && victim.IsTargetable)
                {
                    float stun = ItemCatalog.StrashilkaHitStun;
                    sim.ApplyModifier<StunModifier>(victim, owner, stun, isDirect: false);
                    if (victim.Kind == UnitKind.Hero)
                    {
                        var rev = sim.ApplyModifier<RevokeModifier>(victim, owner, stun, isDirect: false);
                        if (rev != null) rev.TotalDuration = stun;
                    }
                }
            }
        }

        void ExecuteThrow(Simulation sim, Unit hunter)
        {
            var victim = VictimUnitId >= 0 ? sim.GetUnit(VictimUnitId) : null;
            if (victim == null || !victim.IsAlive || !victim.IsTargetable) return;
            if (Vector2.Distance(hunter.Position, victim.Position) > ComboLeashRange)
            {
                Despawn(hunter);
                return;
            }
            var owner = sim.GetHero(hunter) ?? hunter;
            var prevSource = sim.activeDamageSource;
            int prevCode = sim.activeDamageAbilityCode;
            bool prevMaster = sim.activeDamageFromMaster;
            sim.activeDamageSource = DamageSourceKind.Item;
            sim.activeDamageAbilityCode = -(int)ItemId.Strashilka - 2;
            sim.activeDamageFromMaster = false;
            try { sim.ApplyMagicalDamage(owner, victim, ItemCatalog.StrashilkaThrowDamage, isDirect: false); }
            finally { sim.activeDamageAbilityCode = prevCode; sim.activeDamageFromMaster = prevMaster; sim.activeDamageSource = prevSource; }
            if (!victim.IsAlive || !victim.IsTargetable) return;

            ThrowEvent++;
            sim.ApplyKnockback(victim, hunter, DashDirection, ItemCatalog.StrashilkaThrowDistance, ThrowDuration, ThrowHeight, isDirect: false);
            sim.ApplyModifier<StunModifier>(victim, owner, ThrowDuration, isDirect: false);
            if (victim.Kind == UnitKind.Hero)
            {
                var rev = sim.ApplyModifier<RevokeModifier>(victim, owner, ThrowDuration, isDirect: false);
                if (rev != null) rev.TotalDuration = ThrowDuration;
            }
        }

        void Despawn(Unit hunter)
        {
            Stage = StrashilkaHunterStage.Idle;
            MineUnitId = -1;
            VictimUnitId = -1;
            hunter.Dash = null;
            hunter.Health = 0f;
        }

        internal override bool HasSnapshotState => Stage != StrashilkaHunterStage.Idle || MineUnitId != -1
            || VictimUnitId != -1 || DashDirection != Vector2.UnitX || ComboElapsed != 0f || NextStepIndex != 0 || ThrowDone
            || SpawnEvent != 0 || StepEvent != 0 || LastStepIndex != -1 || ThrowEvent != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(MineUnitId);
            w.Write(VictimUnitId);
            w.Write(DashDirection.X);
            w.Write(DashDirection.Y);
            w.Write(ComboElapsed);
            w.Write((byte)NextStepIndex);
            w.Write(ThrowDone);
            w.Write(SpawnEvent);
            w.Write(StepEvent);
            w.Write((sbyte)LastStepIndex);
            w.Write(ThrowEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte st = r.ReadByte();
            MineUnitId = r.ReadInt32();
            VictimUnitId = r.ReadInt32();
            DashDirection = new Vector2(r.ReadSingle(), r.ReadSingle());
            ComboElapsed = r.ReadSingle();
            NextStepIndex = r.ReadByte();
            ThrowDone = r.ReadBoolean();
            SpawnEvent = r.ReadInt32();
            StepEvent = r.ReadInt32();
            LastStepIndex = r.ReadSByte();
            ThrowEvent = r.ReadInt32();
            if (st > (byte)StrashilkaHunterStage.Combo
                || (MineUnitId != -1 && sim.GetUnit(MineUnitId) == null)
                || (VictimUnitId != -1 && sim.GetUnit(VictimUnitId) == null)
                || !Simulation.IsFinite(DashDirection)
                || !(ComboElapsed >= 0f && ComboElapsed <= 20f)
                || NextStepIndex > ComboSteps.Length
                || SpawnEvent < 0 || StepEvent < 0 || ThrowEvent < 0
                || LastStepIndex < -1 || LastStepIndex >= ComboSteps.Length)
                throw new InvalidDataException("Bad strashilka hunter state.");
            Stage = (StrashilkaHunterStage)st;
        }

        internal override void ResetSnapshotState()
        {
            Stage = StrashilkaHunterStage.Idle;
            MineUnitId = VictimUnitId = -1;
            DashDirection = Vector2.UnitX;
            ComboElapsed = 0f;
            NextStepIndex = 0;
            LastStepIndex = -1;
            ThrowDone = false;
            SpawnEvent = StepEvent = ThrowEvent = 0;
        }
    }
}
