using System.IO;
using NUnit.Framework;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class TeamTransferTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllMatchData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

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

        // ── Gold Transfer ───────────────────────────────────────────────────

        [Test]
        public void TransferGold_MovesOneToOne_IgnoresKiritsuguBonus_AndRoundTripsSnapshot()
        {
            var base0 = new Vector2(-2000f, 0f);
            var base1 = new Vector2(2000f, 0f);
            var sender = sim.Spawn(0, base0, 2000f, 300f, Loadouts.Ikki);
            var recipient = sim.Spawn(0, base0 + new Vector2(120f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.SpawnMaster(recipient, Loadouts.Kiritsugu); // +25% earned gold must NOT multiply transfers
            var enemy = sim.Spawn(1, base1, 2000f, 300f, Loadouts.Vespa);
            sim.StartMatch(base0, base1, Vector2.Zero);

            int senderStart = sender.Gold;
            int recipientStart = recipient.Gold;

            Assert.IsTrue(sim.TransferGold(sender, recipient, 500));
            Assert.AreEqual(senderStart - 500, sender.Gold);
            Assert.AreEqual(recipientStart + 500, recipient.Gold, "Gold transfer must be strictly 1:1 even with Kiritsugu master.");

            // Verify emitted SimEvent & snapshot serialization round-trip.
            bool foundEvent = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind == SimEventKind.GoldTransferred && ev.UnitId == sender.Id
                    && ev.AbilityIndex == 500 && ev.SecondaryId == recipient.Id)
                {
                    foundEvent = true;
                    break;
                }
            }
            Assert.IsTrue(foundEvent, "GoldTransferred SimEvent must be emitted.");

            var bytes = Snapshot(sim);
            var copy = new Simulation();
            Restore(copy, bytes);
            Assert.AreEqual(sender.Gold, copy.GetUnit(sender.Id).Gold);
            Assert.AreEqual(recipient.Gold, copy.GetUnit(recipient.Id).Gold);
            bool foundCopyEvent = false;
            for (int i = 0; i < copy.Events.Count; i++)
            {
                var ev = copy.Events[i];
                if (ev.Kind == SimEventKind.GoldTransferred && ev.UnitId == sender.Id
                    && ev.AbilityIndex == 500 && ev.SecondaryId == recipient.Id)
                {
                    foundCopyEvent = true;
                    break;
                }
            }
            Assert.IsTrue(foundCopyEvent, "GoldTransferred SimEvent must survive WriteState/ReadState.");

            // Reject invalid targets and amounts.
            Assert.IsFalse(sim.TransferGold(sender, sender, 100), "Cannot transfer gold to self.");
            Assert.IsFalse(sim.TransferGold(sender, enemy, 100), "Cannot transfer gold to enemy.");
            Assert.IsFalse(sim.TransferGold(sender, recipient, 0), "Zero transfer rejected.");
            Assert.IsFalse(sim.TransferGold(sender, recipient, -50), "Negative transfer rejected.");
            Assert.IsFalse(sim.TransferGold(sender, recipient, sender.Gold + 1), "Cannot overdraw gold.");

            // Clamps at MaxHeroGold without destroying sender gold beyond room.
            recipient.Gold = Simulation.MaxHeroGold - 150;
            sender.Gold = 500;
            Assert.IsTrue(sim.TransferGold(sender, recipient, 500));
            Assert.AreEqual(Simulation.MaxHeroGold, recipient.Gold);
            Assert.AreEqual(350, sender.Gold);
            Assert.IsFalse(sim.TransferGold(sender, recipient, 10), "Recipient already at cap.");
        }

        [Test]
        public void TransferGold_RejectedAfterMatchEnded()
        {
            var base0 = new Vector2(-2000f, 0f);
            var base1 = new Vector2(2000f, 0f);
            var a = sim.Spawn(0, base0, 2000f, 300f, Loadouts.Ikki);
            var b = sim.Spawn(0, base0 + new Vector2(100f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.Spawn(1, base1, 2000f, 300f, Loadouts.Vespa);
            sim.StartMatch(base0, base1, Vector2.Zero);

            for (int r = 0; r < RoundState.RoundWinTarget; r++)
            {
                sim.EndRound(0);
                sim.Step();
            }
            Assert.IsTrue(sim.Rounds.MatchEnded);
            Assert.IsFalse(sim.TransferGold(a, b, 100));
        }

        // ── Item Shareability (KV-driven) ───────────────────────────────────

        [Test]
        public void ItemShareability_MatchesKvRules()
        {
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.PigBrick));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.PigBrickPoint));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.GuardCharm));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.VanishStep));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.WardObserver));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.DustOfAppearance));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.TeterivBeer));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.Bat));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.DanteClock));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.BlinkDagger));

            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.Contract), "Contract is not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.ZelretchSword), "Zelretch Sword is not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.BlackMarketGuard), "Black Market Guard is not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.IkkiRelic), "Hero relics are not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.ZenitsuRelic), "Hero relics are not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.HeiRelic), "Hero relics are not shareable.");
            Assert.IsFalse(ItemCatalog.IsShareable(ItemId.None));
        }

        // ── Item Transfer Rules & Invariants ────────────────────────────────

        [Test]
        public void TransferItem_EnforcesRange_IncludingUniversalShop_WithPhysicalBaseBypass()
        {
            var base0 = new Vector2(-2000f, 0f);
            var base1 = new Vector2(2000f, 0f);
            var sender = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(ItemCatalog.ItemTransferRange + 80f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.Spawn(1, base1, 2000f, 300f, Loadouts.Vespa);
            sim.StartMatch(base0, base1, Vector2.Zero);

            sender.Position = Vector2.Zero;
            ally.Position = new Vector2(ItemCatalog.ItemTransferRange + 80f, 0f);
            Assert.IsTrue(sim.TryAddItem(sender, ItemId.GuardCharm));
            int slot = sender.FindItemSlot(ItemId.GuardCharm);

            // Out of range outside base -> rejected.
            Assert.IsFalse(sim.CanTransferItem(sender, slot, ally, out var reason));
            Assert.AreEqual(ItemTransferFailReason.OutOfRange, reason);
            Assert.IsFalse(sim.TransferItem(sender, slot, ally));

            // Move within 600 u -> succeeds.
            ally.Position = new Vector2(ItemCatalog.ItemTransferRange - 10f, 0f);
            Assert.IsTrue(sim.CanTransferItem(sender, slot, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.None, reason);
            Assert.IsTrue(sim.TransferItem(sender, slot, ally));
            Assert.IsTrue(sender.Inventory[slot].IsEmpty);
            Assert.IsTrue(ally.HasItem(ItemId.GuardCharm));

            // Both physically inside own base (even if separated by > 600 u inside base radius) -> succeeds.
            sender.Position = base0 + new Vector2(-400f, 0f);
            ally.Position = base0 + new Vector2(400f, 0f);
            Assert.Greater(Vector2.Distance(sender.Position, ally.Position), ItemCatalog.ItemTransferRange);
            Assert.IsTrue(sim.IsPhysicallyInOwnBase(sender) && sim.IsPhysicallyInOwnBase(ally));
            int allySlot = ally.FindItemSlot(ItemId.GuardCharm);
            Assert.IsTrue(sim.TransferItem(ally, allySlot, sender));
            Assert.IsTrue(sender.HasItem(ItemId.GuardCharm));

            // UniversalShop (Polygon) must NOT bypass the 600 u range restriction outside own base.
            sender.Position = new Vector2(-1200f, 0f);
            ally.Position = new Vector2(1200f, 0f);
            sim.Rounds.UniversalShop = true;
            slot = sender.FindItemSlot(ItemId.GuardCharm);
            Assert.IsFalse(sim.CanTransferItem(sender, slot, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.OutOfRange, reason);
            Assert.IsFalse(sim.TransferItem(sender, slot, ally));

            // Within 600 u in UniversalShop -> succeeds.
            ally.Position = sender.Position + new Vector2(ItemCatalog.ItemTransferRange - 5f, 0f);
            Assert.IsTrue(sim.TransferItem(sender, slot, ally));
            Assert.IsTrue(ally.HasItem(ItemId.GuardCharm));
        }

        [Test]
        public void TransferItem_StashRules_AndAvailabilityChecks()
        {
            var base0 = new Vector2(-2000f, 0f);
            var base1 = new Vector2(2000f, 0f);
            var sender = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(150f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, base1, 2000f, 300f, Loadouts.Vespa);
            sim.StartMatch(base0, base1, Vector2.Zero);

            sender.Position = Vector2.Zero;
            ally.Position = new Vector2(150f, 0f);
            // Put item in sender's stash (slot 6) while outside own base -> blocked.
            sender.inventory[ItemCatalog.MainSlotCount] = new ItemSlot { Id = ItemId.GuardCharm, Charges = 0 };
            Assert.IsFalse(sim.CanTransferItem(sender, ItemCatalog.MainSlotCount, ally, out var reason));
            Assert.AreEqual(ItemTransferFailReason.StashRequiresBase, reason);

            // Fill recipient's 6 main slots outside base -> NoRoom (no stash overflow outside base).
            for (int i = 0; i < ItemCatalog.MainSlotCount; i++)
                ally.inventory[i] = new ItemSlot { Id = ItemId.GuardCharm, Charges = 0 };
            sender.inventory[0] = new ItemSlot { Id = ItemId.VanishStep, Charges = 0 };
            Assert.IsFalse(sim.CanTransferItem(sender, 0, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.NoRoom, reason);

            // Move both to own base -> overflows into recipient's stash cleanly!
            sender.Position = base0;
            ally.Position = base0 + new Vector2(100f, 0f);
            Assert.IsTrue(sim.TransferItem(sender, 0, ally));
            Assert.AreEqual(ItemId.VanishStep, ally.Inventory[ItemCatalog.MainSlotCount].Id);

            // Non-shareable item rejected.
            sender.inventory[0] = new ItemSlot { Id = ItemId.IkkiRelic, Charges = 0 };
            Assert.IsFalse(sim.CanTransferItem(sender, 0, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.NotShareable, reason);

            // Stunned sender or dead recipient rejected.
            sender.inventory[0] = new ItemSlot { Id = ItemId.VanishStep, Charges = 0 };
            sim.ApplyModifier<StunModifier>(sender, enemy, 2f);
            Assert.IsFalse(sim.CanTransferItem(sender, 0, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.SenderBlocked, reason);
            sender.modifiers.Clear();

            ally.Health = 0f;
            Assert.IsFalse(sim.CanTransferItem(sender, 0, ally, out reason));
            Assert.AreEqual(ItemTransferFailReason.NotAlive, reason);
        }

        [Test]
        public void TransferItem_PreservesProjected_AdoptsLongerSharedCooldown_SplitsStackAndClampsRefundCharges_AndRoundTripsSnapshot()
        {
            var base0 = new Vector2(-2000f, 0f);
            var base1 = new Vector2(2000f, 0f);
            var sender = sim.Spawn(0, base0, 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, base0 + new Vector2(120f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.Spawn(1, base1, 2000f, 300f, Loadouts.Vespa);
            sim.StartMatch(base0, base1, Vector2.Zero);

            // 1) Stackable item with full-refund grace (2 packs of PigBrick):
            //    splitting 1 pack must clamp sender.RefundCharges <= sender.Charges (snapshot ReadState invariant!)
            //    and clear grace on recipient's received slot.
            sender.Gold = 10000;
            Assert.IsTrue(sim.BuyShopItem(sender, ItemId.PigBrick));
            Assert.IsTrue(sim.BuyShopItem(sender, ItemId.PigBrick));
            int stackSlot = sender.FindItemSlot(ItemId.PigBrick);
            ushort pack = ItemCatalog.InitialCharges(ItemId.PigBrick);
            Assert.AreEqual(pack * 2, sender.Inventory[stackSlot].Charges);
            Assert.AreEqual(pack * 2, sender.Inventory[stackSlot].RefundCharges);

            Assert.IsTrue(sim.TransferItem(sender, stackSlot, ally, wholeStack: false));
            Assert.AreEqual(pack, sender.Inventory[stackSlot].Charges);
            Assert.LessOrEqual(sender.Inventory[stackSlot].RefundCharges, sender.Inventory[stackSlot].Charges,
                "Remaining stack RefundCharges must never exceed Charges.");

            int allyStackSlot = ally.FindItemSlot(ItemId.PigBrick);
            Assert.GreaterOrEqual(allyStackSlot, 0);
            Assert.AreEqual(pack, ally.Inventory[allyStackSlot].Charges);
            Assert.AreEqual(0f, ally.Inventory[allyStackSlot].RefundRemaining, "Transferred item must not carry full-refund grace.");
            Assert.AreEqual(0, ally.Inventory[allyStackSlot].RefundCharges);

            // Verify ItemTransferred SimEvent & snapshot round-trip!
            int expectedPacked = (int)ItemId.PigBrick | (pack << 8);
            bool foundTransferEv = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind == SimEventKind.ItemTransferred && ev.UnitId == sender.Id
                    && ev.AbilityIndex == expectedPacked && ev.SecondaryId == ally.Id)
                {
                    foundTransferEv = true;
                    break;
                }
            }
            Assert.IsTrue(foundTransferEv, "ItemTransferred SimEvent must be emitted.");

            var bytes = Snapshot(sim);
            var copy = new Simulation();
            Assert.DoesNotThrow(() => Restore(copy, bytes), "Snapshot must deserialize cleanly after split-stack transfer.");
            Assert.AreEqual(pack, copy.GetUnit(ally.Id).Inventory[allyStackSlot].Charges);

            // 2) Cross-item shared cooldown adoption & Projected preservation:
            //    recipient already has a longer shared CD on Bat ("reaction_charm"), sender transfers projected Kawarimi with shorter CD.
            ally.inventory[2] = new ItemSlot { Id = ItemId.Bat, Charges = 0, CooldownRemaining = 12f };
            sender.inventory[3] = new ItemSlot { Id = ItemId.Kawarimi, Charges = 1, CooldownRemaining = 4f, Projected = true };
            sender.PendingItemSlot = 3;

            Assert.IsTrue(sim.TransferItem(sender, 3, ally, wholeStack: true));
            Assert.AreEqual(-1, sender.PendingItemSlot, "PendingItemSlot must clear when armed slot is transferred.");

            int receivedSlot = ally.FindItemSlot(ItemId.Kawarimi);
            Assert.GreaterOrEqual(receivedSlot, 0);
            Assert.IsTrue(ally.Inventory[receivedSlot].Projected, "Projected flag must be preserved across transfer.");
            Assert.AreEqual(12f, ally.Inventory[receivedSlot].CooldownRemaining, 0.01f,
                "Transferred item must adopt the longer of source CD and recipient's shared item CD.");
        }
    }
}
