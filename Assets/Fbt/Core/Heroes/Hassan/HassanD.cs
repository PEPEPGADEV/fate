using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Hassan D — Presence Concealment («Сокрытие присутствия»).
    /// Passive: standing still for <see cref="StandStealthDelay"/> s enters normal invisibility that lingers for
    /// <see cref="StealthLingerDuration"/> s after moving or casting abilities; optical camouflage near walls;
    /// movement speed bonus while invisible/stealthed; stacking neurotoxin poison (<see cref="ApplyPoison"/>);
    /// heartbeat execution sense; and passive body-mutation stats.
    /// Active (D1): drops the cloak onto the ground, dashes toward cursor, enters normal invisibility for
    /// <see cref="CloakDuration"/> s, and sets Magic Resistance to 0 while uncloaked.
    /// Recast (D2 within <see cref="RecastWindow"/> s): hides inside the dropped cloak with True Invisibility
    /// (<see cref="HassanCloakHideModifier"/>) while leaving an invisible decoy clone (<see cref="CloneHealth"/> HP)
    /// running forward. While hidden in the cloak (or returned near it after <see cref="RecastWindow"/> s),
    /// <see cref="HassanQ"/> becomes a 360° dirk fan and <see cref="HassanW"/> gains +<see cref="CloakEmpowerWRangeBonus"/> range;
    /// casting Q/W, moving out of cloak-hide, or letting <see cref="CloakDuration"/> s expire reclaims the cloak.
    /// </summary>
    public sealed class HassanD : Ability, IPassiveStatsAbility, IBasicAttackOverride
    {
        public const string Name = "hassan_d_passive";
        const float BaseBasicAttackRange = 210f;
        const float BasicAttackPointSeconds = 0.24f;
        public const float ShaytanClawPoisonMult = 0.80f;
        const float MoveDetectDistSq = 2.25f;
        const float WallCamoHysteresisMargin = 35f;

        // KV-backed tuning
        public float StandStealthDelay { get; private set; } = 1.5f;
        public float StealthLingerDuration { get; private set; } = 2.0f;
        public float StealthCastCost { get; private set; } = 0.5f;
        public float StealthCastRegenDelay { get; private set; } = 0.35f;
        public float StealthDisruptDamage { get; private set; } = 50f;
        public float StealthDisruptDuration { get; private set; } = 3.0f;
        public float DashDistance { get; private set; } = 320f;
        public float DashDuration { get; private set; } = 0.22f;
        public float InvulnerabilityDuration { get; private set; } = 1.0f;
        public float CloakDuration { get; private set; } = 6.0f;
        public float RecastWindow { get; private set; } = 1.0f;
        public float CloakEmpowerRadius { get; private set; } = 180f;
        public float CloakEmpowerWRangeBonus { get; private set; } = 500f;
        public float CloneHealth { get; private set; } = 300f;
        public float CloneMoveDistance { get; private set; } = 2400f;
        public float WallSearchRadius { get; private set; } = 160f;
        public float StealthMoveSpeedPct { get; private set; } = 15f;
        public float ShadowBonusPoisonPct { get; private set; } = 30f;
        public float PoisonDecayDelay { get; private set; } = 4.5f;
        public float PoisonDecayPerSec { get; private set; } = 110f;
        public float PoisonTickDps { get; private set; } = 5f;
        public float HeartbeatSenseRadius { get; private set; } = 1600f;

        // Linked recast ability
        public HassanDRecast Recast { get; internal set; }

        // Snapshot-serialized runtime state
        public float StandStillElapsed { get; private set; }
        public bool PassiveStealthActive { get; private set; }
        public float PassiveStealthLinger { get; private set; }
        public float PassiveRegenPause { get; private set; }
        public float StealthDisruptedRemaining { get; private set; }
        public bool NearWall { get; private set; }
        bool empoweredCastLatched;

        public bool CloakDropped { get; private set; }
        public Vector2 CloakPosition { get; private set; }
        public Vector2 CloakFacing { get; private set; } = Vector2.UnitX;
        public float CloakRemaining { get; private set; }
        public float CloakElapsed { get; private set; }
        public bool RecastOpen { get; internal set; }
        public float RecastRemaining { get; internal set; }
        public bool HidingInCloak { get; private set; }
        public float ActiveInvisRemaining { get; private set; }
        public int CloneUnitId { get; private set; } = -1;
        public float CloneRemaining { get; private set; }

        bool hasLastStepPos;
        Vector2 lastStepPos;

        public override bool AimOnHudClick => true;
        public override float RangeHint => DashDistance;
        public override bool IsDefensiveAbility(Unit caster) => true;
        internal override bool HasActiveForm => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool CancelsDashOnCast(Unit caster) => true;

        /// <summary>True when Hassan is currently concealed by passive optical camouflage, active D optical camouflage, or cloak hide.</summary>
        public bool IsCloaked => PassiveStealthActive || ActiveInvisRemaining > 0f || HidingInCloak;

        internal override bool HasSnapshotState =>
            StandStillElapsed > 0f
            || PassiveStealthActive
            || PassiveStealthLinger > 0f
            || PassiveRegenPause > 0f
            || StealthDisruptedRemaining > 0f
            || NearWall
            || empoweredCastLatched
            || CloakDropped
            || RecastOpen
            || HidingInCloak
            || ActiveInvisRemaining > 0f
            || CloneUnitId >= 0
            || hasLastStepPos;

        public static HassanD FromData() => new HassanD
        {
            CastTime = HeroData.Value(Name, "custom_cast_time", 0.0f),
            Cooldown = HeroData.Value(Name, "custom_cooldown", 18.0f),
            StandStealthDelay = HeroData.Value(Name, "stand_stealth_delay", 1.5f),
            StealthLingerDuration = HeroData.Value(Name, "stealth_linger_duration", 2.0f),
            StealthCastCost = HeroData.Value(Name, "stealth_cast_cost", 0.5f),
            StealthCastRegenDelay = HeroData.Value(Name, "stealth_cast_regen_delay", 0.35f),
            StealthDisruptDamage = HeroData.Value(Name, "stealth_disrupt_damage", 50f),
            StealthDisruptDuration = HeroData.Value(Name, "stealth_disrupt_duration", 3.0f),
            DashDistance = HeroData.Value(Name, "dash_distance", 320f),
            DashDuration = HeroData.Value(Name, "dash_duration", 0.22f),
            InvulnerabilityDuration = HeroData.Value(Name, "invulnerability_duration", 1.0f),
            CloakDuration = HeroData.Value(Name, "cloak_duration", 6.0f),
            RecastWindow = HeroData.Value(Name, "recast_window", 1.0f),
            CloakEmpowerRadius = HeroData.Value(Name, "cloak_empower_radius", 180f),
            CloakEmpowerWRangeBonus = HeroData.Value(Name, "cloak_empower_w_range_bonus", 500f),
            CloneHealth = HeroData.Value(Name, "clone_health", 300f),
            CloneMoveDistance = HeroData.Value(Name, "clone_move_distance", 2400f),
            WallSearchRadius = HeroData.Value(Name, "wall_search_radius", 160f),
            StealthMoveSpeedPct = HeroData.Value(Name, "stealth_ms_pct", 15f),
            ShadowBonusPoisonPct = HeroData.Value(Name, "shadow_bonus_poison_pct", 30f),
            PoisonDecayDelay = HeroData.Value(Name, "poison_decay_delay", 4.5f),
            PoisonDecayPerSec = HeroData.Value(Name, "poison_decay_per_sec", 110f),
            PoisonTickDps = HeroData.Value(Name, "poison_tick_dps", 5f),
            HeartbeatSenseRadius = HeroData.Value(Name, "heartbeat_sense_radius", 1600f),
        };

        public static HassanD Of(Unit u) => u?.FindAbility<HassanD>();

        public static HassanForm CurrentForm(Unit u)
        {
            if (u == null) return HassanForm.Uncloaked;
            if ((HassanE.Of(u) is HassanE he && he.IsShaytanModelActive(u))
                || (HassanR.Of(u) is HassanR hr && hr.IsShaytanFormActive(u))
                || (HassanCombo.Of(u) is HassanCombo hc && hc.Stage == HassanComboStage.Finale))
                return HassanForm.Shaytan;

            var hd = Of(u);
            if (hd != null && hd.CloakDropped)
                return HassanForm.Uncloaked;

            return HassanForm.Cloaked;
        }

        public bool IsStealthed(Unit owner) =>
            owner != null && (owner.IsInvisible || owner.IsCamouflaged);

        /// <summary>
        /// True while Hassan is hidden inside his dropped cloak, OR has returned within
        /// <see cref="CloakEmpowerRadius"/> of the dropped cloak after <see cref="RecastWindow"/> s has elapsed.
        /// </summary>
        public bool IsCloakEmpowered(Unit owner)
        {
            if (owner == null || !owner.IsAlive || !CloakDropped || CloakRemaining <= 0f)
                return false;
            if (HidingInCloak || empoweredCastLatched)
                return true;
            if (CloakElapsed >= RecastWindow)
            {
                float r = CloakEmpowerRadius;
                return Vector2.DistanceSquared(owner.Position, CloakPosition) <= r * r;
            }
            return false;
        }

        /// <summary>
        /// True when <see cref="HassanQ"/> should fire the 360° cloak fan instead of a directional throw or
        /// <see cref="HassanE"/> LVL 2 Transplant shotgun. While Cursed Transplant is active (and Hassan is not
        /// actively hidden inside the cloak via D2), the ground cloak shed at his feet never hijacks his LVL 2 shotgun.
        /// </summary>
        public bool IsCloakEmpoweredForQ(Unit owner)
        {
            if (!IsCloakEmpowered(owner))
                return false;
            if (HidingInCloak)
                return true;
            if (HassanE.Of(owner) is HassanE he && he.IsTransplantActive)
                return false;
            return true;
        }

        public float EffectiveStandStealthDelay(Unit owner) =>
            Math.Max(0.25f, StandStealthDelay
                - (HassanTalents.Has(owner, HassanTalents.DesertVeil) ? HassanTalents.DesertVeilDelayReduction : 0f));

        public float EffectiveStealthLingerDuration(Unit owner) =>
            StealthLingerDuration
            + (HassanTalents.Has(owner, HassanTalents.DesertVeil) ? HassanTalents.DesertVeilLingerBonus : 0f);

        public float EffectiveRecastWindow(Unit owner) =>
            RecastWindow
            + (HassanTalents.Has(owner, HassanTalents.PhantomCloak) ? HassanTalents.PhantomCloakRecastWindowBonus : 0f);

        public float EffectiveCloneHealth(Unit owner) =>
            HassanTalents.Has(owner, HassanTalents.PhantomCloak)
                ? Math.Max(CloneHealth, HassanTalents.PhantomCloakCloneHealth)
                : CloneHealth;

        protected internal override Ability ActiveForm(Simulation sim, Unit caster) =>
            CloakDropped && RecastOpen && RecastRemaining > 0f && Recast != null ? Recast : this;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (CloakDropped && RecastOpen && RecastRemaining > 0f)
            {
                float win = Math.Max(0.05f, EffectiveRecastWindow(caster));
                remainingSeconds = RecastRemaining;
                return Math.Clamp(RecastRemaining / win, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.IsRooted;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive || caster.IsRooted) return;

            HassanW.ClearPerchModifier(caster);
            DismissClone(sim);
            RemoveCloakHideModifier(caster);

            Vector2 origin = caster.Position;
            Vector2 dir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out double rawDistD);
            float rawDist = (float)rawDistD;
            float dist = rawDist > 1e-3f ? Math.Clamp(rawDist, Math.Min(120f, DashDistance), DashDistance) : DashDistance;
            float dur = Math.Max(0.05f, DashDuration);
            float speed = dist / dur;

            CloakDropped = true;
            CloakPosition = origin;
            CloakFacing = dir;
            CloakRemaining = CloakDuration;
            CloakElapsed = 0f;
            RecastOpen = true;
            RecastRemaining = EffectiveRecastWindow(caster);
            HidingInCloak = false;
            empoweredCastLatched = false;
            StealthDisruptedRemaining = 0f;
            ActiveInvisRemaining = CloakDuration;
            StandStillElapsed = 0f;

            var dp = DashParams.Default(caster.HullRadius);
            dp.Level = 0;
            dp.NoUnitHits = true;
            dp.TerrainMode = DashTerrainMode.Slide;
            dp.Duration = dur + Simulation.TickDt;

            Simulation.Face(caster, dir, instant: true);
            sim.StartDash(caster, this, origin + dir * dist, speed, dp);

            if (sim.IsAuthority && InvulnerabilityDuration > 0f)
            {
                var invuln = sim.ApplyModifier<HassanCloakInvulnModifier>(caster, caster, InvulnerabilityDuration, isDirect: true, bypassInvulnerability: true);
                if (invuln != null) invuln.TotalDuration = InvulnerabilityDuration;
            }

            EmitCue(sim, caster, HassanCues.DropCloak, origin);
        }

        /// <summary>
        /// Drops Hassan's cloak onto the ground at his current position whenever a skill or form shift
        /// transitions him out of <see cref="HassanForm.Cloaked"/> into a cloakless form (e.g. <see cref="HassanE"/>
        /// Cursed Transplant or <see cref="HassanR"/> Zabaniya unwrap).
        /// Produces the exact same fully functional ground cloak as active D (6 s duration, 1 s D2 hide-in-cloak recast,
        /// W cloak-dive free Q fan, Q/W empowerment near cloak, 0% MR while uncloaked) without triggering D's dash,
        /// invulnerability, active invisibility, or D cooldown.
        /// </summary>
        internal void DropCloakOnFormShift(Simulation sim, Unit caster)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            if (CloakDropped) return;

            DismissClone(sim);
            RemoveCloakHideModifier(caster);

            Vector2 origin = caster.Position;
            Vector2 dir = Simulation.SafeForward(caster);

            CloakDropped = true;
            CloakPosition = origin;
            CloakFacing = dir;
            CloakRemaining = CloakDuration;
            CloakElapsed = 0f;
            RecastOpen = true;
            RecastRemaining = EffectiveRecastWindow(caster);
            HidingInCloak = false;
            empoweredCastLatched = false;

            EmitCue(sim, caster, HassanCues.FormDropCloak, origin);
        }

        internal void ExecuteHideInCloak(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || !CloakDropped || !RecastOpen || RecastRemaining <= 0f)
                return;

            Vector2 cloneOrigin = caster.Position;
            Vector2 cloneDir = caster.MoveTarget.HasValue
                ? Simulation.SafeDirection(cloneOrigin, caster.MoveTarget.Value, Simulation.SafeForward(caster), out _)
                : (caster.Dash != null
                    ? Simulation.SafeDirection(cloneOrigin, caster.Dash.Destination, Simulation.SafeForward(caster), out _)
                    : Simulation.SafeForward(caster));

            // Stop any D1 dash and clear movement orders so Hassan stays tucked inside the cloak until moving.
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            caster.MoveTarget = null;

            float remaining = Math.Max(Simulation.TickDt, CloakRemaining);

            // Spawn invisible decoy clone continuing forward from Hassan's pre-hide position.
            DismissClone(sim);
            if (sim.IsAuthority)
            {
                float cloneHp = EffectiveCloneHealth(caster);
                float cloneSpeed = MathF.Max(caster.MoveSpeed, caster.CurrentMoveSpeed);
                var decoy = sim.SpawnOrReuseCompanion(caster, UnitKind.Decoy, Loadouts.HeroDecoy, cloneHp, cloneSpeed);
                if (decoy != null)
                {
                    decoy.BaseMaxHealth = cloneHp;
                    decoy.MaxHealth = cloneHp;
                    decoy.Health = cloneHp;
                    decoy.MoveSpeed = cloneSpeed;
                    decoy.Position = cloneOrigin;
                    Simulation.Face(decoy, cloneDir, instant: true);

                    decoy.modifiers.RemoveAll(m => m is InvisibleModifier || m is HassanWindCloakModifier);
                    decoy.modifiers.Add(new HassanWindCloakModifier
                    {
                        Parent = decoy,
                        Caster = caster,
                        Remaining = remaining,
                        TotalDuration = remaining,
                        BreakOnDamage = false,
                    });

                    Vector2 rawDest = cloneOrigin + cloneDir * CloneMoveDistance;
                    Vector2 dest = ResolveCloneRunDest(sim, cloneOrigin, cloneDir, rawDest);
                    sim.IssueMove(decoy, dest);

                    CloneUnitId = decoy.Id;
                    CloneRemaining = remaining;
                }
            }

            // Teleport Hassan into the dropped cloak and apply True Invisibility.
            caster.SnapPosition(CloakPosition, sim.Tick);
            lastStepPos = CloakPosition;
            hasLastStepPos = true;
            RecastOpen = false;
            RecastRemaining = 0f;
            HidingInCloak = true;

            if (sim.IsAuthority)
            {
                var hide = sim.ApplyModifier<HassanCloakHideModifier>(caster, caster, remaining, isDirect: true, bypassInvulnerability: true);
                if (hide != null) hide.TotalDuration = remaining;
            }

            EmitCue(sim, caster, HassanCues.HideInCloak, CloakPosition);
        }

        static Vector2 ResolveCloneRunDest(Simulation sim, Vector2 origin, Vector2 dir, Vector2 rawDest)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded) return rawDest;
            if (nav.TraceDashSegment(origin, rawDest, out Vector2 hit))
                return rawDest;
            if (Vector2.DistanceSquared(origin, hit) > 64f * 64f)
                return hit;
            return sim.ClampBlink(origin, rawDest);
        }

        public void EnterStealth(Simulation sim, Unit owner)
        {
            if (owner == null || !owner.IsAlive) return;
            if (CurrentForm(owner) == HassanForm.Shaytan) return;
            if (StealthDisruptedRemaining > 0f) return;

            bool wasVisible = !PassiveStealthActive && ActiveInvisRemaining <= 0f && !HidingInCloak;
            PassiveStealthActive = true;
            PassiveStealthLinger = EffectiveStealthLingerDuration(owner);
            PassiveRegenPause = 0f;
            StandStillElapsed = EffectiveStandStealthDelay(owner);
            if (wasVisible)
                EmitCue(sim, owner, HassanCues.EnterStealth, owner.Position);
        }

        /// <summary>
        /// Grants guaranteed combat optical camouflage for <paramref name="duration"/> seconds even in open streets
        /// or while <see cref="HassanForm.Shaytan"/> is active (e.g. <see cref="HassanR"/> execute reward or
        /// <see cref="HassanTalents.WallShadow"/> wall-rebound landing).
        /// </summary>
        public void GrantCombatCamouflage(Simulation sim, Unit owner, float duration)
        {
            if (owner == null || !owner.IsAlive || !(duration > 0f)) return;

            bool wasVisible = !GrantsCamouflage(owner) && !GrantsPersistentInvisibility(owner) && !HassanT.IsOwnerInCloud(owner);
            StealthDisruptedRemaining = 0f;
            ActiveInvisRemaining = Math.Max(ActiveInvisRemaining, duration);
            if (CurrentForm(owner) != HassanForm.Shaytan && !owner.ArePassivesDisabled)
            {
                PassiveStealthActive = true;
                PassiveStealthLinger = Math.Max(PassiveStealthLinger, EffectiveStealthLingerDuration(owner));
                PassiveRegenPause = 0f;
                StandStillElapsed = EffectiveStandStealthDelay(owner);
            }
            if (wasVisible)
                EmitCue(sim, owner, HassanCues.EnterStealth, owner.Position);
        }

        /// <summary>
        /// Resets standing stealth buildup without double-deducting cast cost (cast cost is deducted once in
        /// <see cref="DeductStealthForAction"/>).
        /// </summary>
        public void BreakStealth(Simulation sim, Unit owner)
        {
            StandStillElapsed = 0f;
            PassiveRegenPause = Math.Max(PassiveRegenPause, StealthCastRegenDelay);
        }

        internal void ClearStealthDisruption() => StealthDisruptedRemaining = 0f;

        /// <summary>
        /// Deducts <see cref="StealthCastCost"/> (0.5 s) from active/passive invisibility timers on an ability cast
        /// or basic attack so Hassan can pace throws from stealth while rapid casts/movement still deplete the gauge.
        /// </summary>
        internal void DeductStealthForAction(Simulation sim, Unit owner)
        {
            StandStillElapsed = 0f;
            PassiveRegenPause = Math.Max(PassiveRegenPause, StealthCastRegenDelay);

            if (PassiveStealthActive)
            {
                PassiveStealthLinger = Math.Max(0f, PassiveStealthLinger - StealthCastCost);
                if (PassiveStealthLinger <= Simulation.Epsilon)
                {
                    PassiveStealthActive = false;
                    PassiveStealthLinger = 0f;
                    if (ActiveInvisRemaining <= 0f && !HidingInCloak && owner != null)
                        EmitCue(sim, owner, HassanCues.BreakStealth, owner.Position);
                }
            }

            if (ActiveInvisRemaining > 0f)
            {
                ActiveInvisRemaining = Math.Max(0f, ActiveInvisRemaining - StealthCastCost);
                if (ActiveInvisRemaining <= Simulation.Epsilon)
                {
                    ActiveInvisRemaining = 0f;
                    if (!PassiveStealthActive && !HidingInCloak && owner != null)
                        EmitCue(sim, owner, HassanCues.BreakStealth, owner.Position);
                }
            }
        }

        /// <summary>
        /// Called when Hassan fires empowered Q/W from or beside his dropped cloak:
        /// immediately exits true invisibility, removes the ground cloak, and puts the cloak back on.
        /// </summary>
        public void ConsumeCloakEmpowerment(Simulation sim, Unit owner)
        {
            if (owner == null || !CloakDropped) return;
            bool wasHiding = HidingInCloak;
            RemoveCloakHideModifier(owner);
            HidingInCloak = false;
            empoweredCastLatched = false;
            CloakDropped = false;
            CloakRemaining = 0f;
            CloakElapsed = 0f;
            RecastOpen = false;
            RecastRemaining = 0f;
            ActiveInvisRemaining = 0f;
            if (wasHiding)
            {
                PassiveStealthActive = false;
                PassiveStealthLinger = 0f;
                PassiveRegenPause = 0f;
                StandStillElapsed = 0f;
            }
            if (CurrentForm(owner) == HassanForm.Cloaked)
                EmitCue(sim, owner, HassanCues.ReclaimCloak, owner.Position);
        }

        void ReclaimCloak(Simulation sim, Unit owner, bool clearInvis)
        {
            if (owner == null) return;
            RemoveCloakHideModifier(owner);
            bool hadCloak = CloakDropped;
            HidingInCloak = false;
            empoweredCastLatched = false;
            CloakDropped = false;
            CloakRemaining = 0f;
            CloakElapsed = 0f;
            RecastOpen = false;
            RecastRemaining = 0f;
            if (clearInvis)
            {
                ActiveInvisRemaining = 0f;
                PassiveStealthActive = false;
                PassiveStealthLinger = 0f;
                PassiveRegenPause = 0f;
                StandStillElapsed = 0f;
            }
            if (hadCloak && CurrentForm(owner) == HassanForm.Cloaked)
                EmitCue(sim, owner, HassanCues.ReclaimCloak, owner.Position);
        }

        static void RemoveCloakHideModifier(Unit owner)
        {
            if (owner == null) return;
            for (int i = owner.modifiers.Count - 1; i >= 0; i--)
                if (owner.modifiers[i] is HassanCloakHideModifier)
                    owner.modifiers.RemoveAt(i);
        }

        static void RemoveCloakInvulnModifier(Unit owner)
        {
            if (owner == null) return;
            for (int i = owner.modifiers.Count - 1; i >= 0; i--)
                if (owner.modifiers[i] is HassanCloakInvulnModifier)
                    owner.modifiers.RemoveAt(i);
        }

        void DismissClone(Simulation sim)
        {
            if (sim != null && sim.IsAuthority && CloneUnitId >= 0
                && sim.GetUnit(CloneUnitId) is Unit decoy
                && decoy.Kind == UnitKind.Decoy && decoy.Loadout == Loadouts.HeroDecoy)
            {
                decoy.MoveTarget = null;
                decoy.Health = 0f;
            }
            CloneUnitId = -1;
            CloneRemaining = 0f;
        }

        void TriggerDecoyPoisonBurst(Simulation sim, Unit owner, Vector2 burstOrigin)
        {
            if (sim == null || owner == null) return;
            EmitCue(sim, owner, HassanCues.DecoyPoisonBurst, burstOrigin);
            if (!sim.IsAuthority) return;

            int selfIdx = owner.abilities.IndexOf(this);
            using (sim.Acting(owner, selfIdx))
            {
                int lvl = Simulation.BoostCombatLevel(owner, 1, out int clampDelta);
                float rawDmg = HassanTalents.PhantomCloakBurstAgiMult * owner.Agility;
                float rawPoison = HassanTalents.PhantomCloakBurstPoisonAgiMult * owner.Agility;

                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (enemy == null || !enemy.IsAlive) continue;
                    if (enemy.Kind == UnitKind.Ward) continue;
                    if (enemy.Kind == UnitKind.Objective && enemy.Loadout != Loadouts.KnifeTrap) continue;
                    if (enemy.Kind == UnitKind.Master && enemy.MasterState != MasterState.Active) continue;
                    if (!sim.CanHitEnemy(owner, enemy, isDirect: false)) continue;

                    Vector2 toEnemy = enemy.Position - burstOrigin;
                    float dist = toEnemy.Length();
                    if (dist > HassanTalents.PhantomCloakBurstRadius + enemy.HullRadius)
                        continue;

                    Vector2 radialDir = dist > 1e-3f ? toEnemy / dist : Simulation.SafeForward(owner);
                    float est = sim.EstimateHitDamage(owner, enemy, rawDmg, magical: true);
                    var def = sim.ResolveDefense(enemy, lvl, radialDir, burstOrigin, canParry: false, out _,
                        blockedDamage: est, attackerAbility: this, attacker: owner, attackLevelClampDelta: clampDelta);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        continue;

                    sim.ApplyMagicalDamage(owner, enemy, rawDmg, isDirect: false, breaksInvisibility: false);
                    if (sim.WasHitIntercepted(owner, enemy) || !enemy.IsAlive)
                        continue;

                    ApplyPoison(sim, owner, enemy, rawPoison, stacks: HassanTalents.PhantomCloakBurstPoisonStacks);
                }
            }
        }

        public static void ApplyPoison(Simulation sim, Unit caster, Unit target, float rawPoisonAmount, int stacks = 1)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !target.IsAlive || !(rawPoisonAmount > 0f))
                return;
            if (target.Kind == UnitKind.Ward || target.Kind == UnitKind.Objective)
                return;
            if (!sim.CanAffect(caster, target, isDirect: false))
                return;

            float scaled = rawPoisonAmount;
            if (HassanTalents.Has(caster, HassanTalents.VirulentBlade))
                scaled *= HassanTalents.VirulentBladePoisonMult;

            var hd = Of(caster);
            float delay = (hd?.PoisonDecayDelay ?? 4.5f)
                + (HassanTalents.Has(caster, HassanTalents.VirulentBlade) ? HassanTalents.VirulentBladeDecayDelayBonus : 0f);
            float decay = hd?.PoisonDecayPerSec ?? 110f;
            float dps = hd?.PoisonTickDps ?? 5f;
            float sense = (hd?.HeartbeatSenseRadius ?? 1600f)
                + (HassanTalents.Has(caster, HassanTalents.ArteryPulse) ? HassanTalents.ArteryPulseSenseRadiusBonus : 0f);

            int addStacks = Math.Max(0, stacks);
            var pm = HassanPoisonModifier.Of(target);
            if (pm == null)
            {
                pm = sim.ApplyModifier<HassanPoisonModifier>(target, caster, 999f, isDirect: true);
                if (pm == null) return;
                pm.TickTimer = HassanPoisonModifier.TickInterval;
                pm.Stacks = Math.Clamp(Math.Max(1, addStacks), 1, HassanPoisonModifier.MaxStacks);
            }
            else
            {
                pm.Caster = caster;
                pm.Remaining = 999f;
                pm.Stacks = Math.Clamp(pm.Stacks + addStacks, 1, HassanPoisonModifier.MaxStacks);
            }

            pm.PoisonedHp = Math.Clamp(pm.PoisonedHp + scaled, 0f, target.Health);
            pm.TotalDecayDelay = delay;
            pm.DecayDelayRemaining = Math.Max(pm.DecayDelayRemaining, delay);
            pm.DecayPerSecond = decay;
            pm.TickDps = dps;
            pm.SenseRadius = sense;
        }

        /// <summary>
        /// Carves <paramref name="carvePct"/>% of <paramref name="target"/>'s accumulated <see cref="HassanPoisonModifier"/>
        /// into immediate lethal pure damage and heals <paramref name="caster"/> for the carved amount, refreshing
        /// the remaining poison decay delay (or cleanly removing the modifier if exhausted).
        /// Must be invoked inside an active <see cref="Simulation.Acting(Unit, int)"/> scope for the striking ability.
        /// </summary>
        internal static float CarvePoison(Simulation sim, Unit caster, Unit target, float carvePct)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null || !target.IsAlive || !(carvePct > 0f))
                return 0f;
            if (!sim.CanAffect(caster, target, isDirect: true))
                return 0f;

            var pm = HassanPoisonModifier.Of(target);
            float avail = pm != null ? pm.EffectivePoisonedHp : 0f;
            if (avail <= 0.5f)
                return 0f;

            float carved = Math.Clamp(avail * (carvePct * 0.01f), 0f, avail);
            if (!(carved > 0f))
                return 0f;

            sim.ApplyDamage(caster, target, carved, isDirect: true);
            if (sim.WasHitIntercepted(caster, target))
                return 0f;

            if (target.IsAlive)
            {
                pm.PoisonedHp = Math.Min(Math.Max(0f, avail - carved), target.Health);
                if (pm.PoisonedHp <= 0.5f)
                {
                    pm.PoisonedHp = 0f;
                    pm.Stacks = 0;
                    pm.Remaining = 0f;
                    target.modifiers.Remove(pm);
                }
                else
                {
                    pm.DecayDelayRemaining = Math.Max(pm.DecayDelayRemaining, pm.TotalDecayDelay);
                }
            }

            if (caster.IsAlive)
                sim.Heal(caster, carved);

            return carved;
        }

        internal static bool IsNearWall(Simulation sim, Vector2 pos, float radius)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded || !(radius > 0f)) return false;

            byte zone = nav.ZoneId(pos.X, pos.Y);
            if (nav.TryFindBuildingAtOrNear(pos, radius, out var bld)
                && (zone == MapNavGrid.ZoneOutside || bld.Zone == zone))
                return true;

            // Match solid tall walls (buildings, stone walls, mansion walls, arena pillars) while strictly
            // excluding street props (NavDashPassable), trees (NavTree), low obstacles, water, and open map edges.
            const int RayCount = 12;
            float innerR = radius * 0.55f;
            for (int i = 0; i < RayCount; i++)
            {
                float a = i * (MathF.PI * 2f / RayCount);
                float cx = MathF.Cos(a);
                float sy = MathF.Sin(a);
                if (nav.IsSolidWallAt(pos.X + cx * innerR, pos.Y + sy * innerR)
                    || nav.IsSolidWallAt(pos.X + cx * radius, pos.Y + sy * radius))
                    return true;
            }
            return false;
        }

        internal override void StepAbility(Simulation sim, Unit owner, float dt, float cdDt)
        {
            if (owner == null || !owner.IsAlive) return;

            bool moved = hasLastStepPos && Vector2.DistanceSquared(owner.Position, lastStepPos) > MoveDetectDistSq;
            lastStepPos = owner.Position;
            hasLastStepPos = true;

            // 1. Step decoy clone lifetime & enemy-destruction poison burst.
            if (CloneUnitId >= 0)
            {
                var decoy = sim.GetUnit(CloneUnitId);
                if (decoy != null && !decoy.IsAlive)
                {
                    if (HassanTalents.Has(owner, HassanTalents.PhantomCloak))
                        TriggerDecoyPoisonBurst(sim, owner, decoy.Position);
                    DismissClone(sim);
                }
                else
                {
                    CloneRemaining = Math.Max(0f, CloneRemaining - dt);
                    if (decoy == null || CloneRemaining <= 0f)
                        DismissClone(sim);
                }
            }

            // 2. Step active D invisibility timer.
            if (ActiveInvisRemaining > 0f)
            {
                ActiveInvisRemaining = Math.Max(0f, ActiveInvisRemaining - dt);
                if (ActiveInvisRemaining <= 0f && !PassiveStealthActive && !HidingInCloak)
                    EmitCue(sim, owner, HassanCues.BreakStealth, owner.Position);
            }

            // 3. Step dropped cloak, D2 recast window, and cloak-hide exit on move/control.
            if (CloakDropped)
            {
                CloakElapsed += dt;
                CloakRemaining -= dt;

                if (RecastOpen)
                {
                    RecastRemaining = Math.Max(0f, RecastRemaining - dt);
                    if (RecastRemaining <= 0f)
                        RecastOpen = false;
                }

                if (HidingInCloak)
                {
                    bool wantsToMove = owner.MoveTarget.HasValue
                        || moved
                        || owner.Knockback != null
                        || owner.IsStunned
                        || (owner.Dash != null);
                    if (wantsToMove)
                    {
                        ReclaimCloak(sim, owner, clearInvis: true);
                    }
                    else if (CloakRemaining <= 0f)
                    {
                        ReclaimCloak(sim, owner, clearInvis: true);
                    }
                }
                else if (CloakRemaining <= 0f)
                {
                    // Don't expire the cloak out from under an in-flight W cloak dive on its arrival tick.
                    var hw = HassanW.Of(owner);
                    if (hw != null && hw.IsDivingToCloak && owner.Dash != null)
                        CloakRemaining = Simulation.TickDt;
                    else
                        ReclaimCloak(sim, owner, clearInvis: false);
                }
            }

            if (empoweredCastLatched && (owner.Casting == null || !(owner.Casting is HassanQ || owner.Casting is HassanW)))
                empoweredCastLatched = false;

            if (StealthDisruptedRemaining > 0f)
                StealthDisruptedRemaining = Math.Max(0f, StealthDisruptedRemaining - dt);

            // 4. Solid-wall proximity tracker with 35 u hysteresis (gates passive optical-camouflage buildup & recharge;
            //    standing near a wall alone does NOT conceal Hassan until StandStealthDelay has elapsed).
            bool shaytan = CurrentForm(owner) == HassanForm.Shaytan;
            float wallCheckRadius = NearWall ? WallSearchRadius + WallCamoHysteresisMargin : WallSearchRadius;
            bool nearSolidWall = !owner.ArePassivesDisabled && !shaytan && IsNearWall(sim, owner.Position, wallCheckRadius);
            NearWall = nearSolidWall;

            // 5. Passive wall-only optical-camouflage gauge:
            //    - Visible: stand still 1.5 s NEXT TO A SOLID WALL (when not disrupted by >50 non-DoT damage)
            //      -> enters optical camouflage with full 2.0 s gauge. Standing in open ground never enters camouflage.
            //    - Camouflaged: stays active indefinitely while walking or standing beside buildings/walls (and recharges 1:1
            //      after cast pauses); drains 1:1 ONLY when moving/standing away from buildings/walls; casting deducts 0.5 s.
            if (PassiveRegenPause > 0f)
                PassiveRegenPause = Math.Max(0f, PassiveRegenPause - dt);

            if (owner.ArePassivesDisabled || shaytan || StealthDisruptedRemaining > 0f)
            {
                PassiveStealthActive = false;
                PassiveStealthLinger = 0f;
                PassiveRegenPause = 0f;
                StandStillElapsed = 0f;
                return;
            }

            bool isMoving = moved
                || owner.MoveTarget.HasValue
                || owner.Dash != null
                || owner.Knockback != null;
            bool isActing = owner.Casting != null || owner.AttackSwingRemaining > 0f;

            float delay = EffectiveStandStealthDelay(owner);
            float maxLinger = EffectiveStealthLingerDuration(owner);
            if (PassiveStealthActive)
            {
                if (!nearSolidWall)
                {
                    StandStillElapsed = 0f;
                    PassiveStealthLinger -= dt;
                    if (PassiveStealthLinger <= Simulation.Epsilon)
                    {
                        PassiveStealthActive = false;
                        PassiveStealthLinger = 0f;
                        if (ActiveInvisRemaining <= 0f && !HidingInCloak)
                            EmitCue(sim, owner, HassanCues.BreakStealth, owner.Position);
                    }
                }
                else if (!isActing && PassiveRegenPause <= 0f)
                {
                    PassiveStealthLinger = Math.Min(maxLinger, PassiveStealthLinger + dt);
                }
            }
            else
            {
                if (nearSolidWall && !isMoving && !isActing)
                {
                    StandStillElapsed = Math.Min(delay, StandStillElapsed + dt);
                    if (StandStillElapsed >= delay - Simulation.Epsilon)
                    {
                        bool wasVisible = ActiveInvisRemaining <= 0f && !HidingInCloak;
                        PassiveStealthActive = true;
                        PassiveStealthLinger = maxLinger;
                        PassiveRegenPause = 0f;
                        if (wasVisible)
                            EmitCue(sim, owner, HassanCues.EnterStealth, owner.Position);
                    }
                }
                else
                {
                    StandStillElapsed = 0f;
                }
            }
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (sim == null || owner == null || !owner.IsAlive) return;
            if (source == owner || sim.IsCurrentDamageOverTime) return;
            if (!(damage > StealthDisruptDamage)) return;

            bool brokeNormalStealth = (PassiveStealthActive || ActiveInvisRemaining > 0f) && !HidingInCloak;
            StealthDisruptedRemaining = StealthDisruptDuration;
            PassiveStealthActive = false;
            PassiveStealthLinger = 0f;
            PassiveRegenPause = 0f;
            StandStillElapsed = 0f;
            ActiveInvisRemaining = 0f;

            if (brokeNormalStealth)
                EmitCue(sim, owner, HassanCues.BreakStealth, owner.Position);
        }

        internal override void StepWhileDead(Simulation sim, Unit owner, float dt)
        {
            if (CloneUnitId >= 0) DismissClone(sim);
            if (CloakDropped) ReclaimCloak(sim, owner, clearInvis: true);
            PassiveStealthActive = false;
            PassiveStealthLinger = 0f;
            PassiveRegenPause = 0f;
            StealthDisruptedRemaining = 0f;
            StandStillElapsed = 0f;
            NearWall = false;
            empoweredCastLatched = false;
            ActiveInvisRemaining = 0f;
            hasLastStepPos = false;
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (other == null || other == this || other == Recast) return;

            if (other is HassanQ)
            {
                if (IsCloakEmpoweredForQ(caster))
                {
                    empoweredCastLatched = true;
                    return;
                }
            }
            else if (other is HassanW)
            {
                if (IsCloakEmpowered(caster))
                {
                    empoweredCastLatched = true;
                    return;
                }
            }

            if (HidingInCloak)
            {
                ReclaimCloak(sim, caster, clearInvis: true);
                return;
            }

            if (other is HassanQ && HassanTalents.Has(caster, HassanTalents.ShitCoatedKnives))
                return;

            // Deduct StealthCastCost (0.5 s) from invisibility gauge instead of breaking stealth outright.
            DeductStealthForAction(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            DismissClone(sim);
            RemoveCloakHideModifier(caster);
            RemoveCloakInvulnModifier(caster);
            HidingInCloak = false;
            empoweredCastLatched = false;
            CloakDropped = false;
            CloakRemaining = 0f;
            CloakElapsed = 0f;
            RecastOpen = false;
            RecastRemaining = 0f;
            ActiveInvisRemaining = 0f;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            StandStillElapsed = 0f;
            PassiveStealthActive = false;
            PassiveStealthLinger = 0f;
            PassiveRegenPause = 0f;
            StealthDisruptedRemaining = 0f;
            NearWall = false;
            empoweredCastLatched = false;
            hasLastStepPos = false;
            lastStepPos = default;
        }

        // ── IPassiveStatsAbility ─────────────────────────────────────────────

        public bool GrantsPersistentInvisibility(Unit owner) =>
            owner != null && owner.IsAlive && HidingInCloak;

        public bool GrantsCamouflage(Unit owner) =>
            owner != null
            && owner.IsAlive
            && !HidingInCloak
            && !HassanT.IsOwnerInCloud(owner)
            && StealthDisruptedRemaining <= 0f
            && (ActiveInvisRemaining > 0f
                || (!owner.ArePassivesDisabled && PassiveStealthActive && CurrentForm(owner) != HassanForm.Shaytan));

        public bool GrantsCamouflageDirectOnly(Unit owner) => false;

        public bool ForcesZeroMagicResistance(Unit owner) =>
            owner != null && CloakDropped && !HassanTalents.Has(owner, HassanTalents.PhantomCloak);

        public float IncomingDamageAmpPercent(Unit owner)
        {
            if (owner == null || !HassanTalents.Has(owner, HassanTalents.VesselOfShaytan))
                return 0f;
            float dr = 0f;
            if (HassanR.Of(owner)?.Detonating == true)
                dr = Math.Max(dr, HassanTalents.VesselZabaniyaCrushDamageReductionPct);
            if (HassanE.Of(owner)?.IsTransplantActive == true)
                dr = Math.Max(dr, HassanTalents.VesselTransplantDamageReductionPct);
            return -dr;
        }

        public float MoveSpeedBonus(Unit owner)
        {
            if (owner == null) return 0f;
            float bonus = 0f;
            if (!owner.ArePassivesDisabled && (GrantsPersistentInvisibility(owner) || GrantsCamouflage(owner) || HassanT.IsOwnerInCloud(owner)))
            {
                bonus += owner.MoveSpeed * (StealthMoveSpeedPct * 0.01f);
                if (HassanTalents.Has(owner, HassanTalents.DesertVeil))
                    bonus += HassanTalents.DesertVeilMoveSpeedBonus;
            }
            return bonus;
        }

        public float MaxHealthBonus(Unit owner) =>
            HassanTalents.Has(owner, HassanTalents.StitchedFlesh) ? HassanTalents.StitchedFleshHealthBonus : 0f;

        public float AgilityBonus(Unit owner) =>
            HassanTalents.Has(owner, HassanTalents.StitchedFlesh) ? HassanTalents.StitchedFleshAgilityBonus : 0f;

        public float MagicResistanceBonus(Unit owner) => 0f;

        // ── IBasicAttackOverride ─────────────────────────────────────────────

        public int BasicHitCount => 1;
        public float BasicHitAt(int hit) => BasicAttackPointSeconds;
        public float BasicHitDamage(int hit) => 1.0f;

        public float BasicAttackRate(Unit owner) =>
            HassanE.Of(owner) is HassanE he && he.IsTransplantActive
                ? Math.Max(0.1f, he.TransplantAttackRateMult)
                : 1.0f;

        public float BasicReach(Unit owner, Unit target)
        {
            float reach = BaseBasicAttackRange;
            if (HassanE.Of(owner) is HassanE he && he.IsTransplantActive)
            {
                float transplantReach = HassanTalents.Has(owner, HassanTalents.VesselOfShaytan)
                    ? Math.Max(he.TransplantAttackRange, HassanTalents.VesselTransplantAttackRange)
                    : he.TransplantAttackRange;
                reach = Math.Max(reach, transplantReach);
            }
            return reach;
        }

        public void OnBasicHit(Simulation sim, Unit owner, Unit target, int hit, bool blocked)
        {
            bool shaytan = CurrentForm(owner) == HassanForm.Shaytan;
            if (HidingInCloak)
                ReclaimCloak(sim, owner, clearInvis: true);
            else
                DeductStealthForAction(sim, owner);

            if (sim.IsAuthority && !blocked && target != null && target.IsAlive)
            {
                if (HassanE.Of(owner) is HassanE he && he.IsTransplantActive)
                {
                    int eIdx = owner != null ? owner.abilities.IndexOf(he) : -1;
                    using (sim.BeginDamageSourceScope(DamageSourceKind.Ability))
                    using (sim.Acting(owner, eIdx))
                    {
                        float carved = CarvePoison(sim, owner, target, he.ClawCarvePoisonPct);
                        if (carved > 0.5f)
                            he.EmitClawCarveCue(sim, owner, target.Position);
                    }
                }

                if (shaytan && target.IsAlive)
                {
                    ApplyPoison(sim, owner, target, ShaytanClawPoisonMult * owner.Agility);
                    EmitCue(sim, owner, HassanCues.ShaytanClawHit, target.Position);
                }
            }
        }

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            StandStillElapsed = 0f;
            PassiveStealthActive = false;
            PassiveStealthLinger = 0f;
            PassiveRegenPause = 0f;
            StealthDisruptedRemaining = 0f;
            NearWall = false;
            empoweredCastLatched = false;
            CloakDropped = false;
            CloakPosition = default;
            CloakFacing = Vector2.UnitX;
            CloakRemaining = 0f;
            CloakElapsed = 0f;
            RecastOpen = false;
            RecastRemaining = 0f;
            HidingInCloak = false;
            ActiveInvisRemaining = 0f;
            CloneUnitId = -1;
            CloneRemaining = 0f;
            hasLastStepPos = false;
            lastStepPos = default;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = 0;
            if (PassiveStealthActive) flags |= 1 << 0;
            if (PassiveRegenPause > 0f) flags |= 1 << 1;
            if (NearWall) flags |= 1 << 2;
            if (CloakDropped) flags |= 1 << 3;
            if (RecastOpen) flags |= 1 << 4;
            if (HidingInCloak) flags |= 1 << 5;
            if (hasLastStepPos) flags |= 1 << 6;
            if (CloneUnitId >= 0) flags |= 1 << 7;
            w.Write(flags);

            byte extraFlags = 0;
            if (StealthDisruptedRemaining > 0f) extraFlags |= 1 << 0;
            if (empoweredCastLatched) extraFlags |= 1 << 1;
            if (StandStillElapsed > 0f) extraFlags |= 1 << 2;
            if (PassiveStealthLinger > 0f) extraFlags |= 1 << 3;
            if (ActiveInvisRemaining > 0f) extraFlags |= 1 << 4;
            w.Write(extraFlags);

            if (StandStillElapsed > 0f)
                w.Write(StandStillElapsed);
            if (PassiveStealthLinger > 0f)
                w.Write(PassiveStealthLinger);
            if (ActiveInvisRemaining > 0f)
                w.Write(ActiveInvisRemaining);
            if (PassiveRegenPause > 0f)
                w.Write(PassiveRegenPause);
            if (StealthDisruptedRemaining > 0f)
                w.Write(StealthDisruptedRemaining);

            if (CloakDropped)
            {
                w.Write(CloakPosition.X);
                w.Write(CloakPosition.Y);
                w.Write(CloakFacing.X);
                w.Write(CloakFacing.Y);
                w.Write(CloakRemaining);
                w.Write(CloakElapsed);
            }
            if (RecastOpen)
                w.Write(RecastRemaining);
            if (hasLastStepPos)
            {
                w.Write(lastStepPos.X);
                w.Write(lastStepPos.Y);
            }
            if (CloneUnitId >= 0)
            {
                w.Write(CloneUnitId);
                w.Write(CloneRemaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            byte extraFlags = r.ReadByte();
            if ((extraFlags & ~0x1F) != 0)
                throw new InvalidDataException("Bad HassanD extra flags.");

            bool passiveAct = (flags & (1 << 0)) != 0;
            bool hasRegenPause = (flags & (1 << 1)) != 0;
            bool nearWall = (flags & (1 << 2)) != 0;
            bool cloakDrop = (flags & (1 << 3)) != 0;
            bool recast = (flags & (1 << 4)) != 0;
            bool hiding = (flags & (1 << 5)) != 0;
            bool hasLast = (flags & (1 << 6)) != 0;
            bool hasClone = (flags & (1 << 7)) != 0;
            bool hasDisrupted = (extraFlags & (1 << 0)) != 0;
            bool empLatched = (extraFlags & (1 << 1)) != 0;
            bool hasStandStill = (extraFlags & (1 << 2)) != 0;
            bool hasPassiveLinger = (extraFlags & (1 << 3)) != 0;
            bool hasActiveInvis = (extraFlags & (1 << 4)) != 0;

            float standStill = hasStandStill ? r.ReadSingle() : 0f;
            float passiveLinger = hasPassiveLinger ? r.ReadSingle() : 0f;
            float activeInvis = hasActiveInvis ? r.ReadSingle() : 0f;
            float regenPause = hasRegenPause ? r.ReadSingle() : 0f;
            float disrupted = hasDisrupted ? r.ReadSingle() : 0f;
            if (!(standStill >= 0f && standStill <= 30f)
                || !(passiveLinger >= 0f && passiveLinger <= 30f)
                || !(activeInvis >= 0f && activeInvis <= 30f)
                || !(regenPause >= 0f && regenPause <= 10f)
                || !(disrupted >= 0f && disrupted <= 30f))
                throw new InvalidDataException("Bad HassanD stealth timers.");

            Vector2 cloakPos = default;
            Vector2 cloakFace = Vector2.UnitX;
            float cloakRem = 0f;
            float cloakElap = 0f;
            if (cloakDrop)
            {
                cloakPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                cloakFace = new Vector2(r.ReadSingle(), r.ReadSingle());
                cloakRem = r.ReadSingle();
                cloakElap = r.ReadSingle();
                if (!Simulation.IsFinite(cloakPos) || !Simulation.IsFinite(cloakFace)
                    || !(cloakRem >= 0f && cloakRem <= 30f) || !(cloakElap >= 0f && cloakElap <= 30f))
                    throw new InvalidDataException("Bad HassanD cloak state.");
            }

            float recastRem = 0f;
            if (recast)
            {
                recastRem = r.ReadSingle();
                if (!(recastRem >= 0f && recastRem <= 30f))
                    throw new InvalidDataException("Bad HassanD recast state.");
            }

            Vector2 lastPos = default;
            if (hasLast)
            {
                lastPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(lastPos))
                    throw new InvalidDataException("Bad HassanD lastStepPos.");
            }

            int cloneId = -1;
            float cloneRem = 0f;
            if (hasClone)
            {
                cloneId = r.ReadInt32();
                cloneRem = r.ReadSingle();
                if (cloneId < 0 || !(cloneRem >= 0f && cloneRem <= 30f))
                    throw new InvalidDataException("Bad HassanD clone state.");
            }

            StandStillElapsed = standStill;
            PassiveStealthActive = passiveAct;
            PassiveStealthLinger = passiveLinger;
            PassiveRegenPause = regenPause;
            StealthDisruptedRemaining = disrupted;
            NearWall = nearWall;
            empoweredCastLatched = empLatched;
            CloakDropped = cloakDrop;
            CloakPosition = cloakPos;
            CloakFacing = cloakFace.LengthSquared() > 1e-4f ? Vector2.Normalize(cloakFace) : Vector2.UnitX;
            CloakRemaining = cloakRem;
            CloakElapsed = cloakElap;
            RecastOpen = recast;
            RecastRemaining = recastRem;
            HidingInCloak = hiding;
            ActiveInvisRemaining = activeInvis;
            hasLastStepPos = hasLast;
            lastStepPos = lastPos;
            CloneUnitId = cloneId;
            CloneRemaining = cloneRem;
        }
    }

    /// <summary>
    /// Hassan D2 — Hide in Cloak («Сокрытие в плаще»): recast within 1 s of dropping the cloak to teleport
    /// into the cloak with True Invisibility while leaving an invisible decoy clone continuing forward.
    /// </summary>
    public sealed class HassanDRecast : Ability
    {
        public const string Name = "hassan_d_recast";

        public HassanD Primary { get; internal set; }

        public override bool AimOnHudClick => false;
        internal override bool IsHiddenSlot(Unit caster) => true;
        internal override bool BreaksInvisibilityOnCast => false;

        public static HassanDRecast FromData() => new HassanDRecast
        {
            CastTime = 0f,
            Cooldown = 0f,
        };

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Primary != null
            && Primary.CloakDropped
            && Primary.RecastOpen
            && Primary.RecastRemaining > 0f
            && caster != null
            && caster.IsAlive
            && !caster.IsRooted
            && !caster.IsTeleportLocked;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            Primary?.ExecuteHideInCloak(sim, caster);
    }
}
