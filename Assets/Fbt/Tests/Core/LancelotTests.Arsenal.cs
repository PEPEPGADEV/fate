using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    // Bare Q, D with full hands, the spare trophy, and E and R by the kind of the stolen weapon.
    public sealed partial class LancelotTests
    {
        [Test]
        public void BareQ_BringsTheEnemyAndSlams_AndAStunBreaksIt()
        {
            float Damage(bool stunned, out float x)
            {
                var sim = new Simulation { Nav = Street() };
                var me = Spawn(sim, 0, 0f);
                var enemy = Spawn(sim, 1, 400f, Loadouts.Proto);
                var q = LancelotQ.Of(me);
                Assert.IsTrue(Press(sim, me, Q, enemy.Position));
                for (int i = 0; i < 60 && !q.IsHolding; i++) sim.Step();
                Assert.AreEqual(enemy.Id, q.VictimId);
                Assert.IsTrue(enemy.IsStunned);
                SimTest.RoundTrip(sim);
                if (stunned) sim.ApplyModifier<StunModifier>(me, enemy, 0.2f);
                SimTest.StepSeconds(sim, 0.8f);
                Assert.IsFalse(q.IsHolding);
                x = enemy.Position.X;
                return 20000f - enemy.Health;
            }
            var data = LancelotQ.FromData();
            float full = Damage(false, out float near), broken = Damage(true, out _);
            Assert.Less(near, 330f);
            Assert.AreEqual((data.DamageMultiplier + data.SlamMultiplier) / data.DamageMultiplier, full / broken, 0.02f);
        }

        [Test]
        public void BareE_WhileTheCablesFly_TakesTheEnemyFromQ()
        {
            var data = LancelotE.FromData();
            for (float x = 200f; x <= 400f; x += 50f)
            {
                var sim = new Simulation { Nav = Street() };
                var me = Spawn(sim, 0, 0f);
                var enemy = Spawn(sim, 1, x, Loadouts.Proto);
                var q = LancelotQ.Of(me);
                var e = LancelotE.Of(me);
                Assert.IsTrue(Press(sim, me, Q, enemy.Position));
                SimTest.StepSeconds(sim, q.CastTime + 0.02f);
                Assert.IsFalse(q.IsHolding);
                Assert.IsTrue(Press(sim, me, E, enemy.Position));
                for (int i = 0; i < 90 && !e.IsDragging; i++) sim.Step();
                Assert.AreEqual(enemy.Id, e.VictimId, $"At {x}.");
                Assert.IsFalse(q.IsHolding);
                float hp = enemy.Health;
                SimTest.StepSeconds(sim, data.DragDuration + 0.05f);
                Assert.Less(enemy.Health, hp, $"The ground blow lands at {x}.");
                Assert.IsTrue(enemy.IsStunned);
            }
        }

        [Test]
        public void BareE_RunsItsWholeLength_DragsTheFirstEnemy_AndAStunBreaksIt()
        {
            var data = LancelotE.FromData();
            var empty = new Simulation { Nav = Street() };
            var alone = Spawn(empty, 0, 0f);
            Assert.IsTrue(Press(empty, alone, E, new Vector2(100f, 0f)));
            SimTest.StepSeconds(empty, 0.8f);
            Assert.AreEqual(data.Distance, alone.Position.X, 15f, "The lunge runs past the cursor.");

            float Damage(bool stunned, out float x)
            {
                var sim = new Simulation { Nav = Street() };
                var me = Spawn(sim, 0, 0f);
                var enemy = Spawn(sim, 1, 400f, Loadouts.Proto);
                Spawn(sim, 1, 560f, Loadouts.Proto);
                var e = LancelotE.Of(me);
                // The cursor is in front of the enemy: the first one on the way is taken all the same.
                Assert.IsTrue(Press(sim, me, E, new Vector2(100f, 0f)));
                for (int i = 0; i < 60 && !e.IsDragging; i++) sim.Step();
                Assert.AreEqual(enemy.Id, e.VictimId);
                Assert.IsTrue(enemy.IsStunned);
                SimTest.RoundTrip(sim);
                if (stunned) sim.ApplyModifier<StunModifier>(me, enemy, 0.2f);
                SimTest.StepSeconds(sim, data.DragDuration + 0.1f);
                Assert.IsFalse(e.IsDragging);
                Assert.AreEqual(!stunned, enemy.IsStunned);
                x = enemy.Position.X;
                return 20000f - enemy.Health;
            }
            float full = Damage(false, out float far), broken = Damage(true, out float near);
            Assert.Greater(far, near + 60f);
            Assert.AreEqual((data.DamageMultiplier + data.SlamMultiplier) / data.DamageMultiplier, full / broken, 0.02f);
        }

        [Test]
        public void ClubInHand_DThrowsIt_AndTakesTheNextPropWithFreshButtons()
        {
            foreach (var second in new[] { MapPropKind.Tire, MapPropKind.Bench })
            {
                var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.Tire, 0f), Prop(1, second, 60f)) };
                var me = Spawn(sim, 0, 0f);
                var enemy = Spawn(sim, 1, 700f, Loadouts.Proto);
                var d = LancelotD.Of(me);
                Assert.IsTrue(Press(sim, me, D, new Vector2(0f, 200f)));
                SimTest.StepSeconds(sim, d.CastTime + 0.05f);
                Assert.IsTrue(Press(sim, me, Q, new Vector2(300f, 0f)));
                SimTest.StepSeconds(sim, 0.8f);
                Assert.IsTrue(d.IsSpent(LancelotButton.Hit));
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, D, enemy.Position));
                SimTest.StepSeconds(sim, d.Hurl.CastTime + 0.05f);
                Assert.AreEqual(1, d.Prop.Id);
                Assert.AreEqual(second, d.Prop.Kind);
                Assert.IsFalse(d.IsSpent(LancelotButton.Hit));
                Assert.AreEqual(MapPropKind.Tire, d.Hurl.Prop.Kind, "The old one flies.");
                Assert.AreEqual(second == MapPropKind.Tire, d.IsLight);
                SimTest.RoundTrip(sim);
                SimTest.StepSeconds(sim, 0.6f);
                Assert.Less(enemy.Health, hp);
            }
        }

        [Test]
        public void FullHands_DHurlsAProp_AndASecondCatchWaitsOnTheBack()
        {
            var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.Hydrant, 0f)) };
            var owner = Spawn(sim, 1, -1500f, Loadouts.Ikki);
            var enemy = Spawn(sim, 1, 500f, Loadouts.Zenitsu);
            var me = WithTrophy(sim, owner);
            var d = LancelotD.Of(me);
            Assert.IsInstanceOf<LancelotHurl>(sim.ActiveForm(me, 3));
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, D, enemy.Position));
            sim.Step();
            SimTest.RoundTrip(sim);
            Assert.IsFalse(sim.IsMapPropAvailable(0));
            SimTest.StepSeconds(sim, d.Hurl.CastTime + 0.5f);
            Assert.Less(enemy.Health, hp);
            Assert.AreEqual(owner.Id, d.TrophyOwnerId, "The weapon stays in his hands.");
            Assert.AreEqual(0, d.UsedBeforeThrow);
            Assert.IsFalse(Press(sim, me, D, enemy.Position) && me.Casting != null, "It has a cooldown.");

            d.TakeTrophy(me, enemy);
            Assert.AreEqual(owner.Id, d.TrophyOwnerId);
            Assert.AreEqual(enemy.Id, d.ReserveOwnerId);
            SimTest.RoundTrip(sim);
            Assert.IsTrue(Press(sim, me, R, owner.Position));
            SimTest.StepSeconds(sim, LancelotR.Of(me).CastTimeFor(me) + 0.1f);
            Assert.AreEqual(enemy.Id, d.TrophyOwnerId, "It comes to hand by itself.");
            Assert.AreEqual(Loadouts.Zenitsu, d.TrophyLoadout);
            Assert.IsFalse(d.HasReserve);
        }

        [Test]
        public void EveryHero_EAndRWorkByTheirKind_AndStateSurvivesTheWire()
        {
            foreach (var loadout in Loadouts.SandboxHeroes)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 320f, loadout);
                var me = WithTrophy(sim, enemy);
                var form = sim.ActiveForm(me, 2);
                Assert.IsInstanceOf<LancelotWeaponAbility>(form, loadout);
                Assert.IsNotInstanceOf<LancelotTechnique>(sim.ActiveForm(me, Loadouts.Slots(me.Loadout)[R]), loadout);
                Assert.IsTrue(Press(sim, me, E, enemy.Position), loadout);
                float hp = enemy.Health;
                for (int i = 0; i < 70; i++)
                {
                    sim.Step();
                    if (i % 6 == 0) SimTest.RoundTrip(sim);
                }
                Assert.IsTrue(LancelotD.Of(me).IsSpent(LancelotButton.Move), loadout);
                Assert.Less(enemy.Health, hp, loadout);
                SimTest.StepSeconds(sim, 1f);
                hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, R, enemy.Position), loadout);
                for (int i = 0; i < 70; i++)
                {
                    sim.Step();
                    if (i % 6 == 0) SimTest.RoundTrip(sim);
                }
                Assert.Less(enemy.Health, hp, loadout);
                Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon, loadout);
            }
        }

        [Test]
        public void SecondPressOfE_KnifeGoesAgain_AndIkkisShadowBringsHimBack()
        {
            float Two(string loadout, Vector2 second)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, -1500f, loadout);
                var me = WithTrophy(sim, enemy);
                Assert.IsTrue(Press(sim, me, E, new Vector2(900f, 0f)));
                SimTest.StepSeconds(sim, 0.5f);
                Assert.Greater(me.Position.X, 250f);
                SimTest.RoundTrip(sim);
                Assert.IsTrue(Press(sim, me, E, second), loadout);
                SimTest.StepSeconds(sim, 0.4f);
                Assert.IsFalse(((LancelotTwoPress)sim.ActiveForm(me, 2)).AwaitsSecondPress(me));
                Assert.IsNull(me.Casting);
                return me.Position.X;
            }
            float step = LancelotKnifeStep.FromData().Distance;
            Assert.AreEqual(step * 2f, Two(Loadouts.TohnoShiki, new Vector2(900f, 0f)), 20f);
            Assert.AreEqual(0f, Two(Loadouts.Ikki, new Vector2(900f, 0f)), 5f);
        }

        [Test]
        public void Ram_LeavesTheEnemyAheadOfHim_AndAWallStuns()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 250f, Loadouts.MetalBat);
            var me = WithTrophy(sim, enemy);
            Assert.IsTrue(Press(sim, me, E, enemy.Position));
            SimTest.StepSeconds(sim, 0.8f);
            Assert.Greater(enemy.Position.X, me.Position.X + 60f);
            Assert.IsFalse(enemy.IsStunned);

            sim = new Simulation { Nav = Street() };
            enemy = Spawn(sim, 1, 1850f, Loadouts.MetalBat);
            me = WithTrophy(sim, enemy, 1500f);
            Assert.IsTrue(Press(sim, me, E, enemy.Position));
            SimTest.StepSeconds(sim, 0.5f);
            Assert.IsTrue(enemy.IsStunned);
        }

        [Test]
        public void ThrownTrophies_DoWhatTheirKindDoes()
        {
            (float first, float second, Vector2 at, Unit me, Unit enemy, Simulation sim) Throw(string loadout, Vector2 otherAt)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 600f, loadout);
                var other = sim.Spawn(1, otherAt, 20000f, 325f, Loadouts.Proto);
                var me = WithTrophy(sim, enemy);
                Assert.IsTrue(Press(sim, me, R, enemy.Position));
                for (int i = 0; i < 60; i++)
                {
                    sim.Step();
                    if (i % 5 == 0) SimTest.RoundTrip(sim);
                }
                return (20000f - enemy.Health, 20000f - other.Health, enemy.Position, me, enemy, sim);
            }
            var data = LancelotR.FromData();
            var behind = new Vector2(950f, 0f);
            var beside = new Vector2(600f, 170f);
            var sword = Throw(Loadouts.Okada, behind); // Ikki slows whatever flies at him
            Assert.Greater(sword.first, 0f);
            Assert.Greater(sword.second, 0f, "A sword goes through.");
            Assert.AreEqual(0f, Throw(Loadouts.LiShuwen, behind).second, "The double stops in its owner.");
            Assert.Greater(Throw(Loadouts.LeiHeng, beside).second, 0f, "A heavy blade strikes around.");
            Assert.Greater(Throw(Loadouts.Billy, beside).second, 0f, "A gun explodes.");
            Assert.Greater(Throw(Loadouts.MetalBat, new Vector2(600f, 300f)).second, 0f, "A bat bounces.");
            Assert.AreEqual(600f - data.YankDistance, Throw(Loadouts.Hei, new Vector2(-1500f, 0f)).at.X, 30f);

            var vespa = Throw(Loadouts.Vespa, new Vector2(-1500f, 0f));
            Assert.IsNotNull(vespa.enemy.FindModifier<LancelotSlowModifier>());
            Assert.IsInstanceOf<LancelotReelIn>(vespa.sim.ActiveForm(vespa.me, Loadouts.Slots(Loadouts.Lancelot)[R]));
            Assert.IsTrue(Press(vespa.sim, vespa.me, R, Vector2.Zero));
            SimTest.StepSeconds(vespa.sim, 0.5f);
            Assert.Greater(vespa.me.Position.X, 400f);
            Assert.AreEqual(vespa.first, 20000f - vespa.enemy.Health, 1f, "The way to it deals no damage.");
            Assert.IsInstanceOf<LancelotR>(vespa.sim.ActiveForm(vespa.me, Loadouts.Slots(Loadouts.Lancelot)[R]));
        }
    }
}