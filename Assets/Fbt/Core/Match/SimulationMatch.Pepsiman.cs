using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        bool suppressNextPepsimanBriefing;

        public int CountTeamRoundHeroes(int team)
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
                if (IsRoundHero(units[i]) && units[i].Team == team) count++;
            return count;
        }

        internal bool ShouldTriggerPepsimanRaceRound() =>
            PepsimanRaceState.AutoTriggerEnabled
            && Rounds.RoundNumber == PepsimanRaceState.EventRound
            && CountTeamRoundHeroes(0) >= PepsimanRaceState.MinPlayersPerTeam
            && CountTeamRoundHeroes(1) >= PepsimanRaceState.MinPlayersPerTeam;

        /// <summary>F10 / test trigger: starts Round 12 Pepsiman Race immediately (bypasses 2v2 minimum check).</summary>
        public void StartPepsimanEventRound(bool showBriefing = true)
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            carryingVoidTrialAcrossRound = false;
            projectiles.Clear();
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
            CleanupPepsimanRace(keepLastResult: false);
            Rounds.EventBriefing.ClearActive();
            ReturnRoundHeroes();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward) { u.Health = 0f; u.modifiers.Clear(); }
            }
            Rounds.RoundNumber = PepsimanRaceState.EventRound - 1;
            unchecked { Rounds.FreshMatchSeq++; }
            suppressNextPepsimanBriefing = !showBriefing;
            forceNextPepsimanRace = true;
            try { StartRound(); }
            finally
            {
                suppressNextPepsimanBriefing = false;
                forceNextPepsimanRace = false;
            }
        }

        bool forceNextPepsimanRace;
        internal bool IsStartingForcedPepsimanRace => forceNextPepsimanRace;

        /// <summary>F10 / test helper: skips the 10-second Pepsiman race start delay.</summary>
        public void SkipPepsimanStartDelay()
        {
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive) return;
            if (!Rounds.PepsimanRace.HasStartedRunning)
                Rounds.PepsimanRace.StartDelayRemaining = 0f;
        }

        /// <summary>F10 / test helper: grants a Big Pepsi Can directly to the specified hero.</summary>
        public bool GiveBigPepsiCanForTesting(Unit hero)
        {
            if (!IsAuthority || hero == null || !IsRoundHero(hero)) return false;
            return TryAddItem(hero, ItemId.BigPepsiCan, preferMain: true, out _, allowStash: true);
        }

        internal void BeginPepsimanRaceEvent()
        {
            var race = Rounds.PepsimanRace;
            bool prevHasCap = race.IsActive ? race.SavedHasCaptureZone : Rounds.HasCaptureZone;
            bool prevNoLimit = race.IsActive ? race.SavedNoTimeLimit : Rounds.NoTimeLimit;
            float prevActDur = race.IsActive ? race.SavedZoneActivationDuration : Rounds.ZoneActivationDuration;
            Vector2 prevCenter = race.IsActive ? race.SavedZoneCenter : Rounds.ZoneCenter;
            race.ClearActive(keepLastResult: false);
            race.IsActive = true;
            race.SavedHasCaptureZone = prevHasCap;
            race.SavedNoTimeLimit = prevNoLimit;
            race.SavedZoneActivationDuration = prevActDur;
            race.SavedZoneCenter = prevCenter;
            race.HasStartedRunning = false;
            race.StartDelayRemaining = PepsimanRaceState.StartDelay;
            race.ElapsedRaceSeconds = 0f;
            uint seed = ((uint)Tick * 2654435761u) ^ 0x5E951CA1u;
            race.RngState = seed != 0u ? seed : 0x5E951CA1u;

            // Disable normal round capture zone during the Pepsiman Race.
            Rounds.HasCaptureZone = false;
            Rounds.ZoneContested = false;
            Rounds.ZoneCaptureSuspended = false;
            Rounds.ZoneProgress0 = Rounds.ZoneProgress1 = 0f;
            Rounds.NoTimeLimit = true;
            Rounds.BuyTimeRemaining = 0f;

            // Anchor start/goal coordinates to valid Arena spots.
            race.Start0Pos = ResolveArenaSpot(PepsimanRaceState.DefaultTeam0Start, Rounds.Team0Spawn);
            race.Target0Pos = ResolveArenaSpot(PepsimanRaceState.DefaultTeam0Goal, new Vector2(6720f, -304f));
            race.Start1Pos = ResolveArenaSpot(PepsimanRaceState.DefaultTeam1Start, Rounds.Team1Spawn);
            race.Target1Pos = ResolveArenaSpot(PepsimanRaceState.DefaultTeam1Goal, new Vector2(-4576f, 4896f));
            race.RoutesBuilt = false;
            race.EnsureRoutes(Nav);

            // Spawn Team 0 & Team 1 Pepsimen at their bases.
            Vector2 f0, f1;
            Vector2 p0 = race.SampleRoutePosition(0, out f0);
            Vector2 p1 = race.SampleRoutePosition(1, out f1);
            var runner0 = SpawnOrReuseObjectiveUnit(team: 0, Loadouts.Pepsiman, p0, 10000f, f0, PepsimanRaceState.BaseSpeed);
            var runner1 = SpawnOrReuseObjectiveUnit(team: 1, Loadouts.Pepsiman, p1, 10000f, f1, PepsimanRaceState.BaseSpeed);
            race.Runner0Id = runner0.Id;
            race.Runner1Id = runner1.Id;
            runner0.modifiers.Add(new PepsimanRunnerModifier { Parent = runner0, Caster = runner0, TeamIndex = 0, LiveSpeed = 0f });
            runner1.modifiers.Add(new PepsimanRunnerModifier { Parent = runner1, Caster = runner1, TeamIndex = 1, LiveSpeed = 0f });

            // Spawn the 2 target Pepsi vending machines at the finish points (visible to everyone).
            var target0 = SpawnOrReuseObjectiveUnit(team: 0, Loadouts.PepsimanTargetMachine, race.Target0Pos, 10000f, new Vector2(-1f, 0f), 0f);
            var target1 = SpawnOrReuseObjectiveUnit(team: 1, Loadouts.PepsimanTargetMachine, race.Target1Pos, 10000f, new Vector2(1f, 0f), 0f);
            race.TargetMachine0Id = target0.Id;
            race.TargetMachine1Id = target1.Id;
            target0.modifiers.Add(new PepsimanTargetMachineModifier { Parent = target0, Caster = target0, TeamIndex = 0 });
            target1.modifiers.Add(new PepsimanTargetMachineModifier { Parent = target1, Caster = target1, TeamIndex = 1 });

            // Spawn 8 neutral vending machines (4 Pepsi, 4 Cola) near the routes.
            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
            {
                var spec = PepsimanRaceState.DefaultVendingSpecs[i];
                Vector2 pos = ResolveArenaSpot(spec.Position, spec.Position);
                string loadout = spec.IsPepsi ? Loadouts.PepsiVending : Loadouts.ColaVending;
                var vm = SpawnOrReuseObjectiveUnit(team: 2, loadout, pos, 99999f, new Vector2(0f, -1f), 0f);
                vm.HullRadius = 62f;
                vm.modifiers.Add(new PepsimanVendingModifier
                {
                    Parent = vm,
                    Caster = vm,
                    MachineIndex = (byte)i,
                    IsPepsi = spec.IsPepsi,
                    CooldownRemaining = 0f,
                });
                race.VendingMachines[i] = new PepsimanVendingSlot
                {
                    UnitId = vm.Id,
                    Position = pos,
                    IsPepsi = spec.IsPepsi,
                    CooldownRemaining = 0f,
                };
            }

            EnsurePepsimanEventHeroModifiers();

            if (!suppressNextPepsimanBriefing)
                BeginEventBriefing(RoundEventId.Round12Pepsiman);
        }

        void EnsurePepsimanEventHeroModifiers(float dt = 0f)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u)) continue;
                var mod = PepsimanEventHeroModifier.Of(u);
                if (mod == null)
                {
                    mod = new PepsimanEventHeroModifier { Parent = u, Caster = u };
                    u.modifiers.Add(mod);
                }
                else if (dt > 0f)
                {
                    mod.StepDamageWindow(dt);
                }
            }
        }

        Vector2 ResolveArenaSpot(Vector2 preferred, Vector2 fallback)
        {
            if (Nav == null || !Nav.IsLoaded) return preferred;
            if (Nav.IsWalkablePoint(preferred.X, preferred.Y) && Nav.ZoneId(preferred.X, preferred.Y) == MapNavGrid.ZoneArena)
                return preferred;
            var snapped = Nav.NearestFree(preferred, MapNavGrid.ZoneArena);
            if (Nav.IsWalkablePoint(snapped.X, snapped.Y) && Nav.ZoneId(snapped.X, snapped.Y) == MapNavGrid.ZoneArena)
                return snapped;
            return fallback;
        }

        Unit SpawnOrReuseObjectiveUnit(int team, string loadout, Vector2 pos, float maxHp, Vector2 facing, float moveSpeed)
        {
            Unit reuse = null;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Objective && !u.IsAlive && u.Team == team)
                {
                    reuse = u;
                    break;
                }
            }
            if (reuse == null)
            {
                reuse = Spawn(team, pos, maxHp, moveSpeed, loadout);
                reuse.Kind = UnitKind.Objective;
                reuse.OwnerUnitId = -1;
            }
            else
            {
                reuse.OwnerUnitId = -1;
                reuse.BaseMaxHealth = maxHp;
                reuse.MoveSpeed = moveSpeed;
                reuse.ClearAbilities();
                reuse.SetLoadout(loadout);
                Loadouts.Apply(reuse);
                reuse.Position = pos;
                reuse.Health = maxHp;
                reuse.modifiers.Clear();
                reuse.MoveTarget = null;
                reuse.Dash = null;
                reuse.Casting = null;
                reuse.Knockback = null;
                reuse.LockRemaining = 0f;
                reuse.AttackWardId = -1;
                reuse.AttackSwingRemaining = 0f;
                reuse.ClearPendingCast();
                reuse.ClearPendingItem();
                reuse.ClearBufferedOrders();
                for (int h = 0; h < reuse.history.Length; h++) reuse.history[h] = pos;
            }
            reuse.MagicResistance = 0f;
            reuse.HullRadius = HullRadius;
            Vector2 dir = facing.LengthSquared() > 1e-4f ? Vector2.Normalize(facing) : Vector2.UnitX;
            reuse.Facing = dir;
            reuse.FacingGoal = dir;
            RefreshCachedFlags();
            return reuse;
        }

        internal void StepPepsimanRace(float dt)
        {
            var race = Rounds.PepsimanRace;
            if (!race.IsActive) return;
            race.EnsureRoutes(Nav);

            // 0. If a Pepsiman has won and is drinking from the target vending machine, hold until celebration ends.
            if (race.IsVictoryCelebration)
            {
                ZeroPepsimanSpeeds();
                race.VictoryRemaining = MathF.Max(0f, race.VictoryRemaining - dt);
                if (race.VictoryRemaining <= Epsilon)
                    FinishPepsimanRace(race.VictoryTeam);
                return;
            }

            EnsurePepsimanEventHeroModifiers(dt);

            // 1. Tick 8 vending machine cooldowns and sync their modifier fields.
            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
            {
                var slot = race.VendingMachines[i];
                if (slot.CooldownRemaining > 0f)
                {
                    slot.CooldownRemaining = slot.CooldownRemaining - dt <= Epsilon ? 0f : slot.CooldownRemaining - dt;
                    race.VendingMachines[i] = slot;
                }
                var vmUnit = GetUnit(slot.UnitId);
                var vmMod = PepsimanVendingModifier.Of(vmUnit);
                if (vmMod != null) vmMod.CooldownRemaining = slot.CooldownRemaining;
            }

            // 2. Tick ground cans & automatic hero pickup when walking nearby with a free main slot.
            StepPepsimanGroundCans(dt);

            // 3. Check team wipe > 10 s fast-forward (accelerates BOTH Pepsimen x3).
            bool dead0 = IsTeamAllHeroesDead(0);
            bool dead1 = IsTeamAllHeroesDead(1);
            race.Team0AllDeadSeconds = dead0 ? race.Team0AllDeadSeconds + dt : 0f;
            race.Team1AllDeadSeconds = dead1 ? race.Team1AllDeadSeconds + dt : 0f;
            bool shouldFF = race.Team0AllDeadSeconds >= PepsimanRaceState.WipeTriggerSeconds
                         || race.Team1AllDeadSeconds >= PepsimanRaceState.WipeTriggerSeconds;
            if (shouldFF && !race.WipeFastForwardActive)
            {
                race.WipeFastForwardActive = true;
                EmitEvent(race.Runner0Id >= 0 ? race.Runner0Id : 0, SimEventKind.PepsimanCue, -1, default,
                    race.SampleRoutePosition(0, out _), (int)PepsimanCueKind.WipeFastForward);
            }
            else if (!shouldFF)
            {
                race.WipeFastForwardActive = false;
            }

            // 4. 10-second start delay before Pepsimen start running.
            if (!race.HasStartedRunning)
            {
                race.StartDelayRemaining = MathF.Max(0f, race.StartDelayRemaining - dt);
                SyncPepsimanRunnerUnit(0);
                SyncPepsimanRunnerUnit(1);
                if (race.StartDelayRemaining > Epsilon) return;

                race.HasStartedRunning = true;
                race.StartDelayRemaining = 0f;
                EmitEvent(race.Runner0Id >= 0 ? race.Runner0Id : 0, SimEventKind.PepsimanCue, -1, default,
                    race.Start0Pos, (int)PepsimanCueKind.RaceStart);
            }

            // 5. Advance both Pepsimen with exact sub-interval buff integration (guarantees exact tie on equal net cans!).
            float mult = race.WipeFastForwardActive ? PepsimanRaceState.WipeSpeedMultiplier : 1f;
            float effDt = dt * mult;
            race.ElapsedRaceSeconds += dt;

            float p0 = race.PepsiRemaining0, c0 = race.ColaRemaining0;
            float prog0 = race.Progress0;
            AdvancePepsimanProgress(effDt, ref prog0, ref p0, ref c0);
            race.Progress0 = prog0; race.PepsiRemaining0 = p0; race.ColaRemaining0 = c0;

            float p1 = race.PepsiRemaining1, c1 = race.ColaRemaining1;
            float prog1 = race.Progress1;
            AdvancePepsimanProgress(effDt, ref prog1, ref p1, ref c1);
            race.Progress1 = prog1; race.PepsiRemaining1 = p1; race.ColaRemaining1 = c1;

            SyncPepsimanRunnerUnit(0);
            SyncPepsimanRunnerUnit(1);

            // 6. Check finish line (simultaneous finish = exact draw!).
            bool fin0 = race.Progress0 >= PepsimanRaceState.CanonicalLength - 1e-3f;
            bool fin1 = race.Progress1 >= PepsimanRaceState.CanonicalLength - 1e-3f;
            if (!fin0 && !fin1) return;

            if (fin0 && fin1)
            {
                // Tie-break only if one meaningfully overshot by > 1e-2 (strictly equal net cans have identical progress).
                float diff = race.Progress0 - race.Progress1;
                if (MathF.Abs(diff) <= 0.05f)
                    FinishPepsimanRace(-1);
                else
                    StartPepsimanVictoryCelebration(diff > 0f ? 0 : 1);
            }
            else
            {
                StartPepsimanVictoryCelebration(fin0 ? 0 : 1);
            }
        }

        void StartPepsimanVictoryCelebration(int winnerTeam)
        {
            var race = Rounds.PepsimanRace;
            race.VictoryTeam = (sbyte)winnerTeam;
            race.VictoryRemaining = PepsimanRaceState.VictoryDuration;
            ZeroPepsimanSpeeds();

            var runner = GetUnit(race.RunnerOf(winnerTeam));
            var targetMachine = GetUnit(race.TargetMachineOf(winnerTeam));
            Vector2 targetPos = targetMachine != null ? targetMachine.Position : (winnerTeam == 0 ? race.Target0Pos : race.Target1Pos);
            if (runner != null)
            {
                // Position the winning Pepsiman right in front of the target vending machine, facing it cleanly.
                Vector2 fromMachine = runner.Position - targetPos;
                if (fromMachine.LengthSquared() < 1e-3f)
                    fromMachine = winnerTeam == 0 ? new Vector2(-1f, 0f) : new Vector2(1f, 0f);
                else
                    fromMachine = Vector2.Normalize(fromMachine);

                Vector2 standPos = targetPos + fromMachine * 108f;
                if (Nav != null && Nav.IsLoaded && !Nav.IsWalkablePoint(standPos.X, standPos.Y))
                    standPos = Nav.NearestFree(standPos, MapNavGrid.ZoneArena);
                Vector2 toMachine = targetPos - standPos;
                Vector2 face = toMachine.LengthSquared() > 1e-4f ? Vector2.Normalize(toMachine) : -fromMachine;

                runner.Position = standPos;
                runner.Facing = face;
                runner.FacingGoal = face;
                runner.MoveTarget = null;
                var runnerMod = PepsimanRunnerModifier.Of(runner);
                if (runnerMod != null) runnerMod.RevealedForVictory = true;
                if (targetMachine != null)
                {
                    targetMachine.Facing = -face;
                    targetMachine.FacingGoal = -face;
                }
            }

            EmitEvent(runner != null ? runner.Id : 0, SimEventKind.PepsimanCue, -1, default, targetPos, (int)PepsimanCueKind.RaceWin);
        }

        void ZeroPepsimanSpeeds()
        {
            var race = Rounds.PepsimanRace;
            for (int t = 0; t < 2; t++)
            {
                var r = GetUnit(race.RunnerOf(t));
                if (r == null) continue;
                r.MoveTarget = null;
                var mod = PepsimanRunnerModifier.Of(r);
                if (mod != null) mod.LiveSpeed = 0f;
            }
        }

        static void AdvancePepsimanProgress(float effDt, ref float progress, ref float pepsiRem, ref float colaRem)
        {
            float pepsiDt = MathF.Min(effDt, pepsiRem);
            pepsiRem = MathF.Max(0f, pepsiRem - pepsiDt);
            float colaDt = MathF.Min(effDt, colaRem);
            colaRem = MathF.Max(0f, colaRem - colaDt);
            progress += PepsimanRaceState.BaseSpeed * effDt
                      + PepsimanRaceState.CanSpeedDelta * pepsiDt
                      - PepsimanRaceState.CanSpeedDelta * colaDt;
            if (progress < 0f) progress = 0f;
        }

        void SyncPepsimanRunnerUnit(int team)
        {
            var race = Rounds.PepsimanRace;
            var runner = GetUnit(race.RunnerOf(team));
            if (runner == null || !runner.IsAlive) return;
            Vector2 pos = race.SampleRoutePosition(team, out var facing);
            runner.Position = pos;
            runner.Facing = facing;
            runner.FacingGoal = facing;
            runner.MoveTarget = race.HasStartedRunning ? (Vector2?)(team == 0 ? race.Target0Pos : race.Target1Pos) : null;
            var mod = PepsimanRunnerModifier.Of(runner);
            if (mod != null) mod.LiveSpeed = race.EffectiveSpeedOf(team);
        }

        bool IsTeamAllHeroesDead(int team)
        {
            bool hasAny = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsRoundHero(u) || u.Team != team) continue;
                hasAny = true;
                if (u.IsAlive || u.RoundRevivePending) return false;
            }
            return hasAny;
        }

        void StepPepsimanGroundCans(float dt)
        {
            var race = Rounds.PepsimanRace;
            for (int i = race.GroundCans.Count - 1; i >= 0; i--)
            {
                var gc = race.GroundCans[i];
                gc.Remaining -= dt;
                if (gc.Remaining <= 1e-4f)
                {
                    race.GroundCans.RemoveAt(i);
                    continue;
                }
                if (gc.DropperLockoutRemaining > 0f)
                    gc.DropperLockoutRemaining = gc.DropperLockoutRemaining - dt <= 1e-4f ? 0f : gc.DropperLockoutRemaining - dt;
                race.GroundCans[i] = gc;

                // Pick up by closest living hero within pickup radius with a free main slot (or matching stack).
                Unit picker = null;
                float bestDistSq = PepsimanRaceState.GroundCanPickupRadius * PepsimanRaceState.GroundCanPickupRadius;
                for (int uIdx = 0; uIdx < units.Count; uIdx++)
                {
                    var u = units[uIdx];
                    if (!IsRoundHero(u) || !u.IsAlive || u.IsHiddenFromMap) continue;
                    if (gc.DropperLockoutRemaining > 1e-4f && u.Id == gc.DropperUnitId) continue;
                    float dSq = Vector2.DistanceSquared(u.Position, gc.Position);
                    if (dSq > bestDistSq) continue;
                    if (!CanFitPepsimanCanInMain(u, gc.ItemId)) continue;
                    bestDistSq = dSq;
                    picker = u;
                }
                if (picker != null && TryAddItem(picker, gc.ItemId, preferMain: true, out _, allowStash: false))
                {
                    race.GroundCans.RemoveAt(i);
                    EmitEvent(picker.Id, SimEventKind.PepsimanCue, -1, default, gc.Position, (int)PepsimanCueKind.CanPickup);
                }
            }
        }

        static bool CanFitPepsimanCanInMain(Unit hero, ItemId id)
        {
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
            {
                var slot = hero.inventory[s];
                if (slot.IsEmpty) return true;
                if (slot.Id == id && !slot.Projected && ItemCatalog.IsStackable(id)) return true;
            }
            return false;
        }

        static bool HasPepsimanCanInMain(Unit hero, ItemId id)
        {
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                if (hero.inventory[s].Id == id) return true;
            return false;
        }

        internal void OnPepsimanHeroTookDamage(Unit hero, Unit source, float dealt)
        {
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive || Rounds.PepsimanRace.IsVictoryCelebration) return;
            if (hero == null || !IsRoundHero(hero) || !(dealt > 0f)) return;
            if (source != null && source.Team == hero.Team) return;

            var mod = PepsimanEventHeroModifier.Of(hero);
            if (mod == null)
            {
                mod = new PepsimanEventHeroModifier { Parent = hero, Caster = hero };
                hero.modifiers.Add(mod);
            }

            bool triggered = mod.RecordDamageAndCheckThreshold(dealt);
            if (!hero.IsAlive) mod.ClearDamageWindow();
            if (triggered)
                TryDropRandomPepsimanCanFromHero(hero);
        }

        void TryDropRandomPepsimanCanFromHero(Unit hero)
        {
            int totalCans = 0;
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                var slot = hero.inventory[s];
                if (!slot.IsEmpty && ItemCatalog.IsPepsimanEventCan(slot.Id))
                    totalCans += Math.Max(1, (int)slot.Charges);
            }
            if (totalCans <= 0) return;

            var race = Rounds.PepsimanRace;
            int pick = (int)(race.NextRng() % (uint)totalCans);
            int pickedSlot = -1;
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                var slot = hero.inventory[s];
                if (slot.IsEmpty || !ItemCatalog.IsPepsimanEventCan(slot.Id)) continue;
                int count = Math.Max(1, (int)slot.Charges);
                if (pick < count)
                {
                    pickedSlot = s;
                    break;
                }
                pick -= count;
            }
            if (pickedSlot < 0) return;

            ItemId canId = hero.inventory[pickedSlot].Id;
            int remainingCharges = hero.inventory[pickedSlot].Charges - 1;
            if (remainingCharges <= 0)
                hero.inventory[pickedSlot].Clear();
            else
                hero.inventory[pickedSlot].Charges = (ushort)remainingCharges;

            if (hero.PendingItemId == canId && !HasPepsimanCanInMain(hero, canId))
                hero.ClearPendingItem();

            float baseAngle = race.NextRngFloat() * MathF.PI * 2f;
            Vector2 dropPos = ResolvePepsimanCanDropPosition(hero.Position, baseAngle, PepsimanRaceState.DroppedCanScatterRadius);

            if (race.GroundCans.Count >= PepsimanRaceState.MaxGroundCans)
            {
                int oldestIdx = 0;
                float minRem = race.GroundCans[0].Remaining;
                for (int i = 1; i < race.GroundCans.Count; i++)
                {
                    if (race.GroundCans[i].Remaining < minRem)
                    {
                        minRem = race.GroundCans[i].Remaining;
                        oldestIdx = i;
                    }
                }
                race.GroundCans.RemoveAt(oldestIdx);
            }

            race.GroundCans.Add(new PepsimanGroundCan
            {
                Id = race.NextGroundCanId++,
                ItemId = canId,
                Position = dropPos,
                Remaining = PepsimanRaceState.GroundCanLifetime,
                DropperUnitId = hero.Id,
                DropperLockoutRemaining = PepsimanRaceState.DroppedCanOwnerPickupLockout,
            });
            EmitEvent(hero.Id, SimEventKind.PepsimanCue, -1, default, dropPos, (int)PepsimanCueKind.CanDrop);
        }

        Vector2 ResolvePepsimanCanDropPosition(Vector2 origin, float baseAngle, float radius)
        {
            Vector2 firstCandidate = origin + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * radius;
            if (Nav == null || !Nav.IsLoaded) return firstCandidate;
            for (int k = 0; k < 8; k++)
            {
                float a = baseAngle + k * (MathF.PI * 0.25f);
                Vector2 cand = origin + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
                if (Nav.IsWalkablePoint(cand.X, cand.Y) && Nav.ZoneId(cand.X, cand.Y) == MapNavGrid.ZoneArena)
                    return cand;
            }
            return Nav.NearestFree(firstCandidate, MapNavGrid.ZoneArena);
        }

        internal void HandlePepsimanVendingHit(Unit machine, Unit source)
        {
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive || machine == null) return;
            var vmMod = PepsimanVendingModifier.Of(machine);
            if (vmMod == null) return;
            int idx = vmMod.MachineIndex;
            if (idx < 0 || idx >= PepsimanRaceState.VendingCount) return;

            var race = Rounds.PepsimanRace;
            var slot = race.VendingMachines[idx];
            if (slot.CooldownRemaining > 0f) return;

            // Resolve owning hero (works if hit by hero, master, or summon!).
            Unit hero = ResolveOwningHero(source);
            if (hero == null || !IsRoundHero(hero)) return;

            slot.CooldownRemaining = PepsimanRaceState.VendingCooldown;
            race.VendingMachines[idx] = slot;
            vmMod.CooldownRemaining = slot.CooldownRemaining;

            ItemId canId = slot.IsPepsi ? ItemId.PepsiCan : ItemId.ColaCan;
            bool added = TryAddItem(hero, canId, preferMain: true, out _, allowStash: false);
            if (!added && race.GroundCans.Count < PepsimanRaceState.MaxGroundCans)
            {
                Vector2 toHero = hero.Position - machine.Position;
                Vector2 dir = toHero.LengthSquared() > 1e-4f ? Vector2.Normalize(toHero) : new Vector2(0f, -1f);
                Vector2 dropPos = machine.Position + dir * 115f;
                if (Nav != null && Nav.IsLoaded && !Nav.IsWalkablePoint(dropPos.X, dropPos.Y))
                    dropPos = Nav.NearestFree(dropPos, MapNavGrid.ZoneArena);
                race.GroundCans.Add(new PepsimanGroundCan
                {
                    Id = race.NextGroundCanId++,
                    ItemId = canId,
                    Position = dropPos,
                    Remaining = PepsimanRaceState.GroundCanLifetime,
                    DropperUnitId = -1,
                    DropperLockoutRemaining = 0f,
                });
            }
            EmitEvent(machine.Id, SimEventKind.PepsimanCue, -1, default, machine.Position, (int)PepsimanCueKind.VendingDispense);
        }

        Unit ResolveOwningHero(Unit source)
        {
            if (source == null) return null;
            if (source.Kind == UnitKind.Hero) return source;
            if (source.OwnerUnitId >= 0)
            {
                var owner = GetUnit(source.OwnerUnitId);
                if (owner != null && owner.Kind == UnitKind.Hero) return owner;
            }
            return null;
        }

        internal bool IsValidPepsimanCanTarget(Unit caster, ItemId canId, Unit target)
        {
            if (caster == null || target == null || !target.IsAlive) return false;
            if (!Rounds.PepsimanRace.IsActive || Rounds.PepsimanRace.IsVictoryCelebration) return false;
            if (target.Loadout != Loadouts.Pepsiman) return false;
            if (canId == ItemId.PepsiCan) return target.Team == caster.Team;
            if (canId == ItemId.ColaCan) return target.Team != caster.Team && (target.Team == 0 || target.Team == 1);
            return false;
        }

        internal bool ExecutePepsimanCanThrow(Unit caster, int slot, ItemId canId, int targetUnitId)
        {
            if (!Rounds.PepsimanRace.IsActive) return false;
            var target = GetUnit(targetUnitId);
            if (!IsValidPepsimanCanTarget(caster, canId, target)) return false;
            if (!TryGetItemCastOrigin(caster, canId, target.Position, out var origin))
                origin = caster.Position;

            float distSq = Vector2.DistanceSquared(origin, target.Position);
            float maxR = PepsimanRaceState.CanThrowRange + 1f;
            if (distSq > maxR * maxR) return false;

            ConsumeItemCharge(caster, slot, canId, cd: PepsimanRaceState.CanThrowCooldown);

            // Launch an unblockable, unparriable tracking projectile that spins in flight and applies speed on arrival.
            var pp = ProjectileParams.Tracking(target.Id, radius: 48f, level: 0, dieWithSource: false);
            pp.CollideWithAttacks = false;
            var proj = LaunchTrackingProjectile(caster, null, target,
                speed: PepsimanRaceState.CanProjectileSpeed, duration: 4.5f, pp,
                distance: 4500f, slowImmune: true, origin: origin, sourceItem: canId);
            if (proj != null)
            {
                var updated = proj.Params;
                updated.HitUnits = false;
                updated.CollideWithAttacks = false;
                proj.Params = updated;
            }

            if (IsAuthority)
            {
                Rounds.PepsimanRace.RecordCanThrown(caster.Id);
                EmitEvent(caster.Id, SimEventKind.PepsimanCue, -1, default, caster.Position, (int)PepsimanCueKind.VendingDispense);
            }
            return true;
        }

        internal void OnPepsimanCanProjectileHit(Unit source, Projectile proj)
        {
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive || proj == null) return;
            var target = GetUnit(proj.TargetUnitId);
            if (target == null || !target.IsAlive || target.Loadout != Loadouts.Pepsiman) return;

            var race = Rounds.PepsimanRace;
            int casterId = source != null ? source.Id : proj.SourceId;
            if (proj.SourceItem == ItemId.PepsiCan)
            {
                if (target.Team == 0) race.PepsiRemaining0 += PepsimanRaceState.CanBuffDuration;
                else race.PepsiRemaining1 += PepsimanRaceState.CanBuffDuration;
                EmitEvent(casterId, SimEventKind.PepsimanCue, -1, default, target.Position, (int)PepsimanCueKind.PepsiHit);
            }
            else if (proj.SourceItem == ItemId.ColaCan)
            {
                if (target.Team == 0) race.ColaRemaining0 += PepsimanRaceState.CanBuffDuration;
                else race.ColaRemaining1 += PepsimanRaceState.CanBuffDuration;
                EmitEvent(casterId, SimEventKind.PepsimanCue, -1, default, target.Position, (int)PepsimanCueKind.ColaHit);
            }
            SyncPepsimanRunnerUnit(target.Team);
        }

        void FinishPepsimanRace(int winnerTeam)
        {
            var race = Rounds.PepsimanRace;
            int mvpId = -1;
            if (winnerTeam == 0 || winnerTeam == 1)
            {
                // Award Big Pepsi Can to the winning team player who threw the most Pepsi + Cola cans.
                int bestCount = -1;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u) || u.Team != winnerTeam) continue;
                    int thrown = race.GetCansThrown(u.Id);
                    if (thrown > bestCount)
                    {
                        bestCount = thrown;
                        mvpId = u.Id;
                    }
                }
                if (mvpId >= 0)
                {
                    var mvp = GetUnit(mvpId);
                    if (mvp != null)
                        TryAddItem(mvp, ItemId.BigPepsiCan, preferMain: true, out _, allowStash: true);
                }
                if (!race.IsVictoryCelebration)
                    EmitEvent(race.RunnerOf(winnerTeam) >= 0 ? race.RunnerOf(winnerTeam) : 0, SimEventKind.PepsimanCue, -1, default,
                        winnerTeam == 0 ? race.Target0Pos : race.Target1Pos, (int)PepsimanCueKind.RaceWin);
            }
            else
            {
                EmitEvent(race.Runner0Id >= 0 ? race.Runner0Id : 0, SimEventKind.PepsimanCue, -1, default,
                    race.Target0Pos, (int)PepsimanCueKind.RaceDraw);
            }

            race.LastWinnerTeam = (sbyte)winnerTeam;
            race.LastMvpUnitId = mvpId;
            CleanupPepsimanRace(keepLastResult: true);
            EndRound(winnerTeam, winnerTeam >= 0 ? RoundEndReason.PepsimanWin : RoundEndReason.PepsimanDraw);
        }

        internal void CleanupPepsimanRace(bool keepLastResult)
        {
            var race = Rounds.PepsimanRace;
            if (race.IsActive)
            {
                Rounds.HasCaptureZone = race.SavedHasCaptureZone;
                Rounds.NoTimeLimit = race.SavedNoTimeLimit;
                if (race.SavedHasCaptureZone)
                {
                    Rounds.ZoneActivationDuration = race.SavedZoneActivationDuration;
                    if (!Rounds.HasZoneLayout)
                        Rounds.ZoneCenter = race.SavedZoneCenter;
                }
            }
            KillObjectiveIfAlive(race.Runner0Id);
            KillObjectiveIfAlive(race.Runner1Id);
            KillObjectiveIfAlive(race.TargetMachine0Id);
            KillObjectiveIfAlive(race.TargetMachine1Id);
            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
                KillObjectiveIfAlive(race.VendingMachines[i].UnitId);
            for (int i = 0; i < units.Count; i++)
            {
                var mods = units[i].modifiers;
                for (int m = mods.Count - 1; m >= 0; m--)
                    if (mods[m] is PepsimanEventHeroModifier)
                        mods.RemoveAt(m);
            }
            StripPepsimanRaceCans();
            race.ClearActive(keepLastResult);
        }

        void KillObjectiveIfAlive(int unitId)
        {
            var u = GetUnit(unitId);
            if (u == null) return;
            u.Health = 0f;
            u.modifiers.Clear();
            u.MoveTarget = null;
        }

        internal void StripPepsimanRaceCans()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                for (int s = 0; s < u.inventory.Length; s++)
                {
                    var id = u.inventory[s].Id;
                    if (id == ItemId.PepsiCan || id == ItemId.ColaCan)
                        u.inventory[s].Clear();
                }
                if (u.PendingItemId == ItemId.PepsiCan || u.PendingItemId == ItemId.ColaCan)
                    u.ClearPendingItem();
            }
        }

        internal bool ExecuteBigPepsiCan(Unit caster, int slot)
        {
            if (caster == null || !caster.IsAlive || BigPepsiCanDriverModifier.Of(caster) != null)
                return false;

            ConsumeItemCharge(caster, slot, ItemId.BigPepsiCan, cd: 1f);

            if (IsAuthority)
            {
                caster.MoveTarget = null;
                caster.Dash = null;
                caster.Casting = null;
                caster.AttackWardId = -1;
                caster.ClearPendingCast();
                caster.ClearPendingItem();

                var vehicle = SpawnOrReuseObjectiveUnit(
                    team: caster.Team,
                    loadout: Loadouts.BigPepsiCanVehicle,
                    pos: caster.Position,
                    maxHp: BigPepsiCanVehicleModifier.VehicleMaxHealth,
                    facing: caster.Facing,
                    moveSpeed: BigPepsiCanVehicleModifier.MinSpeed);
                vehicle.OwnerUnitId = caster.Id;
                vehicle.MagicResistance = 0f;
                vehicle.HullRadius = BigPepsiCanVehicleModifier.VehicleHullRadius;

                var vm = new BigPepsiCanVehicleModifier
                {
                    Parent = vehicle,
                    Caster = caster,
                    Remaining = BigPepsiCanDriverModifier.VehicleDuration,
                    DriverUnitId = caster.Id,
                    CurrentSpeed = BigPepsiCanVehicleModifier.MinSpeed,
                    SteeringActive = false,
                    SteerTarget = caster.Position,
                };
                vehicle.modifiers.Add(vm);

                var dm = new BigPepsiCanDriverModifier
                {
                    Parent = caster,
                    Caster = caster,
                    Remaining = BigPepsiCanDriverModifier.VehicleDuration,
                    VehicleUnitId = vehicle.Id,
                };
                caster.modifiers.Add(dm);

                EmitEvent(caster.Id, SimEventKind.PepsimanCue, -1, default, caster.Position, (int)PepsimanCueKind.BigCanMount);
            }
            return true;
        }

        internal void DetonateBigPepsiCan(Unit vehicle)
        {
            if (!IsAuthority || vehicle == null) return;
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            if (vm == null || vm.Detonated) return;
            vm.Detonated = true;

            Vector2 center = vehicle.Position;
            var driver = GetUnit(vm.DriverUnitId);

            // Eject driver first so the driver also takes the 1000 pure explosion damage!
            if (driver != null)
            {
                for (int i = driver.modifiers.Count - 1; i >= 0; i--)
                    if (driver.modifiers[i] is BigPepsiCanDriverModifier)
                        driver.modifiers.RemoveAt(i);
                Vector2 safePos = center;
                if (Nav != null && Nav.IsLoaded && !Nav.IsWalkablePoint(safePos.X, safePos.Y))
                    safePos = Nav.NearestFree(safePos, MapNavGrid.ZoneArena);
                driver.Position = safePos;
                driver.MoveTarget = null;
            }

            vehicle.Health = 0f;
            vehicle.modifiers.Clear();
            vehicle.MoveTarget = null;

            EmitEvent(driver != null ? driver.Id : vehicle.Id, SimEventKind.PepsimanCue, -1, default, center, (int)PepsimanCueKind.BigCanExplode);

            float explodeDmg = vm.CurrentExplodeDamage;

            // Deal pure damage (1000 giant / 500 shrunk) in 500 u radius to ALL living targetable units (enemies, allies, AND driver, like DoomShroom + self).
            Unit source = driver ?? vehicle;
            var prevSource = activeDamageSource;
            activeDamageSource = DamageSourceKind.Item;
            using (BeginDamageScope(-(int)ItemId.BigPepsiCan - 2))
            {
                try
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u == vehicle || !u.IsAlive || !u.IsTargetable) continue;
                        if (u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective) continue;
                        if (u.IsProtected || u.IsComboProtected) continue;
                        if (source != null && u.Team != source.Team && IsDirectOnlyFrom(u, source.Team)) continue;
                        float hitR = BigPepsiCanVehicleModifier.ExplodeRadius + u.ExtraHullRadius;
                        if (Vector2.DistanceSquared(center, u.Position) > hitR * hitR) continue;
                        ApplyDamage(source, u, explodeDmg, isDirect: false);
                    }
                }
                finally
                {
                    activeDamageSource = prevSource;
                }
            }
        }

        internal void CleanupActiveBigPepsiCansOnRoundReset()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Loadout == Loadouts.BigPepsiCanVehicle && u.IsAlive)
                {
                    var vm = BigPepsiCanVehicleModifier.Of(u);
                    if (vm != null)
                    {
                        var driver = GetUnit(vm.DriverUnitId);
                        if (driver != null)
                        {
                            for (int m = driver.modifiers.Count - 1; m >= 0; m--)
                                if (driver.modifiers[m] is BigPepsiCanDriverModifier)
                                    driver.modifiers.RemoveAt(m);
                        }
                        vm.Detonated = true;
                    }
                    u.Health = 0f;
                    u.modifiers.Clear();
                }
            }
        }

        /// <summary>Clamps free-pathing movement (buildings/cliffs ignored) to the outer walkable arena bounds.</summary>
        internal Vector2 ClampFreePathToArena(Vector2 from, Vector2 desired)
        {
            if (Nav == null || !Nav.IsLoaded) return desired;
            if (!Nav.IsExterior(desired.X, desired.Y, MapNavGrid.ZoneArena))
                return desired;
            Vector2 lo = from, hi = desired;
            for (int i = 0; i < 6; i++)
            {
                Vector2 mid = (lo + hi) * 0.5f;
                if (!Nav.IsExterior(mid.X, mid.Y, MapNavGrid.ZoneArena)) lo = mid;
                else hi = mid;
            }
            return lo;
        }

        /// <summary>Returns the live rideable vehicle currently driven by <paramref name="unit"/>, if any.</summary>
        public Unit GetDrivenVehicle(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                int vid = unit.modifiers[i].DrivenVehicleUnitId;
                if (vid < 0) continue;
                var v = GetUnit(vid);
                if (v != null && v.IsAlive) return v;
            }
            return null;
        }

        /// <summary>
        /// Direct fog-of-war vision check for a world point (ignoring RevealThroughFog modifiers),
        /// used so vending machine cooldowns are only visible when the team actually sees the machine.
        /// </summary>
        public bool HasDirectTeamVisionOfPoint(Vector2 pos, int viewerTeam)
        {
            if (viewerTeam != 0 && viewerTeam != 1) return true;
            return HasTeamSight(pos, viewerTeam, ignoreWardsAndZone: false);
        }
    }
}
