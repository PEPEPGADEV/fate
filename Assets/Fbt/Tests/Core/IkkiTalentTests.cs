using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed partial class IkkiTalentTests
    {
        Simulation sim;
        Unit ikki, enemy;

        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 4000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 300f, Loadouts.Ikki);
        }

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }

        void Unlock(Unit hero, int nodeIndex)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(hero, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(hero, nodeIndex));
        }

        static byte[] Snapshot(Simulation world)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) world.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation world, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) world.ReadState(r);
        }

        [Test]
        public void IkkiTree_AllowsAllYellowsAndEnforcesSingleRed()
        {
            Assert.AreSame(TalentCatalog.IkkiTree, TalentCatalog.TreeForHero(Loadouts.Ikki));
            Unlock(ikki, IkkiTalents.PhantomStrike);
            Unlock(ikki, IkkiTalents.BladeParry);
            Unlock(ikki, IkkiTalents.ShuraMastery);
            Unlock(ikki, IkkiTalents.BookMastery);
            Unlock(ikki, IkkiTalents.EternalShura);
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Ikki, ikki.TalentMask, IkkiTalents.CursedShura));
            Assert.IsFalse(sim.UnlockTalent(ikki, IkkiTalents.CursedShura));
        }

        [Test]
        public void Red1_BurningShura_MustBeCast_IsPermanent_EndsOnLethalBurn_AndAddsLostHpDamage()
        {
            var f = IkkiF.Of(ikki);
            var q = (IkkiQ)ikki.Abilities[0];
            var ff = IkkiFF.Of(ikki);
            Assert.IsFalse(f.IsPassiveFor(ikki));
            Assert.IsNull(CombatBoostModifier.Of(ikki));

            Unlock(ikki, IkkiTalents.EternalShura);
            Assert.IsFalse(f.IsPassiveFor(ikki), "Burning Shura must be activated manually via F.");
            Assert.IsNull(CombatBoostModifier.Of(ikki), "Unlocking Burning Shura must not auto-activate Shura.");

            // Must be cast manually (1.5 s stance), then stays permanent.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.IsTrue(boost.IsEternal);
            Assert.IsTrue(boost.IsPermanent);
            Assert.AreEqual(550f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(80f, ikki.Agility, 1e-3f);

            // Stacking HP burn ramps every second: stacks 1+2+3 = 6 * 0.1% = 0.6% MaxHP lost (12 HP of 2000),
            // and empowers Ikki each second (+0.25 all stats, +3 MS, +0.2% dash speed/s; -0.05 s cast time per 10 s).
            float startHp = ikki.Health;
            float baseStr = ikki.Strength;
            float baseAgi = ikki.Agility;
            float baseInt = ikki.Intelligence;
            Run(3.05);
            Assert.AreEqual(3, boost.BurnStacks);
            float expectedBurn3 = ikki.MaxHealth * (1 + 2 + 3) * IkkiTalents.BurningShuraHpBurnPctPerStack;
            Assert.AreEqual(startHp - expectedBurn3, ikki.Health, 0.5f, "Burning Shura must stack HP burn every second.");
            Assert.AreEqual(baseStr + 3f * IkkiTalents.BurningShuraStatsGainPerStack, ikki.Strength, 1e-3f);
            Assert.AreEqual(baseAgi + 3f * IkkiTalents.BurningShuraStatsGainPerStack, ikki.Agility, 1e-3f);
            Assert.AreEqual(baseInt + 3f * IkkiTalents.BurningShuraStatsGainPerStack, ikki.Intelligence, 1e-3f);
            Assert.AreEqual(550f + 9f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(1.006f, ikki.DashSpeedMultiplier, 1e-4f);

            // Burning Shura IS affected by enemy move-speed slows (only Cursed Shura ignores them).
            var burnSlow = sim.ApplyModifier<HeiDaggerWireSlowModifier>(ikki, enemy, 0.5f);
            burnSlow.SlowPercent = 50f;
            Assert.AreEqual((550f + 9f) * 0.5f, ikki.CurrentMoveSpeed, 1e-2f, "Burning Shura must be affected by enemy move-speed slows");
            sim.Dispel(ikki, strong: true, buffs: false, debuffs: true);
            Assert.AreEqual(550f + 9f, ikki.CurrentMoveSpeed, 1e-3f);

            // Snapshot round-trips BurnStacks cleanly.
            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(3, CombatBoostModifier.Of(mirror.GetUnit(ikki.Id)).BurnStacks);

            // Resists strong buff dispel and survives F-F.
            sim.Dispel(ikki, strong: true, buffs: true, debuffs: false);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));

            // Bonus lost-HP damage (+5% missing HP) applies to skills (Q & F-F).
            IkkiD.Of(enemy).Radius = 0f;
            ikki.Health = ikki.MaxHealth - 1000f; // 1000 missing HP -> +50 raw bonus
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(120f, 0f);
            enemy.Health = 5000f;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            float agiAtQ = ikki.Agility;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, enemy.Position)));
            Run(q.CastTimeFor(ikki) + 0.05);
            float expectedQ = (agiAtQ * q.DamageMultiplier + 1000f * IkkiTalents.BurningShuraLostHealthDamagePct / 100f) * (1f - enemy.MagicResistance);
            Assert.AreEqual(5000f - expectedQ, enemy.Health, 6.0f, "Burning Shura must add +5% missing HP damage to Q.");

            // At 10+ burn stacks, non-combo cast times shrink by -0.05 s per 10 stacks while G stays 5.0 s.
            boost.BurnStacks = 10;
            Assert.AreEqual(q.BoostedCastTime - 0.05f, q.CastTimeFor(ikki), 1e-4f);
            Assert.AreEqual(IkkiCombo.Of(ikki).CastTime, IkkiCombo.Of(ikki).CastTimeFor(ikki), 1e-4f);
            boost.BurnStacks = 3;

            // With Yellow 3, completing F-F does NOT remove Burning Shura and also gets +10% missing HP pure damage.
            Unlock(ikki, IkkiTalents.ShuraMastery);
            Assert.IsInstanceOf<IkkiFF>(sim.ActiveForm(ikki, 4));
            ikki.Health = ikki.MaxHealth - 1000f;
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(500f, 0f);
            enemy.Health = 5000f;
            float agiAtFF = ikki.Agility;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, new Vector2(1000f, 0f))));
            Run(1.60);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki), "Burning Shura stays active after F-F.");
            Assert.Less(enemy.Health, 5000f - (agiAtFF * ff.DamageMultiplier + 1000f * (ff.LostHealthPercent + IkkiTalents.BurningShuraLostHealthDamagePct) / 100f) + 15f);

            // With Burning Shura, G (IkkiCombo) does NOT disable healing and does NOT apply extra G HP drain.
            Run(0.5);
            var combo = IkkiCombo.Of(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero)));
            Run(combo.CastTimeFor(ikki) + 0.05);
            var timeSlow = IkkiComboTimeSlowModifier.Of(ikki);
            Assert.IsNotNull(timeSlow);
            Assert.IsFalse(timeSlow.DrainsHealth, "Burning Shura must disable G's own 1.5%/s HP drain.");
            Assert.IsFalse(ikki.HealingDisabled, "Burning Shura must let G allow healing.");
            ikki.Health = 1000f;
            float healed = sim.Heal(ikki, 400f);
            Assert.AreEqual(400f, healed, 1e-2f, "Ikki must be healable during G under Burning Shura.");

            // Verify only Burning Shura's own burn ticks over 1 s of G (no additional 1.5% MaxHP G drain).
            int stacksBeforeGStep = boost.BurnStacks;
            float hpBeforeGStep = ikki.Health;
            Run(1.05);
            int stacksAfterGStep = boost.BurnStacks;
            float expectedBurnOnly = 0f;
            for (int s = stacksBeforeGStep + 1; s <= stacksAfterGStep; s++)
                expectedBurnOnly += ikki.MaxHealth * s * IkkiTalents.BurningShuraHpBurnPctPerStack;
            Assert.AreEqual(hpBeforeGStep - expectedBurnOnly, ikki.Health, 1.5f,
                "G must not apply its own 1.5%/s HP drain on top of Burning Shura.");

            // When a burn tick would kill Ikki, Burning Shura ends instead of killing him, leaving 1 HP.
            ikki.Health = 10f;
            Run(3.1);
            Assert.IsTrue(ikki.IsAlive, "Burning Shura burn tick must not kill Ikki.");
            Assert.AreEqual(1f, ikki.Health, 1e-3f, "Lethal burn tick must leave Ikki at 1 HP.");
            Assert.IsNull(CombatBoostModifier.Of(ikki), "Burning Shura must end when a burn tick would kill Ikki.");
            Assert.AreEqual(65f, ikki.Agility, 1e-3f, "Ikki's stats must return to base after Burning Shura ends.");

            // Subsequent ticks do not drain health once Burning Shura has ended.
            Run(2.1);
            Assert.IsTrue(ikki.IsAlive);
            Assert.AreEqual(1f, ikki.Health, 1e-3f);

            // Sub-1 HP edge case: ending Burning Shura must not heal Ikki up to 1 HP.
            f.CooldownRemaining = 0f;
            f.Used = false;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            ikki.Health = 0.5f;
            Run(1.05);
            Assert.IsTrue(ikki.IsAlive);
            Assert.AreEqual(0.5f, ikki.Health, 1e-3f, "Lethal burn expiry must not heal sub-1 HP up to 1.");
            Assert.IsNull(CombatBoostModifier.Of(ikki));
        }

        [Test]
        public void RightClickToggle_MakesQ_W_T_AndBookQ_AimedAtClickPoint_IndependentlyOfEternalShura()
        {
            var q = (IkkiQ)ikki.Abilities[0];
            var w = (IkkiW)ikki.Abilities[1];
            var t = IkkiT.Of(ikki);
            var bookQ = IkkiR.Of(ikki).Dashes[0];

            Assert.IsFalse(q.AimOnHudClickFor(ikki));
            Assert.IsFalse(w.AimOnHudClickFor(ikki));
            Assert.IsFalse(t.AimOnHudClickFor(ikki));
            Assert.IsFalse(bookQ.AimOnHudClickFor(ikki));

            // EternalShura alone no longer enables cursor-aiming.
            Unlock(ikki, IkkiTalents.EternalShura);
            Assert.IsFalse(q.AimOnHudClickFor(ikki));
            Assert.IsFalse(w.AimOnHudClickFor(ikki));
            Assert.IsFalse(t.AimOnHudClickFor(ikki));
            Assert.IsFalse(bookQ.AimOnHudClickFor(ikki));

            // Right-clicking Q, W, T (book closed) and Book Q (book open) toggles each independently.
            Assert.IsTrue(sim.ToggleAbilityMode(ikki, 0));
            Assert.IsTrue(sim.ToggleAbilityMode(ikki, 1));
            Assert.IsTrue(sim.ToggleAbilityMode(ikki, 10));
            Assert.IsTrue(q.AimOnHudClickFor(ikki) && q.IsToggleOn(ikki));
            Assert.IsTrue(w.AimOnHudClickFor(ikki) && w.IsToggleOn(ikki));
            Assert.IsTrue(t.AimOnHudClickFor(ikki) && t.IsToggleOn(ikki));
            Assert.IsFalse(bookQ.AimOnHudClickFor(ikki));

            // Q faces click point (+Y) instead of current facing (+X).
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(0f, 500f))));
            Assert.Greater(Vector2.Dot(ikki.Facing, Vector2.UnitY), 0.99f);
            sim.CancelCast(ikki, startCooldown: false);

            // W faces click point (-Y).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, new Vector2(0f, -500f))));
            Assert.Greater(Vector2.Dot(ikki.Facing, -Vector2.UnitY), 0.99f);
            sim.CancelCast(ikki, startCooldown: false);

            // T faces click point (-X).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, new Vector2(-500f, 0f))));
            Assert.Greater(Vector2.Dot(ikki.Facing, -Vector2.UnitX), 0.99f);
            sim.CancelCast(ikki, startCooldown: false);

            // Open Book, toggle Book Q via slot 0, and dash toward click point (+Y).
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.ToggleAbilityMode(ikki, 0));
            Assert.IsTrue(bookQ.AimOnHudClickFor(ikki) && bookQ.IsToggleOn(ikki));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(0f, 600f))));
            Assert.Greater(Vector2.Dot(ikki.Facing, Vector2.UnitY), 0.99f);
            Assert.IsNotNull(ikki.Dash);
            Assert.Greater(ikki.Dash.Destination.Y, 100f);
        }

        [Test]
        public void Red2_CursedShura_MustBeCastManually_IsPermanent_NoHpDrain_NoExtraLvl_StatDrainDebuff()
        {
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            sim.StartMatch(s0, s1, Vector2.Zero, startRoundImmediately: true, buyTime: 2f);
            Unlock(ikki, IkkiTalents.CursedShura);

            // End round 1 and enter round 2 with 2 s buy phase: Cursed Shura must NOT auto-cast!
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsNull(ikki.Casting);

            Run(2.05);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.IsNull(ikki.Casting, "Cursed Shura must NOT auto-cast at round start.");
            Assert.IsNull(CombatBoostModifier.Of(ikki));

            // Cast F manually (full 1.5 s cast before Shura is active; interruptible like normal F).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Assert.AreSame(IkkiF.Of(ikki), ikki.Casting);
            Assert.AreEqual(IkkiF.StanceTime, ikki.CastRemaining, 1e-4f);

            // After 1.5 s cast completes: permanent Cursed Shura active with +30 all stats, 700 MS,
            // -0.1 s cast times (with matching anim rate scale), NO extra +1 LVL, NO HP burn,
            // and stacking -1 all stats / -3 MS / -0.2% dash speed per second debuff.
            Run(IkkiF.StanceTime + 0.05);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.IsTrue(boost.IsCursed);
            Assert.IsTrue(boost.IsPermanent);
            Assert.AreEqual(0, boost.CombatLevelBonus, "Cursed Shura must NOT add extra +1 LVL.");
            Assert.AreEqual(700f, ikki.CurrentMoveSpeed, 1e-3f);
            // Cursed Shura (Red 2) ignores enemy move-speed slows.
            var cursedSlow = sim.ApplyModifier<HeiDaggerWireSlowModifier>(ikki, enemy, 0.5f);
            cursedSlow.SlowPercent = 50f;
            Assert.AreEqual(700f, ikki.CurrentMoveSpeed, 1e-3f, "Cursed Shura must ignore enemy move-speed slows");
            sim.Dispel(ikki, strong: true, buffs: false, debuffs: true);
            Assert.IsFalse(ikki.HealingDisabled, "Cursed Shura must not disable healing");
            Assert.AreEqual(ikki.BaseStrength + 30f, ikki.Strength, 1e-3f);
            Assert.AreEqual(ikki.BaseAgility + 15f + 30f, ikki.Agility, 1e-3f);
            Assert.AreEqual(ikki.BaseIntelligence + 30f, ikki.Intelligence, 1e-3f);

            // All non-zero cast times are reduced by 0.1 s while active and scale animation rate proportionally.
            Assert.AreEqual(0.14f, ikki.Abilities[0].CastTimeFor(ikki), 1e-4f);
            Assert.AreEqual(0.24f / 0.14f, ikki.Abilities[0].CastAnimationRateScale(ikki), 1e-3f);
            Assert.AreEqual(0.30f, ikki.Abilities[1].CastTimeFor(ikki), 1e-4f);
            Assert.AreEqual(0.40f / 0.30f, ikki.Abilities[1].CastAnimationRateScale(ikki), 1e-3f);
            Assert.AreEqual(0.08f, ikki.Abilities[3].CastTimeFor(ikki), 1e-4f);
            Assert.AreEqual(0.18f / 0.08f, ikki.Abilities[3].CastAnimationRateScale(ikki), 1e-3f);
            Assert.AreEqual(1.10f, IkkiT.Of(ikki).CastTimeFor(ikki), 1e-4f);
            Assert.AreEqual(1.20f / 1.10f, IkkiT.Of(ikki).CastAnimationRateScale(ikki), 1e-3f);
            Assert.AreEqual(4.90f, IkkiCombo.Of(ikki).CastTimeFor(ikki), 1e-4f);

            float hpBefore = ikki.Health;
            float strBefore = ikki.Strength;
            float agiBefore = ikki.Agility;
            float intBefore = ikki.Intelligence;

            Run(3.05);
            Assert.AreEqual(hpBefore, ikki.Health, 1e-3f, "Cursed Shura must NOT drain HP.");
            var drain = IkkiShuraDrainModifier.Of(ikki);
            Assert.IsNotNull(drain);
            Assert.AreEqual(3, drain.Stacks);
            Assert.AreEqual(strBefore - 3f, ikki.Strength, 1e-3f);
            Assert.AreEqual(agiBefore - 3f, ikki.Agility, 1e-3f);
            Assert.AreEqual(intBefore - 3f, ikki.Intelligence, 1e-3f);
            Assert.AreEqual(700f - 9f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.994f, ikki.DashSpeedMultiplier, 1e-4f);

            // Snapshot round-trips Cursed Shura and drain debuff.
            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(3, IkkiShuraDrainModifier.Of(mirror.GetUnit(ikki.Id)).Stacks);

            // Stat & speed drain is undispellable (both basic and strong dispels); Cursed Shura itself is not dispelled.
            sim.Dispel(ikki, strong: false, buffs: false, debuffs: true);
            sim.Dispel(ikki, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(IkkiShuraDrainModifier.Of(ikki));
            Assert.AreEqual(3, IkkiShuraDrainModifier.Of(ikki).Stacks);
            Assert.AreEqual(strBefore - 3f, ikki.Strength, 1e-3f);
            Assert.AreEqual(700f - 9f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.994f, ikki.DashSpeedMultiplier, 1e-4f);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));

            // Lasts past normal 30 s Shura duration until round end.
            Run(32.0);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));

            // Activating G (IkkiCombo) halves accumulated IkkiShuraDrainModifier stacks (while keeping 65% slow cap).
            var combo = IkkiCombo.Of(ikki);
            Assert.IsTrue(sim.GiveHeroRelic(ikki));
            var drainBeforeG = IkkiShuraDrainModifier.Of(ikki);
            Assert.IsNotNull(drainBeforeG);
            drainBeforeG.Stacks = 20;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero)));
            Run(combo.CastTimeFor(ikki) + 0.05);
            Assert.IsNotNull(IkkiComboTimeSlowModifier.Of(ikki));
            // During the 4.9 s cast, 4 or 5 stacks accumulate (24 or 25), then Execute halves them -> 12.
            Assert.That(IkkiShuraDrainModifier.Of(ikki).Stacks, Is.InRange(11, 13),
                "Activating G under Cursed Shura must halve accumulated exhaustion stacks.");
        }

        [Test]
        public void Red2_CursedShura_DoesNotAddExtraCombatOrDefenseLevel()
        {
            IkkiD.Of(enemy).Radius = 0f;
            enemy.Position = new Vector2(5000f, 0f);
            var q = (IkkiQ)ikki.Abilities[0];
            var w = (IkkiW)ikki.Abilities[1];
            var ee = (IkkiEE)ikki.Abilities[3];
            var book = IkkiR.Of(ikki);
            var bookW = book.Dashes[1];
            var t = IkkiT.Of(ikki);
            var ff = IkkiFF.Of(ikki);

            // Normal Shura: +1 LVL on Q/W/E2/R-W/T (LVL 2), F-F stays LVL 3.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.AreEqual(0, ikki.CombatLevelBonus);
            Assert.AreEqual(2, q.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, w.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, ee.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, bookW.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, t.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, ff.EffectiveCombatLevel(ikki));

            // Unlock Cursed Shura: NO extra +1 LVL (keeps base Shura +1 only; F-F stays LVL 3).
            Unlock(ikki, IkkiTalents.CursedShura);
            Unlock(ikki, IkkiTalents.ShuraMastery);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.AreEqual(0, boost.CombatLevelBonus);
            Assert.AreEqual(0, boost.DefenseLevelBonus);
            Assert.AreEqual(0, ikki.CombatLevelBonus);
            Assert.AreEqual(0, ikki.DefenseLevelBonus);
            Assert.AreEqual(2, q.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, w.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, ee.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, bookW.EffectiveCombatLevel(ikki));
            Assert.AreEqual(2, t.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, ff.EffectiveCombatLevel(ikki));
        }

        [Test]
        public void Red2_CursedShuraDrain_IncreasesNonZeroNonComboCastTimesBy0025Per10s_AndKeepsAnimTimingSynced()
        {
            Unlock(ikki, IkkiTalents.CursedShura);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            Assert.IsNull(IkkiShuraDrainModifier.Of(ikki));

            var q = (IkkiQ)ikki.Abilities[0];
            var w = (IkkiW)ikki.Abilities[1];
            var e = (IkkiE)ikki.Abilities[2];
            var ee = (IkkiEE)ikki.Abilities[3];
            var f = IkkiF.Of(ikki);
            var r = IkkiR.Of(ikki);
            var d = IkkiD.Of(ikki);
            var t = IkkiT.Of(ikki);
            var ff = IkkiFF.Of(ikki);
            var g = IkkiCombo.Of(ikki);

            var scaled = new (Ability ability, float baseCast)[]
            {
                (q, q.BoostedCastTime),         // 0.24 s
                (w, w.CastTime),                // 0.40 s
                (ee, IkkiEE.BoostedStrikeTime), // 0.18 s
                (f, f.CastTime),                // 1.50 s
                (t, t.CastTime),                // 1.20 s
            };
            var instant = new Ability[] { e, d, r, ff, r.Dashes[0], r.Dashes[1], r.Dashes[2] };

            void AssertCastTimes(float expectedDelta)
            {
                foreach (var (ability, baseCast) in scaled)
                {
                    float actual = ability.CastTimeFor(ikki);
                    float scale = ability.CastAnimationRateScale(ikki);
                    Assert.AreEqual(baseCast + expectedDelta, actual, 1e-4f, ability.GetType().Name);
                    Assert.AreEqual(baseCast / actual, scale, 1e-3f, ability.GetType().Name);
                    Assert.AreEqual(baseCast, scale * actual, 1e-4f, ability.GetType().Name);
                }
                foreach (var ability in instant)
                {
                    Assert.AreEqual(0f, ability.CastTimeFor(ikki), 1e-6f, ability.GetType().Name);
                    Assert.AreEqual(1f, ability.CastAnimationRateScale(ikki), 1e-6f, ability.GetType().Name);
                }
                Assert.AreEqual(4.90f, g.CastTimeFor(ikki), 1e-4f, "Combo (G) stays unaffected by drain penalty");
                Assert.AreEqual(5.00f / 4.90f, g.CastAnimationRateScale(ikki), 1e-3f);
            }

            // Stacks = 0: -0.10 s net
            AssertCastTimes(-0.10f);

            // Step into first real drain stack, then verify step boundaries at 9, 10, 20, 40, and 80 stacks.
            Run(1.05);
            var drain = IkkiShuraDrainModifier.Of(ikki);
            Assert.IsNotNull(drain);
            Assert.AreEqual(1, drain.Stacks);
            Assert.AreEqual(0f, drain.CastTimePenalty, 1e-6f);

            drain.Stacks = 9;
            Assert.AreEqual(0f, drain.CastTimePenalty, 1e-6f);
            AssertCastTimes(-0.10f);

            drain.Stacks = 10;
            Assert.AreEqual(0.05f, drain.CastTimePenalty, 1e-6f);
            AssertCastTimes(-0.05f);

            drain.Stacks = 20;
            Assert.AreEqual(0.10f, drain.CastTimePenalty, 1e-6f);
            AssertCastTimes(0.00f);

            drain.Stacks = 40;
            Assert.AreEqual(0.20f, drain.CastTimePenalty, 1e-6f);
            AssertCastTimes(+0.10f);

            drain.Stacks = 80;
            Assert.AreEqual(0.40f, drain.CastTimePenalty, 1e-6f);
            AssertCastTimes(+0.30f);

            // Casting Q at 80 stacks starts with the penalized 0.54 s cast time.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(0.54f, ikki.CastRemaining, 1e-4f);
        }

        [Test]
        public void Red2_CursedShuraDrain_SlowsAllDashesBy01PctPerSecond_PreservingDistance()
        {
            enemy.Position = new Vector2(5000f, 0f);
            Unlock(ikki, IkkiTalents.CursedShura);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.AreEqual(1f, ikki.DashSpeedMultiplier, 1e-5f);

            // Baseline Book R->Q dash (550u at 1250 u/s -> ~0.44 s = ~27 ticks).
            var book = IkkiR.Of(ikki);
            int rSlot = ikki.abilities.IndexOf(book);
            int rqSlot = ikki.abilities.IndexOf(book.Dashes[0]);
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(rSlot, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(rqSlot, Vector2.Zero)));
            Assert.IsNotNull(ikki.Dash);
            int baseRqTicks = 0;
            while (ikki.Dash != null && baseRqTicks < 200) { sim.Step(); baseRqTicks++; }
            Assert.AreEqual(550f, ikki.Position.X, 15f);

            // Wait for drain debuff, then jump to 200 stacks (-25% dash speed -> 0.75x multiplier).
            Run(1.05);
            var drain = IkkiShuraDrainModifier.Of(ikki);
            Assert.IsNotNull(drain);
            drain.Stacks = 100;
            Assert.AreEqual(0.80f, ikki.DashSpeedMultiplier, 1e-4f);
            drain.Stacks = 200;
            Assert.AreEqual(0.60f, ikki.DashSpeedMultiplier, 1e-4f);

            // Slowed Book R->Q dash covers the same 550u but takes ~33% more ticks.
            book.Dashes[0].CooldownRemaining = 0f;
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            if (!book.Open) Assert.IsTrue(sim.Apply(ikki, Order.Cast(rSlot, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(rqSlot, Vector2.Zero)));
            Assert.IsNotNull(ikki.Dash);
            int slowedRqTicks = 0;
            while (ikki.Dash != null && slowedRqTicks < 200) { sim.Step(); slowedRqTicks++; }
            Assert.AreEqual(550f, ikki.Position.X, 15f);
            Assert.Greater(slowedRqTicks, baseRqTicks + 4, "200 drain stacks (-25% dash speed) must noticeably slow Book R->Q dash");

            // Slowed Ikki W dash (650u at 2551.5 u/s -> base ~0.255s, at 0.60x -> ~0.425s ~25 ticks).
            book.Open = false;
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            var w = (IkkiW)ikki.Abilities[1];
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(w.CastTimeFor(ikki) + 0.02);
            Assert.IsNotNull(ikki.Dash);
            int slowedWTicks = 0;
            while (ikki.Dash != null && slowedWTicks < 200) { sim.Step(); slowedWTicks++; }
            Assert.AreEqual(650f, ikki.Position.X, 20f);
            Assert.That(slowedWTicks, Is.InRange(23, 28));

            // Extreme stacks clamp DashSpeedMultiplier at 0.05 instead of stalling dashes forever.
            drain.Stacks = 1000;
            Assert.AreEqual(0.05f, ikki.DashSpeedMultiplier, 1e-5f);
        }

        [Test]
        public void Yellow1_TChargesSearchRadiusUpTo500_NoEarlyRelease_FullChargeStrikesImmediately()
        {
            var t = IkkiT.Of(ikki);
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "No ambient search ring without PhantomStrike");

            Unlock(ikki, IkkiTalents.PhantomStrike);
            Assert.IsFalse(t.SupportsHoldChargeRelease(ikki), "PhantomStrike T must not allow hold-charge early release");
            Assert.IsFalse(t.CastCountsUpFor(ikki), "PhantomStrike T counts down full cast time");
            Assert.AreEqual(500f, t.RangeHintFor(ikki));
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "No ambient search ring while idle");

            // Enemy at 450u, facing +X -> behind is at (175, 0).
            enemy.Position = new Vector2(450f, 0f);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);

            // During preparation (~0.36 s -> search radius ~150u):
            // shows live expanding AmbientRangeHintFor, and pressing T again or releasing charge must NOT strike early.
            int strikesBefore = t.StrikeEvent;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(0.36);
            Assert.AreEqual(t.CurrentSearchRadius(ikki), t.AmbientRangeHintFor(ikki), 1e-3f);
            Assert.That(t.AmbientRangeHintFor(ikki), Is.InRange(140f, 165f));
            Assert.IsFalse(t.CanUseInCurrentState(sim, ikki), "PhantomStrike T must not be recastable mid-preparation");
            sim.Apply(ikki, Order.Cast(10, Vector2.Zero));
            Assert.IsFalse(sim.Apply(ikki, Order.ReleaseCast(10, Vector2.Zero)), "Releasing hold-charge must not release early");
            Assert.AreEqual(HeavySlashStage.Preparing, t.Stage, "T must remain in Preparing");
            Assert.AreSame(t, ikki.Casting, "T cast must stay active");
            Assert.AreEqual(strikesBefore, t.StrikeEvent, "Must not strike early");
            Assert.AreEqual(0f, ikki.Position.X, 1e-2f, "Must not teleport early");
            Assert.AreEqual(4000f, enemy.Health);

            // Continue until full cast completion (1.2 s -> 500u search radius >= 450u):
            // immediately teleports behind enemy to ~275u facing them and strikes same tick.
            Run(t.CastTime - 0.36 - 0.05);
            Assert.Greater(t.AmbientRangeHintFor(ikki), 470f, "Ambient search ring expands close to 500u near full charge");
            Run(0.06);
            Assert.AreEqual(HeavySlashStage.Recovery, t.Stage, "Full charge strikes immediately without Windup/HitDelay");
            Assert.AreEqual(strikesBefore + 1, t.StrikeEvent, "Strike lands immediately on completion");
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "Ambient search ring clears after strike");
            Assert.AreEqual(450f - IkkiT.TeleportBehindDistance, ikki.Position.X, 2f, "Teleported behind enemy at 275u");
            Assert.Greater(Vector2.Dot(ikki.Facing, Vector2.UnitX), 0.99f, "Facing enemy back");
            Assert.Less(enemy.Health, 4000f, "Struck enemy cleanly from behind on the exact same tick");
        }

        [Test]
        public void Yellow1_D_ActiveAndPassiveAreIndependent_45sActive_15sPassive_3sOverdriveMinus05PerProc()
        {
            var d = IkkiD.Of(ikki);
            Assert.IsTrue(d.IsPassiveFor(ikki));
            Assert.AreEqual(20f, d.EffectivePassiveCooldown(ikki));

            Unlock(ikki, IkkiTalents.PhantomStrike);
            Assert.IsFalse(d.IsPassiveFor(ikki));
            Assert.AreEqual(15f, d.EffectivePassiveCooldown(ikki));
            Assert.AreEqual(45f, d.EffectiveCooldown(ikki));

            // Passive procs on its own 15 s CD without locking active D (45 s CD).
            var p0 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            Assert.AreEqual(ikki.Id, p0.Clock.SlowOwnerId);
            Assert.AreEqual(15f, d.PassiveCooldownRemaining, 1e-3f);
            Assert.AreEqual(0f, d.CooldownRemaining, 1e-3f, "Active D stays ready while passive is on CD");

            // Click D while passive is on CD -> 3 s overdrive window, 45 s active CD.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(9, Vector2.Zero)));
            Assert.IsTrue(d.IsActiveWindow);
            Assert.AreEqual(3f, d.ActiveRemaining, 1e-3f);
            Assert.AreEqual(45f, d.CooldownRemaining, 1e-3f);

            // During active overdrive, multiple projectiles slow without CD and each shaves 0.5 s off remaining duration.
            var p1 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            var p2 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            var p3 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            Assert.AreEqual(ikki.Id, p1.Clock.SlowOwnerId);
            Assert.AreEqual(ikki.Id, p2.Clock.SlowOwnerId);
            Assert.AreEqual(ikki.Id, p3.Clock.SlowOwnerId);
            Assert.AreEqual(1.5f, d.ActiveRemaining, 1e-3f);

            // Snapshot round-trips both active window and independent passive CD.
            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var md = IkkiD.Of(mirror.GetUnit(ikki.Id));
            Assert.AreEqual(d.ActiveRemaining, md.ActiveRemaining, 1e-4f);
            Assert.AreEqual(d.PassiveCooldownRemaining, md.PassiveCooldownRemaining, 1e-4f);

            // 3 more procs exhaust the remaining 1.5 s immediately.
            sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            Assert.IsFalse(d.IsActiveWindow);

            // Passive still works independently after its 15 s CD while active D still has ~30 s left.
            Run(15.1);
            Assert.Greater(d.CooldownRemaining, 25f);
            var pAfter = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 400f, 2000f, 10f);
            Assert.AreEqual(ikki.Id, pAfter.Clock.SlowOwnerId);
        }

        [Test]
        public void Yellow2_QBecomesPure_ParryResetsQCooldown_AndAddsParryToW_E2_AndT()
        {
            var q = (IkkiQ)ikki.Abilities[0];
            enemy.Position = new Vector2(180f, 0f);

            // Default Q is Magical (reduced by Ikki's 25% MR).
            Assert.AreEqual(DamageKind.Magical, q.DamageKindFor(ikki));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.05);
            float expectedMag = 65f * 1.86875f * (1f - enemy.MagicResistance);
            Assert.AreEqual(4000f - expectedMag, enemy.Health, 1e-2f);

            // Default W, E2, T defenses have ParryKind.None (block only, no parry).
            Run(q.Cooldown + 0.1);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(ParryKind.None, ikki.Modifiers.OfType<DefenseModifier>().Single().Parry);
            sim.CancelCast(ikki, startCooldown: false);

            // Unlock Yellow 2: Q becomes Pure, W/E2/T gain ParryKind.Deflect, and parrying resets Q cooldown.
            Unlock(ikki, IkkiTalents.BladeParry);
            Assert.AreEqual(DamageKind.Pure, q.DamageKindFor(ikki));
            float hpBeforePure = enemy.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.02);
            Assert.AreEqual(hpBeforePure - 65f * 1.86875f, enemy.Health, 1e-2f, "Q deals full Pure damage");
            Assert.Greater(q.CooldownRemaining, 3f);

            // Parrying on Q's own defense resets Q cooldown immediately.
            var resQ = sim.ResolveDefense(ikki, 1, -Vector2.UnitX, new Vector2(100f, 0f), canParry: true, out _);
            Assert.AreEqual(DefenseResult.Parried, resQ);
            Assert.AreEqual(0f, q.CooldownRemaining, "Parrying resets Q cooldown");

            // E2 cast defense gains ParryKind.Deflect and resets Q cooldown on parry.
            Run(0.3);
            q.CooldownRemaining = 3f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(600f, 0f))));
            Run(0.1);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            var e2Def = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual(ParryKind.Deflect, e2Def.Parry);
            Assert.AreEqual(DefenseResult.Parried, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, ikki.Position + new Vector2(100f, 0f), canParry: true, out _));
            Assert.AreEqual(0f, q.CooldownRemaining, "E2 parry resets Q cooldown");
            sim.CancelCast(ikki, startCooldown: false);

            // T strike defense gains ParryKind.Deflect and resets Q cooldown on parry.
            q.CooldownRemaining = 3f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(IkkiT.FromData().CastTime + IkkiT.Windup + IkkiT.HitDelay + 0.02);
            var tDef = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual(ParryKind.Deflect, tDef.Parry);
            Assert.AreEqual(DefenseResult.Parried, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, ikki.Position + new Vector2(100f, 0f), canParry: true, out _));
            Assert.AreEqual(0f, q.CooldownRemaining, "T parry resets Q cooldown");
        }

        [Test]
        public void Yellow3_UnlocksFF_AndResetsShuraBlinkOnW_E2_AndTHits()
        {
            // Without Yellow 3, F-F is unavailable even while Shura is active.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.IsInstanceOf<IkkiF>(sim.ActiveForm(ikki, 4), "No F-F without Yellow 3");
            Assert.IsFalse(sim.IssueCast(ikki, IkkiFF.Of(ikki), CastTarget.At(new Vector2(500f, 0f))));

            // Without Yellow 3, W hit does NOT reset Shura blink.
            IkkiD.Of(enemy).Radius = 0f;
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(100f, 0f))));
            Assert.IsFalse(boost.BlinkReady);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(IkkiW.StanceTime + 0.4);
            Assert.Less(enemy.Health, 4000f);
            Assert.IsFalse(boost.BlinkReady, "W does not reset blink without Yellow 3");

            // Unlock Yellow 3: F-F unlocks, and W, E2, T hits all reset Shura blink.
            Unlock(ikki, IkkiTalents.ShuraMastery);
            Assert.AreSame(IkkiFF.Of(ikki), sim.ActiveForm(ikki, 4));

            // W hit resets blink.
            ikki.Abilities[1].CooldownRemaining = 0f;
            enemy.Position = ikki.Position + new Vector2(200f, 0f);
            boost.BlinkCooldown = 6f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(IkkiW.StanceTime + 0.4);
            Assert.IsTrue(boost.BlinkReady, "W hit resets Shura blink with Yellow 3");

            // E2 hit resets blink.
            boost.BlinkCooldown = 6f;
            enemy.Position = ikki.Position + new Vector2(250f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, enemy.Position)));
            Run(0.15);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            Run(IkkiEE.BoostedStrikeTime + 0.05);
            Assert.IsTrue(boost.BlinkReady, "E2 hit resets Shura blink with Yellow 3");

            // T hit resets blink.
            Run(0.3);
            boost.BlinkCooldown = 6f;
            enemy.Position = ikki.Position + new Vector2(180f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(IkkiT.FromData().CastTime + IkkiT.BoostedWindup + IkkiT.HitDelay + 0.05);
            Assert.IsTrue(boost.BlinkReady, "T hit resets Shura blink with Yellow 3");
        }

        [Test]
        public void Yellow2_BladeParry_RedirectsParriedDashAndProjectileIntoAttackerNearestAlly()
        {
            IkkiD.Of(ikki).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f;
            Unlock(ikki, IkkiTalents.BladeParry);

            // 1. Parried enemy dash (via Q/E2/T/Book W parry) redirects straight into attacker's nearest visible ally and hits them.
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            enemy.Position = new Vector2(200f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            var nearAlly = sim.Spawn(1, new Vector2(180f, 340f), 4000f, 300f);
            var farAlly = sim.Spawn(1, new Vector2(180f, -700f), 4000f, 300f);

            var dashAbility = enemy.AddAbility(new LinearDash { Speed = 1500f, Range = 600f, HitRadius = 100f, Damage = 250f });
            var dp = DashParams.Default(100f);
            dp.Duration = 0.5f;
            dp.StopOnHit = true;
            sim.StartDash(enemy, dashAbility, new Vector2(-300f, 0f), 1500f, dp);

            // Book W deflect redirects enemy dash straight into nearAlly (+Y) and damages them.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(0.45);
            Assert.AreEqual(3750f, nearAlly.Health, 1e-2f, "Parried enemy dash must redirect into attacker's nearest ally and damage them");
            Assert.AreEqual(4000f, farAlly.Health, "Farther enemy ally must not be targeted over closer ally");
            Assert.AreEqual(4000f, ikki.Health, "Ikki must take no damage from the parried dash");

            // 1b. DefenseModifier parry (E2 stance) also redirects enemy dash straight into attacker's nearest ally and damages them.
            SetUp();
            IkkiD.Of(ikki).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f;
            Unlock(ikki, IkkiTalents.BladeParry);
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            enemy.Position = new Vector2(180f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            nearAlly = sim.Spawn(1, new Vector2(160f, 320f), 4000f, 300f);
            dashAbility = enemy.AddAbility(new LinearDash { Speed = 1500f, Range = 600f, HitRadius = 100f, Damage = 250f });
            dp = DashParams.Default(100f);
            dp.Duration = 0.5f;
            dp.StopOnHit = true;
            sim.ApplyDefense(ikki, ikki, 1, 0.4f, 230f, ParryKind.Deflect, ikki.Abilities[0]);
            sim.StartDash(enemy, dashAbility, new Vector2(-300f, 0f), 1500f, dp);
            Run(0.45);
            Assert.AreEqual(3750f, nearAlly.Health, 1e-2f, "Q defense parry must redirect enemy dash into attacker's nearest ally");
            Assert.AreEqual(4000f, ikki.Health);

            // 2. Parried linear projectile redirects toward attacker's nearest visible ally and hits them.
            SetUp();
            IkkiD.Of(ikki).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f;
            Unlock(ikki, IkkiTalents.BladeParry);
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            enemy.Position = new Vector2(400f, 0f);
            nearAlly = sim.Spawn(1, new Vector2(360f, 260f), 4000f, 300f);
            farAlly = sim.Spawn(1, new Vector2(360f, -700f), 4000f, 300f);

            var pp = ProjectileParams.Linear(radius: 60f, level: 1, destroyOnHit: true);
            var proj = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 800f, 2f, pp);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            for (int i = Ticks(0.6); i > 0 && !proj.Parried; i--) sim.Step();
            Assert.IsTrue(proj.Parried, "Book W must deflect the incoming projectile");
            var expectedDir = Vector2.Normalize(nearAlly.Position - proj.Position);
            Assert.Greater(Vector2.Dot(proj.Direction, expectedDir), 0.98f, "Parried projectile must aim straight at attacker's nearest ally");

            // 3. Parried tracking projectile re-homes onto attacker's nearest visible ally instead of sender.
            SetUp();
            IkkiD.Of(ikki).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f;
            Unlock(ikki, IkkiTalents.BladeParry);
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            enemy.Position = new Vector2(350f, 0f);
            nearAlly = sim.Spawn(1, new Vector2(300f, 240f), 4000f, 300f);
            var trackParams = ProjectileParams.Tracking(ikki.Id, radius: 60f, level: 1);
            var trackProj = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1400f, 2000f, 3f, trackParams);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            for (int i = Ticks(0.4); i > 0 && !trackProj.Parried; i--) sim.Step();
            Assert.IsTrue(trackProj.Parried);
            Assert.AreEqual(nearAlly.Id, trackProj.TargetUnitId, "Tracking projectile must re-home onto attacker's nearest ally");
        }

        [Test]
        public void Yellow4_BookMastery_UpgradesBookQWE_AndRemovesLevel5ParryOverride()
        {
            IkkiD.Of(enemy).Radius = 0f;
            var book = IkkiR.Of(ikki);
            var q = (IkkiQ)ikki.Abilities[0];
            Assert.AreEqual(1, book.Dashes[1].EffectiveCombatLevel(ikki));

            // Default Book Q and Book E do NOT grant invisibility.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.IsFalse(ikki.IsInvisible, "Book Q has no invisibility by default");
            Run(0.6);

            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsFalse(ikki.IsInvisible, "Book E has no invisibility by default");
            Run(0.6);

            // Unlock Yellow 4: Book Q gets 1.5s invis + wall pass, Book W gets +1 LVL + deflect reset & 1s invis,
            // Book E gets 1.5s invis + behind landing + +25% Q empower for 2s; Q/W/E2/T parries stay normal LVL (not LVL 5).
            Unlock(ikki, IkkiTalents.BookMastery);
            Assert.AreEqual(2, book.Dashes[1].EffectiveCombatLevel(ikki), "BookMastery raises Book W by +1 LVL");

            // 1. Book Q: 1.5s invisibility (survives closing Book!) and PassThroughAndSettle terrain mode.
            book.Dashes[0].CooldownRemaining = 0f;
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(1200f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, ikki.Dash.Params.TerrainMode);
            Assert.IsTrue(ikki.IsInvisible);
            Assert.AreEqual(1.5f, ikki.Modifiers.OfType<InvisibleModifier>().Single().Remaining, 0.05f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)), "Closing Book while invisible must preserve invis");
            Assert.IsTrue(ikki.IsInvisible);
            Run(1.6);
            Assert.IsFalse(ikki.IsInvisible);

            // 2. Book W: LVL 2 dash; deflecting an attack resets Book W CD and grants 1s invisibility.
            book.Dashes[1].CooldownRemaining = 0f;
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            enemy.Position = new Vector2(-120f, 0f);
            var atk = enemy.AddAbility(new LinearDash());
            var dp = DashParams.Default(0f);
            dp.Level = 2;
            dp.Duration = 2f;
            dp.NoUnitHits = true;
            sim.StartDash(enemy, atk, new Vector2(500f, 0f), 600f, dp);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(2, ikki.Dash.Params.Level);
            Run(0.25);
            Assert.IsTrue(enemy.Dash.Parried, "Book W (+1 LVL = LVL 2) must deflect a LVL 2 dash");
            Assert.AreEqual(0f, book.Dashes[1].CooldownRemaining, 1e-4f, "Deflecting in Book W resets Book W CD");
            Assert.IsTrue(ikki.IsInvisible, "Deflecting in Book W grants 1s invisibility");
            Run(1.2);
            Assert.IsFalse(ikki.IsInvisible);
            if (book.Open) Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));

            // 3. Book E: 1.5s invis, lands behind target facing their back, empowers next Q (+25% dmg for 2s), round-trips snapshot.
            SetUp();
            IkkiD.Of(enemy).Radius = 0f;
            Unlock(ikki, IkkiTalents.BookMastery);
            book = IkkiR.Of(ikki);
            q = (IkkiQ)ikki.Abilities[0];
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(500f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true); // enemy faces -X -> behind is +X (612, 0)
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsTrue(ikki.IsInvisible);
            Assert.IsNotNull(ikki.Dash);
            Assert.IsTrue(ikki.Dash.TargetBehind);

            // Snapshot round-trips TargetBehind, MaxTrackDistance, and IkkiBookEmpowerModifier.
            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(mirror.GetUnit(ikki.Id).Dash.TargetBehind);
            Assert.IsNotNull(IkkiBookEmpowerModifier.Of(mirror.GetUnit(ikki.Id)));

            Run(0.6);
            Assert.IsNull(ikki.Dash);
            Assert.AreEqual(612f, ikki.Position.X, 2f, "Book E lands 112 u behind enemy");
            Assert.Less(ikki.Facing.X, -0.99f, "Ikki faces enemy's back upon landing");
            Assert.IsNotNull(IkkiBookEmpowerModifier.Of(ikki));

            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.05);
            float expectedEmpoweredQ = 65f * q.DamageMultiplier * 1.25f * (1f - enemy.MagicResistance);
            Assert.AreEqual(hpBefore - expectedEmpoweredQ, enemy.Health, 0.1f, "Empowered Q must deal +25% damage");
            Assert.IsNull(IkkiBookEmpowerModifier.Of(ikki), "Empowered Q buff is consumed on Q cast");

            // 4. BookMastery no longer forces Q/W parries to LVL 5.
            Run(q.Cooldown + 0.1);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.02);
            var qParry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((1, ParryKind.Deflect), (qParry.Level, qParry.Parry), "Q parry stays base LVL 1 without Shura");
            Run(0.3);

            Unlock(ikki, IkkiTalents.BladeParry);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var wParry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((1, ParryKind.Deflect), (wParry.Level, wParry.Parry), "W parry stays base LVL 1 without Shura");
            sim.CancelCast(ikki, startCooldown: false);
        }

        [Test]
        public void Yellow4_BookQ_PassesThroughWallOnNavGrid()
        {
            int w = 24, h = 10;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool wall = (c == 6 || c == 7) && r >= 2 && r <= 7;
                flags[idx] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            var navSim = new Simulation(nav: nav);
            var hero = navSim.Spawn(0, new Vector2(280f, 320f), 2000f, 300f, Loadouts.Ikki);
            Simulation.Face(hero, Vector2.UnitX, instant: true);
            navSim.AddTalentCurrency(hero, TalentTier.Yellow, 1);
            Assert.IsTrue(navSim.UnlockTalent(hero, IkkiTalents.BookMastery));

            Assert.IsTrue(navSim.Apply(hero, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(navSim.Apply(hero, Order.Cast(0, Vector2.Zero)));
            for (int i = Ticks(0.6); i > 0; i--) navSim.Step();
            Assert.Greater(hero.Position.X, 512f, "Book Q with BookMastery must pass through the wall (x = 384..512)");
            Assert.IsTrue(nav.IsTraversable(hero.Position.X, hero.Position.Y));
        }

        [Test]
        public void IkkiRelic_OnlyUnlocksG_DoesNotBuffShuraDurationOrAgility()
        {
            sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), Vector2.Zero);
            var f = IkkiF.Of(ikki);
            var g = IkkiCombo.Of(ikki);
            Assert.IsTrue(g.IsLocked(sim, ikki));
            Assert.IsTrue(sim.GiveHeroRelic(ikki));
            Assert.IsFalse(g.IsLocked(sim, ikki));
            Assert.AreEqual(f.Duration, f.EffectiveDuration(ikki), 1e-4f);
            Assert.AreEqual(f.BonusAgility, f.EffectiveBonusAgility(ikki), 1e-4f);
        }

        [Test]
        public void IkkiT_ReactsToChargedSkillSecondPressRelease_AndPhantomStrikeReactsToItems()
        {
            var zenitsu = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Simulation.Face(zenitsu, -Vector2.UnitX, instant: true);

            // Zenitsu starts charging Q first, then Ikki starts T (so cast-start happened before T).
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, Vector2.Zero)));
            Run(0.05);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            var ikkiT = IkkiT.Of(ikki);
            Assert.AreEqual(HeavySlashStage.Preparing, ikkiT.Stage);

            // Zenitsu presses Q a 2nd time to release early -> Ikki T must react immediately!
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, Vector2.Zero)));
            Assert.Greater(ikkiT.StrikeEvent, 0, "Ikki T must react to 2nd-press early release of a charged skill.");
            Assert.IsNull(zenitsu.Dash, "Ikki T reaction stun must interrupt Zenitsu's released dash.");

            // Reset for item reaction test: without PhantomStrike, enemy item use does NOT trigger Ikki T.
            Run(2.5);
            ikkiT.CooldownRemaining = 0f;
            zenitsu.Health = 2000f;
            Assert.IsTrue(sim.TryAddItem(zenitsu, ItemId.TeterivBeer));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            int strikeBefore = ikkiT.StrikeEvent;
            Assert.IsTrue(sim.UseItem(zenitsu, zenitsu.FindItemSlot(ItemId.TeterivBeer)));
            Assert.AreEqual(strikeBefore, ikkiT.StrikeEvent, "Base Ikki T must not react to enemy item usage without PhantomStrike.");

            // With PhantomStrike unlocked, enemy item usage triggers Ikki T immediately!
            sim.CancelCast(ikki, startCooldown: false);
            Unlock(ikki, IkkiTalents.PhantomStrike);
            Assert.IsTrue(sim.TryAddItem(zenitsu, ItemId.GuardCharm));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(0.1);
            Assert.IsTrue(sim.UseItem(zenitsu, zenitsu.FindItemSlot(ItemId.GuardCharm)));
            Assert.Greater(ikkiT.StrikeEvent, strikeBefore, "Ikki T with PhantomStrike must react to enemy item usage.");
        }
    }
}
