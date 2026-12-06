using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng T (lei_heng_t — Winged Tiger, unlocked by <see cref="LeiHengTalents.WingedTiger"/>):
    /// Spends 1 loaded round to perform a rapid directional propellant dash (0 CD, up to 3 uses before reloading
    /// via <see cref="LeiHengD"/>). While Red 1 Shin (<see cref="LeiHengShinModifier"/>) is active, switches to a
    /// bullet-free dash on an 8 s cooldown so the talent remains usable after the once-per-round reload runs dry.
    /// </summary>
    public sealed class LeiHengT : Ability
    {
        public const string Name = "lei_heng_t";

        public float DashDistance { get; private set; } = 520f;
        public float DashSpeed { get; private set; } = 2400f;
        public int MaxUsesBeforeReload { get; private set; } = LeiHengTalents.WingedTigerMaxUses;

        public int UsesRemaining { get; internal set; } = LeiHengTalents.WingedTigerMaxUses;
        public LeiHengAmmoKind ActiveDashAmmo { get; internal set; }

        public static bool UsesShinCooldownMode(Unit caster) => LeiHengShinModifier.Of(caster) != null;

        public static LeiHengT Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 9 && unit.Abilities[9] is LeiHengT t)
                return t;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengT found) return found;
            return null;
        }

        public static LeiHengT FromData()
        {
            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            var v = kv != null ? Kv1.Block(kv, "AbilityValues") : null;
            int maxUses = Math.Clamp((int)Kv1.Float(v, "max_uses_before_reload", LeiHengTalents.WingedTigerMaxUses), 1, 10);
            return new LeiHengT
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0f),
                DashDistance = Math.Max(100f, Kv1.Float(v, "dash_distance", 520f)),
                DashSpeed = Math.Max(200f, Kv1.Float(v, "dash_speed", 2400f)),
                MaxUsesBeforeReload = maxUses,
                UsesRemaining = maxUses,
            };
        }

        public override float RangeHint => DashDistance;
        public override bool AimOnHudClick => true;
        public override float EffectiveCooldown(Unit caster) =>
            (UsesShinCooldownMode(caster) ? LeiHengTalents.WingedTigerShinCooldown : Cooldown) * (caster?.CooldownMultiplier ?? 1f);
        internal override bool IsHiddenSlot(Unit caster) => !LeiHengTalents.HasWingedTiger(caster);
        internal override bool CancelsDashOnOrder(Unit caster) => false;
        internal override bool CancelsDashOnCast(Unit caster) => true;

        public override (int current, int max) SlotCounter(Unit caster) =>
            UsesShinCooldownMode(caster) ? (0, 0) : (UsesRemaining, MaxUsesBeforeReload);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            LeiHengTalents.HasWingedTiger(caster)
            && (UsesShinCooldownMode(caster)
                || ((UsesRemaining > 0 || sim.Wtf) && (LeiHengD.Of(caster)?.Ammo ?? 0) > 0));

        public void OnReload() => UsesRemaining = MaxUsesBeforeReload;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!caster.IsAlive || caster.IsComboAnchored) return;
            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            float dist = Math.Max(0f, DashDistance);
            var dest = caster.Position + dir * dist;
            if (Vector2.Distance(caster.Position, dest) <= 1e-4f) return;

            bool shinMode = UsesShinCooldownMode(caster);
            var ammo = LeiHengAmmoKind.None;
            if (!shinMode)
            {
                var d = LeiHengD.Of(caster);
                ammo = d?.ConsumeOneRound(sim, caster) ?? LeiHengAmmoKind.None;
                if (ammo == LeiHengAmmoKind.None) return;

                if (!sim.Wtf && UsesRemaining > 0)
                    UsesRemaining--;
            }
            ActiveDashAmmo = ammo;
            Simulation.Face(caster, dir, instant: true);

            float speed = Math.Max(1f, DashSpeed * LeiHengD.ComputeDashSpeedMultiplier(caster, ammo));
            var dp = new DashParams
            {
                Duration = dist / speed,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                TerrainMode = DashTerrainMode.Slide,
            };
            caster.Knockback = null;
            sim.StartDash(caster, this, dest, speed, dp);
            if (caster.Dash == null)
                ActiveDashAmmo = LeiHengAmmoKind.None;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) =>
            ActiveDashAmmo = LeiHengAmmoKind.None;

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ActiveDashAmmo = LeiHengAmmoKind.None;
            if (caster?.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < caster.Abilities.Count
                && caster.Abilities[dash.AbilityIndex] == this)
                sim?.EndDash(caster, DashEnd.Interrupted);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ActiveDashAmmo = LeiHengAmmoKind.None;

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            UsesRemaining = MaxUsesBeforeReload;
        }

        internal override bool HasSnapshotState => UsesRemaining != MaxUsesBeforeReload || ActiveDashAmmo != LeiHengAmmoKind.None;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(UsesRemaining, 0, 16));
            w.Write((byte)ActiveDashAmmo);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte uses = r.ReadByte();
            byte rawAmmo = r.ReadByte();
            if (uses > 16 || rawAmmo > (byte)LeiHengAmmoKind.Savage)
                throw new InvalidDataException("Bad LeiHengT snapshot state.");
            UsesRemaining = uses;
            ActiveDashAmmo = (LeiHengAmmoKind)rawAmmo;
        }

        internal override void ResetSnapshotState()
        {
            UsesRemaining = MaxUsesBeforeReload;
            ActiveDashAmmo = LeiHengAmmoKind.None;
        }
    }
}
