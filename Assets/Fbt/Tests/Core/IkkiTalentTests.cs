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
        public void Red1_EternalShura_IsPassiveAlwaysActive_SurvivesFFAndStrongDispel_AndResetsCleanly()
        {
            var f = IkkiF.Of(ikki);
            Assert.IsFalse(f.IsPassiveFor(ikki));
            Assert.IsNull(CombatBoostModifier.Of(ikki));

            Unlock(ikki, IkkiTalents.EternalShura);
            Assert.IsTrue(f.IsPassiveFor(ikki));
            Assert.IsFalse(f.IsExhausted(sim, ikki));
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            Assert.IsTrue(CombatBoostModifier.Of(ikki).IsPermanent);
            Assert.AreEqual(650f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(95f, ikki.Agility, 1e-3f);
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)), "Passive F cannot be cast without Yellow 3 F-F");

            // Never expires on timer and resists strong buff dispel.
            Run(35.0);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
            sim.Dispel(ikki, strong: true, buffs: true, debuffs: false);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));

            // Blink still works and cools down over 8 s on permanent Shura.
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(0f, 300f))));
            Assert.AreEqual(new Vector2(0f, 300f), ikki.Position);
            Assert.IsFalse(CombatBoostModifier.Of(ikki).BlinkReady);
            Run(8.1);
            Assert.IsTrue(CombatBoostModifier.Of(ikki).BlinkReady);

            // With Yellow 3, slot 4 swaps to F-F and completing F-F does NOT remove Eternal Shura.
            Unlock(ikki, IkkiTalents.ShuraMastery);
            Assert.IsInstanceOf<IkkiFF>(sim.ActiveForm(ikki, 4));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, new Vector2(1000f, 300f))));
            Run(2.0);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki), "Eternal Shura stays active after F-F");

            // Resetting talents removes permanent Shura cleanly.
            Assert.IsTrue(sim.ResetTalents(ikki, refundCurrency: true));
            Assert.IsNull(CombatBoostModifier.Of(ikki));
            Assert.IsFalse(f.IsPassiveFor(ikki));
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
        public void Red2_CursedShura_AutoCastsUncancelablyAtRoundStart_725Ms_NoHeal_HpAndStatDrainDebuff()
        {
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            sim.StartMatch(s0, s1, Vector2.Zero, startRoundImmediately: true, buyTime: 2f);
            Unlock(ikki, IkkiTalents.CursedShura);

            // End round 1 and enter round 2 with 2 s buy phase.
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsTrue(IkkiF.Of(ikki).PendingRoundAutoCast);
            Assert.IsNull(ikki.Casting);

            // As soon as buy time ends, Ikki automatically starts uncancelable F cast.
            Run(2.05);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.AreSame(IkkiF.Of(ikki), ikki.Casting);

            // Orders and stuns cannot cancel Cursed Shura cast.
            Assert.IsFalse(sim.Apply(ikki, Order.Move(new Vector2(0f, 500f))));
            Assert.IsFalse(sim.Apply(ikki, Order.Stop()));
            sim.ApplyModifier<StunModifier>(ikki, enemy, 0.5f);
            sim.Step();
            Assert.AreSame(IkkiF.Of(ikki), ikki.Casting);

            // After 1.4 s cast completes (1.5 - 0.1 s cast reduction): permanent Cursed Shura active with +21 all stats,
            // 725 MS, +1 extra LVL, -0.1 s cast times (with matching anim rate scale), no healing, -0.59375% cur HP/s,
            // -0.296875 all stats, -2.96875 MS & -0.11875% dash speed/s debuff.
            Run(IkkiF.StanceTime - IkkiTalents.CursedShuraCastReduction + 0.05);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.IsTrue(boost.IsCursed);
            Assert.IsTrue(boost.IsPermanent);
            Assert.AreEqual(725f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.IsFalse(ikki.HealingDisabled, "Cursed Shura must not disable healing");
            Assert.AreEqual(ikki.BaseStrength + 21f, ikki.Strength, 1e-3f);
            Assert.AreEqual(ikki.BaseAgility + 30f + 21f, ikki.Agility, 1e-3f);
            Assert.AreEqual(ikki.BaseIntelligence + 21f, ikki.Intelligence, 1e-3f);

            // All non-zero cast times are reduced by 0.1 s and scale animation rate proportionally.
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
            Assert.Less(ikki.Health, hpBefore);
            Assert.AreEqual(hpBefore * MathF.Pow(0.99f, 3f), ikki.Health, 1.5f);
            var drain = IkkiShuraDrainModifier.Of(ikki);
            Assert.IsNotNull(drain);
            Assert.AreEqual(3, drain.Stacks);
            Assert.AreEqual(strBefore - 1.5f, ikki.Strength, 1e-3f);
            Assert.AreEqual(agiBefore - 1.5f, ikki.Agility, 1e-3f);
            Assert.AreEqual(intBefore - 1.5f, ikki.Intelligence, 1e-3f);
            Assert.AreEqual(725f - 9f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.994f, ikki.DashSpeedMultiplier, 1e-4f);

            // Healing stays allowed while Cursed Shura is active.
            float hpMid = ikki.Health;
            float healed = sim.Heal(ikki, 500f);
            Assert.Greater(healed, 0f, "Cursed Shura must allow healing");
            Assert.Greater(ikki.Health, hpMid);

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
            Assert.AreEqual(strBefore - 1.5f, ikki.Strength, 1e-3f);
            Assert.AreEqual(725f - 9f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.994f, ikki.DashSpeedMultiplier, 1e-4f);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));

            // Lasts past normal 30 s Shura duration until round end.
            Run(32.0);
            Assert.IsNotNull(CombatBoostModifier.Of(ikki));
        }

        [Test]
        public void Red2_CursedShura_AddsExtraPlus1CombatAndDefenseLevel()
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

            // Unlock Cursed Shura: extra +1 to all combat & defense LVL (Q/W/E2/R-W/T -> 3, W counter -> 4, F-F -> 4).
            Unlock(ikki, IkkiTalents.CursedShura);
            Unlock(ikki, IkkiTalents.ShuraMastery);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);
            Assert.AreEqual(1, boost.CombatLevelBonus);
            Assert.AreEqual(1, boost.DefenseLevelBonus);
            Assert.AreEqual(1, ikki.CombatLevelBonus);
            Assert.AreEqual(1, ikki.DefenseLevelBonus);
            Assert.AreEqual(3, q.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, w.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, ee.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, bookW.EffectiveCombatLevel(ikki));
            Assert.AreEqual(3, t.EffectiveCombatLevel(ikki));
            Assert.AreEqual(4, ff.EffectiveCombatLevel(ikki));

            // Q defense (non-BookMastery) is LVL 3.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTimeFor(ikki) + 0.02);
            var qDef = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((3, ParryKind.Deflect), (qDef.Level, qDef.Parry));
            Run(0.3);

            // W stance defense is LVL 3 and normal W dash is LVL 3.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var wDef = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((3, ParryKind.None), (wDef.Level, wDef.Parry));
            for (int i = 0; i < Ticks(1.0) && ikki.Dash == null; i++) sim.Step();
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(3, ikki.Dash.Params.Level);
            Run(0.6);

            // W parry counter dash is LVL 4.
            Unlock(ikki, IkkiTalents.BladeParry);
            w.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual((3, ParryKind.Deflect), (ikki.Modifiers.OfType<DefenseModifier>().Single().Level, ikki.Modifiers.OfType<DefenseModifier>().Single().Parry));
            Assert.AreEqual(DefenseResult.Parried, sim.ResolveDefense(ikki, 3, -Vector2.UnitX, ikki.Position + new Vector2(100f, 0f), canParry: true, out _));
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(4, ikki.Dash.Params.Level);
            Run(0.6);

            // E2 cast defense is LVL 3.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, ikki.Position + new Vector2(500f, 0f))));
            Run(0.1);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            Assert.AreEqual(3, ikki.Modifiers.OfType<DefenseModifier>().Single().Level);
            sim.CancelCast(ikki, startCooldown: false);

            // Book R-W dash is LVL 3.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(3, ikki.Dash.Params.Level);
            Run(1.0);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));

            // T strike defense is LVL 3.
            int tStrikesBefore = t.StrikeEvent;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            for (int i = 0; i < Ticks(3.0) && t.StrikeEvent == tStrikesBefore; i++) sim.Step();
            Assert.AreEqual(tStrikesBefore + 1, t.StrikeEvent);
            Assert.AreEqual(3, ikki.Modifiers.OfType<DefenseModifier>().Single().Level);
            Run(IkkiT.BoostedRecovery + 0.2);

            // F-F strike dash is LVL 4.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, ikki.Position + new Vector2(900f, 0f))));
            for (int i = 0; i < Ticks(2.0) && ff.Stage != BoostDashStage.Strike; i++) sim.Step();
            Assert.AreEqual(BoostDashStage.Strike, ff.Stage);
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(4, ikki.Dash.Params.Level);
            Run(2.6);

            // Stacking Ilyasviel (+1) clamps cleanly at LVL 5.
            sim.ApplyModifier<IlyasvielBlessingModifier>(ikki, ikki, 10f);
            Assert.AreEqual(4, q.EffectiveCombatLevel(ikki));
            Assert.AreEqual(5, ff.EffectiveCombatLevel(ikki));
            w.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(4, ikki.Modifiers.OfType<DefenseModifier>().Single().Level);
            Assert.AreEqual(DefenseResult.Parried, sim.ResolveDefense(ikki, 4, -Vector2.UnitX, ikki.Position + new Vector2(100f, 0f), canParry: true, out _));
            Assert.AreEqual(5, ikki.Dash.Params.Level);
        }

        [Test]
        public void Red2_CursedShuraDrain_IncreasesNonZeroNonComboCastTimesBy0025Per10s_AndKeepsAnimTimingSynced()
        {
            Unlock(ikki, IkkiTalents.CursedShura);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime - IkkiTalents.CursedShuraCastReduction + 0.05);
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
            Run(IkkiF.StanceTime - IkkiTalents.CursedShuraCastReduction + 0.05);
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
        public void Yellow1_TChargesSearchRadiusUpTo500_EarlyReleaseAndFullChargeStrikeImmediately()
        {
            var t = IkkiT.Of(ikki);
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "No ambient search ring without PhantomStrike");

            Unlock(ikki, IkkiTalents.PhantomStrike);
            Assert.IsTrue(t.CastCountsUpFor(ikki));
            Assert.AreEqual(500f, t.RangeHintFor(ikki));
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "No ambient search ring while idle");

            // Enemy at 450u, facing +X -> behind is at (175, 0).
            enemy.Position = new Vector2(450f, 0f);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);

            // Release early at ~0.36 s (~30% charge -> search radius ~150u < 450u):
            // shows live expanding AmbientRangeHintFor while charging, then strikes IMMEDIATELY on release without teleporting.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(0.36);
            Assert.AreEqual(t.CurrentSearchRadius(ikki), t.AmbientRangeHintFor(ikki), 1e-3f);
            Assert.That(t.AmbientRangeHintFor(ikki), Is.InRange(140f, 165f));
            int strikesBeforeEarly = t.StrikeEvent;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)), "Pressing T again releases early");
            Assert.AreEqual(HeavySlashStage.Recovery, t.Stage, "PhantomStrike skips Windup and Swing and strikes immediately");
            Assert.AreEqual(strikesBeforeEarly + 1, t.StrikeEvent, "Strike lands on the release tick");
            Assert.AreEqual(0f, t.AmbientRangeHintFor(ikki), "Ambient search ring clears on release");
            Assert.AreEqual(0f, ikki.Position.X, 1e-2f, "Enemy outside partial charge radius: no teleport");
            Assert.AreEqual(4000f, enemy.Health);

            // Reset cooldown and charge fully (1.2 s -> 500u search radius >= 450u):
            // on full cast completion, immediately teleports behind enemy to ~275u facing them and strikes same tick.
            Run(2.0);
            t.CooldownRemaining = 0f;
            int strikesBefore = t.StrikeEvent;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(t.CastTime - 0.05);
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
        public void Yellow4_BookQWE_AddsInvisToBookQAndE_RemovesDefaultBookEInvis_AndRaisesBookWLevel()
        {
            IkkiD.Of(enemy).Radius = 0f;
            var book = IkkiR.Of(ikki);
            Assert.AreEqual(1, book.Dashes[1].EffectiveCombatLevel(ikki));

            // Default Book Q and Book E do NOT grant invisibility.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.IsFalse(ikki.IsInvisible, "Book Q has no invisibility by default");
            Run(0.6);

            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsFalse(ikki.IsInvisible, "Book E has no invisibility by default");
            Run(0.6);

            // Unlock Yellow 4: Book Q & E grant 1 s invisibility; Book W keeps its base CombatLevel (1 without Shura).
            Unlock(ikki, IkkiTalents.BookMastery);
            Assert.AreEqual(1, book.Dashes[1].EffectiveCombatLevel(ikki));

            book.Dashes[0].CooldownRemaining = 0f;
            book.Dashes[2].CooldownRemaining = 0f;
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(600f, 0f);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.IsTrue(ikki.IsInvisible, "Book Q grants invisibility with Yellow 4");
            Run(1.2);
            Assert.IsFalse(ikki.IsInvisible);

            enemy.Position = ikki.Position + new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsTrue(ikki.IsInvisible, "Book E grants invisibility with Yellow 4");
            Run(1.2);

            // Book W dash stays at base CombatLevel 1 (no +1 bonus from BookMastery).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(1, ikki.Dash.Params.Level);
            Run(1.0);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));

            // Yellow 4 sets all Ikki parries to max LVL 5: Q's parry becomes LVL 5 immediately,
            // while W's default non-parry block stays LVL 1 until Yellow 2 adds parry.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(IkkiQ.FromData().CastTime + 0.02);
            var qParry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((5, ParryKind.Deflect), (qParry.Level, qParry.Parry));
            Run(0.3);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var wBlock = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((1, ParryKind.None), (wBlock.Level, wBlock.Parry), "Non-parry W block stays LVL 1 without Yellow 2");
            sim.CancelCast(ikki, startCooldown: false);

            // With Yellow 2 + Yellow 4, W/E2/T parries all become LVL 5 too.
            Unlock(ikki, IkkiTalents.BladeParry);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var wParry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((5, ParryKind.Deflect), (wParry.Level, wParry.Parry));
            sim.CancelCast(ikki, startCooldown: false);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(500f, 0f))));
            Run(0.1);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            var e2Parry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((5, ParryKind.Deflect), (e2Parry.Level, e2Parry.Parry));
            sim.CancelCast(ikki, startCooldown: false);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(IkkiT.FromData().CastTime + IkkiT.Windup + IkkiT.HitDelay + 0.02);
            var tParry = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((5, ParryKind.Deflect), (tParry.Level, tParry.Parry));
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
