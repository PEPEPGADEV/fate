using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    /// <summary>T (the automatic, the rifle, the gatling) and F (the fog and the double).</summary>
    public sealed partial class LancelotTests
    {
        const int F = 4, T = 6;

        static void DrawGun(Simulation sim, Unit me, LancelotWeapon expected)
        {
            LancelotArmory.Of(me).CooldownRemaining = 0f;
            Assert.IsTrue(Press(sim, me, T, new Vector2(500f, 0f)));
            SimTest.StepSeconds(sim, LancelotArmory.Of(me).CastTime + 0.05f);
            Assert.AreEqual(expected, LancelotD.Of(me).Weapon);
        }

        static float Mult(Unit me, Unit enemy, float before) => (before - enemy.Health) / me.ownerSim.EstimateHitDamage(me, enemy, me.Strength, magical: true);

        [Test]
        public void Armory_DrawsTheGunsByTurns_AndEachHasItsOwnButtons()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            Spawn(sim, 1, 1500f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            Assert.IsInstanceOf<LancelotBurst>(sim.ActiveForm(me, 0));
            Assert.IsInstanceOf<LancelotSlideFire>(sim.ActiveForm(me, 2));
            Assert.IsInstanceOf<LancelotMagazine>(sim.ActiveForm(me, 4));
            int armory = Loadouts.Slots(me.Loadout)[T];
            Assert.IsInstanceOf<LancelotGatling>(sim.ActiveForm(me, armory));
            SimTest.RoundTrip(sim);

            LancelotD.Of(me).Drop();
            DrawGun(sim, me, LancelotWeapon.Rifle);
            Assert.IsInstanceOf<LancelotPierceShot>(sim.ActiveForm(me, 0));
            Assert.IsInstanceOf<LancelotRecoil>(sim.ActiveForm(me, 2));
            Assert.IsInstanceOf<LancelotR>(sim.ActiveForm(me, 4));
            LancelotD.Of(me).Drop();
            DrawGun(sim, me, LancelotWeapon.Automatic);
        }

        [Test]
        public void Burst_FiresOnTheMove_AndAStunAfterTheFirstBulletSpendsTheButton()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 400f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            var burst = (LancelotBurst)sim.ActiveForm(me, 0);
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            sim.Apply(me, Order.Move(new Vector2(0f, 600f)));
            SimTest.StepSeconds(sim, 0.5f);
            Assert.Greater(me.Position.Y, 20f, "He walks while he fires.");
            Assert.Greater(Vector2.Dot(me.Facing, Vector2.UnitX), 0.9f, "And looks where the barrel does.");
            SimTest.RoundTrip(sim);
            sim.Apply(me, Order.Aim(enemy.Position));
            SimTest.StepSeconds(sim, 1.2f);
            Assert.IsNull(me.Casting);
            Assert.Less(enemy.Health, hp);
            Assert.LessOrEqual(Mult(me, enemy, hp), burst.Shots * burst.DamageMultiplier + 0.01f);
            Assert.IsTrue(LancelotD.Of(me).IsSpent(LancelotButton.Hit));

            LancelotD.Of(me).Drop();
            LancelotArmory.Of(me).ResetSnapshotState();
            DrawGun(sim, me, LancelotWeapon.Automatic);
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, 0.08f);
            sim.CancelCast(me, startCooldown: true);
            Assert.IsFalse(LancelotD.Of(me).IsSpent(LancelotButton.Hit), "No bullet yet: the button stays.");
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, 0.4f);
            sim.ApplyModifier<StunModifier>(me, enemy, 0.2f);
            sim.Step();
            Assert.IsNull(me.Casting);
            Assert.IsTrue(LancelotD.Of(me).IsSpent(LancelotButton.Hit));
        }

        [Test]
        public void Burst_FindsTheEnemyInRange_AndFollowsTheCursorWithoutOne()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 400f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            var burst = (LancelotBurst)sim.ActiveForm(me, 0);
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, new Vector2(0f, 500f)));
            SimTest.StepSeconds(sim, 0.5f);
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 1.4f);
            Assert.AreEqual(burst.Shots * burst.DamageMultiplier, Mult(me, enemy, hp), 0.02f, "The cursor looks away, the bullets do not.");

            LancelotD.Of(me).Drop();
            LancelotArmory.Of(me).ResetSnapshotState();
            enemy.Position = new Vector2(burst.Distance + 200f, 0f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, new Vector2(0f, 500f)));
            SimTest.StepSeconds(sim, 0.6f);
            Assert.Greater(Vector2.Dot(me.Facing, Vector2.UnitY), 0.9f);
            Assert.AreEqual(hp, enemy.Health);
        }

        [Test]
        public void Magazine_OneEnemyTakesNoMoreThanR_AndTheGunIsGone()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 110f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, R, enemy.Position));
            SimTest.StepSeconds(sim, 1.1f);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            Assert.AreEqual(LancelotR.Of(me).DamageMultiplier, Mult(me, enemy, hp), 0.02f);
            SimTest.RoundTrip(sim);
        }

        [Test]
        public void Magazine_KeepsTheLineOfThePress_HoweverTheCursorMoves()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var ahead = Spawn(sim, 1, 500f);
            var aside = Spawn(sim, 1, 0f);
            aside.Position = new Vector2(0f, 500f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            float hp = ahead.Health, other = aside.Health;
            Assert.IsTrue(Press(sim, me, R, ahead.Position));
            for (int i = 0; i < 60; i++)
            {
                sim.Apply(me, Order.Aim(aside.Position));
                sim.Step();
            }
            Assert.AreEqual(other, aside.Health, "He cannot turn with the burst.");
            Assert.AreEqual(LancelotR.Of(me).DamageMultiplier, Mult(me, ahead, hp), 0.02f);
        }

        [Test]
        public void Slide_GoesAnyWay_AndShootsTheEnemy()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 400f);
            DrawGun(sim, me, LancelotWeapon.Automatic);
            float hp = enemy.Health;
            var slide = (LancelotSlideFire)sim.ActiveForm(me, 2);
            Assert.IsTrue(Press(sim, me, E, new Vector2(0f, 400f)));
            SimTest.StepSeconds(sim, 0.2f);
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 0.8f);
            Assert.AreEqual(400f, me.Position.Y, 15f);
            Assert.AreEqual(slide.Shots * slide.DamageMultiplier, Mult(me, enemy, hp), 0.02f);
            Assert.Greater(me.Abilities[2].CooldownRemaining, 0f);
        }

        [Test]
        public void Rifle_PiercesTheLine_RecoilsBack_AndBlowsUpAtTheCursor()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var near = Spawn(sim, 1, 200f);
            var far = Spawn(sim, 1, 1000f);
            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Rifle);
            float a = near.Health, b = far.Health;
            Assert.IsTrue(Press(sim, me, Q, far.Position));
            SimTest.StepSeconds(sim, 0.9f);
            var shot = (LancelotPierceShot)sim.ActiveForm(me, 0);
            Assert.AreEqual(shot.DamageMultiplier, Mult(me, near, a), 0.02f);
            Assert.AreEqual(shot.DamageMultiplier, Mult(me, far, b), 0.02f);

            a = near.Health;
            Assert.IsTrue(Press(sim, me, E, near.Position));
            SimTest.StepSeconds(sim, 0.8f);
            Assert.Less(near.Health, a);
            Assert.Less(me.Position.X, -400f);
            Assert.Greater(Vector2.Dot(me.Facing, Vector2.UnitX), 0.9f);

            me.SnapPosition(new Vector2(0f, 0f));
            near.SnapPosition(new Vector2(500f, 150f));
            far.SnapPosition(new Vector2(500f, -150f));
            a = near.Health;
            b = far.Health;
            Assert.IsTrue(Press(sim, me, R, new Vector2(500f, 0f)));
            SimTest.StepSeconds(sim, 1.2f);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            Assert.Less(near.Health, a);
            Assert.Less(far.Health, b);
            SimTest.RoundTrip(sim);
        }

        [Test]
        public void Gatling_BurnsTheButtonsThatAreLeft_AndTheSecondPressLetsGo()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 500f);
            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Rifle);
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, 1f);
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, T, enemy.Position));
            var gun = (LancelotGatling)me.Casting;
            Assert.IsNotNull(gun);
            Assert.AreEqual(2 * gun.ShotsPerButton, gun.ShotsFor(me), "One of the three buttons was used.");
            SimTest.StepSeconds(sim, gun.CastTimeFor(me) + 0.4f);
            Assert.IsNull(me.Casting);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            Assert.AreEqual(2 * gun.ShotsPerButton * gun.DamageMultiplier, Mult(me, enemy, hp), 0.02f);

            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Automatic);
            Assert.IsTrue(Press(sim, me, T, enemy.Position));
            Press(sim, me, T, enemy.Position);
            Assert.AreSame(gun, me.Casting, "A double press does not waste the gun.");
            SimTest.StepSeconds(sim, 1.2f);
            SimTest.RoundTrip(sim);
            Assert.IsTrue(Press(sim, me, T, enemy.Position));
            Assert.IsNull(me.Casting);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
        }

        [Test]
        public void Gun_PutsTheTrophyOnHisBack_WithTheButtonsItHasLost()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 2000f);
            var me = WithTrophy(sim, enemy);
            Assert.IsTrue(Press(sim, me, Q, new Vector2(300f, 0f)));
            SimTest.StepSeconds(sim, 1.5f);
            var d = LancelotD.Of(me);
            Assert.IsTrue(d.IsSpent(LancelotButton.Hit));
            DrawGun(sim, me, LancelotWeapon.Automatic);
            Assert.IsTrue(d.HasReserve);
            Assert.AreEqual(3, d.ButtonsLeft);
            SimTest.RoundTrip(sim);
            d.Drop();
            sim.Step();
            Assert.AreEqual(LancelotWeapon.Trophy, d.Weapon);
            Assert.IsTrue(d.IsSpent(LancelotButton.Hit), "The way through T gives no fresh buttons.");
            Assert.IsFalse(d.IsSpent(LancelotButton.Throw));
        }

        [Test]
        public void Automatic_TurnsTheBasicAttackIntoAShot()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var armory = LancelotArmory.Of(me);
            Assert.IsFalse(armory.IsRangedBasicAttackActive(me));
            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Automatic);
            Assert.IsTrue(armory.IsRangedBasicAttackActive(me));
            var enemy = Spawn(sim, 1, 400f);
            float hp = enemy.Health;
            Assert.IsTrue(armory.TryFireRangedBasicAttack(sim, me, enemy));
            SimTest.StepSeconds(sim, 0.4f);
            Assert.Less(enemy.Health, hp);
            LancelotD.Of(me).Drop();
            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Rifle);
            Assert.IsFalse(armory.IsRangedBasicAttackActive(me));
        }

        [Test]
        public void Fog_HidesHimFromAimingUntilTheFirstDamage_ThenOnlyHisHealth()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 600f);
            var ally = Spawn(sim, 0, -300f);
            Assert.IsTrue(me.IsVeiled);
            Assert.IsTrue(sim.HidesFromAiming(me, enemy));
            Assert.IsFalse(sim.HidesFromAiming(me, ally));
            Assert.IsTrue(sim.CanHitEnemy(enemy, me), "Skills without a target still hit him.");

            sim.ApplyDamage(enemy, me, 1f);
            Assert.IsFalse(me.IsVeiled);
            Assert.IsFalse(sim.HidesFromAiming(me, enemy));
            Assert.IsTrue(me.HidesHealthFrom(enemy));
            Assert.IsFalse(enemy.IsVeiled, "Dealing damage lifts the veil too.");
            Assert.IsFalse(SimTest.RoundTrip(sim).GetUnit(me.Id).IsVeiled);
            enemy.SnapPosition(new Vector2(150f, 0f));
            Assert.IsFalse(me.HidesHealthFrom(enemy), "Point blank reads it.");
            LancelotFog.Of(me).OnRoundReset(sim, me);
            Assert.IsTrue(me.IsVeiled);
        }

        [Test]
        public void Double_WalksAhead_BurstsFromTheFirstHit_AndHeIsInvisible()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 1500f);
            Assert.IsTrue(Press(sim, me, F, new Vector2(1000f, 0f)));
            sim.Step();
            Assert.IsTrue(me.IsInvisible);
            var fog = LancelotFog.Of(me);
            var twin = sim.GetUnit(fog.DoubleId);
            Assert.IsNotNull(twin);
            SimTest.StepSeconds(sim, 0.5f);
            Assert.Greater(twin.Position.X, 80f);
            Assert.IsTrue(twin.HidesHealthFrom(enemy), "The double hides its health like he does.");
            Assert.IsTrue(sim.HidesFromAiming(twin, enemy));
            SimTest.RoundTrip(sim);
            sim.ApplyDamage(enemy, twin, 5f);
            sim.Step();
            Assert.IsFalse(twin.IsAlive);
            Assert.AreEqual(-1, fog.DoubleId);
            Assert.IsTrue(me.IsInvisible);
            SimTest.StepSeconds(sim, fog.InvisibleDuration);
            Assert.IsFalse(me.IsInvisible);

            fog.CooldownRemaining = 0f;
            Assert.IsTrue(Press(sim, me, F, new Vector2(1000f, 0f)));
            SimTest.StepSeconds(sim, fog.DoubleDuration + 0.1f);
            Assert.IsFalse(twin.IsAlive, "It fades by itself.");
        }

        [Test]
        public void Madness_ClosesTheGunsAndTheFog()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            LancelotD.Of(me).DrawGun(me, LancelotWeapon.Automatic);
            Assert.IsTrue(sim.Apply(me, Order.Cast(Loadouts.Slots(me.Loadout)[7], new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, LancelotMadness.Of(me).CastTime + 0.1f);
            Assert.IsNotNull(LancelotMadness.FormOf(me));
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            Assert.IsFalse(Press(sim, me, T, new Vector2(300f, 0f)));
            Assert.IsFalse(Press(sim, me, F, new Vector2(300f, 0f)));
            Assert.IsFalse(me.HidesHealthFromEnemies, "Madness burns the fog away.");
        }
    }
}
