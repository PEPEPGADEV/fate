using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Yoshikage Kira G Combo — Killer Queen Third Bomb: Bites the Dust ("Третья бомба: Bites the Dust!"):
    /// Implants Killer Queen inside an aimed allied Hero / Kira's own Master within 850 u, or directly onto Kira himself
    /// at any HP when aimed near Kira, self-cast, or aimed away from allies (sealing Killer Queen Stand only while implanted).
    /// When an opposing unit deals lethal damage (preventing death!) or >= 35 cumulative damage to the implanted host,
    /// rewinds the authoritative combat world by ~4.0 s while keeping <see cref="Simulation.Tick"/> monotonic, unlocks
    /// Killer Queen so Kira can fight freely, and attaches <see cref="KiraFatedExplosionModifier"/> to the triggering enemy
    /// plus every enemy exploded in the erased timeline to replay echo blasts and detonate the 4.0 s fated cataclysm
    /// unless Kira is killed or presses G to recall Killer Queen early. Zero emblem nodes modify this combo.
    /// </summary>
    public sealed class KiraCombo : Ability, IWorldRewindProvider, IAllyDamageListener
    {
        public const string Name = "kira_g";
        public const int MaxExplosionHistory = 8;
        public const int MaxRewindTrails = 16;
        public const float DefaultCinematicDuration = 6.80f;
        public const float TriggerDamageThreshold = 35f;
        public const float AllySnapRadius = 240f;
        public const float MasterSnapRadius = 160f;
        const float DirectSelfClickRadius = 90f;
        const float ToggleGuardCooldown = 0.35f;
        const float FateLoopRecallGuard = 0.15f;
        const float TacticalUntriggeredCooldown = 12.0f;

        struct ExplosionRecord
        {
            public long Tick;
            public int VictimId;
        }

        struct PreRewindUnitPos
        {
            public int UnitId;
            public Vector2 Position;
        }

        public int CombatLevel { get; set; } = 3;
        public float ImplantCastRange { get; private set; } = 850f;
        public float ImplantDuration { get; private set; } = 7.0f;
        public float DesperationHpThreshold { get; private set; } = 1.0f;
        public float CinematicDuration { get; private set; } = DefaultCinematicDuration;
        public float RewindSeconds { get; private set; } = 4.0f;
        public float FateLoopDuration { get; private set; } = 4.0f;
        public float EchoDamageMultiplier { get; private set; } = 0.75f;
        public float FatedBlastDamageMultiplier { get; private set; } = 3.60f;
        public float FatedBlastStunDuration { get; private set; } = 1.10f;
        public float FatedBlastRadius { get; private set; } = 220f;

        public KiraBtdStage Stage { get; internal set; }
        public int HostUnitId { get; internal set; } = -1;
        public int ImplantedHostId => HostUnitId;
        public int TriggerAttackerId { get; internal set; } = -1;
        public Vector2 TriggerWorldPos { get; internal set; }
        public float StageRemaining { get; internal set; }
        public float CinematicElapsed => Stage == KiraBtdStage.Cinematic ? Math.Max(0f, CinematicDuration - StageRemaining) : 0f;
        public bool UsedThisRound { get; internal set; }

        float lastHostHealth;
        float cumulativeHostEnemyDamage;
        float fateLoopRecallGuardRemaining;
        int lastObservedAttackerId = -1;
        long preCinematicTick = -1;

        readonly ExplosionRecord[] explosionRing = new ExplosionRecord[MaxExplosionHistory];
        int explosionHead;
        int explosionCount;

        // Transient authority-only erased-timeline handoff across Cinematic -> RequestWorldRewind -> ReadState -> OnWorldRewound.
        bool hasPendingRewindHandoff;
        int pendingTriggerAttackerId = -1;
        long pendingPreRewindTick = -1;
        int pendingCapturedCount;
        readonly ExplosionRecord[] pendingCapturedExplosions = new ExplosionRecord[MaxExplosionHistory];
        int pendingPreRewindPosCount;
        readonly PreRewindUnitPos[] pendingPreRewindPositions = new PreRewindUnitPos[MaxRewindTrails];

        /// <summary>Killer Queen is sealed inside the host while <see cref="KiraBtdStage.Implanted"/> or <see cref="KiraBtdStage.Cinematic"/>; unlocked during <see cref="KiraBtdStage.FateLoop"/>.</summary>
        public bool LocksStand => Stage == KiraBtdStage.Implanted || Stage == KiraBtdStage.Cinematic;

        public static KiraCombo Of(Unit owner) => owner?.FindAbility<KiraCombo>();

        public static KiraCombo FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            float F(string key, float def) => Kv1.Float(v, key, def);
            _ = F("desperation_hp_threshold", 1.0f);
            return new KiraCombo
            {
                CombatLevel = Math.Max(1, (int)Kv1.Float(kv, "CombatLevel", 3f)),
                CastTime = Math.Max(0f, F("custom_cast_time", 0.24f)),
                Cooldown = Math.Max(1f, F("custom_cooldown", 500.0f)),
                ImplantCastRange = Math.Clamp(F("cast_range", 850f), 150f, 3000f),
                ImplantDuration = Math.Clamp(F("implant_duration", 7.0f), 1.0f, 30.0f),
                DesperationHpThreshold = 1.0f,
                CinematicDuration = Math.Clamp(F("cinematic_duration", DefaultCinematicDuration), 1.5f, 10.0f),
                RewindSeconds = Math.Clamp(F("rewind_seconds", 4.0f), 1.0f, 4.0f),
                FateLoopDuration = Math.Clamp(F("fate_loop_duration", 4.0f), 1.0f, 10.0f),
                EchoDamageMultiplier = Math.Max(0f, F("echo_damage_multiplier", 0.75f)),
                FatedBlastDamageMultiplier = Math.Max(0f, F("fated_blast_damage_multiplier", 3.60f)),
                FatedBlastStunDuration = Math.Clamp(F("fated_blast_stun_duration", 1.10f), 0f, 5.0f),
                FatedBlastRadius = Math.Clamp(F("fated_blast_radius", 220f), 60f, 1000f),
            };
        }

        public override bool IsCombo => true;
        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => ImplantCastRange;
        public override float AreaHint => FatedBlastRadius;
        public override bool IsToggleOn(Unit caster) => Stage != KiraBtdStage.None;
        public override float CastTimeFor(Unit caster) => Stage == KiraBtdStage.None ? CastTime : 0f;
        protected override float MinCastTime => 0f;

        public override bool RequiresUnitTargetFor(Unit caster) => false;
        public override bool AllowsOptionalUnitTarget(Unit caster) => Stage == KiraBtdStage.None;
        public override bool AllowsPointTarget(Unit caster) => true;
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
            Stage == KiraBtdStage.Cinematic
                ? false
                : Stage == KiraBtdStage.FateLoop
                    ? fateLoopRecallGuardRemaining <= 0f
                    : base.IsReadyFor(caster);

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
            if (Stage == KiraBtdStage.Cinematic) return false;
            if (Stage != KiraBtdStage.None) return true;
            return !IsLocked(sim, caster) && !IsExhausted(sim, caster);
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            if (Stage == KiraBtdStage.Cinematic) return false;
            if (Stage != KiraBtdStage.None) return true;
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
            if (Stage == KiraBtdStage.FateLoop && FateLoopDuration > 1e-4f)
            {
                remainingSeconds = Math.Max(0f, StageRemaining);
                return Math.Clamp(remainingSeconds / FateLoopDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public void RecordVictimExplosion(long tick, int victimId)
        {
            if (tick < 0 || victimId < 0) return;
            explosionRing[explosionHead] = new ExplosionRecord { Tick = tick, VictimId = victimId };
            explosionHead = (explosionHead + 1) % MaxExplosionHistory;
            if (explosionCount < MaxExplosionHistory)
                explosionCount++;
        }

        public bool ShouldRecordWorldRewind(Simulation sim, Unit owner) =>
            owner != null
            && owner.IsAlive
            && Stage != KiraBtdStage.Cinematic
            && (CooldownRemaining <= 0f || Stage == KiraBtdStage.Implanted)
            && (sim == null || !sim.Rounds.Enabled || sim.Wtf || owner.HasItem(ItemId.KiraRelic));

        public bool IsDesperationSelfAllowed(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive;

        static bool IsValidAllyHost(Simulation sim, Unit caster, Unit candidate)
        {
            if (caster == null || candidate == null || candidate == caster || !candidate.IsAlive || candidate.IsHiddenFromMap)
                return false;
            if (candidate.Team != caster.Team || candidate.SharesOwnerHealth)
                return false;
            if (candidate.Kind == UnitKind.Hero)
                return sim == null || !sim.IsBenchedInDuel(candidate);
            if (candidate.Kind == UnitKind.Master)
                return candidate.OwnerUnitId == caster.Id && candidate.MasterState == MasterState.Active;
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
            float masterSnapSq = MasterSnapRadius * MasterSnapRadius;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!IsValidAllyHost(sim, caster, u)) continue;
                if (Vector2.DistanceSquared(caster.Position, u.Position) > rangeSq) continue;

                float maxSnapSq = u.Kind == UnitKind.Master ? masterSnapSq : heroSnapSq;
                float clickSq = Vector2.DistanceSquared(target.Point, u.Position);
                if (clickSq > maxSnapSq || clickSq >= bestClickDistSq) continue;
                if (directSelfAim && selfClickSq < clickSq) continue;

                bestAlly = u;
                bestClickDistSq = clickSq;
            }

            return bestAlly ?? caster;
        }

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown && Stage == KiraBtdStage.None)
                CooldownRemaining = sim.Wtf ? 0f : TacticalUntriggeredCooldown;
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (Stage == KiraBtdStage.None)
            {
                CooldownRemaining = sim.Wtf ? 0f : ToggleGuardCooldown;
            }
            else if (Stage == KiraBtdStage.Implanted)
            {
                CooldownRemaining = sim.Wtf ? 0f : TacticalUntriggeredCooldown;
            }
            else if (Stage == KiraBtdStage.FateLoop)
            {
                // Preserve the already-spent 500 s cooldown when manually breaking the Fate Loop.
                if (sim.Wtf)
                    CooldownRemaining = 0f;
                else if (CooldownRemaining <= 0f)
                    CooldownRemaining = EffectiveCooldown(caster);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Stage == KiraBtdStage.Implanted)
            {
                ClearImplantedState(sim, startTacticalCooldown: true, caster);
                EmitCue(sim, caster, KiraCue.BtdCancel, caster.Position);
                return;
            }

            if (Stage == KiraBtdStage.FateLoop)
            {
                Stage = KiraBtdStage.None;
                StageRemaining = 0f;
                HostUnitId = -1;
                fateLoopRecallGuardRemaining = 0f;
                CancelAllFatedExplosions(sim, caster);
                EmitCue(sim, caster, KiraCue.BtdLoopBroken, caster.Position);
                if (!sim.Wtf && CooldownRemaining <= 0f)
                    CooldownRemaining = EffectiveCooldown(caster);
                return;
            }

            var host = ResolveHostFromTarget(sim, caster, target);
            if (host == null)
            {
                CooldownRemaining = 0f;
                return;
            }

            // Killer Queen enters the host: dismiss Kira's active Stand while implanted.
            KiraStandController.Of(caster)?.DismissStand(sim, caster, emitCue: true);

            bool isSelf = host.Id == caster.Id;
            Stage = KiraBtdStage.Implanted;
            StageRemaining = ImplantDuration;
            HostUnitId = host.Id;
            lastHostHealth = host.Health;
            cumulativeHostEnemyDamage = 0f;
            lastObservedAttackerId = -1;
            CooldownRemaining = sim.Wtf ? 0f : ToggleGuardCooldown;

            if (sim.IsAuthority)
            {
                var mod = sim.ApplyModifier<KiraBitesTheDustHostModifier>(
                    host, caster, ImplantDuration + 0.5f, isDirect: false, bypassInvulnerability: true);
                if (mod != null)
                    mod.IsDesperationSelf = isSelf;
            }

            EmitCue(sim, caster, KiraCue.BtdImplant, host.Position);
        }

        void IAllyDamageListener.OnAllyHeroDamaged(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, float damage)
        {
            if (!sim.IsAuthority || allyVictim == null || allyVictim.Id != HostUnitId)
                return;

            if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff)
            {
                if (allyVictim.Health <= 0f)
                    allyVictim.Health = 1f;
                lastHostHealth = allyVictim.Health;
                return;
            }
            if (Stage != KiraBtdStage.Implanted)
                return;

            if (damage <= 0.5f && allyVictim.Health > 0f)
                return;

            var enemy = ResolveEnemyAttacker(sim, owner, attacker);
            if (enemy == null)
                return;

            lastObservedAttackerId = enemy.Id;
            cumulativeHostEnemyDamage += Math.Max(0f, damage);
            bool lethal = allyVictim.Health <= 0f
                || (allyVictim.Kind == UnitKind.Master && allyVictim.Health <= 1.01f && damage >= 1f);

            if (lethal || cumulativeHostEnemyDamage >= TriggerDamageThreshold)
            {
                BeginBitesTheDustCinematic(sim, owner, enemy);
                if ((Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff) && allyVictim.Health <= 0f)
                    allyVictim.Health = 1f;
            }
            lastHostHealth = allyVictim.Health;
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
            if (enemy == null)
                return false;

            lastObservedAttackerId = enemy.Id;
            if (!hasPendingRewindHandoff)
                BeginBitesTheDustCinematic(sim, owner, enemy);
            return Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff;
        }

        internal override void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
        {
            if (!sim.IsAuthority || Stage != KiraBtdStage.Implanted || hasPendingRewindHandoff) return;
            if (owner == null || HostUnitId != owner.Id || damage <= 0.5f) return;
            var enemy = ResolveEnemyAttacker(sim, owner, source);
            if (enemy == null) return;

            lastObservedAttackerId = enemy.Id;
            cumulativeHostEnemyDamage += damage;
            lastHostHealth = owner.Health;
            if (owner.Health <= 0f || cumulativeHostEnemyDamage >= TriggerDamageThreshold)
                BeginBitesTheDustCinematic(sim, owner, enemy);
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
                if (sim.IsAuthority && host != null && host.Health <= 0f)
                    host.Health = 1f;

                StageRemaining -= dt;
                if (StageRemaining <= Simulation.Epsilon)
                    FinishCinematicAndRewind(sim, caster);
                return;
            }

            if (Stage == KiraBtdStage.Implanted)
            {
                if (!caster.IsAlive)
                {
                    ClearImplantedState(sim, startTacticalCooldown: false, caster);
                    return;
                }

                var host = HostUnitId >= 0 ? sim.GetUnit(HostUnitId) : null;
                if (host == null)
                {
                    ClearImplantedState(sim, startTacticalCooldown: true, caster);
                    return;
                }

                if (sim.IsAuthority && !hasPendingRewindHandoff)
                {
                    float lostHp = lastHostHealth - host.Health;
                    bool hostDied = !host.IsAlive;
                    if (lostHp > 0.5f || hostDied)
                    {
                        var attacker = ResolveHostAttackerFallback(sim, caster, host);
                        if (attacker != null)
                        {
                            cumulativeHostEnemyDamage += Math.Max(0f, lostHp);
                            if (hostDied || host.Health <= 0f || cumulativeHostEnemyDamage >= TriggerDamageThreshold)
                                BeginBitesTheDustCinematic(sim, caster, attacker);
                        }
                    }
                    lastHostHealth = host.Health;
                    if (Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff)
                        return;
                }
                else
                {
                    lastHostHealth = host.Health;
                }

                if (!host.IsAlive)
                {
                    ClearImplantedState(sim, startTacticalCooldown: true, caster);
                    return;
                }

                StageRemaining -= dt;
                if (StageRemaining <= Simulation.Epsilon)
                {
                    ClearImplantedState(sim, startTacticalCooldown: true, caster);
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

                if (fateLoopRecallGuardRemaining > 0f)
                    fateLoopRecallGuardRemaining = Math.Max(0f, fateLoopRecallGuardRemaining - dt);

                StageRemaining -= dt;
                if (StageRemaining <= Simulation.Epsilon)
                {
                    Stage = KiraBtdStage.None;
                    StageRemaining = 0f;
                    HostUnitId = -1;
                    TriggerAttackerId = -1;
                    fateLoopRecallGuardRemaining = 0f;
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
                ClearImplantedState(sim, startTacticalCooldown: false, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (Stage == KiraBtdStage.Cinematic)
                AbortCinematic(sim, caster);
            else if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);
            else if (Stage == KiraBtdStage.Implanted)
                ClearImplantedState(sim, startTacticalCooldown: false, caster);
        }

        void BeginBitesTheDustCinematic(Simulation sim, Unit caster, Unit attacker)
        {
            if (!sim.IsAuthority || Stage == KiraBtdStage.Cinematic || hasPendingRewindHandoff || caster == null) return;
            int abilityIdx = AbilityIndexOn(caster);
            if (abilityIdx < 0) return;

            long windowTicks = Math.Max(1L, (long)MathF.Round(RewindSeconds * Simulation.TickRate)) + Simulation.RewindCheckpointIntervalTicks;
            long minTick = sim.Tick - windowTicks;

            pendingCapturedCount = 0;
            int oldest = (explosionHead - explosionCount + MaxExplosionHistory) % MaxExplosionHistory;
            for (int k = 0; k < explosionCount; k++)
            {
                var rec = explosionRing[(oldest + k) % MaxExplosionHistory];
                if (rec.VictimId < 0 || rec.Tick < minTick || rec.Tick > sim.Tick) continue;
                var recUnit = sim.GetUnit(rec.VictimId);
                if (recUnit != null && recUnit.SharesOwnerHealth && sim.GetHero(recUnit) is Unit recOwnerHero)
                    rec.VictimId = recOwnerHero.Id;
                pendingCapturedExplosions[pendingCapturedCount++] = rec;
            }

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

            pendingTriggerAttackerId = attacker?.Id ?? -1;
            pendingPreRewindTick = sim.Tick;
            preCinematicTick = sim.Tick;
            hasPendingRewindHandoff = true;

            Stage = KiraBtdStage.Cinematic;
            StageRemaining = CinematicDuration;
            TriggerAttackerId = pendingTriggerAttackerId;
            TriggerWorldPos = attacker != null ? attacker.Position : caster.Position;

            // Dismiss any active Stand and freeze combat across the world while the 3D cinematic plays out.
            KiraStandController.Of(caster)?.DismissStand(sim, caster, emitCue: false);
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
            if (!sim.RequestWorldRewind(caster, abilityIdx, RewindSeconds, referenceTick: refTick))
            {
                // Fallback when no checkpoint existed yet (e.g. instant trigger on tick 0): enter FateLoop cleanly.
                OnWorldRewound(sim, caster, RewindSeconds);
            }
        }

        void AbortCinematic(Simulation sim, Unit caster)
        {
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingPreRewindTick = -1;
            pendingCapturedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            if (caster != null && (sim == null || sim.IsAuthority))
            {
                if (caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0 && sim != null)
                    sim.SyncTimeScales();
            }
            ClearImplantedState(sim, startTacticalCooldown: false, caster);
        }

        public void OnWorldRewound(Simulation sim, Unit owner, float rewoundSeconds)
        {
            int triggerAttackerId = pendingTriggerAttackerId;
            long preRewindTick = pendingPreRewindTick >= 0 ? pendingPreRewindTick : sim.Tick;
            int capturedCount = pendingCapturedCount;
            int trailCount = pendingPreRewindPosCount;
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingPreRewindTick = -1;
            pendingCapturedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;

            if (owner != null && sim.IsAuthority)
            {
                if (owner.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0)
                    sim.SyncTimeScales();
            }

            RemoveAllHostModifiers(sim, owner);

            UsedThisRound = true;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(owner);
            Stage = KiraBtdStage.FateLoop;
            StageRemaining = FateLoopDuration;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            lastHostHealth = 0f;
            cumulativeHostEnemyDamage = 0f;
            lastObservedAttackerId = -1;
            fateLoopRecallGuardRemaining = FateLoopRecallGuard;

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

            long rewoundTicks = Math.Max(1L, (long)MathF.Round(rewoundSeconds * Simulation.TickRate));
            long windowStartTick = preRewindTick - rewoundTicks;
            float maxClampTime = Math.Max(0.35f, FateLoopDuration - 0.35f);

            var triggerUnit = ResolvePostRewindEnemy(sim, owner, triggerAttackerId);
            Span<float> echoTimes = stackalloc float[KiraFatedExplosionModifier.MaxEchoes];

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var unit = sim.Units[i];
                if (!unit.IsAlive || unit.SharesOwnerHealth || unit.Team == owner.Team) continue;
                if (unit.Kind == UnitKind.Ward || unit.Kind == UnitKind.Objective) continue;

                bool isTriggerVictim = triggerUnit != null && unit.Id == triggerUnit.Id;
                int echoCount = CollectVictimEchoes(unit.Id, capturedCount, windowStartTick, preRewindTick, maxClampTime, echoTimes);
                if (!isTriggerVictim && echoCount <= 0)
                    continue;

                AttachFatedExplosion(sim, owner, unit, sourceIdx, echoTimes.Slice(0, echoCount));
            }
            pendingCapturedExplosions.AsSpan().Clear();
        }

        int CollectVictimEchoes(int victimId, int capturedCount, long windowStartTick, long preRewindTick, float maxClampTime, Span<float> dest)
        {
            int count = 0;
            for (int i = 0; i < capturedCount; i++)
            {
                var rec = pendingCapturedExplosions[i];
                if (rec.VictimId != victimId || rec.Tick < windowStartTick || rec.Tick > preRewindTick)
                    continue;
                float relSeconds = (rec.Tick - windowStartTick) * Simulation.TickDt;
                float clamped = Math.Clamp(relSeconds, 0.35f, maxClampTime);

                bool duplicate = false;
                for (int j = 0; j < count; j++)
                {
                    if (MathF.Abs(dest[j] - clamped) < 0.08f)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;

                dest[count++] = clamped;
                if (count >= dest.Length) break;
            }

            // Insertion sort ascending so echoes fire chronologically.
            for (int i = 1; i < count; i++)
            {
                float key = dest[i];
                int j = i - 1;
                while (j >= 0 && dest[j] > key)
                {
                    dest[j + 1] = dest[j];
                    j--;
                }
                dest[j + 1] = key;
            }
            return count;
        }

        void AttachFatedExplosion(Simulation sim, Unit owner, Unit victim, int sourceIdx, ReadOnlySpan<float> echoes)
        {
            var mod = sim.ApplyModifier<KiraFatedExplosionModifier>(
                victim, owner, FateLoopDuration, isDirect: false, bypassInvulnerability: true);
            if (mod == null) return;

            mod.TotalLoopDuration = FateLoopDuration;
            mod.ElapsedInLoop = 0f;
            mod.EchoCount = (byte)Math.Min(echoes.Length, KiraFatedExplosionModifier.MaxEchoes);
            mod.FiredEchoMask = 0;
            mod.EchoAt0 = mod.EchoAt1 = mod.EchoAt2 = mod.EchoAt3 = -1f;
            for (int i = 0; i < mod.EchoCount; i++)
                mod.SetEchoAt(i, echoes[i]);
            mod.EchoDamage = EchoDamageMultiplier * owner.Intelligence;
            mod.FinalDamage = FatedBlastDamageMultiplier * owner.Intelligence;
            mod.FinalStun = FatedBlastStunDuration;
            mod.FinalRadius = FatedBlastRadius;
            mod.SourceAbilityIndex = sourceIdx;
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
            HostUnitId = -1;
            fateLoopRecallGuardRemaining = 0f;
            CancelAllFatedExplosions(sim, owner);
            EmitCue(sim, owner, KiraCue.BtdLoopBroken, owner.Position);
        }

        void ClearImplantedState(Simulation sim, bool startTacticalCooldown, Unit caster)
        {
            if (sim != null && HostUnitId >= 0)
            {
                var host = sim.GetUnit(HostUnitId);
                RemoveHostModifierFromUnit(host, caster);
            }
            RemoveAllHostModifiers(sim, caster);
            Stage = KiraBtdStage.None;
            StageRemaining = 0f;
            HostUnitId = -1;
            lastHostHealth = 0f;
            cumulativeHostEnemyDamage = 0f;
            lastObservedAttackerId = -1;
            if (startTacticalCooldown && caster != null)
                CooldownRemaining = sim != null && sim.Wtf ? 0f : TacticalUntriggeredCooldown;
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
            if (candidate == caster || candidate.Team == caster.Team)
                return null;
            return candidate;
        }

        Unit ResolveHostAttackerFallback(Simulation sim, Unit caster, Unit host)
        {
            if (lastObservedAttackerId >= 0 && ResolveEnemyAttacker(sim, caster, sim.GetUnit(lastObservedAttackerId)) is Unit obs)
                return obs;
            if (host.LastDamageSourceHeroId >= 0 && ResolveEnemyAttacker(sim, caster, sim.GetUnit(host.LastDamageSourceHeroId)) is Unit src)
                return src;
            if (!host.IsAlive && host.DeathRecap.KillerHeroId >= 0
                && ResolveEnemyAttacker(sim, caster, sim.GetUnit(host.DeathRecap.KillerHeroId)) is Unit killer)
                return killer;

            // Master damage fallback (Master HP pool does not record LastDamageSourceHeroId).
            Unit best = null;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Team == caster.Team || u.SharesOwnerHealth) continue;
                if (u.Kind != UnitKind.Hero) continue;
                float dSq = Vector2.DistanceSquared(host.Position, u.Position);
                if (dSq < bestDistSq)
                {
                    best = u;
                    bestDistSq = dSq;
                }
            }
            return best;
        }

        static Unit ResolvePostRewindEnemy(Simulation sim, Unit owner, int attackerId)
        {
            if (sim == null || attackerId < 0) return null;
            var u = sim.GetUnit(attackerId);
            if (u == null) return null;
            u = sim.GetHero(u) ?? u;
            return u != null && u.IsAlive && u.Team != owner.Team ? u : null;
        }

        int AbilityIndexOn(Unit owner) => owner != null ? owner.abilities.IndexOf(this) : -1;

        internal override void ForceEndCombo(Simulation sim, Unit caster)
        {
            if (caster != null && caster.Casting == this)
                sim.CancelCast(caster, startCooldown: false);
            if (Stage == KiraBtdStage.Cinematic)
                AbortCinematic(sim, caster);
            else if (Stage == KiraBtdStage.Implanted)
                ClearImplantedState(sim, startTacticalCooldown: true, caster);
            else if (Stage == KiraBtdStage.FateLoop)
                BreakFateLoopOnDeath(sim, caster);
        }

        internal override void ResetRoundUsage() => UsedThisRound = false;

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            hasPendingRewindHandoff = false;
            pendingTriggerAttackerId = -1;
            pendingPreRewindTick = -1;
            pendingCapturedCount = 0;
            pendingPreRewindPosCount = 0;
            preCinematicTick = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            if (caster != null && (sim == null || sim.IsAuthority))
            {
                if (caster.modifiers.RemoveAll(m => m is KiraBtdTimeStopModifier) > 0 && sim != null)
                    sim.SyncTimeScales();
            }
            ClearImplantedState(sim, startTacticalCooldown: false, caster);
            CancelAllFatedExplosions(sim, caster);
            UsedThisRound = false;
            explosionHead = 0;
            explosionCount = 0;
        }

        internal override bool HasSnapshotState =>
            Stage != KiraBtdStage.None
            || HostUnitId >= 0
            || TriggerAttackerId >= 0
            || StageRemaining > 0f
            || UsedThisRound
            || explosionCount > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            w.Write(HostUnitId);
            w.Write(TriggerAttackerId);
            Simulation.Write(w, TriggerWorldPos);
            w.Write(StageRemaining);
            w.Write(UsedThisRound);
            w.Write(lastHostHealth);
            w.Write(cumulativeHostEnemyDamage);
            w.Write(fateLoopRecallGuardRemaining);
            w.Write(lastObservedAttackerId);
            w.Write(preCinematicTick);
            w.Write((byte)explosionCount);
            int oldest = (explosionHead - explosionCount + MaxExplosionHistory) % MaxExplosionHistory;
            for (int i = 0; i < explosionCount; i++)
            {
                var rec = explosionRing[(oldest + i) % MaxExplosionHistory];
                w.Write(rec.Tick);
                w.Write(rec.VictimId);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte stage = r.ReadByte();
            int hostId = r.ReadInt32();
            int triggerId = r.ReadInt32();
            Vector2 triggerPos = Simulation.ReadFiniteVector(r, "KiraCombo trigger pos");
            float rem = r.ReadSingle();
            bool used = r.ReadBoolean();
            float hostHp = r.ReadSingle();
            float cumHostDmg = r.ReadSingle();
            float guardRem = r.ReadSingle();
            int obsAttacker = r.ReadInt32();
            long preTick = r.ReadInt64();
            int count = r.ReadByte();

            if (stage > (byte)KiraBtdStage.Cinematic
                || hostId < -1 || hostId >= sim.Units.Count
                || triggerId < -1 || triggerId >= sim.Units.Count
                || !float.IsFinite(rem) || rem < 0f || rem > 60f
                || !float.IsFinite(hostHp) || hostHp < 0f || hostHp > 1000000f
                || !float.IsFinite(cumHostDmg) || cumHostDmg < 0f || cumHostDmg > 1000000f
                || !float.IsFinite(guardRem) || guardRem < 0f || guardRem > 10f
                || obsAttacker < -1 || obsAttacker >= sim.Units.Count
                || preTick < -1
                || count > MaxExplosionHistory)
                throw new InvalidDataException("Bad KiraCombo state.");

            Stage = (KiraBtdStage)stage;
            HostUnitId = hostId;
            TriggerAttackerId = triggerId;
            TriggerWorldPos = triggerPos;
            StageRemaining = rem;
            UsedThisRound = used;
            lastHostHealth = hostHp;
            cumulativeHostEnemyDamage = cumHostDmg;
            fateLoopRecallGuardRemaining = guardRem;
            lastObservedAttackerId = obsAttacker;
            preCinematicTick = preTick;

            explosionHead = 0;
            explosionCount = count;
            for (int i = 0; i < count; i++)
            {
                long tick = r.ReadInt64();
                int victimId = r.ReadInt32();
                if (tick < 0 || victimId < -1 || victimId >= sim.Units.Count)
                    throw new InvalidDataException("Bad KiraCombo explosion record.");
                explosionRing[i] = new ExplosionRecord { Tick = tick, VictimId = victimId };
            }
            explosionHead = count % MaxExplosionHistory;
        }

        internal override void ResetSnapshotState()
        {
            Stage = KiraBtdStage.None;
            HostUnitId = -1;
            TriggerAttackerId = -1;
            TriggerWorldPos = default;
            StageRemaining = 0f;
            UsedThisRound = false;
            lastHostHealth = 0f;
            cumulativeHostEnemyDamage = 0f;
            fateLoopRecallGuardRemaining = 0f;
            lastObservedAttackerId = -1;
            preCinematicTick = -1;
            explosionHead = 0;
            explosionCount = 0;
        }
    }
}
