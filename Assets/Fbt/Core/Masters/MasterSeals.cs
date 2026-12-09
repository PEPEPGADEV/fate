using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Q Seal: Delayed Return (player_support_teleport_delayed) — 3 s channelled recall, cancelled if hero is stunned.</summary>
    public sealed class SealDelayedTeleport : MasterAbilityBase
    {
        public const string Name = "player_support_teleport_delayed";
        public float Delay { get; set; }
        public float MaxDistance { get; set; }
        public HeraclesCharge UpgradedQ { get; internal set; }

        public float PendingRemaining { get; private set; }
        public Vector2 Destination { get; private set; }
        public Vector2 PreviewFacing { get; private set; } = Vector2.UnitX;
        public int PreviewEvent { get; private set; }
        public int ArrivalEvent { get; private set; }

        public override bool IsCommonSeal => true;
        public override bool BypassesMasterBusy => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override float RangeHint => MaxDistance;
        public override float RangeHintFor(Unit caster) => caster != null && caster.MasterEmpowered ? 0f : MaxDistance;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            caster != null && caster.Loadout == Loadouts.Ilyasviel && caster.MasterUpgraded && UpgradedQ != null ? (Ability)UpgradedQ : this;

        public static SealDelayedTeleport FromData()
        {
            var kv = HeroData.Ability(Name);
            return new SealDelayedTeleport
            {
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 1f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                Delay = HeroData.Value(Name, "delay"),
                MaxDistance = HeroData.Value(Name, "max_distance"),
            };
        }

        public static SealDelayedTeleport Of(Unit master) =>
            master != null && master.Abilities.Count > 0 ? master.Abilities[0] as SealDelayedTeleport : null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (PendingRemaining > 0f && Delay > 0f)
            {
                remainingSeconds = PendingRemaining;
                return Math.Clamp(PendingRemaining / Delay, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            StartMasterCooldown(sim, caster);
            var rawDest = caster.MasterEmpowered ? target.Point : MasterCore.ClampTeleportLocation(hero, target.Point, MaxDistance);
            Destination = sim.ClampBlink(hero.Position, rawDest);
            PreviewFacing = MasterCore.SafeForward(hero);
            PendingRemaining = Delay;
            PreviewEvent++;
        }

        internal override void CancelActive(Simulation sim, Unit caster) => PendingRemaining = 0f;

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (PendingRemaining <= 0f) return;
            var hero = sim.GetHero(master);
            if (hero == null || !hero.IsAlive || hero.IsStunned)
            {
                PendingRemaining = 0f;
                return;
            }
            PendingRemaining -= heroDt;
            if (PendingRemaining > 1e-4f) return;
            PendingRemaining = 0f;
            if (MasterCore.TryTeleportHero(sim, hero, Destination))
                ArrivalEvent++;
        }

        internal override bool HasSnapshotState => PendingRemaining != 0f || Destination != default
            || PreviewFacing != Vector2.UnitX || PreviewEvent != 0 || ArrivalEvent != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(PendingRemaining);
            w.Write(Destination.X);
            w.Write(Destination.Y);
            w.Write(PreviewFacing.X);
            w.Write(PreviewFacing.Y);
            w.Write(PreviewEvent);
            w.Write(ArrivalEvent);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            PendingRemaining = r.ReadSingle();
            Destination = new Vector2(r.ReadSingle(), r.ReadSingle());
            PreviewFacing = new Vector2(r.ReadSingle(), r.ReadSingle());
            PreviewEvent = r.ReadInt32();
            ArrivalEvent = r.ReadInt32();
            if (!(PendingRemaining >= 0f && PendingRemaining <= Delay + 0.1f)
                || !Simulation.IsFinite(Destination) || !Simulation.IsFinite(PreviewFacing)
                || PreviewEvent < 0 || ArrivalEvent < 0 || ArrivalEvent > PreviewEvent)
                throw new InvalidDataException("Bad delayed seal state.");
        }

        internal override void ResetSnapshotState()
        {
            PendingRemaining = 0f;
            Destination = default;
            PreviewFacing = Vector2.UnitX;
            PreviewEvent = ArrivalEvent = 0;
        }
    }

    /// <summary>W Seal: Short Return (player_support_teleport_short) — instant dispel, action cancel, and short blink.</summary>
    public sealed class SealShortTeleport : MasterAbilityBase
    {
        public const string Name = "player_support_teleport_short";
        public const int CueDepart = 1;
        public const int CueArrive = 2;
        public float MaxDistance { get; set; }
        public int TeleportEvent { get; private set; }

        public override bool IsCommonSeal => true;
        public override bool BypassesMasterBusy => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override float RangeHint => MaxDistance;
        public override float RangeHintFor(Unit caster) => MaxDistance * (caster != null && caster.MasterEmpowered ? 2f : 1f);

        public static SealShortTeleport FromData()
        {
            var kv = HeroData.Ability(Name);
            return new SealShortTeleport
            {
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 1f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                MaxDistance = HeroData.Value(Name, "max_distance"),
            };
        }

        public static SealShortTeleport Of(Unit master) =>
            master != null && master.Abilities.Count > 1 ? master.Abilities[1] as SealShortTeleport : null;

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            !hero.IsAnchored && !hero.IsComboProtected && !hero.IsTeleportLocked;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            StartMasterCooldown(sim, caster);
            bool empowered = caster.MasterEmpowered;
            sim.Dispel(hero, strong: empowered, buffs: false, debuffs: true);
            sim.InterruptHeroForSupportTeleport(hero);
            var fromPos = hero.Position;
            var dest = MasterCore.ClampTeleportLocation(hero, target.Point, MaxDistance * (empowered ? 2f : 1f));
            bool teleported = MasterCore.TryTeleportHero(sim, hero, dest);
            TeleportEvent++;
            if (teleported)
            {
                int abilityIndex = caster.abilities.IndexOf(this);
                if (abilityIndex >= 0)
                {
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex, position: fromPos, secondaryId: CueDepart);
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex, position: hero.Position, secondaryId: CueArrive);
                }
            }
        }

        internal override bool HasSnapshotState => TeleportEvent != 0;
        internal override void WriteState(BinaryWriter w) => w.Write(TeleportEvent);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            TeleportEvent = r.ReadInt32();
            if (TeleportEvent < 0) throw new InvalidDataException("Bad short seal event.");
        }
        internal override void ResetSnapshotState() => TeleportEvent = 0;
    }

    /// <summary>E Seal: Recovery Burst (player_support_recovery_burst) — dispel, missing-HP heal, +STR/AGI/INT, AoE stun+push.</summary>
    public sealed class SealRecoveryBurst : MasterAbilityBase
    {
        public const string Name = "player_support_recovery_burst";
        public const int CueBurst = -1;
        public float MissingHealthPct { get; set; }
        public float StatBonus { get; set; }
        public float StatDuration { get; set; }
        public float Radius { get; set; }
        public float KnockbackDistance { get; set; }
        public float KnockbackDuration { get; set; }
        public float StunDuration { get; set; }
        public int BurstEvent { get; private set; }

        public override bool IsCommonSeal => true;
        public override bool BypassesMasterBusy => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override float RangeHint => Radius;

        public static SealRecoveryBurst FromData()
        {
            var kv = HeroData.Ability(Name);
            return new SealRecoveryBurst
            {
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 2f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                MissingHealthPct = HeroData.Value(Name, "missing_health_pct"),
                StatBonus = HeroData.Value(Name, "stat_bonus"),
                StatDuration = HeroData.Value(Name, "stat_duration"),
                Radius = HeroData.Value(Name, "radius"),
                KnockbackDistance = HeroData.Value(Name, "knockback_distance"),
                KnockbackDuration = HeroData.Value(Name, "knockback_duration"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
            };
        }

        public static SealRecoveryBurst Of(Unit master) =>
            master != null && master.Abilities.Count > 2 ? master.Abilities[2] as SealRecoveryBurst : null;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            StartMasterCooldown(sim, caster);
            bool empowered = caster.MasterEmpowered;
            int power = empowered ? 2 : 1;

            sim.Dispel(hero, strong: empowered, buffs: false, debuffs: true);
            float missing = Math.Max(0f, hero.MaxHealth - hero.Health);
            if (missing > 0f) sim.Heal(hero, missing * (MissingHealthPct * power / 100f));

            var stats = sim.ApplyModifier<RecoveryStatsModifier>(hero, caster, StatDuration);
            if (stats != null)
            {
                stats.Bonus = StatBonus * power;
                stats.TotalDuration = StatDuration;
            }

            int abilityIndex = caster.abilities.IndexOf(this);
            if (abilityIndex >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex, position: hero.Position, secondaryId: CueBurst);

            float r2 = Radius * Radius;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var enemy = units[i];
                if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                var delta = sim.SeenPosition(caster, enemy) - hero.Position;
                if (delta.LengthSquared() > r2) continue;
                sim.ApplyModifier<StunModifier>(enemy, caster, StunDuration);
                sim.ApplyKnockback(enemy, caster, delta, KnockbackDistance, KnockbackDuration);
                if (abilityIndex >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abilityIndex, position: enemy.Position, secondaryId: enemy.Id);
            }
            BurstEvent++;
        }

        internal override bool HasSnapshotState => BurstEvent != 0;
        internal override void WriteState(BinaryWriter w) => w.Write(BurstEvent);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            BurstEvent = r.ReadInt32();
            if (BurstEvent < 0) throw new InvalidDataException("Bad recovery seal event.");
        }
        internal override void ResetSnapshotState() => BurstEvent = 0;
    }

    /// <summary>D Seal: Protection (player_support_invulnerability) — short invulnerability + hidden health bar on the hero.</summary>
    public sealed class SealProtection : MasterAbilityBase
    {
        public const string Name = "player_support_invulnerability";
        public float Duration { get; set; }
        public int ProtectEvent { get; private set; }

        public override bool IsCommonSeal => true;
        public override bool BypassesMasterBusy => true;

        public static SealProtection FromData()
        {
            var kv = HeroData.Ability(Name);
            return new SealProtection
            {
                BaseManaCost = (int)Kv1.Float(kv, "AbilityManaCost", 2f),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                Duration = HeroData.Value(Name, "duration"),
            };
        }

        public static SealProtection Of(Unit master) =>
            master != null && master.Abilities.Count > 3 ? master.Abilities[3] as SealProtection : null;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetHero(caster);
            if (hero == null || !hero.IsAlive) return;
            StartMasterCooldown(sim, caster);
            float dur = Duration * (caster.MasterEmpowered ? 2f : 1f);
            var mod = sim.ApplyModifier<ProtectionModifier>(hero, caster, dur);
            if (mod != null) mod.TotalDuration = dur;
            ProtectEvent++;
        }

        internal override bool HasSnapshotState => ProtectEvent != 0;
        internal override void WriteState(BinaryWriter w) => w.Write(ProtectEvent);
        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            ProtectEvent = r.ReadInt32();
            if (ProtectEvent < 0) throw new InvalidDataException("Bad protection seal event.");
        }
        internal override void ResetSnapshotState() => ProtectEvent = 0;
    }
}
