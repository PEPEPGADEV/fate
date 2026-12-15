using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class ShiroSynthesisTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true);
        }

        void Run(double seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        (Unit hero, Unit master) SpawnPair(int team, Vector2 pos, string heroLoadout, string masterLoadout, float hp = 5000f)
        {
            var hero = sim.Spawn(team, pos, hp, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        static Simulation RoundTrip(Simulation src)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w);
            ms.Position = 0;
            var dst = new Simulation();
            using (var r = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                dst.ReadState(r);
            return dst;
        }

        [Test]
        public void OnlyShiroMasterCanSynthesize_AndPreservesProjectedFlagAndCooldown()
        {
            var (nonShiroHero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            Assert.IsTrue(sim.TryAddItem(nonShiroHero, ItemId.FatePig));
            Assert.IsTrue(sim.TryAddItem(nonShiroHero, ItemId.DoomShroom));
            Assert.IsFalse(sim.CanUseItemSynthesis(nonShiroHero));
            Assert.IsFalse(sim.CanCombineItemSlots(nonShiroHero, 0, 1, out _, out var nonShiroFail));
            Assert.AreEqual(ItemCombineFailReason.NotShiroMaster, nonShiroFail);
            Assert.IsFalse(sim.CombineItemSlots(nonShiroHero, 0, 1));

            var (shiroHero, _) = SpawnPair(0, new Vector2(-2000f, 0f), Loadouts.Ikki, Loadouts.Shiro);
            Assert.IsTrue(sim.CanUseItemSynthesis(shiroHero));
            Assert.IsTrue(sim.GrantProjectedItem(shiroHero, ItemId.FatePig));
            Assert.IsTrue(sim.TryAddItem(shiroHero, ItemId.DoomShroom));
            Assert.AreEqual(ItemId.FatePig, shiroHero.Inventory[0].Id);
            Assert.IsTrue(shiroHero.Inventory[0].Projected);
            Assert.AreEqual(ItemId.DoomShroom, shiroHero.Inventory[1].Id);

            Assert.IsTrue(sim.CombineItemSlots(shiroHero, 0, 1));
            Assert.AreEqual(ItemId.MegaPigShroom, shiroHero.Inventory[0].Id);
            Assert.AreEqual(1, shiroHero.Inventory[0].Charges);
            Assert.IsTrue(shiroHero.Inventory[0].Projected, "Projected ingredient keeps result non-sellable");
            Assert.AreEqual(0, sim.GetSellRefund(shiroHero, 0), "Projected mega-item cannot be sold for gold");
            Assert.IsTrue(shiroHero.Inventory[1].IsEmpty);

            // SimEventKind.ItemCombined round-trips cleanly in snapshots.
            var mirror = RoundTrip(sim);
            Assert.AreEqual(ItemId.MegaPigShroom, mirror.GetUnit(shiroHero.Id).Inventory[0].Id);
            Assert.IsTrue(mirror.GetUnit(shiroHero.Id).Inventory[0].Projected);
            bool sawCombined = false;
            for (int i = 0; i < mirror.Events.Count; i++)
                if (mirror.Events[i].Kind == SimEventKind.ItemCombined && (ItemId)mirror.Events[i].AbilityIndex == ItemId.MegaPigShroom)
                    sawCombined = true;
            Assert.IsTrue(sawCombined, "ItemCombined event round-trips in snapshot");
        }

        [Test]
        public void MegaPigShroom_DetonatesBothFatePigAndDoomShroom_AndConsumesOnlyOneStackCharge()
        {
            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Shiro);
            var (ally, _) = SpawnPair(0, new Vector2(1800f, 200f), Loadouts.Zenitsu, Loadouts.Rin, hp: 5000f);
            var (enemy, _) = SpawnPair(1, new Vector2(1800f, 0f), Loadouts.Zenitsu, Loadouts.Rin, hp: 5000f);

            // Give 2 stacked FatePigs + 1 DoomShroom -> combining leaves 1 FatePig behind.
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.FatePig));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.FatePig));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.DoomShroom));
            Assert.AreEqual(2, hero.Inventory[0].Charges);

            Assert.IsTrue(sim.CombineItemSlots(hero, 0, 1));
            Assert.AreEqual(ItemId.FatePig, hero.Inventory[0].Id);
            Assert.AreEqual(1, hero.Inventory[0].Charges, "Only 1 charge consumed from stacked FatePig");
            Assert.AreEqual(ItemId.MegaPigShroom, hero.Inventory[1].Id);

            // Launch MegaPigShroom eastward (600 u/s * 3.0 s = 1800 u).
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(1, new Vector2(2000f, 0f))));
            Assert.IsTrue(hero.Inventory[1].IsEmpty);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(ItemId.MegaPigShroom, sim.Projectiles[0].SourceItem);
            Assert.AreEqual(3, sim.Projectiles[0].Params.Level, "MegaPigShroom retains FatePig LVL 3");

            float enemyStartHp = enemy.Health;
            float allyStartHp = ally.Health;
            Run(3.15);

            // At 1800u center: both enemy and nearby ally take FatePig + DoomShroom inner detonations.
            float enemyDamage = enemyStartHp - enemy.Health;
            float allyDamage = allyStartHp - ally.Health;
            Assert.Greater(enemyDamage, 2000f, "Enemy takes both FatePig and DoomShroom detonations");
            Assert.Greater(allyDamage, 1800f, "Ally also takes both FatePig and DoomShroom friendly-fire blasts");
            Assert.IsTrue(enemy.IsStunned, "Enemy is stunned by explosion");
            Assert.IsTrue(ally.IsStunned, "Ally is stunned by explosion");
        }

        [Test]
        public void MegaStrashilkaSquash_ChestPopsSquashAndHunter_AndRoundTripsSnapshot()
        {
            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Shiro);
            var (enemy, _) = SpawnPair(1, new Vector2(1000f, 0f), Loadouts.Zenitsu, Loadouts.Rin, hp: 5000f);

            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Strashilka));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Squash));
            Assert.IsTrue(sim.CombineItemSlots(hero, 0, 1));
            Assert.AreEqual(ItemId.MegaStrashilkaSquash, hero.Inventory[0].Id);

            // Plant mega-strashilka at (300, 0).
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0, new Vector2(300f, 0f))));
            Run(0.1);

            Unit mine = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.StrashilkaMine && sim.Units[i].IsAlive) { mine = sim.Units[i]; break; }
            Assert.IsNotNull(mine);
            Assert.IsTrue(StrashilkaMineAbility.Of(mine).HasSquashPayload, "Mine carries Squash payload");
            Assert.IsFalse(sim.IsVisibleToTeam(mine, enemy.Team), "Armed MegaStrashilka stays hidden from enemies");

            // Snapshot round-trip preserves HasSquashPayload.
            var mineMirror = RoundTrip(sim);
            Assert.IsTrue(StrashilkaMineAbility.Of(mineMirror.GetUnit(mine.Id)).HasSquashPayload);

            // Move enemy onto the trap (within 300u).
            enemy.Position = new Vector2(420f, 0f);
            Run(0.2);

            Unit squash = null;
            Unit hunter = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive) continue;
                if (u.Loadout == Loadouts.Squash) squash = u;
                if (u.Loadout == Loadouts.StrashilkaHunter) hunter = u;
            }
            Assert.IsNotNull(hunter, "Strashilka hunter spawned on trigger");
            Assert.IsNotNull(squash, "Squash popped out of Strashilka chest on trigger");
            var sqAb = SquashAbility.Of(squash);
            Assert.IsTrue(sqAb.LaunchedFromChest, "Squash flagged as chest-launched");
            Assert.AreEqual(SquashStage.PreLaunch, sqAb.Stage, "Chest Squash skips idle/look straight into chest pop-out");

            // Snapshot round-trip preserves LaunchedFromChest.
            var sqMirror = RoundTrip(sim);
            Assert.IsTrue(SquashAbility.Of(sqMirror.GetUnit(squash.Id)).LaunchedFromChest);

            // Step through pop (0.30s) + rise (0.50s) + fall (0.28s) = 1.08s: Squash pancakes the stunned victim before Hunter arrives (2.5s)!
            float enemyHpBeforeSlam = enemy.Health;
            Run(1.2);
            Assert.Less(enemy.Health, enemyHpBeforeSlam - 400f, "Chest-launched Squash slams victim with LVL 2 damage");
            Assert.IsNotNull(SquashFlattenedModifier.Of(enemy), "Victim is pancaked by chest Squash");
        }

        [Test]
        public void MegaBlinkShroom_Teleports700WithInvis_AndLeavesDoomShroomAtDeparture()
        {
            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Shiro);
            var (enemy, _) = SpawnPair(1, new Vector2(120f, 0f), Loadouts.Zenitsu, Loadouts.Rin, hp: 5000f);

            Assert.IsTrue(sim.TryAddItem(hero, ItemId.BlinkDagger));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.DoomShroom));
            Assert.IsTrue(sim.CombineItemSlots(hero, 0, 1));
            Assert.AreEqual(ItemId.MegaBlinkShroom, hero.Inventory[0].Id);

            // Taking damage does not break MegaBlinkShroom.
            sim.ApplyDamage(enemy, hero, 80f);
            Assert.AreEqual(ItemId.MegaBlinkShroom, hero.Inventory[0].Id);

            // Cast toward (1200, 0) -> teleports to 700, 1s invis, leaves DoomShroom marker at (0, 0).
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0, new Vector2(1200f, 0f))));
            Assert.AreEqual(700f, hero.Position.X, 1f);
            Assert.IsTrue(hero.IsInvisible);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(ItemId.DoomShroom, sim.Projectiles[0].SourceItem);
            Assert.AreEqual(0f, sim.Projectiles[0].Position.X, 1f);

            float enemyStartHp = enemy.Health;
            Run(3.15);
            Assert.Less(enemy.Health, enemyStartHp - 800f, "Departure Doom Shroom detonates on enemy left behind");
            Assert.IsTrue(enemy.IsStunned);
        }

        [Test]
        public void MegaShadowGuard_Grants4sCircularGuardAndVanishStep_AndIsPermanent()
        {
            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Shiro);
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.GuardCharm));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.VanishStep));
            Assert.IsTrue(sim.CombineItemSlots(hero, 0, 1));
            Assert.AreEqual(ItemId.MegaShadowGuard, hero.Inventory[0].Id);
            Assert.AreEqual(0, hero.Inventory[0].Charges, "MegaShadowGuard is permanent");

            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0, new Vector2(450f, 0f))));
            Assert.AreEqual(ItemId.MegaShadowGuard, hero.Inventory[0].Id, "Permanent mega-item stays in inventory");
            Assert.AreEqual(ItemCatalog.MegaShadowGuardCooldown, hero.Inventory[0].CooldownRemaining, 0.1f);

            // Immediately has LVL 1 persistent 360-degree Defense AND VanishStepModifier fade!
            DefenseModifier def = null;
            for (int i = 0; i < hero.Modifiers.Count; i++)
                if (hero.Modifiers[i] is DefenseModifier d && d.Persistent) { def = d; break; }
            Assert.IsNotNull(def, "MegaShadowGuard grants persistent LVL 1 defense");
            Assert.AreEqual(ItemCatalog.MegaShadowGuardDefenseDuration, def.Remaining, 0.05f);
            Assert.IsNotNull(VanishStepModifier.Of(hero), "MegaShadowGuard starts Vanish Step fade");

            // After 1.1s fade -> hidden & teleported to 450u; after 3.15s -> visible again with ~0.85s guard still active!
            Run(1.1);
            Assert.IsTrue(hero.IsHiddenByItem);
            Assert.AreEqual(450f, hero.Position.X, 2f);
            Run(2.05);
            Assert.IsFalse(hero.IsHiddenByItem);
            bool stillGuarded = false;
            for (int i = 0; i < hero.Modifiers.Count; i++)
                if (hero.Modifiers[i] is DefenseModifier d && d.Persistent && d.Remaining > 0.2f) { stillGuarded = true; break; }
            Assert.IsTrue(stillGuarded, "Circular defense persists briefly after reappearing from Vanish Step");
        }

        [Test]
        public void Synthesis_WorksInBuyPhase_AndGatesStashToOwnBase()
        {
            var buySim = new Simulation();
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var hero = buySim.Spawn(0, s0, 2000f, 300f, Loadouts.Ikki);
            buySim.SpawnMaster(hero, Loadouts.Shiro);
            var enemy = buySim.Spawn(1, s1, 2000f, 300f, Loadouts.Zenitsu);
            buySim.SpawnMaster(enemy, Loadouts.Rin);
            buySim.StartMatch(s0, s1, startRoundImmediately: true, buyTime: 25f);

            Assert.IsTrue(buySim.Rounds.InBuyPhase);
            Assert.IsTrue(buySim.TryAddItem(hero, ItemId.BlinkDagger, preferMain: true));
            Assert.IsTrue(buySim.TryAddItem(hero, ItemId.DoomShroom, preferMain: false)); // stash slot 6
            Assert.IsTrue(buySim.CombineItemSlots(hero, 0, 6), "Can combine stash ingredient on own base during Buy Phase");
            Assert.AreEqual(ItemId.MegaBlinkShroom, hero.Inventory[0].Id);

            // Outside own base, stash ingredient is rejected with StashRequiresBase.
            hero.Position = Vector2.Zero;
            Assert.IsTrue(buySim.TryAddItem(hero, ItemId.GuardCharm, preferMain: true));
            Assert.IsTrue(buySim.TryAddItem(hero, ItemId.VanishStep, preferMain: false));
            Assert.IsFalse(buySim.TryFindSynthesisSlots(hero, ItemId.MegaShadowGuard, out _, out _, out var fail));
            Assert.AreEqual(ItemCombineFailReason.StashRequiresBase, fail);
        }
    }
}
