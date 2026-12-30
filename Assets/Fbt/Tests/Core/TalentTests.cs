using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class TalentTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        static byte[] Snapshot(Simulation sim)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        [Test]
        public void DefaultTree_HasExpectedTierCountsEdgesAndNormalizedLayout()
        {
            var tree = TalentCatalog.DefaultTree;
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Length);
            Assert.AreEqual(14, TalentCatalog.TotalCount);
            Assert.AreEqual((ushort)0x3FFF, TalentCatalog.ValidMask);
            Assert.AreSame(tree, TalentCatalog.TreeForHero(null));
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Proto));

            int white = 0, yellow = 0, red = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < tree.Length; i++)
            {
                var node = tree[i];
                Assert.AreEqual(i, node.Index);
                Assert.IsFalse(string.IsNullOrEmpty(node.Id));
                Assert.IsTrue(ids.Add(node.Id), $"Duplicate node id {node.Id}");
                Assert.AreEqual(1, node.Cost);
                Assert.AreEqual(0, node.Parents.Length, $"Node {i} should have no prerequisite parents.");
                Assert.Greater(node.LayoutX, 0f);
                Assert.Less(node.LayoutX, 1f);
                Assert.Greater(node.LayoutY, 0f);
                Assert.Less(node.LayoutY, 1f);
                Assert.IsTrue(TalentCatalog.TryGetNode(Loadouts.Proto, i, out var lookedUp));
                Assert.AreEqual(node.Id, lookedUp.Id);

                switch (node.Tier)
                {
                    case TalentTier.White:
                        white++;
                        Assert.AreEqual(TalentCatalog.NoExclusiveGroup, node.ExclusiveGroup);
                        break;
                    case TalentTier.Yellow:
                        yellow++;
                        Assert.AreEqual(i < 10 ? TalentCatalog.LeftYellowGroup : TalentCatalog.RightYellowGroup, node.ExclusiveGroup);
                        break;
                    case TalentTier.Red:
                        red++;
                        Assert.AreEqual(TalentCatalog.RedGroup, node.ExclusiveGroup);
                        break;
                }
            }

            Assert.AreEqual(TalentCatalog.WhiteCount, white);
            Assert.AreEqual(TalentCatalog.YellowCount, yellow);
            Assert.AreEqual(TalentCatalog.RedCount, red);
            Assert.IsFalse(TalentCatalog.TryGetNode(Loadouts.Proto, -1, out _));
            Assert.IsFalse(TalentCatalog.TryGetNode(Loadouts.Proto, TalentCatalog.TotalCount, out _));
            Assert.AreEqual(0, new TalentNodeDef(0, "test", TalentTier.White, 1, null, 0.5f, 0.5f).Parents.Length);
        }

        [Test]
        public void UnlockTalent_EnforcesTierCurrencyWithoutPrerequisites()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var master = sim.SpawnMaster(hero, Loadouts.Kiritsugu);

            Assert.AreEqual(0, hero.TalentMask);
            Assert.AreEqual(0, hero.TotalTalentCurrency);
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(hero));
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(master));
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(null));
            Assert.IsFalse(sim.AddTalentCurrency(master, TalentTier.White, 1));
            Assert.IsFalse(sim.AddTalentCurrency(hero, TalentTier.White, 0));
            Assert.IsFalse(sim.AddTalentCurrency(hero, TalentTier.White, -3));
            Assert.IsFalse(sim.AddTalentCurrency(hero, (TalentTier)9, 1));

            // Yellow/Red currency unlocks Yellow/Red directly without needing White prerequisites, but not White.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 2));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 0));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 8));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 12));
            Assert.IsTrue(TalentCatalog.HasAnyUnlockable(hero));
            Assert.IsFalse(sim.UnlockTalent(hero, 0));

            // Unlock Red 12 directly (with 0 Whites and 0 Yellows) -> succeeds and excludes Red 13.
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            Assert.IsTrue(hero.HasTalent(12));
            Assert.AreEqual(1, hero.RedTalentCurrency);
            Assert.IsFalse(sim.UnlockTalent(hero, 13));
            Assert.AreEqual(1, hero.RedTalentCurrency);

            // Unlock Yellow 8 directly -> succeeds and excludes Yellow 9.
            Assert.IsTrue(sim.UnlockTalent(hero, 8));
            Assert.IsTrue(hero.HasTalent(8));
            Assert.AreEqual(1, hero.YellowTalentCurrency);
            Assert.IsFalse(sim.UnlockTalent(hero, 9));
            Assert.AreEqual(1, hero.YellowTalentCurrency);

            // White currency unlocks White node 0; duplicate unlock fails without spending currency.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 2));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 0));
            Assert.IsTrue(sim.UnlockTalent(hero, 0));
            Assert.IsTrue(hero.HasTalent(0));
            Assert.IsFalse(hero.HasTalent(-1));
            Assert.IsFalse(hero.HasTalent(TalentCatalog.TotalCount));
            Assert.AreEqual(1, hero.WhiteTalentCurrency);
            Assert.IsFalse(sim.UnlockTalent(hero, 0));
            Assert.AreEqual(1, hero.WhiteTalentCurrency);

            Assert.AreEqual(1, TalentCatalog.CountUnlocked(hero.TalentMask, TalentTier.White));
            Assert.AreEqual(1, TalentCatalog.CountUnlocked(hero.TalentMask, TalentTier.Yellow));
            Assert.AreEqual(1, TalentCatalog.CountUnlocked(hero.TalentMask, TalentTier.Red));
            Assert.AreEqual(3, TalentCatalog.CountUnlockedTotal(hero.TalentMask));
            Assert.AreEqual(3, hero.TotalTalentCurrency);

            // Currency addition clamps to MaxCurrency without overflow and returns false once capped.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, int.MaxValue));
            Assert.AreEqual(TalentCatalog.MaxCurrency, hero.WhiteTalentCurrency);
            Assert.IsFalse(sim.AddTalentCurrency(hero, TalentTier.White, 1));

            // Non-authority mirror rejects all talent mutations.
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            var mHero = mirror.GetUnit(hero.Id);
            ushort maskBefore = mHero.TalentMask;
            int whiteBefore = mHero.WhiteTalentCurrency;
            Assert.IsFalse(mirror.AddTalentCurrency(mHero, TalentTier.Yellow, 5));
            Assert.IsFalse(mirror.UnlockTalent(mHero, 1));
            Assert.IsFalse(mirror.ResetTalents(mHero, refundCurrency: true));
            Assert.AreEqual(maskBefore, mHero.TalentMask);
            Assert.AreEqual(whiteBefore, mHero.WhiteTalentCurrency);
            Assert.AreEqual(1, mHero.YellowTalentCurrency);
        }

        [Test]
        public void ResetTalents_AndFreshMatchReset_ClearMaskAndHandleRefund()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var h0 = sim.Spawn(0, s0, 1000f, 300f, Loadouts.Proto);
            sim.Spawn(1, s1, 1000f, 300f, Loadouts.Proto);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.IsFalse(sim.ResetTalents(h0, refundCurrency: true));

            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.White, 2));
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(h0, 0));
            Assert.IsTrue(sim.UnlockTalent(h0, 2));
            Assert.IsTrue(sim.UnlockTalent(h0, 8));
            Assert.IsTrue(sim.UnlockTalent(h0, 12));
            Assert.AreEqual(0, h0.TotalTalentCurrency);

            // Refund reset returns exact spent currency per tier and clears mask.
            Assert.IsTrue(sim.ResetTalents(h0, refundCurrency: true));
            Assert.AreEqual(0, h0.TalentMask);
            Assert.AreEqual(2, h0.WhiteTalentCurrency);
            Assert.AreEqual(1, h0.YellowTalentCurrency);
            Assert.AreEqual(1, h0.RedTalentCurrency);
            Assert.IsFalse(sim.ResetTalents(h0, refundCurrency: true));

            // No-refund reset clears mask without restoring spent currency.
            Assert.IsTrue(sim.UnlockTalent(h0, 0));
            Assert.IsTrue(sim.UnlockTalent(h0, 8));
            Assert.IsTrue(sim.ResetTalents(h0, refundCurrency: false));
            Assert.AreEqual(0, h0.TalentMask);
            Assert.AreEqual(1, h0.WhiteTalentCurrency);
            Assert.AreEqual(0, h0.YellowTalentCurrency);
            Assert.AreEqual(1, h0.RedTalentCurrency);

            // ResetFirstRoundForMatchStart clears both unlocked talents and currencies.
            Assert.IsTrue(sim.UnlockTalent(h0, 0));
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.White, 3));
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.Yellow, 2));
            sim.ResetFirstRoundForMatchStart();
            Assert.AreEqual(0, h0.TalentMask);
            Assert.AreEqual(0, h0.WhiteTalentCurrency);
            Assert.AreEqual(0, h0.YellowTalentCurrency);
            Assert.AreEqual(0, h0.RedTalentCurrency);

            // Talents persist across normal rounds, then clear on Rematch.
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.White, 2));
            Assert.IsTrue(sim.AddTalentCurrency(h0, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(h0, 0));
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsTrue(h0.HasTalent(0));
            Assert.AreEqual(1, h0.WhiteTalentCurrency);
            Assert.AreEqual(1, h0.YellowTalentCurrency);

            sim.Rematch();
            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.AreEqual(0, h0.TalentMask);
            Assert.AreEqual(0, h0.WhiteTalentCurrency);
            Assert.AreEqual(0, h0.YellowTalentCurrency);
            Assert.AreEqual(0, h0.RedTalentCurrency);
        }

        [Test]
        public void Snapshot_RoundTripsTalentsAndCurrencies_AndRejectsCorruptTalentData()
        {
            var server = new Simulation();
            var hero = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var zeroSnap = Snapshot(server);

            Assert.IsTrue(server.AddTalentCurrency(hero, TalentTier.White, 7));
            Assert.IsTrue(server.AddTalentCurrency(hero, TalentTier.Yellow, 13));
            Assert.IsTrue(server.AddTalentCurrency(hero, TalentTier.Red, 4));
            Assert.IsTrue(server.UnlockTalent(hero, 0));
            Assert.IsTrue(server.UnlockTalent(hero, 1));
            Assert.IsTrue(server.UnlockTalent(hero, 8));
            Assert.IsTrue(server.UnlockTalent(hero, 12));

            var popSnap = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, popSnap);
            CollectionAssert.AreEqual(popSnap, Snapshot(mirror));

            var mHero = mirror.GetUnit(hero.Id);
            Assert.AreEqual(hero.TalentMask, mHero.TalentMask);
            Assert.AreEqual(5, mHero.WhiteTalentCurrency);
            Assert.AreEqual(12, mHero.YellowTalentCurrency);
            Assert.AreEqual(3, mHero.RedTalentCurrency);
            Assert.AreEqual(20, mHero.TotalTalentCurrency);
            Assert.IsTrue(mHero.HasTalent(0));
            Assert.IsTrue(mHero.HasTalent(1));
            Assert.IsTrue(mHero.HasTalent(8));
            Assert.IsTrue(mHero.HasTalent(12));
            Assert.IsFalse(mHero.HasTalent(2));

            // Restoring a clean snapshot clears stale mirror talent state.
            Restore(mirror, zeroSnap);
            Assert.AreEqual(0, mHero.TalentMask);
            Assert.AreEqual(0, mHero.TotalTalentCurrency);

            // Locate exact talentFlags byte offset by diffing zeroSnap vs popSnap.
            int flagsOffset = -1;
            int minLen = Math.Min(zeroSnap.Length, popSnap.Length);
            for (int i = 0; i < minLen; i++)
            {
                if (zeroSnap[i] != popSnap[i]) { flagsOffset = i; break; }
            }
            Assert.GreaterOrEqual(flagsOffset, 0);
            Assert.AreEqual((byte)0x00, zeroSnap[flagsOffset]);
            Assert.AreEqual((byte)0x0F, popSnap[flagsOffset]);

            // 1. Corrupt talentFlags (unused high bit 0x80 set).
            var badFlags = (byte[])zeroSnap.Clone();
            badFlags[flagsOffset] = 0x80;
            Assert.Throws<InvalidDataException>(() => Restore(new Simulation(isAuthority: false), badFlags));

            // 2. Corrupt TalentMask (bit 14 set, outside ValidMask 0x3FFF).
            var badMask = (byte[])popSnap.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badMask.AsSpan(flagsOffset + 1, 2), (ushort)(hero.TalentMask | (1 << 14)));
            Assert.Throws<InvalidDataException>(() => Restore(new Simulation(isAuthority: false), badMask));

            // 3. Corrupt White, Yellow, and Red currencies (> MaxCurrency).
            foreach (int fieldOffset in new[] { 3, 5, 7 })
            {
                var badCurrency = (byte[])popSnap.Clone();
                BinaryPrimitives.WriteUInt16LittleEndian(badCurrency.AsSpan(flagsOffset + fieldOffset, 2), (ushort)(TalentCatalog.MaxCurrency + 1));
                Assert.Throws<InvalidDataException>(() => Restore(new Simulation(isAuthority: false), badCurrency));
            }
        }

        [Test]
        public void VespaTree_HasSymmetricEmblemLayoutAndExclusiveGroups()
        {
            var tree = TalentCatalog.VespaTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Vespa));
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Length);

            int white = 0, yellow = 0, red = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < tree.Length; i++)
            {
                var node = tree[i];
                Assert.AreEqual(i, node.Index);
                Assert.IsTrue(ids.Add(node.Id), $"Duplicate node id {node.Id}");
                Assert.AreEqual(1, node.Cost);
                Assert.AreEqual(0, node.Parents.Length, $"Vespa node {i} should have no prerequisite parents.");
                Assert.Greater(node.LayoutX, 0f);
                Assert.Less(node.LayoutX, 1f);
                Assert.Greater(node.LayoutY, 0f);
                Assert.Less(node.LayoutY, 1f);

                switch (node.Tier)
                {
                    case TalentTier.White:
                        white++;
                        Assert.AreEqual(TalentCatalog.NoExclusiveGroup, node.ExclusiveGroup);
                        break;
                    case TalentTier.Yellow:
                        yellow++;
                        Assert.AreEqual(TalentCatalog.NoExclusiveGroup, node.ExclusiveGroup, "Vespa yellow wing talents allow taking both on the same wing.");
                        break;
                    case TalentTier.Red:
                        red++;
                        Assert.AreEqual(TalentCatalog.RedGroup, node.ExclusiveGroup);
                        break;
                }
            }

            Assert.AreEqual(TalentCatalog.WhiteCount, white);
            Assert.AreEqual(TalentCatalog.YellowCount, yellow);
            Assert.AreEqual(TalentCatalog.RedCount, red);

            // Mirror symmetry around x = 0.5 for every left/right pair on the crest.
            int[,] mirrorPairs = { { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, { 8, 11 }, { 9, 10 }, { 12, 13 } };
            for (int r = 0; r < mirrorPairs.GetLength(0); r++)
            {
                var l = tree[mirrorPairs[r, 0]];
                var ri = tree[mirrorPairs[r, 1]];
                Assert.AreEqual(1f, l.LayoutX + ri.LayoutX, 1e-4f, $"Pair {l.Index}/{ri.Index} should mirror X.");
                Assert.AreEqual(l.LayoutY, ri.LayoutY, 1e-4f, $"Pair {l.Index}/{ri.Index} should share Y.");
            }
        }

        [Test]
        public void UnlockTalent_VespaAllowsBothYellowsPerWing_WhileEnforcingSingleRedExclusion()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Vespa);
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 8));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 2));

            // All 8 White talents are non-exclusive.
            for (int i = 0; i < 8; i++) Assert.IsTrue(sim.UnlockTalent(hero, i));
            Assert.AreEqual(0, hero.WhiteTalentCurrency);

            // Both Left wing Yellows (Beesting + Waspsting) can be unlocked simultaneously!
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.Beesting));
            Assert.IsFalse(TalentCatalog.IsExcluded(Loadouts.Vespa, hero.TalentMask, VespaTalents.Waspsting));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, VespaTalents.Waspsting));
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.Waspsting));

            // Both Right wing Yellows (Maximize speed + Cautious movement) can also be unlocked simultaneously!
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.MaximizeSpeed));
            Assert.IsFalse(TalentCatalog.IsExcluded(Loadouts.Vespa, hero.TalentMask, VespaTalents.CautiousMovement));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, VespaTalents.CautiousMovement));
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.CautiousMovement));
            Assert.AreEqual(0, hero.YellowTalentCurrency);

            // Red stinger remains 1 of 2 mutually exclusive.
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.GungnirMastery));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Vespa, hero.TalentMask, VespaTalents.Hwando));
            Assert.IsFalse(sim.UnlockTalent(hero, VespaTalents.Hwando));
            Assert.AreEqual(1, hero.RedTalentCurrency);
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(hero));

            // Reset clears Red exclusion and refunds all spent currencies.
            Assert.IsTrue(sim.ResetTalents(hero, refundCurrency: true));
            Assert.AreEqual(8, hero.WhiteTalentCurrency);
            Assert.AreEqual(4, hero.YellowTalentCurrency);
            Assert.AreEqual(2, hero.RedTalentCurrency);
            Assert.IsTrue(sim.UnlockTalent(hero, VespaTalents.Hwando));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Vespa, hero.TalentMask, VespaTalents.GungnirMastery));
        }

        [Test]
        public void LeiHengTree_AllowsUnrestrictedYellows_AndEnforcesSingleRedExclusion()
        {
            var tree = TalentCatalog.LeiHengTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.LeiHeng));
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Length);

            var sim = new Simulation();
            var lh = sim.Spawn(0, Vector2.Zero, 2200f, 315f, Loadouts.LeiHeng);
            Assert.IsTrue(sim.AddTalentCurrency(lh, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(lh, TalentTier.Red, 2));

            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStarsBlade));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.WingedTiger));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.UnrelentingHunt));

            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.LeiHeng, lh.TalentMask, LeiHengTalents.TiantuiStar));
            Assert.IsFalse(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStar));
        }

        [TestCase(Loadouts.Ikki, ItemId.IkkiRelic)]
        [TestCase(Loadouts.Zenitsu, ItemId.ZenitsuRelic)]
        [TestCase(Loadouts.Vespa, ItemId.VespaRelic)]
        [TestCase(Loadouts.LiShuwen, ItemId.LiShuwenRelic)]
        [TestCase(Loadouts.LeiHeng, ItemId.LeiHengRelic)]
        [TestCase(Loadouts.MetalBat, ItemId.MetalBatRelic)]
        [TestCase(Loadouts.Billy, ItemId.BillyRelic)]
        [TestCase(Loadouts.Bruno, ItemId.BrunoRelic)]
        [TestCase(Loadouts.Okada, ItemId.OkadaRelic)]
        [TestCase(Loadouts.Hassan, ItemId.HassanRelic)]
        public void AllFiveHeroTreesAndRelics_HaveDedicatedUnrestrictedYellowTrees_AndGrantRelicTalentCurrency(string loadout, ItemId expectedRelic)
        {
            var tree = TalentCatalog.TreeForHero(loadout);
            Assert.AreNotSame(TalentCatalog.DefaultTree, tree);
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Count);
            Assert.AreEqual(expectedRelic, ItemCatalog.RelicForHero(loadout));
            Assert.IsTrue(ItemCatalog.GrantsTalentCurrencyOnAcquire(expectedRelic));

            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, loadout);
            Assert.IsTrue(sim.GiveHeroRelic(hero));
            Assert.AreEqual(1, hero.YellowTalentCurrency);
            Assert.AreEqual(1, hero.RedTalentCurrency);

            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 3));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 1));
            for (int y = 8; y < 12; y++)
                Assert.IsTrue(sim.UnlockTalent(hero, y), $"{loadout} yellow node {y} should be unrestricted");
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 13));
            Assert.IsFalse(sim.UnlockTalent(hero, 13));
        }

        [Test]
        public void RicardoTree_HasDedicatedUnrestrictedYellows_PersonalRelic_AndTheFamilyTeamGate()
        {
            var tree = TalentCatalog.RicardoTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Ricardo));
            Assert.AreNotSame(TalentCatalog.DefaultTree, tree);
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Length);
            Assert.AreEqual(ItemId.RicardoRelic, ItemCatalog.RelicForHero(Loadouts.Ricardo));
            Assert.IsTrue(ItemCatalog.GrantsTalentCurrencyOnAcquire(ItemId.RicardoRelic));

            var sim = new Simulation();
            var ric = sim.Spawn(0, Vector2.Zero, 2100f, 320f, Loadouts.Ricardo);
            Assert.IsTrue(sim.GiveHeroRelic(ric));
            Assert.AreEqual(1, ric.YellowTalentCurrency);
            Assert.AreEqual(1, ric.RedTalentCurrency);

            // All 4 Yellow talents are unrestricted.
            Assert.IsTrue(sim.AddTalentCurrency(ric, TalentTier.Yellow, 3));
            Assert.IsTrue(sim.AddTalentCurrency(ric, TalentTier.Red, 1));
            for (int y = 8; y < 12; y++)
                Assert.IsTrue(sim.UnlockTalent(ric, y), $"Ricardo yellow node {y} should be unrestricted.");

            // Solo Ricardo cannot unlock The Family (requires at least one allied hero on the same team).
            Assert.IsFalse(TalentCatalog.CanUnlock(sim, ric, RicardoTalents.TheFamily));
            Assert.IsTrue(TalentCatalog.TryGetUnavailableReason(sim, ric, RicardoTalents.TheFamily, out string reason));
            Assert.IsFalse(string.IsNullOrEmpty(reason));
            Assert.IsFalse(sim.UnlockTalent(ric, RicardoTalents.TheFamily));

            // Solo Ricardo can unlock The Middle, which excludes The Family.
            Assert.IsTrue(TalentCatalog.CanUnlock(sim, ric, RicardoTalents.TheMiddle));
            Assert.IsTrue(sim.UnlockTalent(ric, RicardoTalents.TheMiddle));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Ricardo, ric.TalentMask, RicardoTalents.TheFamily));
            Assert.IsFalse(sim.UnlockTalent(ric, RicardoTalents.TheFamily));

            // Once an allied hero joins Ricardo's team, Reset + unlocking The Family succeeds and excludes The Middle.
            Assert.IsTrue(sim.ResetTalents(ric, refundCurrency: true));
            sim.Spawn(0, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Ikki);
            Assert.IsFalse(TalentCatalog.TryGetUnavailableReason(sim, ric, RicardoTalents.TheFamily, out _));
            Assert.IsTrue(TalentCatalog.CanUnlock(sim, ric, RicardoTalents.TheFamily));
            Assert.IsTrue(sim.UnlockTalent(ric, RicardoTalents.TheFamily));
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Ricardo, ric.TalentMask, RicardoTalents.TheMiddle));
            Assert.IsFalse(sim.UnlockTalent(ric, RicardoTalents.TheMiddle));
        }

        [Test]
        public void BillyRed2_Quickdraw_IsUnlockableAndMutuallyExclusiveWithFirstPerson()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 2));
            Assert.IsFalse(TalentCatalog.IsDisabled(Loadouts.Billy, BillyTalents.Quickdraw));
            Assert.IsTrue(TalentCatalog.CanUnlock(billy, BillyTalents.Quickdraw));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Quickdraw));
            Assert.IsTrue(BillyTalents.HasQuickdraw(billy));
            Assert.AreEqual(1, billy.RedTalentCurrency);
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Billy, billy.TalentMask, BillyTalents.FirstPerson));
            Assert.IsFalse(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
        }

        [TestCase(Loadouts.Proto)]
        public void UnlockTalent_EnforcesPerWingYellowAndSingleRedMutualExclusion(string loadout)
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 1000f, 300f, loadout);
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 8));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 2));

            // All 8 White talents are non-exclusive and can all be learned.
            for (int i = 0; i < 8; i++) Assert.IsTrue(sim.UnlockTalent(hero, i));
            Assert.AreEqual(0, hero.WhiteTalentCurrency);

            // Left wing Yellow: choosing 8 locks out 9, without blocking right wing 10/11.
            Assert.IsTrue(sim.UnlockTalent(hero, 8));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 9));
            Assert.IsTrue(TalentCatalog.TryGetExcludedBy(loadout, hero.TalentMask, 9, out int chosenLeft));
            Assert.AreEqual(8, chosenLeft);
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 9));
            Assert.IsFalse(sim.UnlockTalent(hero, 9));
            Assert.AreEqual(3, hero.YellowTalentCurrency);

            // Right wing Yellow: 10 and 11 are still available; choosing 11 locks out 10.
            Assert.IsFalse(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 10));
            Assert.IsFalse(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 11));
            Assert.IsTrue(sim.UnlockTalent(hero, 11));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 10));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 10));
            Assert.IsFalse(sim.UnlockTalent(hero, 10));
            Assert.AreEqual(2, hero.YellowTalentCurrency);

            // Red capstone: both 12 and 13 are reachable; choosing 12 locks out 13.
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 12));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 13));
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 13));
            Assert.IsTrue(TalentCatalog.TryGetExcludedBy(loadout, hero.TalentMask, 13, out int chosenRed));
            Assert.AreEqual(12, chosenRed);
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 13));
            Assert.IsFalse(sim.UnlockTalent(hero, 13));
            Assert.AreEqual(1, hero.RedTalentCurrency);
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(hero));

            // Resetting talents clears exclusions so the alternate wing/stinger talents can be picked.
            Assert.IsTrue(sim.ResetTalents(hero, refundCurrency: true));
            Assert.IsFalse(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 9));
            Assert.IsFalse(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 10));
            Assert.IsFalse(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 13));
            for (int i = 0; i < 8; i++) Assert.IsTrue(sim.UnlockTalent(hero, i));
            Assert.IsTrue(sim.UnlockTalent(hero, 9));
            Assert.IsTrue(sim.UnlockTalent(hero, 10));
            Assert.IsTrue(sim.UnlockTalent(hero, 13));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 8));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 11));
            Assert.IsTrue(TalentCatalog.IsExcluded(loadout, hero.TalentMask, 12));
        }

        [Test]
        public void LostRound_GrantsOneWhiteTalentPerLoss_UpToEight_SkipsDrawsAndWinners_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var winnerHero = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Vespa);
            var winnerMaster = sim.SpawnMaster(winnerHero, Loadouts.Rin);
            var loserA = sim.Spawn(1, s1, 2000f, 300f, Loadouts.LeiHeng);
            var loserMasterA = sim.SpawnMaster(loserA, Loadouts.Kiritsugu);
            var loserB = sim.Spawn(1, s1 + new Vector2(100f, 0f), 2000f, 300f, Loadouts.Proto);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Draws grant no white talent currency to either team.
            sim.EndRound(-1, RoundEndReason.TimeoutDraw);
            sim.Step();
            Assert.AreEqual(0, winnerHero.WhiteTalentCurrency);
            Assert.AreEqual(0, loserA.WhiteTalentCurrency);
            Assert.AreEqual(0, loserB.WhiteTalentCurrency);
            Assert.AreEqual(0, loserA.LostRoundWhiteTalentsGranted);

            // Elimination while losing heroes are dead still grants +1 white to every losing hero (not masters or winners).
            sim.ApplyDamage(winnerHero, loserA, 9999f);
            sim.ApplyDamage(winnerHero, loserB, 9999f);
            Assert.IsFalse(loserA.IsAlive);
            sim.EndRound(0, RoundEndReason.Elimination);
            sim.Step();
            Assert.AreEqual(0, winnerHero.WhiteTalentCurrency);
            Assert.AreEqual(0, winnerMaster.WhiteTalentCurrency);
            Assert.AreEqual(0, loserMasterA.WhiteTalentCurrency);
            Assert.AreEqual(1, loserA.WhiteTalentCurrency);
            Assert.AreEqual(1, loserB.WhiteTalentCurrency);
            Assert.AreEqual(1, loserA.LostRoundWhiteTalentsGranted);

            // Spend white currency mid-match: cap of 8 still counts total lost-round awards, not just unspent currency.
            Assert.IsTrue(sim.UnlockTalent(loserA, 0));
            Assert.AreEqual(0, loserA.WhiteTalentCurrency);

            for (int loss = 2; loss <= 8; loss++)
            {
                sim.EndRound(0, RoundEndReason.ZoneCapture);
                sim.Step();
                Assert.AreEqual(loss, loserA.LostRoundWhiteTalentsGranted);
                Assert.AreEqual(loss - 1, loserA.WhiteTalentCurrency);
                Assert.AreEqual(loss, loserB.WhiteTalentCurrency);
            }
            Assert.AreEqual(0, winnerHero.WhiteTalentCurrency);

            // Further losses (9..11) must NOT grant a 9th white talent currency.
            for (int extra = 9; extra <= 11; extra++)
            {
                sim.EndRound(0, RoundEndReason.Forced);
                sim.Step();
                Assert.AreEqual(TalentCatalog.WhiteCount, loserA.LostRoundWhiteTalentsGranted);
                Assert.AreEqual(7, loserA.WhiteTalentCurrency, "1 unlocked + 7 unspent = 8 total white talents cap");
                Assert.AreEqual(8, loserB.WhiteTalentCurrency);
            }

            // Snapshot round-trips LostRoundWhiteTalentsGranted and rejects counts > 8.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(8, mirror.GetUnit(loserA.Id).LostRoundWhiteTalentsGranted);
            Assert.AreEqual(0, mirror.GetUnit(winnerHero.Id).LostRoundWhiteTalentsGranted);

            // Corrupt LostRoundWhiteTalentsGranted byte (> 8) on a minimal single-hero snapshot.
            var corruptServer = new Simulation();
            var ch = corruptServer.Spawn(0, s0, 1000f, 300f, Loadouts.Proto);
            var cleanSnap = Snapshot(corruptServer);
            ch.LostRoundWhiteTalentsGranted = 8;
            var withLostSnap = Snapshot(corruptServer);
            int flagIdx = -1;
            for (int i = 0; i < Math.Min(cleanSnap.Length, withLostSnap.Length); i++)
            {
                if (cleanSnap[i] != withLostSnap[i]) { flagIdx = i; break; }
            }
            Assert.GreaterOrEqual(flagIdx, 0);
            Assert.AreEqual((byte)(1 << 5), withLostSnap[flagIdx]);
            var badLostSnap = (byte[])withLostSnap.Clone();
            badLostSnap[flagIdx + 1] = (byte)(TalentCatalog.WhiteCount + 1);
            Assert.Throws<InvalidDataException>(() => Restore(new Simulation(isAuthority: false), badLostSnap));

            // Rematch resets the lost-round white counter cleanly.
            sim.Rematch();
            Assert.AreEqual(0, loserA.LostRoundWhiteTalentsGranted);
            Assert.AreEqual(0, loserA.WhiteTalentCurrency);
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(1, loserA.LostRoundWhiteTalentsGranted);
            Assert.AreEqual(1, loserA.WhiteTalentCurrency);
        }

        [Test]
        public void HolyGrail_GrantsOneYellowTalentOncePerMatch_EvenForKiritsuguAndRepeatShards_TotalTwoWithRelic()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var vespa = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Vespa);
            sim.SpawnMaster(vespa, Loadouts.Kiritsugu);
            var leiHeng = sim.Spawn(1, s1, 2000f, 300f, Loadouts.LeiHeng);
            sim.SpawnMaster(leiHeng, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Buy Lei Heng's personal relic BEFORE Grail -> +1 Yellow, +1 Red.
            Assert.IsTrue(sim.GiveHeroRelic(leiHeng));
            Assert.AreEqual(1, leiHeng.YellowTalentCurrency);
            Assert.AreEqual(1, leiHeng.RedTalentCurrency);
            Assert.IsFalse(leiHeng.GrailYellowTalentGranted);

            // Advance to round 6 via draws (no lost-round whites): Holy Grail triggers.
            for (int r = 2; r <= RoundState.GrailGrantRound; r++)
            {
                sim.EndRound(-1, RoundEndReason.TimeoutDraw);
                sim.Step();
            }
            Assert.AreEqual(RoundState.GrailGrantRound, sim.Rounds.RoundNumber);

            // Kiritsugu gives 2 Grail shards, Rin gives 1 — both heroes receive ONLY +1 Yellow from Grail.
            Assert.AreEqual(2, vespa.GrailShards);
            Assert.AreEqual(1, vespa.YellowTalentCurrency, "Kiritsugu's 2 Grail shards must still grant only +1 Yellow");
            Assert.IsTrue(vespa.GrailYellowTalentGranted);
            Assert.AreEqual(1, leiHeng.GrailShards);
            Assert.AreEqual(2, leiHeng.YellowTalentCurrency, "1 Yellow from relic + 1 Yellow from Grail = 2 total");
            Assert.IsTrue(leiHeng.GrailYellowTalentGranted);

            // Repeat Grail shards (e.g. zones / F10 / RestartRound on round 6) never grant another Yellow.
            sim.AddHolyGrailShards(vespa, 2);
            sim.AddHolyGrailShards(leiHeng, 1);
            sim.RestartRound(); // re-enters round 6
            Assert.AreEqual(1, vespa.YellowTalentCurrency);
            Assert.AreEqual(2, leiHeng.YellowTalentCurrency);

            // Acquiring Vespa's personal relic AFTER Grail brings Vespa to exactly 2 Yellow total.
            Assert.IsTrue(sim.GiveHeroRelic(vespa));
            Assert.AreEqual(2, vespa.YellowTalentCurrency, "1 Yellow from Grail + 1 Yellow from relic = 2 total");
            Assert.AreEqual(1, vespa.RedTalentCurrency);

            // Snapshot round-trips GrailYellowTalentGranted cleanly and resets on clean snapshot.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(mirror.GetUnit(vespa.Id).GrailYellowTalentGranted);
            Assert.IsTrue(mirror.GetUnit(leiHeng.Id).GrailYellowTalentGranted);

            // Rematch clears GrailYellowTalentGranted so a new match can earn Grail's Yellow once again.
            sim.Rematch();
            Assert.IsFalse(vespa.GrailYellowTalentGranted);
            Assert.AreEqual(0, vespa.YellowTalentCurrency);
            sim.AddHolyGrailShards(vespa, 1);
            Assert.IsTrue(vespa.GrailYellowTalentGranted);
            Assert.AreEqual(1, vespa.YellowTalentCurrency);
            sim.AddHolyGrailShards(vespa, 1);
            Assert.AreEqual(1, vespa.YellowTalentCurrency);
        }
    }
}
