using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira G Combo — Killer Queen Third Bomb: Bites the Dust ("Третья бомба: Bites the Dust"):
    /// Once per round (500 s CD, no refund on miss), captures a single pinned authoritative world snapshot at T0
    /// (zero continuous recording) and secretly implants Killer Queen inside an allied Hero, Kira's own Master, or Kira
    /// himself for 10.0 s (invisible to enemies). Killer Queen remains deactivated until the host window expires or the
    /// fated explosions detonate. If the host dies within 10.0 s, death is prevented, the ASBR 3D cinematic plays with
    /// the killer, the world rewinds back to T0 (reviving anyone slain since T0 and restoring HP, positions, cooldowns,
    /// and broken props), and EVERY enemy hero who damaged the host during those seconds receives
    /// <see cref="KiraFatedExplosionModifier"/>: once the timeline reaches the fated moment again (clamped to
    /// [MinFateLoopDuration, ImplantDuration]) with Kira still alive, every doomed enemy explodes for 50% of their
    /// max health as pure damage and a 2.0 s stun. Zero emblem nodes modify this combo.
    /// </summary>
    public sealed class KiraCombo : Ability, IWorldRewindProvider, IAllyDamageListener, ISandboxPresetAbility
    {
        public const string Name = "kira_g";
        public const int MaxHostDamagers = 16;
        public const int MaxRewindTrails = 16;
        public const float DefaultCinematicDuration = 13.20f;
        public const float AllySnapRadius = 240f;
        const float DirectSelfClickRadius = 90f;

        struct PreRewindUnitPos
        {
            public int UnitId;
            public Vector2 Position;
        }

        public int CombatLevel { get; set; } = 3;
        public float ImplantCastRange { get; private set; } = 850f;
        public float ImplantDuration { get; private set; } = 10.0f;
        public float MinFateLoopDuration { get; private set; } = 5.5f;
        public float CinematicDuration { get; private set; } = DefaultCinematicDuration;
        public float FatedBlastMaxHpPercent { get; private set; } = 50.0f;
        public float FatedAssistMaxHpPercent { get; private set; } = 50.0f;
        public float FatedBlastStunDuration { get; private set; } = 2.0f;
        public float FatedAssistStunDuration { get; private set; } = 1.2f;
        public float MinDoomDamagePercent { get; private set; } = 5.0f;
        public float FatedBlastRadius { get; private set; } = 220f;

        public KiraBtdStage Stage { get; internal set; }
        public int HostUnitId { get; internal set; } = -1;
        public int ImplantedHostId => HostUnitId;
        public int TriggerAttackerId { get; internal set; } = -1;
        public Vector2 TriggerWorldPos { get; internal set; }
        public float StageRemaining { get; internal set; }
        public float FateLoopTotalDuration { get; internal set; }
        public float CinematicElapsed => Stage == KiraBtdStage.Cinematic ? Math.Max(0f, CinematicDuration - StageRemaining) : 0f;
        public bool UsedThisRound { get; internal set; }

        long implantStartTick = -1;
        long preCinematicTick = -1;
        readonly int[] hostDamagerIds = new int[MaxHostDamagers];
        readonly float[] hostDamagerTotals = new float[MaxHostDamagers];
        int hostDamagerCount;

        // Transient authority-only erased-timeline handoff across Cinematic -> RequestWorldRewind -> ReadState -> OnWorldRewound.
        bool hasPendingRewindHandoff;
        int pendingTriggerAttackerId = -1;
        float pendingElapsedSeconds;
        int pendingDoomedCount;
        readonly int[] pendingDoomedVictimIds = new int[MaxHostDamagers];
        int pendingPreRewindPosCount;
        readonly PreRewindUnitPos[] pendingPreRewindPositions = new PreRewindUnitPos[MaxRewindTrails];

        /// <summary>Killer Queen stays sealed throughout Implanted, Cinematic, and FateLoop until detonation (or Kira's death / window expiry).</summary>
        public bool LocksStand => Stage != KiraBtdStage.None;

        public static KiraCombo Of(Unit owner) => owner?.FindAbility<KiraCombo>();

        public static KiraCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            float implantDur = Math.Clamp(F("implant_duration", 10.0f), 1.0f, 30.0f);
            float minLoopDur = Math.Clamp(F("min_fate_loop_duration", 5.5f), 0.5f, implantDur);
            return new KiraCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Math.Max(0f, F("custom_cast_time", 1.0f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 500.0f)),
                ImplantCastRange = Math.Clamp(F("cast_range", 850f), 150f, 3000f),
                ImplantDuration = implantDur,
                MinFateLoopDuration = minLoopDur,
                CinematicDuration = Math.Clamp(F("cinematic_duration", DefaultCinematicDuration), 1.5f, 22.0f),
                FatedBlastMaxHpPercent = Math.Clamp(F("fated_blast_max_hp_percent", 50.0f), 1f, 100f),
                FatedAssistMaxHpPercent = Math.Clamp(F("fated_assist_max_hp_percent", 50.0f), 1f, 100f),
                FatedBlastStunDuration = Math.Clamp(F("fated_blast_stun_duration", 2.0f), 0f, 6.0f),
                FatedAssistStunDuration = Math.Clamp(F("fated_assist_stun_duration", 1.2f), 0f, 6.0f),
                MinDoomDamagePercent = Math.Clamp(F("min_doom_damage_percent", 5.0f), 0f, 100f),
                FatedBlastRadius = Math.Clamp(F("fated_blast_radius", 220f), 60f, 1000f),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Pure;
        public override float RangeHint => ImplantCastRange;
        public override float AreaHint => FatedBlastRadius;
        public override bool IsToggleOn(Unit caster) => Stage != KiraBtdStage.None;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        public override bool HidesCastBarFromEnemies => true;
        public override float CastTimeFor(Unit caster) => CastTime;
        protected override float MinCastTime => 0f;

        public override bool RequiresUnitTargetFor(Unit caster) => false;
        public override bool AllowsOptionalUnitTarget(Unit caster) => Stage == KiraBtdStage.None;
        public override bool AllowsPointTarget(Unit caster) => Stage == KiraBtdStage.None;
        public override bool PrefersAllyTarget(Unit caster) => Stage == KiraBtdStage.None;
        public override bool AllowsSelfTarget(Unit caster) => Stage == KiraBtdStage.None;
        public override float UnitCastRangeFor(Unit caster) => Stage == KiraBtdStage.None ? ImplantCastRange : 0f;

        public override bool IsLocked(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.Rounds.Enabled || sim.Wtf) return false;
            return caster == null || !caster.HasItem(ItemId.KiraRelic);
        }

        public override bool IsExhausted(Simulation sim, Unit caster) =>
            Stage == KiraBtdStage.None && sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound;

        public override bool IsReadyFor(Unit caster) =>
            Stage == KiraBtdStage.None && base.IsReadyFor(caster);

        internal override bool IsComboProtectedActive(Unit caster) => Stage == KiraBtdStage.Cinematic;
        internal override bool IsComboAnchoredActive(Unit caster) => Stage == KiraBtdStage.Cinematic;
        internal override bool PausesDefeatTimer(Unit caster) => Stage == KiraBtdStage.Cinematic;
        internal override bool BlocksRoundEnd(Unit caster) => Stage == KiraBtdStage.Cinematic && caster != null && caster.IsAlive;
        internal override bool IgnoresStunDuringActive(Unit caster) => Stage == KiraBtdStage.Cinematic;
        internal override bool BlocksActions(Unit caster) => Stage == KiraBtdStage.Cinematic;
        internal override bool BlocksOrder(Unit caster, Order order) =>
            Stage == KiraBtdStage.Cinematic && order.Kind != OrderKind.Aim;
        internal override bool AllowsOrderBuffering(Unit caster) => Stage != KiraBtdStage.Cinematic;

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive) return false;
            if (Stage != KiraBtdStage.None) return false;
            return !IsLocked(sim, caster) && !IsExhausted(sim, caster);
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            if (Stage != KiraBtdStage.None) return false;
            if (target.Unit != null)
                return IsValidDirectUnitTarget(sim, caster, target.Unit);
            return true;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Stage == KiraBtdStage.Implanted && ImplantDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageRemaining);
                return Math.Clamp(remainingSeconds / ImplantDuration, 0f, 1f);
            }
            if (Stage == KiraBtdStage.Cinematic && CinematicDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageRemaining);
                return Math.Clamp(remainingSeconds / CinematicDuration, 0f, 1f);
            }
            if (Stage == KiraBtdStage.FateLoop)
            {
                float denom = FateLoopTotalDuration > 1e-4f ? FateLoopTotalDuration : ImplantDuration;
                remainingSeconds = Math.Max(0f, StageRemaining);
                return denom > 1e-4f ? Math.Clamp(remainingSeconds / denom, 0f, 1f) : -1f;
            }
            remainingSeconds = 0f;
            return -1f;
        }

        static bool IsValidAllyHost(Simulation sim, Unit caster, Unit candidate)
        {
            if (caster == null || candidate == null || candidate == caster || !candidate.IsAlive || candidate.IsHiddenFromMap)
                return false;
            if (!(sim != null ? sim.AreAllies(caster, candidate) : caster.IsAlly(candidate)) || candidate.SharesOwnerHealth)
                return false;
            if (candidate.Kind == UnitKind.Hero)
                return sim == null || !sim.IsBenchedInDuel(candidate);
            return false;
        }

        bool IsValidDirectUnitTarget(Simulation sim, Unit caster, Unit candidate)
        {
            if (caster == null || candidate == null || !candidate.IsAlive || candidate.IsHiddenFromMap)
                return false;
            if (candidate == caster)
                return true;
            if (!IsValidAllyHost(sim, caster, candidate))
                return false;
            return Vector2.DistanceSquared(caster.Position, candidate.Position) <= ImplantCastRange * ImplantCastRange;
        }

        Unit ResolveHostFromTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return null;

            float rangeSq = ImplantCastRange * ImplantCastRange;
            if (target.Unit != null)
            {
                if (target.Unit == caster)
                    return caster;
                if (IsValidAllyHost(sim, caster, target.Unit)
                    && Vector2.DistanceSquared(caster.Position, target.Unit.Position) <= rangeSq)
                    return target.Unit;
            }

            if (sim == null)
                return caster;

            float selfClickSq = Vector2.DistanceSquared(target.Point, caster.Position);
            bool directSelfAim = selfClickSq <= DirectSelfClickRadius * DirectSelfClickRadius;

            Unit bestAlly = null;
            float bestClickDistSq = float.PositiveInfinity;
            float heroSnapSq = AllySnapRadius * AllySnapRadius;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!IsValidAllyHost(sim, caster, u)) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > rangeSq) continue;

                float clickSq = Vector2.DistanceSquared(target.Point, u.Position);
                if (clickSq > heroSnapSq || clickSq >= bestClickDistSq) continue;
                if (directSelfAim && selfClickSq < clickSq) continue;

                bestAlly = u;
                bestClickDistSq = clickSq;
            }

            return bestAlly ?? caster;
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown && Stage == KiraBtdStage.None)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Stage != KiraBtdStage.None)
                return;

            var host = ResolveHostFromTarget(sim, caster, target);
            if (host == null)
            {
                CooldownRemaining = 0f;
                return;
            }

            // Silently dismiss Killer Queen and Sheer Heart Attack before capturing T0 so both stay sealed cleanly across rewind.
            KiraStandController.Of(caster)?.DismissStand(sim, caster, emitCue: false);
            KiraF.Of(caster)?.DismissForBtd(sim, caster);

            // Commit full 500 s cooldown and one-use-per-round immediately — zero refund if the host survives 10 s.
            UsedThisRound = true;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);

            int abilityIdx = AbilityIndexOn(caster);
            if (sim.IsAuthority && abilityIdx >= 0)
                sim.CaptureWorldRewindCheckpoint(caster, abilityIdx);

            bool isSelf = host.Id == caster.Id;
            Stage = KiraBtdStage.Implanted;
            StageRemaining = ImplantDuration;
            FateLoopTotalDuration = 0f;
            HostUnitId = host.Id;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            implantStartTick = sim.Tick;
            preCinematicTick = -1;
            hostDamagerCount = 0;

            if (sim.IsAuthority)
            {
                var mod = sim.ApplyModifier<KiraBitesTheDustHostModifier>(
                    host, caster, ImplantDuration + 0.5f, isDirect: false, bypassInvulnerability: true);
                if (mod != null)
                    mod.IsSelfImplant = isSelf;
            }

            EmitCue(sim, caster, KiraCue.BtdImplant, host.Position);
        }

        void IAllyDamageListener.OnAllyHeroDamaged(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, float damage)
        {
            if (!sim.IsAuthority || allyVictim == null || allyVictim.Id != HostUnitId)
                return;

            if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff)
            {
                KeepHostAliveDuringCinematic(allyVictim);
                return;
            }
            if (Stage != KiraBtdStage.Implanted)
                return;

            bool lethal = IsHostLethalHit(allyVictim, damage);
            if (damage <= 0.5f && !lethal)
                return;

            var enemy = ResolveEnemyAttacker(sim, owner, attacker);
            if (enemy != null)
                RecordHostDamager(enemy.Id, damage);

            if (lethal)
            {
                var killer = enemy ?? ResolveRecordedKillerFallback(sim, owner, allyVictim);
                if (killer != null)
                {
                    BeginBitesTheDustCinematic(sim, owner, killer);
                    if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff)
                        KeepHostAliveDuringCinematic(allyVictim);
                }
            }
        }

        internal override bool TryPreventLethalDamage(Simulation sim, Unit owner, Unit source, float remainingDamage)
        {
            if (!sim.IsAuthority || owner == null)
                return false;
            if (Stage == KiraBtdStage.Cinematic)
                return true;
            if (Stage != KiraBtdStage.Implanted || HostUnitId != owner.Id)
                return false;

            var enemy = ResolveEnemyAttacker(sim, owner, source);
            if (enemy != null)
                RecordHostDamager(enemy.Id, remainingDamage);

            var killer = enemy ?? ResolveRecordedKillerFallback(sim, owner, owner);
            if (killer == null)
                return false;

            if (!hasPendingRewindHandoff)
                BeginBitesTheDustCinematic(sim, owner, killer);
            return Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || Stage != KiraBtdStage.Implanted || hasPendingRewindHandoff) return;
            if (owner == null || HostUnitId != owner.Id || damage <= 0.5f) return;

            var enemy = ResolveEnemyAttacker(sim, owner, source);
            if (enemy != null)
                RecordHostDamager(enemy.Id, damage);
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            float dt = Simulation.TickDt * caster.TimeScale;

            if (Stage == KiraBtdStage.Cinematic)
            {
                if (!caster.IsAlive)
                {
                    AbortCinematic(sim, caster);
                    return;
                }

                var host = HostUnitId >= 0 ? sim.GetUnit(HostUnitId) : null;
                if (sim.IsAuthority && host != null)
                    KeepHostAliveDuringCinematic(host);

                StageRemaining -= dt;
                if (StageRemaining <= Simulation.Epsilon)
                    FinishCinematicAndRewind(sim, caster);
                return;
            }

            if (Stage == KiraBtdStage.Implanted)
            {
                if (!caster.IsAlive)
                {
                    ClearImplantedState(sim, caster);
                    return;
                }

                var host = HostUnitId >= 0 ? sim.GetUnit(HostUnitId) : null;
                if (host == null)
                {
                    ClearImplantedState(sim, caster);
                    return;
                }

                if (sim.IsAuthority && !hasPendingRewindHandoff)
                {
                    bool hostDead = host.Kind == UnitKind.Master
                        ? host.MasterState == MasterState.Downed || !host.IsAlive
                        : !host.IsAlive;
                    if (hostDead)
                    {
                        var killer = ResolveRecordedKillerFallback(sim, caster, host);
                        if (killer != null)
                        {
                            BeginBitesTheDustCinematic(sim, caster, killer);
                            if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff)
                                return;
                        }
                        ClearImplantedState(sim, caster);
                        return;
                    }
                }
                else if (!host.IsAlive)
                {
                    ClearImplantedState(sim, caster);
                    return;
                }

                StageRemaining -= dt;
                if (StageRemaining <= Simulation.Epsilon)
                {
                    ClearImplantedState(sim, caster);
                    EmitCue(sim, caster, KiraCue.BtdCancel, caster.Position);
                }
                return;
            }

            if (Stage == KiraBtdStage.FateLoop)
            {
                if (!caster.IsAlive)
                {
                    BreakFateLoopOnDeath(sim, caster);
                    return;
                }

                if (StageRemaining > 0f)
                    StageRemaining = Math.Max(0f, StageRemaining - dt);

                if (StageRemaining <= Simulation.Epsilon && !HasActiveFatedExplosions(sim, caster))
                {
                    Stage = KiraBtdStage.None;
                    StageRemaining = 0f;
                    FateLoopTotalDuration = 0f;
                    HostUnitId = -1;
                    TriggerAttackerId = -1;
                }
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (Stage == KiraBtdStage.Cinematic)
                AbortCinematic(sim, caster);
            else if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);
            else if (Stage == KiraBtdStage.Implanted)
                ClearImplantedState(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Stage == KiraBtdStage.Cinematic)
                AbortCinematic(sim, caster);
            else if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);
            else if (Stage == KiraBtdStage.Implanted)
                ClearImplantedState(sim, caster);
        }

        void BeginBitesTheDustCinematic(Simulation sim, Unit caster, Unit killer)
        {
            if (!sim.IsAuthority || Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff || caster == null) return;
            int abilityIdx = AbilityIndexOn(caster);
            if (abilityIdx < 0) return;

            var host = HostUnitId >= 0 ? sim.GetUnit(HostUnitId) : null;
            if (killer != null)
                RecordHostDamager(killer.Id, 0f);

            int leadVictimId = killer != null
                ? killer.Id
                : (hostDamagerCount > 0 ? hostDamagerIds[hostDamagerCount - 1] : -1);
            float minAssistDamage = host != null && host.MaxHealth > 0f
                ? host.MaxHealth * (MinDoomDamagePercent / 100f)
                : 0f;

            pendingDoomedCount = 0;
            for (int i = 0; i < hostDamagerCount && pendingDoomedCount < MaxHostDamagers; i++)
            {
                int id = hostDamagerIds[i];
                if (id == leadVictimId || hostDamagerTotals[i] + 1e-3f >= minAssistDamage)
                    pendingDoomedVictimIds[pendingDoomedCount++] = id;
            }

            if (pendingDoomedCount <= 0)
                return;

            pendingPreRewindPosCount = 0;
            for (int i = 0; i < sim.Units.Count && pendingPreRewindPosCount < MaxRewindTrails; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.SharesOwnerHealth) continue;
                if (u.Kind != UnitKind.Hero && u.Kind != UnitKind.Master) continue;
                pendingPreRewindPositions[pendingPreRewindPosCount++] = new PreRewindUnitPos
                {
                    UnitId = u.Id,
                    Position = u.Position,
                };
            }

            var leadVictim = leadVictimId >= 0 ? sim.GetUnit(leadVictimId) : null;
            pendingTriggerAttackerId = leadVictimId;
            pendingElapsedSeconds = implantStartTick >= 0
                ? Math.Max(Simulation.TickDt, (sim.Tick - implantStartTick) * Simulation.TickDt)
                : ImplantDuration;
            preCinematicTick = sim.Tick;
            hasPendingRewindHandoff = true;

            Stage = KiraBtdStage.Cinematic;
            StageRemaining = CinematicDuration;
            TriggerAttackerId = leadVictimId;
            TriggerWorldPos = leadVictim != null ? leadVictim.Position : caster.Position;

            // Keep Stand and SHA dismissed and freeze combat across the world while the 3D cinematic plays out.
            KiraStandController.Of(caster)?.DismissStand(sim, caster, emitCue: false);
            KiraF.Of(caster)?.DismissForBtd(sim, caster);
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            caster.Knockback = null;
            caster.MoveTarget = null;
            caster.ClearBufferedOrders();
            caster.ClearPendingCast();

            caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier);
            caster.modifiers.Add(new KiraBtdTimeStopModifier
            {
                Parent = caster,
                Caster = caster,
                Remaining = CinematicDuration + 0.25f,
                PinnedScale = Math.Max(1f, caster.BaseTimeScale),
            });
            sim.SyncTimeScales();

            EmitCue(sim, caster, KiraCue.BtdCinematicStart, TriggerWorldPos);
        }

        void FinishCinematicAndRewind(Simulation sim, Unit caster)
        {
            if (caster == null) return;
            StageRemaining = 0f;
            if (!sim.IsAuthority) return;

            bool removedTs = caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0;
            if (removedTs) sim.SyncTimeScales();

            int abilityIdx = AbilityIndexOn(caster);
            if (abilityIdx < 0)
            {
                AbortCinematic(sim, caster);
                return;
            }

            long refTick = preCinematicTick >= 0 ? preCinematicTick : sim.Tick;
            if (!sim.RequestWorldRewind(caster, abilityIdx, referenceTick: refTick))
            {
                // Fallback when no pinned checkpoint existed (e.g. direct test without checkpoint): enter FateLoop cleanly.
                OnWorldRewound(sim, caster, pendingElapsedSeconds > 0f ? pendingElapsedSeconds : MinFateLoopDuration);
            }
        }

        void AbortCinematic(Simulation sim, Unit caster)
        {
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingElapsedSeconds = 0f;
            pendingDoomedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            if (caster != null && (sim == null || sim.IsAuthority))
            {
                if (caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0 && sim != null)
                    sim.SyncTimeScales();
            }
            ClearImplantedState(sim, caster);
        }

        public void OnWorldRewound(Simulation sim, Unit owner, float rewoundSeconds)
        {
            int killerId = pendingTriggerAttackerId;
            int doomedCount = pendingDoomedCount;
            int trailCount = pendingPreRewindPosCount;
            float elapsedBeforeDeath = Math.Max(rewoundSeconds, pendingElapsedSeconds);
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingElapsedSeconds = 0f;
            pendingDoomedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;

            if (owner != null && sim.IsAuthority)
            {
                if (owner.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0)
                    sim.SyncTimeScales();
                owner.MoveTarget = null;
                owner.ClearBufferedOrders();
                owner.ClearPendingCast();
            }

            RemoveAllHostModifiers(sim, owner);

            float loopDuration = Math.Clamp(elapsedBeforeDeath, MinFateLoopDuration, ImplantDuration);
            UsedThisRound = true;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(owner);
            Stage = KiraBtdStage.FateLoop;
            FateLoopTotalDuration = loopDuration;
            StageRemaining = loopDuration;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            implantStartTick = -1;
            hostDamagerCount = 0;

            // Killer Queen and SHA remain sealed during the entire FateLoop until the fated explosions detonate.
            KiraStandController.Of(owner)?.DismissStand(sim, owner, emitCue: false);
            KiraF.Of(owner)?.DismissForBtd(sim, owner);

            EmitCue(sim, owner, KiraCue.BtdTriggerEye, owner.Position);
            EmitCue(sim, owner, KiraCue.BtdWorldRewound, owner.Position);

            if (!sim.IsAuthority) return;

            int sourceIdx = AbilityIndexOn(owner);
            if (sourceIdx >= 0)
            {
                for (int i = 0; i < trailCount; i++)
                {
                    var rec = pendingPreRewindPositions[i];
                    var rewoundUnit = sim.GetUnit(rec.UnitId);
                    if (rewoundUnit == null || !rewoundUnit.IsAlive) continue;
                    if (Vector2.DistanceSquared(rec.Position, rewoundUnit.Position) < 40f * 40f) continue;
                    sim.EmitEvent(owner.Id, SimEventKind.AbilityCue, sourceIdx,
                        position: rec.Position, secondaryId: KiraCue.PackRewindTrail(rewoundUnit.Id));
                }
            }
            pendingPreRewindPositions.AsSpan().Clear();

            for (int i = 0; i < doomedCount; i++)
            {
                var victim = ResolvePostRewindEnemy(sim, owner, pendingDoomedVictimIds[i]);
                if (victim == null) continue;
                bool isKiller = killerId < 0 || victim.Id == killerId;
                AttachFatedExplosion(sim, owner, victim, sourceIdx, loopDuration, isKiller);
            }
            pendingDoomedVictimIds.AsSpan().Clear();
        }

        void AttachFatedExplosion(Simulation sim, Unit owner, Unit victim, int sourceIdx, float loopDuration, bool isKiller)
        {
            var mod = sim.ApplyModifier<KiraFatedExplosionModifier>(
                victim, owner, loopDuration, isDirect: false, bypassInvulnerability: true);
            if (mod == null) return;

            mod.TotalLoopDuration = loopDuration;
            mod.ElapsedInLoop = 0f;
            mod.FinalMaxHpPercent = isKiller ? FatedBlastMaxHpPercent : FatedAssistMaxHpPercent;
            mod.FinalStun = isKiller ? FatedBlastStunDuration : FatedAssistStunDuration;
            mod.FinalRadius = FatedBlastRadius;
            mod.SourceAbilityIndex = sourceIdx;
        }

        static bool HasActiveFatedExplosions(Simulation sim, Unit owner)
        {
            if (sim == null) return false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive) continue;
                for (int m = 0; m < u.modifiers.Count; m++)
                {
                    if (u.modifiers[m] is KiraFatedExplosionModifier fated
                        && (owner == null || fated.Caster == null || fated.Caster.Id == owner.Id))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static void CancelAllFatedExplosions(Simulation sim, Unit owner)
        {
            if (sim == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                for (int m = u.modifiers.Count - 1; m >= 0; m--)
                {
                    if (u.modifiers[m] is KiraFatedExplosionModifier fated
                        && (owner == null || fated.Caster == null || fated.Caster.Id == owner.Id))
                    {
                        u.modifiers.RemoveAt(m);
                    }
                }
            }
        }

        void BreakFateLoopOnDeath(Simulation sim, Unit owner)
        {
            Stage = KiraBtdStage.None;
            StageRemaining = 0f;
            FateLoopTotalDuration = 0f;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            implantStartTick = -1;
            hostDamagerCount = 0;
            CancelAllFatedExplosions(sim, owner);
            EmitCue(sim, owner, KiraCue.BtdLoopBroken, owner.Position);
        }

        void ClearImplantedState(Simulation sim, Unit caster)
        {
            if (sim != null && HostUnitId >= 0)
            {
                var host = sim.GetUnit(HostUnitId);
                RemoveHostModifierFromUnit(host, caster);
            }
            RemoveAllHostModifiers(sim, caster);
            if (sim != null && caster != null)
            {
                int abilityIdx = AbilityIndexOn(caster);
                if (abilityIdx >= 0)
                    sim.ClearWorldRewindCheckpoint(caster, abilityIdx);
            }
            Stage = KiraBtdStage.None;
            StageRemaining = 0f;
            FateLoopTotalDuration = 0f;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            implantStartTick = -1;
            preCinematicTick = -1;
            hostDamagerCount = 0;
        }

        static void KeepHostAliveDuringCinematic(Unit host)
        {
            if (host == null) return;
            if (host.Kind == UnitKind.Master)
            {
                if (host.Health <= 1.05f)
                    host.Health = Math.Min(host.MaxHealth, 2f);
            }
            else if (host.Health <= 0f)
            {
                host.Health = 1f;
            }
        }

        static bool IsHostLethalHit(Unit host, float damage) =>
            host.Kind == UnitKind.Master
                ? host.Health <= 1.01f && damage >= 1f
                : host.Health <= 0f;

        void RecordHostDamager(int unitId, float damage)
        {
            if (unitId < 0) return;
            float add = float.IsFinite(damage) && damage > 0f ? damage : 0f;
            for (int i = 0; i < hostDamagerCount; i++)
            {
                if (hostDamagerIds[i] == unitId)
                {
                    hostDamagerTotals[i] += add;
                    return;
                }
            }
            if (hostDamagerCount < MaxHostDamagers)
            {
                hostDamagerIds[hostDamagerCount] = unitId;
                hostDamagerTotals[hostDamagerCount] = add;
                hostDamagerCount++;
            }
        }

        static void RemoveAllHostModifiers(Simulation sim, Unit caster)
        {
            if (sim == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
                RemoveHostModifierFromUnit(sim.Units[i], caster);
        }

        static void RemoveHostModifierFromUnit(Unit unit, Unit caster)
        {
            if (unit == null) return;
            for (int m = unit.modifiers.Count - 1; m >= 0; m--)
            {
                if (unit.modifiers[m] is KiraBitesTheDustHostModifier mod
                    && (caster == null || mod.Caster == null || mod.Caster.Id == caster.Id))
                {
                    unit.modifiers.RemoveAt(m);
                }
            }
        }

        static Unit ResolveEnemyAttacker(Simulation sim, Unit caster, Unit rawSource)
        {
            if (sim == null || caster == null || rawSource == null) return null;
            var candidate = sim.GetHero(rawSource) ?? rawSource;
            if (candidate == caster || !sim.AreHostile(caster, candidate) || candidate.SharesOwnerHealth)
                return null;
            if (candidate.Kind == UnitKind.Ward || candidate.Kind == UnitKind.Objective)
                return null;
            return candidate;
        }

        Unit ResolveRecordedKillerFallback(Simulation sim, Unit caster, Unit host)
        {
            if (sim == null || caster == null) return null;
            if (host != null)
            {
                if (host.LastDamageSourceHeroId >= 0
                    && ResolveEnemyAttacker(sim, caster, sim.GetUnit(host.LastDamageSourceHeroId)) is Unit src)
                    return src;
                if (!host.IsAlive && host.DeathRecap.KillerHeroId >= 0
                    && ResolveEnemyAttacker(sim, caster, sim.GetUnit(host.DeathRecap.KillerHeroId)) is Unit killer)
                    return killer;
                if (implantStartTick >= 0)
                {
                    Unit latest = null;
                    long latestTick = implantStartTick;
                    foreach (var kv in host.recentDamageTicks)
                    {
                        if (kv.Value <= latestTick) continue;
                        var candidate = ResolveEnemyAttacker(sim, caster, sim.GetUnit(kv.Key));
                        if (candidate != null)
                        {
                            latestTick = kv.Value;
                            latest = candidate;
                        }
                    }
                    if (latest != null) return latest;
                }
            }
            for (int i = hostDamagerCount - 1; i >= 0; i--)
            {
                var recorded = ResolveEnemyAttacker(sim, caster, sim.GetUnit(hostDamagerIds[i]));
                if (recorded != null) return recorded;
            }
            return null;
        }

        static Unit ResolvePostRewindEnemy(Simulation sim, Unit owner, int attackerId)
        {
            if (sim == null || owner == null || attackerId < 0) return null;
            var u = sim.GetUnit(attackerId);
            if (u == null) return null;
            u = sim.GetHero(u) ?? u;
            if (u == null || !u.IsAlive || u.SharesOwnerHealth || !sim.AreHostile(owner, u)) return null;
            if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective) return null;
            return u;
        }

        int AbilityIndexOn(Unit owner) => owner != null ? owner.abilities.IndexOf(this) : -1;

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this)
                sim.CancelCast(caster, startCooldown: false);
            if (Stage == KiraBtdStage.Cinematic)
                AbortCinematic(sim, caster);
            else if (Stage == KiraBtdStage.Implanted)
                ClearImplantedState(sim, caster);
            else if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);
        }

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingElapsedSeconds = 0f;
            pendingDoomedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            if (caster != null && (sim == null || sim.IsAuthority))
            {
                if (caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0 && sim != null)
                    sim.SyncTimeScales();
            }
            ClearImplantedState(sim, caster);
            CancelAllFatedExplosions(sim, caster);
            UsedThisRound = false;
        }

        internal override bool HasSnapshotState =>
            Stage != KiraBtdStage.None
            || HostUnitId >= 0
            || TriggerAttackerId >= 0
            || StageRemaining > 0f
            || FateLoopTotalDuration > 0f
            || UsedThisRound
            || hostDamagerCount > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(HostUnitId);
            w.Write(TriggerAttackerId);
            Simulation.Write(w, TriggerWorldPos);
            w.Write(StageRemaining);
            w.Write(FateLoopTotalDuration);
            w.Write(UsedThisRound);
            w.Write(implantStartTick);
            w.Write(preCinematicTick);
            w.Write((byte)hostDamagerCount);
            for (int i = 0; i < hostDamagerCount; i++)
            {
                w.Write(hostDamagerIds[i]);
                w.Write(hostDamagerTotals[i]);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            int hostId = r.ReadInt32();
            int triggerId = r.ReadInt32();
            Vector2 triggerPos = Simulation.ReadFiniteVector(r, "KiraCombo trigger pos");
            float rem = r.ReadSingle();
            float loopTotal = r.ReadSingle();
            bool used = r.ReadBoolean();
            long startTick = r.ReadInt64();
            long preTick = r.ReadInt64();
            int count = r.ReadByte();

            if (stage > (byte)KiraBtdStage.Cinematic
                || hostId < -1 || hostId >= sim.Units.Count
                || triggerId < -1 || triggerId >= sim.Units.Count
                || !float.IsFinite(rem) || rem < 0f || rem > 60f
                || !float.IsFinite(loopTotal) || loopTotal < 0f || loopTotal > 60f
                || startTick < -1
                || preTick < -1
                || count > MaxHostDamagers)
                throw new InvalidDataException("Bad KiraCombo state.");

            Stage = (KiraBtdStage)stage;
            HostUnitId = hostId;
            TriggerAttackerId = triggerId;
            TriggerWorldPos = triggerPos;
            StageRemaining = rem;
            FateLoopTotalDuration = loopTotal;
            UsedThisRound = used;
            implantStartTick = startTick;
            preCinematicTick = preTick;
            hostDamagerCount = count;
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                float dmg = r.ReadSingle();
                if (id < 0 || id >= sim.Units.Count || !float.IsFinite(dmg) || dmg < 0f || dmg > 1_000_000f)
                    throw new InvalidDataException("Bad KiraCombo host damager entry.");
                hostDamagerIds[i] = id;
                hostDamagerTotals[i] = dmg;
            }
        }

        internal override void ResetSnapshotState()
        {
            Stage = KiraBtdStage.None;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            StageRemaining = 0f;
            FateLoopTotalDuration = 0f;
            UsedThisRound = false;
            implantStartTick = -1;
            preCinematicTick = -1;
            hostDamagerCount = 0;
        }

        public string SandboxSectionTitle => "BITES THE DUST (G)";

        public int GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets)
        {
            if (caster == null || presets.Length < 1) return 0;
            presets[0] = new SandboxPresetInfo(
                "Активировать Bites the Dust",
                "Мгновенно запускает ролик и петлю времени Bites the Dust на ближайшего живого вражеского героя.",
                isActive: Stage == KiraBtdStage.Cinematic,
                presetId: 0);
            return 1;
        }

        public void ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive) return;
            if (presetIndex != 0) return;
            if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff) return;

            Unit nearest = FindNearestEnemyHero(sim, caster);
            if (nearest == null) return;

            if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);

            if (Stage == KiraBtdStage.None)
            {
                KiraStandController.Of(caster)?.DismissStand(sim, caster, emitCue: false);
                KiraF.Of(caster)?.DismissForBtd(sim, caster);
                int abilityIdx = AbilityIndexOn(caster);
                if (abilityIdx >= 0)
                    sim.CaptureWorldRewindCheckpoint(caster, abilityIdx);
                HostUnitId = caster.Id;
                implantStartTick = sim.Tick;
                hostDamagerCount = 0;
            }

            BeginBitesTheDustCinematic(sim, caster, nearest);
        }

        static Unit FindNearestEnemyHero(Simulation sim, Unit caster)
        {
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.SharesOwnerHealth) continue;
                if (u.Kind != UnitKind.Hero) continue;
                if (!sim.AreHostile(caster, u)) continue;
                float dSq = Vector2.DistanceSquared(caster.Position, u.Position);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = u;
                }
            }
            return best;
        }
    }
}
