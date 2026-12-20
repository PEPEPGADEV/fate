using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lei Heng D (lei_heng_d — Reloading Tiantui Star's Blade / Tigermark Rounds):
    /// - Starts each round with 6 Tigermark Rounds (+30% dash speed, Burn DoT, 1 round/hit, R spends all).
    /// - Active (committed 1.1 s Reload cast, 20 s cooldown): refills cylinder (Savage rounds with Red 2).
    /// - Talents: Red 1 limits refills to 1x/round (+1 Tremor on all skills, Shin at 6 rounds spent);
    ///   Red 2 grants Savage rounds on reload (+50% dash speed, 2x Burn), Overheat + -2 s CD per bullet, +1/-1 LVL;
    ///   Yellow 1 (Capo IIII) grants LVL 2 projectile defense &amp; Double Slash stun counter during reload;
    ///   Yellow 2 (Tiantui Star's Blade) paints Tremor into Tremor - Scorch (Amplitude Entanglement).
    /// </summary>
    public sealed class LeiHengD : Ability, ITremorBurstListener, IProjectileReflector, IUniqueResourceRefillAbility
    {
        public const string Name = "lei_heng_d";
        public const int BurstCueFlag = 0x4000;
        public const int BurstCueScorchBit = 0x2000;
        public const int BurstCueTargetMask = 0x1FFF;

        public static int EncodeBurstCue(int targetId, bool wasScorch) =>
            BurstCueFlag | (wasScorch ? BurstCueScorchBit : 0) | (targetId & BurstCueTargetMask);

        public static bool TryDecodeBurstCue(int secondaryId, out int targetId, out bool wasScorch)
        {
            if ((secondaryId & BurstCueFlag) == 0) { targetId = -1; wasScorch = false; return false; }
            targetId = secondaryId & BurstCueTargetMask;
            wasScorch = (secondaryId & BurstCueScorchBit) != 0;
            return true;
        }

        public int BaseMaxAmmo { get; private set; } = 6;
        public float DashSpeedBonusPct { get; private set; } = 30f;
        public float SavageDashSpeedBonusPct { get; private set; } = 50f;
        public float BurnDpsPerStack { get; private set; } = 7f;
        public int BurnMaxStacks { get; private set; } = 20;
        public float BurnDuration { get; private set; } = 5f;
        public float TremorDuration { get; private set; } = 8f;
        public int TremorMaxStacks { get; private set; } = 10;
        public float TremorStunPerStack { get; private set; } = 0.15f;
        public float ScorchDamagePerBurn { get; private set; } = 20f;

        public int Ammo { get; internal set; } = 6;
        public LeiHengAmmoKind LoadedKind { get; internal set; } = LeiHengAmmoKind.Tigermark;
        public bool ReloadUsedThisRound { get; internal set; }
        public int RoundsSpentThisRound { get; internal set; }
        public int CounterHitsRemaining { get; internal set; }
        public float CounterStepRemaining { get; internal set; }
        public int CounterSlashIndex { get; internal set; }
        public Vector2 CounterDirection { get; internal set; }
        public float SlashDeflectRemaining { get; internal set; }
        public float SlashDeflectRadius { get; internal set; }
        public float SlashDeflectAngle { get; internal set; }
        public Vector2 SlashDeflectDirection { get; internal set; }
        long counterProcTick = -1;
        int counterTargetId = -1;
        bool reloadStartedFull;

        public float DashSpeedMultiplierWithAmmo => 1f + Math.Max(0f, DashSpeedBonusPct) * 0.01f;
        public float DashSpeedMultiplierWithSavage => 1f + Math.Max(0f, SavageDashSpeedBonusPct) * 0.01f;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override int BaseCombatLevel => 0;
        public override bool IsCounterAbility(Unit caster) => LeiHengTalents.HasCapoIIII(caster);
        public override bool IsDefensiveAbility(Unit caster) => true;
        public int EffectiveDefenseLevel(Unit caster) =>
            LeiHengTalents.HasCapoIIII(caster)
                ? Simulation.BoostDefenseLevel(caster, LeiHengTalents.CapoProjectileDefenseLevel)
                : 0;
        public int EffectiveCounterCombatLevel(Unit caster, out int clampDelta)
        {
            if (caster == null) { clampDelta = 0; return LeiHengTalents.CapoCounterCombatLevel; }
            int raw = LeiHengTalents.CapoCounterCombatLevel + Math.Max(0, caster.CombatLevelBonus);
            int clamped = Math.Clamp(raw, 1, 5);
            clampDelta = raw - clamped;
            return TrainingDummyState.ApplyLevelMode(caster, clamped);
        }
        public override int EffectiveCombatLevel(Unit caster) => EffectiveDefenseLevel(caster);
        public bool IsCounterGapDashing(Unit caster) =>
            CounterHitsRemaining >= 2 && caster?.Dash is DashState dash
            && dash.AbilityIndex >= 0 && dash.AbilityIndex < caster.Abilities.Count
            && caster.Abilities[dash.AbilityIndex] == this;
        internal override bool BlocksActions(Unit caster) => CounterHitsRemaining > 0;
        internal override bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            counterProcTick == sim.Tick && (attacker == null || attacker.Id == counterTargetId);
        internal override bool IgnoresStunDuringDash(Unit caster, DashState dash) => CounterHitsRemaining > 0 && LeiHengShinModifier.Of(caster) != null;
        internal override bool IgnoresStunDuringActive(Unit caster) => CounterHitsRemaining > 0 && LeiHengShinModifier.Of(caster) != null;

        public static LeiHengD Of(Unit unit)
        {
            if (unit == null) return null;
            if (unit.Loadout == Loadouts.LeiHeng && unit.Abilities.Count > 4 && unit.Abilities[4] is LeiHengD d)
                return d;
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is LeiHengD found) return found;
            return null;
        }

        public static LeiHengD FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            int baseMax = Math.Clamp((int)Kv1.Float(v, "max_ammo", 6f), 1, 16);
            return new LeiHengD
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 1.1f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 20.0f),
                BaseMaxAmmo = baseMax,
                Ammo = baseMax,
                LoadedKind = LeiHengAmmoKind.Tigermark,
                DashSpeedBonusPct = Math.Max(0f, Kv1.Float(v, "dash_speed_bonus_pct", 30f)),
                SavageDashSpeedBonusPct = Math.Max(0f, Kv1.Float(v, "savage_dash_speed_bonus_pct", 50f)),
                BurnDpsPerStack = Kv1.Float(v, "burn_dps_per_stack", 7f),
                BurnMaxStacks = Math.Clamp((int)Kv1.Float(v, "burn_max_stacks", 20f), 1, 100),
                BurnDuration = Kv1.Float(v, "burn_duration", 5f),
                TremorDuration = Kv1.Float(v, "tremor_duration", 8f),
                TremorMaxStacks = Math.Clamp((int)Kv1.Float(v, "tremor_max_stacks", 10f), 1, 50),
                TremorStunPerStack = Kv1.Float(v, "tremor_stun_per_stack", 0.15f),
                ScorchDamagePerBurn = Kv1.Float(v, "scorch_damage_per_burn", 20f),
            };
        }

        public int EffectiveMaxAmmo(Unit caster) =>
            BaseMaxAmmo + (LeiHengTalents.HasBiggerWeapons(caster) ? LeiHengTalents.BiggerWeaponsBonusAmmo : 0);
        public int EffectiveBurnMaxStacks(Unit caster) =>
            BurnMaxStacks + (LeiHengTalents.HasTiantuiStar(caster) ? LeiHengTalents.TiantuiStarBurnMaxStacksBonus : 0);
        public override (int current, int max) SlotCounter(Unit caster) => (Ammo, EffectiveMaxAmmo(caster));

        public bool CanRefillAmmo(Simulation sim, Unit caster) =>
            !(LeiHengTalents.HasLeiHengRed(caster) && ReloadUsedThisRound && (sim == null || !sim.Wtf));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            LeiHengTalents.HasLeiHengRed(caster) && ReloadUsedThisRound
            && (sim == null || !sim.Wtf) && !LeiHengTalents.HasCapoIIII(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (CounterHitsRemaining > 0) return false;
            if (LeiHengTalents.HasCapoIIII(caster)) return true;
            if (!CanRefillAmmo(sim, caster)) return false;
            return Ammo < EffectiveMaxAmmo(caster)
                || (LeiHengTalents.HasTiantuiStar(caster) && LoadedKind != LeiHengAmmoKind.Savage);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var targetKind = LeiHengTalents.HasTiantuiStar(caster) ? LeiHengAmmoKind.Savage : LeiHengAmmoKind.Tigermark;
            reloadStartedFull = Ammo >= EffectiveMaxAmmo(caster) && LoadedKind == targetKind;
            if (LeiHengTalents.HasCapoIIII(caster))
                sim.ApplyDefense(caster, caster, EffectiveDefenseLevel(caster), CastTimeFor(caster) + 0.05f,
                    360f, ParryKind.None, source: this, persistent: false, projectilesOnly: true);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            reloadStartedFull = false;
            sim.RemoveDefense(caster, this);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            sim.RemoveDefense(caster, this);
            bool startedFull = reloadStartedFull;
            reloadStartedFull = false;
            TryCompleteReload(sim, caster, startedFull);
        }

        void TryCompleteReload(Simulation sim, Unit caster, bool startedFull)
        {
            var targetKind = LeiHengTalents.HasTiantuiStar(caster) ? LeiHengAmmoKind.Savage : LeiHengAmmoKind.Tigermark;
            bool skipRed1FullReload = startedFull && LeiHengTalents.HasLeiHengRed(caster);
            bool needsRefill = Ammo < EffectiveMaxAmmo(caster) || LoadedKind != targetKind;
            if (!skipRed1FullReload && CanRefillAmmo(sim, caster) && needsRefill)
            {
                LoadFullCylinder(sim, caster, targetKind);
                if (LeiHengTalents.HasLeiHengRed(caster) && !sim.Wtf)
                    ReloadUsedThisRound = true;
                if (LeiHengTalents.HasReloadMastery(caster))
                    ReduceQwerCooldowns(caster, LeiHengTalents.ReloadMasteryCooldownReduction);
            }
            SyncTalentModifiers(sim, caster);
        }

        static void ReduceQwerCooldowns(Unit caster, float seconds)
        {
            if (caster == null || !(seconds > 0f)) return;
            for (int i = 0; i < caster.Abilities.Count; i++)
            {
                var ab = caster.Abilities[i];
                if (ab is LeiHengQ or LeiHengW or LeiHengE or LeiHengR && ab.CooldownRemaining > 0f)
                    ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - seconds);
            }
        }

        public void LoadFullCylinder(Unit caster, LeiHengAmmoKind kind) =>
            LoadFullCylinder(null, caster, kind);

        public void LoadFullCylinder(Simulation sim, Unit caster, LeiHengAmmoKind kind)
        {
            Ammo = EffectiveMaxAmmo(caster);
            LoadedKind = kind == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : kind;
            LeiHengT.Of(caster)?.OnReload();
            if (sim != null) SyncTalentModifiers(sim, caster);
        }

        bool IUniqueResourceRefillAbility.RefillUniqueResource(Simulation sim, Unit owner, float fraction)
        {
            if (owner == null || !owner.IsAlive || !(fraction > 0f)) return false;
            float f = Math.Clamp(fraction, 0f, 1f);
            int max = EffectiveMaxAmmo(owner);
            if (f >= 1f - 1e-4f)
            {
                LoadFullCylinder(sim, owner, LeiHengAmmoKind.Tigermark);
                return true;
            }
            int add = Math.Max(1, (int)MathF.Ceiling(max * f - 1e-4f));
            if (Ammo <= 0 || LoadedKind == LeiHengAmmoKind.None)
                LoadedKind = LeiHengAmmoKind.Tigermark;
            Ammo = Math.Min(max, Ammo + add);
            if (sim != null) SyncTalentModifiers(sim, owner);
            return true;
        }

        public LeiHengAmmoKind ConsumeOneRound(Simulation sim, Unit caster, bool deferOverheat = false)
        {
            if (Ammo <= 0) return LeiHengAmmoKind.None;
            var spent = LoadedKind == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : LoadedKind;
            Ammo--;
            if (Ammo <= 0) { Ammo = 0; LoadedKind = LeiHengAmmoKind.None; }
            OnRoundsSpent(sim, caster, 1, deferOverheat);
            return spent;
        }

        public int ConsumeAllRounds(Simulation sim, Unit caster, out LeiHengAmmoKind kind, bool deferOverheat = false)
        {
            if (Ammo <= 0) { kind = LeiHengAmmoKind.None; return 0; }
            int spent = Ammo;
            kind = LoadedKind == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : LoadedKind;
            Ammo = 0;
            LoadedKind = LeiHengAmmoKind.None;
            OnRoundsSpent(sim, caster, spent, deferOverheat);
            return spent;
        }

        internal void AddOverheatStacks(Simulation sim, Unit caster, int count)
        {
            if (count <= 0 || sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (!LeiHengTalents.HasTiantuiStar(caster)) return;
            var oh = LeiHengOverheatModifier.Of(caster);
            if (oh == null)
                caster.modifiers.Add(new LeiHengOverheatModifier { Parent = caster, Caster = caster, Remaining = 1f, Stacks = Math.Min(200, count) });
            else { oh.Stacks = Math.Min(200, oh.Stacks + count); oh.OutOfCombatElapsed = 0f; }
        }

        void OnRoundsSpent(Simulation sim, Unit caster, int count, bool deferOverheat)
        {
            if (count <= 0 || caster == null) return;
            RoundsSpentThisRound = Math.Min(1000, RoundsSpentThisRound + count);
            if (LeiHengTalents.HasTiantuiStar(caster))
            {
                float cdDrop = LeiHengTalents.BulletSpendCooldownReduction * count;
                for (int i = 0; i < caster.Abilities.Count; i++)
                {
                    var ab = caster.Abilities[i];
                    if (ab is LeiHengQ or LeiHengW or LeiHengE or LeiHengR or LeiHengF && ab.CooldownRemaining > 0f)
                        ab.CooldownRemaining = Math.Max(0f, ab.CooldownRemaining - cdDrop);
                }
                if (!deferOverheat)
                    AddOverheatStacks(sim, caster, count);
            }
            if (sim != null) SyncTalentModifiers(sim, caster);
        }

        public static float ComputeDashSpeedMultiplier(Unit caster, LeiHengAmmoKind spentAmmo, float extraBonusPct = 0f)
        {
            var d = Of(caster);
            float ammoPct = spentAmmo == LeiHengAmmoKind.Savage ? (d?.SavageDashSpeedBonusPct ?? 50f)
                : spentAmmo == LeiHengAmmoKind.Tigermark ? (d?.DashSpeedBonusPct ?? 30f)
                : 0f;
            float extremePct = 0f;
            if (caster != null && !caster.ArePassivesDisabled && LeiHengTalents.HasLeiHengRed(caster))
                extremePct = (LeiHengInnerStrengthModifier.Of(caster)?.Stacks ?? 0) * LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack;
            return 1f + Math.Max(0f, ammoPct + extremePct + extraBonusPct) * 0.01f;
        }

        public static float DashSpeedMultiplier(Unit caster)
        {
            var d = Of(caster);
            var loaded = d != null && d.Ammo > 0 ? d.LoadedKind : LeiHengAmmoKind.None;
            return ComputeDashSpeedMultiplier(caster, loaded);
        }

        /// <summary>Base hybrid attack power ((STR + AGI) * 0.5).</summary>
        public static float AttackPower(Unit caster) =>
            caster == null ? 60f : Math.Max(1f, (caster.Strength + caster.Agility) * 0.5f);

        static float DistanceSqToSegment(Vector2 point, Vector2 a, Vector2 b, out Vector2 closest)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-8f) { closest = b; return Vector2.DistanceSquared(point, b); }
            float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
            closest = a + ab * t;
            return Vector2.DistanceSquared(point, closest);
        }

        static float DistanceSqToAttacker(Vector2 ownerPos, Unit source, out Vector2 contactPos, out Vector2 approachFrom)
        {
            contactPos = source.Position;
            approachFrom = source.Position;
            float bestSq = Vector2.DistanceSquared(ownerPos, source.Position);
            if (source.Dash is DashState dash)
            {
                if (dash.Segments != null && dash.Segments.Count > 0)
                {
                    for (int i = 0; i < dash.Segments.Count; i++)
                    {
                        var seg = dash.Segments[i];
                        float dSq = DistanceSqToSegment(ownerPos, seg.From, seg.To, out var c);
                        if (dSq < bestSq) { bestSq = dSq; contactPos = c; approachFrom = seg.From; }
                    }
                }
                else
                {
                    float dSq = DistanceSqToSegment(ownerPos, dash.From, source.Position, out var c);
                    if (dSq < bestSq) { bestSq = dSq; contactPos = c; approachFrom = dash.From; }
                }
            }
            return bestSq;
        }

        static bool HasActiveStunImmuneCombo(Unit unit)
        {
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].IsCombo && unit.abilities[i].IgnoresStunDuringActive(unit))
                    return true;
            return false;
        }

        bool CanInterceptMeleeCounter(Simulation sim, Unit owner, Unit source, out Unit attacker, out Vector2 contactPos, out Vector2 approachFrom)
        {
            attacker = null;
            contactPos = default;
            approachFrom = default;
            if (owner == null || owner.Casting != this || !LeiHengTalents.HasCapoIIII(owner)
                || CounterHitsRemaining > 0 || !owner.IsAlive)
                return false;
            if (sim.activeDamageSource != DamageSourceKind.Ability || sim.activeDamageIsProjectile)
                return false;
            if (source == null || source == owner || source.Team == owner.Team
                || !source.IsAlive || !source.IsTargetable || source.IsComboProtected)
                return false;
            float maxRange = LeiHengTalents.CapoCounterTriggerRange;
            if (DistanceSqToAttacker(owner.Position, source, out contactPos, out approachFrom) > maxRange * maxRange)
                return false;
            attacker = source;
            return true;
        }

        internal override bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) =>
            CanInterceptMeleeCounter(sim, owner, source, out _, out _, out _);

        internal override bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
        {
            if (!CanInterceptMeleeCounter(sim, owner, source, out var attacker, out var contactPos, out var approachFrom))
                return false;

            counterProcTick = sim.Tick;
            counterTargetId = attacker.Id;
            bool startedFull = reloadStartedFull;
            sim.CancelCast(owner, startCooldown: true);
            reloadStartedFull = startedFull;

            int counterLevel = EffectiveCounterCombatLevel(owner, out int clampDelta);
            var approachDir = Simulation.SafeDirection(owner.Position, attacker.Position, owner.Facing, out _);
            bool counterControlBlocked = attacker.IsComboAnchored
                || attacker.IsAnchored
                || HasActiveStunImmuneCombo(attacker)
                || ReactionCharmModifier.IsStunGuarded(attacker)
                || Simulation.HasBlockingDefense(attacker, owner, counterLevel, approachDir,
                    isProjectile: false, isUnitTargeted: false, attackLevelClampDelta: clampDelta);

            // Halt any interruptible non-combo melee dash/cast/momentum immediately so high-speed dashers
            // (Zenitsu, Vespa) and stun-immune non-combo dashes (Hwando Vespa E2) stop right at contact
            // instead of zipping past the counter, while respecting combos, stun-immune casts, deflecting/higher
            // dashes, Reaction Charm, and blocking defenses.
            bool dashProtected = false;
            if (attacker.Dash != null)
            {
                var d = attacker.Dash;
                var dashAb = d.AbilityIndex >= 0 && d.AbilityIndex < attacker.abilities.Count
                    ? attacker.abilities[d.AbilityIndex]
                    : null;
                int dashLevel = Simulation.BoostLevelAgainst(attacker, owner, d.Params.Level, d.Params.LevelClampDelta,
                    minLevel: d.Params.ClashesAtZeroLevel ? 0 : 1);
                int effCounterLevel = Simulation.BoostLevelAgainst(owner, attacker, counterLevel, clampDelta);
                bool higherDash = (d.Params.Level > 0 || d.Params.ClashesAtZeroLevel) && dashLevel > effCounterLevel;
                dashProtected = counterControlBlocked
                    || higherDash
                    || (dashAb != null && (dashAb.IsCombo || dashAb.DeflectsClashingAttacks(attacker, d)));
                if (!dashProtected)
                {
                    var snap = contactPos;
                    if (Vector2.DistanceSquared(owner.Position, snap) < 56f * 56f)
                    {
                        var back = Simulation.SafeDirection(owner.Position, approachFrom, -Simulation.SafeForward(attacker), out _);
                        snap = owner.Position + back * 64f;
                    }
                    if (sim.Nav != null && sim.Nav.IsLoaded)
                    {
                        sim.Nav.ResolveZoneAndComponent(owner.Position, out byte zone, out ushort comp);
                        snap = sim.SettleOnNav(snap, zone, comp);
                    }
                    attacker.Position = sim.FindClearSpace(attacker, snap);
                    sim.EndDash(attacker, DashEnd.Interrupted);
                }
            }
            bool castProtected = false;
            if (attacker.Casting != null)
            {
                castProtected = counterControlBlocked
                    || attacker.Casting.IsCombo
                    || attacker.Casting.IgnoresStunDuringCast(attacker);
                if (!castProtected)
                    sim.CancelCast(attacker, startCooldown: true);
            }
            if (!counterControlBlocked && !dashProtected && !castProtected)
            {
                attacker.MoveTarget = null;
                if (!sim.IsKnockbackBlocked(attacker, owner))
                    attacker.Knockback = null;
                attacker.ClearBufferedOrders();
            }

            var dir = Simulation.SafeDirection(owner.Position, attacker.Position, owner.Facing, out double dist);
            owner.MoveTarget = null;
            owner.Knockback = null;
            owner.ClearBufferedOrders();
            CounterDirection = dir;
            Simulation.Face(owner, dir, instant: true);
            sim.EmitEvent(owner.Id, SimEventKind.DefenseParried, owner.abilities.IndexOf(this), position: owner.Position);

            if (dist > LeiHengTalents.CapoCounterInstantSlashRange && !owner.IsComboAnchored)
            {
                const float gapStandOff = 72f;
                float travelDist = Math.Max(1f, (float)dist - gapStandOff);
                float speed = LeiHengTalents.CapoCounterGapDashSpeed;
                float dur = Math.Clamp(travelDist / speed + Simulation.TickDt, 0.04f, 0.25f);
                var dp = new DashParams
                {
                    Duration = dur,
                    HitRadius = 0f,
                    ForwardRadius = -1f,
                    CollisionRadius = 0f,
                    Level = 0,
                    NoUnitHits = true,
                    TerrainMode = DashTerrainMode.Slide,
                };
                CounterHitsRemaining = 2;
                CounterStepRemaining = 0f;
                CounterSlashIndex = 0;
                sim.StartDash(owner, this, owner.Position + dir * travelDist, speed, dp);
                if (owner.Dash != null)
                {
                    owner.Dash.TargetUnitId = attacker.Id;
                    owner.Dash.TargetStopDistance = gapStandOff;
                    if (!Simulation.HasBlockingDefense(attacker, owner, counterLevel, dir,
                        isProjectile: false, isUnitTargeted: false, attackLevelClampDelta: clampDelta))
                        sim.ApplyModifier<StunModifier>(attacker, owner, dur + 0.06f, isDirect: true);
                    return true;
                }
            }

            StartCounterSlash1(sim, owner);
            return true;
        }

        void StartCounterSlash1(Simulation sim, Unit caster)
        {
            counterProcTick = sim.Tick;
            RefreshCounterDirection(sim, caster);
            CounterHitsRemaining = 1;
            CounterStepRemaining = LeiHengQ.Of(caster)?.CloseHitInterval ?? 0.22f;
            CounterSlashIndex = 1;
            PerformCounterSlash(sim, caster, slashIndex: 1, stunDuration: LeiHengTalents.CapoCounterStunHit1, isFinal: false);
        }

        void RefreshCounterDirection(Simulation sim, Unit caster)
        {
            if (counterTargetId < 0 || caster == null) return;
            var tracked = sim?.GetUnit(counterTargetId);
            if (tracked == null || !tracked.IsAlive || !tracked.IsTargetable || tracked.IsHiddenByItem) return;
            float maxLeash = LeiHengTalents.CapoCounterTriggerRange + 200f;
            if (Vector2.DistanceSquared(caster.Position, tracked.Position) > maxLeash * maxLeash) return;
            CounterDirection = Simulation.SafeDirection(caster.Position, tracked.Position, CounterDirection, out _);
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (CounterHitsRemaining < 2) return;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster)
                || reason == DashEnd.Stunned || reason == DashEnd.Interrupted)
            {
                CancelCounter();
                return;
            }
            StartCounterSlash1(sim, caster);
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (CounterHitsRemaining <= 0) return false;
            if (IsCounterGapDashing(caster)) return false;
            if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster))
            {
                CancelCounter();
                return false;
            }
            if (CounterHitsRemaining >= 2)
            {
                StartCounterSlash1(sim, caster);
                return true;
            }

            RefreshCounterDirection(sim, caster);
            Simulation.Face(caster, Simulation.SafeForwardOr(CounterDirection, caster.Facing), instant: true);
            CounterStepRemaining -= dt;
            if (CounterStepRemaining > 1e-4f) return true;

            CounterSlashIndex++;
            CounterHitsRemaining--;
            PerformCounterSlash(sim, caster, CounterSlashIndex, stunDuration: LeiHengTalents.CapoCounterStunHit2, isFinal: true);
            bool startedFull = reloadStartedFull;
            CancelCounter();
            TryCompleteReload(sim, caster, startedFull);
            return true;
        }

        void PerformCounterSlash(Simulation sim, Unit caster, int slashIndex, float stunDuration, bool isFinal)
        {
            var dir = Simulation.SafeForwardOr(CounterDirection, caster.Facing);
            CounterDirection = dir;
            Simulation.Face(caster, dir, instant: true);

            var q = LeiHengQ.Of(caster);
            float stepDist = q?.CloseStepDistance ?? 125f;
            float slashRadius = q?.CloseSlashRadius ?? 275f;
            float slashAngle = q?.CloseSlashAngle ?? 200f;
            float closeMult = q?.CloseDamageMultiplier ?? 1.10f;
            float blastBonus = q?.CloseBlastBonusMultiplier ?? 0.25f;
            int burnBase = q?.BurnStacks ?? 2;
            int savageBurn = q?.SavageBurnStacks ?? 4;
            int tremorBase = q?.TremorStacks ?? 1;
            int attackLevel = EffectiveCounterCombatLevel(caster, out int clampDelta);

            LeiHengSlashDashBase.StepForwardMelee(sim, caster, dir, stepDist, directTargetId: counterTargetId, useLivePositions: true);
            var ammo = ConsumeOneRound(sim, caster);
            int abIdx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, abIdx, position: caster.Position,
                secondaryId: LeiHengSlashDashBase.EncodeSlashCue(slashIndex, ammo));

            float rawDmg = AttackPower(caster) * (closeMult + (ammo != LeiHengAmmoKind.None ? blastBonus : 0f));
            int burn = ammo == LeiHengAmmoKind.Savage ? savageBurn : ammo == LeiHengAmmoKind.Tigermark ? burnBase : 0;
            float kbDist = isFinal ? (q?.CloseFinalKnockbackDistance ?? 160f) : (q?.CloseHitKnockbackDistance ?? 100f);
            float kbDur = isFinal ? (q?.CloseFinalKnockbackDuration ?? 0.16f) : (q?.CloseHitKnockbackDuration ?? 0.12f);
            LeiHengSlashDashBase.ExecuteArcSlash(sim, caster, this, dir, slashRadius, slashAngle, rawDmg, attackLevel,
                burn, tremorBase, kbDist, kbDur, stunDuration: stunDuration, clampDelta: clampDelta, directTargetId: counterTargetId, useLivePositions: true);
        }

        protected internal override void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) =>
            LeiHengF.Of(caster)?.NotifySkillCombat(sim, caster, defender);

        void CancelCounter() { CounterHitsRemaining = 0; CounterStepRemaining = 0f; CounterSlashIndex = 0; counterTargetId = -1; reloadStartedFull = false; }

        public void ApplyBurn(Simulation sim, Unit caster, Unit target, int stacks, bool allowFriendly = false, bool isDirect = false)
        {
            if (!sim.IsAuthority || stacks <= 0 || caster == null || target == null || target == caster) return;
            if (sim.IsCounterBlocked(caster, target)) return;
            bool canHit = allowFriendly
                ? (!target.IsComboProtected && !target.IsProtected && sim.CanAffect(caster, target, isDirect: isDirect))
                : sim.CanHitEnemy(caster, target, isDirect: isDirect);
            if (!canHit) return;
            if (!sim.TryClaimSharedPairDebuff(target, caster, Simulation.SharedDebuffTagBurn, out var host)) return;
            bool choke = LeiHengTalents.HasPowderChoke(caster);
            int maxStacks = EffectiveBurnMaxStacks(caster);
            var existing = LeiHengBurnModifier.Of(host);
            if (existing == null)
                host.modifiers.Add(new LeiHengBurnModifier
                {
                    Parent = host, Caster = caster, Stacks = Math.Min(maxStacks, stacks), MaxStacks = maxStacks,
                    DpsPerStack = BurnDpsPerStack, TotalDuration = BurnDuration, Remaining = BurnDuration, PowderChokeActive = choke,
                });
            else
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, maxStacks);
                existing.DpsPerStack = Math.Max(existing.DpsPerStack, BurnDpsPerStack);
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.TotalDuration = BurnDuration;
                existing.Remaining = Math.Max(existing.Remaining, BurnDuration);
                if (choke) existing.PowderChokeActive = true;
            }
        }

        internal void TriggerBladeDeflection(Simulation sim, Unit caster, Vector2 direction, float radius, float angle)
        {
            if (sim == null || caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)
                || !LeiHengTalents.HasBladeDeflection(caster))
                return;
            var dir = Simulation.SafeForwardOr(direction, caster.Facing);
            SlashDeflectDirection = dir;
            SlashDeflectRadius = Math.Max(1f, radius);
            SlashDeflectAngle = Math.Clamp(angle, 1f, 360f);
            SlashDeflectRemaining = LeiHengTalents.BladeDeflectionWindow;
            sim.ReflectProjectilesInArc(caster, dir, SlashDeflectRadius, SlashDeflectAngle, LeiHengTalents.BladeDeflectionMaxLevel);
        }

        bool IProjectileReflector.TryReflectIncomingProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 contact, Vector2 targetPos)
        {
            if (SlashDeflectRemaining <= 1e-4f || owner == null || !owner.IsAlive
                || Simulation.IsEffectivelyStunned(owner) || !LeiHengTalents.HasBladeDeflection(owner))
                return false;
            if (projectile == null || projectile.PendingEnd != null || projectile.Team == owner.Team || projectile.Speed <= 1e-4f)
                return false;
            if (projectile.Params.Level < 0 || (projectile.Params.Level == 0 && !projectile.Params.CollideWithAttacks)
                || projectile.Params.Level > LeiHengTalents.BladeDeflectionMaxLevel)
                return false;
            var dir = Simulation.SafeForwardOr(SlashDeflectDirection, owner.Facing);
            var offset = contact - targetPos;
            float dist = offset.Length();
            if (dist > SlashDeflectRadius + projectile.Params.Radius)
                return false;
            if (SlashDeflectAngle < 360f && dist > projectile.Params.Radius + 1e-4f)
            {
                float minDot = MathF.Cos(SlashDeflectAngle * MathF.PI / 360f);
                if (Vector2.Dot(dir, offset) < dist * minDot - 1e-6f)
                    return false;
            }
            var normal = SlashDeflectAngle < 360f ? dir : (dist > 1e-4f ? offset / dist : dir);
            projectile.Position = contact;
            return sim.ParryProjectile(projectile, owner.Team, normal, owner);
        }

        public void AddTremor(Simulation sim, Unit caster, Unit target, int stacks, bool isDirect = false)
        {
            if (!sim.IsAuthority || stacks <= 0 || !sim.CanHitEnemy(caster, target, isDirect: isDirect)) return;
            if (sim.IsCounterBlocked(caster, target)) return;
            if (!sim.TryClaimSharedPairDebuff(target, caster, Simulation.SharedDebuffTagTremor, out var host)) return;
            if (LeiHengTalents.HasLeiHengRed(caster))
                stacks += LeiHengTalents.Red1BonusTremor;
            bool isScorch = LeiHengTalents.HasTiantuiStarsBlade(caster);
            var addedFlavor = isScorch ? TremorFlavor.Scorch : TremorFlavor.None;

            var existing = TremorModifier.Of(host);
            if (existing == null)
            {
                host.modifiers.Add(new TremorModifier
                {
                    Parent = host, Caster = caster, Stacks = Math.Min(TremorMaxStacks, stacks), MaxStacks = TremorMaxStacks,
                    TotalDuration = TremorDuration, StunPerStack = TremorStunPerStack, Remaining = TremorDuration,
                    Flavors = addedFlavor, ScorchSourceId = isScorch ? caster.Id : -1,
                });
            }
            else
            {
                existing.Caster = caster;
                existing.MaxStacks = Math.Max(existing.MaxStacks, TremorMaxStacks);
                existing.Stacks = Math.Min(existing.MaxStacks, existing.Stacks + stacks);
                existing.TotalDuration = Math.Max(existing.TotalDuration, TremorDuration);
                existing.StunPerStack = Math.Max(existing.StunPerStack, TremorStunPerStack);
                existing.Remaining = Math.Max(existing.Remaining, TremorDuration);
                existing.Flavors |= addedFlavor;
                if (isScorch) existing.ScorchSourceId = caster.Id;
            }
        }

        TremorFlavor ITremorBurstListener.ContributeTremorBurstFlavors(Unit owner) =>
            LeiHengTalents.HasTiantuiStarsBlade(owner) ? TremorFlavor.Scorch : TremorFlavor.None;

        void ITremorBurstListener.OnTremorBurst(Simulation sim, Unit owner, Unit burster, Unit target, int stacks,
            ref TremorFlavor remainingFlavors, bool allowFriendly, bool forceScorch)
        {
            if ((remainingFlavors & TremorFlavor.Scorch) == 0 || !target.IsAlive) return;
            if (!LeiHengTalents.HasTiantuiStarsBlade(owner) && !(forceScorch && owner == burster)) return;
            if (!allowFriendly && !owner.IsSkillOpponent(target)) return;
            if (target == owner) return;
            remainingFlavors &= ~TremorFlavor.Scorch;

            var host = sim.HealthPoolUnit(target);
            int burnStacks = LeiHengBurnModifier.Of(host)?.Stacks ?? 0;
            if (burnStacks > 0 && ScorchDamagePerBurn > 0f)
            {
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.Proc;
                try { sim.ApplyMagicalDamage(owner, target, burnStacks * ScorchDamagePerBurn, isDirect: true); }
                finally { sim.activeDamageSource = prevSource; }
            }
            if (target.IsAlive)
                ApplyBurn(sim, owner, target, LeiHengTalents.ScorchBonusBurnStacks, allowFriendly);

            if (owner != burster)
                sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, owner.abilities.IndexOf(this),
                    position: target.Position, secondaryId: EncodeBurstCue(target.Id, wasScorch: true));
        }

        /// <summary>Detonates Tremor into a stack-scaled stun and resolves all entangled flavors (including Tremor - Scorch).</summary>
        public void TriggerTremorBurst(Simulation sim, Unit caster, Unit target, bool isScorch = false)
        {
            if (!sim.IsAuthority || !sim.CanHitEnemy(caster, target) || sim.IsCounterBlocked(caster, target)) return;
            var host = sim.HealthPoolUnit(target);
            var tremor = TremorModifier.Of(host);
            int burnStacks = LeiHengBurnModifier.Of(host)?.Stacks ?? 0;
            bool hasTremor = tremor != null && tremor.Stacks > 0;
            if (!hasTremor && (!isScorch || burnStacks <= 0)) return;

            float stun = sim.DetonateTremorBurst(caster, target, allowFriendly: false, forceScorch: isScorch,
                maxStunDuration: 1.8f, out bool wasScorch);
            if (stun > 0f || wasScorch)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, caster.abilities.IndexOf(this),
                    position: target.Position, secondaryId: EncodeBurstCue(target.Id, wasScorch));
        }

        internal override void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
        {
            if (!sim.IsAuthority || owner == null || !owner.IsAlive || !(damage > 0f)) return;
            if (sim.activeDamageSource != DamageSourceKind.Ability) return;
            if (target == null || target.Kind == UnitKind.Ward || target.Team == owner.Team) return;
            if (LeiHengShinModifier.Of(owner) is LeiHengShinModifier shin && shin.SkillLifestealPercent > 0f)
                sim.Heal(owner, damage * (shin.SkillLifestealPercent * 0.01f));
        }

        internal void SyncTalents(Simulation sim, Unit caster, int unlockedNodeIndex = -1)
        {
            if (caster == null) return;
            if (!LeiHengTalents.HasCapoIIII(caster))
            {
                CancelCounter();
                sim?.RemoveDefense(caster, this);
            }
            if (!LeiHengTalents.HasBladeDeflection(caster))
                ClearSlashDeflect();
            int maxAmmo = EffectiveMaxAmmo(caster);
            if (unlockedNodeIndex == LeiHengTalents.BiggerWeapons && Ammo > 0)
                Ammo = Math.Min(maxAmmo, Ammo + LeiHengTalents.BiggerWeaponsBonusAmmo);
            else if (Ammo > maxAmmo)
                Ammo = maxAmmo;
            if (sim != null) SyncTalentModifiers(sim, caster);
        }

        internal void SyncTalentModifiers(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null) return;

            bool red1 = LeiHengTalents.HasLeiHengRed(caster);
            bool red2 = LeiHengTalents.HasTiantuiStar(caster);
            bool beastly = LeiHengTalents.HasBeastlyInstinct(caster);
            float shopDiscount = LeiHengTalents.HasTheThumb(caster) ? LeiHengTalents.TheThumbShopDiscountPct : 0f;
            float dmgScale = red1 ? LeiHengTalents.Red1DamageFactor : 1f;
            int lvlBonus = red2 ? (Ammo > 0 ? LeiHengTalents.LoadedLevelBonus : LeiHengTalents.EmptyLevelPenalty) : 0;

            var passive = LeiHengPassiveStatsModifier.Of(caster);
            bool needPassive = MathF.Abs(dmgScale - 1f) > 1e-4f || lvlBonus != 0 || beastly || shopDiscount > 0f;
            if (needPassive)
            {
                if (passive == null)
                {
                    passive = new LeiHengPassiveStatsModifier { Parent = caster, Caster = caster, Remaining = 1f };
                    caster.modifiers.Add(passive);
                }
                passive.OutgoingDamageScale = dmgScale;
                passive.LevelBonus = lvlBonus;
                passive.BeastlyInstinctActive = beastly;
                passive.ShopDiscountPct = shopDiscount;
            }
            else if (passive != null) caster.modifiers.Remove(passive);

            bool wantShin = caster.IsAlive && red1 && RoundsSpentThisRound >= LeiHengTalents.ShinRequiredRoundsSpent;
            var shin = LeiHengShinModifier.Of(caster);
            if (wantShin && shin == null)
                caster.modifiers.Add(new LeiHengShinModifier
                {
                    Parent = caster, Caster = caster, Remaining = 1f,
                    DamageReductionPercent = LeiHengTalents.ShinDamageReductionPct,
                    SkillLifestealPercent = LeiHengTalents.ShinSkillLifestealPct,
                });
            else if (!wantShin && shin != null) caster.modifiers.Remove(shin);

            if (!red2 || !caster.IsAlive) caster.modifiers.RemoveAll(m => m is LeiHengOverheatModifier);
        }

        void ClearSlashDeflect() { SlashDeflectRemaining = SlashDeflectRadius = SlashDeflectAngle = 0f; SlashDeflectDirection = default; }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            SyncTalentModifiers(sim, caster);
            if (caster.Casting == this && LeiHengTalents.HasCapoIIII(caster))
                sim.SyncAbilityDefense(caster, this, EffectiveDefenseLevel(caster), 360f);
            if (SlashDeflectRemaining > 0f)
            {
                if (!caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || !LeiHengTalents.HasBladeDeflection(caster))
                    ClearSlashDeflect();
                else
                {
                    sim.ReflectProjectilesInArc(caster, SlashDeflectDirection, SlashDeflectRadius, SlashDeflectAngle,
                        LeiHengTalents.BladeDeflectionMaxLevel);
                    SlashDeflectRemaining = Math.Max(0f, SlashDeflectRemaining - dt);
                    if (SlashDeflectRemaining <= 1e-4f) ClearSlashDeflect();
                }
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Simulation.IsEffectivelyStunned(caster))
            {
                bool ownDash = IsCounterGapDashing(caster);
                CancelCounter();
                ClearSlashDeflect();
                if (ownDash) sim?.EndDash(caster, DashEnd.Stunned);
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelCounter(); ClearSlashDeflect();
            sim?.RemoveDefense(caster, this);
            SyncTalentModifiers(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            bool ownDash = IsCounterGapDashing(caster);
            CancelCounter(); ClearSlashDeflect();
            if (ownDash) sim?.EndDash(caster, DashEnd.Interrupted);
            sim?.RemoveDefense(caster, this);
            if (caster?.Casting == this) sim?.CancelCast(caster, startCooldown: false);
        }

        internal override void ResetRoundUsage() => ReloadUsedThisRound = false;

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ReloadUsedThisRound = false; RoundsSpentThisRound = 0;
            Ammo = EffectiveMaxAmmo(caster); LoadedKind = LeiHengAmmoKind.Tigermark;
            counterProcTick = -1; counterTargetId = -1;
            if (sim != null && sim.IsAuthority && caster != null)
            {
                caster.modifiers.RemoveAll(m => m is LeiHengShinModifier or LeiHengOverheatModifier);
                SyncTalentModifiers(sim, caster);
            }
        }

        internal override bool HasSnapshotState =>
            Ammo != BaseMaxAmmo || LoadedKind != LeiHengAmmoKind.Tigermark
            || ReloadUsedThisRound || RoundsSpentThisRound != 0
            || CounterHitsRemaining != 0 || CounterStepRemaining != 0f
            || CounterSlashIndex != 0 || CounterDirection != default
            || SlashDeflectRemaining != 0f || SlashDeflectRadius != 0f
            || SlashDeflectAngle != 0f || SlashDeflectDirection != default
            || reloadStartedFull || counterTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(Ammo); w.Write((byte)LoadedKind); w.Write(ReloadUsedThisRound); w.Write(RoundsSpentThisRound);
            w.Write((byte)Math.Clamp(CounterHitsRemaining, 0, 8)); w.Write(CounterStepRemaining);
            w.Write((byte)Math.Clamp(CounterSlashIndex, 0, 8)); w.Write(CounterDirection.X); w.Write(CounterDirection.Y);
            w.Write(SlashDeflectRemaining); w.Write(SlashDeflectRadius); w.Write(SlashDeflectAngle);
            w.Write(SlashDeflectDirection.X); w.Write(SlashDeflectDirection.Y);
            w.Write(reloadStartedFull); w.Write(counterTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            Ammo = r.ReadInt32(); byte rawKind = r.ReadByte();
            ReloadUsedThisRound = r.ReadBoolean(); RoundsSpentThisRound = r.ReadInt32();
            byte counterRem = r.ReadByte(); CounterStepRemaining = r.ReadSingle(); byte counterIdx = r.ReadByte();
            var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
            float deflectRem = r.ReadSingle(), deflectRad = r.ReadSingle(), deflectAng = r.ReadSingle();
            var deflectDir = new Vector2(r.ReadSingle(), r.ReadSingle());
            reloadStartedFull = r.ReadBoolean();
            int cTargetId = r.ReadInt32();
            if (Ammo < 0 || Ammo > 32 || rawKind > (byte)LeiHengAmmoKind.Savage
                || RoundsSpentThisRound < 0 || RoundsSpentThisRound > 1000
                || counterRem > 8 || !(CounterStepRemaining >= 0f && CounterStepRemaining <= 10f)
                || counterIdx > 8 || !Simulation.IsFinite(dir)
                || !(deflectRem >= 0f && deflectRem <= 5f) || !(deflectRad >= 0f && deflectRad <= 2000f)
                || !(deflectAng >= 0f && deflectAng <= 360f) || !Simulation.IsFinite(deflectDir)
                || cTargetId < -1 || (cTargetId >= 0 && sim.GetUnit(cTargetId) == null))
                throw new InvalidDataException("Bad LeiHengD snapshot state.");
            LoadedKind = (LeiHengAmmoKind)rawKind;
            CounterHitsRemaining = counterRem; CounterSlashIndex = counterIdx;
            CounterDirection = dir.LengthSquared() > 1e-6f ? Vector2.Normalize(dir) : default;
            SlashDeflectRemaining = deflectRem; SlashDeflectRadius = deflectRad; SlashDeflectAngle = deflectAng;
            SlashDeflectDirection = deflectDir.LengthSquared() > 1e-6f ? Vector2.Normalize(deflectDir) : default;
            counterProcTick = -1; counterTargetId = cTargetId;
        }

        internal override void ResetSnapshotState()
        {
            Ammo = BaseMaxAmmo; LoadedKind = LeiHengAmmoKind.Tigermark;
            ReloadUsedThisRound = false; RoundsSpentThisRound = 0;
            CancelCounter(); ClearSlashDeflect();
            CounterDirection = default; counterProcTick = -1; counterTargetId = -1;
            reloadStartedFull = false;
        }
    }
}
