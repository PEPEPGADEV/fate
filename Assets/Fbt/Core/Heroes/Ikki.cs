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
    public sealed class IkkiQ : Ability, IRightClickToggleAbility, IParryRedirectAbility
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

        float BaseCastTimeFor(Unit caster) => IkkiCommon.Boosted(caster) ? BoostedCastTime : CastTime;
        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, BaseCastTimeFor(caster));
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, BaseCastTimeFor(caster));
        protected override float MinCastTime => 0.02f;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override DamageKind DamageKindFor(Unit caster) =>
            IkkiTalents.HasBladeParry(caster) ? DamageKind.Pure : DamageKind.Magical;
        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (IkkiTalents.HasKeenEdge(caster) ? IkkiTalents.KeenEdgeQDamageBonus : 0f);
        public float EffectiveHitRadius(Unit caster) =>
            HitRadius + (IkkiTalents.HasKeenEdge(caster) ? IkkiTalents.KeenEdgeQRadiusBonus : 0f);
        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.ScaleCooldown(caster, Cooldown, IkkiTalents.HasKeenEdge(caster) ? IkkiTalents.KeenEdgeQCooldownReduction : 0f);
        public override float RangeHint => HitRadius;
        public override float RangeHintFor(Unit caster) => EffectiveHitRadius(caster);
        readonly List<Unit> strikeScratch = new List<Unit>(8);
        public bool CursorAim { get; internal set; }
        public override bool IsToggleOn(Unit caster) => CursorAim;
        public override bool AimOnHudClickFor(Unit caster) => CursorAim;
        public bool CanRightClickToggle(Unit caster) => true;
        public bool ToggleRightClickMode(Simulation sim, Unit caster) { CursorAim = !CursorAim; return true; }
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 0 ? b.Dashes[0] : null;

        internal override bool HasSnapshotState => CursorAim;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(CursorAim);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster) => CursorAim = r.ReadBoolean();
        internal override void ResetSnapshotState() => CursorAim = false;

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (CursorAim
                && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
        }

        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) =>
            IkkiTalents.OnParry(caster);

        bool IParryRedirectAbility.TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget) =>
            IkkiTalents.TryChooseParryRedirectTarget(sim, defender, attacker, attackPosition, out redirectTarget);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var boost = CombatBoostModifier.Of(caster);
            sim.ApplyDefense(caster, caster, IkkiCommon.DefenseLevel(caster, CombatLevel, ParryKind.Deflect), DefenseDuration, DefenseAngle, ParryKind.Deflect, this);
            caster.LockRemaining = boost != null ? BoostedPostCastLock : PostCastLock;

            var forward = IkkiCommon.Forward(caster);
            float raw = caster.Agility * EffectiveDamageMultiplier(caster);
            if (IkkiBookEmpowerModifier.Of(caster) is IkkiBookEmpowerModifier empower)
            {
                raw *= 1f + IkkiTalents.BookMasteryEmpoweredQDamageBonusPct / 100f;
                caster.modifiers.Remove(empower);
            }
            raw += IkkiTalents.BonusLostHealthDamage(caster);
            bool magical = !IkkiTalents.HasBladeParry(caster);
            bool comboReduced = false;
            IkkiCommon.FillStrikeTargets(sim, caster, EffectiveHitRadius(caster), HitAngle, bothTeams: false, strikeScratch);
            try
            {
                for (int ti = 0; ti < strikeScratch.Count; ti++)
                {
                    var u = strikeScratch[ti];
                    if (IkkiCommon.Hit(sim, caster, u, forward, raw, StunDuration, KnockbackDistance, KnockbackDuration, magical: magical) > 0f
                        || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f && u.IsTargetable && !u.IsProtected && !u.IsComboProtected))
                    {
                        IkkiTalents.OnSkillHit(caster, isQ: true);
                        if (!comboReduced && ComboCooldownReduction > 0f && IkkiComboTimeSlowModifier.Of(caster) != null)
                        {
                            comboReduced = true;
                            for (int i = 0; i < caster.abilities.Count; i++)
                            {
                                var a = caster.abilities[i];
                                if (a != this && !a.IsCombo && !a.IsPassiveFor(caster) && a.CooldownRemaining > 0f)
                                    a.CooldownRemaining = Math.Max(0f, a.CooldownRemaining - ComboCooldownReduction);
                            }
                        }
                    }
                }
            }
            finally
            {
                strikeScratch.Clear();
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
    public sealed class IkkiW : Ability, IRightClickToggleAbility, IParryRedirectAbility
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

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            if (CursorAim
                && Simulation.TryDirection(caster.Position, caster.CastTarget.Point, out var dir, out _))
                Simulation.Face(caster, dir, instant: true);
            var parry = IkkiTalents.HasBladeParry(caster) ? ParryKind.Deflect : ParryKind.None;
            sim.ApplyDefense(caster, caster, IkkiCommon.DefenseLevel(caster, CombatLevel, parry), CastTimeFor(caster), DefenseAngle, parry, this);
        }
        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, CastTime);
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, CastTime);
        protected override float MinCastTime => 0.02f;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => IkkiCommon.Level(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public float EffectiveDashDistance(Unit caster) =>
            DashDistance + (IkkiTalents.HasPiercingLunge(caster) ? IkkiTalents.PiercingLungeWDashBonus : 0f);
        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (IkkiTalents.HasPiercingLunge(caster) ? IkkiTalents.PiercingLungeWDamageBonus : 0f);
        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.ScaleCooldown(caster, Cooldown, IkkiTalents.HasPiercingLunge(caster) ? IkkiTalents.PiercingLungeWCooldownReduction : 0f);
        public override float RangeHint => DashDistance;
        public override float RangeHintFor(Unit caster) => EffectiveDashDistance(caster);
        readonly List<Unit> strikeScratch = new List<Unit>(8);
        public bool CursorAim { get; internal set; }
        public override bool IsToggleOn(Unit caster) => CursorAim;
        public override bool AimOnHudClickFor(Unit caster) => CursorAim;
        public bool CanRightClickToggle(Unit caster) => true;
        public bool ToggleRightClickMode(Simulation sim, Unit caster) { CursorAim = !CursorAim; return true; }
        public override Ability AltSlotAbility(Simulation sim, Unit caster) =>
            IkkiR.Of(caster) is IkkiR b && !b.Open && b.Dashes?.Length > 1 ? b.Dashes[1] : null;

        internal override bool HasSnapshotState => CursorAim;
        internal override void WriteState(System.IO.BinaryWriter w) => w.Write(CursorAim);
        internal override void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster) => CursorAim = r.ReadBoolean();
        internal override void ResetSnapshotState() => CursorAim = false;

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        // Lua on_parry: turn back along the attack and complete the stance into the counter dash.
        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel)
        {
            IkkiTalents.OnParry(caster);
            if (!caster.IsAlive || caster.IsStunned || caster.Casting != this) return;
            if (travel.Length() > 0.001f) Simulation.Face(caster, -travel, instant: true);
            counter = true;
            sim.CompleteCast(caster);
            counter = false;
        }

        bool IParryRedirectAbility.TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget) =>
            IkkiTalents.TryChooseParryRedirectTarget(sim, defender, attacker, attackPosition, out redirectTarget);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            int level = IkkiCommon.Level(caster, counter ? Math.Min(5, CombatLevel + 1) : CombatLevel);
            var forward = IkkiCommon.Forward(caster);
            float dist = EffectiveDashDistance(caster);
            sim.StartDash(caster, this, caster.Position + forward * dist, DashSpeed, new DashParams
            {
                Duration = dist / DashSpeed,
                HitRadius = DashHitRadius,
                ForwardRadius = DashForwardRadius,
                FrontOnly = true,
                CollisionRadius = CollisionRadius,
                Level = level,
                StopOnHit = true,
            });
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            sim.EstimateHitDamage(caster, target, caster.Agility * EffectiveDamageMultiplier(caster) + IkkiTalents.BonusLostHealthDamage(caster), magical: true);

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            float raw = caster.Agility * EffectiveDamageMultiplier(caster) + IkkiTalents.BonusLostHealthDamage(caster);
            if (IkkiCommon.Hit(sim, caster, target, IkkiCommon.Forward(caster), raw, StunDuration, KnockbackDistance, KnockbackDuration, magical: true) > 0f
                || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f && sim.CanAffect(caster, target, isDirect: false)))
                IkkiTalents.OnSkillHit(caster, isQ: false);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (!(reason == DashEnd.Completed || reason == DashEnd.Hit) || !caster.IsAlive || caster.IsStunned) return;
            var forward = IkkiCommon.Forward(caster);
            float raw = caster.Agility * EffectiveDamageMultiplier(caster) + IkkiTalents.BonusLostHealthDamage(caster);
            IkkiCommon.FillStrikeTargets(sim, caster, HitRadius, HitAngle, bothTeams: dash.Parried, strikeScratch);
            try
            {
                for (int ti = 0; ti < strikeScratch.Count; ti++)
                {
                    var u = strikeScratch[ti];
                    if (!dash.hitIds.Contains(u.Id) && u.Id != dash.IgnoreId)
                        if (IkkiCommon.Hit(sim, caster, u, forward, raw, StunDuration, KnockbackDistance, KnockbackDuration, magical: true) > 0f
                            || (!sim.IsAuthority && raw > 0f && caster.OutgoingDamageMultiplier > 0f && sim.CanAffect(caster, u, isDirect: false)))
                            IkkiTalents.OnSkillHit(caster, isQ: false);
                }
            }
            finally
            {
                strikeScratch.Clear();
            }
            var parry = IkkiTalents.HasBladeParry(caster) ? ParryKind.Deflect : ParryKind.None;
            sim.ApplyDefense(caster, caster, IkkiCommon.DefenseLevel(caster, CombatLevel, parry), EndDefenseDuration, EndDefenseAngle, parry, this);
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

        public float EffectiveInvisibilityDuration(Unit caster) =>
            InvisibilityDuration + (IkkiTalents.HasElusiveShadow(caster) ? IkkiTalents.ElusiveShadowEInvisBonus : 0f);
        public override float EffectiveCooldown(Unit caster) =>
            IkkiTalents.ScaleCooldown(caster, Cooldown, IkkiTalents.HasElusiveShadow(caster) ? IkkiTalents.ElusiveShadowECooldownReduction : 0f);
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
            sim.ApplyModifier<InvisibleModifier>(caster, caster, EffectiveInvisibilityDuration(caster));
        }
    }

    /// <summary>
    /// Ikki E recast (ikki_e_e): Ikki appears at the marker facing its flight, under a frontal defense for
    /// the cast; then an area strike around the blade: enemies within HitRadius take Agility *
    /// DamageMultiplier and a stun, unless their defense blocks it. Then a short pause.
    /// </summary>
    public sealed class IkkiEE : Ability, IParryRedirectAbility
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

        float BaseCastTimeFor(Unit caster) => IkkiCommon.Boosted(caster) ? BoostedStrikeTime : CastTime;
        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, BaseCastTimeFor(caster));
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, BaseCastTimeFor(caster));
        protected override float MinCastTime => 0.02f;
        public float EffectiveDamageMultiplier(Unit caster) =>
            DamageMultiplier + (IkkiTalents.HasElusiveShadow(caster) ? IkkiTalents.ElusiveShadowE2DamageBonus : 0f);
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
            var parry = IkkiTalents.HasBladeParry(caster) ? ParryKind.Deflect : ParryKind.None;
            sim.ApplyDefense(caster, caster, IkkiCommon.DefenseLevel(caster, CombatLevel, parry), CastTimeFor(caster), DefenseAngle, parry, this);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster) => sim.RemoveDefense(caster, this);

        protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) =>
            IkkiTalents.OnParry(caster);

        bool IParryRedirectAbility.TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget) =>
            IkkiTalents.TryChooseParryRedirectTarget(sim, defender, attacker, attackPosition, out redirectTarget);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            caster.LockRemaining = PostCastLock;
            var origin = StrikeOrigin(caster);
            float damage = caster.Agility * EffectiveDamageMultiplier(caster) + IkkiTalents.BonusLostHealthDamage(caster);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                var at = sim.SeenPosition(caster, u);
                float r = HitRadius + u.ExtraHullRadius;
                if (Vector2.DistanceSquared(at, origin) > r * r) continue;
                if (sim.ApplyMagicalDamage(caster, u, damage) > 0f
                    || (!sim.IsAuthority && damage > 0f && caster.OutgoingDamageMultiplier > 0f))
                    IkkiTalents.OnSkillHit(caster, isQ: false);
                if (u.IsAlive && StunDuration > 0f) sim.ApplyModifier<StunModifier>(u, caster, StunDuration);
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
    public sealed class IkkiF : Ability, IAttackMoveBlinkAbility
    {
        public const string Name = "ikki_f";
        /// <summary>Stance from the WC3 original (Trig_YH_F: paused 1.5 s); the KV's custom_cast_time 2 is the Dota copy's.</summary>
        public const float StanceTime = 1.5f;

        public float Duration { get; set; }
        public float BonusAgility { get; set; }
        public float MoveSpeed { get; set; }
        public float MaxMoveSpeed { get; set; } = 750f;
        public int LevelBonus { get; set; }
        public float TeleportRange { get; set; }
        public float TeleportCooldown { get; set; }
        public bool Used { get; internal set; }
        public IkkiFF Dash { get; internal set; }

        public static IkkiF Of(Unit unit) =>
            unit?.Loadout == Loadouts.Ikki && unit.Abilities.Count > 4 ? unit.Abilities[4] as IkkiF : null;

        public float EffectiveDuration(Unit caster) => Duration;

        public float EffectiveBonusAgility(Unit caster) => BonusAgility;

        public float EffectiveMoveSpeed(Unit caster)
        {
            float speed = MoveSpeed
                + (IkkiTalents.HasCursedShura(caster) ? IkkiTalents.CursedShuraMoveSpeedBonus : 0f)
                - (IkkiTalents.HasEternalShura(caster) ? IkkiTalents.BurningShuraMoveSpeedPenalty : 0f)
                + (IkkiTalents.HasShuraStride(caster) ? IkkiTalents.ShuraStrideMoveSpeedBonus : 0f)
                + (CombatBoostModifier.Of(caster)?.BurnMoveSpeedBonus ?? 0f)
                - (IkkiShuraDrainModifier.Of(caster)?.Stacks ?? 0) * IkkiTalents.CursedShuraMoveSpeedDrainPerStack;
            return Math.Max(0f, speed);
        }
        public float EffectiveTeleportRange(Unit caster) =>
            TeleportRange + (IkkiTalents.HasShuraStride(caster) ? IkkiTalents.ShuraStrideBlinkRangeBonus : 0f);
        public float EffectiveTeleportCooldown(Unit caster) =>
            Math.Max(0f, TeleportCooldown - (IkkiTalents.HasShuraStride(caster) ? IkkiTalents.ShuraStrideBlinkCdReduction : 0f));

        public override float CastTimeFor(Unit caster) => IkkiCommon.ApplyCastReduction(caster, CastTime);
        public override float CastAnimationRateScale(Unit caster) => IkkiCommon.CastAnimScale(caster, CastTime);
        protected override float MinCastTime => 0.02f;

        internal override bool HasActiveForm => true;
        public bool IsAvailable(bool wtf) => !Used || wtf;
        protected internal override bool CanCast(Simulation sim, Unit caster) => IsAvailable(sim.Wtf);
        public override bool IsExhausted(Simulation sim, Unit caster) => !IsAvailable(sim.Wtf);
        internal override void ResetRoundUsage() => Used = false;

        bool IAttackMoveBlinkAbility.HasAttackMoveBlinkReady(Simulation sim, Unit caster, out float range)
        {
            var boost = CombatBoostModifier.Of(caster);
            if (boost != null && boost.BlinkReady)
            {
                range = boost.TeleportRange;
                return true;
            }
            range = 0f;
            return false;
        }

        bool IAttackMoveBlinkAbility.TryAttackMoveBlink(Simulation sim, Unit caster, Vector2 point) =>
            CombatBoostModifier.Of(caster) is CombatBoostModifier boost && boost.TryBlink(sim, point);
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            IkkiCommon.Boosted(caster) && Dash != null && IkkiTalents.HasShuraMastery(caster) ? Dash : this;

        internal void SyncTalents(Simulation sim, Unit caster, int unlockedNodeIndex)
        {
            if (IkkiTalents.HasEternalShura(caster))
            {
                caster.modifiers.RemoveAll(m => m is IkkiShuraDrainModifier);
                if (CombatBoostModifier.Of(caster) is CombatBoostModifier existing)
                    existing.Permanent = true;
            }
            else if (IkkiTalents.HasCursedShura(caster))
            {
                if (CombatBoostModifier.Of(caster) is CombatBoostModifier existing)
                {
                    existing.Permanent = true;
                    existing.BurnStacks = 0;
                }
            }
            else
            {
                caster.modifiers.RemoveAll(m => m is IkkiShuraDrainModifier || (m is CombatBoostModifier b && b.Permanent));
            }
            if (CombatBoostModifier.Of(caster) is CombatBoostModifier activeBoost)
                activeBoost.BlinkCooldown = Math.Min(activeBoost.BlinkCooldown, EffectiveTeleportCooldown(caster));
        }

        public static IkkiF FromData() => new IkkiF
        {
            CastTime = StanceTime,
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Duration = HeroData.Value(Name, "duration"),
            BonusAgility = HeroData.Value(Name, "bonus_agility"),
            MoveSpeed = HeroData.Value(Name, "movespeed"),
            MaxMoveSpeed = HeroData.Value(Name, "max_movespeed"),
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
                boost.Permanent = IkkiTalents.HasPermanentShura(caster);
                boost.DrainElapsed = 0f;
                boost.BurnStacks = 0;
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
        /// <summary>Remaining simulated seconds until the attack-move blink is ready again.</summary>
        public float BlinkCooldown { get; internal set; }
        /// <summary>True under Red 1 (Eternal Shura) or Red 2 (Cursed Shura) where Shura does not expire on a timer.</summary>
        public bool Permanent { get; internal set; }
        /// <summary>Accumulated simulated seconds toward the next 1 s Red Shura tick.</summary>
        public float DrainElapsed { get; internal set; }
        /// <summary>Stacking HP burn stacks accumulated once per second under Red 1 (Burning Shura).</summary>
        public int BurnStacks { get; internal set; }

        IkkiF Boost => (IkkiF)Parent.Abilities[SourceAbility];
        public bool IsEternal => IkkiTalents.HasEternalShura(Parent);
        public bool IsCursed => IkkiTalents.HasCursedShura(Parent);
        public bool IsPermanent => Permanent || IsEternal || IsCursed;
        public float BurnStatBonus => IsEternal ? BurnStacks * IkkiTalents.BurningShuraStatsGainPerStack : 0f;
        public float BurnMoveSpeedBonus => IsEternal ? BurnStacks * IkkiTalents.BurningShuraMoveSpeedGainPerStack : 0f;
        public float BurnDashSpeedPercent => IsEternal ? BurnStacks * IkkiTalents.BurningShuraDashSpeedPctPerStack : 0f;
        public float BurnCastTimeReduction => IsEternal
            ? (BurnStacks / IkkiTalents.BurningShuraCastBonusIntervalStacks) * IkkiTalents.BurningShuraCastBonusStep
            : 0f;
        public float EffectiveMoveSpeed => Boost.EffectiveMoveSpeed(Parent);
        public override float StrengthBonus => (IsCursed ? IkkiTalents.CursedShuraAllStatsBonus : 0f) + BurnStatBonus;
        public override float AgilityBonus => Boost.EffectiveBonusAgility(Parent) + (IsCursed ? IkkiTalents.CursedShuraAllStatsBonus : 0f) + BurnStatBonus;
        public override float IntelligenceBonus => (IsCursed ? IkkiTalents.CursedShuraAllStatsBonus : 0f) + BurnStatBonus;
        public override float MoveSpeedAbsolute => IsCursed ? EffectiveMoveSpeed : -1f;
        public override float MoveSpeedBonus => IsCursed ? 0f
            : EffectiveMoveSpeed - Parent.MoveSpeed - (IkkiTalents.HasShuraStride(Parent) ? IkkiTalents.ShuraStrideMoveSpeedBonus : 0f);
        public override float MoveSpeedCap => IsCursed ? 0f : MathF.Max(Boost.MaxMoveSpeed, EffectiveMoveSpeed);
        public override float DashSpeedPercent => BurnDashSpeedPercent;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong && !IsPermanent;
        public int LevelBonus => Boost.LevelBonus;
        public bool BlinkReady => BlinkCooldown <= 1e-4f;
        public float TotalDuration => Boost.EffectiveDuration(Parent);
        public float TeleportRange => Boost.EffectiveTeleportRange(Parent);
        public float BlinkCooldownDuration => Boost.EffectiveTeleportCooldown(Parent);
        public float BlinkCooldownRemaining => BlinkReady ? 0f : Math.Max(0f, BlinkCooldown);

        public static CombatBoostModifier Of(Unit unit) => unit?.FindModifier<CombatBoostModifier>();

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            if (BlinkCooldown > 0f)
                BlinkCooldown = BlinkCooldown - dt <= 1e-4f ? 0f : BlinkCooldown - dt;

            if (IsEternal)
            {
                DrainElapsed += dt;
                while (DrainElapsed >= 1f - 1e-4f)
                {
                    DrainElapsed = Math.Max(0f, DrainElapsed - 1f);
                    if (sim.IsAuthority && unit.IsAlive)
                    {
                        BurnStacks = Math.Min(10000, BurnStacks + 1);
                        float loss = unit.MaxHealth * BurnStacks * IkkiTalents.BurningShuraHpBurnPctPerStack;
                        if (unit.Health <= loss + 1e-4f)
                        {
                            if (unit.Health > 1f) unit.Health = 1f;
                            return true;
                        }
                        unit.Health -= loss;
                    }
                }
            }
            else if (IsCursed)
            {
                DrainElapsed += dt;
                while (DrainElapsed >= 1f - 1e-4f)
                {
                    DrainElapsed = Math.Max(0f, DrainElapsed - 1f);
                    if (sim.IsAuthority && unit.IsAlive)
                    {
                        var drain = IkkiShuraDrainModifier.Of(unit);
                        if (drain == null)
                            unit.modifiers.Add(new IkkiShuraDrainModifier { Parent = unit, Caster = unit, Remaining = 1f, Stacks = 1 });
                        else
                            drain.Stacks = Math.Min(10000, drain.Stacks + 1);
                    }
                }
            }

            if (IsPermanent)
            {
                Remaining = TotalDuration;
                return false;
            }
            Remaining -= dt;
            return Remaining <= 1e-4f;
        }

        /// <summary>Lua TryAttackMoveTeleport: the caller checked that the parent can act.</summary>
        internal bool TryBlink(Simulation sim, Vector2 point)
        {
            if (!BlinkReady || !Simulation.TryDirection(Parent.Position, point, out var direction, out double distance)) return false;
            Parent.modifiers.RemoveAll(m => m is InvisibleModifier);
            Parent.Knockback = null;
            sim.DisplaceUnit(Parent);
            sim.RecordBlink(Parent, Parent.Position);
            var dest = Parent.Position + direction * (float)Math.Min(distance, TeleportRange);
            Parent.Position = sim.FindClearSpace(Parent, sim.ClampBlink(Parent.Position, dest));
            Parent.MoveTarget = null;
            Simulation.Face(Parent, direction, instant: true);
            BlinkCooldown = BlinkCooldownDuration;
            return true;
        }

        public void RefreshDuration(float duration)
        {
            if (IsPermanent || duration <= Remaining) return;
            Remaining = duration;
        }

        /// <summary>Lua ikki_q: a Q hit (and W/E/T hits with Yellow 3) resets the Shura blink cooldown.</summary>
        internal void ResetBlink() => BlinkCooldown = 0f;

        internal override void Write(System.IO.BinaryWriter w)
        {
            w.Write(SourceAbility);
            w.Write(BlinkCooldown);
            w.Write(Permanent);
            w.Write(DrainElapsed);
            w.Write(BurnStacks);
        }

        internal override void Read(System.IO.BinaryReader r)
        {
            SourceAbility = r.ReadInt32();
            BlinkCooldown = r.ReadSingle();
            Permanent = r.ReadBoolean();
            DrainElapsed = r.ReadSingle();
            BurnStacks = r.ReadInt32();
            if (SourceAbility < 0 || SourceAbility >= Parent.Abilities.Count || !(Parent.Abilities[SourceAbility] is IkkiF)
                || !(BlinkCooldown >= 0f && BlinkCooldown <= 600f)
                || !(DrainElapsed >= 0f && DrainElapsed <= 10f)
                || BurnStacks < 0 || BurnStacks > 10000)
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

        /// <summary>Defense LVL: ability's LVL raised by Combat Boost and Master buffs, capped at LVL 5.</summary>
        public static int DefenseLevel(Unit caster, int level, ParryKind parry) =>
            Simulation.BoostDefenseLevel(caster, CombatBoostModifier.Of(caster) is CombatBoostModifier b ? Math.Min(5, level + b.LevelBonus) : level);

        public static float ApplyCastReduction(Unit caster, float baseCastTime, bool includeDrainPenalty = true)
        {
            if (baseCastTime <= 0f) return baseCastTime;
            float result = baseCastTime;
            var boost = CombatBoostModifier.Of(caster);
            if (boost?.IsCursed == true)
                result -= IkkiTalents.CursedShuraCastReduction;
            if (includeDrainPenalty && boost != null)
                result -= boost.BurnCastTimeReduction;
            if (includeDrainPenalty && IkkiShuraDrainModifier.Of(caster) is IkkiShuraDrainModifier drain)
                result += drain.CastTimePenalty;
            return MathF.Max(0.02f, result);
        }

        public static float CastAnimScale(Unit caster, float baseCastTime, bool includeDrainPenalty = true)
        {
            if (baseCastTime <= 1e-4f) return 1f;
            float actual = ApplyCastReduction(caster, baseCastTime, includeDrainPenalty);
            return actual > 1e-4f ? baseCastTime / actual : 1f;
        }

        [ThreadStatic] static List<Unit> strikeScratch0;
        [ThreadStatic] static List<Unit> strikeScratch1;
        [ThreadStatic] static bool strikeScratchToggle;

        /// <summary>
        /// ForEachStrikeTarget: live units within radius of the caster inside angle around his facing (boundary
        /// included), where the caster's player saw them (<see cref="Simulation.SeenPosition"/>).
        /// Reuses a 2-slot thread-local scratch buffer for synchronous iteration without per-strike allocations.
        /// </summary>
        public static List<Unit> StrikeTargets(Simulation sim, Unit caster, float radius, float angle, bool bothTeams)
        {
            strikeScratchToggle = !strikeScratchToggle;
            List<Unit> result = strikeScratchToggle
                ? (strikeScratch0 ??= new List<Unit>(8))
                : (strikeScratch1 ??= new List<Unit>(8));
            FillStrikeTargets(sim, caster, radius, angle, bothTeams, result);
            return result;
        }

        internal static void FillStrikeTargets(Simulation sim, Unit caster, float radius, float angle, bool bothTeams, List<Unit> result)
        {
            result.Clear();
            var forward = Forward(caster);
            float minDot = MathF.Cos(angle * MathF.PI / 360f);
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (bothTeams ? (u == caster || !u.IsTargetable || u.IsProtected || sim.IsDirectOnlyFrom(u, caster) || u.IsComboProtected)
                              : !sim.CanHitEnemy(caster, u, isDirect: false))
                    continue;
                var direction = sim.SeenPosition(caster, u) - caster.Position;
                float distance = direction.Length();
                if (distance <= radius + u.ExtraHullRadius && Vector2.Dot(forward, direction) >= distance * minDot - 1e-6f) result.Add(u);
            }
        }

        /// <summary>Damage; a survivor is stunned and pushed along forward (ApplyForwardKnockback, no lift).</summary>
        public static float Hit(Simulation sim, Unit caster, Unit target, Vector2 forward, float damage, float stun, float knockbackDistance, float knockbackDuration, bool magical = false)
        {
            float dealt = magical ? sim.ApplyMagicalDamage(caster, target, damage) : sim.ApplyDamage(caster, target, damage);
            if (!target.IsAlive) return dealt;
            if (stun > 0f) sim.ApplyModifier<StunModifier>(target, caster, stun);
            sim.ApplyKnockback(target, caster, forward, knockbackDistance, knockbackDuration);
            return dealt;
        }
    }
}
