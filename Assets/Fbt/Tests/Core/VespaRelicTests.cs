using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class VespaRelicTests
    {
        const string DataDir = "Assets/Data/Resources/npc/";

        Simulation sim;

        [OneTimeSetUp]
        public void LoadData()
        {
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/ikki/ikki.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/ikki/ikki_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/zenitsu/zenitsu.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/zenitsu/zenitsu_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "items/hero_relics.kv.txt"));
        }

        [SetUp]
        public void SetUp() => sim = new Simulation();

        static int Ticks(double seconds) => TestTime.Ticks(seconds);
        void Run(double seconds) { for (int i = 0; i < Ticks(seconds); i++) sim.Step(); }
        void RunCeil(double seconds) { for (int i = 0; i < (int)System.Math.Ceiling(seconds * Simulation.TickRate); i++) sim.Step(); }

        Unit SpawnVespa(int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        Unit SpawnIkki(int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.IkkiHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Ikki);
        }

        static byte[] Snapshot(Simulation s)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms);
            s.ReadState(r);
        }

        [Test]
        public void Relic_PurchaseAndEconomyRules_MatchOtherRelics()
        {
            Assert.AreEqual(ItemId.VespaRelic, ItemCatalog.RelicForHero(Loadouts.Vespa));
            Assert.IsTrue(ItemCatalog.IsRelic(ItemId.VespaRelic));
            Assert.AreEqual(ItemCatalog.RelicCost, ItemCatalog.Cost(ItemId.VespaRelic));
            Assert.IsFalse(ItemCatalog.IsSellable(ItemId.VespaRelic));
            Assert.IsFalse(ItemCatalog.IsDroppable(ItemId.VespaRelic));
            Assert.IsFalse(ItemCatalog.IsActive(ItemId.VespaRelic));

            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 2000f, 0f);
            sim.StartMatch(new Vector2(0f, 0f), new Vector2(2000f, 0f), buyTime: 0f);

            // Outside Base Shop -> rejected even with enough gold.
            v.Position = new Vector2(1200f, 0f);
            v.Gold = 15000;
            Assert.IsFalse(sim.BuyHeroRelic(v), "Cannot buy relic outside Base Shop");

            // Inside Base Shop without enough gold -> rejected.
            v.Position = Vector2.Zero;
            v.Gold = ItemCatalog.RelicCost - 1;
            Assert.IsFalse(sim.BuyHeroRelic(v), "Cannot buy relic without 10000 gold");

            // Buy at Base Shop -> deducts 10000 gold, grants VespaRelic + 1 Yellow + 1 Red talent currency, emits RelicAcquired, blocks duplicate/sell/discard.
            v.Gold = ItemCatalog.RelicCost + 500;
            Assert.AreEqual(0, v.YellowTalentCurrency);
            Assert.AreEqual(0, v.RedTalentCurrency);
            Assert.IsTrue(sim.BuyHeroRelic(v));
            Assert.AreEqual(500, v.Gold);
            Assert.IsTrue(v.HasItem(ItemId.VespaRelic));
            Assert.AreEqual(0, v.WhiteTalentCurrency);
            Assert.AreEqual(1, v.YellowTalentCurrency, "Vespa relic must grant +1 Yellow talent currency");
            Assert.AreEqual(1, v.RedTalentCurrency, "Vespa relic must grant +1 Red talent currency");
            Assert.IsTrue(sim.Events.Any(ev => ev.UnitId == v.Id && ev.Kind == SimEventKind.RelicAcquired && ev.AbilityIndex == (int)ItemId.VespaRelic));

            v.Gold = 20000;
            Assert.IsFalse(sim.BuyHeroRelic(v), "Cannot buy duplicate Vespa relic");
            int slot = v.FindItemSlot(ItemId.VespaRelic);
            Assert.AreEqual(0, sim.GetSellRefund(v, slot));
            Assert.IsFalse(sim.SellItem(v, slot));
            Assert.IsFalse(sim.DiscardItem(v, slot));

            // Loadout swap converts VespaRelic <-> IkkiRelic cleanly.
            sim.SetHeroLoadout(v, Loadouts.Ikki);
            Assert.IsTrue(v.HasItem(ItemId.IkkiRelic));
            Assert.IsFalse(v.HasItem(ItemId.VespaRelic));
            sim.SetHeroLoadout(v, Loadouts.Vespa);
            Assert.IsTrue(v.HasItem(ItemId.VespaRelic));
            Assert.IsFalse(v.HasItem(ItemId.IkkiRelic));
            Assert.IsNotNull(enemy);
        }

        static MapNavGrid BuildWallAndCliffGrid()
        {
            // 16x16 grid (cell 64u, origin 0..1024): outer ring = ZoneOutside, interior = ZoneArena.
            // Columns 7..8 (rows 2..13) form a solid building/wall + 160u elevated cliff band inside the arena.
            const int w = 16, h = 16;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 1; r < h - 1; r++)
            {
                for (int c = 1; c < w - 1; c++)
                {
                    int idx = r * w + c;
                    zones[idx] = MapNavGrid.ZoneArena;
                    bool wall = (c == 7 || c == 8) && r >= 2 && r <= 13;
                    flags[idx] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    heights[idx] = c >= 7 ? 160f : 0f;
                }
            }
            return MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void Relic_FLightningFast_DisablesBlinks_EnablesFreePathingThroughWallsAndCliffs_AndSettlesOnEnd()
        {
            var nav = BuildWallAndCliffGrid();
            sim = new Simulation(isAuthority: true, nav: nav);
            var v = SpawnVespa(0, 320f, 512f); // col 5, left of wall (cols 7..8)
            var f = VespaF.Of(v);

            // Without relic: F does NOT enable free pathing or blinks; walking across wall routes around or stops, never enters wall.
            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.05);
            Assert.IsTrue(f.BuffActive);
            Assert.IsFalse(f.HasFreePathing(v));
            Assert.IsFalse(v.HasFreePathing);
            Assert.IsEmpty(System.Linq.Enumerable.OfType<IAttackMoveBlinkAbility>(v.Abilities));
            Assert.IsTrue(sim.Apply(v, Order.AttackMove(new Vector2(640f, 512f))));
            Assert.AreEqual(-1, v.LastBlinkTick, "A-move must not blink");
            Run(0.35);
            Assert.IsTrue(nav.IsWalkablePoint(v.Position.X, v.Position.Y), "Without relic, Vespa must stay on walkable cells");

            // Relic alone grants +1 Yellow +1 Red currency and unlocks combo, NOT free pathing!
            sim.RestoreTrainingUnits();
            v.Position = new Vector2(320f, 512f);
            Assert.IsTrue(sim.GiveHeroRelic(v));
            Assert.AreEqual(1, v.YellowTalentCurrency);
            Assert.AreEqual(1, v.RedTalentCurrency);
            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.05);
            Assert.IsTrue(f.BuffActive);
            Assert.IsFalse(f.HasFreePathing(v), "Vespa relic alone must not grant free pathing");
            Assert.IsFalse(v.HasFreePathing);

            // Unlock Maximize speed talent (spending the Yellow currency granted by the relic!) -> enables free pathing!
            sim.RestoreTrainingUnits();
            v.Position = new Vector2(320f, 512f);
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.MaximizeSpeed));
            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.05);
            Assert.IsTrue(f.BuffActive);
            Assert.IsTrue(f.HasFreePathing(v));
            Assert.IsTrue(v.HasFreePathing);
            Assert.IsEmpty(System.Linq.Enumerable.OfType<IAttackMoveBlinkAbility>(v.Abilities), "Vespa blinks must stay disabled");

            // A-move must NOT blink even with relic.
            Assert.IsTrue(sim.Apply(v, Order.AttackMove(new Vector2(704f, 512f))));
            Assert.AreEqual(-1, v.LastBlinkTick, "Relic must not blink on Attack-Move");

            // Snapshot round-trip preserves HasFreePathing during F.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsTrue(mirror.GetUnit(0).HasFreePathing);

            // Move straight across the solid wall/cliff (cols 7..8 -> col 11) and verify Vespa passes directly through blocked cells!
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(736f, 512f))));
            bool passedThroughWall = false;
            for (int i = 0; i < TestTime.Ticks(0.5); i++)
            {
                sim.Step();
                if (!nav.IsWalkablePoint(v.Position.X, v.Position.Y) && v.Position.X >= 448f && v.Position.X <= 576f)
                    passedThroughWall = true;
            }
            Assert.IsTrue(passedThroughWall, "Under F with relic, Vespa must run straight through solid wall/building/cliff cells");
            Assert.Greater(v.Position.X, 640f, "Vespa should emerge on the far side of the wall/cliff");
            Assert.AreEqual(512f, v.Position.Y, 2f, "Free pathing should run straight without A* detour");

            // Trying to walk outside the arena boundary (ZoneOutside) stops at the arena interior edge.
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(2000f, 512f))));
            Run(0.5);
            Assert.IsFalse(nav.IsExterior(v.Position.X, v.Position.Y, MapNavGrid.ZoneArena),
                "Free pathing must never leave the arena interior");

            // Park Vespa directly inside the wall/building when F expires -> must settle cleanly onto a walkable arena cell!
            v.Position = new Vector2(512f, 512f); // inside solid wall (col 8, row 8)
            Assert.IsFalse(nav.IsWalkablePoint(v.Position.X, v.Position.Y));
            RunCeil(3.0);
            Assert.IsFalse(f.BuffActive);
            Assert.IsFalse(v.HasFreePathing);
            Assert.IsTrue(nav.IsWalkablePoint(v.Position.X, v.Position.Y),
                "When F ends while inside a wall/building, Vespa must settle onto walkable ground");
        }

        [Test]
        public void Relic_Bleed_AppliesWithTremor_Refreshes_CapsAtTen_ProcsOnSkillCast_AndDecaysByTwo()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 200f, 0f);

            // Relic alone does NOT apply Bleed; unlocking Beesting talent enables Bleed (9s duration).
            Assert.IsTrue(sim.GiveHeroRelic(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, enemy.Position)));
            RunCeil(0.12);
            Assert.AreEqual(1, TremorModifier.Of(enemy)?.Stacks);
            Assert.IsNull(VespaBleedModifier.Of(enemy), "Vespa relic alone must not grant Bleed");

            sim.RestoreTrainingUnits();
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.Beesting));

            // E applies +1 Tremor and +1 Bleed (9s duration).
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, enemy.Position)));
            RunCeil(0.12);
            var bleed = VespaBleedModifier.Of(enemy);
            Assert.IsNotNull(bleed);
            Assert.AreEqual(1, bleed.Stacks);
            Assert.AreEqual(9.0f, bleed.Remaining, 0.1f);

            // Wait 3s -> duration decays to ~6s; re-applying refreshes back to 9s and stacks.
            Run(3.0);
            Assert.Less(bleed.Remaining, 6.2f);
            VespaD.ApplyTremor(sim, v, enemy, 2);
            Assert.AreEqual(3, bleed.Stacks);
            Assert.AreEqual(9.0f, bleed.Remaining, 0.05f);

            // Stacking past 10 caps at 10.
            VespaD.ApplyTremor(sim, v, enemy, 12);
            Assert.AreEqual(10, bleed.Stacks);

            // Snapshot round-trips VespaBleedModifier cleanly.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mBleed = VespaBleedModifier.Of(mirror.GetUnit(1));
            Assert.IsNotNull(mBleed);
            Assert.AreEqual(10, mBleed.Stacks);
            Assert.AreEqual(bleed.Remaining, mBleed.Remaining, 1e-3f);

            // Enemy presses Ikki Q (slot 0): takes 0.15 * Vespa.Agility * 10 magical damage (with 25% magic resistance) and stacks drop 10 -> 8.
            float hpBefore = enemy.Health;
            float expectedDmg1 = v.Agility * VespaD.DefaultBleedAgiMultiplier * 10f * (1f - enemy.MagicResistance);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(hpBefore - expectedDmg1, enemy.Health, 1e-2f);
            Assert.AreEqual(8, bleed.Stacks);
            Assert.IsTrue(sim.Events.Any(ev => ev.UnitId == enemy.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.VespaRelic));

            // Wait for cast to finish, drop stacks to 2, then press Ikki E -> deals 0.15 * AGI * 2 magical damage and removes Bleed.
            Run(0.7);
            bleed.Stacks = 2;
            float hpBefore2 = enemy.Health;
            float expectedDmg2 = v.Agility * VespaD.DefaultBleedAgiMultiplier * 2f * (1f - enemy.MagicResistance);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(2, new Vector2(400f, 0f))));
            Assert.AreEqual(hpBefore2 - expectedDmg2, enemy.Health, 1e-2f);
            Assert.IsNull(VespaBleedModifier.Of(enemy), "Bleed must be removed when counter reaches 0");

            // Lethal Bleed proc kills caster before their skill executes and credits Vespa.
            VespaD.ApplyTremor(sim, v, enemy, 5);
            enemy.Health = 10f;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, Vector2.Zero)));
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsNull(enemy.Casting);
            Assert.IsTrue(sim.Events.Any(ev => ev.UnitId == enemy.Id && ev.Kind == SimEventKind.HeroKilled
                && ev.SecondaryId == v.Id && ev.AbilityIndex == -(int)ItemId.VespaRelic - 2));
        }

        [Test]
        public void Relic_TremorBurst_AppliesBonusBleedEqualToHalfDetonatedTremor()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f);
            Assert.IsTrue(sim.GiveHeroRelic(v));
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.Beesting));

            // 6 Tremor + 2 Bleed -> Tremor Burst adds 6 / 2 = 3 Bleed (total 5).
            VespaD.ApplyTremor(sim, v, enemy, 6);
            var bleed = VespaBleedModifier.Of(enemy);
            Assert.IsNotNull(bleed);
            bleed.Stacks = 2;
            Run(2.0);
            Assert.Less(bleed.Remaining, 7.2f);

            VespaD.TriggerTremorBurst(sim, v, enemy);
            Assert.IsNull(TremorModifier.Of(enemy));
            Assert.AreEqual(5, bleed.Stacks);
            Assert.AreEqual(9.0f, bleed.Remaining, 0.05f, "Bonus Bleed from Tremor Burst must refresh duration to 9s");

            // Odd Tremor (5 stacks from E2 Stinger on a clean target): +5 Bleed from hit + floor(5/2) = +2 from burst -> 7 Bleed.
            sim.RestoreTrainingUnits();
            Assert.IsTrue(v.HasItem(ItemId.VespaRelic));
            var e = VespaE.Of(v);
            var e2 = e.Stinger;
            // Build 3 Yellow Harpoon stacks cleanly via E (far from target so target starts clean).
            var cleanDummy = sim.Spawn(1, new Vector2(1800f, 0f), 2000f, 300f);
            enemy.Position = new Vector2(5000f, 0f);
            sim.Wtf = true;
            for (int k = 0; k < 3; k++)
            {
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(100f, 0f))));
                RunCeil(0.20);
            }
            sim.Wtf = false;
            Assert.AreSame(e2, sim.ActiveForm(v, 3));

            cleanDummy.Position = v.Position + new Vector2(250f, 0f);
            Assert.IsNull(TremorModifier.Of(cleanDummy));
            Assert.IsNull(VespaBleedModifier.Of(cleanDummy));
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, cleanDummy.Position)));
            RunCeil(0.75);
            Assert.IsNull(TremorModifier.Of(cleanDummy), "E2 triggers Tremor Burst");
            Assert.AreEqual(7, VespaBleedModifier.Of(cleanDummy)?.Stacks, "E2 applies 5 Bleed + floor(5/2)=2 bonus Bleed = 7");
        }
    }
}
