using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class ContractAndDustTests
    {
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

        (Unit hero, Unit master) SpawnPair(int team, Vector2 pos, string heroLoadout, string masterLoadout, float maxHp = 2000f)
        {
            var hero = sim.Spawn(team, pos, maxHp, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        static MapNavGrid BuildWalledGrid(int w, int h, int wallCol, float cell = 64f)
        {
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    int idx = r * w + c;
                    if (c == wallCol && r > 0 && r < h - 1)
                    {
                        flags[idx] = MapNavGrid.NavSightBlocked;
                        zones[idx] = MapNavGrid.ZoneOutside;
                    }
                    else
                    {
                        flags[idx] = MapNavGrid.NavWalkable;
                        zones[idx] = MapNavGrid.ZoneArena;
                    }
                }
            }
            return MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);
        }

        [Test]
        public void Contract_BuyPhaseQueue_NextRoundActivation_FogVision_Ally2x_LethalMirror_AndSnapshot()
        {
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.Contract));
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.Contract));
            Assert.IsTrue(ItemCatalog.UsableInBuyPhase(ItemId.Contract));
            Assert.AreEqual(ItemTargetKind.EnemyHeroPicker, ItemCatalog.TargetKindOf(ItemId.Contract));

            var nav = BuildWalledGrid(40, 12, wallCol: 20);
            sim = new Simulation(isAuthority: true, nav: nav);
            var s0 = nav.CellCenter(4, 6);
            var s1 = nav.CellCenter(35, 6);

            var (a0, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 2000f);
            var (ally0, _) = SpawnPair(0, nav.CellCenter(6, 6), Loadouts.Vespa, Loadouts.Rin, maxHp: 2000f);
            var (b1, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);
            var (ally1, _) = SpawnPair(1, nav.CellCenter(33, 6), Loadouts.LiShuwen, Loadouts.Kiritsugu, maxHp: 2000f);

            sim.StartMatch(s0, s1, nav.CellCenter(19, 6), startRoundImmediately: true, buyTime: RoundState.DefaultBuyTime);
            Assert.IsTrue(sim.Rounds.InBuyPhase);

            // Give Contract to a0; reject self/ally targets, accept enemy hero during Buy Phase.
            Assert.IsTrue(sim.GiveBlackMarketLot(a0, ItemId.Contract));
            int slot = a0.FindItemSlot(ItemId.Contract);
            Assert.GreaterOrEqual(slot, 0);
            Assert.IsFalse(sim.Apply(a0, Order.UseItem(slot, default, a0.Id)), "Cannot contract self");
            Assert.IsFalse(sim.Apply(a0, Order.UseItem(slot, default, ally0.Id)), "Cannot contract ally");
            Assert.IsTrue(sim.Apply(a0, Order.UseItem(slot, default, b1.Id)), "Contract is usable in Buy Phase");
            Assert.IsTrue(a0.Inventory[slot].IsEmpty, "Single-charge Contract disappears after use");
            Assert.AreEqual(1, sim.Rounds.PendingContracts.Count);
            Assert.AreEqual(a0.Id, sim.Rounds.PendingContracts[0].CasterUnitId);
            Assert.AreEqual(b1.Id, sim.Rounds.PendingContracts[0].TargetUnitId);

            // Re-acquiring Contract inherits persistent 180s cooldown; duplicate contract on same pair is rejected even off CD.
            Assert.IsTrue(sim.GiveBlackMarketLot(a0, ItemId.Contract));
            int dupSlot = a0.FindItemSlot(ItemId.Contract);
            Assert.AreEqual(ItemCatalog.ContractCooldown, a0.Inventory[dupSlot].CooldownRemaining, 0.01f, "New Contract must inherit persistent 180s cooldown");
            Assert.IsFalse(sim.Apply(a0, Order.UseItem(dupSlot, default, ally1.Id)), "Contract on cooldown rejected");
            a0.inventory[dupSlot].CooldownRemaining = 0f;
            Assert.IsFalse(sim.Apply(a0, Order.UseItem(dupSlot, default, b1.Id)), "Duplicate pending contract rejected");
            a0.inventory[dupSlot].Clear();

            // Snapshot round-trips pending contracts cleanly.
            var pendingSnap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            Restore(mirror, pendingSnap);
            CollectionAssert.AreEqual(pendingSnap, Snapshot(mirror));
            Assert.AreEqual(1, mirror.Rounds.PendingContracts.Count);
            Assert.AreEqual(b1.Id, mirror.Rounds.PendingContracts[0].TargetUnitId);

            // Not active in Round 1 yet.
            Assert.IsNull(ContractModifier.Of(a0));
            Assert.IsNull(ContractModifier.Of(b1));

            // Advance to Round 2 -> Contract activates on both a0 and b1.
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(0, sim.Rounds.PendingContracts.Count);
            var cA = ContractModifier.FindPartnerLink(a0, b1.Id);
            var cB = ContractModifier.FindPartnerLink(b1, a0.Id);
            Assert.IsNotNull(cA);
            Assert.IsNotNull(cB);
            Assert.IsTrue(cA.IsInitiator);
            Assert.IsFalse(cB.IsInitiator);

            // Mutual FoW reveal across sight-blocking wall; non-contracted allies stay fogged.
            Assert.IsTrue(sim.IsVisibleToTeam(b1, 0), "Contract reveals partner through Fog of War");
            Assert.IsTrue(sim.IsVisibleToTeam(a0, 1), "Contract reveals initiator through Fog of War");
            Assert.IsFalse(sim.IsVisibleToTeam(ally1, 0), "Non-contracted enemy stays hidden in fog");
            Assert.IsFalse(sim.IsVisibleToTeam(ally0, 1), "Non-contracted ally stays hidden in fog");

            // Contract grants FoW vision, NOT True Sight against invisible partner.
            sim.ApplyModifier<InvisibleModifier>(b1, b1, 5f);
            Assert.IsFalse(sim.IsVisibleToTeam(b1, 0), "Contract does not grant True Sight against invisibility");
            b1.modifiers.RemoveAll(m => m is InvisibleModifier);

            // Snapshot round-trips active ContractModifiers bit-identically.
            var activeSnap = Snapshot(sim);
            Restore(mirror, activeSnap);
            CollectionAssert.AreEqual(activeSnap, Snapshot(mirror));
            Assert.IsNotNull(ContractModifier.FindPartnerLink(mirror.GetUnit(a0.Id), b1.Id));
            Assert.IsNotNull(ContractModifier.FindPartnerLink(mirror.GetUnit(b1.Id), a0.Id));

            // 2x incoming damage from partner's allies (not from partner himself).
            float hpA0 = a0.Health;
            float allyDealt = sim.ApplyDamage(ally1, a0, 100f);
            Assert.AreEqual(200f, allyDealt, 0.01f, "Partner's ally deals 2x damage to contracted hero");
            Assert.AreEqual(hpA0 - 200f, a0.Health, 0.01f);

            float hpB1 = b1.Health;
            float ally0Dealt = sim.ApplyDamage(ally0, b1, 100f);
            Assert.AreEqual(200f, ally0Dealt, 0.01f, "Initiator's ally deals 2x damage to contracted target");
            Assert.AreEqual(hpB1 - 200f, b1.Health, 0.01f);

            // 150% mirror damage between contracted pair without recursion, and lethal mirror kills attacker!
            float hpA0Before = a0.Health;
            float hpB1Before = b1.Health;
            float directDealt = sim.ApplyDamage(a0, b1, 300f);
            Assert.AreEqual(300f, directDealt, 0.01f);
            Assert.AreEqual(hpB1Before - 300f, b1.Health, 0.01f);
            Assert.AreEqual(hpA0Before - 450f, a0.Health, 0.01f, "Attacker receives 150% mirror damage without infinite recursion");

            // Lethal mirror damage kills attacker (200 * 1.5 = 300 > 250 HP).
            a0.Health = 250f;
            sim.ApplyDamage(a0, b1, 200f);
            Assert.IsFalse(a0.IsAlive, "Contract 150% mirror damage must be lethal");

            // Next round strips ContractModifier cleanly.
            sim.EndRound(1);
            sim.Step();
            Assert.AreEqual(3, sim.Rounds.RoundNumber);
            Assert.IsNull(ContractModifier.Of(a0));
            Assert.IsNull(ContractModifier.Of(b1));
        }

        [Test]
        public void DustOfAppearance_BuyableAnywhere_RevealsInvisible10s_15sCd_AndHalvedOnUpgradedLen()
        {
            Assert.AreEqual(500, ItemCatalog.Cost(ItemId.DustOfAppearance));
            Assert.IsTrue(ItemCatalog.IsBuyableAnywhere(ItemId.DustOfAppearance));
            Assert.AreEqual(15f, ItemCatalog.DustCooldown, 0.01f);
            Assert.AreEqual(10f, ItemCatalog.DustDuration, 0.01f);
            Assert.AreEqual(1050f, ItemCatalog.DustRadius, 0.01f);

            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (caster, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (normalEnemy, _) = SpawnPair(1, new Vector2(500f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            var (lenEnemy, lenMaster) = SpawnPair(1, new Vector2(600f, 0f), Loadouts.LiShuwen, Loadouts.Len);
            var (farEnemy, _) = SpawnPair(1, new Vector2(1500f, 0f), Loadouts.Vespa, Loadouts.Rin);
            lenMaster.MasterUpgraded = true;

            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);
            caster.Position = Vector2.Zero;
            normalEnemy.Position = new Vector2(500f, 0f);
            lenEnemy.Position = new Vector2(600f, 0f);
            farEnemy.Position = new Vector2(1500f, 0f);
            Assert.IsFalse(sim.IsInBaseShop(caster));

            // Buy 2 Dust outside base -> costs 1.5x (750 each) and stacks into 1 main inventory slot.
            caster.Gold = 5000;
            Assert.AreEqual(750, sim.GetBaseShopItemCost(caster, ItemId.DustOfAppearance));
            Assert.IsTrue(sim.BuyShopItem(caster, ItemId.DustOfAppearance));
            Assert.IsTrue(sim.BuyShopItem(caster, ItemId.DustOfAppearance));
            int dustSlot = caster.FindItemSlot(ItemId.DustOfAppearance);
            Assert.AreEqual(2, caster.Inventory[dustSlot].Charges);
            Assert.AreEqual(3500, caster.Gold);

            // Make everyone invisible, then cast Dust: caster stays invisible, nearby enemies get True Sight (10s normal, 5s upgraded Len).
            sim.ApplyModifier<InvisibleModifier>(caster, caster, 10f);
            sim.ApplyModifier<InvisibleModifier>(normalEnemy, normalEnemy, 15f);
            sim.ApplyModifier<InvisibleModifier>(lenEnemy, lenEnemy, 15f);
            sim.ApplyModifier<InvisibleModifier>(farEnemy, farEnemy, 15f);
            Assert.IsFalse(sim.IsVisibleToTeam(normalEnemy, 0));
            Assert.IsFalse(sim.IsVisibleToTeam(lenEnemy, 0));

            Assert.IsTrue(sim.Apply(caster, Order.UseItem(dustSlot)));
            Assert.IsTrue(caster.IsInvisible, "Dust does not break caster's invisibility");
            Assert.AreEqual(1, caster.Inventory[dustSlot].Charges);
            Assert.AreEqual(15f, caster.Inventory[dustSlot].CooldownRemaining, 0.05f);

            var normalDust = DustRevealModifier.Of(normalEnemy);
            var lenDust = DustRevealModifier.Of(lenEnemy);
            Assert.IsNotNull(normalDust);
            Assert.IsNotNull(lenDust);
            Assert.IsNull(DustRevealModifier.Of(farEnemy), "Enemy beyond 1050u is not dusted");
            Assert.AreEqual(10f, normalDust.Remaining, 0.05f);
            Assert.AreEqual(5f, lenDust.Remaining, 0.05f, "Upgraded Len halves Dust duration to 5s");
            Assert.IsTrue(sim.HasTrueSight(normalEnemy, 0));
            Assert.IsTrue(sim.IsVisibleToTeam(normalEnemy, 0));
            Assert.IsTrue(sim.IsVisibleToTeam(lenEnemy, 0));
            Assert.IsFalse(sim.IsVisibleToTeam(farEnemy, 0));

            // Snapshot round-trips DustRevealModifier.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsNotNull(DustRevealModifier.Of(mirror.GetUnit(normalEnemy.Id)));
            Assert.IsNotNull(DustRevealModifier.Of(mirror.GetUnit(lenEnemy.Id)));

            // After 5.2s: upgraded Len's Dust expires while normal enemy remains revealed until 10s.
            Run(5.2);
            Assert.IsNull(DustRevealModifier.Of(lenEnemy));
            Assert.IsFalse(sim.IsVisibleToTeam(lenEnemy, 0));
            Assert.IsNotNull(DustRevealModifier.Of(normalEnemy));
            Assert.IsTrue(sim.IsVisibleToTeam(normalEnemy, 0));

            Run(5.0);
            Assert.IsNull(DustRevealModifier.Of(normalEnemy));
            Assert.IsFalse(sim.IsVisibleToTeam(normalEnemy, 0));
        }

        [Test]
        public void WardShopStock_EnforcesTeamLimits_RestocksEvery60s_RestoresOnGraceSell_PersistsAcrossRounds_AndSnapshots()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (h0, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (h1, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);

            // Non-round sandbox snapshot also round-trips modified ward stock cleanly.
            h0.Gold = 50000;
            Assert.IsTrue(sim.BuyShopItem(h0, ItemId.WardObserver));
            Assert.AreEqual(4, sim.GetShopItemStock(0, ItemId.WardObserver, out int obsMax, out float obsRestock));
            Assert.AreEqual(5, obsMax);
            Assert.AreEqual(60f, obsRestock, 0.05f);
            var sandboxSnap = Snapshot(sim);
            var sandboxMirror = new Simulation(isAuthority: false);
            Restore(sandboxMirror, sandboxSnap);
            CollectionAssert.AreEqual(sandboxSnap, Snapshot(sandboxMirror));
            Assert.AreEqual(4, sandboxMirror.GetShopItemStock(0, ItemId.WardObserver, out _, out _));

            // Fresh match resets stock to 5 Observer / 10 Sentry per team.
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);
            Assert.AreEqual(5, sim.GetShopItemStock(0, ItemId.WardObserver, out obsMax, out obsRestock));
            Assert.AreEqual(0f, obsRestock, 1e-4f);
            Assert.AreEqual(10, sim.GetShopItemStock(0, ItemId.WardSentry, out int senMax, out float senRestock));
            Assert.AreEqual(10, senMax);
            Assert.AreEqual(0f, senRestock, 1e-4f);

            // Team 0 buys all 5 Observer Wards -> 6th blocked, Team 1 still has 5.
            h0.Gold = 50000;
            h1.Gold = 50000;
            for (int i = 0; i < 5; i++) Assert.IsTrue(sim.BuyShopItem(h0, ItemId.WardObserver));
            Assert.AreEqual(0, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out obsRestock));
            Assert.AreEqual(60f, obsRestock, 0.05f);
            Assert.IsFalse(sim.BuyShopItem(h0, ItemId.WardObserver), "Cannot buy Observer Ward when team stock is 0");
            Assert.AreEqual(5, sim.GetShopItemStock(1, ItemId.WardObserver, out _, out _), "Enemy team stock is independent");

            // Selling 1 ward during grace window restores +1 stock; selling after grace does not.
            int obsSlot = h0.FindItemSlot(ItemId.WardObserver);
            Assert.IsTrue(sim.SellItem(h0, obsSlot, wholeStack: false));
            Assert.AreEqual(1, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out _), "Grace-period sell restores stock");

            Run(RoundState.SellGraceDuration + 0.5);
            Assert.IsTrue(sim.SellItem(h0, obsSlot, wholeStack: false));
            Assert.AreEqual(1, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out _), "Post-grace sell does not restore stock");

            // Stock persists across rounds and restocks +1 after 60s total.
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.AreEqual(1, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out float remAfterRound));
            Assert.Less(remAfterRound, 50f);

            // Snapshot round-trips match ward stock and timer.
            var matchSnap = Snapshot(sim);
            var matchMirror = new Simulation(isAuthority: false);
            Restore(matchMirror, matchSnap);
            CollectionAssert.AreEqual(matchSnap, Snapshot(matchMirror));
            Assert.AreEqual(1, matchMirror.GetShopItemStock(0, ItemId.WardObserver, out _, out float mirrorRem));
            Assert.AreEqual(remAfterRound, mirrorRem, 1e-4f);

            // Finish remaining ~49.5s -> restocks +1 (to 2/5) and resets timer to 60s.
            Run(remAfterRound + 0.2);
            Assert.AreEqual(2, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out float remAfterRestock));
            Assert.Greater(remAfterRestock, 59f);

            // Buy all 10 Sentry Wards -> 11th blocked; Sentry restocks in 30 s (2x faster than Observer's 60 s).
            for (int i = 0; i < 10; i++) Assert.IsTrue(sim.BuyShopItem(h0, ItemId.WardSentry));
            Assert.AreEqual(0, sim.GetShopItemStock(0, ItemId.WardSentry, out _, out senRestock));
            Assert.AreEqual(ItemCatalog.SentryWardRestockInterval, senRestock, 0.05f);
            Assert.IsFalse(sim.BuyShopItem(h0, ItemId.WardSentry));

            Run(ItemCatalog.SentryWardRestockInterval + 0.2);
            Assert.AreEqual(1, sim.GetShopItemStock(0, ItemId.WardSentry, out _, out float senAfterRestock));
            Assert.Greater(senAfterRestock, ItemCatalog.SentryWardRestockInterval - 1f);

            // Rematch resets ward stocks back to full 5 / 10.
            sim.Rematch();
            Assert.AreEqual(5, sim.GetShopItemStock(0, ItemId.WardObserver, out _, out obsRestock));
            Assert.AreEqual(0f, obsRestock, 1e-4f);
            Assert.AreEqual(10, sim.GetShopItemStock(0, ItemId.WardSentry, out _, out senRestock));
            Assert.AreEqual(0f, senRestock, 1e-4f);
        }

        [Test]
        public void UpgradedLen_HiddenFromObserverWardAndCaptureZone_VisibleToEnemyHero_HalfSentryTrueSight_And750Cap()
        {
            var nav = BuildWalledGrid(40, 12, wallCol: 15);
            sim = new Simulation(isAuthority: true, nav: nav);

            var s0 = nav.CellCenter(2, 6);
            var s1 = nav.CellCenter(36, 6);
            var zoneCenter = nav.CellCenter(26, 6);

            var (watcher, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (lenHero, lenMaster) = SpawnPair(1, zoneCenter, Loadouts.Zenitsu, Loadouts.Len);
            var (normalEnemy, _) = SpawnPair(1, zoneCenter + new Vector2(80f, 0f), Loadouts.Vespa, Loadouts.Rin);

            sim.StartMatch(s0, s1, captureZoneCenter: zoneCenter, startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 0f);
            lenHero.Position = zoneCenter;
            normalEnemy.Position = zoneCenter + new Vector2(80f, 0f);
            watcher.Position = nav.CellCenter(5, 6);

            // Place enemy (team 0) Observer Ward right next to zoneCenter.
            var obsWard = sim.Spawn(0, zoneCenter + new Vector2(-100f, 0f), 3f, 0f, Loadouts.WardObserver);
            obsWard.Kind = UnitKind.Ward;
            obsWard.modifiers.Add(new WardModifier { Parent = obsWard, Caster = watcher, Remaining = 300f, TotalDuration = 300f });

            // Base Len: visible to Observer Ward and active Capture Zone.
            Assert.IsFalse(sim.HasUpgradedLenStealth(lenHero));
            Assert.IsTrue(sim.IsVisibleToTeam(lenHero, 0));
            Assert.IsTrue(sim.IsVisibleToTeam(normalEnemy, 0));

            // Upgrade Master Len: hidden from BOTH enemy Observer Ward AND active Capture Zone!
            lenMaster.MasterUpgraded = true;
            LenPassive.Sync(sim, lenMaster);
            Assert.IsTrue(sim.HasUpgradedLenStealth(lenHero));
            Assert.IsFalse(sim.IsVisibleToTeam(lenHero, 0), "Upgraded Len hero must be hidden from enemy Observer Ward and Capture Zone");
            Assert.IsTrue(sim.IsVisibleToTeam(normalEnemy, 0), "Normal enemy hero is still revealed by Observer Ward and Capture Zone");

            // Enemy Hero with direct LoS STILL sees upgraded Len hero.
            watcher.Position = zoneCenter + new Vector2(-300f, 0f);
            Assert.IsTrue(sim.IsVisibleToTeam(lenHero, 0), "Enemy Hero direct vision still sees upgraded Len hero");

            // Sentry True Sight radius halved (1050 -> 525) against upgraded Len hero.
            sim.ApplyModifier<InvisibleModifier>(lenHero, lenHero, 20f);
            sim.ApplyModifier<InvisibleModifier>(normalEnemy, normalEnemy, 20f);
            var senWard = sim.Spawn(0, lenHero.Position + new Vector2(-700f, 0f), 2f, 0f, Loadouts.WardSentry);
            senWard.Kind = UnitKind.Ward;
            senWard.modifiers.Add(new WardModifier
            {
                Parent = senWard,
                Caster = watcher,
                Remaining = 300f,
                TotalDuration = 300f,
                TrueSightRadius = ItemCatalog.WardSentryTrueSightRange,
            });
            Assert.IsTrue(sim.HasTrueSight(normalEnemy, 0), "Normal enemy at ~780u is inside 1050u Sentry True Sight");
            Assert.IsFalse(sim.HasTrueSight(lenHero, 0), "Upgraded Len at 700u is outside halved 525u Sentry True Sight");
            Assert.IsFalse(sim.IsVisibleToTeam(lenHero, 0));

            senWard.Position = lenHero.Position + new Vector2(-500f, 0f);
            Assert.IsTrue(sim.HasTrueSight(lenHero, 0), "Upgraded Len at 500u is inside halved 525u Sentry True Sight");
            Assert.IsTrue(sim.IsVisibleToTeam(lenHero, 0));

            // MS cap is 750 (after round-start haste expires).
            lenHero.modifiers.RemoveAll(m => m is RoundStartHasteModifier);
            lenHero.MoveSpeed = 700f;
            Assert.AreEqual(750f, lenHero.CurrentMoveSpeed, 0.01f);
        }

        [Test]
        public void BlackMarketGuard_UpgradesTohsakaKawarimiBat_AndForbidsProjection()
        {
            Assert.IsTrue(ItemCatalog.IsProjectionForbidden(ItemId.BlackMarketGuard));

            var nav = BuildWalledGrid(40, 12, wallCol: 20);
            sim = new Simulation(isAuthority: true, nav: nav);
            var pLeft = nav.CellCenter(10, 6);
            var pNear = nav.CellCenter(12, 6);
            var pBehindWall = nav.CellCenter(28, 6);

            var (hero, _) = SpawnPair(0, pLeft, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 2000f);
            var (enemy, _) = SpawnPair(1, pNear, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlackMarketGuard));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.TohsakaTokiomi)); // slot 0
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Kawarimi));       // slot 1
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Bat));            // slot 2

            // 1. Upgraded Tohsaka: +25% max HP heal (500 HP) + +15% MR for 10s.
            float baseMr = hero.MagicResistance;
            sim.ApplyDamage(enemy, hero, 800f); // 1200 HP
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0)));
            sim.ApplyDamage(enemy, hero, 100f); // 1100 HP -> triggers Tohsaka
            Run(0.06);
            Assert.AreEqual(1600f, hero.Health, 1f, "Upgraded Tohsaka heals 25% MaxHP (500)");
            Assert.IsNotNull(TohsakaGuardBuffModifier.Of(hero));
            Assert.AreEqual(baseMr + 0.15f, hero.MagicResistance, 0.001f);

            var snap1 = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            Restore(mirror, snap1);
            CollectionAssert.AreEqual(snap1, Snapshot(mirror));
            Assert.IsNotNull(TohsakaGuardBuffModifier.Of(mirror.GetUnit(hero.Id)));

            Run(10.1);
            Assert.IsNull(TohsakaGuardBuffModifier.Of(hero), "Tohsaka MR buff expires after 10s");
            Assert.AreEqual(baseMr, hero.MagicResistance, 0.001f);

            // 2. Upgraded Kawarimi: 3.5s uncancelable invisibility (survives skill cast) + 30% MS & vision.
            Run(11.0); // finish 20s shared charm CD
            float baseSpeed = hero.CurrentMoveSpeed;
            float baseVision = sim.GetUnitVision(hero).Radius;
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(1)));
            sim.ApplyDamage(enemy, hero, 100f);
            Run(0.06);
            var kawarimi = KawarimiStealthModifier.Of(hero);
            Assert.IsNotNull(kawarimi);
            Assert.IsTrue(hero.IsInvisible);
            Assert.AreEqual(baseSpeed * 1.3f, hero.CurrentMoveSpeed, 1f);
            Assert.AreEqual(baseVision * 1.3f, sim.GetUnitVision(hero).Radius, 1f);

            // Casting a skill does NOT cancel KawarimiStealthModifier!
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, enemy.Position)));
            Run(0.45);
            Assert.IsNotNull(KawarimiStealthModifier.Of(hero), "Kawarimi stealth survives skill casts");
            Assert.IsTrue(hero.IsInvisible);

            var snap2 = Snapshot(sim);
            Restore(mirror, snap2);
            CollectionAssert.AreEqual(snap2, Snapshot(mirror));
            Assert.IsNotNull(KawarimiStealthModifier.Of(mirror.GetUnit(hero.Id)));

            Run(3.2);
            Assert.IsNull(KawarimiStealthModifier.Of(hero));
            Assert.IsFalse(hero.IsInvisible);

            // 3. Upgraded Bat: 0.35s micro-stun, 5s fog vision, and recast after 1s lockout ignoring 20s CD.
            Run(17.0); // finish 20s shared charm CD
            hero.Position = pLeft;
            enemy.Position = pNear;
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(2)));
            sim.ApplyDamage(enemy, hero, 100f);
            Run(0.06);

            Assert.IsTrue(enemy.IsStunned, "Upgraded Bat micro-stuns attacker for 0.35s");
            Assert.IsNotNull(BatMarkModifier.Of(enemy));
            var recast = BatRecastModifier.Of(hero);
            Assert.IsNotNull(recast);
            Assert.IsFalse(recast.CanRecastNow, "1s lockout prevents immediate recast");
            Assert.Greater(hero.Inventory[2].CooldownRemaining, 19f);
            Assert.IsFalse(sim.Apply(hero, Order.UseItem(2)), "Recast blocked during 1s lockout");

            // Enemy escapes behind sight-blocking wall -> still visible via BatMarkModifier!
            Run(0.45);
            Assert.IsFalse(enemy.IsStunned, "0.35s micro-stun has ended");
            enemy.Position = pBehindWall;
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, 0), "BatMarkModifier grants 5s fog vision through walls");

            // Snapshot round-trips BatMarkModifier and BatRecastModifier.
            var snap3 = Snapshot(sim);
            Restore(mirror, snap3);
            CollectionAssert.AreEqual(snap3, Snapshot(mirror));
            Assert.IsNotNull(BatMarkModifier.Of(mirror.GetUnit(enemy.Id)));
            Assert.IsNotNull(BatRecastModifier.Of(mirror.GetUnit(hero.Id)));

            // After 1s lockout completes, Bat recast works even though Bat slot is still on ~18.8s cooldown!
            Run(0.65);
            Assert.IsTrue(recast.CanRecastNow);
            float cdBeforeRecast = hero.Inventory[2].CooldownRemaining;
            Assert.Greater(cdBeforeRecast, 18f);
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(2)), "Bat recast succeeds while on 20s cooldown");
            Assert.IsNull(BatRecastModifier.Of(hero), "Recast consumes BatRecastModifier");
            Assert.AreEqual(cdBeforeRecast, hero.Inventory[2].CooldownRemaining, 0.05f, "Bat recast does not reset 20s cooldown");
            Assert.Less(Vector2.Distance(hero.Position, enemy.Position + new Vector2(ItemCatalog.BatBehindDistance, 0f)), 5f,
                "Bat recast teleports hero 100u behind marked enemy");
        }
    }
}
