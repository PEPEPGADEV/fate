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

        /// <summary>Records 1 devoured body toward Dark Sakura / Angra Mainyu Phase 2 (25) &amp; Phase 3 (50) unlock thresholds.</summary>
        public void RecordSakuraDevouredBody(int count = 1)
        {
            if (!IsAuthority || count <= 0) return;
            var state = Rounds.AngraMainyu;
            state.SharedDevouredCorpses = (ushort)Math.Min(ushort.MaxValue, state.SharedDevouredCorpses + count);
        }

        /// <summary>
        /// Refreshes <see cref="AngraMainyuEventState.SakuraCount"/> from live units so scaled stage thresholds
        /// stay in sync across spawns, loadout swaps, match resets, and snapshot restores.
        /// </summary>
        internal void SyncSakuraCount(bool evaluateStage = false)
        {
            var state = Rounds.AngraMainyu;
            state.SakuraCount = (byte)Math.Min(255, CountDarkSakurasInMatch());
            if (IsAuthority && Rounds.UniversalShop && state.SakuraCount > 0)
            {
                float stage4 = state.StageThreshold(AngraMainyuEventState.SandboxInitialStage);
                bool raisedStage = state.SakuraStage < AngraMainyuEventState.SandboxInitialStage;
                if (state.SharedSakuraDamage < stage4)
                    state.SharedSakuraDamage = stage4;
                if (raisedStage)
                {
                    state.SakuraStage = AngraMainyuEventState.SandboxInitialStage;
                    SyncAllDarkSakuraMaxMana(refillOnIncrease: true);
                }
            }
            if (evaluateStage && IsAuthority)
                AdvanceSakuraStageIfNeeded(sourceMaster: null);
        }

        /// <summary>
        /// Credits damage dealt by a player whose Master is Dark Sakura to the match-wide shared
        /// 5-stage Sakura evolution meter (0 / 5k / 15k / 25k / 65k per Dark Sakura in the match).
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
        /// Dark Sakura 5-stage evolution meter (starting at Stage 1 with base 5 Seals; Stages 2..4 grant +1 max Seal
        /// each, Stage 5 grants +2 for 10 max Seals total; Stage 3 unlocks Dark Sakura's true model).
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

        internal void SyncAllDarkSakuraMaxMana(bool refillOnIncrease = false)
        {
            int roundNum = Rounds.Enabled ? Math.Max(1, Rounds.RoundNumber) : 1;
            int stageBonus = Rounds.AngraMainyu.CurrentSealBonus;
            for (int i = 0; i < units.Count; i++)
            {
                var m = units[i];
                if (m.Kind != UnitKind.Master || m.Loadout != Loadouts.DarkSakura) continue;
                int shards = MasterCoreAbility.Of(m)?.DevouredGrailShards ?? 0;
                int targetMax = MasterCore.MaxManaForRound(m.Loadout, roundNum, m.MasterUpgraded, shards + stageBonus);
                if (targetMax > 0 && targetMax != m.MasterMaxMana)
                {
                    bool increased = targetMax > m.MasterMaxMana;
                    m.MasterMaxMana = targetMax;
                    if (refillOnIncrease && increased) m.MasterMana = m.MasterMaxMana;
                    else if (m.MasterMana > m.MasterMaxMana) m.MasterMana = m.MasterMaxMana;
                }
            }
        }

        internal bool ShouldTriggerAngraMainyuRound() =>
            forceNextAngraMainyu
            || (AngraMainyuEventState.AutoSpawnInMatchesEnabled && Rounds.AngraMainyu.EventPending && !Rounds.AngraMainyu.EventConsumed);

        /// <summary>F10 / test trigger: starts the Stage 5 Angra Mainyu special event round immediately.</summary>
        public void StartAngraMainyuEventRound(bool showBriefing = true, int minDevouredBodies = AngraMainyuEventState.Phase3RequiredDevouredBodies)
        {
            if (!IsAuthority) return;
            if (!Rounds.Enabled)
            {
                if (minDevouredBodies > Rounds.AngraMainyu.SharedDevouredCorpses)
                    Rounds.AngraMainyu.SharedDevouredCorpses = (ushort)Math.Min(ushort.MaxValue, minDevouredBodies);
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
            // Ensure Sakura stage is at least 5 and devoured bodies meet test target when launched from F10
            SyncSakuraCount();
            if (Rounds.AngraMainyu.SakuraStage < AngraMainyuEventState.MaxStage)
            {
                float stage5 = Rounds.AngraMainyu.StageThreshold(AngraMainyuEventState.MaxStage);
                AddSakuraStageDamage(MathF.Max(0f, stage5 - Rounds.AngraMainyu.SharedSakuraDamage));
            }
            if (minDevouredBodies > Rounds.AngraMainyu.SharedDevouredCorpses)
                Rounds.AngraMainyu.SharedDevouredCorpses = (ushort)Math.Min(ushort.MaxValue, minDevouredBodies);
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

        /// <summary>F10 / test helper: advances the active Angra Mainyu event phase (Briefing -> Buy -> Intro -> Phase 2 -> Phase 3).</summary>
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
                if (ev.SharedDevouredCorpses < AngraMainyuEventState.Phase2RequiredDevouredBodies)
                    ev.SharedDevouredCorpses = AngraMainyuEventState.Phase2RequiredDevouredBodies;
                EnterAngraPhase2();
                return true;
            }
            if (!ev.Phase3 && ev.BossAlive)
            {
                if (ev.SharedDevouredCorpses < AngraMainyuEventState.Phase3RequiredDevouredBodies)
                    ev.SharedDevouredCorpses = AngraMainyuEventState.Phase3RequiredDevouredBodies;
                EnterAngraPhase3();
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
            ev.Phase3 = false;
            ev.Elapsed = 0f;
            ev.Phase3Elapsed = 0f;
            ev.Phase3Origin = default;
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
            ev.AbsorbedHeroMask = 0UL;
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

            EmitEvent(boss != null ? boss.Id : -1, SimEventKind.AngraCue, abilityIndex: killerTeam, position: AngraBossPos(ev, boss), secondaryId: AngraCueKind.BossDefeated);
        }

        static Vector2 AngraBossPos(AngraMainyuEventState ev, Unit boss) =>
            boss != null ? boss.Position : ev.ArenaCenter;

        internal void ResolveAngraGrailVictory()
        {
            if (!IsAuthority) return;
            var ev = Rounds.AngraMainyu;
            if (!ev.Active || !ev.BossAlive) return;

            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < units.Count ? units[ev.BossUnitId] : null;
            Vector2 bossPos = AngraBossPos(ev, boss);
            GrantAngraAbsorbedVictoryRewards(ev.AbsorbedHeroMask);
            EmitEvent(boss != null ? boss.Id : -1, SimEventKind.AngraCue, abilityIndex: ev.AbsorbedSakuraCount, position: bossPos, secondaryId: AngraCueKind.GrailVictory);
            EndRound(-1, RoundEndReason.AngraGrailWin);
        }

        void GrantAngraAbsorbedVictoryRewards(ulong absorbedMask)
        {
            if (absorbedMask == 0UL) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || u.IsCorruptedHero) continue;
                if ((uint)u.Id >= 64u || (absorbedMask & (1UL << u.Id)) == 0UL) continue;
                AddHolyGrailShards(u, AngraMainyuEventState.KillRewardGrailShards, grantYellowTalent: false);
            }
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

                Vector2 bossPos = AngraBossPos(ev, boss);
                float dist = Vector2.Distance(u.Position, bossPos);
                float dur = Math.Clamp(
                    AngraMainyuEventState.AbsorbMinPullDuration + dist / AngraMainyuEventState.AbsorbPullSpeed,
                    AngraMainyuEventState.AbsorbMinPullDuration,
                    AngraMainyuEventState.AbsorbMaxPullDuration);

                u.modifiers.Add(new AngraGrailAbsorbModifier
                {
                    Parent = u,
                    Caster = boss,
                    StartPos = u.Position,
                    TargetPos = bossPos,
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

            Vector2 bossPos = boss.Position;
            victim.Position = bossPos;
            victim.CorpseDevoured = true;

            if (GetMaster(victim) is Unit m && m.MasterState == MasterState.Active)
            {
                if (m.Casting != null) CancelCast(m, startCooldown: false);
                MasterCore.ReturnToHolding(this, m);
            }

            ForceKill(victim, preventRevive: true);

            ev.AbsorbedSakuraCount = (byte)Math.Min(32, ev.AbsorbedSakuraCount + 1);
            if ((uint)victim.Id < 64u)
                ev.AbsorbedHeroMask |= 1UL << victim.Id;
            RecordSakuraDevouredBody();
            float baseHp = ev.BaseBossMaxHp > 1f ? ev.BaseBossMaxHp : AngraMainyuEventState.BossBaseHp;
            float hpGain = baseHp * AngraMainyuEventState.AbsorbHpBonusPct;
            boss.BaseMaxHealth += hpGain;
            boss.Health = MathF.Min(boss.MaxHealth, boss.Health + hpGain);

            float cdScale = ev.CooldownMultiplier;
            ev.GiantCooldown = MathF.Min(ev.GiantCooldown, (ev.Phase3 ? AngraMainyuEventState.GiantCooldownP3 : ev.Phase2 ? AngraMainyuEventState.GiantCooldownP2 : AngraMainyuEventState.GiantCooldownP1) * cdScale);
            ev.MudCooldown = MathF.Min(ev.MudCooldown, (ev.Phase3 ? AngraMainyuEventState.MudCooldownP3 : ev.Phase2 ? AngraMainyuEventState.MudCooldownP2 : AngraMainyuEventState.MudCooldownP1) * cdScale);
            ev.OrbCooldown = MathF.Min(ev.OrbCooldown, (ev.Phase3 ? AngraMainyuEventState.OrbCooldownP3 : ev.Phase2 ? AngraMainyuEventState.OrbCooldownP2 : AngraMainyuEventState.OrbCooldownP1) * cdScale);
            if (ev.Phase2)
                ev.ShockwaveCooldown = MathF.Min(ev.ShockwaveCooldown, (ev.Phase3 ? AngraMainyuEventState.ShockwaveCooldownP3 : AngraMainyuEventState.ShockwaveCooldownP2) * cdScale);

            SyncAngraBossModifier();
            EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: ev.AbsorbedSakuraCount, position: bossPos, secondaryId: AngraCueKind.SakuraAbsorbed);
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

            // Keep boss anchored strictly at ArenaCenter during intro & Phase 1; Phase 2 roams toward enemies.
            if (!ev.Phase2 || ev.IntroRemaining > 0f)
            {
                if (Vector2.DistanceSquared(boss.Position, ev.ArenaCenter) > 1f)
                    boss.Position = ev.ArenaCenter;
            }

            if (ev.IntroRemaining > 0f)
            {
                ev.IntroRemaining = MathF.Max(0f, ev.IntroRemaining - dt);
                SyncAngraBossModifier();
                return;
            }

            ev.Elapsed += dt;
            if (ev.Phase3)
                ev.Phase3Elapsed += dt;

            if (IsAuthority && ev.Elapsed >= AngraMainyuEventState.AbsorbStartDelay - Epsilon)
                StepAngraSakuraAbsorption(boss);

            if (!ev.Phase2 && ev.IsPhase2Unlocked
                && (boss.Health <= boss.MaxHealth * 0.5f || ev.Elapsed >= AngraMainyuEventState.Phase2TimeTrigger))
                EnterAngraPhase2();

            if (ev.Phase2 && !ev.Phase3 && ev.IsPhase3Unlocked
                && (boss.Health <= boss.MaxHealth * AngraMainyuEventState.Phase3HpFraction || ev.Elapsed >= AngraMainyuEventState.Phase3TimeTrigger))
                EnterAngraPhase3();

            if (ev.Phase2)
                StepAngraPhase2Movement(boss, dt);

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
                    ev.GiantCooldown = (ev.Phase3 ? AngraMainyuEventState.GiantCooldownP3 : ev.Phase2 ? AngraMainyuEventState.GiantCooldownP2 : AngraMainyuEventState.GiantCooldownP1) * cdScale;
                }

                ev.MudCooldown -= dt;
                if (ev.MudCooldown <= 0f)
                {
                    SpawnAngraMudPoolWave(boss);
                    ev.MudCooldown = (ev.Phase3 ? AngraMainyuEventState.MudCooldownP3 : ev.Phase2 ? AngraMainyuEventState.MudCooldownP2 : AngraMainyuEventState.MudCooldownP1) * cdScale;
                }

                ev.OrbCooldown -= dt;
                if (ev.OrbCooldown <= 0f)
                {
                    SpawnAngraOrbVolley(boss);
                    ev.OrbCooldown = (ev.Phase3 ? AngraMainyuEventState.OrbCooldownP3 : ev.Phase2 ? AngraMainyuEventState.OrbCooldownP2 : AngraMainyuEventState.OrbCooldownP1) * cdScale;
                }

                if (ev.Phase2 && !ev.ShockwaveActive)
                {
                    ev.ShockwaveCooldown -= dt;
                    if (ev.ShockwaveCooldown <= 0f)
                    {
                        ev.ShockwaveActive = true;
                        ev.ShockwaveElapsed = 0f;
                        ev.ShockwaveCooldown = (ev.Phase3 ? AngraMainyuEventState.ShockwaveCooldownP3 : AngraMainyuEventState.ShockwaveCooldownP2) * cdScale;
                        EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: 0, position: boss.Position, secondaryId: AngraCueKind.ShockwaveCharge);
                    }
                }
            }

            SyncAngraBossModifier();
        }

        void StepAngraPhase2Movement(Unit boss, float dt)
        {
            var ev = Rounds.AngraMainyu;
            if (boss == null || !boss.IsAlive || ev.ShockwaveActive) return;

            var target = FindNearestAngraEnemyHero(boss, out bool targetInvisible);
            if (target == null) return;

            Vector2 toTarget = target.Position - boss.Position;
            float distSq = toTarget.LengthSquared();
            Vector2 desiredFace = distSq > 1e-4f ? toTarget / MathF.Sqrt(distSq) : boss.Facing;

            if (distSq > AngraMainyuEventState.Phase2StopDistance * AngraMainyuEventState.Phase2StopDistance)
            {
                float speed = ev.EffectivePhase2MoveSpeed * (targetInvisible ? 0.6f : 1f);
                if (StepFollowToward(boss, target.Position, speed, dt, out var moveDir, updateFacing: false)
                    && moveDir.LengthSquared() > 1e-4f)
                {
                    desiredFace = moveDir;
                }
            }

            if (desiredFace.LengthSquared() > 1e-4f)
            {
                float curAngle = MathF.Atan2(boss.Facing.Y, boss.Facing.X);
                float goalAngle = MathF.Atan2(desiredFace.Y, desiredFace.X);
                float delta = goalAngle - curAngle;
                while (delta > MathF.PI) delta -= 2f * MathF.PI;
                while (delta < -MathF.PI) delta += 2f * MathF.PI;

                float maxStep = AngraMainyuEventState.Phase2TurnRateRad * dt;
                float newAngle = MathF.Abs(delta) <= maxStep ? goalAngle : curAngle + MathF.Sign(delta) * maxStep;
                boss.Facing = new Vector2(MathF.Cos(newAngle), MathF.Sin(newAngle));
                boss.FacingGoal = boss.Facing;
            }
        }

        Unit FindNearestAngraEnemyHero(Unit boss, out bool targetInvisible)
        {
            targetInvisible = false;
            Unit bestVisible = null;
            float bestVisDistSq = float.MaxValue;
            Unit bestHidden = null;
            float bestHidDistSq = float.MaxValue;

            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero || !u.IsAlive || u.IsCorruptedHero || u.IsHiddenFromMap || u.IsComboProtected)
                    continue;
                if (Rounds.Enabled ? !IsRoundHero(u) : Loadouts.HeroKey(u.Loadout) == null)
                    continue;
                if (AngraGrailAbsorbModifier.Of(u) != null)
                    continue;

                float dSq = Vector2.DistanceSquared(boss.Position, u.Position);
                if (!u.IsInvisible)
                {
                    if (dSq < bestVisDistSq) { bestVisDistSq = dSq; bestVisible = u; }
                }
                else if (dSq < bestHidDistSq)
                {
                    bestHidDistSq = dSq;
                    bestHidden = u;
                }
            }

            if (bestVisible != null) return bestVisible;
            if (bestHidden != null) { targetInvisible = true; return bestHidden; }
            return null;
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
            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < units.Count ? units[ev.BossUnitId] : null;
            EmitEvent(ev.BossUnitId, SimEventKind.AngraCue, abilityIndex: 1, position: AngraBossPos(ev, boss), secondaryId: AngraCueKind.Phase2Awaken);
        }

        void EnterAngraPhase3()
        {
            var ev = Rounds.AngraMainyu;
            if (ev.Phase3) return;
            if (!ev.Phase2) ev.Phase2 = true;
            ev.Phase3 = true;
            ev.Phase3Elapsed = 0f;
            var boss = ev.BossUnitId >= 0 && ev.BossUnitId < units.Count ? units[ev.BossUnitId] : null;
            ev.Phase3Origin = AngraBossPos(ev, boss);
            ev.ShockwaveCooldown = MathF.Min(ev.ShockwaveCooldown, 1.2f);
            ev.GiantCooldown = MathF.Min(ev.GiantCooldown, 1.6f);
            ev.MudCooldown = MathF.Min(ev.MudCooldown, 1.0f);
            ev.OrbCooldown = MathF.Min(ev.OrbCooldown, 1.8f);
            SyncAngraBossModifier();
            EmitEvent(ev.BossUnitId, SimEventKind.AngraCue, abilityIndex: 2, position: ev.Phase3Origin, secondaryId: AngraCueKind.Phase3Awaken);
        }

        void SyncAngraBossModifier()
        {
            var ev = Rounds.AngraMainyu;
            if (ev.BossUnitId < 0 || ev.BossUnitId >= units.Count) return;
            var mod = AngraGrailBossModifier.Of(units[ev.BossUnitId]);
            if (mod == null) return;
            mod.Phase2 = ev.Phase2;
            mod.Phase3 = ev.Phase3;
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
            int count = ev.Phase3 ? 3 : ev.Phase2 ? 2 : 1;
            int firstTargetId = -1;
            int firstTargetTeam = -1;

            Vector2 bossPos = AngraBossPos(ev, boss);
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
                    targetPos = ResolveArenaSpot(bossPos + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist, bossPos);
                }

                Vector2 face = SafeDirection(bossPos, targetPos, new Vector2(0f, -1f), out _);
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
            int count = ev.Phase3 ? 3 : ev.Phase2 ? 2 : 1;
            Vector2 bossPos = AngraBossPos(ev, boss);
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
                    pos = ResolveArenaSpot(chosen.Position + new Vector2(MathF.Cos(jitterAng), MathF.Sin(jitterAng)) * jitterDist, bossPos);
                }
                else
                {
                    float ang = ev.NextFloat01() * MathF.PI * 2f;
                    float zoneR = Rounds.HasCaptureZone ? Rounds.BaseZoneRadius : RoundState.DefaultZoneRadius;
                    float dist = 260f + ev.NextFloat01() * MathF.Min(920f, zoneR * 0.78f);
                    pos = ResolveArenaSpot(bossPos + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * dist, bossPos);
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

            Vector2 bossPos = AngraBossPos(ev, boss);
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
                    Position = bossPos + dir * (AngraMainyuEventState.BossHullRadius * 0.85f),
                    Direction = dir,
                    Traveled = 0f,
                    Speed = AngraMainyuEventState.OrbSpeed,
                    Radius = AngraMainyuEventState.OrbRadius,
                    HitMask = 0UL,
                };
                spawned++;
            }

            if (spawned > 0)
                EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: spawned, position: bossPos, secondaryId: AngraCueKind.OrbVolley);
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

            Vector2 bossPos = AngraBossPos(ev, boss);
            float r2 = AngraMainyuEventState.ShockwaveRadius * AngraMainyuEventState.ShockwaveRadius;
            float shockDamage = AngraMainyuEventState.ShockwaveDamage * ev.DamageMultiplier;
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var target = units[uIdx];
                if (target.Kind != UnitKind.Hero || !target.IsAlive || target.IsHiddenFromMap || target.IsProtected || target.IsComboProtected)
                    continue;
                if (Vector2.DistanceSquared(target.Position, bossPos) > r2) continue;

                var pushDir = SafeDirection(bossPos, target.Position, Vector2.UnitX, out _);
                var def = ResolveDefense(
                    target, AngraMainyuEventState.ShockwaveCombatLevel, pushDir, bossPos,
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

            EmitEvent(boss.Id, SimEventKind.AngraCue, abilityIndex: 0, position: bossPos, secondaryId: AngraCueKind.ShockwaveBlast);
        }
    }
}
