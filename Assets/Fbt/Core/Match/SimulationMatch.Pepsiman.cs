using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        bool suppressNextPepsimanBriefing;
        bool forceNextPepsimanRace;
        internal bool IsStartingForcedPepsimanRace => forceNextPepsimanRace;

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

        /// <summary>F10 / test trigger: starts Round 12 Pepsiman Containment Breach immediately (bypasses 2v2 minimum check).</summary>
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
            if (Rounds.AngraMainyu.Active)
                CleanupAngraMainyuEvent();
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

        /// <summary>F10 / test helper: skips the 10-second Pepsiman containment breach countdown.</summary>
        public void SkipPepsimanStartDelay()
        {
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive) return;
            if (!Rounds.PepsimanRace.HasBreached)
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
            race.ClearActive(keepLastResult: false);
            race.IsActive = true;
            race.HasBreached = false;
            race.StartDelayRemaining = PepsimanRaceState.StartDelay;
            race.ElapsedEventSeconds = 0f;
            race.OrbitSign = 1;
            uint seed = ((uint)Tick * 2654435761u) ^ 0x5E951CA1u;
            race.RngState = seed != 0u ? seed : 0x5E951CA1u;

            // Anchor anomaly & vending ring around the active capture zone center (regular combat round stays intact!).
            Vector2 preferredCenter = Rounds.HasCaptureZone
                ? Rounds.ZoneCenter
                : (Rounds.Team0Spawn + Rounds.Team1Spawn) * 0.5f;
            if (!IsFinite(preferredCenter))
                preferredCenter = PepsimanRaceState.DefaultAnomalyCenter;
            race.ArenaCenter = ResolveArenaSpot(preferredCenter, PepsimanRaceState.DefaultAnomalyCenter);

            // Spawn ONE neutral Pepsiman anomaly in the center of the arena (hostile to both teams).
            var anomaly = SpawnOrReuseObjectiveUnit(
                team: 2,
                Loadouts.Pepsiman,
                race.ArenaCenter,
                maxHp: 10000f,
                facing: new Vector2(0f, -1f),
                moveSpeed: 0f);
            race.AnomalyUnitId = anomaly.Id;
            anomaly.modifiers.Add(new PepsimanRunnerModifier
            {
                Parent = anomaly,
                Caster = anomaly,
                LiveSpeed = 0f,
                IsEnraged = false,
                IsDrinking = false,
            });

            // Spawn 4 neutral vending machines (2 Pepsi + 2 Cola) symmetrically for both teams:
            // 2 INSIDE the active capture zone (1 Pepsi + 1 Cola on opposite flanks perpendicular to the team axis)
            // and 2 OUTSIDE the capture zone (1 Pepsi + 1 Cola on mirrored outer flanks — equidistant for both teams).
            float zoneRadius = Rounds.HasCaptureZone ? Rounds.BaseZoneRadius : RoundState.DefaultZoneRadius;
            Vector2 teamAxis = Rounds.Team1Spawn - Rounds.Team0Spawn;
            float baseAngle = teamAxis.LengthSquared() > 1f ? MathF.Atan2(teamAxis.Y, teamAxis.X) : 0f;
            float[] angleOffsets =
            {
                 MathF.PI * 0.5f, // Inside zone — Pepsi (flank A, equidistant to both teams)
                -MathF.PI * 0.5f, // Inside zone — Cola  (flank B, equidistant to both teams)
                -MathF.PI * 0.5f, // Outside zone — Pepsi (flank B outer, equidistant to both teams)
                 MathF.PI * 0.5f, // Outside zone — Cola  (flank A outer, equidistant to both teams)
            };
            bool[] isPepsiSlots = { true, false, true, false };
            bool[] insideZoneSlots = { true, true, false, false };

            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
            {
                bool isPepsi = isPepsiSlots[i];
                bool insideZone = insideZoneSlots[i];
                Vector2 pos = ResolvePepsimanVendingSpot(race.ArenaCenter, zoneRadius, insideZone, baseAngle + angleOffsets[i], race.VendingMachines, i);
                string loadout = isPepsi ? Loadouts.PepsiVending : Loadouts.ColaVending;
                Vector2 faceToCenter = race.ArenaCenter - pos;
                Vector2 facing = faceToCenter.LengthSquared() > 1e-4f ? Vector2.Normalize(faceToCenter) : new Vector2(0f, -1f);
                var vm = SpawnOrReuseObjectiveUnit(team: 2, loadout, pos, 99999f, facing, 0f);
                vm.HullRadius = 62f;
                vm.modifiers.Add(new PepsimanVendingModifier
                {
                    Parent = vm,
                    Caster = vm,
                    MachineIndex = (byte)i,
                    IsPepsi = isPepsi,
                    CooldownRemaining = 0f,
                });
                race.VendingMachines[i] = new PepsimanVendingSlot
                {
                    UnitId = vm.Id,
                    Position = pos,
                    IsPepsi = isPepsi,
                    CooldownRemaining = 0f,
                };
            }

            EnsurePepsimanEventHeroModifiers();

            if (!suppressNextPepsimanBriefing)
                BeginEventBriefing(RoundEventId.Round12Pepsiman);
        }

        Vector2 ResolvePepsimanVendingSpot(Vector2 center, float zoneRadius, bool insideZone, float preferredAngle,
            PepsimanVendingSlot[] placed, int placedCount)
        {
            float idealRadius = insideZone
                ? MathF.Max(380f, zoneRadius * PepsimanRaceState.VendingInsideRadiusFactor)
                : zoneRadius + PepsimanRaceState.VendingOutsideMargin;

            if (Nav == null || !Nav.IsLoaded)
            {
                return center + new Vector2(MathF.Cos(preferredAngle), MathF.Sin(preferredAngle)) * idealRadius;
            }

            float minDist = insideZone ? 340f : zoneRadius + 160f;
            float maxDist = insideZone ? MathF.Max(460f, zoneRadius - 140f) : zoneRadius + 1200f;
            float[] radii = insideZone
                ? new[] { idealRadius, zoneRadius * 0.45f, zoneRadius * 0.68f, zoneRadius * 0.36f, zoneRadius * 0.78f }
                : new[] { idealRadius, zoneRadius + 300f, zoneRadius + 560f, zoneRadius + 720f, zoneRadius + 220f, zoneRadius + 920f };
            float[] angleShifts = { 0f, 0.22f, -0.22f, 0.45f, -0.45f, 0.72f, -0.72f, 1.05f, -1.05f, 1.40f, -1.40f };

            for (int pass = 0; pass < 2; pass++)
            {
                float propClearance = pass == 0 ? 180f : 80f;
                for (int rIdx = 0; rIdx < radii.Length; rIdx++)
                {
                    float r = radii[rIdx];
                    if (r < minDist || r > maxDist) continue;
                    for (int aIdx = 0; aIdx < angleShifts.Length; aIdx++)
                    {
                        float a = preferredAngle + angleShifts[aIdx];
                        Vector2 cand = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                        if (!Nav.IsWalkablePoint(cand.X, cand.Y) || Nav.ZoneId(cand.X, cand.Y) != MapNavGrid.ZoneArena)
                            continue;
                        float d = Vector2.Distance(cand, center);
                        if (d < minDist || d > maxDist)
                            continue;
                        if (TooCloseToOtherVending(cand, placed, placedCount, 340f))
                            continue;
                        if (OverlapsMapProp(cand, propClearance))
                            continue;
                        return cand;
                    }
                }
            }

            Vector2 fallback = center + new Vector2(MathF.Cos(preferredAngle), MathF.Sin(preferredAngle)) * idealRadius;
            return ResolveArenaSpot(fallback, center);
        }

        static bool TooCloseToOtherVending(Vector2 pt, PepsimanVendingSlot[] placed, int placedCount, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < placedCount; i++)
                if (Vector2.DistanceSquared(pt, placed[i].Position) < minSq) return true;
            return false;
        }

        bool OverlapsMapProp(Vector2 pt, float minClearance)
        {
            if (Nav == null || Nav.Props == null) return false;
            var props = Nav.Props;
            for (int i = 0; i < props.Length; i++)
            {
                float req = props[i].SpatialExtent + (props[i].Kind == MapPropKind.Tree ? minClearance * 1.25f : minClearance);
                if (Vector2.DistanceSquared(pt, props[i].Position) < req * req)
                    return true;
            }
            return false;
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

            EnsurePepsimanEventHeroModifiers(dt);

            // 1. Tick 4 vending machine cooldowns and sync their modifier fields.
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

            // 3. Tick per-hero tackle cooldowns.
            for (int i = race.TackleCooldowns.Count - 1; i >= 0; i--)
            {
                var entry = race.TackleCooldowns[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 1e-4f) race.TackleCooldowns.RemoveAt(i);
                else race.TackleCooldowns[i] = entry;
            }

            var anomaly = GetUnit(race.AnomalyUnitId);
            if (anomaly == null || !anomaly.IsAlive) return;

            // 4. 30-second countdown (Pepsiman Theme plays, vending machines are already live) before Pepsiman emerges.
            if (!race.HasBreached)
            {
                race.StartDelayRemaining = MathF.Max(0f, race.StartDelayRemaining - dt);
                SyncAnomalyModifier(anomaly, 0f);
                if (race.StartDelayRemaining > Epsilon) return;

                race.HasBreached = true;
                race.StartDelayRemaining = 0f;
                EmitEvent(anomaly.Id, SimEventKind.PepsimanCue, -1, default, anomaly.Position, (int)PepsimanCueKind.BreachStart);
            }

            race.ElapsedEventSeconds += dt;

            // 5. While drinking a thrown Pepsi can, Pepsiman pauses to enjoy it before resuming hunt.
            if (race.DrinkRemaining > 0f)
            {
                race.DrinkRemaining = race.DrinkRemaining - dt <= 1e-4f ? 0f : race.DrinkRemaining - dt;
                anomaly.MoveTarget = null;
                SyncAnomalyModifier(anomaly, 0f);
                return;
            }

            // 6. Tick per-hero Pepsi ignore timers (5 s of full ignore after Pepsiman finishes his sip).
            for (int i = race.IgnoredHeroes.Count - 1; i >= 0; i--)
            {
                var entry = race.IgnoredHeroes[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 1e-4f) race.IgnoredHeroes.RemoveAt(i);
                else race.IgnoredHeroes[i] = entry;
            }

            // 7. Short recovery beat after tackling a hero.
            if (race.TacklePauseRemaining > 0f)
            {
                race.TacklePauseRemaining = race.TacklePauseRemaining - dt <= 1e-4f ? 0f : race.TacklePauseRemaining - dt;
                anomaly.MoveTarget = null;
                SyncAnomalyModifier(anomaly, 0f);
                return;
            }

            // 8. Select chase target: Cola-marked hero (most recent) > nearest ready hero > nearest hero > ArenaCenter.
            Unit target = SelectPepsimanAnomalyTarget(anomaly, out bool enraged);
            race.IsEnraged = enraged;
            race.ChaseTargetUnitId = target != null ? target.Id : -1;

            float moveSpeed = enraged ? PepsimanRaceState.EnragedSpeed : PepsimanRaceState.BaseSpeed;
            float turnRate = enraged ? PepsimanRaceState.EnragedTurnRateRad : PepsimanRaceState.BaseTurnRateRad;

            Vector2 desiredDir = Vector2.Zero;
            float liveSpeed = 0f;

            if (target != null)
            {
                Vector2 toTarget = target.Position - anomaly.Position;
                float dist = toTarget.Length();
                bool onCd = race.IsOnTackleCooldown(target.Id);
                if (onCd)
                {
                    // Circle menacingly around a recently tackled target until tackle cooldown expires.
                    Vector2 radial = dist > 1e-3f ? toTarget / dist : anomaly.Facing;
                    Vector2 tangent = new Vector2(-radial.Y, radial.X) * race.OrbitSign;
                    float radialBias = Math.Clamp((dist - PepsimanRaceState.OrbitDistance) / 140f, -0.85f, 0.85f);
                    Vector2 steer = tangent + radial * radialBias;
                    desiredDir = steer.LengthSquared() > 1e-4f ? Vector2.Normalize(steer) : tangent;
                    liveSpeed = moveSpeed * 0.88f;
                }
                else
                {
                    desiredDir = dist > 1e-3f ? toTarget / dist : anomaly.Facing;
                    liveSpeed = moveSpeed;
                }
                anomaly.MoveTarget = target.Position;
            }
            else
            {
                Vector2 toCenter = race.ArenaCenter - anomaly.Position;
                float dist = toCenter.Length();
                if (dist > 90f)
                {
                    desiredDir = toCenter / dist;
                    liveSpeed = PepsimanRaceState.BaseSpeed * 0.85f;
                    anomaly.MoveTarget = race.ArenaCenter;
                }
                else
                {
                    anomaly.MoveTarget = null;
                    liveSpeed = 0f;
                }
            }

            if (liveSpeed > 1f && desiredDir.LengthSquared() > 1e-4f)
            {
                float curAngle = MathF.Atan2(anomaly.Facing.Y, anomaly.Facing.X);
                float goalAngle = MathF.Atan2(desiredDir.Y, desiredDir.X);
                float delta = goalAngle - curAngle;
                while (delta > MathF.PI) delta -= 2f * MathF.PI;
                while (delta < -MathF.PI) delta += 2f * MathF.PI;

                float maxStep = turnRate * dt;
                float newAngle = MathF.Abs(delta) <= maxStep ? goalAngle : curAngle + MathF.Sign(delta) * maxStep;
                anomaly.Facing = new Vector2(MathF.Cos(newAngle), MathF.Sin(newAngle));
                anomaly.FacingGoal = anomaly.Facing;

                Vector2 desiredPos = anomaly.Position + anomaly.Facing * (liveSpeed * dt);
                anomaly.Position = ClampFreePathToArena(anomaly.Position, desiredPos);
            }

            SyncAnomalyModifier(anomaly, liveSpeed);

            // 9. Check tackle collisions against all eligible heroes.
            CheckPepsimanAnomalyTackles(anomaly);
        }

        Unit SelectPepsimanAnomalyTarget(Unit anomaly, out bool enraged)
        {
            var race = Rounds.PepsimanRace;

            // Priority 1: Any living targetable hero marked with Cola (most recent mark wins; Pepsi-ignored heroes are strictly skipped).
            Unit bestCola = null;
            long bestColaTick = long.MinValue;
            float bestColaDistSq = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsEligibleAnomalyVictim(u, ignoreInvis: true)) continue;
                var mark = PepsimanColaMarkModifier.Of(u);
                if (mark == null) continue;
                float dSq = Vector2.DistanceSquared(anomaly.Position, u.Position);
                if (bestCola == null || mark.MarkedTick > bestColaTick || (mark.MarkedTick == bestColaTick && dSq < bestColaDistSq))
                {
                    bestCola = u;
                    bestColaTick = mark.MarkedTick;
                    bestColaDistSq = dSq;
                }
            }
            if (bestCola != null)
            {
                enraged = true;
                return bestCola;
            }

            enraged = false;

            // Priority 2: Nearest non-ignored living hero (preferring heroes not on tackle cooldown within 900 u).
            Unit bestReady = null;
            float bestReadyDistSq = float.MaxValue;
            Unit bestAny = null;
            float bestAnyDistSq = float.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsEligibleAnomalyVictim(u, ignoreInvis: false)) continue;
                float dSq = Vector2.DistanceSquared(anomaly.Position, u.Position);
                if (dSq < bestAnyDistSq)
                {
                    bestAnyDistSq = dSq;
                    bestAny = u;
                }
                if (!race.IsOnTackleCooldown(u.Id) && dSq < bestReadyDistSq)
                {
                    bestReadyDistSq = dSq;
                    bestReady = u;
                }
            }

            if (bestReady != null && (bestAny == null || bestReadyDistSq <= 900f * 900f || bestReady == bestAny))
                return bestReady;
            return bestAny;
        }

        bool IsEligibleAnomalyVictim(Unit u, bool ignoreInvis)
        {
            if (u == null || !IsRoundHero(u) || !u.IsAlive) return false;
            if (u.IsHiddenFromMap || u.IsProtected || u.IsComboProtected || !u.IsTargetable) return false;
            if (Rounds.PepsimanRace.IsHeroIgnored(u.Id)) return false;
            if (!ignoreInvis && u.IsInvisible) return false;
            return true;
        }

        void CheckPepsimanAnomalyTackles(Unit anomaly)
        {
            var race = Rounds.PepsimanRace;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                bool hasColaMark = PepsimanColaMarkModifier.Of(u) != null;
                if (!IsEligibleAnomalyVictim(u, ignoreInvis: hasColaMark)) continue;
                if (race.IsOnTackleCooldown(u.Id)) continue;

                float hitR = PepsimanRaceState.TackleRadius + u.HullRadius;
                if (Vector2.DistanceSquared(anomaly.Position, u.Position) > hitR * hitR) continue;

                race.SetTackleCooldown(u.Id, PepsimanRaceState.TacklePerUnitCooldown);
                race.TacklePauseRemaining = PepsimanRaceState.TackleRecoveryPause;
                race.OrbitSign = (sbyte)(-race.OrbitSign);

                float dmg = hasColaMark ? PepsimanRaceState.EnragedTackleDamage : PepsimanRaceState.TackleDamage;
                var prevSource = activeDamageSource;
                activeDamageSource = DamageSourceKind.Item;
                try
                {
                    ApplyDamage(anomaly, u, dmg, isDirect: false, triggerReactions: false);
                }
                finally
                {
                    activeDamageSource = prevSource;
                }

                // Respect interrupt-safety checklist: never force-end combos or bypass shields/stun-immune/ReactionCharm guards.
                Vector2 travel = u.Position - anomaly.Position;
                if (travel.LengthSquared() < 1e-4f) travel = anomaly.Facing;
                if (u.IsAlive
                    && !HasBlockingDefense(u, anomaly, attackLevel: 0, travel, isProjectile: false, isUnitTargeted: false)
                    && CanGrabEnemy(this, anomaly, u, combatLevel: 0))
                {
                    ApplyModifier<StunModifier>(anomaly, u, PepsimanRaceState.TackleStunDuration);
                    Vector2 push = Vector2.Normalize(travel + anomaly.Facing * 0.5f);
                    ApplyKnockback(u, anomaly, push, PepsimanRaceState.TackleKnockbackDist, PepsimanRaceState.TackleKnockbackDuration, isDirect: false);
                }

                EmitEvent(anomaly.Id, SimEventKind.PepsimanCue, -1, default, u.Position, (int)PepsimanCueKind.AnomalyTackle);
                break;
            }
        }

        void SyncAnomalyModifier(Unit anomaly, float liveSpeed)
        {
            if (anomaly == null) return;
            var race = Rounds.PepsimanRace;
            var mod = PepsimanRunnerModifier.Of(anomaly);
            if (mod == null) return;
            mod.LiveSpeed = liveSpeed;
            mod.IsEnraged = race.IsEnraged;
            mod.IsDrinking = race.IsDrinking;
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
            if (!IsAuthority || !Rounds.PepsimanRace.IsActive) return;
            if (hero == null || !IsRoundHero(hero) || !(dealt > 0f)) return;
            if (source != null && source.Team == hero.Team) return;
            if (source != null && (source.Id == Rounds.PepsimanRace.AnomalyUnitId
                || source.Loadout == Loadouts.Pepsiman
                || PepsimanRunnerModifier.Of(source) != null))
            {
                if (!hero.IsAlive) PepsimanEventHeroModifier.Of(hero)?.ClearDamageWindow();
                return;
            }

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
            if (!Rounds.PepsimanRace.IsActive) return false;
            if (canId == ItemId.PepsiCan)
                return Rounds.PepsimanRace.HasBreached && target.Loadout == Loadouts.Pepsiman && target.Id == Rounds.PepsimanRace.AnomalyUnitId;
            if (canId == ItemId.ColaCan)
                return target.Kind == UnitKind.Hero && target.Team != caster.Team && CanHitEnemy(caster, target, isDirect: true);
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
            if (target == null || !target.IsAlive) return;

            var race = Rounds.PepsimanRace;
            int casterId = source != null ? source.Id : proj.SourceId;
            if (proj.SourceItem == ItemId.PepsiCan)
            {
                if (target.Loadout != Loadouts.Pepsiman || target.Id != race.AnomalyUnitId) return;

                race.DrinkRemaining = PepsimanRaceState.PepsiDrinkDuration;
                race.TacklePauseRemaining = 0f;
                race.IsEnraged = false;

                Unit throwerHero = ResolveOwningHero(source);
                if (throwerHero != null && IsRoundHero(throwerHero))
                {
                    race.SetHeroIgnored(throwerHero.Id, PepsimanRaceState.PepsiIgnoreDuration);
                    ClearColaMarkOnUnit(throwerHero);
                }

                SyncAnomalyModifier(target, 0f);
                EmitEvent(casterId, SimEventKind.PepsimanCue, -1, default, target.Position, (int)PepsimanCueKind.PepsiDrink);
            }
            else if (proj.SourceItem == ItemId.ColaCan)
            {
                if (target.Kind != UnitKind.Hero) return;
                if (target.IsProtected || target.IsComboProtected || target.IsHiddenFromMap) return;

                var existing = PepsimanColaMarkModifier.Of(target);
                if (existing != null)
                {
                    existing.Remaining = PepsimanRaceState.ColaMarkDuration;
                    existing.MarkedTick = Tick;
                    existing.Caster = source ?? target;
                }
                else
                {
                    target.modifiers.Add(new PepsimanColaMarkModifier
                    {
                        Parent = target,
                        Caster = source ?? target,
                        Remaining = PepsimanRaceState.ColaMarkDuration,
                        MarkedTick = Tick,
                    });
                }

                EmitEvent(casterId, SimEventKind.PepsimanCue, -1, default, target.Position, (int)PepsimanCueKind.ColaMark);
            }
        }

        static void ClearColaMarkOnUnit(Unit u)
        {
            if (u == null) return;
            for (int m = u.modifiers.Count - 1; m >= 0; m--)
                if (u.modifiers[m] is PepsimanColaMarkModifier)
                    u.modifiers.RemoveAt(m);
        }

        internal void FinishPepsimanEventOnRoundEnd(int winnerTeam)
        {
            var race = Rounds.PepsimanRace;
            if (!race.IsActive) return;

            int mvpId = -1;
            if (winnerTeam == 0 || winnerTeam == 1)
            {
                float bestScore = -1f;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!IsRoundHero(u) || u.Team != winnerTeam) continue;
                    float score = u.RoundDamageDealt
                        + race.GetCansThrown(u.Id) * PepsimanRaceState.MvpCanThrowScoreBonus
                        + (u.IsAlive ? 1f : 0f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        mvpId = u.Id;
                    }
                }
                if (mvpId >= 0)
                {
                    var mvp = GetUnit(mvpId);
                    if (mvp != null)
                        TryAddItem(mvp, ItemId.BigPepsiCan, preferMain: true, out _, allowStash: true);
                }
            }

            race.LastWinnerTeam = (sbyte)(winnerTeam == 0 || winnerTeam == 1 ? winnerTeam : -1);
            race.LastMvpUnitId = mvpId;
            CleanupPepsimanRace(keepLastResult: true);
        }

        internal void CleanupPepsimanRace(bool keepLastResult)
        {
            var race = Rounds.PepsimanRace;
            KillObjectiveIfAlive(race.AnomalyUnitId);
            for (int i = 0; i < PepsimanRaceState.VendingCount; i++)
                KillObjectiveIfAlive(race.VendingMachines[i].UnitId);
            for (int i = 0; i < units.Count; i++)
            {
                var mods = units[i].modifiers;
                for (int m = mods.Count - 1; m >= 0; m--)
                    if (mods[m] is PepsimanEventHeroModifier || mods[m] is PepsimanColaMarkModifier)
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
