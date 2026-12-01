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
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Ikki));

            int white = 0, yellow = 0, red = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var whiteParentsUsed = new HashSet<int>();
            var yellowParentsUsed = new HashSet<int>();

            for (int i = 0; i < tree.Length; i++)
            {
                var node = tree[i];
                Assert.AreEqual(i, node.Index);
                Assert.IsFalse(string.IsNullOrEmpty(node.Id));
                Assert.IsTrue(ids.Add(node.Id), $"Duplicate node id {node.Id}");
                Assert.AreEqual(1, node.Cost);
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
                        Assert.AreEqual(0, node.Parents.Length);
                        break;
                    case TalentTier.Yellow:
                        yellow++;
                        Assert.AreEqual(2, node.Parents.Length);
                        foreach (int p in node.Parents)
                        {
                            Assert.AreEqual(TalentTier.White, tree[p].Tier);
                            Assert.IsTrue(whiteParentsUsed.Add(p), $"White parent {p} reused across Yellow nodes");
                        }
                        break;
                    case TalentTier.Red:
                        red++;
                        Assert.AreEqual(2, node.Parents.Length);
                        foreach (int p in node.Parents)
                        {
                            Assert.AreEqual(TalentTier.Yellow, tree[p].Tier);
                            Assert.IsTrue(yellowParentsUsed.Add(p), $"Yellow parent {p} reused across Red nodes");
                        }
                        break;
                }
            }

            Assert.AreEqual(TalentCatalog.WhiteCount, white);
            Assert.AreEqual(TalentCatalog.YellowCount, yellow);
            Assert.AreEqual(TalentCatalog.RedCount, red);
            Assert.AreEqual(TalentCatalog.WhiteCount, whiteParentsUsed.Count);
            Assert.AreEqual(TalentCatalog.YellowCount, yellowParentsUsed.Count);
            Assert.IsFalse(TalentCatalog.TryGetNode(Loadouts.Proto, -1, out _));
            Assert.IsFalse(TalentCatalog.TryGetNode(Loadouts.Proto, TalentCatalog.TotalCount, out _));
            Assert.AreEqual(0, new TalentNodeDef(0, "test", TalentTier.White, 1, null, 0.5f, 0.5f).Parents.Length);
        }

        [Test]
        public void UnlockTalent_EnforcesTierCurrencyAndParentPrerequisites()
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

            // Yellow/Red currency alone cannot unlock White or parentless-blocked higher tiers.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 2));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 0));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 8));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 12));
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(hero));
            Assert.IsFalse(sim.UnlockTalent(hero, 0));
            Assert.IsFalse(sim.UnlockTalent(hero, 8));

            // White currency unlocks White node 0; duplicate unlock fails without spending currency.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 2));
            Assert.IsTrue(TalentCatalog.HasAnyUnlockable(hero));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 0));
            Assert.IsTrue(sim.UnlockTalent(hero, 0));
            Assert.IsTrue(hero.HasTalent(0));
            Assert.IsFalse(hero.HasTalent(-1));
            Assert.IsFalse(hero.HasTalent(TalentCatalog.TotalCount));
            Assert.AreEqual(1, hero.WhiteTalentCurrency);
            Assert.IsFalse(sim.UnlockTalent(hero, 0));
            Assert.AreEqual(1, hero.WhiteTalentCurrency);

            // White 0 satisfies Yellow 8 (parents 0,1) but NOT Yellow 9 (parents 2,3).
            Assert.IsTrue(TalentCatalog.ArePrerequisitesMet(hero.Loadout, hero.TalentMask, 8));
            Assert.IsFalse(TalentCatalog.ArePrerequisitesMet(hero.Loadout, hero.TalentMask, 9));
            Assert.IsFalse(TalentCatalog.CanUnlock(hero, 9));
            Assert.IsFalse(sim.UnlockTalent(hero, 9));
            Assert.IsTrue(TalentCatalog.CanUnlock(hero, 8));
            Assert.IsTrue(sim.UnlockTalent(hero, 8));
            Assert.IsTrue(hero.HasTalent(8));
            Assert.AreEqual(1, hero.YellowTalentCurrency);

            // Yellow 8 satisfies Red 12 (parents 8,9) but NOT Red 13 (parents 10,11).
            Assert.IsTrue(TalentCatalog.ArePrerequisitesMet(hero.Loadout, hero.TalentMask, 12));
            Assert.IsFalse(TalentCatalog.ArePrerequisitesMet(hero.Loadout, hero.TalentMask, 13));
            Assert.IsFalse(sim.UnlockTalent(hero, 13));
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            Assert.IsTrue(hero.HasTalent(12));
            Assert.AreEqual(1, hero.RedTalentCurrency);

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
    }
}
