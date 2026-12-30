using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Passive ability on Pepsiman Race vending machines (Loadouts.PepsiVending / ColaVending).
    /// Intercepts every ability hit and basic attack without losing HP and dispenses a Pepsi or Cola can on a 15 s cooldown.
    /// </summary>
    public sealed class PepsimanVendingAbility : Ability
    {
        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (sim != null && sim.IsAuthority && amount > 0f)
                sim.HandlePepsimanVendingHit(owner, source);
            return true;
        }
    }

    /// <summary>
    /// Marks the neutral Pepsiman anomaly: completely invulnerable, unstoppable, ignores collisions/CC/walls,
    /// always visible through fog of war, and carries live chase/rage/drinking/friendly state for presentation.
    /// </summary>
    public sealed class PepsimanRunnerModifier : Modifier
    {
        public float LiveSpeed { get; internal set; }
        public bool IsEnraged { get; internal set; }
        public bool IsDrinking { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool Anchors => true;
        public override bool GrantsComboProtection => true;
        public override bool GrantsFreePathing => true;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool BlocksActions => true;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => true;
        public override float MoveSpeedAbsolute => LiveSpeed;
        public override float MoveSpeedCap => 2000f;

        public static PepsimanRunnerModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is PepsimanRunnerModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(LiveSpeed);
            byte flags = 0;
            if (IsEnraged) flags |= 1 << 0;
            if (IsDrinking) flags |= 1 << 1;
            w.Write(flags);
        }

        internal override void Read(BinaryReader r)
        {
            LiveSpeed = r.ReadSingle();
            byte flags = r.ReadByte();
            if ((flags & ~0x03) != 0 || !float.IsFinite(LiveSpeed) || LiveSpeed < 0f || LiveSpeed > 5000f)
                throw new InvalidDataException("Bad pepsiman runner modifier.");
            IsEnraged = (flags & (1 << 0)) != 0;
            IsDrinking = (flags & (1 << 1)) != 0;
        }
    }

    /// <summary>
    /// Marks one of the 8 neutral Pepsi/Cola vending machines during Round 12.
    /// Always visible in position through fog of war; cooldown is synced for live-vision UI display.
    /// </summary>
    public sealed class PepsimanVendingModifier : Modifier
    {
        public byte MachineIndex { get; internal set; }
        public bool IsPepsi { get; internal set; }
        public float CooldownRemaining { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool Anchors => true;
        public override bool BlocksActions => true;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => true;

        public static PepsimanVendingModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is PepsimanVendingModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(MachineIndex);
            w.Write(IsPepsi);
            w.Write(CooldownRemaining);
        }

        internal override void Read(BinaryReader r)
        {
            MachineIndex = r.ReadByte();
            IsPepsi = r.ReadBoolean();
            CooldownRemaining = r.ReadSingle();
            if (MachineIndex >= PepsimanRaceState.VendingCount || !float.IsFinite(CooldownRemaining)
                || CooldownRemaining < 0f || CooldownRemaining > PepsimanRaceState.VendingCooldown + 1f)
                throw new InvalidDataException("Bad pepsiman vending modifier.");
        }
    }

    /// <summary>
    /// Cola mark debuff applied to an enemy hero hit by <see cref="ItemId.ColaCan"/> during Round 12.
    /// Reveals the hero through fog of war and drives the Pepsiman anomaly into enraged pursuit
    /// with increased speed and higher tackle damage until expiry, death, or appeasing Pepsiman with Pepsi.
    /// </summary>
    public sealed class PepsimanColaMarkModifier : Modifier
    {
        public long MarkedTick { get; internal set; }

        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool RevealsParentThroughFogToTeam(int viewerTeam) => true;

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            kind = ModifierSourceKind.Item;
            index = (short)ItemId.ColaCan;
            return true;
        }

        public static PepsimanColaMarkModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is PepsimanColaMarkModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        internal override void Write(BinaryWriter w) => w.Write(MarkedTick);

        internal override void Read(BinaryReader r)
        {
            MarkedTick = r.ReadInt64();
            if (MarkedTick < 0) throw new InvalidDataException("Bad pepsiman cola mark modifier.");
        }
    }

    public struct PepsimanDamageEntry
    {
        public float Amount;
        public float Remaining;
    }

    /// <summary>
    /// Applied to every round hero for the duration of the Round 12 Pepsiman Containment Breach:
    /// tracks incoming hostile damage (excluding Pepsiman himself) over a 3 s sliding window so
    /// crossing 200 damage knocks a random Pepsi/Cola can out of the hero's inventory (with no passive move-speed bonus).
    /// </summary>
    public sealed class PepsimanEventHeroModifier : Modifier
    {
        public const int MaxDamageEntries = 64;
        const float BucketMergeWindow = 0.05f;

        public readonly List<PepsimanDamageEntry> DamageEntries = new List<PepsimanDamageEntry>(8);
        public float RecentDamage { get; internal set; }

        public override bool InfiniteDuration => true;
        public override bool SurvivesDeath => true;
        public override bool SurvivesRoundReset => false;

        public static PepsimanEventHeroModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is PepsimanEventHeroModifier m) return m;
            return null;
        }

        internal void ClearDamageWindow()
        {
            DamageEntries.Clear();
            RecentDamage = 0f;
        }

        internal bool RecordDamageAndCheckThreshold(float amount)
        {
            if (!(amount > 0f)) return false;
            float window = PepsimanRaceState.CanDropDamageWindow;
            if (DamageEntries.Count > 0)
            {
                int lastIdx = DamageEntries.Count - 1;
                var last = DamageEntries[lastIdx];
                if (window - last.Remaining <= BucketMergeWindow)
                {
                    last.Amount += amount;
                    DamageEntries[lastIdx] = last;
                }
                else
                {
                    AddEntry(amount, window);
                }
            }
            else
            {
                AddEntry(amount, window);
            }

            RecomputeRecentDamage();
            if (RecentDamage >= PepsimanRaceState.CanDropDamageThreshold - 1e-4f)
            {
                ClearDamageWindow();
                return true;
            }
            return false;
        }

        void AddEntry(float amount, float remaining)
        {
            if (DamageEntries.Count >= MaxDamageEntries)
            {
                // Merge the two oldest buckets so we never lose tracked damage or exceed the snapshot cap.
                var merged = DamageEntries[1];
                merged.Amount += DamageEntries[0].Amount;
                DamageEntries[1] = merged;
                DamageEntries.RemoveAt(0);
            }
            DamageEntries.Add(new PepsimanDamageEntry { Amount = amount, Remaining = remaining });
        }

        void RecomputeRecentDamage()
        {
            float sum = 0f;
            for (int i = 0; i < DamageEntries.Count; i++)
                sum += DamageEntries[i].Amount;
            RecentDamage = sum;
        }

        internal void StepDamageWindow(float dt)
        {
            if (DamageEntries.Count == 0 || !(dt > 0f)) return;
            for (int i = DamageEntries.Count - 1; i >= 0; i--)
            {
                var e = DamageEntries[i];
                e.Remaining -= dt;
                if (e.Remaining <= 1e-4f) DamageEntries.RemoveAt(i);
                else DamageEntries[i] = e;
            }
            RecomputeRecentDamage();
        }

        internal override void Write(BinaryWriter w)
        {
            byte cnt = (byte)Math.Min(DamageEntries.Count, MaxDamageEntries);
            w.Write(cnt);
            for (int i = 0; i < cnt; i++)
            {
                w.Write(DamageEntries[i].Amount);
                w.Write(DamageEntries[i].Remaining);
            }
        }

        internal override void Read(BinaryReader r)
        {
            int cnt = r.ReadByte();
            if (cnt > MaxDamageEntries) throw new InvalidDataException("Bad pepsiman event hero damage entry count.");
            DamageEntries.Clear();
            float sum = 0f;
            for (int i = 0; i < cnt; i++)
            {
                float amt = r.ReadSingle();
                float rem = r.ReadSingle();
                if (!float.IsFinite(amt) || amt <= 0f || amt > 100000f
                    || !float.IsFinite(rem) || rem < 0f || rem > PepsimanRaceState.CanDropDamageWindow + 1f)
                    throw new InvalidDataException("Bad pepsiman event hero damage entry.");
                DamageEntries.Add(new PepsimanDamageEntry { Amount = amt, Remaining = rem });
                sum += amt;
            }
            RecentDamage = sum;
        }
    }

    /// <summary>Slot 0 (Q) on <see cref="Loadouts.BigPepsiCanVehicle"/>: detonates the can immediately.</summary>
    public sealed class BigPepsiCanDetonateAbility : Ability
    {
        public BigPepsiCanDetonateAbility()
        {
            Cooldown = 0f;
            CastTime = 0f;
        }

        public override bool UsableInBuyPhase => true;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            BigPepsiCanVehicleModifier.Of(caster) is BigPepsiCanVehicleModifier vm && !vm.Detonated;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim != null && sim.IsAuthority)
                sim.DetonateBigPepsiCan(caster);
        }
    }

    /// <summary>Slot 1 (W) on <see cref="Loadouts.BigPepsiCanVehicle"/>: shrinks the can by half (agile turns &amp; accel, half damage, 2 s shared CD with E).</summary>
    public sealed class BigPepsiCanShrinkAbility : Ability
    {
        public BigPepsiCanShrinkAbility()
        {
            Cooldown = BigPepsiCanVehicleModifier.SizeToggleCooldown;
            CastTime = 0f;
        }

        public override bool UsableInBuyPhase => true;

        public override bool IsToggleOn(Unit caster) =>
            BigPepsiCanVehicleModifier.Of(caster)?.IsSmall == true;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            BigPepsiCanVehicleModifier.Of(caster) is BigPepsiCanVehicleModifier vm
            && !vm.Detonated
            && !vm.IsSmall
            && (sim?.Wtf == true || vm.SizeToggleCooldownRemaining <= 1e-4f);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            var vm = BigPepsiCanVehicleModifier.Of(caster);
            remaining = sim?.Wtf == true ? 0f : (vm != null ? vm.SizeToggleCooldownRemaining : CooldownRemaining);
            total = BigPepsiCanVehicleModifier.SizeToggleCooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            BigPepsiCanVehicleModifier.Of(caster)?.TrySetSmall(sim, caster, small: true);
    }

    /// <summary>Slot 2 (E) on <see cref="Loadouts.BigPepsiCanVehicle"/>: restores giant full-size form (standard handling &amp; full damage, 2 s shared CD with W).</summary>
    public sealed class BigPepsiCanGrowAbility : Ability
    {
        public BigPepsiCanGrowAbility()
        {
            Cooldown = BigPepsiCanVehicleModifier.SizeToggleCooldown;
            CastTime = 0f;
        }

        public override bool UsableInBuyPhase => true;

        public override bool IsToggleOn(Unit caster) =>
            BigPepsiCanVehicleModifier.Of(caster)?.IsSmall == false;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            BigPepsiCanVehicleModifier.Of(caster) is BigPepsiCanVehicleModifier vm
            && !vm.Detonated
            && vm.IsSmall
            && (sim?.Wtf == true || vm.SizeToggleCooldownRemaining <= 1e-4f);

        public override void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            var vm = BigPepsiCanVehicleModifier.Of(caster);
            remaining = sim?.Wtf == true ? 0f : (vm != null ? vm.SizeToggleCooldownRemaining : CooldownRemaining);
            total = BigPepsiCanVehicleModifier.SizeToggleCooldown;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            BigPepsiCanVehicleModifier.Of(caster)?.TrySetSmall(sim, caster, small: false);
    }

    /// <summary>
    /// Applied to the hero riding inside the Big Pepsi Can reward vehicle.
    /// Makes the hero untargetable and invulnerable while inside (cannot dismount without detonating),
    /// redirects Move/Stop orders to steer the vehicle, and dispatches vehicle Q/W/E skills.
    /// </summary>
    public sealed class BigPepsiCanDriverModifier : Modifier
    {
        public const float VehicleDuration = 20f;

        public int VehicleUnitId { get; internal set; } = -1;

        public override bool HidesFromMap => true;
        public override bool Anchors => true;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool DisablesTeleport => true;
        public override int DrivenVehicleUnitId => VehicleUnitId;

        public static BigPepsiCanDriverModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is BigPepsiCanDriverModifier m) return m;
            return null;
        }

        static bool IsVehicleSkillIndex(int abilityIndex) => abilityIndex >= 0 && abilityIndex <= 2;

        public override bool InterceptsDirectSlotCast(Unit parent, int slotIndex) => IsVehicleSkillIndex(slotIndex);

        internal override bool BlocksParentOrder(Unit parent, Order order)
        {
            if (order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Stop)
                return false;
            if (order.Kind == OrderKind.Cast && IsVehicleSkillIndex(order.AbilityIndex))
                return false;
            return order.Kind == OrderKind.Cast || order.Kind == OrderKind.UseItem;
        }

        internal override bool TryInterceptParentOrder(Simulation sim, Unit parent, Order order)
        {
            var vehicle = sim.GetUnit(VehicleUnitId);
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            if (vehicle == null || !vehicle.IsAlive || vm == null)
                return true;

            if (order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove)
            {
                if (order.IsStandFacing)
                {
                    vm.SteeringActive = false;
                }
                else if (Simulation.IsFinite(order.Point))
                {
                    vm.SteerTarget = order.Point;
                    vm.SteeringActive = true;
                }
                return true;
            }

            if (order.Kind == OrderKind.Stop)
            {
                vm.SteeringActive = false;
                return true;
            }

            if (order.Kind == OrderKind.Cast && IsVehicleSkillIndex(order.AbilityIndex))
            {
                switch (order.AbilityIndex)
                {
                    case 0:
                        if (sim.IsAuthority)
                            sim.DetonateBigPepsiCan(vehicle);
                        break;
                    case 1:
                        vm.TrySetSmall(sim, vehicle, small: true);
                        break;
                    case 2:
                        vm.TrySetSmall(sim, vehicle, small: false);
                        break;
                }
                return true;
            }

            return false;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            var vehicle = sim.GetUnit(VehicleUnitId);
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            if (vehicle == null || !vehicle.IsAlive || vm == null)
            {
                if (sim.IsAuthority && vehicle != null && vm != null)
                    sim.DetonateBigPepsiCan(vehicle);
                return true;
            }

            unit.Position = vehicle.Position;
            unit.Facing = vehicle.Facing;
            unit.FacingGoal = vehicle.Facing;
            unit.MoveTarget = null;
            unit.Dash = null;
            unit.Casting = null;

            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                if (sim.IsAuthority)
                    sim.DetonateBigPepsiCan(vehicle);
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w) => w.Write((short)VehicleUnitId);

        internal override void Read(BinaryReader r)
        {
            VehicleUnitId = r.ReadInt16();
            if (VehicleUnitId < -1) throw new InvalidDataException("Bad big pepsi can driver modifier.");
        }
    }

    public struct BigCanHitCooldown
    {
        public int UnitId;
        public float Remaining;
    }

    /// <summary>
    /// Authoritative Big Pepsi Can vehicle physics &amp; combat:
    /// - 1200 HP, 0 Armor, 0 MagicResist, stun/CC-immune.
    /// - Free pathing through highgrounds and buildings (clamped only to arena exterior).
    /// - Giant form (default, E): accelerates 220 → 750 u/s over 4.5 s; turns at 90° / 0.5 s with strong drift slowdown;
    ///   runs over enemies for Speed / 2 pure damage; explodes for 1000 pure damage in 500 u radius.
    /// - Shrunk form (W, 2 s shared CD with E): 0.5x scale, 1.65x faster turns, half drift slowdown, 1.75x faster accel,
    ///   and 0.5x damage (Speed / 4 run-over, 500 pure explosion).
    /// </summary>
    public sealed class BigPepsiCanVehicleModifier : Modifier
    {
        public const float VehicleMaxHealth = 1200f;
        public const float VehicleHullRadius = 95f;
        public const float SmallHullRadius = 48f;
        public const float MinSpeed = 220f;
        public const float MaxSpeed = 750f;
        public const float AccelDuration = 4.5f;
        public const float AccelRate = (MaxSpeed - MinSpeed) / AccelDuration; // ~117.8 u/s^2
        public const float IdleDecelRate = 480f;
        public const float TurnRateRadPerSec = MathF.PI; // 90 deg in 0.5 s
        public const float DriftTurnDecelRate = 950f;
        public const float RunOverRadius = 125f;
        public const float SmallRunOverRadius = 72f;
        public const float RunOverPerUnitCooldown = 3f;
        public const float RunOverKnockbackDist = 180f;
        public const float RunOverKnockbackDuration = 0.25f;
        public const float ExplodeRadius = 500f;
        public const float ExplodePureDamage = 1000f;
        public const float SizeToggleCooldown = 2f;
        public const float SmallScaleFactor = 0.5f;
        public const float SmallTurnRateMultiplier = 1.65f;
        public const float SmallDriftDecelMultiplier = 0.50f;
        public const float SmallAccelMultiplier = 1.75f;
        public const float SmallDamageMultiplier = 0.5f;
        public const int MaxCooldownEntries = 32;

        public int DriverUnitId { get; internal set; } = -1;
        public float CurrentSpeed { get; internal set; } = MinSpeed;
        public bool SteeringActive { get; internal set; }
        public Vector2 SteerTarget { get; internal set; }
        public float TurnSharpness { get; internal set; } // signed -1..+1 for View drift lean
        public float RolledDistance { get; internal set; }
        public bool Detonated { get; internal set; }
        public bool IsSmall { get; internal set; }
        public float SizeToggleCooldownRemaining { get; internal set; }

        public float ScaleFactor => IsSmall ? SmallScaleFactor : 1f;
        public float DamageMultiplier => IsSmall ? SmallDamageMultiplier : 1f;
        public float CurrentRunOverDamage => CurrentSpeed * 0.5f * DamageMultiplier;
        public float CurrentExplodeDamage => ExplodePureDamage * DamageMultiplier;
        public float CurrentTurnRateRadPerSec => TurnRateRadPerSec * (IsSmall ? SmallTurnRateMultiplier : 1f);
        public float CurrentAccelRate => AccelRate * (IsSmall ? SmallAccelMultiplier : 1f);
        public float CurrentDriftTurnDecelRate => DriftTurnDecelRate * (IsSmall ? SmallDriftDecelMultiplier : 1f);
        public float CurrentRunOverRadius => IsSmall ? SmallRunOverRadius : RunOverRadius;

        public readonly List<BigCanHitCooldown> HitCooldowns = new List<BigCanHitCooldown>(12);

        public override bool Anchors => true;
        public override bool GrantsFreePathing => true;
        public override bool IgnoresMoveSpeedSlows => true;
        public override float MoveSpeedAbsolute => CurrentSpeed;
        public override float MoveSpeedCap => MaxSpeed;

        public static BigPepsiCanVehicleModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is BigPepsiCanVehicleModifier m) return m;
            return null;
        }

        internal bool TrySetSmall(Simulation sim, Unit vehicle, bool small)
        {
            if (Detonated || vehicle == null || !vehicle.IsAlive || IsSmall == small)
                return false;
            bool wtf = sim != null && sim.Wtf;
            if (!wtf && SizeToggleCooldownRemaining > 1e-4f)
                return false;

            IsSmall = small;
            SizeToggleCooldownRemaining = wtf ? 0f : SizeToggleCooldown;
            vehicle.HullRadius = small ? SmallHullRadius : VehicleHullRadius;
            SyncSizeAbilityCooldowns(vehicle);

            if (sim != null && sim.IsAuthority)
            {
                sim.EmitEvent(vehicle.Id, SimEventKind.PepsimanCue, -1, default, vehicle.Position,
                    (int)(small ? PepsimanCueKind.BigCanShrink : PepsimanCueKind.BigCanGrow));
            }
            return true;
        }

        void SyncSizeAbilityCooldowns(Unit vehicle)
        {
            if (vehicle == null) return;
            var abs = vehicle.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is BigPepsiCanShrinkAbility || abs[i] is BigPepsiCanGrowAbility)
                    abs[i].CooldownRemaining = SizeToggleCooldownRemaining;
            }
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (Detonated || !unit.IsAlive) return true;

            if (SizeToggleCooldownRemaining > 0f)
            {
                SizeToggleCooldownRemaining = SizeToggleCooldownRemaining - dt <= 1e-4f ? 0f : SizeToggleCooldownRemaining - dt;
            }
            SyncSizeAbilityCooldowns(unit);

            // Tick per-unit run-over cooldowns.
            for (int i = HitCooldowns.Count - 1; i >= 0; i--)
            {
                var entry = HitCooldowns[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 1e-4f) HitCooldowns.RemoveAt(i);
                else HitCooldowns[i] = entry;
            }

            if (SteeringActive)
            {
                Vector2 toGoal = SteerTarget - unit.Position;
                float dist = toGoal.Length();
                if (dist <= 45f)
                {
                    SteeringActive = false;
                    TurnSharpness = 0f;
                }
                else
                {
                    Vector2 goalDir = toGoal / dist;
                    float curAngle = MathF.Atan2(unit.Facing.Y, unit.Facing.X);
                    float goalAngle = MathF.Atan2(goalDir.Y, goalDir.X);
                    float delta = goalAngle - curAngle;
                    while (delta > MathF.PI) delta -= 2f * MathF.PI;
                    while (delta < -MathF.PI) delta += 2f * MathF.PI;

                    float maxStep = CurrentTurnRateRadPerSec * dt;
                    float absDelta = MathF.Abs(delta);
                    float newAngle = absDelta <= maxStep ? goalAngle : curAngle + MathF.Sign(delta) * maxStep;
                    unit.Facing = new Vector2(MathF.Cos(newAngle), MathF.Sin(newAngle));
                    unit.FacingGoal = unit.Facing;

                    float sharpness = Math.Clamp(absDelta / (MathF.PI * 0.5f), 0f, 1f);
                    TurnSharpness = absDelta > 0.05f ? MathF.Sign(delta) * sharpness : 0f;

                    // Accelerate toward MaxSpeed on straight lines; brake heavily in drift turns (easier when small).
                    if (absDelta > 0.08f)
                    {
                        float brakeFactor = 0.35f + 0.65f * sharpness;
                        CurrentSpeed = MathF.Max(MinSpeed, CurrentSpeed - CurrentDriftTurnDecelRate * brakeFactor * dt);
                    }
                    else
                    {
                        CurrentSpeed = MathF.Min(MaxSpeed, CurrentSpeed + CurrentAccelRate * dt);
                    }

                    float stepDist = MathF.Min(dist, CurrentSpeed * dt);
                    Vector2 desired = unit.Position + unit.Facing * stepDist;
                    Vector2 moved = sim.ClampFreePathToArena(unit.Position, desired);
                    float actualDist = Vector2.Distance(unit.Position, moved);
                    unit.Position = moved;
                    RolledDistance += actualDist;

                    if (sim.IsAuthority && CurrentSpeed >= 150f)
                        CheckRunOverHits(sim, unit);
                }
            }
            else
            {
                TurnSharpness = 0f;
                CurrentSpeed = MathF.Max(MinSpeed, CurrentSpeed - IdleDecelRate * dt);
            }

            Remaining -= dt;
            if (Remaining <= 1e-4f)
            {
                if (sim.IsAuthority)
                    sim.DetonateBigPepsiCan(unit);
                return true;
            }
            return false;
        }

        void CheckRunOverHits(Simulation sim, Unit vehicle)
        {
            var driver = sim.GetUnit(DriverUnitId);
            Unit damageSource = driver ?? vehicle;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Item;
            float runOverRadius = CurrentRunOverRadius;
            float dmg = CurrentRunOverDamage;
            using (sim.BeginDamageScope(-(int)ItemId.BigPepsiCan - 2))
            {
                try
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var target = sim.Units[i];
                        if (target == vehicle || target == driver) continue;
                        if (!sim.CanHitEnemy(vehicle, target, isDirect: false)) continue;
                        if (target.Kind == UnitKind.Objective) continue;

                        float hitR = runOverRadius + target.HullRadius;
                        if (Vector2.DistanceSquared(vehicle.Position, target.Position) > hitR * hitR) continue;
                        if (IsOnRunOverCooldown(target.Id)) continue;

                        SetRunOverCooldown(target.Id, RunOverPerUnitCooldown);
                        sim.ApplyDamage(damageSource, target, dmg, isDirect: false);

                        if (target.IsAlive && Simulation.CanGrabEnemy(sim, damageSource, target, combatLevel: 0))
                        {
                            Vector2 push = target.Position - vehicle.Position;
                            if (push.LengthSquared() < 1e-4f) push = vehicle.Facing;
                            else push = Vector2.Normalize(push + vehicle.Facing * 0.5f);
                            sim.ApplyKnockback(target, damageSource, push, RunOverKnockbackDist, RunOverKnockbackDuration, isDirect: false);
                        }

                        sim.EmitEvent(vehicle.Id, SimEventKind.PepsimanCue, -1, default, target.Position, (int)PepsimanCueKind.BigCanRunOver);
                    }
                }
                finally
                {
                    sim.activeDamageSource = prevSource;
                }
            }
        }

        bool IsOnRunOverCooldown(int unitId)
        {
            for (int i = 0; i < HitCooldowns.Count; i++)
                if (HitCooldowns[i].UnitId == unitId && HitCooldowns[i].Remaining > 0f) return true;
            return false;
        }

        void SetRunOverCooldown(int unitId, float cd)
        {
            for (int i = 0; i < HitCooldowns.Count; i++)
            {
                if (HitCooldowns[i].UnitId == unitId)
                {
                    HitCooldowns[i] = new BigCanHitCooldown { UnitId = unitId, Remaining = cd };
                    return;
                }
            }
            if (HitCooldowns.Count < MaxCooldownEntries)
                HitCooldowns.Add(new BigCanHitCooldown { UnitId = unitId, Remaining = cd });
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write((short)DriverUnitId);
            w.Write(CurrentSpeed);
            w.Write(SteeringActive);
            w.Write(SteerTarget.X);
            w.Write(SteerTarget.Y);
            w.Write(TurnSharpness);
            w.Write(RolledDistance);
            w.Write(Detonated);
            w.Write(IsSmall);
            w.Write(SizeToggleCooldownRemaining);
            byte cnt = (byte)Math.Min(HitCooldowns.Count, MaxCooldownEntries);
            w.Write(cnt);
            for (int i = 0; i < cnt; i++)
            {
                w.Write((short)HitCooldowns[i].UnitId);
                w.Write(HitCooldowns[i].Remaining);
            }
        }

        internal override void Read(BinaryReader r)
        {
            DriverUnitId = r.ReadInt16();
            CurrentSpeed = r.ReadSingle();
            SteeringActive = r.ReadBoolean();
            SteerTarget = new Vector2(r.ReadSingle(), r.ReadSingle());
            TurnSharpness = r.ReadSingle();
            RolledDistance = r.ReadSingle();
            Detonated = r.ReadBoolean();
            IsSmall = r.ReadBoolean();
            SizeToggleCooldownRemaining = r.ReadSingle();
            if (DriverUnitId < -1 || !float.IsFinite(CurrentSpeed) || CurrentSpeed < 0f || CurrentSpeed > 3000f
                || !Simulation.IsFinite(SteerTarget) || !float.IsFinite(TurnSharpness) || !float.IsFinite(RolledDistance)
                || !float.IsFinite(SizeToggleCooldownRemaining) || SizeToggleCooldownRemaining < 0f || SizeToggleCooldownRemaining > SizeToggleCooldown + 1f)
                throw new InvalidDataException("Bad big pepsi can vehicle modifier.");
            int cnt = r.ReadByte();
            if (cnt > MaxCooldownEntries) throw new InvalidDataException("Bad big can hit cooldown count.");
            HitCooldowns.Clear();
            for (int i = 0; i < cnt; i++)
            {
                int uid = r.ReadInt16();
                float rem = r.ReadSingle();
                if (uid < 0 || !float.IsFinite(rem) || rem < 0f || rem > 60f)
                    throw new InvalidDataException("Bad big can hit cooldown entry.");
                HitCooldowns.Add(new BigCanHitCooldown { UnitId = uid, Remaining = rem });
            }
        }
    }
}
