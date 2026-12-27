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

        internal override bool IsHiddenSlot(Simulation sim, Unit caster) =>
            sim != null && !sim.Rounds.AngraMainyu.IsShadowGiantUnlocked;

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            sim != null && sim.Rounds.AngraMainyu.IsShadowGiantUnlocked && !GiantActive;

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
        internal override void OnRoundReset(Simulation sim, Unit owner) => CancelActive(sim, owner);
        internal override void OnRoundReturn(Simulation sim, Unit owner) => CancelActive(sim, owner);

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
        public bool AllowDeadAllyControl { get; set; }

        public override int HardCombatLevelCap => 1;
        public override bool BlocksComboAbilities => true;
        public override bool IsCorruptedHero => true;
        public override int CompanionControllerHeroId => ControllerHeroId;
        internal override bool AllowsDeadAllyCompanionControl => AllowDeadAllyControl;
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
                    if (unit.Health - drain <= Simulation.Epsilon)
                    {
                        sim.ForceKill(unit, preventRevive: true);
                        return true;
                    }
                    unit.Health -= drain;
                    sim.SyncSharedCompanionHealth(unit);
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
            w.Write(AllowDeadAllyControl);
        }

        internal override void Read(BinaryReader r)
        {
            base.Read(r);
            float decay = r.ReadSingle();
            float elapsed = r.ReadSingle();
            int masterId = r.ReadInt16();
            int controllerId = r.ReadInt16();
            bool allowDeadAlly = r.ReadBoolean();
            if (!(decay >= 0f && decay <= 100f) || float.IsNaN(decay)
                || !(elapsed >= 0f && elapsed <= 600f) || float.IsNaN(elapsed)
                || masterId < -1 || masterId > 4096
                || controllerId < -1 || controllerId > 4096)
                throw new InvalidDataException("Bad corrupted hero modifier state.");
            DecayPctPerSec = decay;
            Elapsed = elapsed;
            SourceMasterId = masterId;
            ControllerHeroId = controllerId;
            AllowDeadAllyControl = allowDeadAlly;
        }
    }

    /// <summary>
    /// Dark Sakura R (Stage 3+): Grail Corruption (player_support_dark_sakura_corruption) — unlocked at Stage 3
    /// (replacing <see cref="DarkSakuraDevourCorpse"/>). Casting R directly on any fallen hero's corpse (enemy OR ally)
    /// manifests Dark Sakura and tears open a Heaven's Feel Grail Mud portal at that body: raising the Servant also
    /// counts as devouring their corpse (consuming the body, gradually healing Sakura's hero for 50% max HP over 5 s,
    /// restoring +1 Master Command Seal mana, and adding the corpse's max HP to the shared Sakura stage meter),
    /// while summoning a blackened corrupted version of that hero (enemy corpse under Sakura's control — and any dead
    /// ally on her team — with 60 s CD, 30 s at Stage 4+; ally corpse under that ally's control with 150 s CD, 75 s at Stage 4+).
    /// all LVL &gt;= 1 skills/defenses are capped to LVL 1 (LVL 0 untouched), and its HP drains rapidly.
    /// </summary>
    public sealed class DarkSakuraCorruption : MasterCastAbility, IControllableCompanionAbility
    {
        public const string Name = "player_support_dark_sakura_corruption";
        public const float ManifestBackOffset = 160f;

        public const int CueCastStart = 2;
        public const int CueCorruptSummon = 3;
        public const int CueCorruptDied = 4;
        public const int CueGrailDevoured = 5;

        public float LingerDuration { get; set; } = 0.45f;
        public float CastRange { get; set; } = 750f;
        public float Stage4Cooldown { get; set; } = 30f;
        public float AllyRaiseCooldown { get; set; } = 150f;
        public float Stage4AllyRaiseCooldown { get; set; } = 75f;
        public float CorpseSnapRadius { get; set; } = 220f;
        public float HpDecayPctPerSec { get; set; } = 10f;
        public float UpgradedHpDecayPctPerSec { get; set; } = 7.5f;
        public float DecayReductionPctPerShard { get; set; } = 1.5f;
        public float MinHpDecayPctPerSec { get; set; } = 3.0f;
        public float StatBonusPctPerShard { get; set; } = 15f;
        public float MaxStatBonusPct { get; set; } = 75f;

        public Vector2 AimCenter { get; private set; }
        public int SummonedUnitId { get; private set; } = -1;
        public int PendingCorpseUnitId { get; private set; } = -1;
        public bool LastCastWasAllyRaise { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        public override bool AimOnHudClick => true;
        public override bool CenterRangeOnOwnerHero => true;
        public override bool AllowsPointTarget(Unit caster) => true;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
        public override float RangeHint => CastRange;
        public override float AreaHint => CorpseSnapRadius;

        public float EffectiveEnemyCooldown(Simulation sim) =>
            sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionCooldownReduced ? Stage4Cooldown : Cooldown;

        public float EffectiveAllyCooldown(Simulation sim) =>
            sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionCooldownReduced ? Stage4AllyRaiseCooldown : AllyRaiseCooldown;

        public override float EffectiveCooldown(Unit master)
        {
            var sim = master?.ownerSim;
            bool allyRaise = LastCastWasAllyRaise
                && ((master != null && master.Casting == this) || CooldownRemaining > Simulation.Epsilon);
            float cd = allyRaise ? EffectiveAllyCooldown(sim) : EffectiveEnemyCooldown(sim);
            return master != null ? cd * master.CooldownMultiplier : cd;
        }

        public static int DevouredShardsOf(Unit master) =>
            master != null ? Math.Max(0, MasterCoreAbility.Of(master)?.DevouredGrailShards ?? 0) : 0;

        // Shard scaling removed per design: Dark Sakura simply devours Grail shards for +1 max Seal & +1 Seal.
        public float EffectiveDecayPctPerSec(Unit master) =>
            master == null || master.MasterUpgraded ? UpgradedHpDecayPctPerSec : HpDecayPctPerSec;

        public float EffectiveStatBonusPct(Unit master) => 0f;

        public float EffectiveStatMultiplier(Unit master) => 1f;

        public override string SlotBadgeText(Unit caster) => null;

        public bool IsRaisableCorpse(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return false;
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return false;
            if (target.Kind != UnitKind.Hero || target.IsAlive || target.CorpseDevoured || target.Id == hero.Id)
                return false;
            if (target.IsHiddenFromMap || sim.IsBenchedInDuel(target) || Loadouts.HeroKey(target.Loadout) == null)
                return false;
            if (!LenSnowstorm.AreInSameArena(sim, hero, target))
                return false;
            if (target.IsAlly(caster) && HasDedicatedCompanion(sim, target))
                return false;
            return !DarkSakuraDevourCorpse.IsCorpseClaimedByOtherSakura(sim, caster, target);
        }

        static bool HasDedicatedCompanion(Simulation sim, Unit hero)
        {
            if (sim == null || hero == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.IsAlive && u.CompanionControllerHeroId == hero.Id)
                    return true;
            }
            return false;
        }

        public bool HasAnyRaisableCorpse(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null) return false;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (IsRaisableCorpse(sim, caster, units[i])) return true;
            return false;
        }

        public Unit FindRaisableCorpseNear(Simulation sim, Unit caster, Vector2 point, out bool foundOutOfRange)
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
                if (!IsRaisableCorpse(sim, caster, u)) continue;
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
            sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
            && HasAnyRaisableCorpse(sim, caster);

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
                Cooldown = Val("custom_cooldown", 60f),
                Stage4Cooldown = Val("stage4_cooldown", 30f),
                AllyRaiseCooldown = Val("ally_raise_cooldown", 150f),
                Stage4AllyRaiseCooldown = Val("stage4_ally_raise_cooldown", 75f),
                CorpseSnapRadius = Val("corpse_snap_radius", Val("ally_corpse_snap_radius", 220f)),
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

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
            && !sim.Rounds.Duel.IsTriadArena && HasAnyRaisableCorpse(sim, caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            FindRaisableCorpseNear(sim, caster, target.Point, out _) != null;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var hero = sim.GetMasterTargetHero(caster);
            var corpse = FindRaisableCorpseNear(sim, caster, caster.CastTarget.Point, out _);
            PendingCorpseUnitId = corpse != null ? corpse.Id : -1;
            LastCastWasAllyRaise = corpse != null && corpse.IsAlly(caster);
            base.OnCastStart(sim, caster);
            if (hero == null || !hero.IsAlive || corpse == null)
            {
                PendingCorpseUnitId = -1;
                return;
            }

            AimCenter = corpse.Position;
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
                PendingCorpseUnitId = -1;
            }
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            PendingCorpseUnitId = -1;
            if (caster != null) caster.MasterCastFacingLocked = false;
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit owner)
        {
            PendingCorpseUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            DismissActiveSummon(sim);
        }

        internal override void OnRoundReturn(Simulation sim, Unit owner)
        {
            PendingCorpseUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            SummonedUnitId = -1;
        }

        internal override void OnRoundReset(Simulation sim, Unit owner)
        {
            PendingCorpseUnitId = -1;
            if (owner != null) owner.MasterCastFacingLocked = false;
            SummonedUnitId = -1;
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive)
            {
                sim.CancelCast(master, startCooldown: true);
                return;
            }
            if (PendingCorpseUnitId >= 0 && !IsRaisableCorpse(sim, master, sim.GetUnit(PendingCorpseUnitId)))
                sim.CancelCast(master, startCooldown: false);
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
            int corpseId = PendingCorpseUnitId;
            PendingCorpseUnitId = -1;
            StartMasterCooldown(sim, caster, CastTime);

            var hero = sim.GetMasterTargetHero(caster);
            var corpse = corpseId >= 0 ? sim.GetUnit(corpseId) : null;
            if (hero == null || !hero.IsAlive || !IsRaisableCorpse(sim, caster, corpse))
            {
                MasterCore.ReturnWhenFree(caster);
                return;
            }

            if (!sim.IsAuthority) return;

            bool isAllyRaise = corpse.IsAlly(caster);
            Vector2 corpsePos = corpse.Position;
            Vector2 corpseForward = MasterCore.SafeForward(isAllyRaise ? corpse : hero);

            // Raising a fallen Servant via R also counts as devouring its body (consume corpse, 50% gradual heal,
            // +corpse.MaxHealth shared stage progress, full Command Seal mana restore).
            DarkSakuraDevourCorpse.ApplyCorpseDevourRewards(sim, caster, hero, corpse);

            DismissActiveSummon(sim);
            float statScale = EffectiveStatMultiplier(caster);
            var summon = sim.SpawnOrReuseCorruptedHero(
                caster,
                corpse.Loadout,
                corpse.BaseMaxHealth * statScale,
                corpse.MoveSpeed,
                corpse.BaseStrength * statScale,
                corpse.BaseAgility * statScale,
                corpse.BaseIntelligence * statScale,
                controllerUnit: isAllyRaise ? corpse : caster);
            if (summon == null) return;

            var place = sim.FindClearSpace(summon, sim.ClampBlink(hero.Position, corpsePos));
            var faceDir = MasterCore.SafeDirection(caster.Position, place, corpseForward);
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
                ControllerHeroId = isAllyRaise ? corpse.Id : hero.Id,
                AllowDeadAllyControl = !isAllyRaise,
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
            SummonedUnitId >= 0 || PendingCorpseUnitId >= 0 || LastCastWasAllyRaise || AimCenter != Vector2.Zero;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(AimCenter.X);
            w.Write(AimCenter.Y);
            w.Write((short)SummonedUnitId);
            w.Write((short)PendingCorpseUnitId);
            w.Write(LastCastWasAllyRaise);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float ax = r.ReadSingle(), ay = r.ReadSingle();
            int summonId = r.ReadInt16();
            int pendingCorpseId = r.ReadInt16();
            bool lastWasAlly = r.ReadBoolean();

            if (!float.IsFinite(ax) || !float.IsFinite(ay)
                || summonId < -1 || summonId >= sim.Units.Count
                || pendingCorpseId < -1 || pendingCorpseId >= sim.Units.Count)
                throw new InvalidDataException("Bad Dark Sakura Corruption state.");

            AimCenter = new Vector2(ax, ay);
            SummonedUnitId = summonId;
            PendingCorpseUnitId = pendingCorpseId;
            LastCastWasAllyRaise = lastWasAlly;
        }

        internal override void ResetSnapshotState()
        {
            AimCenter = Vector2.Zero;
            SummonedUnitId = -1;
            PendingCorpseUnitId = -1;
            LastCastWasAllyRaise = false;
        }
    }

    /// <summary>
    /// Dark Sakura R (Stages 1–2): Corpse Devour (player_support_dark_sakura_devour) — manifests Black Shadow
    /// near her hero and lashes shadow tendrils out to drag a fallen hero's corpse (ally OR enemy) smoothly across
    /// the arena into her abyssal shadow vortex. Completing the devour consumes the corpse for the round, gradually
    /// heals Sakura's owner hero for 50% max HP over 5 s, restores +1 of Dark Sakura's Command Seal mana, and
    /// feeds that fallen Servant's max HP into the shared 5-stage Dark Sakura evolution meter.
    /// At Stage 3+, the R slot switches to <see cref="DarkSakuraCorruption"/>, which both devours and raises
    /// targeted fallen Servant corpses.
    /// </summary>
    public sealed class DarkSakuraDevourCorpse : MasterCastAbility
    {
        public const string Name = "player_support_dark_sakura_devour";
        public const float ManifestBackOffset = 150f;
        public const float DefaultHealPercent = 50f;
        public const float DefaultHealDuration = 5.0f;
        public const int DefaultManaRestore = 1;

        public const int CueCastStart = 1;
        public const int CueDevourComplete = 2;
        public const int CueGrailDevoured = 3;

        public float LingerDuration { get; set; } = 0.45f;
        public float CastRange { get; set; } = 850f;
        public float CorpseSnapRadius { get; set; } = 220f;
        public float HealPercent { get; set; } = DefaultHealPercent;
        public float HealDuration { get; set; } = DefaultHealDuration;
        public int ManaRestore { get; set; } = DefaultManaRestore;

        public DarkSakuraCorruption Corruption { get; internal set; }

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
        internal override bool HasActiveForm => Corruption != null;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this) return this;
            return Corruption != null && sim != null && sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
                ? (Ability)Corruption
                : this;
        }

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
                Cooldown = Val("custom_cooldown", 60f),
                CastRange = Val("cast_range", 850f),
                CorpseSnapRadius = Val("corpse_snap_radius", 220f),
                HealPercent = Val("heal_pct", DefaultHealPercent),
                HealDuration = Val("heal_duration", DefaultHealDuration),
                ManaRestore = Math.Max(0, (int)MathF.Round(Val("mana_restore", DefaultManaRestore))),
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

        public static float StageDamageForCorpse(Unit corpse) =>
            corpse != null ? MathF.Max(1f, corpse.MaxHealth) : 0f;

        internal static bool IsCorpseClaimedByOtherSakura(Simulation sim, Unit caster, Unit target)
        {
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == caster.Id || u.Kind != UnitKind.Master) continue;
                if (u.Casting is DarkSakuraDevourCorpse otherDev && otherDev.TargetCorpseUnitId == target.Id)
                    return true;
                if (u.Casting is DarkSakuraCorruption otherCorr && otherCorr.PendingCorpseUnitId == target.Id)
                    return true;
            }
            return false;
        }

        internal static void ApplyCorpseDevourRewards(Simulation sim, Unit caster, Unit hero, Unit corpse)
        {
            if (!sim.IsAuthority || caster == null || hero == null || corpse == null) return;

            corpse.CorpseDevoured = true;

            var dev = Of(caster);
            float healPct = dev != null ? dev.HealPercent : DefaultHealPercent;
            float healDur = MathF.Max(0.5f, dev != null ? dev.HealDuration : DefaultHealDuration);
            float healTotal = hero.MaxHealth * (healPct * 0.01f);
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
            mod.HealPerSecond = healTotal / healDur;
            mod.TotalDuration = healDur;
            mod.Remaining = healDur;
            hero.RebuildModifierCaches();

            // Feed the devoured Servant's max HP FIRST so if devour triggers a stage-up (+1 max mana),
            // the +1 mana restore can fill into the new cap even if Sakura was already full!
            sim.RecordSakuraDevouredBody();
            sim.AddSakuraStageDamage(StageDamageForCorpse(corpse), caster);

            // Restore +1 Master Command Seal mana (clamped to current max)
            int manaGain = dev != null ? dev.ManaRestore : DefaultManaRestore;
            if (manaGain > 0 && caster.MasterMaxMana > 0)
                caster.MasterMana = Math.Min(caster.MasterMaxMana, caster.MasterMana + manaGain);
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
            return !IsCorpseClaimedByOtherSakura(sim, caster, target);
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
            sim != null && !sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked
            && !sim.Rounds.Duel.IsTriadArena
            && HasAnyDevourableCorpse(sim, caster);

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
                ApplyCorpseDevourRewards(sim, caster, hero, corpse);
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

    /// <summary>
    /// Stage 4+ Dark Sakura lethal-save morph: transforms her owner hero into a Matou Crest Worm at 1 HP
    /// for <see cref="TotalDuration"/> s (default 2.5 s) with <see cref="InvulnDuration"/> s (default 0.5 s)
    /// of invulnerability and player-controlled movement at <see cref="WormMoveSpeed"/> (default 800).
    /// Abilities, attacks, items, Master seals/skills, and healing are blocked for the full worm duration;
    /// surviving all 2.5 s restores hero form at 1 HP. Registered append-only in <see cref="ModifierTypes"/>.
    /// </summary>
    public sealed class DarkSakuraCrestWormModifier : Modifier
    {
        public float Elapsed { get; internal set; }
        public float TotalDuration { get; internal set; } = DarkSakuraProvisionPassive.DefaultWormDuration;
        public float InvulnDuration { get; internal set; } = DarkSakuraProvisionPassive.DefaultWormInvulnDuration;
        public float WormMoveSpeed { get; internal set; } = DarkSakuraProvisionPassive.DefaultWormMoveSpeed;

        public bool IsInvulnerable => Elapsed < InvulnDuration - Simulation.Epsilon;
        public float InvulnRemaining => MathF.Max(0f, InvulnDuration - Elapsed);

        public override bool GrantsProtection => IsInvulnerable;
        public override bool PreventsLethalDamage => IsInvulnerable;
        public override bool Silences => true;
        public override bool Disarms => true;
        public override bool DisablesHealing => true;
        public override bool RevokesMasterAbilities => true;
        public override float MoveSpeedAbsolute => WormMoveSpeed;
        public override float MoveSpeedCap => WormMoveSpeed;
        public override bool IgnoresMoveSpeedSlows => true;
        public override bool SurvivesDeath => false;
        public override bool SurvivesRoundReset => false;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => false;

        public override bool BlocksAbilityCast(Simulation sim, Unit parent, Ability ability, CastTarget target) => true;
        public override string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target) => "ФОРМА ЧЕРВЯ";

        internal override bool BlocksParentOrder(Unit parent, Order order) =>
            order.Kind != OrderKind.None
            && order.Kind != OrderKind.Move
            && order.Kind != OrderKind.Stop
            && order.Kind != OrderKind.Aim;

        public static DarkSakuraCrestWormModifier Of(Unit u) => u?.FindModifier<DarkSakuraCrestWormModifier>();

        public override bool TryGetSource(out ModifierSourceKind kind, out short index)
        {
            if (Caster != null && Caster.Kind == UnitKind.Master
                && DarkSakuraProvisionPassive.Of(Caster) is DarkSakuraProvisionPassive prov)
            {
                int idx = Caster.abilities.IndexOf(prov);
                if (idx >= 0)
                {
                    kind = ModifierSourceKind.MasterAbility;
                    index = (short)idx;
                    return true;
                }
            }
            kind = ModifierSourceKind.None;
            index = -1;
            return false;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (unit == null || !unit.IsAlive) return true;
            Elapsed += dt;
            Remaining = MathF.Max(0f, TotalDuration - Elapsed);

            if (sim.IsAuthority && unit.Health > 1f)
            {
                unit.Health = 1f;
                sim.SyncSharedCompanionHealth(unit);
            }

            if (Elapsed >= TotalDuration - Simulation.Epsilon)
            {
                if (sim.IsAuthority && Caster != null && Caster.Kind == UnitKind.Master
                    && DarkSakuraProvisionPassive.Of(Caster) is DarkSakuraProvisionPassive prov)
                {
                    int idx = Caster.abilities.IndexOf(prov);
                    if (idx >= 0)
                        sim.EmitEvent(Caster.Id, SimEventKind.AbilityCue, idx, position: unit.Position, secondaryId: DarkSakuraProvisionPassive.CueWormEnd);
                }
                return true;
            }
            return false;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Elapsed);
            w.Write(TotalDuration);
            w.Write(InvulnDuration);
            w.Write(WormMoveSpeed);
        }

        internal override void Read(BinaryReader r)
        {
            float el = r.ReadSingle();
            float dur = r.ReadSingle();
            float inv = r.ReadSingle();
            float ms = r.ReadSingle();
            if (!float.IsFinite(el) || el < 0f || el > 30f
                || !float.IsFinite(dur) || dur <= 0f || dur > 30f
                || !float.IsFinite(inv) || inv < 0f || inv > 30f
                || !float.IsFinite(ms) || ms < 0f || ms > 3000f)
                throw new InvalidDataException("Bad DarkSakuraCrestWormModifier.");
            Elapsed = el;
            TotalDuration = dur;
            InvulnDuration = inv;
            WormMoveSpeed = ms;
        }
    }

    /// <summary>
    /// Dark Sakura's T-slot passive (<see cref="MasterProvisionPassive"/> subclass):
    /// from Stage 4 onward, lethal damage to Dark Sakura's paired hero does not kill them; instead they
    /// survive at 1 HP and morph into a Crest Worm (<see cref="DarkSakuraCrestWormModifier"/>) for 2.5 s
    /// with 0.5 s invulnerability and 800 move speed (360 s cooldown, persisting across rounds).
    /// </summary>
    public sealed class DarkSakuraProvisionPassive : MasterProvisionPassive
    {
        public const string Name = "player_support_dark_sakura_passive";
        public const float DefaultWormCooldown = 360f;
        public const float DefaultWormDuration = 2.5f;
        public const float DefaultWormInvulnDuration = 0.5f;
        public const float DefaultWormMoveSpeed = 800f;

        public const int CueWormStart = 1;
        public const int CueWormEnd = 2;

        public float WormDuration { get; set; } = DefaultWormDuration;
        public float WormInvulnDuration { get; set; } = DefaultWormInvulnDuration;
        public float WormMoveSpeed { get; set; } = DefaultWormMoveSpeed;

        public DarkSakuraProvisionPassive() : base(Loadouts.DarkSakura)
        {
            Cooldown = DefaultWormCooldown;
        }

        public static DarkSakuraProvisionPassive FromData()
        {
            float Val(string key, float fallback) =>
                HeroData.HasAbility(Name)
                    ? Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), key, fallback)
                    : fallback;

            return new DarkSakuraProvisionPassive
            {
                Cooldown = MathF.Max(0f, Val("worm_cooldown", DefaultWormCooldown)),
                WormDuration = MathF.Max(0.1f, Val("worm_duration", DefaultWormDuration)),
                WormInvulnDuration = MathF.Max(0f, Val("worm_invuln_duration", DefaultWormInvulnDuration)),
                WormMoveSpeed = MathF.Max(100f, Val("worm_move_speed", DefaultWormMoveSpeed)),
            };
        }

        public static new DarkSakuraProvisionPassive Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is DarkSakuraProvisionPassive p) return p;
            return null;
        }

        public override float EffectiveCooldown(Unit caster)
        {
            if (Cooldown <= 0f) return 0f;
            if (CooldownRemaining > Simulation.Epsilon) return Cooldown;
            return caster?.ownerSim?.Rounds.AngraMainyu.IsCrestWormUnlocked == true ? Cooldown : 0f;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            var hero = sim?.GetHero(caster);
            if (hero != null && hero.IsAlive && DarkSakuraCrestWormModifier.Of(hero) is DarkSakuraCrestWormModifier worm
                && worm.TotalDuration > 1e-4f)
            {
                remainingSeconds = worm.Remaining;
                return Math.Clamp(worm.Remaining / worm.TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        internal override bool TryPreventOwnerLethalDamage(Simulation sim, Unit carrier, Unit ownerHero, Unit source, float remainingDamage)
        {
            if (!sim.IsAuthority || carrier == null || ownerHero == null || !ownerHero.IsAlive) return false;
            if (ownerHero.Kind != UnitKind.Hero || ownerHero.IsCorruptedHero) return false;
            if (MasterCore.IsPermanentlyDead(carrier)) return false;
            if (!sim.Rounds.AngraMainyu.IsCrestWormUnlocked) return false;
            if (!sim.Wtf && CooldownRemaining > Simulation.Epsilon) return false;
            if (DarkSakuraCrestWormModifier.Of(ownerHero) != null) return false;
            if (sim.IsMasterBlockedInMansionEvent(carrier) || sim.Rounds.PepsimanRace.IsActive || sim.IsInVoidTrial(ownerHero))
                return false;

            if (!sim.Wtf)
                CooldownRemaining = Cooldown;

            // Abort only the dying hero's own active actions and strong-dispel debuffs (without calling ForceEndHeroCombos
            // or breaking non-dispellable enemy combo holds).
            if (ownerHero.Casting != null) sim.CancelCast(ownerHero, startCooldown: true);
            if (ownerHero.Dash != null) sim.EndDash(ownerHero, DashEnd.Interrupted);
            ownerHero.AttackWardId = -1;
            ownerHero.AttackSwingRemaining = 0f;
            ownerHero.LockRemaining = 0f;
            if (ownerHero.Knockback is KnockbackState kb && kb.PassThroughTerrain && sim.Nav != null && sim.Nav.IsLoaded)
                ownerHero.Position = sim.SettleOnNav(ownerHero.Position, kb.StartZone, kb.StartComponent);
            ownerHero.Knockback = null;
            ownerHero.MoveTarget = null;
            ownerHero.ClearPendingItem();
            ownerHero.ClearPendingCast();
            ownerHero.ClearBufferedOrders();

            sim.Dispel(ownerHero, strong: true, buffs: false, debuffs: true);

            ownerHero.modifiers.Add(new DarkSakuraCrestWormModifier
            {
                Parent = ownerHero,
                Caster = carrier,
                Remaining = WormDuration,
                Elapsed = 0f,
                TotalDuration = WormDuration,
                InvulnDuration = WormInvulnDuration,
                WormMoveSpeed = WormMoveSpeed,
            });
            ownerHero.RebuildModifierCaches();

            int idx = carrier.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(carrier.Id, SimEventKind.AbilityCue, idx, position: ownerHero.Position, secondaryId: CueWormStart);

            return true;
        }
    }
}
