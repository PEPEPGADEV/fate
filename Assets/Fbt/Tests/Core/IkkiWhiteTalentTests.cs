using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class IkkiTalentTests
    {
        [Test]
        public void White0_1_2_CoreStats_HonedTechnique_SwordsmanVigor_ShuraStride_IgnoreBreakAndScaleShura()
        {
            var hero = sim.Spawn(0, new Vector2(-500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var f = IkkiF.Of(hero);

            Assert.AreEqual(65f, hero.Agility, 1e-3f);
            Assert.AreEqual(2000f, hero.MaxHealth, 1e-3f);
            Assert.AreEqual(2000f, hero.Health, 1e-3f);
            Assert.AreEqual(0.25f, hero.MagicResistance, 1e-4f);
            Assert.AreEqual(300f, hero.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(625f, f.EffectiveMoveSpeed(hero), 1e-3f);
            Assert.AreEqual(500f, f.EffectiveTeleportRange(hero), 1e-3f);
            Assert.AreEqual(8f, f.EffectiveTeleportCooldown(hero), 1e-3f);

            // White 0: +12 Agility (65 -> 77).
            Unlock(hero, IkkiTalents.HonedTechnique);
            Assert.AreEqual(77f, hero.Agility, 1e-3f);
            Assert.AreEqual(0.25f, hero.MagicResistance, 1e-4f);

            // White 1: +300 MaxHealth (2000 -> 2300), adjusts live HP, NO magic resistance.
            Unlock(hero, IkkiTalents.SwordsmanVigor);
            Assert.AreEqual(2300f, hero.MaxHealth, 1e-3f);
            Assert.AreEqual(2300f, hero.Health, 1e-3f);
            Assert.AreEqual(0.25f, hero.MagicResistance, 1e-4f);

            // White 2: +40 MoveSpeed (300 -> 340), Shura MS 625 -> 665, blink range 500 -> 625, blink CD 8 -> 6 s.
            Unlock(hero, IkkiTalents.ShuraStride);
            Assert.AreEqual(340f, hero.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(665f, f.EffectiveMoveSpeed(hero), 1e-3f);
            Assert.AreEqual(625f, f.EffectiveTeleportRange(hero), 1e-3f);
            Assert.AreEqual(6f, f.EffectiveTeleportCooldown(hero), 1e-3f);

            // White talent stat bonuses are NOT disabled by passive break (ArePassivesDisabled).
            sim.ApplyModifier<KiritsuguBulletModifier>(hero, enemy, 2f);
            Assert.IsTrue(hero.ArePassivesDisabled);
            Assert.AreEqual(77f, hero.Agility, 1e-3f);
            Assert.AreEqual(2300f, hero.MaxHealth, 1e-3f);
            Assert.AreEqual(3.4f, hero.CurrentMoveSpeed, 1e-3f, "(300 + 40) * 0.01 under -99% slow");

            // Resetting talents restores stats and clamps live HP back down.
            Assert.IsTrue(sim.ResetTalents(hero, refundCurrency: true));
            Assert.AreEqual(65f, hero.Agility, 1e-3f);
            Assert.AreEqual(2000f, hero.MaxHealth, 1e-3f);
            Assert.AreEqual(2000f, hero.Health, 1e-3f);
            Assert.AreEqual(3.0f, hero.CurrentMoveSpeed, 1e-3f);

            // Shura Stride + Burning Shura: must cast F manually -> 590 MS (550 + 40), 625 blink range, 6 s blink CD.
            Unlock(ikki, IkkiTalents.ShuraStride);
            Unlock(ikki, IkkiTalents.EternalShura);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.AreEqual(590f, ikki.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(625f, boost.TeleportRange, 1e-3f);
            Assert.AreEqual(6f, boost.BlinkCooldownDuration, 1e-3f);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(1000f, 0f))));
            Assert.AreEqual(625f, ikki.Position.X, 1e-2f);
            Assert.IsFalse(boost.BlinkReady);
            Run(5.8);
            Assert.IsFalse(boost.BlinkReady);
            Run(0.3);
            Assert.IsTrue(boost.BlinkReady);

            // Shura Stride + Cursed Shura: 740 MS -> 740 - 3*3 = 731 after 3 drain stacks -> clamped to 0 at extreme stacks (undispellable).
            Assert.IsTrue(sim.ResetTalents(ikki, refundCurrency: true));
            IkkiF.Of(ikki).CooldownRemaining = 0f;
            IkkiF.Of(ikki).Used = false;
            Unlock(ikki, IkkiTalents.ShuraStride);
            Unlock(ikki, IkkiTalents.CursedShura);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.AreEqual(740f, ikki.CurrentMoveSpeed, 1e-3f);
            Run(3.05);
            var drain = IkkiShuraDrainModifier.Of(ikki);
            Assert.AreEqual(3, drain.Stacks);
            Assert.AreEqual(740f - 3f * IkkiTalents.CursedShuraMoveSpeedDrainPerStack, ikki.CurrentMoveSpeed, 1e-3f);
            drain.Stacks = 400;
            Assert.AreEqual(0f, ikki.CurrentMoveSpeed, 1e-3f, "MoveSpeedAbsolute must clamp at 0 instead of falling back");
            sim.Dispel(ikki, strong: true, buffs: false, debuffs: true);
            Assert.AreEqual(0f, ikki.CurrentMoveSpeed, 1e-3f, "Drain debuff must not be dispelled");
        }

        [Test]
        public void White3_KeenEdge_RaisesQDamageRadiusAndLowersCooldown()
        {
            var q = (IkkiQ)ikki.Abilities[0];
            Assert.AreEqual(3.5f, q.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(260f, q.RangeHintFor(ikki), 1e-3f);

            // 280u misses base 260u Q radius.
            enemy.Position = new Vector2(280f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.05);
            Assert.AreEqual(4000f, enemy.Health, 1e-2f);
            Assert.That(q.CooldownRemaining, Is.InRange(3.2f, 3.5f));

            Run(0.3);
            q.CooldownRemaining = 0f;
            Unlock(ikki, IkkiTalents.KeenEdge);
            Assert.AreEqual(3.0f, q.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(290f, q.RangeHintFor(ikki), 1e-3f);

            // 280u hits expanded 290u Q radius for 2.2425x Agi and 3.0 s CD.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(q.CastTime + 0.05);
            float expected = 65f * 2.2425f * (1f - enemy.MagicResistance);
            Assert.AreEqual(4000f - expected, enemy.Health, 1e-2f);
            Assert.That(q.CooldownRemaining, Is.InRange(2.7f, 3.0f));
        }

        [Test]
        public void White4_PiercingLunge_ScalesWCooldownDashRangeAndAllDamagePaths()
        {
            IkkiD.Of(enemy).Radius = 0f;
            var w = (IkkiW)ikki.Abilities[1];
            Assert.AreEqual(18f, w.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(650f, w.RangeHintFor(ikki), 1e-3f);

            Unlock(ikki, IkkiTalents.PiercingLunge);
            Assert.AreEqual(15f, w.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(775f, w.RangeHintFor(ikki), 1e-3f);

            float expected = 65f * 2.5975625f * (1f - enemy.MagicResistance);
            Assert.AreEqual(expected, w.EstimateDashHitDamage(sim, ikki, null, enemy), 1e-2f);

            // Enemy at 950u is beyond dash travel (775u) but inside end strike (775 + 260 = 1035u).
            enemy.Position = new Vector2(950f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(IkkiW.StanceTime + 775f / w.DashSpeed + 0.05);
            Assert.AreEqual(775f, ikki.Position.X, 2f);
            Assert.AreEqual(4000f - expected, enemy.Health, 1e-2f, "W end strike deals 2.5975625x Agi");
            Assert.That(w.CooldownRemaining, Is.InRange(14.0f, 15.0f));

            // Direct dash hit also deals 2.5975625x Agi.
            Run(0.3);
            w.CooldownRemaining = 0f;
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(300f, 0f);
            enemy.Health = 4000f;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Run(IkkiW.StanceTime + 0.25);
            Assert.AreEqual(4000f - expected, enemy.Health, 1e-2f, "W dash hit deals 2.5975625x Agi");
        }

        [Test]
        public void White5_ElusiveShadow_LowersECooldownExtendsInvisAndBoostsE2Damage()
        {
            IkkiD.Of(enemy).Radius = 0f;
            var e = (IkkiE)ikki.Abilities[2];
            var ee = (IkkiEE)ikki.Abilities[3];
            Assert.AreEqual(22f, e.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(1.0f, e.EffectiveInvisibilityDuration(ikki), 1e-3f);
            Assert.AreEqual(3.176875f, ee.EffectiveDamageMultiplier(ikki), 1e-3f);

            Unlock(ikki, IkkiTalents.ElusiveShadow);
            Assert.AreEqual(19f, e.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(1.5f, e.EffectiveInvisibilityDuration(ikki), 1e-3f);
            Assert.AreEqual(3.700125f, ee.EffectiveDamageMultiplier(ikki), 1e-3f);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(19f, e.CooldownRemaining, 1e-3f);
            Assert.IsTrue(ikki.IsInvisible);
            Run(1.2);
            Assert.IsTrue(ikki.IsInvisible, "E invisibility lasts 1.5 s");
            Run(0.4);
            Assert.IsFalse(ikki.IsInvisible);

            // E2 deals 3.700125x Agi.
            e.CooldownRemaining = 0f;
            enemy.Position = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, enemy.Position)));
            Run(0.18);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero)));
            Run(IkkiEE.StrikeTime + 0.05);
            float expected = 65f * 3.700125f * (1f - enemy.MagicResistance);
            Assert.AreEqual(4000f - expected, enemy.Health, 1e-2f);
        }

        [Test]
        public void White6_MasterPages_ScalesBookCooldownsDashDistancesCastRangeAndELeash()
        {
            IkkiD.Of(enemy).Radius = 0f;
            var book = IkkiR.Of(ikki);
            var bq = book.Dashes[0];
            var bw = book.Dashes[1];
            var be = book.Dashes[2];

            Assert.AreEqual(10f, bq.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(550f, bq.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(550f, bw.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(600f, be.UnitCastRangeFor(ikki), 1e-3f);
            Assert.AreEqual(600f, be.RangeHintFor(ikki), 1e-3f);

            // Without MasterPages, enemy at 650u triggers pending chase instead of immediate Book E.
            enemy.Position = new Vector2(650f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsTrue(ikki.HasPendingCast);
            Assert.IsNull(ikki.Dash);
            sim.Apply(ikki, Order.Stop());

            Unlock(ikki, IkkiTalents.MasterPages);
            Assert.AreEqual(7.5f, bq.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(7.5f, bw.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(7.5f, be.EffectiveCooldown(ikki), 1e-3f);
            Assert.AreEqual(650f, bq.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(650f, bw.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(700f, be.UnitCastRangeFor(ikki), 1e-3f);
            Assert.AreEqual(700f, be.RangeHintFor(ikki), 1e-3f);

            // With MasterPages, Book E casts immediately at 650u, sets 7.5 s CD, and uses 875u (1.25x) tracking leash.
            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(2, enemy.Id, enemy.Position)));
            Assert.IsFalse(ikki.HasPendingCast);
            Assert.IsNotNull(ikki.Dash);
            Assert.AreEqual(700f * IkkiBookDash.MaxPursuitMultiplier / be.Speed, ikki.Dash.Params.Duration, 1e-3f);
            Assert.AreEqual(700f * IkkiBookDash.MaxPursuitMultiplier, ikki.Dash.MaxTrackDistance, 1e-3f);
            Assert.AreEqual(7.5f, be.CooldownRemaining, 1e-3f);
            Run(0.8);

            // Book Q dashes 650u forward with 7.5 s CD.
            ikki.Position = Vector2.Zero;
            enemy.Position = new Vector2(2000f, 0f);
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(650f, ikki.Dash.Destination.X, 1e-2f);
            Assert.AreEqual(7.5f, bq.CooldownRemaining, 1e-3f);
            Run(0.6);
            Assert.AreEqual(650f, ikki.Position.X, 2f);

            // Book W dashes 650u backward with 7.5 s CD.
            ikki.Position = Vector2.Zero;
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(-650f, ikki.Dash.Destination.X, 1e-2f);
            Assert.AreEqual(7.5f, bw.CooldownRemaining, 1e-3f);
            Run(1.0);
            Assert.AreEqual(-650f, ikki.Position.X, 2f);
        }

        [Test]
        public void White7_FirstLevelEye_ExpandsDRadiusSlowDurationAndLowersTCooldown()
        {
            var d = IkkiD.Of(ikki);
            var t = IkkiT.Of(ikki);
            Assert.AreEqual(750f, d.EffectiveRadius(ikki), 1e-3f);
            Assert.AreEqual(750f, d.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(1.0f, d.EffectiveSlowDuration(ikki), 1e-3f);
            Assert.AreEqual(50f, t.EffectiveCooldown(ikki), 1e-3f);

            // 850u misses base 750u D radius.
            enemy.Position = new Vector2(850f, 0f);
            var pMiss = sim.LaunchProjectile(enemy, null, Vector2.UnitX, 400f, 1000f, 3f);
            Assert.AreEqual(-1, pMiss.Clock.SlowOwnerId);

            Unlock(ikki, IkkiTalents.FirstLevelEye);
            Assert.AreEqual(900f, d.EffectiveRadius(ikki), 1e-3f);
            Assert.AreEqual(900f, d.RangeHintFor(ikki), 1e-3f);
            Assert.AreEqual(1.25f, d.EffectiveSlowDuration(ikki), 1e-3f);
            Assert.AreEqual(42f, t.EffectiveCooldown(ikki), 1e-3f);

            // 850u procs expanded 900u D radius with 1.25 s slow duration.
            var pHit = sim.LaunchProjectile(enemy, null, Vector2.UnitX, 400f, 1000f, 3f);
            Assert.AreEqual(ikki.Id, pHit.Clock.SlowOwnerId);
            Assert.AreEqual(1.25f, pHit.Clock.SlowRemaining, 1e-3f);

            // Casting T starts 42 s cooldown.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, Vector2.Zero)));
            Run(t.CastTime + 0.02);
            Assert.That(t.CooldownRemaining, Is.InRange(41.5f, 42.0f));
        }

        [Test]
        public void WhiteTalents_AllEightUnlockAndRoundTripThroughSnapshot()
        {
            for (int i = 0; i < TalentCatalog.WhiteCount; i++) Unlock(ikki, i);
            Assert.AreEqual(8, TalentCatalog.CountUnlocked(ikki.TalentMask, TalentTier.White, Loadouts.Ikki));

            var mirror = new Simulation(isAuthority: false);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            var m = mirror.GetUnit(ikki.Id);
            Assert.AreEqual(ikki.TalentMask, m.TalentMask);
            Assert.AreEqual(77f, m.Agility, 1e-3f);
            Assert.AreEqual(4300f, m.MaxHealth, 1e-3f);
            Assert.AreEqual(340f, m.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(3.0f, m.Abilities[0].EffectiveCooldown(m), 1e-3f);
            Assert.AreEqual(290f, m.Abilities[0].RangeHintFor(m), 1e-3f);
            Assert.AreEqual(15f, m.Abilities[1].EffectiveCooldown(m), 1e-3f);
            Assert.AreEqual(775f, m.Abilities[1].RangeHintFor(m), 1e-3f);
            Assert.AreEqual(19f, m.Abilities[2].EffectiveCooldown(m), 1e-3f);
            Assert.AreEqual(7.5f, IkkiR.Of(m).Dashes[2].EffectiveCooldown(m), 1e-3f);
            Assert.AreEqual(700f, IkkiR.Of(m).Dashes[2].UnitCastRangeFor(m), 1e-3f);
            Assert.AreEqual(900f, IkkiD.Of(m).EffectiveRadius(m), 1e-3f);
            Assert.AreEqual(42f, IkkiT.Of(m).EffectiveCooldown(m), 1e-3f);
        }
    }
}
