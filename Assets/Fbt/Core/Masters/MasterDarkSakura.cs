using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Dark Sakura F: Shadow Giant (player_support_dark_sakura_master_ability) — manifests behind her hero
    /// for a 0.45 s cast, then summons a towering Shadow Giant at the aimed ground point. After a slow,
    /// clearly telegraphed 1.25 s overhead windup, the Giant smashes its fist into a 340 u area
    /// (LVL 3 magical damage scaling from the hero's highest attribute, heavy stun, and vertical knock-up in place).
    /// </summary>
    public sealed class DarkSakuraShadowGiant : MasterCastAbility
    {
        public const string Name = "player_support_dark_sakura_master_ability";
        public const float ManifestBackOffset = 180f;

        public const int CueCastStart = 1;
        public const int CueGiantSummon = 2;
        public const int CueGiantSlam = 3;

        public int CombatLevel { get; set; } = 3;
        public float LingerDuration { get; set; } = 0.4f;
        public float CastRange { get; set; } = 850f;
        public float AoeRadius { get; set; } = 340f;
        public float SlamDelay { get; set; } = 1.25f;
        public float LingerAfterSlam { get; set; } = 0.85f;
        public float StatMultiplier { get; set; } = 5.0f;
        public float StunDuration { get; set; } = 1.75f;
        public float KnockupHeight { get; set; } = 260f;
        public float KnockupDuration { get; set; } = 0.85f;

        public Vector2 AimCenter { get; private set; }
        public bool GiantActive { get; private set; }
        public Vector2 GiantCenter { get; private set; }
        public Vector2 GiantFacing { get; private set; } = Vector2.UnitX;
        public float GiantElapsed { get; private set; }
        public bool SlamDone { get; private set; }

        public float TotalGiantDuration => SlamDelay + LingerAfterSlam;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override float AreaHint => AoeRadius;

        public static float PrimaryStatOf(Unit hero) =>
            hero == null ? 0f : MathF.Max(hero.Strength, MathF.Max(hero.Agility, hero.Intelligence));

        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var anchorUnit = hero ?? caster;
            if (anchorUnit == null) return point;
            var clamped = MasterCore.ClampTeleportLocation(anchorUnit, point, CastRange);
            if (sim != null)
            {
                sim.GetArenaBounds(anchorUnit.Position, out var min, out var max);
                clamped = new Vector2(Math.Clamp(clamped.X, min.X, max.X), Math.Clamp(clamped.Y, min.Y, max.Y));
            }
            return clamped;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (GiantActive && !SlamDone && SlamDelay > 0f)
            {
                remainingSeconds = MathF.Max(0f, SlamDelay - GiantElapsed);
                return Math.Clamp(remainingSeconds / SlamDelay, 0f, 1f);
            }
            remainingSeconds = 0f;
            return 0f;
        }

        public static DarkSakuraShadowGiant FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            return new DarkSakuraShadowGiant
            {
                CombatLevel = kv != null ? (int)Kv1.Float(kv, "CombatLevel", 3f) : 3,
                BaseManaCost = kv != null ? (int)Kv1.Float(kv, "AbilityManaCost", 0f) : 0,
                CastTime = Val("custom_cast_time", 0.45f),
                LingerDuration = Val("linger_duration", 0.4f),
                Cooldown = Val("custom_cooldown", 45f),
                CastRange = Val("cast_range", 850f),
                AoeRadius = Val("aoe_radius", 340f),
                SlamDelay = Val("slam_delay", 1.25f),
                LingerAfterSlam = Val("linger_after_slam", 0.85f),
                StatMultiplier = Val("stat_multiplier", 5.0f),
                StunDuration = Val("stun_duration", 1.75f),
                KnockupHeight = Val("knockup_height", 260f),
                KnockupDuration = Val("knockup_duration", 0.85f),
            };
        }

        public static DarkSakuraShadowGiant Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is DarkSakuraShadowGiant g) return g;
            return null;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) => !GiantActive;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            AimCenter = ClampAreaCenter(sim, caster, caster.CastTarget.Point);
            var aimDir = MasterCore.SafeDirection(hero.Position, AimCenter, MasterCore.SafeForward(hero));
            var spawnPos = sim.ClampBlink(hero.Position, hero.Position - aimDir * ManifestBackOffset);
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, aimDir, instant: true);
            caster.MasterCastFacingLocked = true;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: AimCenter, secondaryId: CueCastStart);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            if (owner != null) owner.MasterCastFacingLocked = false;
            ClearGiant();
        }

        internal override void OnRoundStarted(Simulation sim, Unit owner) => ClearGiant();

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive)
                sim.CancelCast(master, startCooldown: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            StartMasterCooldown(sim, caster, CastTime);

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            GiantActive = true;
            GiantCenter = AimCenter;
            GiantFacing = MasterCore.SafeDirection(caster.Position, AimCenter, MasterCore.SafeForward(hero));
            GiantElapsed = 0f;
            SlamDone = false;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: GiantCenter, secondaryId: CueGiantSummon);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (!GiantActive) return;
            var hero = sim.GetMasterTargetHero(owner);
            if (!SlamDone && (hero == null || !hero.IsAlive))
            {
                ClearGiant();
                return;
            }

            float dt = Simulation.TickDt * (hero != null && hero.IsAlive ? hero.TimeScale : owner.TimeScale);
            GiantElapsed += dt;

            if (!SlamDone && GiantElapsed >= SlamDelay - Simulation.Epsilon)
            {
                SlamDone = true;
                ExecuteSlam(sim, owner, hero);
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this), position: GiantCenter, secondaryId: CueGiantSlam);
            }

            if (GiantElapsed >= TotalGiantDuration - Simulation.Epsilon)
                ClearGiant();
        }

        void ExecuteSlam(Simulation sim, Unit master, Unit hero)
        {
            if (hero == null || !hero.IsAlive) return;

            float r2 = AoeRadius * AoeRadius;
            float rawDamage = PrimaryStatOf(hero) * StatMultiplier;

            using (sim.Acting(master, this))
            {
                var units = sim.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var enemy = units[i];
                    if (!sim.CanHitEnemy(hero, enemy, isDirect: false)) continue;
                    var seenPos = sim.SeenPosition(hero, enemy);
                    if (Vector2.DistanceSquared(seenPos, GiantCenter) > r2) continue;

                    var travel = MasterCore.SafeDirection(GiantCenter, seenPos, GiantFacing);
                    var def = sim.ResolveDefense(
                        enemy, CombatLevel, travel, GiantCenter,
                        canParry: false, out _,
                        targetPosition: seenPos,
                        blockedDamage: rawDamage,
                        attackerAbility: this,
                        attacker: hero);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    using (sim.BeginDamageSourceScope(DamageSourceKind.Master))
                        sim.ApplyMagicalDamage(hero, enemy, rawDamage, isDirect: false);

                    if (!enemy.IsAlive || !enemy.IsTargetable || enemy.IsProtected) continue;

                    sim.ApplyModifier<StunModifier>(enemy, hero, StunDuration);
                    if (!ReactionCharmModifier.IsStunGuarded(enemy)
                        && !Simulation.IgnoresActiveStun(enemy)
                        && !enemy.IsComboProtected
                        && !enemy.IsAnchored
                        && !sim.IsKnockbackBlocked(enemy))
                    {
                        sim.ApplyKnockback(enemy, hero, travel, distance: 0f, duration: KnockupDuration, height: KnockupHeight, isDirect: false);
                    }
                }
            }
        }

        void ClearGiant()
        {
            GiantActive = false;
            GiantElapsed = 0f;
            SlamDone = false;
        }

        internal override bool HasSnapshotState =>
            GiantActive || SlamDone || GiantElapsed != 0f || AimCenter != Vector2.Zero || GiantCenter != Vector2.Zero;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(AimCenter.X);
            w.Write(AimCenter.Y);
            w.Write(GiantActive);
            w.Write(GiantCenter.X);
            w.Write(GiantCenter.Y);
            w.Write(GiantFacing.X);
            w.Write(GiantFacing.Y);
            w.Write(GiantElapsed);
            w.Write(SlamDone);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float ax = r.ReadSingle(), ay = r.ReadSingle();
            bool active = r.ReadBoolean();
            float gx = r.ReadSingle(), gy = r.ReadSingle();
            float fx = r.ReadSingle(), fy = r.ReadSingle();
            float elapsed = r.ReadSingle();
            bool done = r.ReadBoolean();
            if (!float.IsFinite(ax) || !float.IsFinite(ay)
                || !float.IsFinite(gx) || !float.IsFinite(gy)
                || !float.IsFinite(fx) || !float.IsFinite(fy)
                || !(elapsed >= 0f && elapsed <= 30f) || float.IsNaN(elapsed))
                throw new InvalidDataException("Bad Dark Sakura Shadow Giant state.");

            AimCenter = new Vector2(ax, ay);
            GiantActive = active;
            GiantCenter = new Vector2(gx, gy);
            var f = new Vector2(fx, fy);
            GiantFacing = f.LengthSquared() > 1e-6f ? Vector2.Normalize(f) : Vector2.UnitX;
            GiantElapsed = elapsed;
            SlamDone = done;
        }

        internal override void ResetSnapshotState()
        {
            AimCenter = Vector2.Zero;
            GiantCenter = Vector2.Zero;
            GiantFacing = Vector2.UnitX;
            ClearGiant();
        }
    }

    /// <summary>
    /// Applied to a corrupted enemy hero summoned by Dark Sakura R (<see cref="DarkSakuraCorruption"/>):
    /// rapidly drains its HP until collapse, blocks its combo (G) ability, hard-caps every combat/defense
    /// LVL &gt;= 1 down to LVL 1 (leaving non-clashable LVL 0 untouched), and drives Heaven's Feel visual corruption.
    /// </summary>
    public sealed class CorruptedHeroModifier : Modifier
    {
        public float DecayPctPerSec { get; set; } = 10f;
        public float Elapsed { get; internal set; }
        public int SourceMasterId { get; set; } = -1;
        public int ControllerHeroId { get; set; } = -1;

        public override int HardCombatLevelCap => 1;
        public override bool BlocksComboAbilities => true;
        public override bool IsCorruptedHero => true;
        public override int CompanionControllerHeroId => ControllerHeroId;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public float RemainingDecaySeconds(Unit unit) =>
            unit != null && unit.IsAlive && unit.MaxHealth > 0f && DecayPctPerSec > 0.01f
                ? (unit.Health / unit.MaxHealth) / (DecayPctPerSec * 0.01f)
                : 0f;

        public static CorruptedHeroModifier Of(Unit u)
        {
            if (u == null) return null;
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i] is CorruptedHeroModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            Elapsed += dt;
            if (sim.IsAuthority)
            {
                float drain = unit.MaxHealth * (DecayPctPerSec * 0.01f) * dt;
                if (drain > 0f)
                {
                    unit.Health = MathF.Max(0f, unit.Health - drain);
                    sim.SyncSharedCompanionHealth(unit);
                    if (unit.Health <= Simulation.Epsilon)
                    {
                        sim.ForceKill(unit, preventRevive: true);
                        return true;
                    }
                }
            }
            Remaining = MathF.Max(0.05f, RemainingDecaySeconds(unit));
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            base.Write(w);
            w.Write(DecayPctPerSec);
            w.Write(Elapsed);
            w.Write((short)SourceMasterId);
            w.Write((short)ControllerHeroId);
        }

        internal override void Read(BinaryReader r)
        {
            base.Read(r);
            float decay = r.ReadSingle();
            float elapsed = r.ReadSingle();
            int masterId = r.ReadInt16();
            int controllerId = r.ReadInt16();
            if (!(decay >= 0f && decay <= 100f) || float.IsNaN(decay)
                || !(elapsed >= 0f && elapsed <= 600f) || float.IsNaN(elapsed)
                || masterId < -1 || masterId > 4096
                || controllerId < -1 || controllerId > 4096)
                throw new InvalidDataException("Bad corrupted hero modifier state.");
            DecayPctPerSec = decay;
            Elapsed = elapsed;
            SourceMasterId = masterId;
            ControllerHeroId = controllerId;
        }
    }

    /// <summary>
    /// Dark Sakura R: Grail Corruption (player_support_dark_sakura_corruption) — whenever Dark Sakura's player
    /// kills an enemy hero, the Shadow captures that Servant's soul. Casting R manifests Dark Sakura and tears
    /// open a Heaven's Feel Grail Mud portal at the aimed point, summoning a controllable blackened version of
    /// that enemy hero. The corrupted Servant can use all of its abilities except G, all of its LVL &gt;= 1
    /// skills/defenses are capped to LVL 1 (LVL 0 non-clashable remains LVL 0), and its HP drains rapidly.
    /// </summary>
    public sealed class DarkSakuraCorruption : MasterCastAbility, IKillListener, IControllableCompanionAbility
    {
        public const string Name = "player_support_dark_sakura_corruption";
        public const float ManifestBackOffset = 160f;

        public const int CueSoulCaptured = 1;
        public const int CueCastStart = 2;
        public const int CueCorruptSummon = 3;
        public const int CueCorruptDied = 4;
        public const int CueGrailDevoured = 5;

        public float LingerDuration { get; set; } = 0.45f;
        public float CastRange { get; set; } = 750f;
        public float AllyRaiseCooldown { get; set; } = 150f;
        public float AllyCorpseSnapRadius { get; set; } = 180f;
        public float HpDecayPctPerSec { get; set; } = 10f;
        public float UpgradedHpDecayPctPerSec { get; set; } = 7.5f;
        public float DecayReductionPctPerShard { get; set; } = 1.5f;
        public float MinHpDecayPctPerSec { get; set; } = 3.0f;
        public float StatBonusPctPerShard { get; set; } = 15f;
        public float MaxStatBonusPct { get; set; } = 75f;

        public string CapturedLoadout { get; private set; }
        public bool HasSoulCharge { get; private set; }
        public float CapturedMaxHealth { get; private set; }
        public float CapturedMoveSpeed { get; private set; }
        public float CapturedStrength { get; private set; }
        public float CapturedAgility { get; private set; }
        public float CapturedIntelligence { get; private set; }
        public Vector2 AimCenter { get; private set; }
        public int SummonedUnitId { get; private set; } = -1;
        public int PendingAllyUnitId { get; private set; } = -1;
        public bool LastCastWasAllyRaise { get; private set; }

        public bool HasEnemySoulReady =>
            HasSoulCharge && !string.IsNullOrEmpty(CapturedLoadout) && Loadouts.HeroKey(CapturedLoadout) != null;

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
        public override float RangeHint => CastRange;
        public override float AreaHint => 140f;

        public override float EffectiveCooldown(Unit master) =>
            LastCastWasAllyRaise && ((master != null && master.Casting == this) || CooldownRemaining > Simulation.Epsilon)
                ? AllyRaiseCooldown
                : base.EffectiveCooldown(master);

        public static int DevouredShardsOf(Unit master) =>
            master != null ? Math.Max(0, MasterCoreAbility.Of(master)?.DevouredGrailShards ?? 0) : 0;

        // Shard scaling removed per design: Dark Sakura simply devours Grail shards for +1 max Seal & +1 Seal.
        public float EffectiveDecayPctPerSec(Unit master) =>
            master == null || master.MasterUpgraded ? UpgradedHpDecayPctPerSec : HpDecayPctPerSec;

        public float EffectiveStatBonusPct(Unit master) => 0f;

        public float EffectiveStatMultiplier(Unit master) => 1f;

        public override string SlotBadgeText(Unit caster) =>
            HasSoulCharge && !string.IsNullOrEmpty(CapturedLoadout) ? "ДУША" : null;

        public bool IsRaisableDeadAlly(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return false;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return false;
            if (target.Kind != UnitKind.Hero || target.IsAlive || !target.IsAlly(caster) || target.Id == hero.Id)
                return false;
            if (target.IsHiddenFromMap || sim.IsBenchedInDuel(target) || Loadouts.HeroKey(target.Loadout) == null)
                return false;
            if (!LenSnowstorm.AreInSameArena(sim, hero, target))
                return false;
            return sim.GetControlledCompanion(target) == null;
        }

        public bool HasAnyRaisableDeadAlly(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (IsRaisableDeadAlly(sim, caster, units[i])) return true;
            return false;
        }

        public Unit FindRaisableDeadAllyNear(Simulation sim, Unit caster, Vector2 point, out bool foundOutOfRange)
        {
            foundOutOfRange = false;
            if (sim == null || caster == null) return null;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return null;

            float snapR2 = AllyCorpseSnapRadius * AllyCorpseSnapRadius;
            float range2 = CastRange * CastRange;
            Unit bestInRange = null;
            float bestInRangeD2 = float.PositiveInfinity;
            Unit bestAny = null;
            float bestAnyD2 = float.PositiveInfinity;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRaisableDeadAlly(sim, caster, u)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, point);
                if (d2 > snapR2) continue;
                if (d2 < bestAnyD2) { bestAnyD2 = d2; bestAny = u; }
                if (Vector2.DistanceSquared(hero.Position, u.Position) <= range2 && d2 < bestInRangeD2)
                {
                    bestInRangeD2 = d2;
                    bestInRange = u;
                }
            }

            if (bestInRange != null) return bestInRange;
            if (bestAny != null) foundOutOfRange = true;
            return null;
        }

        public override bool IsOpen(Simulation sim, Unit caster) =>
            HasEnemySoulReady || HasAnyRaisableDeadAlly(sim, caster);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var active = GetActiveSummon(sim);
            if (active != null && active.MaxHealth > 0f && CorruptedHeroModifier.Of(active) is CorruptedHeroModifier mod)
            {
                remainingSeconds = mod.RemainingDecaySeconds(active);
                return Math.Clamp(active.Health / active.MaxHealth, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
        {
            var hero = sim?.GetMasterTargetHero(caster);
            var anchorUnit = hero ?? caster;
            if (anchorUnit == null) return point;
            var clamped = MasterCore.ClampTeleportLocation(anchorUnit, point, CastRange);
            if (sim != null)
            {
                sim.GetArenaBounds(anchorUnit.Position, out var min, out var max);
                clamped = new Vector2(Math.Clamp(clamped.X, min.X, max.X), Math.Clamp(clamped.Y, min.Y, max.Y));
            }
            return clamped;
        }

        public static DarkSakuraCorruption FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            return new DarkSakuraCorruption
            {
                BaseManaCost = kv != null ? (int)Kv1.Float(kv, "AbilityManaCost", 0f) : 0,
                CastTime = Val("custom_cast_time", 1.2f),
                LingerDuration = Val("linger_duration", 0.45f),
                Cooldown = Val("custom_cooldown", 15f),
                AllyRaiseCooldown = Val("ally_raise_cooldown", 150f),
                AllyCorpseSnapRadius = Val("ally_corpse_snap_radius", 180f),
                CastRange = Val("cast_range", 750f),
                HpDecayPctPerSec = Val("hp_decay_pct_per_sec", 10f),
                UpgradedHpDecayPctPerSec = Val("hp_decay_pct_per_sec_upgraded", 7.5f),
                DecayReductionPctPerShard = Val("decay_reduction_pct_per_shard", 1.5f),
                MinHpDecayPctPerSec = Val("min_hp_decay_pct_per_sec", 3.0f),
                StatBonusPctPerShard = Val("stat_bonus_pct_per_shard", 15f),
                MaxStatBonusPct = Val("max_stat_bonus_pct", 75f),
            };
        }

        public static DarkSakuraCorruption Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is DarkSakuraCorruption c) return c;
            return null;
        }

        public Unit GetActiveSummon(Simulation sim)
        {
            if (sim == null || SummonedUnitId < 0) return null;
            var u = sim.GetUnit(SummonedUnitId);
            return u != null && u.IsAlive && u.IsCorruptedHero ? u : null;
        }

        Unit IControllableCompanionAbility.GetControlledCompanion(Simulation sim, Unit owner)
        {
            var u = GetActiveSummon(sim);
            if (u == null) return null;
            int ownerHeroId = sim.GetHero(owner)?.Id ?? -1;
            return u.CompanionControllerHeroId < 0 || u.CompanionControllerHeroId == ownerHeroId ? u : null;
        }

        void IKillListener.OnOwnerKilledUnit(Simulation sim, Unit owner, Unit victim, int abilityIndex)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (victim.Kind != UnitKind.Hero || !sim.AreHostile(owner, victim)) return;
            if (string.IsNullOrEmpty(victim.Loadout) || Loadouts.HeroKey(victim.Loadout) == null) return;

            var master = sim.GetMaster(owner);
            if (master == null || MasterCore.IsPermanentlyDead(master) || master.abilities.IndexOf(this) < 0) return;

            CapturedLoadout = victim.Loadout;
            HasSoulCharge = true;
            CapturedMaxHealth = victim.BaseMaxHealth;
            CapturedMoveSpeed = victim.MoveSpeed;
            CapturedStrength = victim.BaseStrength;
            CapturedAgility = victim.BaseAgility;
            CapturedIntelligence = victim.BaseIntelligence;

            sim.EmitEvent(master.Id, SimEventKind.AbilityCue, master.abilities.IndexOf(this), position: victim.Position, secondaryId: CueSoulCaptured);
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            !sim.Rounds.Duel.IsTriadArena && (HasEnemySoulReady || HasAnyRaisableDeadAlly(sim, caster));

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            FindRaisableDeadAllyNear(sim, caster, target.Point, out _) != null || HasEnemySoulReady;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var hero = sim.GetMasterTargetHero(caster);
            var deadAlly = FindRaisableDeadAllyNear(sim, caster, caster.CastTarget.Point, out _);
            PendingAllyUnitId = deadAlly != null ? deadAlly.Id : -1;
            LastCastWasAllyRaise = deadAlly != null;
            base.OnCastStart(sim, caster);
            if (hero == null || !hero.IsAlive) return;

            AimCenter = deadAlly != null ? deadAlly.Position : ClampAreaCenter(sim, caster, caster.CastTarget.Point);
            var aimDir = MasterCore.SafeDirection(hero.Position, AimCenter, MasterCore.SafeForward(hero));
            var spawnPos = sim.ClampBlink(hero.Position, hero.Position - aimDir * ManifestBackOffset);
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            Simulation.Face(caster, aimDir, instant: true);
            caster.MasterCastFacingLocked = true;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: AimCenter, secondaryId: CueCastStart);
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            base.ApplyInterruptCooldown(sim, caster, startCooldown, beforeCastStart);
            if (!startCooldown)
            {
                LastCastWasAllyRaise = false;
                PendingAllyUnitId = -1;
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            PendingAllyUnitId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            PendingAllyUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            DismissActiveSummon(sim);
        }

        internal override void OnRoundReturn(Simulation sim, Unit owner)
        {
            PendingAllyUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            SummonedUnitId = -1;
        }

        internal override void OnRoundReset(Simulation sim, Unit owner)
        {
            PendingAllyUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            SummonedUnitId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive)
                sim.CancelCast(master, startCooldown: true);
        }

        internal override void StepAlways(Simulation sim, Unit owner)
        {
            if (SummonedUnitId < 0) return;
            var u = sim.GetUnit(SummonedUnitId);
            if (u == null || !u.IsAlive || !u.IsCorruptedHero)
            {
                var pos = u != null ? u.Position : AimCenter;
                SummonedUnitId = -1;
                if (owner != null)
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this), position: pos, secondaryId: CueCorruptDied);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            int allyId = PendingAllyUnitId;
            PendingAllyUnitId = -1;
            StartMasterCooldown(sim, caster, CastTime);

            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            if (allyId >= 0)
            {
                var ally = sim.GetUnit(allyId);
                if (!IsRaisableDeadAlly(sim, caster, ally))
                {
                    MasterCore.ReturnWhenFree(caster);
                    return;
                }
                if (!sim.IsAuthority) return;

                DismissActiveSummon(sim);
                float allyStatScale = EffectiveStatMultiplier(caster);
                var allySummon = sim.SpawnOrReuseCorruptedHero(
                    caster,
                    ally.Loadout,
                    ally.BaseMaxHealth * allyStatScale,
                    ally.MoveSpeed,
                    ally.BaseStrength * allyStatScale,
                    ally.BaseAgility * allyStatScale,
                    ally.BaseIntelligence * allyStatScale,
                    controllerUnit: ally);
                if (allySummon == null) return;

                var allyPlace = sim.FindClearSpace(allySummon, sim.ClampBlink(hero.Position, ally.Position));
                var allyFaceDir = MasterCore.SafeDirection(caster.Position, allyPlace, MasterCore.SafeForward(ally));
                MasterCore.SnapUnit(sim, allySummon, allyPlace);
                Simulation.Face(allySummon, allyFaceDir, instant: true);

                float allyDecayPct = EffectiveDecayPctPerSec(caster);
                allySummon.modifiers.Add(new CorruptedHeroModifier
                {
                    Parent = allySummon,
                    Caster = caster,
                    Remaining = allyDecayPct > 0.01f ? 100f / allyDecayPct : 10f,
                    DecayPctPerSec = allyDecayPct,
                    SourceMasterId = caster.Id,
                    ControllerHeroId = ally.Id,
                });
                allySummon.RebuildModifierCaches();

                SummonedUnitId = allySummon.Id;
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: allyPlace, secondaryId: CueCorruptSummon);
                return;
            }

            if (!HasEnemySoulReady)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            string spawnLoadout = CapturedLoadout;
            if (!sim.Wtf) HasSoulCharge = false;

            if (!sim.IsAuthority) return;

            DismissActiveSummon(sim);

            float statScale = EffectiveStatMultiplier(caster);
            var summon = sim.SpawnOrReuseCorruptedHero(
                caster,
                spawnLoadout,
                CapturedMaxHealth * statScale,
                CapturedMoveSpeed,
                CapturedStrength * statScale,
                CapturedAgility * statScale,
                CapturedIntelligence * statScale,
                controllerUnit: caster);
            if (summon == null) return;

            var place = sim.FindClearSpace(summon, sim.ClampBlink(hero.Position, AimCenter));
            var faceDir = MasterCore.SafeDirection(caster.Position, place, MasterCore.SafeForward(hero));
            MasterCore.SnapUnit(sim, summon, place);
            Simulation.Face(summon, faceDir, instant: true);

            float decayPct = EffectiveDecayPctPerSec(caster);
            summon.modifiers.Add(new CorruptedHeroModifier
            {
                Parent = summon,
                Caster = caster,
                Remaining = decayPct > 0.01f ? 100f / decayPct : 10f,
                DecayPctPerSec = decayPct,
                SourceMasterId = caster.Id,
                ControllerHeroId = hero.Id,
            });
            summon.RebuildModifierCaches();

            SummonedUnitId = summon.Id;
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: place, secondaryId: CueCorruptSummon);
        }

        void DismissActiveSummon(Simulation sim)
        {
            if (SummonedUnitId < 0) return;
            var u = sim?.GetUnit(SummonedUnitId);
            SummonedUnitId = -1;
            if (sim != null && sim.IsAuthority && u != null && u.IsAlive)
                sim.ForceKill(u, preventRevive: true);
        }

        internal override bool HasSnapshotState =>
            HasSoulCharge || !string.IsNullOrEmpty(CapturedLoadout) || SummonedUnitId >= 0
            || PendingAllyUnitId >= 0 || LastCastWasAllyRaise
            || AimCenter != Vector2.Zero || CapturedMaxHealth != 0f || CapturedMoveSpeed != 0f
            || CapturedStrength != 0f || CapturedAgility != 0f || CapturedIntelligence != 0f;

        internal override void WriteState(BinaryWriter w)
        {
            byte wire = Loadouts.WireIdOf(CapturedLoadout);
            w.Write(wire);
            if (wire == Loadouts.WireIdCustomString)
                w.Write(CapturedLoadout ?? "");
            w.Write(HasSoulCharge);
            w.Write(CapturedMaxHealth);
            w.Write(CapturedMoveSpeed);
            w.Write(CapturedStrength);
            w.Write(CapturedAgility);
            w.Write(CapturedIntelligence);
            w.Write(AimCenter.X);
            w.Write(AimCenter.Y);
            w.Write((short)SummonedUnitId);
            w.Write((short)PendingAllyUnitId);
            w.Write(LastCastWasAllyRaise);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte wire = r.ReadByte();
            string loadout;
            if (wire == Loadouts.WireIdCustomString)
            {
                loadout = r.ReadString();
                if (loadout.Length == 0) loadout = null;
            }
            else
            {
                string resolved = Loadouts.FromWireId(wire);
                if (resolved == null) throw new InvalidDataException($"Bad Dark Sakura captured loadout wire id {wire}.");
                loadout = resolved.Length == 0 ? null : resolved;
            }
            bool hasCharge = r.ReadBoolean();
            float maxHp = r.ReadSingle();
            float ms = r.ReadSingle();
            float str = r.ReadSingle();
            float agi = r.ReadSingle();
            float intel = r.ReadSingle();
            float ax = r.ReadSingle(), ay = r.ReadSingle();
            int summonId = r.ReadInt16();
            int pendingAllyId = r.ReadInt16();
            bool lastWasAlly = r.ReadBoolean();

            if (!float.IsFinite(maxHp) || maxHp < 0f || maxHp > 100000f
                || !float.IsFinite(ms) || ms < 0f || ms > 5000f
                || !float.IsFinite(str) || str < 0f || str > 5000f
                || !float.IsFinite(agi) || agi < 0f || agi > 5000f
                || !float.IsFinite(intel) || intel < 0f || intel > 5000f
                || !float.IsFinite(ax) || !float.IsFinite(ay)
                || summonId < -1 || summonId >= sim.Units.Count
                || pendingAllyId < -1 || pendingAllyId >= sim.Units.Count)
                throw new InvalidDataException("Bad Dark Sakura Corruption state.");

            CapturedLoadout = loadout;
            HasSoulCharge = hasCharge;
            CapturedMaxHealth = maxHp;
            CapturedMoveSpeed = ms;
            CapturedStrength = str;
            CapturedAgility = agi;
            CapturedIntelligence = intel;
            AimCenter = new Vector2(ax, ay);
            SummonedUnitId = summonId;
            PendingAllyUnitId = pendingAllyId;
            LastCastWasAllyRaise = lastWasAlly;
        }

        internal override void ResetSnapshotState()
        {
            CapturedLoadout = null;
            HasSoulCharge = false;
            CapturedMaxHealth = 0f;
            CapturedMoveSpeed = 0f;
            CapturedStrength = 0f;
            CapturedAgility = 0f;
            CapturedIntelligence = 0f;
            AimCenter = Vector2.Zero;
            SummonedUnitId = -1;
            PendingAllyUnitId = -1;
            LastCastWasAllyRaise = false;
        }
    }

    /// <summary>
    /// Dark Sakura R: Corpse Devour (player_support_dark_sakura_devour) — manifests Dark Sakura / Black Shadow
    /// near her hero and lashes shadow tendrils out to drag a fallen hero's corpse (ally OR enemy) smoothly across
    /// the arena into her abyssal shadow vortex. Completing the devour consumes the corpse for the round, gradually
    /// heals Sakura's owner hero for 50% max HP over 5 s, restores all of Dark Sakura's Command Seal mana, and
    /// feeds +5,000 damage into the shared 5-stage Dark Sakura evolution meter.
    /// </summary>
    public sealed class DarkSakuraDevourCorpse : MasterCastAbility
    {
        public const string Name = "player_support_dark_sakura_devour";
        public const float ManifestBackOffset = 150f;

        public const int CueCastStart = 1;
        public const int CueDevourComplete = 2;
        public const int CueGrailDevoured = 3;

        public float LingerDuration { get; set; } = 0.45f;
        public float CastRange { get; set; } = 850f;
        public float CorpseSnapRadius { get; set; } = 220f;
        public float HealPercent { get; set; } = 50f;
        public float HealDuration { get; set; } = 5.0f;
        public float StageDamageBonus { get; set; } = AngraMainyuEventState.CorpseDevourDamageBonus;

        public int TargetCorpseUnitId { get; private set; } = -1;
        public Vector2 CorpseStartPos { get; private set; }
        public Vector2 PullOriginPos { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
        public override float RangeHint => CastRange;
        public override float AreaHint => CorpseSnapRadius;

        public static DarkSakuraDevourCorpse FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            var kv = HeroData.HasAbility(Name) ? HeroData.Ability(Name) : null;
            return new DarkSakuraDevourCorpse
            {
                BaseManaCost = kv != null ? (int)Kv1.Float(kv, "AbilityManaCost", 0f) : 0,
                CastTime = Val("custom_cast_time", 1.15f),
                LingerDuration = Val("linger_duration", 0.45f),
                Cooldown = Val("custom_cooldown", 25f),
                CastRange = Val("cast_range", 850f),
                CorpseSnapRadius = Val("corpse_snap_radius", 220f),
                HealPercent = Val("heal_pct", 50f),
                HealDuration = Val("heal_duration", 5.0f),
                StageDamageBonus = Val("stage_damage_bonus", AngraMainyuEventState.CorpseDevourDamageBonus),
            };
        }

        public static DarkSakuraDevourCorpse Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is DarkSakuraDevourCorpse d) return d;
            return null;
        }

        public static float PullProgressOf(Unit master, DarkSakuraDevourCorpse ab)
        {
            if (master == null || ab == null || master.Casting != ab || ab.TargetCorpseUnitId < 0) return 0f;
            float total = MathF.Max(0.05f, ab.CastTimeFor(master));
            return Math.Clamp(1f - master.CastRemaining / total, 0f, 1f);
        }

        public bool IsDevourableCorpse(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return false;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return false;
            if (target.Kind != UnitKind.Hero || target.IsAlive || target.CorpseDevoured) return false;
            if (target.IsHiddenFromMap || sim.IsBenchedInDuel(target) || Loadouts.HeroKey(target.Loadout) == null)
                return false;
            if (!LenSnowstorm.AreInSameArena(sim, hero, target))
                return false;
            // Prevent two Sakuras from pulling the exact same corpse simultaneously
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == caster.Id || u.Kind != UnitKind.Master) continue;
                if (u.Casting is DarkSakuraDevourCorpse other && other.TargetCorpseUnitId == target.Id)
                    return false;
            }
            return true;
        }

        public bool HasAnyDevourableCorpse(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (IsDevourableCorpse(sim, caster, units[i])) return true;
            return false;
        }

        public Unit FindDevourableCorpseNear(Simulation sim, Unit caster, Vector2 point, out bool foundOutOfRange)
        {
            foundOutOfRange = false;
            if (sim == null || caster == null) return null;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return null;

            float snapR2 = CorpseSnapRadius * CorpseSnapRadius;
            float range2 = CastRange * CastRange;
            Unit bestInRange = null;
            float bestInRangeD2 = float.PositiveInfinity;
            Unit bestAny = null;
            float bestAnyD2 = float.PositiveInfinity;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsDevourableCorpse(sim, caster, u)) continue;
                float d2 = Vector2.DistanceSquared(u.Position, point);
                if (d2 > snapR2) continue;
                if (d2 < bestAnyD2) { bestAnyD2 = d2; bestAny = u; }
                if (Vector2.DistanceSquared(hero.Position, u.Position) <= range2 && d2 < bestInRangeD2)
                {
                    bestInRangeD2 = d2;
                    bestInRange = u;
                }
            }

            if (bestInRange != null) return bestInRange;
            if (bestAny != null) foundOutOfRange = true;
            return null;
        }

        public override bool IsOpen(Simulation sim, Unit caster) => HasAnyDevourableCorpse(sim, caster);

        public override string SlotBadgeText(Unit caster) => null;

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            HasAnyDevourableCorpse(sim, caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            FindDevourableCorpseNear(sim, caster, target.Point, out _) != null;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var hero = sim.GetMasterTargetHero(caster);
            var corpse = FindDevourableCorpseNear(sim, caster, caster.CastTarget.Point, out _);
            base.OnCastStart(sim, caster);
            if (hero == null || !hero.IsAlive || corpse == null)
            {
                TargetCorpseUnitId = -1;
                return;
            }

            TargetCorpseUnitId = corpse.Id;
            CorpseStartPos = corpse.Position;
            var aimDir = MasterCore.SafeDirection(hero.Position, CorpseStartPos, MasterCore.SafeForward(hero));
            var spawnPos = sim.ClampBlink(hero.Position, hero.Position - aimDir * ManifestBackOffset);
            MasterCore.Manifest(sim, caster, CastTime + LingerDuration, spawnPos);
            PullOriginPos = caster.Position;
            Simulation.Face(caster, MasterCore.SafeDirection(caster.Position, CorpseStartPos, aimDir), instant: true);
            caster.MasterCastFacingLocked = true;

            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: CorpseStartPos, secondaryId: CueCastStart);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            TargetCorpseUnitId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            TargetCorpseUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
        }

        internal override void OnRoundReset(Simulation sim, Unit owner) => CancelActive(sim, owner);
        internal override void OnRoundReturn(Simulation sim, Unit owner) => CancelActive(sim, owner);

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            var corpse = TargetCorpseUnitId >= 0 ? sim.GetUnit(TargetCorpseUnitId) : null;
            if (hero == null || !hero.IsAlive || corpse == null || corpse.IsAlive || corpse.CorpseDevoured)
                sim.CancelCast(master, startCooldown: true);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            caster.MasterCastFacingLocked = false;
            int corpseId = TargetCorpseUnitId;
            TargetCorpseUnitId = -1;
            StartMasterCooldown(sim, caster, CastTime);

            var hero = sim.GetMasterTargetHero(caster);
            var corpse = corpseId >= 0 ? sim.GetUnit(corpseId) : null;
            if (hero == null || !hero.IsAlive || corpse == null || corpse.IsAlive || corpse.CorpseDevoured)
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            if (sim.IsAuthority)
            {
                corpse.CorpseDevoured = true;

                // Gradual 50% max HP heal over HealDuration seconds on Sakura's hero
                float healTotal = hero.MaxHealth * (HealPercent * 0.01f);
                float dur = MathF.Max(0.5f, HealDuration);
                var mod = DarkSakuraDevourHealModifier.Of(hero);
                if (mod == null)
                {
                    mod = new DarkSakuraDevourHealModifier { Parent = hero, Caster = caster };
                    hero.modifiers.Add(mod);
                }
                else
                {
                    mod.Caster = caster;
                }
                mod.HealPerSecond = healTotal / dur;
                mod.TotalDuration = dur;
                mod.Remaining = dur;
                hero.RebuildModifierCaches();

                // Feed +5,000 shared stage damage FIRST so if devour triggers a stage-up (+1 max mana),
                // restoring full Master mana immediately fills the new max mana!
                sim.AddSakuraStageDamage(StageDamageBonus, caster);

                // Restore all Master Command Seal mana
                caster.MasterMana = caster.MasterMaxMana;

                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this), position: caster.Position, secondaryId: CueDevourComplete);
            }
        }

        internal override bool HasSnapshotState =>
            TargetCorpseUnitId >= 0 || CorpseStartPos != Vector2.Zero || PullOriginPos != Vector2.Zero;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((short)TargetCorpseUnitId);
            w.Write(CorpseStartPos.X);
            w.Write(CorpseStartPos.Y);
            w.Write(PullOriginPos.X);
            w.Write(PullOriginPos.Y);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            int cid = r.ReadInt16();
            float cx = r.ReadSingle(), cy = r.ReadSingle();
            float px = r.ReadSingle(), py = r.ReadSingle();
            if (cid < -1 || cid >= sim.Units.Count
                || !float.IsFinite(cx) || !float.IsFinite(cy)
                || !float.IsFinite(px) || !float.IsFinite(py))
                throw new InvalidDataException("Bad Dark Sakura Devour Corpse state.");
            TargetCorpseUnitId = cid;
            CorpseStartPos = new Vector2(cx, cy);
            PullOriginPos = new Vector2(px, py);
        }

        internal override void ResetSnapshotState()
        {
            TargetCorpseUnitId = -1;
            CorpseStartPos = Vector2.Zero;
            PullOriginPos = Vector2.Zero;
        }
    }
}
