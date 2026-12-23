using System;
using System.IO;

namespace Fbt.Core
{
    public enum DummyDefenseMode : byte
    {
        None = 0,
        Block = 1,
        Parry = 2,
    }

    /// <summary>Training override or bonus applied to LVL 1..5 attacks and active skill defenses.</summary>
    public enum TrainingLevelMode : byte
    {
        Auto = 0,
        Fixed1 = 1,
        Fixed2 = 2,
        Fixed3 = 3,
        Fixed4 = 4,
        Fixed5 = 5,
        Bonus1 = 6,
        Bonus2 = 7,
        Bonus3 = 8,
        Bonus4 = 9,
    }

    public sealed class TrainingDummyState
    {
        public const float ComboResetDelay = 2.0f;
        public const float AutoHealDelay = 2.0f;

        public bool Enabled { get; set; }
        public int ControlledUnitId { get; set; }
        public DummyDefenseMode DefenseMode { get; set; }
        public int DefenseLevel { get; set; } = 2;
        public float DefenseAngle { get; set; } = 180f;
        public bool AutoFace { get; set; } = true;
        public bool AutoHeal { get; set; } = true;
        public bool InfiniteHp { get; set; } = true;
        public TrainingLevelMode EnemyCombatLevel { get; set; }

        public int ComboHits { get; internal set; }
        public float ComboDamage { get; internal set; }
        public float LastHitDamage { get; internal set; }
        public float ComboDuration { get; internal set; }
        public float IdleSinceHit { get; internal set; }
        public float ComboDps => ComboDuration > 0.05f ? ComboDamage / ComboDuration : ComboDamage;

        float pendingSpan;

        public void ResetCombo()
        {
            ComboHits = 0;
            ComboDamage = 0f;
            LastHitDamage = 0f;
            ComboDuration = 0f;
            IdleSinceHit = 0f;
            pendingSpan = 0f;
        }

        Unit ResolvePlayerHero(Simulation sim)
        {
            var controlled = sim.GetUnit(ControlledUnitId);
            return controlled?.Kind == UnitKind.Master ? sim.GetHero(controlled) : controlled;
        }

        public bool IsDummyHero(Simulation sim, Unit unit)
        {
            if (!Enabled || sim == null || unit == null || unit.Kind != UnitKind.Hero) return false;
            var playerHero = ResolvePlayerHero(sim);
            if (playerHero == null) return false;
            return unit.Id != playerHero.Id && unit.Team != playerHero.Team;
        }

        public bool IsInfiniteHpTarget(Simulation sim, Unit unit) =>
            InfiniteHp && IsDummyHero(sim, unit);

        public void ClearDummyDefense(Unit unit) =>
            unit?.modifiers.RemoveAll(m => m is DefenseModifier dm && dm.SourceAbility == -1 && !dm.Persistent);

        public static int ApplyLevelMode(Unit unit, int level)
        {
            if (unit == null || level < 1 || level > 5) return level;
            var mode = unit.TrainingLevelMode;
            if (mode == TrainingLevelMode.Auto) return level;
            if (mode <= TrainingLevelMode.Fixed5) return (int)mode;
            return Math.Clamp(level + ((int)mode - (int)TrainingLevelMode.Fixed5), 1, 5);
        }

        public void SyncEnemyCombatLevels(Simulation sim)
        {
            if (sim == null) return;
            var playerHero = ResolvePlayerHero(sim);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Hero) continue;
                bool isEnemy = playerHero != null && u.Id != playerHero.Id && u.Team != playerHero.Team;
                u.TrainingLevelMode = isEnemy ? EnemyCombatLevel : TrainingLevelMode.Auto;
            }
        }

        internal void RecordHit(Simulation sim, Unit attackerHero, Unit target, float dealt)
        {
            if (!Enabled || target == null || target.Kind != UnitKind.Hero || dealt <= 0f) return;
            var playerHero = ResolvePlayerHero(sim);
            if (playerHero != null)
            {
                if (target.Id == playerHero.Id || target.Team == playerHero.Team) return;
            }
            else if (attackerHero == null || target.Team == attackerHero.Team)
            {
                return;
            }

            LastHitDamage = dealt;
            if (ComboHits <= 0)
            {
                ComboHits = 1;
                ComboDamage = dealt;
                ComboDuration = 0f;
                IdleSinceHit = 0f;
                pendingSpan = 0f;
            }
            else
            {
                ComboHits++;
                ComboDamage += dealt;
                ComboDuration += pendingSpan;
                pendingSpan = 0f;
                IdleSinceHit = 0f;
            }
        }

        internal void Step(Simulation sim)
        {
            SyncEnemyCombatLevels(sim);
            if (!Enabled) return;
            var playerHero = ResolvePlayerHero(sim);
            float dt = Simulation.TickDt * sim.GlobalTimeScale;

            if (ComboHits > 0)
            {
                bool anyStunned = false;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!u.IsAlive || u.Kind != UnitKind.Hero) continue;
                    if (playerHero != null && (u.Id == playerHero.Id || u.Team == playerHero.Team)) continue;
                    if (u.IsStunned) { anyStunned = true; break; }
                }
                if (anyStunned)
                {
                    ComboDuration += pendingSpan + dt;
                    pendingSpan = 0f;
                    IdleSinceHit = 0f;
                }
                else
                {
                    IdleSinceHit += dt;
                    pendingSpan += dt;
                    if (IdleSinceHit >= ComboResetDelay - 1e-4f)
                    {
                        ComboHits = 0;
                        ComboDamage = 0f;
                        ComboDuration = 0f;
                        IdleSinceHit = 0f;
                        pendingSpan = 0f;
                    }
                }
            }

            if (playerHero == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Kind != UnitKind.Hero || u.Id == playerHero.Id || u.Team == playerHero.Team)
                    continue;

                if (AutoFace && Simulation.CanUnitAct(u) && !u.MoveTarget.HasValue)
                    Simulation.Face(u, playerHero.Position - u.Position, instant: false);

                if (DefenseMode != DummyDefenseMode.None && !u.IsStunned)
                {
                    int wantLevel = Math.Clamp(DefenseLevel, 1, 5);
                    float wantAngle = Math.Clamp(DefenseAngle, 30f, 360f);
                    var wantParry = DefenseMode == DummyDefenseMode.Parry ? ParryKind.Reflect : ParryKind.None;
                    DefenseModifier regular = null;
                    for (int m = 0; m < u.modifiers.Count; m++)
                        if (u.modifiers[m] is DefenseModifier dm && !dm.Persistent) { regular = dm; break; }
                    if (regular == null)
                    {
                        sim.ApplyDefense(u, u, wantLevel, 0.5f, wantAngle, wantParry);
                    }
                    else if (regular.SourceAbility == -1
                        && (regular.Level != wantLevel || MathF.Abs(regular.Angle - wantAngle) > 1e-3f
                            || regular.Parry != wantParry || regular.Remaining < 0.1f))
                    {
                        sim.ApplyDefense(u, u, wantLevel, 0.5f, wantAngle, wantParry);
                    }
                }
                else
                {
                    u.modifiers.RemoveAll(m => m is DefenseModifier dm && dm.SourceAbility == -1 && !dm.Persistent);
                }

                if (AutoHeal && u.Health < u.MaxHealth && !u.IsStunned
                    && (u.LastDamagedTick < 0 || (sim.Tick - u.LastDamagedTick) * Simulation.TickDt >= AutoHealDelay - 1e-4f))
                {
                    sim.Heal(u, u.MaxHealth, bypassInterceptors: true);
                }
            }
        }

        internal void Write(BinaryWriter w)
        {
            byte header = 0;
            if (Enabled) header |= 1 << 0;
            if (EnemyCombatLevel != TrainingLevelMode.Auto) header |= 1 << 1;
            w.Write(header);
            if ((header & (1 << 1)) != 0) w.Write((byte)EnemyCombatLevel);
            if (header == 0) return;
            w.Write(ControlledUnitId);
            if (!Enabled) return;
            w.Write((byte)DefenseMode);
            w.Write((byte)Math.Clamp(DefenseLevel, 1, 5));
            w.Write(Math.Clamp(DefenseAngle, 30f, 360f));
            byte flags = 0;
            if (AutoFace) flags |= 1 << 0;
            if (AutoHeal) flags |= 1 << 1;
            if (InfiniteHp) flags |= 1 << 2;
            w.Write(flags);
            w.Write(ComboHits);
            w.Write(ComboDamage);
            w.Write(LastHitDamage);
            w.Write(ComboDuration);
            w.Write(IdleSinceHit);
            w.Write(pendingSpan);
        }

        internal void Read(BinaryReader r)
        {
            byte header = r.ReadByte();
            if ((header & ~0x03) != 0) throw new InvalidDataException("Bad training dummy header.");
            TrainingLevelMode enemyLvl = TrainingLevelMode.Auto;
            if ((header & (1 << 1)) != 0)
            {
                byte modeRaw = r.ReadByte();
                if (modeRaw > (byte)TrainingLevelMode.Bonus4)
                    throw new InvalidDataException("Bad training enemy combat level.");
                enemyLvl = (TrainingLevelMode)modeRaw;
            }
            if (header == 0)
            {
                Enabled = false;
                ControlledUnitId = 0;
                DefenseMode = DummyDefenseMode.None;
                DefenseLevel = 2;
                DefenseAngle = 180f;
                AutoFace = true;
                AutoHeal = true;
                InfiniteHp = true;
                EnemyCombatLevel = TrainingLevelMode.Auto;
                ResetCombo();
                return;
            }
            int ctrlId = r.ReadInt32();
            if (ctrlId < -1 || ctrlId > 4096) throw new InvalidDataException("Bad training dummy state.");
            if ((header & (1 << 0)) == 0)
            {
                Enabled = false;
                ControlledUnitId = ctrlId;
                DefenseMode = DummyDefenseMode.None;
                DefenseLevel = 2;
                DefenseAngle = 180f;
                AutoFace = true;
                AutoHeal = true;
                InfiniteHp = true;
                EnemyCombatLevel = enemyLvl;
                ResetCombo();
                return;
            }
            Enabled = true;
            EnemyCombatLevel = enemyLvl;
            byte modeByte = r.ReadByte();
            byte lvlByte = r.ReadByte();
            float angle = r.ReadSingle();
            byte flags = r.ReadByte();
            int hits = r.ReadInt32();
            float dmg = r.ReadSingle();
            float lastHit = r.ReadSingle();
            float dur = r.ReadSingle();
            float idle = r.ReadSingle();
            float pending = r.ReadSingle();

            if (ctrlId < -1 || ctrlId > 4096
                || modeByte > (byte)DummyDefenseMode.Parry
                || lvlByte < 1 || lvlByte > 5
                || !float.IsFinite(angle) || angle < 30f || angle > 360f
                || hits < 0 || hits > 1_000_000
                || !float.IsFinite(dmg) || dmg < 0f
                || !float.IsFinite(lastHit) || lastHit < 0f
                || !float.IsFinite(dur) || dur < 0f
                || !float.IsFinite(idle) || idle < 0f
                || !float.IsFinite(pending) || pending < 0f)
                throw new InvalidDataException("Bad training dummy state.");

            ControlledUnitId = ctrlId;
            DefenseMode = (DummyDefenseMode)modeByte;
            DefenseLevel = lvlByte;
            DefenseAngle = angle;
            AutoFace = (flags & (1 << 0)) != 0;
            AutoHeal = (flags & (1 << 1)) != 0;
            InfiniteHp = (flags & (1 << 2)) != 0;
            ComboHits = hits;
            ComboDamage = dmg;
            LastHitDamage = lastHit;
            ComboDuration = dur;
            IdleSinceHit = idle;
            pendingSpan = pending;
        }
    }
}
