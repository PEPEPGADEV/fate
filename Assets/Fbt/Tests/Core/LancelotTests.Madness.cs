using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    // G, Madness: the time of the form, its chains, the known skills, the broken guard and the last blow.
    public sealed partial class LancelotTests
    {
        const int G = 7;

        static Unit InMadness(Simulation sim, float x = 0f)
        {
            var me = Spawn(sim, 0, x);
            Assert.IsTrue(Press(sim, me, G, new Vector2(x + 100f, 0f)));
            SimTest.StepSeconds(sim, LancelotMadness.Of(me).CastTime + 0.05f);
            Assert.IsNotNull(LancelotMadness.FormOf(me));
            return me;
        }

        [Test]
        public void Madness_SwapsEveryButton_DropsStolenWeapons_AndEndsByItself()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 2500f, Loadouts.Okada);
            var me = WithTrophy(sim, enemy);
            LancelotD.Of(me).TakeTrophy(me, enemy);
            float strength = me.Strength, resistance = me.MagicResistance;
            Assert.IsTrue(Press(sim, me, G, enemy.Position));
            SimTest.StepSeconds(sim, LancelotMadness.Of(me).CastTime + 0.05f);
            Assert.AreEqual(resistance + LancelotMadness.Of(me).MagicResistance / 100f, me.MagicResistance, 0.001f);
            Assert.Less(me.MagicResistance, 0.6f);

            var kit = LancelotMadness.Of(me);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            Assert.IsFalse(LancelotD.Of(me).HasReserve);
            Assert.AreEqual(strength + kit.Strength, me.Strength, 0.01f, "All the strength comes at once.");
            Assert.IsInstanceOf<LancelotOnslaught>(sim.ActiveForm(me, 0));
            Assert.IsInstanceOf<LancelotCleave>(sim.ActiveForm(me, 1));
            Assert.IsInstanceOf<LancelotPursuit>(sim.ActiveForm(me, 2));
            Assert.IsInstanceOf<LancelotShackle>(sim.ActiveForm(me, 3));
            Assert.IsInstanceOf<LancelotBreak>(sim.ActiveForm(me, 4));
            Assert.IsInstanceOf<LancelotOverload>(sim.ActiveForm(me, Loadouts.Slots(me.Loadout)[G]));
            SimTest.RoundTrip(sim);

            SimTest.StepSeconds(sim, kit.Duration);
            Assert.IsNull(LancelotMadness.FormOf(me));
            Assert.AreEqual(strength, me.Strength, 0.01f);
            Assert.IsInstanceOf<LancelotQ>(sim.ActiveForm(me, 0));
            Assert.Greater(kit.CooldownRemaining, 200f);
        }

        [Test]
        public void Madness_BurnsHisHealth_ButNeverKillsHim_AndWaitsForTheLastBlow()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 2500f);
            var me = InMadness(sim);
            var kit = LancelotMadness.Of(me);
            SimTest.StepSeconds(sim, kit.Overload.MinAge);
            float before = me.Health;
            SimTest.StepSeconds(sim, 1f);
            Assert.AreEqual(me.MaxHealth * kit.HealthBurn / 100f, before - me.Health, me.MaxHealth * 0.002f);
            SimTest.RoundTrip(sim);

            Assert.IsTrue(Press(sim, me, G, enemy.Position));
            sim.Step();
            before = me.Health;
            SimTest.StepSeconds(sim, kit.Overload.CastTime * 0.5f);
            Assert.AreEqual(before, me.Health, "The fire stands still during the last swing.");
            sim.CancelCast(me, startCooldown: false);

            me.Health = 2f;
            StepUntil(sim, () => LancelotMadness.FormOf(me) == null, kit.MaxDuration, "The form ends");
            Assert.IsTrue(me.IsAlive);
            Assert.GreaterOrEqual(me.Health, 1f);
        }

        [Test]
        public void Madness_HitsFeedTheFormUpToItsLimit_AndMissesBurnIt()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 180f);
            var me = InMadness(sim);
            var kit = LancelotMadness.Of(me);
            var form = LancelotMadness.FormOf(me);

            float before = form.Remaining;
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, kit.Onslaught.CastTime + 0.02f);
            Assert.AreEqual(1, kit.Onslaught.Step, "A hit opens the next blow.");
            Assert.Greater(form.Remaining, before);
            SimTest.RoundTrip(sim);

            form.Age = kit.MaxDuration - form.Remaining;
            before = form.Remaining;
            LancelotMadness.Report(sim, me, hit: true);
            Assert.AreEqual(before, form.Remaining, 0.01f, "Never longer than the limit.");

            before = form.Remaining;
            Assert.IsTrue(Press(sim, me, Q, new Vector2(-300f, 0f)));
            SimTest.StepSeconds(sim, kit.Onslaught.CastTime + 0.02f);
            Assert.AreEqual(0, kit.Onslaught.Step, "A miss ends the row.");
            Assert.Greater(kit.Onslaught.CooldownRemaining, 0f);
            Assert.Less(form.Remaining, before - kit.MissLoss);
        }

        [Test]
        public void Onslaught_ThirdBlowThrowsBack_AndTheRowIsOver()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 180f);
            var me = InMadness(sim);
            var row = LancelotMadness.Of(me).Onslaught;
            for (int i = 0; i < 3; i++)
            {
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, Q, enemy.Position), $"Press {i + 1}");
                SimTest.StepSeconds(sim, row.CastTimeFor(me) + 0.02f);
                Assert.Less(enemy.Health, hp, $"Blow {i + 1}");
            }
            Assert.IsNotNull(enemy.Knockback);
            Assert.AreEqual(0, row.Step);
            Assert.IsFalse(Press(sim, me, Q, enemy.Position) && me.Casting == row, "The cooldown has begun.");
        }

        [Test]
        public void Pursuit_HitGivesAnotherDash_UpToThree()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 240f);
            var me = InMadness(sim);
            var row = LancelotMadness.Of(me).Pursuit;
            for (int i = 0; i < 3; i++)
            {
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, E, enemy.Position), $"Press {i + 1}");
                SimTest.StepSeconds(sim, row.CastTime + row.Distance / row.Speed + 0.05f);
                Assert.Less(enemy.Health, hp, $"Dash {i + 1}");
            }
            Assert.AreEqual(0, row.Step);
            Assert.Greater(row.CooldownRemaining, 0f);
        }

        [Test]
        public void Cleave_CutsASkill_RunsToTheEnemy_AndTheSkillNeverPassesFromTheFrontAgain()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 500f);
            var me = InMadness(sim);
            var cleave = LancelotMadness.Of(me).Cleave;
            var lunge = LancelotE.Of(enemy);
            Assert.IsTrue(Press(sim, enemy, E, me.Position));
            SimTest.StepSeconds(sim, lunge.CastTime + 0.03f);
            // The form burns his health by itself, so the question is whether he was hit.
            long hit = me.LastDamagedTick;
            float enemyHp = enemy.Health;
            Assert.IsTrue(Press(sim, me, W, enemy.Position));
            SimTest.StepSeconds(sim, cleave.StanceDuration + 0.1f);
            Assert.AreEqual(hit, me.LastDamagedTick);
            Assert.Less(enemy.Health, enemyHp, "He runs to the enemy and strikes.");
            Assert.AreEqual(1, cleave.KnownCount);
            Assert.IsTrue(cleave.Knows(enemy.Id, IndexOf(enemy, lunge)));
            Assert.Less(Vector2.Distance(me.Position, enemy.Position), 160f);
            SimTest.RoundTrip(sim);

            // The same skill again: no stance, from the front, then from behind.
            LancelotMadness.FormOf(me).Remaining = 20f;
            foreach (bool front in new[] { true, false })
            {
                SimTest.StepSeconds(sim, 1.2f);
                lunge.CooldownRemaining = 0f;
                enemy.SnapPosition(me.Position + new Vector2(300f, 0f), sim.Tick);
                Simulation.Face(me, new Vector2(front ? 1f : -1f, 0f), instant: true);
                me.MoveTarget = null;
                hit = me.LastDamagedTick;
                Assert.IsTrue(Press(sim, enemy, E, me.Position));
                SimTest.StepSeconds(sim, lunge.CastTime + lunge.Distance / lunge.Speed + 0.05f);
                if (front) Assert.AreEqual(hit, me.LastDamagedTick, "He repels it himself.");
                else Assert.Greater(me.LastDamagedTick, hit, "From behind it still lands.");
            }
        }

        static int IndexOf(Unit unit, Ability ability)
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] == ability) return i;
            return -1;
        }

        [Test]
        public void Cleave_EmptyPressCostsTime()
        {
            var sim = new Simulation();
            var me = InMadness(sim);
            var kit = LancelotMadness.Of(me);
            float before = LancelotMadness.FormOf(me).Remaining;
            Assert.IsTrue(Press(sim, me, W, new Vector2(300f, 0f)));
            SimTest.StepSeconds(sim, kit.Cleave.StanceDuration + 0.05f);
            Assert.Less(LancelotMadness.FormOf(me).Remaining, before - kit.MissLoss);
        }

        [Test]
        public void Break_GoesThroughAGuard_AndTheWallStuns()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 1700f);
            var me = InMadness(sim, 1400f);
            var kit = LancelotMadness.Of(me);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, 5, 5f, 360f, ParryKind.None);
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, R, enemy.Position));
            SimTest.StepSeconds(sim, kit.Break.CastTime + 0.35f);
            Assert.IsNull(FindDefense(enemy));
            Assert.Less(enemy.Health, hp);
            Assert.IsTrue(enemy.IsStunned, "Driven into the wall.");
        }

        static DefenseModifier FindDefense(Unit unit)
        {
            foreach (var m in unit.Modifiers)
                if (m is DefenseModifier d) return d;
            return null;
        }

        [Test]
        public void Shackle_DragsCloser_AndDoesNotLetGoFar()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 700f);
            var me = InMadness(sim);
            var shackle = LancelotMadness.Of(me).Shackle;
            Assert.IsTrue(Press(sim, me, D, enemy.Position));
            SimTest.StepSeconds(sim, shackle.CastTime + shackle.Distance / shackle.Speed + 0.25f);
            Assert.IsNotNull(LancelotShackle.HoldOf(me));
            SimTest.RoundTrip(sim);
            sim.Apply(enemy, Order.Move(new Vector2(1900f, 0f)));
            SimTest.StepSeconds(sim, 1.2f);
            Assert.LessOrEqual(Vector2.Distance(me.Position, enemy.Position), shackle.Leash + 2f);
            SimTest.StepSeconds(sim, shackle.HoldDuration - 1.2f + 0.3f);
            Assert.IsNull(LancelotShackle.HoldOf(me));
            Assert.Greater(Vector2.Distance(me.Position, enemy.Position), shackle.Leash + 20f);
        }

        [Test]
        public void Shackle_JerksTheEnemyBack_EveryTimeLancelotWalksAway()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 500f);
            var me = InMadness(sim);
            var shackle = LancelotMadness.Of(me).Shackle;
            Assert.IsTrue(Press(sim, me, D, enemy.Position));
            SimTest.StepSeconds(sim, shackle.CastTime + shackle.Distance / shackle.Speed + 0.1f);
            Assert.IsNotNull(LancelotShackle.HoldOf(me));
            sim.Apply(me, Order.Move(new Vector2(-1900f, 0f)));
            int jerks = 0;
            float farthest = 0f;
            bool flying = false;
            while (LancelotShackle.HoldOf(me) != null)
            {
                SimTest.StepSeconds(sim, Simulation.TickDt);
                float distance = Vector2.Distance(me.Position, enemy.Position);
                farthest = Math.Max(farthest, distance);
                if (enemy.Knockback != null && !flying) jerks++;
                if (enemy.Knockback == null && flying) Assert.Less(distance, shackle.YankStop + 100f, "Jerked close to him.");
                flying = enemy.Knockback != null;
            }
            Assert.GreaterOrEqual(jerks, 2);
            Assert.Less(farthest, shackle.YankDistance + 20f, "The cables do not stretch.");
        }

        [Test]
        public void Overload_SpendsTheWholeForm_AndHitsHarderWithMoreTime()
        {
            float Blow(float left)
            {
                var sim = new Simulation();
                var enemy = Spawn(sim, 1, 200f);
                var me = InMadness(sim);
                var overload = LancelotMadness.Of(me).Overload;
                SimTest.StepSeconds(sim, overload.MinAge);
                LancelotMadness.FormOf(me).Remaining = left;
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, G, enemy.Position));
                SimTest.StepSeconds(sim, overload.CastTime + 0.03f);
                Assert.IsNull(LancelotMadness.FormOf(me), "The form is over.");
                Assert.IsTrue(enemy.IsStunned);
                SimTest.RoundTrip(sim);
                return hp - enemy.Health;
            }

            float weak = Blow(1f), strong = Blow(9f);
            Assert.Greater(weak, 0f, "The form does not burn out during the swing.");
            Assert.Greater(strong, weak * 2f);
        }
    }
}