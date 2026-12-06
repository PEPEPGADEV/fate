using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class MobaFightingSystemsTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";
        const string ItemRoot = "Assets/Data/Resources/npc/items/";

        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) s.ReadState(r);
        }

        (Unit hero, Unit master) SpawnPair(int team, Vector2 pos, string heroLoadout, string masterLoadout, float speed = 300f, float maxHp = 2000f)
        {
            var hero = sim.Spawn(team, pos, maxHp, speed, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        static MapNavGrid BuildGrid(int w, int h, float cell = 64f, Action<byte[], byte[], float[], int, int> configure = null)
        {
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            int hw = w * 2, hh = h * 2;
            var heights = new float[hw * hh];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            configure?.Invoke(flags, zones, heights, hw, hh);
            return MapNavGrid.Create(w, h, cell, 0f, 0f, hw, hh, cell * 0.5f, flags, zones, heights);
        }

        static void SetCellHeight(float[] heights, int hw, int col, int row, float z)
        {
            int hc = col * 2, hr = row * 2;
            heights[hr * hw + hc] = z;
            heights[hr * hw + hc + 1] = z;
            heights[(hr + 1) * hw + hc] = z;
            heights[(hr + 1) * hw + hc + 1] = z;
        }

        Unit PlantWard(Unit hero, ItemId wardItem, Vector2 targetPos)
        {
            sim.TryAddItem(hero, wardItem);
            int slot = hero.FindItemSlot(wardItem);
            Simulation.Face(hero, targetPos - hero.Position, instant: true);
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(slot, targetPos)));
            return sim.Units.Last(u => u.Kind == UnitKind.Ward && u.Team == hero.Team && u.IsAlive);
        }

        [Test]
        public void BuyTimePhase_BlocksCombatClampsMovementAllowsEconomy_VerifiesEndReasonsAndRematch()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, kiri) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f);
            var (zen, rin) = SpawnPair(1, s0 + new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin, speed: 4000f);

            // Plant an enemy ward near team 0 spawn and activate Ikki's Combat Boost before match start.
            var enemyWard = PlantWard(zen, ItemId.WardObserver, s0 + new Vector2(120f, 0f));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            sim.IssueMove(zen, s1);
            Run(1.6);

            float baseAgi = ikki.BaseAgility;
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: RoundState.DefaultBuyTime);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.AreEqual(RoundState.DefaultBuyTime, sim.Rounds.BuyTimeRemaining, 0.01f);

            // Economy & preparation work during buy phase: Base Shop, Stash transfer, Holy Grail boons, Black Market bids.
            ikki.Gold = 15000;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.GuardCharm));
            int guardSlot = ikki.FindItemSlot(ItemId.GuardCharm);
            Assert.GreaterOrEqual(guardSlot, 0);

            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick, preferMain: false));
            Assert.IsFalse(ikki.Inventory[ItemCatalog.MainSlotCount].IsEmpty);
            Assert.IsTrue(sim.TransferStashToInventory(ikki));
            Assert.IsTrue(ikki.Inventory[ItemCatalog.MainSlotCount].IsEmpty);

            sim.AddHolyGrailShards(ikki, 2);
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonStats));
            Assert.IsTrue(sim.SpendHolyGrailShard(ikki, RoundState.BoonMasterUpgrade));
            Assert.AreEqual(baseAgi + RoundState.GrailStatBonus, ikki.BaseAgility, 0.01f);
            Assert.IsTrue(kiri.MasterUpgraded);
            Assert.IsTrue(sim.PlaceBlackMarketBid(ikki, 0, sim.Rounds.BlackMarket.Lots[0].StartPrice));

            // Combat orders are rejected during buy phase.
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)), "Casts blocked in buy phase");
            Assert.IsFalse(sim.Apply(ikki, Order.UseItem(guardSlot)), "Active items blocked in buy phase");
            Assert.IsFalse(sim.Apply(ikki, Order.AttackUnit(enemyWard.Id, enemyWard.Position)), "Ward attacks blocked in buy phase");

            // AttackMove skips CombatBoost blink and falls through to clamped base movement.
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(Vector2.Zero)));
            Assert.Less(ikki.LastBlinkTick, 0, "CombatBoost blink must not trigger during buy phase");

            // Walking toward center arena clamps inside BaseShopRadius; round & capture timers stay frozen.
            Run(3.0);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.LessOrEqual(Vector2.Distance(ikki.Position, s0), RoundState.BaseShopRadius);
            Assert.IsTrue(sim.IsInBaseShop(ikki));
            Assert.AreEqual(RoundState.RoundDuration, sim.Rounds.Remaining, 0.01f, "Round timer frozen during buy phase");
            Assert.AreEqual(BlackMarketState.AuctionDuration, sim.Rounds.BlackMarket.Remaining, 0.01f);

            // Snapshot preserves buy-time fields.
            var snapBuy = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snapBuy);
            CollectionAssert.AreEqual(snapBuy, Snapshot(mirror));
            Assert.IsTrue(mirror.Rounds.InBuyPhase);
            Assert.AreEqual(sim.Rounds.BuyTimeRemaining, mirror.Rounds.BuyTimeRemaining, 1e-4f);

            // Finish remaining 2.0s of buy phase -> combat, ward attacks, and capture zone unlock.
            Run(2.05);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.AreEqual(0f, sim.Rounds.BuyTimeRemaining, 1e-4f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(guardSlot)));
            Assert.IsTrue(sim.Apply(ikki, Order.AttackUnit(enemyWard.Id, enemyWard.Position)));

            // 1. ZoneCapture end reason (after 25s activation delay + 20s capture).
            Assert.IsTrue(sim.Apply(ikki, Order.Move(Vector2.Zero)));
            Run(RoundState.DefaultZoneActivationDelay + RoundState.ZoneCaptureTime + 1.0);
            Assert.AreEqual(RoundEndReason.ZoneCapture, sim.Rounds.LastEndReason);
            Assert.AreEqual(0, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team0Score);
            Assert.AreEqual(2, sim.Rounds.RoundNumber);

            // 2. Elimination end reason.
            Run(5.1); // buy phase of round 2
            sim.ApplyDamage(zen, ikki, 99999f);
            Run(7.2);
            Assert.AreEqual(RoundEndReason.Elimination, sim.Rounds.LastEndReason);
            Assert.AreEqual(1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.Team1Score);
            Assert.AreEqual(3, sim.Rounds.RoundNumber);

            // 3. MutualWipeDraw end reason.
            Run(5.1); // buy phase of round 3
            sim.ApplyDamage(zen, ikki, 99999f);
            sim.ApplyDamage(ikki, zen, 99999f);
            Run(7.2);
            Assert.AreEqual(RoundEndReason.MutualWipeDraw, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(4, sim.Rounds.RoundNumber);

            // 4. TimeoutDraw end reason.
            Run(5.1 + 120.2);
            Assert.AreEqual(RoundEndReason.TimeoutDraw, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);

            // Finish match and trigger Rematch().
            for (int i = 0; i < RoundState.RoundWinTarget; i++) sim.AddRoundWin(0);
            Assert.IsTrue(sim.Rounds.MatchEnded);

            sim.Rematch();
            Assert.IsFalse(sim.Rounds.MatchEnded);
            Assert.AreEqual(-1, sim.Rounds.MatchWinner);
            Assert.AreEqual(0, sim.Rounds.Team0Score);
            Assert.AreEqual(0, sim.Rounds.Team1Score);
            Assert.AreEqual(RoundEndReason.None, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner);
            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsFalse(enemyWard.IsAlive);

            Assert.AreEqual(3125, ikki.Gold, "Kiritsugu grants +25% round gold (2500 -> 3125)");
            Assert.AreEqual(0, ikki.GrailShards);
            Assert.AreEqual(0, ikki.GrailBoonsMask);
            Assert.AreEqual(0, ikki.Kills);
            Assert.AreEqual(0, ikki.Deaths);
            Assert.AreEqual(0f, ikki.RoundDamageDealt);
            Assert.AreEqual(0f, ikki.TotalDamageDealt);
            Assert.AreEqual(-1, ikki.LastDamagedTick);
            Assert.AreEqual(baseAgi, ikki.BaseAgility, 0.01f, "Grail stat bonus cleared on Rematch");
            Assert.IsFalse(kiri.MasterUpgraded);
            Assert.IsFalse(kiri.MasterEmpowered);
            for (int s = 0; s < ItemCatalog.TotalSlotCount; s++)
                Assert.IsTrue(ikki.Inventory[s].IsEmpty, $"Ikki slot {s} should be empty after Rematch");
            Assert.IsTrue(zen.HasItem(ItemId.ZelretchSword), "Rin master re-syncs Zelretch Sword on Rematch");
        }

        [Test]
        public void KillFeedAndScoreboardTelemetry_TracksKillsDeathsDamageAndSnapshotsByteIdentically()
        {
            var s0 = new Vector2(-150f, 0f);
            var s1 = new Vector2(150f, 0f);
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, new Vector2(110f, 0f), Loadouts.Zenitsu, Loadouts.Rin, maxHp: 500f);
            sim.StartMatch(s0, s1, new Vector2(0f, 2000f));

            sim.Step();
            float firstDealt = sim.ApplyDamage(ikki, zen, 460f);
            Assert.AreEqual(460f, firstDealt, 0.01f);
            Assert.AreEqual(sim.Tick, zen.LastDamagedTick);
            Assert.AreEqual(460f, ikki.RoundDamageDealt, 0.01f);
            Assert.AreEqual(460f, ikki.TotalDamageDealt, 0.01f);

            // Finish Zenitsu (40 HP left) with IkkiQ (ability index 0, cast time 0.36s).
            Simulation.Face(ikki, zen.Position - ikki.Position, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, zen.Position)));
            Run(0.45);

            Assert.IsFalse(zen.IsAlive);
            Assert.AreEqual(1, ikki.Kills);
            Assert.AreEqual(1, zen.Deaths);
            Assert.AreEqual(500f, ikki.RoundDamageDealt, 0.01f);
            Assert.AreEqual(500f, ikki.TotalDamageDealt, 0.01f);

            var killEvents = sim.Events.Where(e => e.Kind == SimEventKind.HeroKilled).ToList();
            Assert.AreEqual(1, killEvents.Count);
            Assert.AreEqual(zen.Id, killEvents[0].UnitId);
            Assert.AreEqual(ikki.Id, killEvents[0].SecondaryId);
            Assert.AreEqual(0, killEvents[0].AbilityIndex);

            // Snapshot round-trip while HeroKilled event and scoreboard telemetry are active.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));

            var mIkki = mirror.GetUnit(ikki.Id);
            var mZen = mirror.GetUnit(zen.Id);
            Assert.AreEqual(1, mIkki.Kills);
            Assert.AreEqual(1, mZen.Deaths);
            Assert.AreEqual(500f, mIkki.RoundDamageDealt, 0.01f);
            Assert.AreEqual(500f, mIkki.TotalDamageDealt, 0.01f);
            Assert.AreEqual(zen.LastDamagedTick, mZen.LastDamagedTick);
            var mKill = mirror.Events.Single(e => e.Kind == SimEventKind.HeroKilled);
            Assert.AreEqual(zen.Id, mKill.UnitId);
            Assert.AreEqual(ikki.Id, mKill.SecondaryId);
            Assert.AreEqual(0, mKill.AbilityIndex);

            // Next round resets RoundDamageDealt to 0 while preserving TotalDamageDealt, Kills, and Deaths.
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(0f, ikki.RoundDamageDealt, 0.001f);
            Assert.AreEqual(500f, ikki.TotalDamageDealt, 0.01f);
            Assert.AreEqual(1, ikki.Kills);
            Assert.AreEqual(1, zen.Deaths);

            // Item kill encodes -(int)itemId - 2 in AbilityIndex (s0 and s1 are 300u apart, inside PigBrick range).
            sim.ApplyDamage(zen, ikki, ikki.Health - 20f);
            sim.TryAddItem(zen, ItemId.PigBrick);
            int brickSlot = zen.FindItemSlot(ItemId.PigBrick);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(brickSlot, ikki.Position, ikki.Id)));
            Run(1.4);
            Assert.IsFalse(ikki.IsAlive);
            var itemKill = sim.Events.Last(e => e.Kind == SimEventKind.HeroKilled);
            Assert.AreEqual(ikki.Id, itemKill.UnitId);
            Assert.AreEqual(zen.Id, itemKill.SecondaryId);
            Assert.AreEqual(-(int)ItemId.PigBrick - 2, itemKill.AbilityIndex);

            var itemBytes = Snapshot(sim);
            Restore(mirror, itemBytes);
            CollectionAssert.AreEqual(itemBytes, Snapshot(mirror));
        }

        [Test]
        public void SimulationPause_FreezesTickMovementCastsCooldownsAndRoundTimers_AndRoundTripsSnapshots()
        {
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Cast IkkiQ first (0.36s cast + 0.14s lock) so slot 0 enters cooldown, then start Zenitsu walking and Ikki casting W.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.6);
            Assert.Greater(ikki.Abilities[0].CooldownRemaining, 1f);

            Assert.IsTrue(sim.Apply(zen, Order.Move(Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero))); // IkkiW 0.40s cast
            Run(0.1);

            long tickBefore = sim.Tick;
            Vector2 posBefore = zen.Position;
            float castBefore = ikki.CastRemaining;
            float cdBefore = ikki.Abilities[0].CooldownRemaining;
            float roundRemBefore = sim.Rounds.Remaining;
            Assert.IsNotNull(ikki.Casting);
            Assert.Greater(castBefore, 0.1f);

            sim.Paused = true;
            sim.PauseTeam = 1;

            // Orders and steps are frozen while paused.
            Assert.IsFalse(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Assert.IsFalse(sim.Apply(zen, Order.Move(s1)));
            Run(2.0);

            Assert.AreEqual(tickBefore, sim.Tick);
            Assert.AreEqual(posBefore, zen.Position);
            Assert.AreEqual(castBefore, ikki.CastRemaining, 1e-6f);
            Assert.AreEqual(cdBefore, ikki.Abilities[0].CooldownRemaining, 1e-6f);
            Assert.AreEqual(roundRemBefore, sim.Rounds.Remaining, 1e-6f);

            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsTrue(mirror.Paused);
            Assert.AreEqual(1, mirror.PauseTeam);

            // Unpausing resumes everything normally.
            sim.Paused = false;
            sim.PauseTeam = -1;
            Run(0.15);
            Assert.Greater(sim.Tick, tickBefore);
            Assert.Less(zen.Position.X, posBefore.X);
            Assert.Less(ikki.CastRemaining, castBefore);
            Assert.Less(ikki.Abilities[0].CooldownRemaining, cdBefore);
            Assert.Less(sim.Rounds.Remaining, roundRemBefore);
        }

        [Test]
        public void LineOfSightAndFogOfWar_EnforcesHighGroundWallsTreesWardsAndCaptureZoneVision()
        {
            // 60x10 grid (Cell = 64 => 3840 x 640):
            // - cols 6..9, rows 0..4: high-ground plateau (z = 128)
            // - col 20, rows 0..9: solid building wall (NavSightBlocked, unwalkable)
            // - col 3, row 7: NavTree blocker
            var nav = BuildGrid(60, 10, configure: (flags, zones, heights, hw, _) =>
            {
                for (int r = 0; r <= 4; r++)
                    for (int c = 6; c <= 9; c++)
                        SetCellHeight(heights, hw, c, r, 128f);

                for (int r = 0; r < 10; r++)
                {
                    flags[r * 60 + 20] = MapNavGrid.NavSightBlocked;
                    zones[r * 60 + 20] = MapNavGrid.ZoneOutside;
                }

                flags[7 * 60 + 3] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;
            });

            var lowPt = nav.CellCenter(2, 2);
            var highPt = nav.CellCenter(7, 2);
            Assert.IsFalse(nav.HasLineOfSight(lowPt, highPt), "Low ground cannot see up onto 128u cliff");
            Assert.IsTrue(nav.HasLineOfSight(highPt, lowPt), "High ground sees down onto low ground");

            var westOfWall = nav.CellCenter(18, 6);
            var eastOfWall = nav.CellCenter(22, 6);
            var wallCenter = nav.CellCenter(20, 6);
            Assert.IsTrue(nav.HasSightBlocker(wallCenter.X, wallCenter.Y));
            Assert.IsFalse(nav.HasLineOfSight(westOfWall, eastOfWall), "NavSightBlocked wall blocks LoS");

            var westOfTree = nav.CellCenter(0, 7);
            var eastOfTree = nav.CellCenter(5, 7);
            var treeCenter = nav.CellCenter(3, 7);
            Assert.IsTrue(nav.HasSightBlocker(treeCenter.X, treeCenter.Y));
            Assert.IsFalse(nav.HasLineOfSight(westOfTree, eastOfTree), "NavTree cell blocks LoS beyond melee range");

            sim = new Simulation(isAuthority: true, nav: nav);
            var (ikki, _) = SpawnPair(0, westOfWall, Loadouts.Ikki, Loadouts.Kiritsugu, speed: 4000f);
            var (zen, _) = SpawnPair(1, eastOfWall, Loadouts.Zenitsu, Loadouts.Rin, speed: 4000f);

            Assert.IsFalse(sim.IsVisibleToTeam(zen, 0), "Enemy behind wall is in fog of war");

            // Unit-target order (PigBrick) is rejected on fogged enemy, while point skillshot (PigBrickPoint) works.
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.TryAddItem(ikki, ItemId.PigBrickPoint);
            Assert.IsFalse(sim.Apply(ikki, Order.UseItem(0, zen.Position, zen.Id)), "Cannot unit-target fogged enemy");
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1, zen.Position)), "Point skillshot still fires into fog");
            Run(15.5); // clear shared PigBrick cooldown

            // Plant Sentry Ward across the wall (within WardSentry cast range 500u): 0 base vision without team sight.
            var wardSpot = nav.CellCenter(21, 6);
            PlantWard(ikki, ItemId.WardSentry, wardSpot);
            Assert.IsFalse(sim.HasTeamSight(zen.Position, 0), "Sentry ward has 0 base sight");
            Assert.IsFalse(sim.IsVisibleToTeam(zen, 0));

            // Plant Observer Ward across the wall: grants team sight (and combines with Sentry to reveal invisibility).
            var obs = PlantWard(ikki, ItemId.WardObserver, wardSpot);
            Assert.IsTrue(sim.HasTeamSight(zen.Position, 0));
            Assert.IsTrue(sim.IsVisibleToTeam(zen, 0));

            sim.ApplyModifier<InvisibleModifier>(zen, zen, 5f);
            Assert.IsTrue(sim.IsVisibleToTeam(zen, 0), "Observer sight + Sentry true sight reveals invisible enemy");
            sim.Dispel(zen, strong: false, buffs: true, debuffs: false);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, zen.Position, zen.Id)), "Unit-target works once Observer reveals enemy");
            Run(2.2); // let PigBrick hit and stun expire before Zenitsu kills the ward

            // Zenitsu destroys the Observer Ward in 3 melee hits -> fog returns.
            Assert.IsTrue(sim.Apply(zen, Order.AttackUnit(obs.Id, obs.Position)));
            Run(3.6);
            Assert.IsFalse(obs.IsAlive);
            Assert.IsFalse(sim.IsVisibleToTeam(zen, 0));

            // Capture Zone on the east half (col 44, radius 1200u) stays dark before activation, then grants unobstructed vision to both teams.
            var zoneCenter = nav.CellCenter(44, 6);
            sim.StartMatch(nav.CellCenter(1, 2), nav.CellCenter(58, 2), captureZoneCenter: zoneCenter);
            Assert.IsTrue(sim.Apply(zen, Order.Move(zoneCenter)));
            Run(0.6);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            Assert.IsFalse(sim.HasTeamSight(zoneCenter, 0), "Inactive capture zone must not reveal fog before activation");
            Run(RoundState.DefaultZoneActivationDelay);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            Assert.IsTrue(sim.HasTeamSight(zoneCenter, 0));
            Assert.IsTrue(sim.HasTeamSight(zoneCenter, 1));
            Assert.IsTrue(sim.IsVisibleToTeam(zen, 0), "Active Capture Zone grants unobstructed vision to both teams");
        }

        [Test]
        public void LineOfSightAndSightMasks_HandleSlopesCliffsMeleeWalls2x2TreesAndVisualParity()
        {
            // 30x15 grid (Cell = 64):
            // - row 1, cols 2..5: gentle ramp (0 -> 32 -> 64 -> 96u, <= CliffSightHeight)
            // - rows 3..5, cols 6..9: 128u cliff plateau (> CliffSightHeight)
            // - col 15, rows 0..14: solid building wall (NavSightBlocked)
            // - cols 3..4, rows 8..9: 2x2 NavTree trunk patch; (9, 8) & (12, 1): standalone NavTree cells
            var nav = BuildGrid(30, 15, configure: (flags, zones, heights, hw, _) =>
            {
                SetCellHeight(heights, hw, 2, 1, 0f);
                SetCellHeight(heights, hw, 3, 1, 32f);
                SetCellHeight(heights, hw, 4, 1, 64f);
                SetCellHeight(heights, hw, 5, 1, 96f);

                for (int r = 3; r <= 5; r++)
                    for (int c = 6; c <= 9; c++)
                        SetCellHeight(heights, hw, c, r, 128f);

                for (int r = 0; r < 15; r++)
                {
                    flags[r * 30 + 15] = MapNavGrid.NavSightBlocked;
                    zones[r * 30 + 15] = MapNavGrid.ZoneOutside;
                }

                for (int r = 8; r <= 9; r++)
                    for (int c = 3; c <= 4; c++)
                        flags[r * 30 + c] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;

                flags[8 * 30 + 9] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;
                flags[1 * 30 + 12] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;
            });

            // 1. Gentle slope (0 -> 96u) is visible both ways; 128u cliff blocks low -> high (even adjacent) and allows high -> low.
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(1, 1), nav.CellCenter(5, 1)), "Gentle 96u slope visible upward");
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(5, 1), nav.CellCenter(1, 1)), "Gentle 96u slope visible downward");
            Assert.IsFalse(nav.HasLineOfSight(nav.CellCenter(5, 4), nav.CellCenter(6, 4)), "128u cliff blocks upward sight even at 64u");
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(6, 4), nav.CellCenter(5, 4)), "128u cliff sees down onto low ground");

            // 2. Melee unit (<= 150u) on/against a NavSightBlocked wall cell remains visible, without leaking through the wall.
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(13, 6), nav.CellCenter(15, 6)), "Melee target (128u <= 150u) against wall cell stays visible");
            Assert.IsFalse(nav.HasLineOfSight(nav.CellCenter(12, 6), nav.CellCenter(15, 6)), "Wall cell blocks beyond 150u melee range");
            Assert.IsFalse(nav.HasLineOfSight(nav.CellCenter(14, 6), nav.CellCenter(16, 6)), "Intermediate wall cell still blocks across wall within 150u");

            // 3. Viewer brushing/standing in a 2x2 NavTree patch sees outward past its own 2x2 trunk, while distant trees still block.
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(3, 8), nav.CellCenter(7, 8)), "Viewer in 2x2 tree patch sees east past (4,8)");
            Assert.IsTrue(nav.HasLineOfSight(nav.CellCenter(3, 8), nav.CellCenter(6, 10)), "Viewer in 2x2 tree patch sees diagonally past (4,9)");
            Assert.IsFalse(nav.HasLineOfSight(nav.CellCenter(3, 8), nav.CellCenter(11, 8)), "Distant NavTree at (9,8) still blocks LoS");
            Assert.IsFalse(nav.HasLineOfSight(nav.CellCenter(1, 8), nav.CellCenter(7, 8)), "Outside viewer is blocked by 2x2 NavTree patch");

            // 4. StampSightMask & StampCircleMask light visible ground and front wall/tree faces while keeping occluded/cliff cells at 0.
            var mask = new byte[nav.Width * nav.Height];
            nav.StampSightMask(nav.CellCenter(12, 4), radius: 640f, mask, featherUnits: 96f);

            Assert.AreEqual(255, mask[4 * 30 + 12], "Viewer cell is fully lit");
            Assert.AreEqual(255, mask[4 * 30 + 14], "Open cell before wall is fully lit");
            Assert.AreEqual(255, mask[4 * 30 + 15], "Front cell of NavSightBlocked wall facing viewer is lit");
            Assert.AreEqual(0, mask[4 * 30 + 16], "Cell behind NavSightBlocked wall stays dark");
            Assert.AreEqual(0, mask[4 * 30 + 17], "Deeper cell behind wall stays dark");

            Assert.AreEqual(255, mask[1 * 30 + 12], "Front cell of NavTree facing viewer is lit");
            Assert.AreEqual(0, mask[0 * 30 + 12], "Cell behind NavTree stays dark");

            Assert.AreEqual(0, mask[4 * 30 + 9], "128u cliff edge cell stays dark from low ground");
            Assert.AreEqual(0, mask[4 * 30 + 8], "128u cliff interior stays dark from low ground");
            Assert.AreEqual(0, mask[4 * 30 + 3], "Low ground behind 128u cliff plateau stays in shadow");

            // Feather band (dist = 576u in (544u..640u)) produces smooth intermediate alpha on unobstructed north ray.
            byte feathered = mask[13 * 30 + 12];
            Assert.Greater(feathered, 0);
            Assert.Less(feathered, 255);

            // StampCircleMask lights unobstructed zones (even behind walls) with feathering and monotonic max-merge.
            nav.StampCircleMask(nav.CellCenter(17, 4) + new Vector2(16f, 0f), radius: 192f, mask, featherUnits: 64f);
            Assert.AreEqual(255, mask[4 * 30 + 17], "StampCircleMask reveals center behind wall");
            Assert.Greater(mask[4 * 30 + 20], 0, "StampCircleMask feathers outer rim");
            Assert.Less(mask[4 * 30 + 20], 255);
            Assert.AreEqual(255, mask[4 * 30 + 15], "StampCircleMask preserves existing brighter mask values");
        }

        [Test]
        public void SmartTrainingDummy_BlocksParriesPiercesAutoHealsTracksCombosAndSnapshots()
        {
            var (ikki, ilya) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel, speed: 2500f);
            var (dummy, _) = SpawnPair(1, new Vector2(240f, 0f), Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);

            sim.Dummy.Enabled = true;
            sim.Dummy.ControlledUnitId = ikki.Id;
            sim.Dummy.DefenseLevel = 2;
            sim.Dummy.DefenseAngle = 180f;

            // AutoFace turns the dummy (spawned facing +X) around to face Ikki (-X).
            Run(0.3);
            Assert.Less(dummy.Facing.X, -0.99f, "Dummy auto-faces controlled player hero");

            // 1. Block mode (LVL 2) blocks LVL 1 IkkiW dash.
            sim.Dummy.DefenseMode = DummyDefenseMode.Block;
            sim.Step();
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, dummy.Position))); // IkkiW (LVL 1)
            Run(0.6);
            Assert.AreEqual(DashEnd.Blocked, ikki.LastDashEnd);
            Assert.AreEqual(dummy.MaxHealth, dummy.Health, 0.01f);

            // 2. Parry mode (LVL 2) parries/reflects LVL 1 IkkiW dash.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(Vector2.Zero)));
            Run(0.25);
            Simulation.Face(ikki, dummy.Position - ikki.Position, instant: true);
            sim.Wtf = true;
            sim.Wtf = false;
            sim.Dummy.DefenseMode = DummyDefenseMode.Parry;
            Run(0.2);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, dummy.Position)));
            Run(0.55);
            Assert.GreaterOrEqual(ikki.LastParriedTick, 0);
            Assert.IsTrue(sim.Events.Any(e => e.Kind == SimEventKind.DefenseParried && e.UnitId == dummy.Id));
            Assert.AreEqual(dummy.MaxHealth, dummy.Health, 0.01f);
            Run(0.45);

            // 3. Higher-LVL attack (Combat Boost +1 + Ilyasviel Blessing +1 => LVL 3) pierces LVL 2 dummy defense.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(Vector2.Zero)));
            Run(0.45);
            Simulation.Face(ikki, dummy.Position - ikki.Position, instant: true);
            sim.Wtf = true;
            sim.Wtf = false;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); // Combat Boost F (+1 LVL)
            Run(1.6);
            sim.ApplyModifier<IlyasvielBlessingModifier>(ikki, ilya, 15f); // +1 LVL => LVL 3
            Simulation.Face(ikki, dummy.Position - ikki.Position, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, dummy.Position))); // LVL 3 IkkiW
            Run(0.6);
            Assert.Less(dummy.Health, dummy.MaxHealth, "LVL 3 attack pierces LVL 2 dummy guard");
            Assert.IsTrue(sim.Events.Any(e => e.Kind == SimEventKind.DefensePierced && e.UnitId == dummy.Id));

            // Wait out stun + AutoHealDelay (2.0s) -> dummy heals to full and combo resets.
            sim.Dummy.DefenseMode = DummyDefenseMode.None;
            Run(3.5);
            Assert.AreEqual(dummy.MaxHealth, dummy.Health, 0.01f);
            Assert.AreEqual(0, sim.Dummy.ComboHits);

            // 4. Combo counter (hits, damage, DPS) + snapshot round-trip + AutoHeal after 2.0s.
            sim.Dispel(ikki, strong: true, buffs: true, debuffs: true);
            sim.ApplyDamage(ikki, dummy, 150f);
            sim.ApplyModifier<StunModifier>(dummy, ikki, 0.8f);
            Run(0.5);
            sim.ApplyDamage(ikki, dummy, 250f);

            Assert.AreEqual(2, sim.Dummy.ComboHits);
            Assert.AreEqual(400f, sim.Dummy.ComboDamage, 0.01f);
            Assert.AreEqual(250f, sim.Dummy.LastHitDamage, 0.01f);
            Assert.AreEqual(0.5f, sim.Dummy.ComboDuration, 0.04f);
            Assert.AreEqual(400f / sim.Dummy.ComboDuration, sim.Dummy.ComboDps, 0.5f);

            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(mirror.Dummy.Enabled);
            Assert.AreEqual(2, mirror.Dummy.ComboHits);
            Assert.AreEqual(400f, mirror.Dummy.ComboDamage, 0.01f);
            Assert.AreEqual(250f, mirror.Dummy.LastHitDamage, 0.01f);
            Assert.AreEqual(sim.Dummy.ComboDps, mirror.Dummy.ComboDps, 1e-3f);

            // 1.3s after 2nd hit (< 2.0s AutoHealDelay): not healed yet, combo still active.
            Run(1.3);
            Assert.Less(dummy.Health, dummy.MaxHealth);
            Assert.AreEqual(2, sim.Dummy.ComboHits);

            // Past 2.0s unstunned idle -> AutoHeal restores full HP and combo resets to 0.
            Run(1.2);
            Assert.AreEqual(dummy.MaxHealth, dummy.Health, 0.01f);
            Assert.AreEqual(0, sim.Dummy.ComboHits);
            Assert.AreEqual(0f, sim.Dummy.ComboDamage, 0.001f);
            Assert.AreEqual(0f, sim.Dummy.ComboDuration, 0.001f);
        }

        [Test]
        public void InfiniteHpTrainingDummy_SurvivesLethalDamageTracksFullDamageYieldsAutoFaceToMoveAndSnapshots()
        {
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 2000f);
            var (dummy, _) = SpawnPair(1, s0 + new Vector2(400f, 0f), Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);

            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);
            sim.Rounds.NoTimeLimit = true;
            sim.Dummy.Enabled = true;
            sim.Dummy.ControlledUnitId = ikki.Id;

            Assert.IsTrue(sim.Dummy.InfiniteHp, "TrainingDummyState.InfiniteHp must default to true");
            Assert.IsTrue(sim.Dummy.IsInfiniteHpTarget(sim, dummy));
            Assert.IsFalse(sim.Dummy.IsInfiniteHpTarget(sim, ikki), "Player's own hero must never receive dummy infinite HP");

            // Lethal overkill clamps HP to 1 without killing or starting round defeat countdown, while recording full damage.
            float dealt1 = sim.ApplyDamage(ikki, dummy, 5000f);
            Assert.AreEqual(5000f, dealt1, 0.01f);
            Assert.IsTrue(dummy.IsAlive);
            Assert.AreEqual(1f, dummy.Health, 0.01f);
            Assert.Less(sim.Rounds.DefeatRemaining1, 0f, "Infinite-HP dummy must not trigger round defeat countdown");
            Assert.AreEqual(1, sim.Dummy.ComboHits);
            Assert.AreEqual(5000f, sim.Dummy.ComboDamage, 0.01f);
            Assert.AreEqual(5000f, sim.Dummy.LastHitDamage, 0.01f);

            // Second hit while clamped at 1 HP still records full damage.
            float dealt2 = sim.ApplyDamage(ikki, dummy, 750f);
            Assert.AreEqual(750f, dealt2, 0.01f);
            Assert.AreEqual(1f, dummy.Health, 0.01f);
            Assert.AreEqual(2, sim.Dummy.ComboHits);
            Assert.AreEqual(5750f, sim.Dummy.ComboDamage, 0.01f);
            Assert.AreEqual(750f, sim.Dummy.LastHitDamage, 0.01f);

            // While moving via direct order, AutoFace must not fight the dummy's travel facing; once stopped, AutoFace resumes.
            Assert.IsTrue(sim.Apply(dummy, Order.Move(dummy.Position + new Vector2(800f, 0f))));
            Run(0.35);
            Assert.Greater(dummy.Facing.X, 0.9f, "AutoFace must yield while dummy has an active MoveTarget");
            Assert.IsTrue(sim.Apply(dummy, Order.Stop()));
            Run(0.4);
            Assert.Less(dummy.Facing.X, -0.9f, "AutoFace must resume facing player once dummy stops moving");

            // Round-trip InfiniteHp=true and InfiniteHp=false in snapshots.
            var snapTrue = Snapshot(sim);
            var mirrorTrue = new Simulation(isAuthority: false);
            Restore(mirrorTrue, snapTrue);
            CollectionAssert.AreEqual(snapTrue, Snapshot(mirrorTrue));
            Assert.IsTrue(mirrorTrue.Dummy.InfiniteHp);

            sim.Dummy.InfiniteHp = false;
            var snapFalse = Snapshot(sim);
            var mirrorFalse = new Simulation(isAuthority: false);
            Restore(mirrorFalse, snapFalse);
            CollectionAssert.AreEqual(snapFalse, Snapshot(mirrorFalse));
            Assert.IsFalse(mirrorFalse.Dummy.InfiniteHp);

            // Disabling InfiniteHp restores normal lethal kills.
            sim.ApplyDamage(ikki, dummy, 5000f);
            Assert.IsFalse(dummy.IsAlive);
        }

        [Test]
        public void TrainingDummy_EnemyCombatLevel_OverridesAndBoostsAttacksDefensesAndSnapshots()
        {
            var (player, _) = SpawnPair(0, Vector2.Zero, Loadouts.Zenitsu, Loadouts.Ilyasviel, maxHp: 2000f);
            var (enemy, _) = SpawnPair(1, new Vector2(260f, 0f), Loadouts.Ikki, Loadouts.Rin, maxHp: 2000f);
            Simulation.Face(enemy, player.Position - enemy.Position, instant: true);

            sim.Dummy.Enabled = true;
            sim.Dummy.ControlledUnitId = player.Id;
            sim.Dummy.EnemyCombatLevel = TrainingLevelMode.Fixed4;
            sim.Dummy.SyncEnemyCombatLevels(sim);

            Assert.AreEqual(TrainingLevelMode.Auto, player.TrainingLevelMode);
            Assert.AreEqual(TrainingLevelMode.Fixed4, enemy.TrainingLevelMode);
            Assert.AreEqual(3, player.Abilities[0].EffectiveCombatLevel(player), "Player hero LVL stays untouched");
            Assert.AreEqual(4, enemy.Abilities[1].EffectiveCombatLevel(enemy), "Enemy W LVL overridden to 4");
            Assert.AreEqual(0, Simulation.BoostCombatLevel(enemy, 0), "LVL 0 non-clash abilities stay LVL 0");
            Assert.AreEqual(6, Simulation.BoostCombatLevel(enemy, 6), "LVL 6 Origin Bullet stays LVL 6");

            // Enemy W cast defense & dash execute at overridden LVL 4, piercing a LVL 3 player block.
            sim.ApplyDefense(player, player, level: 3, duration: 2f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, player.Position)));
            var enemyDef = enemy.FindModifier<DefenseModifier>();
            Assert.IsNotNull(enemyDef);
            Assert.AreEqual(4, enemyDef.Level, "Enemy active skill defense uses overridden LVL 4");
            Run(0.6);
            Assert.Less(player.Health, player.MaxHealth, "Overridden LVL 4 enemy W pierces LVL 3 defense");
            Assert.IsTrue(sim.Events.Any(e => e.Kind == SimEventKind.DefensePierced && e.UnitId == player.Id));

            // Bonus mode (+2) raises base LVL 1 to LVL 3 and clamps at LVL 5.
            sim.Dummy.EnemyCombatLevel = TrainingLevelMode.Bonus2;
            sim.Dummy.SyncEnemyCombatLevels(sim);
            Assert.AreEqual(3, enemy.Abilities[1].EffectiveCombatLevel(enemy));
            Assert.AreEqual(5, Simulation.BoostCombatLevel(enemy, 4));
            Assert.AreEqual(5, Simulation.BoostDefenseLevel(enemy, 4));

            // Snapshot round-trips EnemyCombatLevel both with Dummy.Enabled=true and Dummy.Enabled=false.
            var snapEnabled = Snapshot(sim);
            var mirrorEnabled = new Simulation(isAuthority: false);
            Restore(mirrorEnabled, snapEnabled);
            CollectionAssert.AreEqual(snapEnabled, Snapshot(mirrorEnabled));
            Assert.AreEqual(TrainingLevelMode.Bonus2, mirrorEnabled.Dummy.EnemyCombatLevel);
            Assert.AreEqual(TrainingLevelMode.Bonus2, mirrorEnabled.GetUnit(enemy.Id).TrainingLevelMode);

            sim.Dummy.Enabled = false;
            sim.Dummy.EnemyCombatLevel = TrainingLevelMode.Fixed5;
            sim.Step();
            Assert.AreEqual(TrainingLevelMode.Fixed5, enemy.TrainingLevelMode, "EnemyCombatLevel stays synced even when Dummy.Enabled is false");

            var snapDisabled = Snapshot(sim);
            var mirrorDisabled = new Simulation(isAuthority: false);
            Restore(mirrorDisabled, snapDisabled);
            CollectionAssert.AreEqual(snapDisabled, Snapshot(mirrorDisabled));
            Assert.IsFalse(mirrorDisabled.Dummy.Enabled);
            Assert.AreEqual(TrainingLevelMode.Fixed5, mirrorDisabled.Dummy.EnemyCombatLevel);
            Assert.AreEqual(TrainingLevelMode.Fixed5, mirrorDisabled.GetUnit(enemy.Id).TrainingLevelMode);
        }
    }
}
