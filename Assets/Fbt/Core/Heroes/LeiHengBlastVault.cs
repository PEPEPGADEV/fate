using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng T (lei_heng_t — Blast Vault, unlocked by <see cref="LeiHengTalents.BlastVault"/>):
    /// 0.08 s cast, 10 s cooldown. Cursor aims the vault destination (<c>vaultDir</c>): Lei Heng turns to face
    /// <c>-vaultDir</c> (<see cref="DashParams.KeepFacing"/> = true), consumes 1 round if available, and fires a
    /// 130-degree propellant blast cone (340 u radius, LVL 1) behind him along <c>-vaultDir</c> dealing magical
    /// damage, Burn, and <see cref="LeiHengSlowModifier"/>, while vaulting 525 u toward the cursor at 2500 u/s.
    /// </summary>
    public sealed class LeiHengBlastVault : Ability
    {
        public const string Name = "lei_heng_t";

        public int CombatLevel { get; set; } = 1;
        public float VaultDistance { get; private set; } = 525f;
        public float VaultSpeed { get; private set; } = 2500f;
        public float ConeRadius { get; private set; } = 340f;
        public float ConeAngle { get; private set; } = 130f;
        public float DamageMultiplier { get; private set; } = 1.9f;
        public float SlowPercent { get; private set; } = 40f;
        public float SlowDuration { get; private set; } = 1.5f;
        public int BurnStacks { get; private set; } = 3;

        public LeiHengAmmoKind ActiveVaultAmmo { get; internal set; }

        public static LeiHengBlastVault Of(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengBlastVault found) return found;
            return null;
        }

        public static LeiHengBlastVault FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            return new LeiHengBlastVault
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 1f)),
                CastTime = Kv1.Float(values, "custom_cast_time", 0.08f),
                Cooldown = Kv1.Float(values, "custom_cooldown", 10.0f),
                VaultDistance = Kv1.Float(values, "vault_distance", 525f),
                VaultSpeed = Kv1.Float(values, "vault_speed", 2500f),
                ConeRadius = Kv1.Float(values, "cone_radius", 340f),
                ConeAngle = Kv1.Float(values, "cone_angle", 130f),
                DamageMultiplier = Kv1.Float(values, "damage_multiplier", 1.9f),
                SlowPercent = Kv1.Float(values, "slow_percent", 40f),
                SlowDuration = Kv1.Float(values, "slow_duration", 1.5f),
                BurnStacks = Math.Max(0, (int)Kv1.Float(values, "burn_stacks", 3f)),
            };
        }

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => VaultDistance;
        public override float AreaHint => ConeRadius;
        public override bool AimOnHudClick => true;

        internal override bool IsHiddenSlot(Unit caster) => !LeiHengTalents.HasBlastVault(caster);
        protected internal override bool CanCast(Simulation sim, Unit caster) => LeiHengTalents.HasBlastVault(caster);
        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) =>
            LeiHengTalents.HasBlastVault(caster);

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var vaultDir = Simulation.SafeDirection(caster.Position, caster.CastTarget.Point, caster.Facing, out _);
            Simulation.Face(caster, -vaultDir, instant: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!LeiHengTalents.HasBlastVault(caster)) return;

            var vaultDir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            var blastDir = -vaultDir;
            Simulation.Face(caster, blastDir, instant: true);

            var d = LeiHengD.Of(caster);
            var ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
            ActiveVaultAmmo = ammo;

            float maxReach = ConeRadius + Simulation.HullRadius;
            float minDot = MathF.Cos(ConeAngle * MathF.PI / 360f);
            float rawDmg = LeiHengD.AttackPower(caster) * DamageMultiplier;
            int level = EffectiveCombatLevel(caster);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                var offset = seen - caster.Position;
                float dist = offset.Length();
                if (dist > maxReach) continue;
                if (ConeAngle < 360f && dist > 1e-4f && Vector2.Dot(blastDir, offset) < dist * minDot - 1e-6f)
                    continue;

                var def = sim.ResolveDefense(enemy, level, blastDir, caster.Position, canParry: false, out _, seen,
                    blockedDamage: sim.EstimateHitDamage(caster, enemy, rawDmg, magical: true),
                    attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                {
                    LeiHengD.TryDealUnbreakableChip(sim, caster, enemy, rawDmg, ammo);
                    continue;
                }

                sim.ApplyMagicalDamage(caster, enemy, rawDmg);
                if (enemy.IsAlive)
                {
                    d?.ApplyBurn(sim, caster, enemy, BurnStacks);
                    if (sim.IsAuthority && SlowDuration > 0f && SlowPercent > 0f)
                    {
                        var slow = sim.ApplyModifier<LeiHengSlowModifier>(enemy, caster, SlowDuration);
                        if (slow != null)
                        {
                            slow.SlowPercent = SlowPercent;
                            slow.TotalDuration = SlowDuration;
                            slow.Remaining = Math.Max(slow.Remaining, SlowDuration);
                        }
                    }
                }
            }

            if (!caster.IsAlive || caster.IsStunned)
            {
                ActiveVaultAmmo = LeiHengAmmoKind.None;
                return;
            }

            float vaultDist = Math.Max(1f, VaultDistance);
            float vaultSpeed = Math.Max(1f, VaultSpeed);
            var dp = new DashParams
            {
                Duration = vaultDist / vaultSpeed,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, caster.Position + vaultDir * vaultDist, vaultSpeed, dp);
            if (caster.Dash == null)
                ActiveVaultAmmo = LeiHengAmmoKind.None;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ActiveVaultAmmo = LeiHengAmmoKind.None;

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) =>
            ActiveVaultAmmo = LeiHengAmmoKind.None;

        internal override void OnOwnerKilled(Simulation sim, Unit caster) =>
            ActiveVaultAmmo = LeiHengAmmoKind.None;

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ActiveVaultAmmo = LeiHengAmmoKind.None;
            if (caster == null) return;
            if (caster.Casting == this)
                sim?.CancelCast(caster, startCooldown: false);
            if (caster.Dash is DashState dash && dash.AbilityIndex == caster.abilities.IndexOf(this))
                sim?.EndDash(caster, DashEnd.Interrupted);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => ActiveVaultAmmo != LeiHengAmmoKind.None;

        internal override void WriteState(BinaryWriter w) => w.Write((byte)ActiveVaultAmmo);

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawAmmo = r.ReadByte();
            if (rawAmmo > (byte)LeiHengAmmoKind.Savage)
                throw new InvalidDataException("Bad LeiHengBlastVault snapshot state.");
            ActiveVaultAmmo = (LeiHengAmmoKind)rawAmmo;
        }

        internal override void ResetSnapshotState() => ActiveVaultAmmo = LeiHengAmmoKind.None;
    }
}
