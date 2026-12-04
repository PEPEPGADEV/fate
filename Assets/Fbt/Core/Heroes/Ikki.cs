using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Ikki Q (ikki_q.lua): after its cast, a frontal slash. Enemies within HitRadius of the caster's
    /// origin inside HitAngle around his facing take Agility * DamageMultiplier; survivors are stunned
    /// and pushed along his facing. The caster gets a short frontal deflecting defense and a post-cast
    /// control lock. The hit ignores defenses (Lua: neither blocked nor breaking one).
    /// </summary>
    public sealed class IkkiQ : Ability
    {
        public const string Name = "ikki_q";
        /// <summary>
        /// Pause after the strike, from the WC3 original (Trig_YH_Q: strike at 0.36, unpause at 0.50).
        /// The Dota copy used 0.1; staging follows WC3 (DECISIONS.md).
        /// </summary>
        public const float PostCastLock = 0.14f;
        /// <summary>Under Combat Boost, from WC3 (strike 0.24, unpause 0.36).</summary>
        public const float BoostedPostCastLock = 0.12f;

        public int CombatLevel { get; set; } = 1;
        /// <summary>Cast under Combat Boost (KV buffed_cast_time; WC3 strikes at 0.24 too).</summary>
        public float BoostedCastTime { get; set; }
        public float DefenseDuration { get; set; }
        public float DefenseAngle { get; set; }
        public float HitRadius { get; set; }
        public float HitAngle { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public float KnockbackDistance { get; set; }
        public float KnockbackDuration { get; set; }
        public float ComboCooldownReduction { get; set; }

        /// <summary>Numbers from the addon's ikki_abilities.kv (custom_cast_time, custom_cooldown, AbilityValues).</summary>
        public static IkkiQ FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiQ
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                BoostedCastTime = HeroData.Value(Name, "buffed_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseDuration = HeroData.Value(Name, "duration"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                HitRadius = HeroData.Value(Name, "hit_radius"),
                HitAngle = HeroData.Value(Name, "hit_angle"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
                KnockbackDistance = HeroData.Value(Name, "knockback_distance"),
                KnockbackDuration = HeroData.Value(Name, "knockback_duration"),
                ComboCooldownReduction = HeroData.Value(Name, "combo_cooldown_reduction"),
            };
        }

        public override float CastTimeFor(Unit caster) => IkkiCommon.Boosted(caster) ? BoostedCastTime : CastTime;
        protected override float MinCastTime => Math.Min(CastTime, BoostedCastTime);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Pure;
        public override float RangeHint => HitRadius;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 0 ? b.Dashes[0] : null;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var boost = CombatBoostModifier.Of(caster);
            sim.ApplyDefense(caster, caster, IkkiCommon.Level(caster, CombatLevel), DefenseDuration, DefenseAngle, ParryKind.Deflect);
            caster.LockRemaining = boost != null ? BoostedPostCastLock : PostCastLock;

            var forward = IkkiCommon.Forward(caster);
            float raw = caster.Agility * DamageMultiplier;
            bool comboReduced = false;
            foreach (var u in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, bothTeams: false))
                if (IkkiCommon.Hit(sim, caster, u, forward, raw, StunDuration, KnockbackDistance, KnockbackDuration) > 0f
                    || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f && u.IsTargetable && !u.IsProtected && !u.IsComboProtected))
                {
                    boost?.ResetBlink();
                    if (!comboReduced && ComboCooldownReduction > 0f && IkkiComboTimeSlowModifier.Of(caster) != null)
                    {
                        comboReduced = true;
                        for (int i = 0; i < caster.abilities.Count; i++)
                        {
                            var a = caster.abilities[i];
                            if (a != this && !a.IsCombo && !a.IsPassive && a.CooldownRemaining > 0f)
                                a.CooldownRemaining = Math.Max(0f, a.CooldownRemaining - ComboCooldownReduction);
                        }
                    }
                }
        }
    }

    /// <summary>
    /// Ikki W (ikki_w.lua): a cast-long guarded stance with a frontal deflecting defense, then a forward
    /// dash that stops on the first enemy it touches. A parry during the stance ends it at once and dashes
    /// back along the parried attack, one LVL higher. The hit deals Agility * DamageMultiplier, stuns and
    /// pushes along the dash. A dash that hit or ran its distance ends in a Q-shaped strike (Q's sector
    /// and frontal defense, W's damage and stun), as the WC3 original strikes at the end of every dash;
    /// then a short pause.
    /// </summary>
    // shortcut: Len's CustomCastVisual takeover is not ported.
    public sealed class IkkiW : Ability
    {
        public const string Name = "ikki_w";
        /// <summary>
        /// Pause after a dash that completed or hit, from the WC3 original (Kurogane_Hold_1 after 0.12 s;
        /// the Dota copy used 0.16).
        /// </summary>
        public const float PostCastLock = 0.12f;
        /// <summary>Under Combat Boost, from WC3 (Kurogane_Hold_1 after 0.06 s; the Dota copy used 0.1).</summary>
        public const float BoostedPostCastLock = 0.06f;
        /// <summary>Stance (cast) time from the WC3 original (Trig_YH_WFunc011T: the dash starts at 0.40); the KV's custom_cast_time 0.35 is the Dota copy's.</summary>
        public const float StanceTime = 0.40f;

        public int CombatLevel { get; set; } = 1;
        public float DefenseAngle { get; set; }
        public float DashSpeed { get; set; }
        public float DashDistance { get; set; }
        public float DashHitRadius { get; set; }
        public float DashForwardRadius { get; set; }
        public float CollisionRadius { get; set; }
        /// <summary>End strike sector and frontal defense: Q's hit_radius, hit_angle, duration, defense_angle.</summary>
        public float HitRadius { get; set; }
        public float HitAngle { get; set; }
        public float EndDefenseDuration { get; set; }
        public float EndDefenseAngle { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public float KnockbackDistance { get; set; }
        public float KnockbackDuration { get; set; }

        // Set only between a stance parry and the Execute it triggers (Lua reason "parry_counter").
        bool counter;

        public static IkkiW FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiW
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = StanceTime,
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                DashSpeed = HeroData.Value(Name, "dash_speed"),
                DashDistance = HeroData.Value(Name, "dash_distance"),
                DashHitRadius = HeroData.Value(Name, "dash_hit_radius"),
                DashForwardRadius = HeroData.Value(Name, "dash_hit_forward_radius"),
                CollisionRadius = HeroData.Value(Name, "collision_radius"),
                // W's own hit_radius / hit_angle (180 / 230) are unused: the end strike is Q's (DECISIONS.md).
                HitRadius = HeroData.Value(IkkiQ.Name, "hit_radius"),
                HitAngle = HeroData.Value(IkkiQ.Name, "hit_angle"),
                EndDefenseDuration = HeroData.Value(IkkiQ.Name, "duration"),
                EndDefenseAngle = HeroData.Value(IkkiQ.Name, "defense_angle"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "hit_stun_duration"),
                KnockbackDistance = HeroData.Value(Name, "knockback_distance"),
                KnockbackDuration = HeroData.Value(Name, "knockback_duration"),
            };
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster) =>
            sim.ApplyDefense(caster, caster, IkkiCommon.Level(caster, CombatLevel), CastTime, DefenseAngle, ParryKind.Deflect, this);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => DashDistance;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 1 ? b.Dashes[1] : null;

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        // Lua on_parry: turn back along the attack and complete the stance into the counter dash.
        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel)
        {
            if (!caster.IsAlive || caster.IsStunned || caster.Casting != this) return;
            if (travel.Length() > 0.001f) Simulation.Face(caster, -travel, instant: true);
            counter = true;
            sim.CompleteCast(caster);
            counter = false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            int level = IkkiCommon.Level(caster, CombatLevel);
            if (counter) level = Math.Min(5, level + 1);
            var forward = IkkiCommon.Forward(caster);
            sim.StartDash(caster, this, caster.Position + forward * DashDistance, DashSpeed, new DashParams
            {
                Duration = DashDistance / DashSpeed,
                HitRadius = DashHitRadius,
                ForwardRadius = DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                StopOnHit = true,
            });
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * DamageMultiplier, magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
            IkkiCommon.Hit(sim, caster, target, IkkiCommon.Forward(caster), caster.Agility * DamageMultiplier, StunDuration, KnockbackDistance, KnockbackDuration, magical: true);

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!(reason == DashEnd.Completed || reason == DashEnd.Hit) || !caster.IsAlive || caster.IsStunned) return;
            var forward = IkkiCommon.Forward(caster);
            foreach (var u in IkkiCommon.StrikeTargets(sim, caster, HitRadius, HitAngle, bothTeams: dash.Parried))
                if (!dash.hitIds.Contains(u.Id) && u.Id != dash.IgnoreId)
                    IkkiCommon.Hit(sim, caster, u, forward, caster.Agility * DamageMultiplier, StunDuration, KnockbackDistance, KnockbackDuration, magical: true);
            sim.ApplyDefense(caster, caster, IkkiCommon.Level(caster, CombatLevel), EndDefenseDuration, EndDefenseAngle, ParryKind.Deflect);
            caster.LockRemaining = IkkiCommon.Boosted(caster) ? BoostedPostCastLock : PostCastLock;
        }
    }

    /// <summary>
    /// Ikki E (ikki_e.lua): instant. Ikki turns to the cursor (WC3 SetUnitFacing), turns invisible and
    /// sends a marker along that line: ProjectileDistance at ProjectileSpeed, then SlowDuration more at
    /// SlowSpeed. While it flies, the E key casts <see cref="Recast"/> (ikki_e_e). It hits nothing.
    /// </summary>
    public sealed class IkkiE : Ability
    {
        public const string Name = "ikki_e";

        public float ProjectileSpeed { get; set; }
        public float ProjectileDistance { get; set; }
        public float SlowSpeed { get; set; }
        public float SlowDuration { get; set; }
        public float InvisibilityDuration { get; set; }
        public IkkiEE Recast { get; set; }

        public static IkkiE FromData() => new IkkiE
        {
            CastTime = 0f,
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            ProjectileSpeed = HeroData.Value(Name, "projectile_speed"),
            ProjectileDistance = HeroData.Value(Name, "projectile_distance"),
            SlowSpeed = HeroData.Value(Name, "slow_speed"),
            SlowDuration = HeroData.Value(Name, "slow_duration"),
            InvisibilityDuration = HeroData.Value(Name, "invisibility_duration"),
        };

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            Recast != null && caster.HasAbility(Recast) && sim.ProjectileOf(caster, this) != null ? Recast : this;
        public override float RangeHint => ProjectileDistance + SlowSpeed * SlowDuration;
        public override float AreaHint => Recast != null ? Recast.HitRadius : 0f;
        public override bool AimOnHudClick => true;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 2 ? b.Dashes[2] : null;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.ProjectileOf(caster, this) is Projectile old) sim.DestroyProjectile(old);
            if (!Simulation.TryDirection(caster.Position, target.Point, out var direction, out _)) direction = IkkiCommon.Forward(caster);
            Simulation.Face(caster, direction, instant: true);
            var p = sim.LaunchProjectile(caster, this, direction, ProjectileSpeed,
                ProjectileDistance + SlowSpeed * SlowDuration, ProjectileDistance / ProjectileSpeed + SlowDuration);
            p.SlowAfter = ProjectileDistance;
            p.SlowSpeed = SlowSpeed;
            sim.ApplyModifier<InvisibleModifier>(caster, caster, InvisibilityDuration);
        }
    }

    /// <summary>
    /// Ikki E recast (ikki_e_e): Ikki appears at the marker facing its flight, under a frontal defense for
    /// the cast; then an area strike around the blade: enemies within HitRadius take Agility *
    /// DamageMultiplier and a stun, unless their defense blocks it. Then a short pause.
    /// </summary>
    public sealed class IkkiEE : Ability
    {
        public const string Name = "ikki_e_e";
        /// <summary>Strike from the cast start, from the WC3 original (Trig_YH_E2: strike at 0.28; the Dota copy's custom_cast_time is 0.32).</summary>
        public const float StrikeTime = 0.28f;
        /// <summary>Pause after the strike, from WC3 (unpause at 0.40; the Dota copy used 0.2).</summary>
        public const float PostCastLock = 0.12f;
        /// <summary>Strike under Combat Boost, from WC3 (0.18, unpause 0.30, so the same pause; the Dota copy's buffed_cast_time is 0.22).</summary>
        public const float BoostedStrikeTime = 0.18f;
        /// <summary>
        /// Strike centre ahead of Ikki. Lua strikes at the sword attachment of spell_four, which Core has no
        /// model for; WC3 strikes 85 ahead of the caster (DECISIONS.md).
        /// </summary>
        public const float StrikeOffset = 85f;

        public int CombatLevel { get; set; } = 1;
        public float DefenseAngle { get; set; }
        public float HitRadius { get; set; }
        public float DamageMultiplier { get; set; }
        public float StunDuration { get; set; }
        public IkkiE Marker { get; set; }

        public static IkkiEE FromData()
        {
            var kv = HeroData.Ability(Name);
            return new IkkiEE
            {
                CombatLevel = (int)Kv1.Float(kv, "CombatLevel", 1f),
                CastTime = StrikeTime,
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                DefenseAngle = HeroData.Value(Name, "defense_angle"),
                HitRadius = HeroData.Value(Name, "hit_radius"),
                DamageMultiplier = HeroData.Value(Name, "damage_multiplier"),
                StunDuration = HeroData.Value(Name, "stun_duration"),
            };
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Marker != null && IkkiR.Of(caster)?.Open != true && sim.ProjectileOf(caster, Marker) != null;

        public override float CastTimeFor(Unit caster) => IkkiCommon.Boosted(caster) ? BoostedStrikeTime : CastTime;
        protected override float MinCastTime => Math.Min(CastTime, BoostedStrikeTime);
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => HitRadius;
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 2 ? b.Dashes[2] : null;
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Marker != null && sim.ProjectileOf(caster, Marker) is Projectile p && p.Duration > 0f)
            {
                remainingSeconds = Math.Max(0f, p.Duration - p.Elapsed);
                return Math.Clamp(remainingSeconds / p.Duration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        // Lua OnCustomCastStarted: the marker is spent; Ikki lands on it, facing its flight.
        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var p = sim.ProjectileOf(caster, Marker);
            sim.DestroyProjectile(p);
            caster.Knockback = null;
            sim.DisplaceUnit(caster, this);
            caster.Position = sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, p.Position));
            caster.LastTeleportTick = sim.Tick;
            Simulation.Face(caster, p.Direction, instant: true);
            sim.ApplyDefense(caster, caster, IkkiCommon.Level(caster, CombatLevel), CastTimeFor(caster), DefenseAngle, ParryKind.None, this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            caster.LockRemaining = PostCastLock;
            var origin = StrikeOrigin(caster);
            float damage = caster.Agility * DamageMultiplier;
            int level = IkkiCommon.Level(caster, CombatLevel);
            foreach (var u in sim.Units)
            {
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                // Where Ikki's player saw the target (lag compensation).
                var at = sim.SeenPosition(caster, u);
                if (Vector2.DistanceSquared(at, origin) > HitRadius * HitRadius) continue;
                var travel = at - origin;
                if (travel.LengthSquared() < 1e-6f) travel = Simulation.SafeForward(caster);
                if (sim.ResolveDefense(u, level, travel, origin, false, out _, at,
                    blockedDamage: sim.EstimateHitDamage(caster, u, damage, magical: true), attacker: caster) == DefenseResult.Blocked) continue;
                sim.ApplyMagicalDamage(caster, u, damage);
                if (u.IsAlive) sim.ApplyModifier<StunModifier>(u, caster, StunDuration);
            }
        }

        public static Vector2 StrikeOrigin(Unit caster) => caster.Position + IkkiCommon.Forward(caster) * StrikeOffset;
    }

    /// <summary>
    /// Ikki F, Combat Boost (ikki_f.lua): a CastTime stance, then <see cref="CombatBoostModifier"/> for
    /// Duration: BonusAgility, an absolute MoveSpeed, LevelBonus on Ikki's LVL (capped at 5), faster
    /// Q/W/E2 (each ability's boosted timings) and attack-move blinks of up to TeleportRange every
    /// TeleportCooldown; a Q hit makes the blink ready again.
    /// </summary>
    // shortcut: once per round is the 60 s custom_cooldown until rounds exist (Lua SetActivated(false) at the cast).
    // shortcut: the boost's movespeed limit 750 is not ported (nothing else changes speed).
    // The blink does not settle out of hulls (FindClearSpaceForUnit).
    public sealed class IkkiF : Ability
    {
        public const string Name = "ikki_f";
        /// <summary>Stance from the WC3 original (Trig_YH_F: paused 1.5 s); the KV's custom_cast_time 2 is the Dota copy's.</summary>
        public const float StanceTime = 1.5f;

        public float Duration { get; set; }
        public float BonusAgility { get; set; }
        public float MoveSpeed { get; set; }
        public int LevelBonus { get; set; }
        public float TeleportRange { get; set; }
        public float TeleportCooldown { get; set; }
        public bool Used { get; internal set; }
        public IkkiFF Dash { get; internal set; }

        public static IkkiF Of(Unit unit) =>
            unit?.Loadout == Loadouts.Ikki && unit.Abilities.Count > 4 ? unit.Abilities[4] as IkkiF : null;

        public float EffectiveDuration(Unit caster) =>
            caster != null && caster.HasItem(ItemId.IkkiRelic) ? ItemCatalog.IkkiRelicDuration : Duration;

        public float EffectiveBonusAgility(Unit caster) =>
            caster != null && caster.HasItem(ItemId.IkkiRelic) ? ItemCatalog.IkkiRelicBonusAgility : BonusAgility;

        public bool IsAvailable(bool wtf) => !Used || wtf;
        protected internal override bool CanCast(Simulation sim, Unit caster) => IsAvailable(sim.Wtf);
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(sim.Wtf);
        internal override void ResetRoundUsage() => Used = false;
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IkkiCommon.Boosted(caster) && Dash != null && (!sim.Rounds.Enabled || caster.HasItem(ItemId.IkkiRelic)) ? Dash : this;

        public static IkkiF FromData() => new IkkiF
        {
            CastTime = StanceTime,
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Duration = HeroData.Value(Name, "duration"),
            BonusAgility = HeroData.Value(Name, "bonus_agility"),
            MoveSpeed = HeroData.Value(Name, "movespeed"),
            LevelBonus = (int)HeroData.Value(Name, "level_bonus"),
            TeleportRange = HeroData.Value(Name, "teleport_range"),
            TeleportCooldown = HeroData.Value(Name, "teleport_cooldown"),
        };

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim.Rounds.Enabled && !sim.Wtf) Used = true;
            var boost = sim.ApplyModifier<CombatBoostModifier>(caster, caster, EffectiveDuration(caster));
            if (boost != null)
            {
                boost.SourceAbility = caster.abilities.IndexOf(this);
                boost.ResetBlink();
            }
        }

        internal override bool HasSnapshotState => Used;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(Used);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster) => Used = r.ReadBoolean();
        internal override void ResetSnapshotState() => Used = false;
    }

    /// <summary>Lua modifier_ikki_combat_boost; its numbers live on the <see cref="IkkiF"/> that gave it.</summary>
    public sealed class CombatBoostModifier : Modifier
    {
        /// <summary>Index of the parent's <see cref="IkkiF"/>.</summary>
        public int SourceAbility { get; internal set; }
        /// <summary>The blink is ready once <see cref="Modifier.Remaining"/> is at most this (Lua teleport_end_time on the modifier's clock).</summary>
        public float BlinkReadyAt { get; internal set; } = float.PositiveInfinity;

        IkkiF Boost => (IkkiF)Parent.Abilities[SourceAbility];
        public override float AgilityBonus => Boost.EffectiveBonusAgility(Parent);
        public override float MoveSpeedAbsolute => Boost.MoveSpeed;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;
        public int LevelBonus => Boost.LevelBonus;
        public bool BlinkReady => Remaining <= BlinkReadyAt;
        public float TotalDuration => Boost.EffectiveDuration(Parent);
        public float TeleportRange => Boost.TeleportRange;
        public float BlinkCooldownDuration => Boost.TeleportCooldown;
        public float BlinkCooldownRemaining => BlinkReady ? 0f : Math.Max(0f, Remaining - BlinkReadyAt);

        public static CombatBoostModifier Of(Unit unit)
        {
            foreach (var m in unit.modifiers) if (m is CombatBoostModifier b) return b;
            return null;
        }

        /// <summary>Lua TryAttackMoveTeleport: the caller checked that the parent can act.</summary>
        internal bool TryBlink(Simulation sim, Vector2 point)
        {
            if (!BlinkReady || !Simulation.TryDirection(Parent.Position, point, out var direction, out double distance)) return false;
            Parent.modifiers.RemoveAll(m => m is InvisibleModifier);
            Parent.Knockback = null;
            sim.DisplaceUnit(Parent);
            sim.RecordBlink(Parent, Parent.Position);
            var dest = Parent.Position + direction * (float)Math.Min(distance, Boost.TeleportRange);
            Parent.Position = sim.FindClearSpace(Parent, sim.ClampBlink(Parent.Position, dest));
            Parent.MoveTarget = null;
            Simulation.Face(Parent, direction, instant: true);
            BlinkReadyAt = Remaining - Boost.TeleportCooldown;
            return true;
        }

        public void RefreshDuration(float duration)
        {
            if (duration <= Remaining) return;
            if (BlinkReady) BlinkReadyAt = float.PositiveInfinity;
            else BlinkReadyAt += duration - Remaining;
            Remaining = duration;
        }

        /// <summary>Lua ikki_q: a Q that dealt damage clears teleport_end_time.</summary>
        internal void ResetBlink() => BlinkReadyAt = float.PositiveInfinity;

        internal override void Write(System.IO.BinaryWriter w)
        {
            w.Write(SourceAbility);
            w.Write(BlinkReadyAt);
        }

        internal override void Read(System.IO.BinaryReader r)
        {
            SourceAbility = r.ReadInt32();
            BlinkReadyAt = r.ReadSingle();
            if (SourceAbility < 0 || SourceAbility >= Parent.Abilities.Count || !(Parent.Abilities[SourceAbility] is IkkiF) || float.IsNaN(BlinkReadyAt))
                throw new System.IO.InvalidDataException("Bad combat boost modifier.");
        }
    }

    /// <summary>ikki_common.lua: the Q/W strike sector and hit, and Combat Boost's LVL.</summary>
    static class IkkiCommon
    {
        public static Vector2 Forward(Unit u) => Simulation.SafeForward(u);

        public static bool Boosted(Unit u) => CombatBoostModifier.Of(u) != null;

        /// <summary>GetCombatLevel: the ability's LVL, raised by Combat Boost and Master buffs, capped at LVL5.</summary>
        public static int Level(Unit caster, int level)
        {
            int v = CombatBoostModifier.Of(caster) is CombatBoostModifier b ? Math.Min(5, level + b.LevelBonus) : level;
            return Simulation.BoostCombatLevel(caster, v);
        }

        /// <summary>
        /// ForEachStrikeTarget: live units within radius of the caster inside angle around his facing (boundary
        /// included), where the caster's player saw them (<see cref="Simulation.SeenPosition"/>).
        /// </summary>
        public static List<Unit> StrikeTargets(Simulation sim, Unit caster, float radius, float angle, bool bothTeams)
        {
            var result = new List<Unit>(8);
            var forward = Forward(caster);
            float minDot = MathF.Cos(angle * MathF.PI / 360f);
            foreach (var u in sim.Units)
            {
                if (bothTeams ? (u == caster || !u.IsTargetable || u.IsProtected || u.IsDirectOnly || u.IsComboProtected)
                              : !sim.CanHitEnemy(caster, u, isDirect: false))
                    continue;
                var direction = sim.SeenPosition(caster, u) - caster.Position;
                float distance = direction.Length();
                if (distance <= radius && Vector2.Dot(forward, direction) >= distance * minDot - 1e-6f) result.Add(u);
            }
            return result;
        }

        /// <summary>Damage; a survivor is stunned and pushed along forward (ApplyForwardKnockback, no lift).</summary>
        public static float Hit(Simulation sim, Unit caster, Unit target, Vector2 forward, float damage, float stun, float knockbackDistance, float knockbackDuration, bool magical = false)
        {
            float dealt = magical ? sim.ApplyMagicalDamage(caster, target, damage) : sim.ApplyDamage(caster, target, damage);
            if (!target.IsAlive) return dealt;
            sim.ApplyModifier<StunModifier>(target, caster, stun);
            sim.ApplyKnockback(target, caster, forward, knockbackDistance, knockbackDuration);
            return dealt;
        }
    }
}
