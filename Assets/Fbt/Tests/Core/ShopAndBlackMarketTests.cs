using System.IO;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class ShopAndBlackMarketTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";
        const string ItemRoot = "Assets/Data/Resources/npc/items/";
        const string VfxRoot = "Assets/Art/Vfx/Resources/vfx/";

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

        [Test]
        public void BaseShop_EnforcesZone_Gold_AndWardStacking()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.AreEqual(2500, ikki.Gold);
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver));
            Assert.AreEqual(1500, ikki.Gold);
            Assert.AreEqual(1, ikki.Inventory[0].Charges);

            // Second observer stacks into slot 0.
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver));
            Assert.AreEqual(500, ikki.Gold);
            Assert.AreEqual(2, ikki.Inventory[0].Charges);
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Cannot buy base-shop items away from base.
            ikki.Gold = 10000;
            sim.IssueMove(ikki, Vector2.Zero);
            Run(4.0);
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.GuardCharm));
        }

        [Test]
        public void PigBrick_And_PigBrickPoint_DealDamage_Stun_Knockback_AndShareCooldown()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(400f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.TryAddItem(ikki, ItemId.PigBrickPoint);

            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, 14f);
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 14f, "pig_brick and pig_brick_point share cooldown");

            float hpBefore = enemy.Health;
            Run(0.6);
            Assert.Less(enemy.Health, hpBefore);
            Assert.IsTrue(enemy.IsStunned);
            Assert.Greater(enemy.Position.X, 405f, "Pig brick knocks target back along flight direction");

            // Point variant flies as linear skillshot once cooldown expires.
            Run(15.2);
            float hpBefore2 = enemy.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1, enemy.Position)));
            Assert.AreEqual(5, ikki.Inventory[1].Charges);
            Run(0.6);
            Assert.Less(enemy.Health, hpBefore2);
        }

        [Test]
        public void GuardCharm_IsPersistent_CoexistsWithSkillDefense_AndDoesNotBreakOnPierce()
        {
            var (ikki, ilya) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            sim.TryAddItem(ikki, ItemId.GuardCharm);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));

            // LVL 1 attack blocked from any direction (360°).
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, Vector2.UnitX, Vector2.Zero, false, out _));
            // LVL 2 pierces, but persistent Guard Charm stays active and still blocks subsequent LVL 1 attacks!
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(ikki, 2, Vector2.UnitX, Vector2.Zero, false, out _));
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, Vector2.Zero, false, out _));

            // Regular skill defense coexists without replacing Guard Charm.
            sim.ApplyDefense(ikki, ikki, 2, 1f, 120f, ParryKind.None);
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 2, -Vector2.UnitX, Vector2.Zero, false, out _));
            // Piercing regular defense with LVL 3 removes regular defense, leaving persistent Guard Charm intact.
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(ikki, 3, -Vector2.UnitX, Vector2.Zero, false, out _));
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, Vector2.Zero, false, out _));

            // Under Ilyasviel blessing (+1 LVL), Guard Charm becomes LVL 2.
            Run(20.5);
            sim.ApplyModifier<IlyasvielBlessingModifier>(ikki, ilya, 10f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 2, Vector2.UnitX, Vector2.Zero, false, out _));
        }

        [Test]
        public void VanishStep_FadesThenHidesAndTeleports_AndIsInstantWithUpgradedIlyasviel()
        {
            var (ikki, ilya) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.VanishStep);

            // Base: 0.5s fade delay before hiding + 500u clamped teleport.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1000f, 0f))));
            Assert.IsFalse(ikki.IsHiddenByItem);
            Run(0.3);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Run(0.3);
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.IsFalse(ikki.IsTargetable);
            Assert.AreEqual(500f, ikki.Position.X, 1f);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ikki, 500f), "Hidden hero is invulnerable");

            Run(2.1);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Assert.IsTrue(ikki.IsTargetable);

            // Upgraded Ilyasviel: 0s hide delay -> immediate hide + teleport.
            ilya.MasterUpgraded = true;
            Run(30.5);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1000f, 0f))));
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.AreEqual(1000f, ikki.Position.X, 1f);
        }

        [Test]
        public void ReactionCharms_DispelAndTrigger_ShareCooldown_AndBlackMarketGuardBlocksStun()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            sim.TryAddItem(ikki, ItemId.TohsakaTokiomi);
            sim.TryAddItem(ikki, ItemId.Bat);
            sim.TryAddItem(ikki, ItemId.Kawarimi);

            // Activate Tohsaka Tokiomi -> all 3 reaction charms enter shared 20s cooldown.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 19f);
            Assert.Greater(ikki.Inventory[2].CooldownRemaining, 19f);

            // Damage <= 75 does not trigger.
            sim.ApplyDamage(enemy, ikki, 50f);
            Run(0.1);
            Assert.IsFalse(enemy.IsStunned);

            // Damage > 75 + stun triggers dispel + 350u enemy stun on next frame.
            sim.ApplyDamage(enemy, ikki, 100f);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Assert.IsTrue(ikki.IsStunned);
            Run(0.06);
            Assert.IsFalse(ikki.IsStunned, "Reaction charm basic dispel clears stun");
            Assert.IsTrue(enemy.IsStunned, "Tohsaka Tokiomi stuns enemies within 350u");

            // Bat with Black Market Guard blocks incoming stun on the hit frame so a cast survives, then teleports behind attacker.
            Run(21.0);
            Assert.IsTrue(sim.GiveBlackMarketLot(ikki, ItemId.BlackMarketGuard));
            Assert.IsTrue(ikki.HasBlackMarketGuard);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, enemy.Position))); // start casting Q
            Assert.IsNotNull(ikki.Casting);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1))); // immediate Bat during cast
            sim.ApplyDamage(enemy, ikki, 120f);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Assert.IsFalse(ikki.IsStunned, "Black Market Guard rejects the hit's stun before it interrupts cast");
            Run(0.06);
            Assert.AreEqual(enemy.Position.X + 100f, ikki.Position.X, 1f, "Bat teleports 100u behind attacker");

            // Kawarimi blinks 250..550u away.
            Run(21.0);
            var startPos = ikki.Position;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(2)));
            sim.ApplyDamage(enemy, ikki, 120f);
            Run(0.06);
            float blinked = Vector2.Distance(startPos, ikki.Position);
            Assert.GreaterOrEqual(blinked, 249f);
            Assert.LessOrEqual(blinked, 551f);
        }

        [Test]
        public void Wards_ProvideSentryTrueSight_AndCanBeDestroyedByEnemyMeleeAttacks()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.WardSentry);
            sim.TryAddItem(enemy, ItemId.WardObserver);

            // Make enemy invisible: invisible to team 0 until Sentry is planted.
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 10f);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, 0));

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(100f, 0f))));
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, 0), "Allied Sentry reveals invisible enemy within 1050u");

            // Enemy plants Observer Ward (2 HP) near Ikki; turning precedes planting.
            int obsSlot = enemy.FindItemSlot(ItemId.WardObserver);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(obsSlot, new Vector2(150f, 0f))));
            Assert.IsTrue(enemy.HasPendingItem, "Planting ward behind hero waits for turn");
            Run(0.2);
            Assert.IsFalse(enemy.HasPendingItem);
            Unit obsWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == 1) obsWard = sim.Units[i];
            Assert.IsNotNull(obsWard);
            Assert.AreEqual(2f, obsWard.Health);
            Assert.IsFalse(obsWard.IsTargetable, "Spell searches skip wards");

            Assert.IsTrue(sim.Apply(ikki, Order.AttackUnit(obsWard.Id, obsWard.Position)));
            Assert.AreEqual(1f, obsWard.Health);
            Run(0.7);
            Assert.IsFalse(obsWard.IsAlive, "Second melee strike destroys Observer Ward");
        }

        [Test]
        public void Wards_ExpireOnLifetimeEnd_AndDespawnAtRoundEnd()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(new Vector2(-400f, 0f), new Vector2(400f, 0f), startRoundImmediately: true, buyTime: 0f);
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardObserver));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardSentry));

            int obsSlot = ikki.FindItemSlot(ItemId.WardObserver);
            int senSlot = ikki.FindItemSlot(ItemId.WardSentry);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(obsSlot, ikki.Position + new Vector2(120f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(senSlot, ikki.Position + new Vector2(180f, 0f))));

            Unit obsWard = null, senWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Ward) continue;
                if (u.Loadout == Loadouts.WardObserver) obsWard = u;
                else if (u.Loadout == Loadouts.WardSentry) senWard = u;
            }
            Assert.IsNotNull(obsWard);
            Assert.IsNotNull(senWard);
            var obsMod = WardModifier.Of(obsWard);
            var senMod = WardModifier.Of(senWard);
            Assert.IsNotNull(obsMod);
            Assert.IsNotNull(senMod);

            float obsStart = obsMod.Remaining;
            Run(2.0);
            Assert.Less(obsMod.Remaining, obsStart - 1.5f, "Ward lifetime ticks down over time");
            Assert.IsTrue(obsWard.IsAlive);

            // End of round must immediately remove all wards and their modifiers.
            sim.EndRound(winner: 0, RoundEndReason.Forced);
            Assert.IsFalse(obsWard.IsAlive, "Observer Ward must despawn at round end");
            Assert.IsFalse(senWard.IsAlive, "Sentry Ward must despawn at round end");
            Assert.IsNull(WardModifier.Of(obsWard), "Observer Ward modifier must be cleared at round end");
            Assert.IsNull(WardModifier.Of(senWard), "Sentry Ward modifier must be cleared at round end");

            // Next round: re-planted ward expires cleanly when its lifetime finishes.
            sim.Step();
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardObserver));
            int obsSlot2 = ikki.FindItemSlot(ItemId.WardObserver);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(obsSlot2, ikki.Position + new Vector2(120f, 0f))));
            Assert.IsTrue(obsWard.IsAlive, "Dead ward slot is cleanly reused in next round");
            var reusedMod = WardModifier.Of(obsWard);
            Assert.IsNotNull(reusedMod);
            reusedMod.Remaining = 0.25f;
            Run(0.35);
            Assert.IsFalse(obsWard.IsAlive, "Ward must die automatically when WardModifier expires");
            Assert.IsNull(WardModifier.Of(obsWard));
        }

        [Test]
        public void FatePig_IsAlwaysLevel3_ExplodesOnChargeEnd_AndReflectsWithoutExplodingOnParry()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(1200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            // Even with +1 CombatLevel buff (Vespa Mang stack), Fate Pig stays strictly LVL 3.
            var mang = sim.ApplyModifier<MangModifier>(ikki, ikki, 20f);
            mang.Stacks = 1;
            Assert.AreEqual(1, ikki.CombatLevelBonus);
            sim.TryAddItem(ikki, ItemId.FatePig);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1200f, 0f))));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty, "Single-charge Fate Pig clears slot on launch");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(3, sim.Projectiles[0].Params.Level, "Fate Pig must always be LVL 3");
            float enemyHp = enemy.Health;
            Run(3.1);
            Assert.Less(enemy.Health, enemyHp, "Fate Pig explodes at 3s charge");
            Assert.IsTrue(enemy.IsStunned);

            // Parrying Fate Pig reflects it cleanly without exploding.
            var (parryEnemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.FatePig);
            sim.ApplyDefense(parryEnemy, parryEnemy, 3, 3f, 360f, ParryKind.Reflect);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(600f, 0f))));
            Run(0.6);
            Assert.AreEqual(parryEnemy.MaxHealth, parryEnemy.Health, 0.01f, "Parrying Fate Pig must NOT explode it");
            Assert.AreEqual(1, sim.Projectiles.Count, "Parried Fate Pig continues flying back");
            Assert.IsTrue(sim.Projectiles[0].Parried);
            Assert.Less(sim.Projectiles[0].Direction.X, 0f, "Parried Fate Pig reverses direction");
        }

        [Test]
        public void BlinkDagger_PurpleTier3000_Teleports800With1sInvis_ConsumesChargeWith15sCd_AndBreaksOnDamage()
        {
            Assert.AreEqual(3000, ItemCatalog.Cost(ItemId.BlinkDagger));
            Assert.AreEqual(15f, ItemCatalog.BlinkDaggerCooldown, 0.01f);
            Assert.AreEqual(800f, ItemCatalog.BlinkDaggerRange, 0.01f);
            Assert.AreEqual(1f, ItemCatalog.BlinkDaggerInvisDuration, 0.01f);
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.BlinkDagger));

            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(1500f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlinkDagger));
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlinkDagger));

            // Use first dagger toward (1200, 0) -> clamps to 800, grants 1s invis, consumes slot 0, puts slot 1 on 15s CD.
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0, new Vector2(1200f, 0f))));
            Assert.AreEqual(800f, hero.Position.X, 1f);
            Assert.IsTrue(hero.IsInvisible, "Blink Dagger grants 1s invisibility");
            Assert.IsTrue(hero.Inventory[0].IsEmpty, "Blink Dagger disappears after use");
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[1].Id);
            Assert.AreEqual(15f, hero.Inventory[1].CooldownRemaining, 0.1f, "Duplicate Blink Dagger receives 15s CD");

            Run(1.1);
            Assert.IsFalse(hero.IsInvisible, "Blink Dagger invis expires after 1s");

            // Taking damage breaks and removes Blink Dagger from main inventory (stash stays intact).
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.BlinkDagger, preferMain: false)); // stash slot 6
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[6].Id);
            sim.ApplyDamage(enemy, hero, 50f);
            Assert.IsTrue(hero.Inventory[1].IsEmpty, "Blink Dagger breaks and disappears on taking damage");
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[6].Id, "Stash Blink Dagger is untouched");
        }

        [Test]
        public void DanteClock_RevivesDeadHero_CancelsDefeat_AndCanBeStronglyDispelled()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (zen, _) = SpawnPair(0, s0, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            var (ikki, _) = SpawnPair(1, s1, Loadouts.Ikki, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var zd = ZenitsuD.Of(zen);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(0.5);
            Assert.AreEqual(3f, zd.StoredCharge, 0.05f);
            sim.ApplyDamage(ikki, zen, zen.Health - 1200f);
            sim.TryAddItem(zen, ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(0)));
            Assert.IsTrue(zen.RoundRevivePending);

            // Spend charge (cast Q) and die -> round defeat timer must NOT start because RoundRevivePending is true.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, s0 + new Vector2(500f, 0f))));
            Assert.AreEqual(0f, zd.StoredCharge, 0.05f);
            sim.ApplyDamage(ikki, zen, 5000f);
            Assert.IsFalse(zen.IsAlive);
            Assert.Less(sim.Rounds.DefeatRemaining0, 0f, "Dante Clock keeps team from starting defeat confirmation");

            // After 5 s, Zenitsu revives in place with 1200 HP and 3.0 charge.
            Run(5.1);
            Assert.IsTrue(zen.IsAlive);
            Assert.AreEqual(1200f, zen.Health, 1f);
            Assert.AreEqual(3f, zd.StoredCharge, 0.05f);
            Assert.IsFalse(zen.RoundRevivePending);

            // Strong buff dispel cancels Dante Clock without restoring HP.
            Run(30.5);
            sim.Heal(zen, 300f);
            Assert.AreEqual(1500f, zen.Health, 1f);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(0)));
            sim.ApplyDamage(ikki, zen, 500f);
            sim.Dispel(zen, strong: true, buffs: true, debuffs: false);
            Assert.IsNull(DanteClockModifier.Of(zen));
            Assert.IsFalse(zen.RoundRevivePending);
            Run(5.1);
            Assert.AreEqual(1000f, zen.Health, 1f, "Strongly dispelled Dante Clock restores nothing");
        }

        [Test]
        public void Strashilka_ArmsMine_StunsEnemy_AndSummonsHunterComboWithThrow()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(600f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.Strashilka);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(200f, 0f))));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty);

            // Enemy walks onto the chest mine.
            sim.IssueMove(enemy, new Vector2(220f, 0f));
            Run(1.5);
            Assert.IsTrue(enemy.IsStunned, "Mine stuns enemy for 4.5s");
            Assert.IsNotNull(RevokeModifier.Of(enemy), "Mine revokes seals");

            // Hunter spawns 1800u behind and reaches victim in ~2.5s, then runs 9-step combo + 2.72s throw.
            float hpBeforeCombo = enemy.Health;
            var triggerPos = enemy.Position;
            Run(5.5);
            Assert.Less(enemy.Health, hpBeforeCombo - 200f, "Hunter combo deals 7x35 + 75 magic damage");
            Assert.Greater(Vector2.Distance(enemy.Position, triggerPos), 100f, "Hunter throw knocks victim away");
        }

        [Test]
        public void BlackMarket_RollsAuction_BidsRefundOutbid_SettlesLots_AndSurvivesSnapshotRoundTrip()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (p0, m0) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (p1, m1) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var bm = sim.Rounds.BlackMarket;
            Assert.IsTrue(bm.Open);
            Assert.Greater(bm.Lots.Count, 0);
            Assert.LessOrEqual(bm.Lots.Count, BlackMarketState.MaxLots);
            Assert.AreEqual(BlackMarketState.AuctionDuration, bm.Remaining, 0.05f);

            // Unupgraded Kiritsugu cannot bid.
            p0.Gold = 10000;
            p1.Gold = 10000;
            int lotIdx = bm.Lots.Count - 1;
            int startPrice = bm.Lots[lotIdx].StartPrice;
            Assert.IsFalse(sim.PlaceBlackMarketBid(p0, lotIdx, startPrice));

            // Upgrade both Kiritsugus -> bidding works with 250g step and instant refund on outbid.
            m0.MasterUpgraded = true;
            m1.MasterUpgraded = true;
            Assert.IsTrue(sim.PlaceBlackMarketBid(p0, lotIdx, startPrice));
            Assert.AreEqual(10000 - startPrice, p0.Gold);
            Assert.AreEqual(p0.Id, bm.Lots[lotIdx].LeaderUnitId);

            // Non-step-aligned bid rejected.
            Assert.IsFalse(sim.PlaceBlackMarketBid(p1, lotIdx, startPrice + 100));

            // Outbid by p1 refunds p0 immediately.
            int nextBid = startPrice + BlackMarketState.BidStep;
            Assert.IsTrue(sim.PlaceBlackMarketBid(p1, lotIdx, nextBid));
            Assert.AreEqual(10000, p0.Gold);
            Assert.AreEqual(10000 - nextBid, p1.Gold);
            Assert.AreEqual(p1.Id, bm.Lots[lotIdx].LeaderUnitId);

            // Snapshot round-trip preserves Black Market state cleanly.
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.IsTrue(mirror.Rounds.BlackMarket.Open);
            Assert.AreEqual(bm.Lots.Count, mirror.Rounds.BlackMarket.Lots.Count);
            Assert.AreEqual(p1.Id, mirror.Rounds.BlackMarket.Lots[lotIdx].LeaderUnitId);
            Assert.AreEqual(nextBid, mirror.Rounds.BlackMarket.Lots[lotIdx].Price);

            // Auction expires after 30s -> winner receives item and lot marks sold.
            var wonItem = bm.Lots[lotIdx].Item;
            Run(30.2);
            Assert.IsFalse(bm.Open);
            Assert.IsTrue(bm.Lots[lotIdx].Sold);
            Assert.IsTrue(wonItem == ItemId.BlackMarketGuard ? p1.HasBlackMarketGuard : p1.HasItem(wonItem));
        }

        [Test]
        public void ItemVfx_AllPortedEffectsParseAndStepWithoutErrors()
        {
            string[] roots =
            {
                "particles/main/items/pig_brick/pig_brick.vpcf",
                "particles/main/items/fate_pig/pig_fate.vpcf",
                "particles/valve/techies/techies_land_mine_explode.vpcf",
                "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
                "particles/main/items/tohsaka_tokiomi/tohsaka_tokiomi.vpcf",
                "particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf",
                "particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf",
                "particles/main/items/dante_clock/shrine_recharge_timer.vpcf",
                "particles/main/items/strashilka/strashilka_bait.vpcf",
                "particles/valve/techies/techies_stasis_trap_explode.vpcf",
                "particles/main/vfx/vfx_hit_red.vpcf",
                "particles/main/items/strashilka/strashilka_realnostrashno.vpcf",
                "particles/main/emoji/bo_sinn.vpcf",
            };

            ParticleSystemDefinition Loader(string path)
            {
                string file = VfxRoot + path + ".txt";
                return File.Exists(file) ? new ParticleSystemDefinition(path, File.ReadAllText(file), Loader) : null;
            }

            foreach (var root in roots)
            {
                var def = Loader(root);
                Assert.IsNotNull(def, $"Missing vpcf {root}");
                var sys = new ParticleSystem(def, 42);
                sys.SetControlPointPosition(0, System.Numerics.Vector3.Zero);
                sys.SetControlPointPosition(1, new System.Numerics.Vector3(100f, 0f, 0f));
                sys.SetControlPointPosition(3, System.Numerics.Vector3.Zero);
                for (int i = 0; i < 10; i++) sys.Step(1f / 30f);
            }
        }

        [Test]
        public void IkkiMagicalDamage_And_PreResistanceReactionCharmThreshold()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Assert.Greater(zen.MagicResistance, 0f);

            // Ikki Q is Magical by default (reduced by MagicResistance), Pure with Yellow 2 BladeParry.
            float hp0 = zen.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.4);
            Assert.AreEqual(hp0 - ikki.Agility * 1.625f * (1f - zen.MagicResistance), zen.Health, 0.05f, "Ikki Q deals magical damage by default");
            Run(1.5); // Let Q's 1.25s stun expire before Zenitsu activates Tohsaka.

            // ReactionCharm threshold (300) checks pre-resistance damage: 350 raw magical -> 262.5 actual still triggers Tohsaka!
            sim.TryAddItem(zen, ItemId.TohsakaTokiomi);
            int tohsakaSlot = zen.FindItemSlot(ItemId.TohsakaTokiomi);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(tohsakaSlot, Vector2.Zero)));
            float hpBefore = zen.Health;
            float dealt = sim.ApplyMagicalDamage(ikki, zen, 350f);
            Assert.AreEqual(350f * (1f - zen.MagicResistance), dealt, 0.05f);
            Assert.Less(dealt, 300f, "Post-resistance damage is below 300");
            Assert.IsTrue(ReactionCharmModifier.Of(zen).Triggered, "Pre-resistance 350 >= 300 triggers ReactionCharm");
            Assert.AreEqual(hpBefore - dealt, zen.Health, 0.05f);
        }

        [Test]
        public void PigParticles_TrackVelocityAndFatePigGrowsWithChildren()
        {
            const string pigPath = "particles/main/items/fate_pig/pig_fate.vpcf";
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(pigPath);
            var fate = VfxClosureAuditHelper.GetDefinition(pigPath);
            Assert.IsEmpty(fate.Unsupported);
            Assert.IsTrue(fate.HasModelRenderer);
            Assert.IsFalse(fate.NeedsMainThreadStep);
            var sys = new ParticleSystem(fate, 7);
            var pos = new System.Numerics.Vector3(0f, 0f, 160f);
            var dir = System.Numerics.Vector3.UnitX;
            sys.SetControlPoint(0, ControlPoint.At(pos));
            sys.SetControlPoint(1, ControlPoint.At(pos + dir * 700f));
            sys.SetControlPoint(2, ControlPoint.At(new System.Numerics.Vector3(700f, 0f, 0f)));
            sys.SetControlPoint(3, ControlPoint.At(pos));
            for (int f = 0; f < 180; f++)
            {
                pos += dir * (700f / 60f);
                sys.SetControlPoint(1, ControlPoint.At(pos + dir * 700f));
                sys.SetControlPoint(3, ControlPoint.At(pos));
                sys.Step(1f / 60f);
            }
            Assert.AreEqual(1, sys.Particles.Count);
            Assert.AreEqual(2100f, sys.Particles.Vectors(Field.Position)[0].X, 5f);
            Assert.AreEqual(160f, sys.Particles.Vectors(Field.Position)[0].Z, 0.1f);
            Assert.Greater(sys.Particles.Floats(Field.Radius)[0], 2.5f);
            Assert.Less(sys.Particles.Vectors(Field.Color)[0].Y, 0.05f);
            Assert.AreEqual(2, sys.Children.Count);
            Assert.Greater(sys.Children[0].Particles.Count, 0);
            Assert.AreEqual(3, sys.Children[1].Particles.Count);
            Assert.AreEqual(2100f, sys.Children[1].ControlPoint(0).Position.X, 5f);

            // Diagonal NW flight with a rotated CP1 (regression: AttractToControlPoint must not invert pull on rotated CPs).
            var nw = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(-1f, 1f, 0f));
            var nwLeft = new System.Numerics.Vector3(-nw.Y, nw.X, 0f);
            var nwPos = new System.Numerics.Vector3(0f, 0f, 160f);
            var nwSys = new ParticleSystem(fate, 11);
            nwSys.SetControlPoint(0, ControlPoint.At(nwPos));
            nwSys.SetControlPoint(2, ControlPoint.At(new System.Numerics.Vector3(600f, 0f, 0f)));
            for (int f = 0; f < 60; f++)
            {
                nwPos += nw * (600f / 60f);
                nwSys.SetControlPoint(1, new ControlPoint { Position = nwPos + nw * 160f, Forward = nw, Left = nwLeft, Up = System.Numerics.Vector3.UnitZ });
                nwSys.SetControlPoint(3, ControlPoint.At(nwPos));
                nwSys.Step(1f / 60f);
            }
            var actualNw = nwSys.Particles.Vectors(Field.Position)[0];
            Assert.AreEqual(nwPos.X, actualNw.X, 15f);
            Assert.AreEqual(nwPos.Y, actualNw.Y, 15f);
        }

        [Test]
        public void TargetedItems_RequireTurningBeforeCast_CancelOnStunOrMove_AndRoundTripSnapshot()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(-400f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.TryAddItem(ikki, ItemId.GuardCharm);

            // Unit-target PigBrick behind hero queues a pending turn without firing or breaking invisibility.
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 2f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(0f, ikki.Inventory[0].CooldownRemaining);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.IsTrue(ikki.IsInvisible);

            Run(0.05);
            Assert.IsTrue(ikki.HasPendingItem, "Hero is still turning after 0.05s");
            Assert.AreEqual(0, sim.Projectiles.Count);

            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            var mIkki = mirror.GetUnit(ikki.Id);
            Assert.IsTrue(mIkki.HasPendingItem);
            Assert.AreEqual(0, mIkki.PendingItemSlot);
            Assert.AreEqual(ItemId.PigBrick, mIkki.PendingItemId);
            Assert.AreEqual(enemy.Id, mIkki.PendingItemTargetId);

            // Once turned within tolerance, PigBrick fires, consumes charge, starts cooldown, and breaks invisibility.
            Run(0.2);
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsFalse(ikki.IsInvisible);
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, 14f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Run(0.6);
            Assert.Less(enemy.Health, enemy.MaxHealth);
            Assert.IsTrue(enemy.IsStunned);

            // Immediate item (GuardCharm) still fires at once without clearing MoveTarget.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(500f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1)));
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsNotNull(ikki.MoveTarget);
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 19f);

            // Point-target item turn cancels cleanly on Move, Stop, or Stun without spending charges or cooldown.
            var sim2 = new Simulation();
            var h = sim2.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var e2 = sim2.Spawn(1, new Vector2(-400f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim2.TryAddItem(h, ItemId.PigBrickPoint);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            Assert.IsTrue(sim2.Apply(h, Order.Move(new Vector2(300f, 0f))));
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);
            Assert.AreEqual(0f, h.Inventory[0].CooldownRemaining);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            Assert.IsTrue(sim2.Apply(h, Order.Stop()));
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            sim2.ApplyModifier<StunModifier>(h, e2, 0.5f);
            sim2.Step();
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);
            Assert.AreEqual(0f, h.Inventory[0].CooldownRemaining);
        }

        [Test]
        public void VanishStep_FadeDelayInterruptedByStun_PaysCooldownAndDoesNotBlinkOrHide()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.VanishStep);

            // Start 0.5s fade delay, then stun at 0.2s -> fade is cancelled, hero never hides or blinks.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(500f, 0f))));
            Assert.IsNotNull(VanishStepModifier.Of(ikki));
            Run(0.2);
            Assert.IsNotNull(VanishStepModifier.Of(ikki));
            Assert.IsFalse(ikki.IsHiddenByItem);

            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(ikki, enemy, 0.4f));
            Assert.IsNull(VanishStepModifier.Of(ikki), "Stun cancels VanishStep fade immediately");
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, 28f);

            Run(0.6);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Assert.AreEqual(0f, ikki.Position.X, 0.01f);

            // Protection blocks the stun so VanishStep finishes fade normally.
            Run(30.5);
            sim.ApplyModifier<ProtectionModifier>(ikki, ikki, 5f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(500f, 0f))));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(ikki, enemy, 1f));
            Run(0.6);
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.AreEqual(500f, ikki.Position.X, 1f);
        }

        [Test]
        public void Consumables_MergePartialStacksOnSwapAndStashTransfer_PreservingCooldownAndFullStackSwap()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            ikki.inventory[0].Charges = 4;
            ikki.inventory[0].CooldownRemaining = 3f;
            ikki.inventory[0].RefundRemaining = 5f;
            ikki.inventory[1].Charges = 2;
            ikki.inventory[1].CooldownRemaining = 8f;
            ikki.inventory[1].RefundRemaining = 4f;

            // Partial stacks merge cleanly: 4 + 2 -> 6 and clears source slot, keeping max cooldown and clearing refund grace.
            Assert.IsTrue(sim.SwapItemSlots(ikki, 1, 0));
            Assert.AreEqual(ItemId.PigBrick, ikki.Inventory[0].Id);
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(8f, ikki.Inventory[0].CooldownRemaining, 0.01f);
            Assert.AreEqual(0f, ikki.Inventory[0].RefundRemaining);
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Overflow merge: 4 + 5 -> 6 + 3.
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            ikki.inventory[0].Charges = 4;
            ikki.inventory[1].Charges = 5;
            Assert.IsTrue(sim.SwapItemSlots(ikki, 0, 1));
            Assert.AreEqual(6, ikki.Inventory[1].Charges);
            Assert.AreEqual(3, ikki.Inventory[0].Charges);

            // Full stack + partial stack swaps instead of merging and keeps refund grace on the full stack.
            ikki.inventory[1].RefundRemaining = 9f;
            Assert.IsTrue(sim.SwapItemSlots(ikki, 1, 0));
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(9f, ikki.Inventory[0].RefundRemaining, 0.01f);
            Assert.AreEqual(3, ikki.Inventory[1].Charges);

            // Point variant merges with itself (3 + 2 -> 5), not with unit-target PigBrick.
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrickPoint)); // slot 2
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrickPoint)); // slot 3
            ikki.inventory[2].Charges = 3;
            ikki.inventory[3].Charges = 2;
            Assert.IsTrue(sim.SwapItemSlots(ikki, 2, 3));
            Assert.AreEqual(5, ikki.Inventory[3].Charges);
            Assert.IsTrue(ikki.Inventory[2].IsEmpty);

            Assert.IsTrue(sim.SwapItemSlots(ikki, 1, 3));
            Assert.AreEqual(ItemId.PigBrickPoint, ikki.Inventory[1].Id);
            Assert.AreEqual(ItemId.PigBrick, ikki.Inventory[3].Id);

            // Stash transfer merges partial stack into full main inventory.
            ikki.inventory[2] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[4] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[5] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[3].Charges = 2;
            ikki.inventory[ItemCatalog.MainSlotCount] = new ItemSlot { Id = ItemId.PigBrick, Charges = 3 };
            Assert.IsTrue(sim.TransferStashToInventory(ikki));
            Assert.AreEqual(5, ikki.Inventory[3].Charges);
            Assert.IsTrue(ikki.Inventory[ItemCatalog.MainSlotCount].IsEmpty);
        }

        [Test]
        public void PigBrick_OutOfRange_ChasesIntoRange_AndFiresAutomatically()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(900f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 5f);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.IsNotNull(ikki.MoveTarget);
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.IsTrue(ikki.IsInvisible, "Chasing with PigBrick must not break invisibility before firing");

            // Round-trip mid-chase through snapshot.
            Run(0.3);
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.AreEqual(0, sim.Projectiles.Count);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.IsTrue(mirror.GetUnit(ikki.Id).HasPendingItem);

            // Continue stepping until hero walks into PigBrick range and throws it.
            for (int i = 0; i < TestTime.Ticks(3f) && sim.Projectiles.Count == 0; i++) sim.Step();
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsFalse(ikki.IsInvisible);
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.LessOrEqual(Vector2.Distance(ikki.Position, enemy.Position), ItemCatalog.CastRange(ItemId.PigBrick) + 1f);
        }

        [Test]
        public void ReactionCharm_IgnoresBurnAndBleedDoT_StillTriggersOnNormalSkillHit()
        {
            var victim = sim.Spawn(0, Vector2.Zero, 3000f, 350f, Loadouts.Zenitsu);
            var lh = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 315f, Loadouts.LeiHeng);
            var vespa = sim.Spawn(1, new Vector2(-180f, 0f), 3000f, 330f, Loadouts.Vespa);
            Simulation.Face(lh, -Vector2.UnitX, instant: true);

            // Apply Lei Heng Burn (> 75 per 0.5 s tick) and Vespa Bleed (> 75 on skill cast).
            LeiHengD.Of(lh).ApplyBurn(sim, lh, victim, stacks: 20);
            LeiHengBurnModifier.Of(victim).DpsPerStack = 12f; // 120 raw / 90 post-MR per 0.5 s tick
            VespaD.ApplyBleed(sim, vespa, victim, stacks: 10); // 140 raw / 105 post-MR on skill cast

            sim.TryAddItem(victim, ItemId.TohsakaTokiomi);
            Assert.IsTrue(sim.Apply(victim, Order.UseItem(0)));
            var charm = ReactionCharmModifier.Of(victim);
            Assert.IsNotNull(charm);

            // 1. Burn DoT tick (> 75 damage) must NOT pop ReactionCharm.
            float hpBeforeBurn = victim.Health;
            Run(0.55);
            Assert.Less(victim.Health, hpBeforeBurn - 75f, "Burn DoT tick must deal > 75 damage");
            Assert.IsFalse(charm.Triggered, "Burn DoT must not trigger ReactionCharm");
            Assert.IsFalse(lh.IsStunned);

            // 2. Vespa Bleed DoT on skill cast (> 75 damage) must NOT pop ReactionCharm.
            float hpBeforeBleed = victim.Health;
            Assert.IsTrue(sim.Apply(victim, Order.Cast(0, new Vector2(0f, 500f))));
            Assert.Less(victim.Health, hpBeforeBleed - 75f, "Vespa Bleed DoT must deal > 75 damage");
            Assert.IsFalse(charm.Triggered, "Vespa Bleed DoT must not trigger ReactionCharm");
            Run(0.06);
            Assert.IsFalse(lh.IsStunned || vespa.IsStunned);

            // 3. Normal > 75 skill hit (close-range Lei Heng Q) still pops the same ReactionCharm.
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, victim.Position)));
            Run(0.28);
            Assert.IsTrue(charm.Triggered, "Normal > 75 skill hit must still trigger ReactionCharm");
            Assert.IsTrue(lh.IsStunned, "Popped Tohsaka Tokiomi must stun the attacking hero");
        }

        [Test]
        public void TeterivBeer_StacksUnbounded_Heals400Over5s_BreaksOnDamage_Cooldown20s_AndRoundTrips()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 2000f);
            var (enemy, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.AreEqual(500, ItemCatalog.Cost(ItemId.TeterivBeer));
            ikki.Gold = 500 * 120;
            for (int i = 0; i < 120; i++) Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.TeterivBeer));
            Assert.AreEqual(0, ikki.Gold);
            Assert.AreEqual(ItemId.TeterivBeer, ikki.Inventory[0].Id);
            Assert.AreEqual(120, ikki.Inventory[0].Charges, "Teteriv Beer stacks past 99 in one slot");
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Drop HP to 1000, drink while moving -> immediate (keeps move target), consumes 1 charge, 20s CD, heals exact 400 HP in 5s.
            sim.ApplyDamage(enemy, ikki, 1000f);
            Assert.AreEqual(1000f, ikki.Health, 0.01f);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(s0 + new Vector2(300f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(119, ikki.Inventory[0].Charges);
            Assert.AreEqual(20f, ikki.Inventory[0].CooldownRemaining, 0.05f);
            Assert.IsNotNull(ikki.MoveTarget, "Immediate consumable must not cancel move order");
            Assert.IsNotNull(TeterivBeerModifier.Of(ikki));

            // Snapshot mid-heal preserves >99 stack count and active modifier bit-for-bit.
            Run(2.5);
            Assert.AreEqual(1200f, ikki.Health, 2f);
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(119, mirror.GetUnit(ikki.Id).Inventory[0].Charges);
            Assert.IsNotNull(TeterivBeerModifier.Of(mirror.GetUnit(ikki.Id)));

            Run(2.6);
            Assert.IsNull(TeterivBeerModifier.Of(ikki));
            Assert.AreEqual(1400f, ikki.Health, 0.1f, "Full 5s duration restores exactly 400 HP");

            // Wait out 20s CD, activate again, verify invulnerable 0-damage hit keeps buff, real damage breaks it immediately.
            Run(15.5);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(118, ikki.Inventory[0].Charges);
            Run(1.0);
            Assert.AreEqual(1480f, ikki.Health, 2f);
            sim.ApplyModifier<ProtectionModifier>(ikki, ikki, 0.2f);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ikki, 100f));
            Assert.IsNotNull(TeterivBeerModifier.Of(ikki), "0-damage invulnerable hit must not cancel heal");
            Run(0.25);

            sim.ApplyDamage(enemy, ikki, 50f);
            Assert.IsNull(TeterivBeerModifier.Of(ikki), "Taking damage cancels Teteriv Beer heal immediately");
            float hpAfterBreak = ikki.Health;
            Run(3.0);
            Assert.AreEqual(hpAfterBreak, ikki.Health, 0.01f);

            // Using last charge clears the slot cleanly.
            ikki.inventory[0].Charges = 1;
            ikki.inventory[0].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty);
        }
    }
}
