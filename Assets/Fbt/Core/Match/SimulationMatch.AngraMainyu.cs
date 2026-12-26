using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        bool forceNextAngraMainyu;
        bool suppressNextAngraBriefing;
        internal bool IsStartingForcedAngraMainyu => forceNextAngraMainyu;

        public int CountDarkSakurasInMatch()
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Master && units[i].Loadout == Loadouts.DarkSakura)
                    count++;
            return count;
        }

        public bool HasAnyDarkSakuraInMatch() => CountDarkSakurasInMatch() > 0;

        /// <summary>
        /// Refreshes <see cref="AngraMainyuEventState.SakuraCount"/> from live units so scaled stage thresholds
        /// stay in sync across spawns, loadout swaps, match resets, and snapshot restores.
        /// </summary>
        internal void SyncSakuraCount(bool evaluateStage = false)
        {
            var state = Rounds.AngraMainyu;
            state.SakuraCount = (byte)Math.Min(255, CountDarkSakurasInMatch());
            if (evaluateStage && IsAuthority)
                AdvanceSakuraStageIfNeeded(sourceMaster: null);
        }

        /// <summary>
        /// Credits damage dealt by a player whose Master is Dark Sakura to the match-wide shared
        /// 5-stage Sakura evolution meter (5k / 15k / 25k / 40k / 65k per Dark Sakura in the match).
        /// </summary>
        internal void CreditSakuraEvolutionDamage(Unit attackerHero, float delta)
        {
            if (!IsAuthority || attackerHero == null || MathF.Abs(delta) <= 1e-4f) return;
            var master = GetMaster(attackerHero);
            if (master == null || master.Loadout != Loadouts.DarkSakura) return;
            AddSakuraStageDamage(delta, master);
        }

        /// <summary>
        /// Authoritatively adds (or refunds on negative shared-pair split) progress to the shared
        /// Dark Sakura 5-stage evolution meter. Reaching stages 1..5 immediately grants +1 max Seal
        /// to every Dark Sakura Master; stage 3 unlocks Dark Sakura's true model; stage 5 queues
        /// the Angra Mainyu special event for the next eligible round (once per match).
        /// </summary>
        public void AddSakuraStageDamage(float delta, Unit sourceMaster = null)
        {
            if (!IsAuthority || !float.IsFinite(delta) || MathF.Abs(delta) <= 1e-4f) return;
            SyncSakuraCount();
            var state = Rounds.AngraMainyu;
            float floor = MathF.Min(state.CurrentStageFloor, state.SharedSakuraDamage);
            float nextDmg = state.SharedSakuraDamage + delta;
            if (delta < 0f) nextDmg = MathF.Max(floor, nextDmg);
            state.SharedSakuraDamage = Math.Clamp(nextDmg, 0f, 100_000_000f);

            AdvanceSakuraStageIfNeeded(sourceMaster);
        }

        void AdvanceSakuraStageIfNeeded(Unit sourceMaster)
        {
            var state = Rounds.AngraMainyu;
            byte prevStage = state.SakuraStage;
            byte computed = state.ComputeStageForCurrentCount(state.SharedSakuraDamage);
            if (computed <= prevStage) return;

            state.SakuraStage = computed;
            SyncAllDarkSakuraMaxMana();

            var anchorMaster = sourceMaster;
            if (anchorMaster == null)
            {
                for (int i = 0; i < units.Count; i++)
                    if (units[i].Kind == UnitKind.Master && units[i].Loadout == Loadouts.DarkSakura)
                    {
                        anchorMaster = units[i];
                        break;
                    }
            }
            var anchorHero = anchorMaster != null ? GetHero(anchorMaster) : null;
            Vector2 cuePos = anchorHero != null ? anchorHero.Position : (anchorMaster != null ? anchorMaster.Position : default);
            int cueUnitId = anchorMaster != null ? anchorMaster.Id : -1;

            EmitEvent(cueUnitId, SimEventKind.AngraCue, abilityIndex: computed, position: cuePos, secondaryId: AngraCueKind.StageUp);

            if (prevStage < AngraMainyuEventState.SakuraModelUnlockStage && computed >= AngraMainyuEventState.SakuraModelUnlockStage)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var m = units[i];
                    if (m.Kind != UnitKind.Master || m.Loadout != Loadouts.DarkSakura) continue;
                    var h = GetHero(m);
                    EmitEvent(m.Id, SimEventKind.AngraCue, abilityIndex: computed, position: h != null ? h.Position : m.Position, secondaryId: AngraCueKind.Stage3Awaken);
                }
            }

            if (prevStage < AngraMainyuEventState.MaxStage && computed >= AngraMainyuEventState.MaxStage)
            {
                if (AngraMainyuEventState.AutoSpawnInMatchesEnabled && !state.EventConsumed && !state.Active)
                    state.EventPending = true;
                EmitEvent(cueUnitId, SimEventKind.AngraCue, abilityIndex: computed, position: cuePos, secondaryId: AngraCueKind.Stage5RitualReady);
            }
        }

        internal void SyncAllDarkSakuraMaxMana()
        {
            int roundNum = Rounds.Enabled ? Math.Max(1, Rounds.RoundNumber) : 1;
            int stageBonus = Rounds.AngraMainyu.SakuraStage;
            for (int i = 0; i < units.Count; i++)
            {
                var m = units[i];
                if (m.Kind != UnitKind.Master || m.Loadout != Loadouts.DarkSakura) continue;
                int shards = MasterCoreAbility.Of(m)?.DevouredGrailShards ?? 0;
                int targetMax = MasterCore.MaxManaForRound(m.Loadout, roundNum, m.MasterUpgraded, shards + stageBonus);
                if (targetMax > 0 && targetMax != m.MasterMaxMana)
                {
                    m.MasterMaxMana = targetMax;
                    if (m.MasterMana > m.MasterMaxMana) m.MasterMana = m.MasterMaxMana;
                }
            }
        }

        internal bool ShouldTriggerAngraMainyuRound() =>
            forceNextAngraMainyu
            || (AngraMainyuEventState.AutoSpawnInMatchesEnabled && Rounds.AngraMainyu.EventPending && !Rounds.AngraMainyu.EventConsumed);

        /// <summary>F10 / test trigger: starts the Stage 5 Angra Mainyu special event round immediately.</summary>
        public void StartAngraMainyuEventRound(bool showBriefing = true)
        {
            if (!IsAuthority) return;
            if (!Rounds.Enabled)
            {
                BeginAngraMainyuEvent(openBriefing: false);
                return;
            }
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
            ClearPendingClashOutcomes();
            ResetMapProps();
            Rounds.Active = false;
            Rounds.PendingNextRound = false;
            Rounds.MatchWinner = -1;
            Rounds.DefeatRemaining0 = -1f;
            Rounds.DefeatRemaining1 = -1f;
            Rounds.OvertimeActive = false;
            Rounds.OvertimeElapsed = 0f;
            Rounds.OvertimeGraceRemaining = 0f;
            if (Rounds.Duel.IsActive)
            {
                RestoreDuelZoneOverrides();
                StripDuelItems();
                Rounds.Duel.EndActive(-1, recordResult: false);
                ClearAllMasterDuelState();
            }
            if (Rounds.PepsimanRace.IsActive)
                CleanupPepsimanRace(keepLastResult: false);
            if (Rounds.TohnoMansionEvent.Active)
            {
                NotifyMansionEventEnded(-1, restarted: true);
                Rounds.TohnoMansionEvent.EndActive();
            }
            CleanupAngraMainyuEvent();
            CleanupActiveBigPepsiCansOnRoundReset();
            Rounds.EventBriefing.ClearActive();
            ReturnRoundHeroes();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); }
            }
            // Ensure Sakura stage is at least 5 when testing directly from F10
            SyncSakuraCount();
            if (Rounds.AngraMainyu.SakuraStage < AngraMainyuEventState.MaxStage)
            {
                float stage5 = Rounds.AngraMainyu.StageThreshold(AngraMainyuEventState.MaxStage);
                AddSakuraStageDamage(MathF.Max(0f, stage5 - Rounds.AngraMainyu.SharedSakuraDamage));
            }
            Rounds.AngraMainyu.EventConsumed = false;
            Rounds.AngraMainyu.EventPending = true;
            unchecked { Rounds.FreshMatchSeq++; }
            suppressNextAngraBriefing = !showBriefing;
            forceNextAngraMainyu = true;
            try { StartRound(); }
            finally
            {
                suppressNextAngraBriefing = false;
                forceNextAngraMainyu = false;
            }
        }

        /// <summary>F10 / test helper: advances the active Angra Mainyu event phase (Briefing -> Intro -> Phase 2).</summary>
        public bool SkipAngraMainyuPhase()
        {
            if (!IsAuthority) return false;
            if (Rounds.EventBriefing.IsActive && Rounds.EventBriefing.EventId == RoundEventId.AngraMainyu)
            {
                Rounds.EventBriefing.ClearActive();
                return true;
            }
            var ev = Rounds.AngraMainyu;
            if (!ev.Active) return false;
            if (Rounds.BuyTimeRemaining > 0f)
            {
                Rounds.BuyTimeRemaining = 0f;
                return true;
            }
            if (ev.IntroRemaining > 0f)
            {
                ev.IntroRemaining = 0f;
                SyncAngraBossModifier();
                return true;
            }
            if (!ev.Phase2 && ev.BossAlive)
            {
                EnterAngraPhase2();
                return true;
            }
            return false;
        }

        internal void BeginAngraMainyuEvent(bool openBriefing = true)
        {
            var ev = Rounds.AngraMainyu;
            CleanupAngraMainyuEvent();
            ev.EventPending = false;
            ev.EventConsumed = true;
            ev.Active = true;
            ev.BossAlive = true;
            ev.BossDefeated = false;
            ev.Phase2 = false;
            ev.Elapsed = 0f;
            ev.IntroRemaining = AngraMainyuEventState.IntroDuration;
            ev.GiantCooldown = 2.6f;
            ev.MudCooldown = 1.6f;
            ev.OrbCooldown = 3.8f;
            ev.ShockwaveCooldown = 3.0f;
            uint seed = ((uint)Tick * 2654435761u) ^ 0xA96A1337u;
            ev.RngState = seed != 0u ? seed : 0xA96A1337u;

            Vector2 preferredCenter = Rounds.HasCaptureZone
                ? Rounds.ZoneCenter
                : (Rounds.Team0Spawn + Rounds.Team1Spawn) * 0.5f;
            if (!IsFinite(preferredCenter)) preferredCenter = Vector2.Zero;
            ev.ArenaCenter = ResolveArenaSpot(preferredCenter, Vector2.Zero);

            int heroCount = 0;
            for (int i = 0; i < units.Count; i++)
                if (IsRoundHero(units[i])) heroCount++;
            float bossHp = AngraMainyuEventState.BossBaseHp + AngraMainyuEventState.BossHpPerHero * Math.Max(2, heroCount);
            ev.BaseBossMaxHp = bossHp;
            ev.AbsorbedSakuraCount = 0;
            ev.KillerTeam = -1;
            ev.KillerUnitId = -1;

            var boss = SpawnOrReuseObjectiveUnit(
                team: 2,
                Loadouts.AngraGrail,
                ev.ArenaCenter,
                maxHp: bossHp,
                facing: new Vector2(0f, -1f),
                moveSpeed: 0f);
            boss.HullRadius = AngraMainyuEventState.BossHullRadius;
            boss.MagicResistance = AngraMainyuEventState.BossMagicResistance;
            boss.modifiers.Add(new AngraGrailBossModifier
            {
                Parent = boss,
                Caster = boss,
                Phase2 = false,
                IntroProgress = 0f,
                ShockwaveProgress = 0f,
            });
            boss.RebuildModifierCaches();
            ev.BossUnitId = boss.Id;

            EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: 0, position: ev.ArenaCenter, secondaryId: AngraCueKind.EventIntro);

            if (openBriefing && !suppressNextAngraBriefing && Rounds.Enabled)
                BeginEventBriefing(RoundEventId.AngraMainyu);
        }

        internal void CleanupAngraMainyuEvent()
        {
            var ev = Rounds.AngraMainyu;
            if (ev.BossUnitId >= 0 && ev.BossUnitId < units.Count)
            {
                var boss = units[ev.BossUnitId];
                if (boss.Kind == UnitKind.Objective && boss.Loadout == Loadouts.AngraGrail)
                {
                    boss.Health = 0f;
                    boss.modifiers.Clear();
                    boss.RebuildModifierCaches();
                }
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Hero && u.modifiers.RemoveAll(m => m is AngraMudSlowModifier || m is AngraGrailAbsorbModifier) > 0)
                    u.RebuildModifierCaches();
            }
            ev.ClearActive();
        }

        internal void OnAngraBossKilled(Unit boss, Unit killerHero)
        {
            if (!IsAuthority) return;
            var ev = Rounds.AngraMainyu;
            if (!ev.Active || !ev.BossAlive) return;

            ev.BossAlive = false;
            ev.BossDefeated = true;
            ev.ClearHazards();

            int killerTeam = killerHero != null && (killerHero.Team == 0 || killerHero.Team == 1)
                ? killerHero.Team
                : -1;
            ev.KillerTeam = (sbyte)killerTeam;
            ev.KillerUnitId = killerHero != null ? killerHero.Id : -1;

            ReleaseAngraAbsorbedHeroesSafely();

            if (killerTeam == 0 || killerTeam == 1)
                GrantAngraKillRewards(killerTeam);

            EmitEvent(boss != null ? boss.Id : -1, SimEventKind.AngraCue, abilityIndex: killerTeam, position: ev.ArenaCenter, secondaryId: AngraCueKind.BossDefeated);
        }

        void GrantAngraKillRewards(int team)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Team != team) continue;
                bool eligible = Rounds.Enabled
                    ? IsRoundHero(u)
                    : (u.Kind == UnitKind.Hero && !u.IsCorruptedHero && Loadouts.HeroKey(u.Loadout) != null);
                if (!eligible) continue;
                AddHolyGrailShards(u, AngraMainyuEventState.KillRewardGrailShards, grantYellowTalent: false);
            }
        }

        void ReleaseAngraAbsorbedHeroesSafely()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || u.modifiers.RemoveAll(m => m is AngraGrailAbsorbModifier) <= 0) continue;
                u.RebuildModifierCaches();
                if (u.IsAlive)
                    MasterCore.SnapUnit(this, u, FindClearSpace(u, u.Position));
            }
        }

        void StepAngraSakuraAbsorption(Unit boss)
        {
            if (!IsAuthority || boss == null || !boss.IsAlive) return;
            var ev = Rounds.AngraMainyu;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || !u.IsAlive || u.IsCorruptedHero || u.IsHiddenFromMap || IsBenchedInDuel(u))
                    continue;
                if (Rounds.Enabled ? !IsRoundHero(u) : Loadouts.HeroKey(u.Loadout) == null)
                    continue;
                var master = GetMaster(u);
                if (master == null || master.Loadout != Loadouts.DarkSakura) continue;
                if (AngraGrailAbsorbModifier.Of(u) != null) continue;
                if (u.IsComboProtected || u.IsComboAnchored) continue;

                if (u.Casting != null && !u.Casting.IsComboFor(u))
                    CancelCast(u, startCooldown: false);
                if (u.Dash != null && (u.Dash.AbilityIndex < 0 || !u.abilities[u.Dash.AbilityIndex].IsComboFor(u)))
                    EndDash(u, DashEnd.Interrupted);
                u.MoveTarget = null;
                u.Knockback = null;
                u.AttackWardId = -1;
                u.AttackSwingRemaining = 0f;
                u.ClearBufferedOrders();
                u.ClearPendingCast();
                u.ClearPendingItem();

                if (master.MasterState == MasterState.Active)
                {
                    if (master.Casting != null) CancelCast(master, startCooldown: false);
                    MasterCore.ReturnToHolding(this, master);
                }

                float dist = Vector2.Distance(u.Position, ev.ArenaCenter);
                float dur = Math.Clamp(
                    AngraMainyuEventState.AbsorbMinPullDuration + dist / AngraMainyuEventState.AbsorbPullSpeed,
                    AngraMainyuEventState.AbsorbMinPullDuration,
                    AngraMainyuEventState.AbsorbMaxPullDuration);

                u.modifiers.Add(new AngraGrailAbsorbModifier
                {
                    Parent = u,
                    Caster = boss,
                    StartPos = u.Position,
                    TargetPos = ev.ArenaCenter,
                    Elapsed = 0f,
                    PullDuration = dur,
                    Remaining = dur,
                });
                u.RebuildModifierCaches();

                EmitEvent(u.Id, SimEventKind.AngraCue, abilityIndex: 0, position: u.Position, secondaryId: AngraCueKind.SakuraPullStart);
            }
        }

        internal void CompleteAngraSakuraAbsorption(Unit victim)
        {
            if (!IsAuthority || victim == null || !victim.IsAlive) return;
            var ev = Rounds.AngraMainyu;
            if (!ev.Active || !ev.BossAlive) return;
            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < units.Count ? units[ev.BossUnitId] : null;
            if (boss == null || !boss.IsAlive) return;

            victim.Position = ev.ArenaCenter;
            victim.CorpseDevoured = true;

            if (GetMaster(victim) is Unit m && m.MasterState == MasterState.Active)
            {
                if (m.Casting != null) CancelCast(m, startCooldown: false);
                MasterCore.ReturnToHolding(this, m);
            }

            ForceKill(victim, preventRevive: true);

            ev.AbsorbedSakuraCount = (byte)Math.Min(32, ev.AbsorbedSakuraCount + 1);
            float baseHp = ev.BaseBossMaxHp > 1f ? ev.BaseBossMaxHp : AngraMainyuEventState.BossBaseHp;
            float hpGain = baseHp * AngraMainyuEventState.AbsorbHpBonusPct;
            boss.BaseMaxHealth += hpGain;
            boss.Health = MathF.Min(boss.MaxHealth, boss.Health + hpGain);

            float cdScale = ev.CooldownMultiplier;
            ev.GiantCooldown = MathF.Min(ev.GiantCooldown, (ev.Phase2 ? AngraMainyuEventState.GiantCooldownP2 : AngraMainyuEventState.GiantCooldownP1) * cdScale);
            ev.MudCooldown = MathF.Min(ev.MudCooldown, (ev.Phase2 ? AngraMainyuEventState.MudCooldownP2 : AngraMainyuEventState.MudCooldownP1) * cdScale);
            ev.OrbCooldown = MathF.Min(ev.OrbCooldown, (ev.Phase2 ? AngraMainyuEventState.OrbCooldownP2 : AngraMainyuEventState.OrbCooldownP1) * cdScale);
            if (ev.Phase2)
                ev.ShockwaveCooldown = MathF.Min(ev.ShockwaveCooldown, AngraMainyuEventState.ShockwaveCooldownP2 * cdScale);

            SyncAngraBossModifier();
            EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: ev.AbsorbedSakuraCount, position: ev.ArenaCenter, secondaryId: AngraCueKind.SakuraAbsorbed);
        }

        internal void StepAngraMainyuEvent(float dt)
        {
            var ev = Rounds.AngraMainyu;
            if (!ev.Active) return;
            if (Rounds.Enabled && (!Rounds.Active || Rounds.InBuyPhase || IsEventBriefingPaused)) return;

            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < units.Count ? units[ev.BossUnitId] : null;
            if (ev.BossAlive && (boss == null || !boss.IsAlive))
            {
                if (IsAuthority)
                {
                    OnAngraBossKilled(boss, killerHero: null);
                }
                else
                {
                    ev.BossAlive = false;
                    ev.BossDefeated = true;
                    ev.ClearHazards();
                }
                return;
            }

            if (!ev.BossAlive) return;

            // Keep boss anchored strictly at ArenaCenter
            if (Vector2.DistanceSquared(boss.Position, ev.ArenaCenter) > 1f)
                boss.Position = ev.ArenaCenter;

            if (ev.IntroRemaining > 0f)
            {
                ev.IntroRemaining = MathF.Max(0f, ev.IntroRemaining - dt);
                SyncAngraBossModifier();
                return;
            }

            ev.Elapsed += dt;

            if (IsAuthority && ev.Elapsed >= AngraMainyuEventState.AbsorbStartDelay - Epsilon)
                StepAngraSakuraAbsorption(boss);

            if (!ev.Phase2 && (boss.Health <= boss.MaxHealth * 0.5f || ev.Elapsed >= AngraMainyuEventState.Phase2TimeTrigger))
                EnterAngraPhase2();

            StepAngraGiantStrikes(boss, dt);
            StepAngraMudPools(boss, dt);
            StepAngraCurseOrbs(boss, dt);
            StepAngraShockwave(boss, dt);

            if (IsAuthority)
            {
                float cdScale = ev.CooldownMultiplier;

                ev.GiantCooldown -= dt;
                if (ev.GiantCooldown <= 0f)
                {
                    SpawnAngraGiantWave(boss);
                    ev.GiantCooldown = (ev.Phase2 ? AngraMainyuEventState.GiantCooldownP2 : AngraMainyuEventState.GiantCooldownP1) * cdScale;
                }

                ev.MudCooldown -= dt;
                if (ev.MudCooldown <= 0f)
                {
                    SpawnAngraMudPoolWave(boss);
                    ev.MudCooldown = (ev.Phase2 ? AngraMainyuEventState.MudCooldownP2 : AngraMainyuEventState.MudCooldownP1) * cdScale;
                }

                ev.OrbCooldown -= dt;
                if (ev.OrbCooldown <= 0f)
                {
                    SpawnAngraOrbVolley(boss);
                    ev.OrbCooldown = (ev.Phase2 ? AngraMainyuEventState.OrbCooldownP2 : AngraMainyuEventState.OrbCooldownP1) * cdScale;
                }

                if (ev.Phase2 && !ev.ShockwaveActive)
                {
                    ev.ShockwaveCooldown -= dt;
                    if (ev.ShockwaveCooldown <= 0f)
                    {
                        ev.ShockwaveActive = true;
                        ev.ShockwaveElapsed = 0f;
                        ev.ShockwaveCooldown = AngraMainyuEventState.ShockwaveCooldownP2 * cdScale;
                        EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: 0, position: ev.ArenaCenter, secondaryId: AngraCueKind.ShockwaveCharge);
                    }
                }
            }

            SyncAngraBossModifier();
        }

        void EnterAngraPhase2()
        {
            var ev = Rounds.AngraMainyu;
            if (ev.Phase2) return;
            ev.Phase2 = true;
            ev.ShockwaveCooldown = 1.5f;
            ev.GiantCooldown = MathF.Min(ev.GiantCooldown, 2.2f);
            ev.MudCooldown = MathF.Min(ev.MudCooldown, 1.4f);
            ev.OrbCooldown = MathF.Min(ev.OrbCooldown, 2.5f);
            SyncAngraBossModifier();
            EmitEvent(ev.BossUnitId, SimEventKind.AngraCue, abilityIndex: 1, position: ev.ArenaCenter, secondaryId: AngraCueKind.Phase2Awaken);
        }

        void SyncAngraBossModifier()
        {
            var ev = Rounds.AngraMainyu;
            if (ev.BossUnitId < 0 || ev.BossUnitId >= units.Count) return;
            var mod = AngraGrailBossModifier.Of(units[ev.BossUnitId]);
            if (mod == null) return;
            mod.Phase2 = ev.Phase2;
            mod.IntroProgress = AngraMainyuEventState.IntroDuration > 1e-4f
                ? Math.Clamp(1f - ev.IntroRemaining / AngraMainyuEventState.IntroDuration, 0f, 1f)
                : 1f;
            mod.ShockwaveProgress = ev.ShockwaveActive
                ? Math.Clamp(ev.ShockwaveElapsed / AngraMainyuEventState.ShockwaveTelegraphDuration, 0f, 1f)
                : 0f;
            mod.AbsorbedSakuraCount = ev.AbsorbedSakuraCount;
        }

        void SpawnAngraGiantWave(Unit boss)
        {
            var ev = Rounds.AngraMainyu;
            int count = ev.Phase2 ? 2 : 1;
            int firstTargetId = -1;
            int firstTargetTeam = -1;

            for (int c = 0; c < count; c++)
            {
                int slot = -1;
                for (int s = 0; s < AngraMainyuEventState.MaxGiantStrikes; s++)
                    if (!ev.GiantStrikes[s].Active) { slot = s; break; }
                if (slot < 0) break;

                Unit chosen = PickAngraHeroTarget(ev, excludeUnitId: firstTargetId, preferOtherTeam: firstTargetTeam);
                Vector2 targetPos;
                if (chosen != null)
                {
                    firstTargetId = chosen.Id;
                    firstTargetTeam = chosen.Team;
                    targetPos = chosen.Position;
                }
                else
                {
                    float ang = ev.NextFloat01() * MathF.PI * 2f;
                    float dist = 340f + ev.NextFloat01() * 520f;
                    targetPos = ResolveArenaSpot(ev.ArenaCenter + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist, ev.ArenaCenter);
                }

                Vector2 face = SafeDirection(ev.ArenaCenter, targetPos, new Vector2(0f, -1f), out _);
                ev.GiantStrikes[slot] = new AngraGiantStrike
                {
                    Active = true,
                    SlamDone = false,
                    Center = targetPos,
                    Facing = face,
                    Elapsed = 0f,
                    Radius = AngraMainyuEventState.GiantRadius,
                };
                EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: slot, position: targetPos, secondaryId: AngraCueKind.GiantSummon);
            }
        }

        void SpawnAngraMudPoolWave(Unit boss)
        {
            var ev = Rounds.AngraMainyu;
            int count = ev.Phase2 ? 2 : 1;
            for (int c = 0; c < count; c++)
            {
                int slot = -1;
                for (int s = 0; s < AngraMainyuEventState.MaxMudPools; s++)
                    if (!ev.MudPools[s].Active) { slot = s; break; }
                if (slot < 0) break;

                Vector2 pos;
                Unit chosen = c == 0 ? PickAngraHeroTarget(ev, -1, -1) : null;
                if (chosen != null)
                {
                    float jitterAng = ev.NextFloat01() * MathF.PI * 2f;
                    float jitterDist = 90f + ev.NextFloat01() * 140f;
                    pos = ResolveArenaSpot(chosen.Position + new Vector2(MathF.Cos(jitterAng), MathF.Sin(jitterAng)) * jitterDist, ev.ArenaCenter);
                }
                else
                {
                    float ang = ev.NextFloat01() * MathF.PI * 2f;
                    float zoneR = Rounds.HasCaptureZone ? Rounds.BaseZoneRadius : RoundState.DefaultZoneRadius;
                    float dist = 260f + ev.NextFloat01() * MathF.Min(920f, zoneR * 0.78f);
                    pos = ResolveArenaSpot(ev.ArenaCenter + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist, ev.ArenaCenter);
                }

                ev.MudPools[slot] = new AngraMudPool
                {
                    Active = true,
                    Center = pos,
                    Elapsed = 0f,
                    Duration = AngraMainyuEventState.MudTotalDuration,
                    Radius = AngraMainyuEventState.MudRadius,
                };
                EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: slot, position: pos, secondaryId: AngraCueKind.MudErupt);
            }
        }

        void SpawnAngraOrbVolley(Unit boss)
        {
            var ev = Rounds.AngraMainyu;
            int count = ev.EffectiveOrbCount;
            float baseAngle = ev.NextFloat01() * MathF.PI * 2f;
            float step = MathF.PI * 2f / count;
            int spawned = 0;

            for (int k = 0; k < count; k++)
            {
                int slot = -1;
                for (int s = 0; s < AngraMainyuEventState.MaxCurseOrbs; s++)
                    if (!ev.CurseOrbs[s].Active) { slot = s; break; }
                if (slot < 0) break;

                float a = baseAngle + k * step;
                var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                ev.CurseOrbs[slot] = new AngraCurseOrb
                {
                    Active = true,
                    Position = ev.ArenaCenter + dir * (AngraMainyuEventState.BossHullRadius * 0.85f),
                    Direction = dir,
                    Traveled = 0f,
                    Speed = AngraMainyuEventState.OrbSpeed,
                    Radius = AngraMainyuEventState.OrbRadius,
                    HitMask = 0UL,
                };
                spawned++;
            }

            if (spawned > 0)
                EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: spawned, position: ev.ArenaCenter, secondaryId: AngraCueKind.OrbVolley);
        }

        Unit PickAngraHeroTarget(AngraMainyuEventState ev, int excludeUnitId, int preferOtherTeam)
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || !u.IsAlive || u.IsHiddenFromMap || u.IsComboProtected || u.Id == excludeUnitId
                    || AngraGrailAbsorbModifier.Of(u) != null) continue;
                if (preferOtherTeam >= 0 && u.Team == preferOtherTeam) continue;
                count++;
            }
            if (count == 0 && preferOtherTeam >= 0)
                return PickAngraHeroTarget(ev, excludeUnitId, -1);
            if (count == 0) return null;

            int pick = (int)(ev.NextRng() % (uint)count);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || !u.IsAlive || u.IsHiddenFromMap || u.IsComboProtected || u.Id == excludeUnitId
                    || AngraGrailAbsorbModifier.Of(u) != null) continue;
                if (preferOtherTeam >= 0 && u.Team == preferOtherTeam) continue;
                if (pick-- == 0) return u;
            }
            return null;
        }

        void StepAngraGiantStrikes(Unit boss, float dt)
        {
            var ev = Rounds.AngraMainyu;
            for (int i = 0; i < AngraMainyuEventState.MaxGiantStrikes; i++)
            {
                ref var g = ref ev.GiantStrikes[i];
                if (!g.Active) continue;
                g.Elapsed += dt;

                if (!g.SlamDone && g.Elapsed >= AngraMainyuEventState.GiantTelegraphDuration - Epsilon)
                {
                    g.SlamDone = true;
                    if (IsAuthority)
                    {
                        float r2 = g.Radius * g.Radius;
                        float giantDamage = AngraMainyuEventState.GiantDamage * ev.DamageMultiplier;
                        for (int uIdx = 0; uIdx < units.Count; uIdx++)
                        {
                            var target = units[uIdx];
                            if (target.Kind != UnitKind.Hero || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                                continue;
                            if (Vector2.DistanceSquared(target.Position, g.Center) > r2) continue;

                            var travel = SafeDirection(g.Center, target.Position, g.Facing, out _);
                            var def = ResolveDefense(
                                target, AngraMainyuEventState.GiantCombatLevel, travel, g.Center,
                                canParry: false, out _, targetPosition: target.Position,
                                blockedDamage: giantDamage, attacker: boss);
                            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                            ApplyMagicalDamage(boss, target, giantDamage, isDirect: false, triggerReactions: false);
                            if (!target.IsAlive || !target.IsTargetable || target.IsProtected || target.IsComboProtected) continue;

                            if (!ReactionCharmModifier.IsStunGuarded(target) && !IgnoresActiveStun(target))
                                ApplyModifier<StunModifier>(target, boss, AngraMainyuEventState.GiantStunDuration);
                            if (!ReactionCharmModifier.IsStunGuarded(target)
                                && !IgnoresActiveStun(target)
                                && !target.IsComboProtected
                                && !target.IsAnchored
                                && !IsKnockbackBlocked(target))
                            {
                                ApplyKnockback(target, boss, travel, distance: 0f,
                                    duration: AngraMainyuEventState.GiantKnockupDuration,
                                    height: AngraMainyuEventState.GiantKnockupHeight, isDirect: false);
                            }
                        }
                        EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: i, position: g.Center, secondaryId: AngraCueKind.GiantSlam);
                    }
                }

                if (g.Elapsed >= AngraMainyuEventState.GiantTotalDuration - Epsilon)
                    g = default;
            }
        }

        void StepAngraMudPools(Unit boss, float dt)
        {
            var ev = Rounds.AngraMainyu;
            for (int i = 0; i < AngraMainyuEventState.MaxMudPools; i++)
            {
                ref var m = ref ev.MudPools[i];
                if (!m.Active) continue;
                m.Elapsed += dt;

                if (IsAuthority && m.Elapsed >= AngraMainyuEventState.MudTelegraphDuration && m.Elapsed < m.Duration)
                {
                    float r2 = m.Radius * m.Radius;
                    float tickDmg = AngraMainyuEventState.MudDps * ev.DamageMultiplier * dt;
                    for (int uIdx = 0; uIdx < units.Count; uIdx++)
                    {
                        var target = units[uIdx];
                        if (target.Kind != UnitKind.Hero || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                            continue;
                        if (Vector2.DistanceSquared(target.Position, m.Center) > r2) continue;

                        ApplyMagicalDamage(boss, target, tickDmg, isDirect: false, breaksInvisibility: false, triggerReactions: false);
                        if (target.IsAlive && !target.IsComboProtected)
                            ApplyModifier<AngraMudSlowModifier>(target, boss, 0.45f);
                    }
                }

                if (m.Elapsed >= m.Duration - Epsilon)
                    m = default;
            }
        }

        void StepAngraCurseOrbs(Unit boss, float dt)
        {
            var ev = Rounds.AngraMainyu;
            for (int i = 0; i < AngraMainyuEventState.MaxCurseOrbs; i++)
            {
                ref var o = ref ev.CurseOrbs[i];
                if (!o.Active) continue;

                float stepDist = o.Speed * dt;
                o.Position += o.Direction * stepDist;
                o.Traveled += stepDist;

                if (IsAuthority)
                {
                    float hitR = o.Radius + 36f;
                    float hitR2 = hitR * hitR;
                    for (int uIdx = 0; uIdx < units.Count; uIdx++)
                    {
                        var target = units[uIdx];
                        if (target.Kind != UnitKind.Hero || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                            continue;
                        if ((uint)target.Id < 64u && (o.HitMask & (1UL << target.Id)) != 0UL) continue;
                        if (Vector2.DistanceSquared(target.Position, o.Position) > hitR2) continue;

                        if ((uint)target.Id < 64u) o.HitMask |= 1UL << target.Id;
                        float orbDamage = AngraMainyuEventState.OrbDamage * ev.DamageMultiplier;
                        var def = ResolveDefense(
                            target, AngraMainyuEventState.OrbCombatLevel, o.Direction, o.Position,
                            canParry: true, out _, targetPosition: target.Position,
                            blockedDamage: orbDamage, attacker: boss);
                        if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                        {
                            o = default;
                            break;
                        }

                        ApplyMagicalDamage(boss, target, orbDamage, isDirect: false, triggerReactions: false);
                        EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: i, position: o.Position, secondaryId: AngraCueKind.OrbHit);
                        o = default;
                        break;
                    }
                }

                if (o.Active && o.Traveled >= AngraMainyuEventState.OrbMaxDistance)
                    o = default;
            }
        }

        void StepAngraShockwave(Unit boss, float dt)
        {
            var ev = Rounds.AngraMainyu;
            if (!ev.ShockwaveActive) return;

            ev.ShockwaveElapsed += dt;
            if (ev.ShockwaveElapsed < AngraMainyuEventState.ShockwaveTelegraphDuration - Epsilon)
                return;

            ev.ShockwaveActive = false;
            ev.ShockwaveElapsed = 0f;
            if (!IsAuthority) return;

            float r2 = AngraMainyuEventState.ShockwaveRadius * AngraMainyuEventState.ShockwaveRadius;
            float shockDamage = AngraMainyuEventState.ShockwaveDamage * ev.DamageMultiplier;
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var target = units[uIdx];
                if (target.Kind != UnitKind.Hero || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                    continue;
                if (Vector2.DistanceSquared(target.Position, ev.ArenaCenter) > r2) continue;

                var pushDir = SafeDirection(ev.ArenaCenter, target.Position, Vector2.UnitX, out _);
                var def = ResolveDefense(
                    target, AngraMainyuEventState.ShockwaveCombatLevel, pushDir, ev.ArenaCenter,
                    canParry: false, out _, targetPosition: target.Position,
                    blockedDamage: shockDamage, attacker: boss);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                ApplyMagicalDamage(boss, target, shockDamage, isDirect: false, triggerReactions: false);
                if (!target.IsAlive || !target.IsTargetable || target.IsProtected || target.IsComboProtected) continue;

                if (!ReactionCharmModifier.IsStunGuarded(target)
                    && !IgnoresActiveStun(target)
                    && !target.IsAnchored
                    && !IsKnockbackBlocked(target))
                {
                    ApplyKnockback(target, boss, pushDir,
                        distance: AngraMainyuEventState.ShockwaveKnockbackDistance,
                        duration: AngraMainyuEventState.ShockwaveKnockbackDuration,
                        height: 95f, isDirect: false);
                }
            }

            EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: 0, position: ev.ArenaCenter, secondaryId: AngraCueKind.ShockwaveBlast);
        }
    }
}
