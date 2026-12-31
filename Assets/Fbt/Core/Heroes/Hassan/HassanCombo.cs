using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HassanComboStage : byte
    {
        None = 0,
        Stalking = 1,
        Possessing = 2,
        Finale = 3,
    }

    /// <summary>
    /// Hassan G — Zabaniya: Delusional Illusion («Забания: Обманчивая иллюзия»):
    /// 3-phase Relic G Combo (<see cref="ItemId.HassanRelic"/>, 350 s CD, once per round).
    /// <list type="bullet">
    /// <item>Phase 1 (<see cref="HassanComboStage.Stalking"/>): silently enters True Invisibility for 5 s with +300 move speed
    /// (ignoring speed cap &amp; slows). Must physically touch an enemy hero to trigger Phase 2.</item>
    /// <item>Phase 2 (<see cref="HassanComboStage.Possessing"/>): Hassan merges into the victim's shadow and takes direct
    /// control of their real unit for 5 s (all abilities except G; items restricted to <see cref="ItemId.PigBrick"/> and
    /// <see cref="ItemId.PigBrickPoint"/>; attacks hit ONLY Hassan's enemies = the victim's allies). Meanwhile the victim
    /// player remains seamlessly inside a forked <see cref="DelusionIllusionWorld"/> believing their own controls still work.</item>
    /// <item>Phase 3 (<see cref="HassanComboStage.Finale"/>): illusion shatters; Hassan materializes behind the victim's back
    /// in unwrapped Shaytan form during a short cinematic camera sequence and drives his cursed hand through their heart for
    /// Pure damage (+100% accumulated <see cref="HassanPoisonModifier"/>).</item>
    /// </list>
    /// </summary>
    public sealed class HassanCombo : Ability, ICaptureZoneIsolationAbility
    {
        public const string Name = "hassan_g";
        const float BehindClearanceMargin = 34f;

        // KV-backed tuning
        public float StalkDuration { get; private set; } = 5.0f;
        public float StalkMoveSpeedBonus { get; private set; } = 300f;
        public float TouchMargin { get; private set; } = 42f;
        public float PossessDuration { get; private set; } = 5.0f;
        public float FinaleDuration { get; private set; } = 2.48f;
        public float PierceTime { get; private set; } = 1.40f;
        public float PierceAgiMult { get; private set; } = 6.80f;
        public float SoloPierceAgiMult { get; private set; } = 9.80f;
        public float PoisonDetonatePct { get; private set; } = 100f;
        public float PostStunDuration { get; private set; } = 0.0f;
        public float PostInvulnDuration { get; private set; } = 0.5f;
        public float PostGroundTrapImmunityDuration { get; private set; } = 3.0f;
        public int CombatLevel { get; private set; } = 4;

        // Snapshot-serialized runtime state
        public HassanComboStage Stage { get; private set; }
        public int TargetUnitId { get; private set; } = -1;
        public float StageElapsed { get; private set; }
        public float StageRemaining { get; private set; }
        public bool PierceDealt { get; private set; }
        public byte SessionId { get; private set; }
        public Vector2 FinaleVictimFacing { get; private set; } = Vector2.UnitX;
        public bool UsedThisRound { get; private set; }

        public bool Active => Stage != HassanComboStage.None;
        public float StageProgress => Stage switch
        {
            HassanComboStage.Stalking => StalkDuration > 1e-4f ? Math.Clamp(StageElapsed / StalkDuration, 0f, 1f) : 1f,
            HassanComboStage.Possessing => PossessDuration > 1e-4f ? Math.Clamp(StageElapsed / PossessDuration, 0f, 1f) : 1f,
            HassanComboStage.Finale => FinaleDuration > 1e-4f ? Math.Clamp(StageElapsed / FinaleDuration, 0f, 1f) : 1f,
            _ => 0f,
        };

        public override int BaseCombatLevel => CombatLevel;
        public override bool IsCombo => true;
        public override DamageKind DamageKind => DamageKind.Pure;
        public override bool HasCombatLevel => true;
        public override bool AimOnHudClick => false;
        protected override float MinCastTime => 0f;
        public override float CastTimeFor(Unit caster) => 0f;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool PreservesMoveOnCast => true;
        internal override bool IsHiddenFromMapActive(Unit caster) => Stage == HassanComboStage.Possessing;
        internal override bool IsComboProtectedActive(Unit caster) => Stage == HassanComboStage.Possessing;
        internal override bool IsComboAnchoredActive(Unit caster) => Stage == HassanComboStage.Possessing || Stage == HassanComboStage.Finale;
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage == HassanComboStage.Possessing || Stage == HassanComboStage.Finale;

        internal override bool HasSnapshotState =>
            Stage != HassanComboStage.None
            || TargetUnitId >= 0
            || StageElapsed > 0f
            || StageRemaining > 0f
            || PierceDealt
            || SessionId != 0
            || UsedThisRound;

        public static HassanCombo FromData() => new HassanCombo
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 4f),
            CastTime = HeroData.Value(Name, "custom_cast_time", 0.0f),
            Cooldown = HeroData.Value(Name, "custom_cooldown", 350.0f),
            StalkDuration = HeroData.Value(Name, "stalk_duration", 5.0f),
            StalkMoveSpeedBonus = HeroData.Value(Name, "stalk_ms_bonus", 300f),
            TouchMargin = HeroData.Value(Name, "touch_margin", 42f),
            PossessDuration = HeroData.Value(Name, "possess_duration", 5.0f),
            FinaleDuration = HeroData.Value(Name, "finale_duration", 2.48f),
            PierceTime = HeroData.Value(Name, "pierce_time", 1.40f),
            PierceAgiMult = HeroData.Value(Name, "pierce_agi_mult", 6.80f),
            SoloPierceAgiMult = HeroData.Value(Name, "solo_pierce_agi_mult", 9.80f),
            PoisonDetonatePct = HeroData.Value(Name, "poison_detonate_pct", 100f),
            PostStunDuration = HeroData.Value(Name, "post_stun_duration", 0.0f),
            PostInvulnDuration = HeroData.Value(Name, "post_invuln_duration", 0.5f),
            PostGroundTrapImmunityDuration = HeroData.Value(Name, "post_ground_trap_immunity_duration", 3.0f),
        };

        public static HassanCombo Of(Unit u) => u?.FindAbility<HassanCombo>();

        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.HassanRelic));

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            !Active && sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Active) return false;
            return !sim.Rounds.Enabled || (caster.HasItem(ItemId.HassanRelic) && (!UsedThisRound || sim.Wtf));
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float total = Stage switch
            {
                HassanComboStage.Stalking => StalkDuration,
                HassanComboStage.Possessing => PossessDuration,
                HassanComboStage.Finale => FinaleDuration,
                _ => 0f,
            };
            if (total > 1e-4f && StageRemaining > 0f)
            {
                remainingSeconds = StageRemaining;
                return Math.Clamp(StageRemaining / total, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!CanCast(sim, caster)) return;
            if (sim.Rounds.Enabled && !sim.Wtf)
                UsedThisRound = true;

            HassanW.ClearPerchModifier(caster);

            Stage = HassanComboStage.Stalking;
            TargetUnitId = -1;
            StageElapsed = 0f;
            StageRemaining = Math.Max(0.1f, StalkDuration);
            PierceDealt = false;

            if (sim.IsAuthority)
            {
                var stalk = sim.ApplyModifier<HassanDelusionStalkModifier>(caster, caster, StageRemaining + 0.1f, isDirect: true, bypassInvulnerability: true);
                if (stalk != null)
                {
                    stalk.TotalDuration = StalkDuration;
                    stalk.BonusMoveSpeed = StalkMoveSpeedBonus;
                }
            }

            // Strictly ally-only cue in View (enemies hear and see nothing on Phase 1 activation).
            EmitCue(sim, caster, HassanCues.DelusionStalkStart, caster.Position);

            // Check immediate touch if Hassan activated G already pressed against an enemy hero.
            TryTouchVictim(sim, caster);
        }

        bool TryTouchVictim(Simulation sim, Unit caster)
        {
            if (Stage != HassanComboStage.Stalking
                || sim == null
                || caster == null
                || !caster.IsAlive
                || Simulation.IsEffectivelyStunned(caster)
                || caster.HasActionBlocker
                || caster.IsHiddenFromMap
                || caster.IsHiddenByItem)
                return false;

            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsEligibleDelusionVictim(sim, caster, u)) continue;
                float reach = caster.HullRadius + u.HullRadius + TouchMargin;
                float d2 = Vector2.DistanceSquared(caster.Position, u.Position);
                if (d2 <= reach * reach && d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = u;
                }
            }

            if (best == null) return false;
            BeginPhase2Possession(sim, caster, best);
            return true;
        }

        static bool IsEligibleDelusionVictim(Simulation sim, Unit caster, Unit u) =>
            u != null
            && u.Kind == UnitKind.Hero
            && u.IsAlive
            && !u.IsCorruptedHero
            && !HasDrivenVehicle(u)
            && !u.IsHiddenFromMap
            && !u.IsHiddenByItem
            && !u.IsComboProtected
            && !u.IsProtected
            && u.PossessedByHeroId < 0
            && !sim.IsInVoidTrial(u)
            && !sim.Rounds.Duel.IsTriadArena
            && sim.CanHitEnemy(caster, u, isDirect: true);

        static bool HasDrivenVehicle(Unit u)
        {
            for (int i = 0; i < u.modifiers.Count; i++)
                if (u.modifiers[i].DrivenVehicleUnitId >= 0)
                    return true;
            return false;
        }

        void BeginPhase2Possession(Simulation sim, Unit caster, Unit victim)
        {
            ClearStalkModifier(caster);
            HassanW.ClearPerchModifier(caster);

            sim.IssueStop(caster);
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            sim.CancelCast(caster, startCooldown: false);

            SessionId = (byte)(SessionId == 255 ? 1 : SessionId + 1);
            Stage = HassanComboStage.Possessing;
            TargetUnitId = victim.Id;
            StageElapsed = 0f;
            StageRemaining = Math.Max(0.25f, PossessDuration);
            PierceDealt = false;

            // Merge Hassan into the victim's position so Hassan's sight tracks the possessed body cleanly.
            caster.SnapPosition(victim.Position, sim.Tick);
            Simulation.Face(caster, Simulation.SafeForward(victim), instant: true);

            if (sim.IsAuthority)
            {
                // G Combo is allowed to end non-protected active hero combos on the grabbed victim.
                sim.ForceEndHeroCombos(victim);
                StripVictimSelfHideStates(sim, victim, cancelMapHideAbilities: false);
                sim.IssueStop(victim);
                victim.ClearBufferedOrders();
                sim.CancelCast(victim, startCooldown: false);
                if (victim.Dash != null)
                    sim.EndDash(victim, DashEnd.Interrupted);

                var mod = sim.ApplyModifier<HassanDelusionPossessionModifier>(
                    victim, caster, StageRemaining + HassanDelusionPossessionModifier.RemainingGraceBuffer,
                    isDirect: true, bypassInvulnerability: true);
                if (mod != null)
                {
                    mod.TotalDuration = PossessDuration;
                    mod.PossessorId = caster.Id;
                    mod.PossessorTeam = caster.Team;
                    mod.SessionId = SessionId;
                }
            }

            // Ally-only takeover cue in View (victim & victim's allies get zero audio/VFX tell).
            EmitCue(sim, caster, HassanCues.DelusionPossessStart, victim.Position);
        }

        void BeginPhase3Finale(Simulation sim, Unit caster, Unit victim)
        {
            ClearPossessionModifier(victim);
            HassanW.ClearPerchModifier(caster);

            Vector2 victimFwd = Simulation.SafeForward(victim);
            FinaleVictimFacing = victimFwd;

            sim.IssueStop(caster);
            caster.Knockback = null;
            caster.ClearBufferedOrders();
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);

            // Emerge directly behind the victim's back in unwrapped Shaytan form.
            Vector2 desiredBehind = victim.Position - victimFwd * (caster.HullRadius + victim.HullRadius + BehindClearanceMargin);
            Vector2 behindPos = sim.FindClearSpace(caster, sim.ClampBlink(victim.Position, desiredBehind));
            caster.SnapPosition(behindPos, sim.Tick);
            Vector2 toVictim = Simulation.SafeForwardOr(victim.Position - behindPos, victimFwd);
            FinaleVictimFacing = toVictim;
            Simulation.Face(caster, toVictim, instant: true);
            Simulation.Face(victim, toVictim, instant: true);

            HassanD.Of(caster)?.BreakStealth(sim, caster);

            Stage = HassanComboStage.Finale;
            TargetUnitId = victim.Id;
            StageElapsed = 0f;
            StageRemaining = Math.Max(0.4f, FinaleDuration);
            PierceDealt = false;

            if (sim.IsAuthority)
            {
                sim.ForceEndHeroCombos(victim);
                StripVictimSelfHideStates(sim, victim, cancelMapHideAbilities: true);
                sim.IssueStop(victim);
                victim.Knockback = null;
                victim.ClearBufferedOrders();
                sim.CancelCast(victim, startCooldown: false);
                if (victim.Dash != null)
                    sim.EndDash(victim, DashEnd.Interrupted);

                var hold = sim.ApplyModifier<HassanComboHoldModifier>(victim, caster, StageRemaining + 0.15f, isDirect: true, bypassInvulnerability: true);
                if (hold != null)
                    hold.TotalDuration = FinaleDuration;
            }

            EmitCue(sim, caster, HassanCues.DelusionFinaleStart, victim.Position);
        }

        public bool TryGetCaptureZoneIsolatedUnits(Simulation sim, Unit owner, out Unit first, out Unit second)
        {
            if ((Stage == HassanComboStage.Possessing || Stage == HassanComboStage.Finale)
                && owner != null && sim != null)
            {
                first = owner;
                second = TargetUnitId >= 0 ? sim.GetUnit(TargetUnitId) : null;
                return true;
            }
            first = null;
            second = null;
            return false;
        }

        static bool IsOneOnOneEncounter(Simulation sim, Unit caster, Unit victim)
        {
            if (sim == null || caster == null || victim == null) return false;
            var units = sim.Units;
            bool duelFighting = sim.Rounds.Duel.IsFighting;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!Simulation.IsRoundHero(u) || !u.IsAlive) continue;
                if (duelFighting && !sim.Rounds.Duel.IsDuelist(u)) continue;
                if (u.Id != caster.Id && u.Id != victim.Id)
                    return false;
            }
            return true;
        }

        void ExecuteHeartPierce(Simulation sim, Unit caster, Unit victim)
        {
            PierceDealt = true;
            if (sim == null || caster == null || victim == null) return;

            if (sim.IsAuthority && victim.IsAlive)
            {
                var pm = HassanPoisonModifier.Of(victim);
                float poisoned = pm != null ? pm.EffectivePoisonedHp : 0f;

                float agiMult = IsOneOnOneEncounter(sim, caster, victim)
                    ? Math.Max(PierceAgiMult, SoloPierceAgiMult)
                    : PierceAgiMult;
                float basePure = agiMult * caster.Agility;
                float poisonPure = poisoned * (PoisonDetonatePct * 0.01f);
                sim.ApplyDamage(caster, victim, basePure + poisonPure, bypassInvulnerability: false, isDirect: true, triggerReactions: false);

                if (!sim.WasHitIntercepted(caster, victim) && pm != null && victim.IsAlive && sim.CanAffect(caster, victim, isDirect: true))
                {
                    pm.PoisonedHp = 0f;
                    pm.Stacks = 0;
                    pm.Remaining = 0f;
                    victim.modifiers.Remove(pm);
                }

                if (!victim.IsAlive)
                    ClearHoldModifier(victim);
            }

            EmitCue(sim, caster, HassanCues.DelusionHeartPierce, victim.Position);
        }

        static void StripVictimSelfHideStates(Simulation sim, Unit victim, bool cancelMapHideAbilities)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
            {
                if (victim.modifiers[i] is VanishStepModifier)
                    victim.modifiers.RemoveAt(i);
            }
            if (cancelMapHideAbilities)
            {
                for (int i = 0; i < victim.abilities.Count; i++)
                {
                    if (victim.abilities[i].IsHiddenFromMapActive(victim))
                        victim.abilities[i].CancelActive(sim, victim);
                }
            }
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage == HassanComboStage.None) return;

            int idx = caster.abilities.IndexOf(this);
            using (sim.Acting(caster, idx))
            {
                if (!caster.IsAlive)
                {
                    ForceEndCombo(sim, caster);
                    return;
                }

                switch (Stage)
                {
                    case HassanComboStage.Stalking:
                    {
                        if (TryTouchVictim(sim, caster))
                            return;

                        StageElapsed += dt;
                        StageRemaining -= dt;
                        if (StageRemaining <= Simulation.Epsilon)
                            ClearAll(sim, caster);
                        break;
                    }

                    case HassanComboStage.Possessing:
                    {
                        var victim = sim.GetUnit(TargetUnitId);
                        if (victim == null || !victim.IsAlive)
                        {
                            ClearAll(sim, caster);
                            return;
                        }

                        caster.SnapPosition(victim.Position, sim.Tick);
                        Simulation.Face(caster, Simulation.SafeForward(victim), instant: true);

                        StageElapsed += dt;
                        StageRemaining -= dt;
                        if (sim.IsAuthority && StageRemaining > Simulation.Epsilon)
                        {
                            var possMod = HassanDelusionPossessionModifier.Of(victim);
                            if (possMod != null)
                                possMod.Remaining = StageRemaining + HassanDelusionPossessionModifier.RemainingGraceBuffer;
                        }
                        if (StageRemaining <= Simulation.Epsilon)
                            BeginPhase3Finale(sim, caster, victim);
                        break;
                    }

                    case HassanComboStage.Finale:
                    {
                        var victim = sim.GetUnit(TargetUnitId);
                        if (!PierceDealt && (victim == null || !victim.IsAlive))
                        {
                            ClearAll(sim, caster);
                            return;
                        }

                        if (victim != null)
                        {
                            Vector2 toVictim = Simulation.SafeForwardOr(victim.Position - caster.Position, FinaleVictimFacing);
                            Simulation.Face(caster, toVictim, instant: true);
                            if (victim.IsAlive)
                                Simulation.Face(victim, FinaleVictimFacing, instant: true);
                        }

                        StageElapsed += dt;
                        StageRemaining -= dt;

                        if (!PierceDealt && StageElapsed >= PierceTime - Simulation.Epsilon)
                            ExecuteHeartPierce(sim, caster, victim);

                        if (StageRemaining <= Simulation.Epsilon)
                        {
                            if (sim.IsAuthority && victim != null && victim.IsAlive && PostStunDuration > 0f && PostInvulnDuration <= 0f)
                                sim.ApplyModifier<StunModifier>(victim, caster, PostStunDuration, isDirect: true);
                            ClearAll(sim, caster, grantPostComboRecovery: true);
                        }
                        break;
                    }
                }
            }
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive) return;

            if (Stage == HassanComboStage.Stalking)
            {
                int idx = caster.abilities.IndexOf(this);
                using (sim.Acting(caster, idx))
                    TryTouchVictim(sim, caster);
            }
            else if (Stage == HassanComboStage.Possessing)
            {
                var victim = sim.GetUnit(TargetUnitId);
                if (victim != null && victim.IsAlive)
                {
                    caster.SnapPosition(victim.Position, sim.Tick);
                    Simulation.Face(caster, Simulation.SafeForward(victim), instant: true);
                }
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Active)
                ClearAll(sim, caster, grantPostComboRecovery: true);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (Active)
                ClearAll(sim, caster, grantPostComboRecovery: true);
        }

        void ClearAll(Simulation sim, Unit caster, bool grantPostComboRecovery = false)
        {
            var prevStage = Stage;
            var victim = TargetUnitId >= 0 ? sim?.GetUnit(TargetUnitId) : null;
            ClearStalkModifier(caster);
            ClearPossessionModifier(victim);
            ClearHoldModifier(victim);
            Stage = HassanComboStage.None;
            TargetUnitId = -1;
            StageElapsed = 0f;
            StageRemaining = 0f;
            PierceDealt = false;
            FinaleVictimFacing = Vector2.UnitX;

            if (grantPostComboRecovery && prevStage == HassanComboStage.Finale
                && sim != null && sim.IsAuthority && victim != null && victim.IsAlive)
            {
                ApplyPostComboRecovery(sim, victim);
            }
        }

        void ApplyPostComboRecovery(Simulation sim, Unit victim)
        {
            float invulnDur = Math.Max(0f, PostInvulnDuration);
            float trapDur = Math.Max(0f, PostGroundTrapImmunityDuration);
            float totalDur = Math.Max(invulnDur, trapDur);
            if (!(totalDur > 0f)) return;

            var recovery = sim.ApplyModifier<HassanComboRecoveryModifier>(
                victim, victim, totalDur, isDirect: true, bypassInvulnerability: true);
            if (recovery != null)
            {
                recovery.InvulnRemaining = Math.Max(recovery.InvulnRemaining, invulnDur);
                recovery.InvulnTotal = Math.Max(recovery.InvulnTotal, invulnDur);
                recovery.TrapImmunityRemaining = Math.Max(recovery.TrapImmunityRemaining, trapDur);
                recovery.TrapImmunityTotal = Math.Max(recovery.TrapImmunityTotal, trapDur);
            }
        }

        static void ClearStalkModifier(Unit caster)
        {
            if (caster == null) return;
            for (int i = caster.modifiers.Count - 1; i >= 0; i--)
                if (caster.modifiers[i] is HassanDelusionStalkModifier)
                    caster.modifiers.RemoveAt(i);
        }

        static void ClearPossessionModifier(Unit victim)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is HassanDelusionPossessionModifier)
                    victim.modifiers.RemoveAt(i);
        }

        static void ClearHoldModifier(Unit victim)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is HassanComboHoldModifier)
                    victim.modifiers.RemoveAt(i);
        }

        internal override void ForceEndCombo(Simulation sim, Unit caster) => ClearAll(sim, caster, grantPostComboRecovery: true);

        internal override void CancelActive(Simulation sim, Unit caster) => ClearAll(sim, caster, grantPostComboRecovery: true);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearAll(sim, caster, grantPostComboRecovery: false);
            UsedThisRound = false;
        }

        internal override void ResetRoundUsage() => UsedThisRound = false;

        // ── Snapshot Serialization ───────────────────────────────────────────

        internal override void ResetSnapshotState()
        {
            Stage = HassanComboStage.None;
            TargetUnitId = -1;
            StageElapsed = 0f;
            StageRemaining = 0f;
            PierceDealt = false;
            SessionId = 0;
            FinaleVictimFacing = Vector2.UnitX;
            UsedThisRound = false;
        }

        internal override void WriteState(BinaryWriter w)
        {
            byte flags = (byte)((byte)Stage & 0x03);
            if (UsedThisRound) flags |= 1 << 2;
            if (PierceDealt) flags |= 1 << 3;
            if (SessionId != 0) flags |= 1 << 4;
            w.Write(flags);

            if (SessionId != 0)
                w.Write(SessionId);

            if (Stage != HassanComboStage.None)
            {
                w.Write(StageElapsed);
                w.Write(StageRemaining);
                if (Stage == HassanComboStage.Possessing || Stage == HassanComboStage.Finale)
                    w.Write((short)TargetUnitId);
                if (Stage == HassanComboStage.Finale)
                {
                    w.Write(FinaleVictimFacing.X);
                    w.Write(FinaleVictimFacing.Y);
                }
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte flags = r.ReadByte();
            if ((flags & ~0x1F) != 0)
                throw new InvalidDataException("Bad HassanCombo flags.");

            byte stageByte = (byte)(flags & 0x03);
            if (stageByte > (byte)HassanComboStage.Finale)
                throw new InvalidDataException("Bad HassanCombo stage.");

            var stage = (HassanComboStage)stageByte;
            bool used = (flags & (1 << 2)) != 0;
            bool pierce = (flags & (1 << 3)) != 0;
            bool hasSession = (flags & (1 << 4)) != 0;

            byte session = hasSession ? r.ReadByte() : (byte)0;
            float elapsed = 0f;
            float remaining = 0f;
            int targetId = -1;
            Vector2 facing = Vector2.UnitX;

            if (stage != HassanComboStage.None)
            {
                elapsed = r.ReadSingle();
                remaining = r.ReadSingle();
                if (!(elapsed >= 0f && elapsed <= 30f) || !(remaining >= -1f && remaining <= 30f))
                    throw new InvalidDataException("Bad HassanCombo timers.");
                if (stage == HassanComboStage.Possessing || stage == HassanComboStage.Finale)
                {
                    targetId = r.ReadInt16();
                    if (targetId < -1)
                        throw new InvalidDataException("Bad HassanCombo target id.");
                }
                if (stage == HassanComboStage.Finale)
                {
                    facing = new Vector2(r.ReadSingle(), r.ReadSingle());
                    if (!Simulation.IsFinite(facing) || facing.LengthSquared() < 1e-6f)
                        facing = Vector2.UnitX;
                    else
                        facing = Vector2.Normalize(facing);
                }
            }

            Stage = stage;
            TargetUnitId = targetId;
            StageElapsed = elapsed;
            StageRemaining = remaining;
            PierceDealt = stage == HassanComboStage.Finale && pierce;
            SessionId = session;
            FinaleVictimFacing = facing;
            UsedThisRound = used;
        }
    }
}
