using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    // The talent tree: the reset of bare hands, the second stolen Q, the closed circle, the waiting weapon, the remembered one, the thrown prey.
    public sealed partial class LancelotTests
    {
        static Unit WithTalents(Simulation sim, params int[] nodes)
        {
            var me = Spawn(sim, 0, 0f);
            foreach (int node in nodes) Learn(sim, me, node);
            return me;
        }

        static void Learn(Simulation sim, Unit me, int node)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(me.Loadout, node, out var def));
            sim.AddTalentCurrency(me, def.Tier, 1);
            Assert.IsTrue(sim.UnlockTalent(me, node), $"talent {node}");
        }

        static void StepUntil(Simulation sim, System.Func<bool> done, float seconds, string what)
        {
            for (int i = 0; i < seconds * 60f && !done(); i++) sim.Step();
            Assert.IsTrue(done(), what);
        }

        [Test]
        public void Whites_GiveStats_AndAResetTakesThemBack()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            float strength = me.Strength, health = me.MaxHealth, grab = LancelotQ.Of(me).EffectiveCooldown(me);
            Learn(sim, me, LancelotTalents.HeavyHand);
            Learn(sim, me, LancelotTalents.BlackPlate);
            Learn(sim, me, LancelotTalents.BeastGrip);
            sim.Step();
            Assert.AreEqual(strength + LancelotTalents.HeavyHandStrength, me.Strength, 0.01f);
            Assert.Greater(me.MaxHealth, health + LancelotTalents.BlackPlateHealth - 1f);
            Assert.Less(LancelotQ.Of(me).EffectiveCooldown(me), grab);
            SimTest.RoundTrip(sim);
            sim.ResetTalents(me);
            sim.Step();
            Assert.AreEqual(strength, me.Strength, 0.01f);
        }

        [Test]
        public void BlackBeast_BareBlowReadiesTheOther_OnceUntilHeTakesAWeapon()
        {
            var sim = new Simulation { Nav = Street() };
            var me = WithTalents(sim, LancelotTalents.BlackBeast);
            var enemy = Spawn(sim, 1, 300f, Loadouts.Proto);
            var q = LancelotQ.Of(me);
            var e = LancelotE.Of(me);
            var d = LancelotD.Of(me);
            float bare = me.Strength;

            Assert.IsTrue(Press(sim, me, E, enemy.Position));
            StepUntil(sim, () => e.IsDragging, 1f, "E takes the enemy");
            SimTest.StepSeconds(sim, e.DragDuration + 0.2f);
            Assert.IsFalse(d.BeastSpent, "Q was ready anyway, so nothing is spent.");
            Assert.Greater(e.CooldownRemaining, 1f);

            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            StepUntil(sim, () => q.IsHolding, 1f, "Q takes the enemy");
            Assert.AreEqual(0f, e.CooldownRemaining, 0.001f, "E is ready again.");
            Assert.IsTrue(d.BeastSpent);
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 0.8f);

            Assert.IsTrue(Press(sim, me, E, enemy.Position));
            StepUntil(sim, () => e.IsDragging, 1f, "E again");
            Assert.Greater(q.CooldownRemaining, 1f, "The second reset does not come.");

            d.TakeTrophy(me, enemy);
            sim.Step();
            Assert.IsFalse(d.BeastSpent);
            Assert.AreEqual(bare - LancelotTalents.BeastStrength, me.Strength, 0.01f, "With a weapon he is not a beast.");
        }

        [Test]
        public void BlackBeast_WeaponOnTheBackWaits_AndDTakesItForFree()
        {
            foreach (bool press in new[] { false, true })
            {
                var sim = new Simulation { Nav = Street() };
                var me = WithTalents(sim, LancelotTalents.BlackBeast);
                var enemy = Spawn(sim, 1, 1500f, Loadouts.Ikki);
                var d = LancelotD.Of(me);
                d.TakeTrophy(me, enemy);
                d.TakeTrophy(me, enemy);
                Assert.IsTrue(d.HasReserve);
                d.Drop();
                SimTest.StepSeconds(sim, 1f);
                Assert.AreEqual(LancelotWeapon.None, d.Weapon);
                Assert.IsTrue(d.WaitsOnBack(me));
                SimTest.RoundTrip(sim);
                if (press)
                {
                    d.CooldownRemaining = 5f;
                    Assert.IsTrue(Press(sim, me, D, me.Position));
                    SimTest.StepSeconds(sim, d.CastTime + 0.05f);
                    Assert.AreEqual(LancelotWeapon.Trophy, d.Weapon);
                    Assert.Less(d.CooldownRemaining, 5f, "Taking it does not start a cooldown.");
                    Assert.Greater(d.CooldownRemaining, 4f, "Nor does it clear the running one.");
                }
                else
                {
                    SimTest.StepSeconds(sim, LancelotTalents.BeastReserveWait - 0.9f);
                    Assert.AreEqual(LancelotWeapon.Trophy, d.Weapon, "It comes by itself at last.");
                }
                Assert.IsFalse(d.HasReserve);
            }
        }

        [Test]
        public void KnightThief_CaughtQWorksTwice_AndMashingNeverWastesTheSecond()
        {
            var sim = new Simulation { Nav = Street() };
            var me = WithTalents(sim, LancelotTalents.KnightThief);
            var enemy = Spawn(sim, 1, 1700f, Loadouts.LiShuwen);
            var d = LancelotD.Of(me);
            d.TakeTrophy(me, enemy);
            Assert.AreEqual(2, d.RepeatUsesLeft);

            // He mashes Q the whole time: the second use may start only after the pause.
            var palm = me.FindAbility<LancelotPalm>();
            int casts = 0;
            float firstEnd = -1f, secondStart = -1f;
            Ability before = null;
            for (int i = 0; i < 180; i++)
            {
                Press(sim, me, Q, new Vector2(me.Position.X + 200f, 0f));
                sim.Step();
                float now = i / 60f;
                if (me.Casting == palm && before != palm && ++casts == 2) secondStart = now;
                before = me.Casting;
                if (casts == 1 && d.IsSpent(LancelotButton.Hit) && firstEnd < 0f) firstEnd = now;
                if (i == 40) SimTest.RoundTrip(sim);
            }
            Assert.AreEqual(2, casts, "Exactly two uses.");
            Assert.GreaterOrEqual(secondStart - firstEnd, LancelotTalents.ThiefRepeatPause - 0.05f);
            Assert.IsTrue(d.IsUsedUp(LancelotButton.Hit));
            Assert.AreEqual(0, d.RepeatUsesLeft);
        }

        [Test]
        public void KnightThief_DTakesWhatIsCloserToTheCursor_AndSelfCastTakesTheStolenWeapon()
        {
            foreach (bool self in new[] { false, true })
            {
                var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.StreetLamp, 100f)) };
                var me = WithTalents(sim, LancelotTalents.KnightThief);
                var enemy = Spawn(sim, 1, 1500f, Loadouts.Ikki);
                var d = LancelotD.Of(me);
                Press(sim, me, D, me.Position);
                sim.Step();
                Assert.IsNull(me.Casting, "Nothing is stolen yet.");
                Assert.AreEqual(0f, d.CooldownRemaining);

                d.TakeTrophy(me, enemy);
                d.Drop();
                sim.Step();
                Assert.IsTrue(Press(sim, me, D, self ? me.Position : new Vector2(100f, 210f)));
                SimTest.StepSeconds(sim, d.CastTime + 0.05f);
                Assert.AreEqual(self ? LancelotWeapon.Trophy : LancelotWeapon.Club, d.Weapon);
                Assert.AreEqual(self, sim.IsMapPropAvailable(0));
                Assert.IsFalse(d.HasRepeat, "From memory the stolen Q works once.");
                if (self) Assert.AreEqual(Loadouts.Ikki, d.TrophyLoadout);
                SimTest.RoundTrip(sim);
            }
        }

        [Test]
        public void EternalMastery_NeedsAllThreeButtonsToLand()
        {
            foreach (bool missQ in new[] { false, true })
            {
                var sim = new Simulation { Nav = Street() };
                var me = WithTalents(sim, LancelotTalents.EternalMastery);
                var owner = Spawn(sim, 1, 260f, Loadouts.LiShuwen);
                var d = LancelotD.Of(me);
                var armory = LancelotArmory.Of(me);
                d.TakeTrophy(me, owner);
                armory.CooldownRemaining = 15f;
                float strength = me.Strength;

                Assert.IsTrue(Press(sim, me, Q, missQ ? new Vector2(-300f, 0f) : owner.Position));
                SimTest.StepSeconds(sim, 1.2f);
                owner.Position = new Vector2(me.Position.X + 200f, me.Position.Y);
                Assert.IsTrue(Press(sim, me, E, owner.Position));
                SimTest.StepSeconds(sim, 1.2f);
                Assert.AreEqual(0, d.Mastery);
                owner.Position = new Vector2(me.Position.X + 250f, me.Position.Y);
                Assert.IsTrue(Press(sim, me, R, owner.Position));
                SimTest.StepSeconds(sim, LancelotR.Of(me).CastTimeFor(me) + 0.8f);
                Assert.AreEqual(missQ ? 0 : 1, d.Mastery);
                if (missQ) continue;
                Assert.AreEqual(strength + LancelotTalents.MasteryStrength, me.Strength, 0.01f);
                Assert.Less(armory.CooldownRemaining, 15f - LancelotTalents.MasteryArmoryCut);
                SimTest.RoundTrip(sim);
            }
        }

        [Test]
        public void Throw_IntoTheOwner_ReadiesBareEAndW()
        {
            var sim = new Simulation { Nav = Street() };
            var me = WithTalents(sim, LancelotTalents.ThiefDebt, LancelotTalents.Unchained);
            var owner = Spawn(sim, 1, 500f, Loadouts.Ikki);
            var d = LancelotD.Of(me);
            var w = LancelotW.Of(me);
            var e = LancelotE.Of(me);
            d.TakeTrophy(me, owner);
            w.CooldownRemaining = e.CooldownRemaining = 5f;
            Assert.IsTrue(Press(sim, me, R, owner.Position));
            StepUntil(sim, () => e.LooseRemaining > 0f, 1.5f, "The throw lands");
            Assert.AreEqual(0f, e.CooldownRemaining, 0.02f);
            Assert.AreEqual(0f, w.CooldownRemaining, 0.02f);
            Assert.Greater(e.DistanceFor(me), e.Distance);
            Assert.IsNotNull(me.FindModifier<LancelotDebtModifier>());
            SimTest.RoundTrip(sim);
            d.TakeTrophy(me, owner);
            sim.Step();
            Assert.AreEqual(e.Distance, e.DistanceFor(me), "A new weapon ends the long lunge.");
        }

        [Test]
        public void Debt_NeverReadiesWSoonAfterTheCatch()
        {
            var sim = new Simulation();
            var me = WithTalents(sim, LancelotTalents.ThiefDebt);
            var enemy = Spawn(sim, 1, 400f);
            var w = LancelotW.Of(me);
            Assert.IsTrue(Press(sim, enemy, E, me.Position));
            SimTest.StepSeconds(sim, LancelotE.Of(enemy).CastTime + 0.05f);
            Assert.IsTrue(Press(sim, me, W, enemy.Position));
            StepUntil(sim, () => LancelotD.Of(me).Weapon == LancelotWeapon.Trophy, 1f, "The dash is caught");
            w.CooldownRemaining = 10f;
            SimTest.RoundTrip(sim);
            w.Settle();
            Assert.AreEqual(LancelotTalents.DebtCatchLock, w.CooldownRemaining, 0.1f);
            SimTest.StepSeconds(sim, LancelotTalents.DebtCatchLock);
            w.CooldownRemaining = 10f;
            w.Settle();
            Assert.AreEqual(0f, w.CooldownRemaining, 0.001f);
        }

        [Test]
        public void HurlPrey_BareQThrowsTheBeatenEnemyToTheCursor_AndAWallHurtsMore()
        {
            float Damage(Vector2 start, Vector2 to, out Unit enemy, out bool stunnedAfter)
            {
                var sim = new Simulation { Nav = Street() };
                var me = sim.Spawn(0, start, 20000f, 325f, Loadouts.Lancelot);
                Learn(sim, me, LancelotTalents.HurlPrey);
                enemy = sim.Spawn(1, start + new Vector2(250f, 0f), 20000f, 325f, Loadouts.Proto);
                var q = LancelotQ.Of(me);
                var e = LancelotE.Of(me);
                Assert.IsTrue(Press(sim, me, E, enemy.Position));
                StepUntil(sim, () => e.PreyRemaining > 0f, 2f, "E beats the enemy down");
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, Q, to));
                StepUntil(sim, () => q.IsThrowing, 1f, "Q throws the enemy, wherever the cursor is");
                Assert.IsFalse(me.IsStunned);
                SimTest.RoundTrip(sim);
                StepUntil(sim, () => !q.IsHolding, 1.5f, "The enemy comes down");
                Assert.AreEqual(-1, e.PreyId);
                stunnedAfter = enemy.IsStunned;
                return hp - enemy.Health;
            }

            float open = Damage(Vector2.Zero, new Vector2(300f, -1200f), out var thrown, out _);
            Assert.Less(thrown.Position.Y, -250f, "Thrown towards the cursor.");
            Assert.Greater(open, 0f);
            float wall = Damage(new Vector2(0f, -1800f), new Vector2(300f, -4000f), out _, out bool stunned);
            Assert.Greater(wall, open * 1.3f, "The wall adds damage.");
            Assert.IsTrue(stunned);
        }

        [Test]
        public void HurlPrey_OutOfReach_IsTheUsualQ()
        {
            var sim = new Simulation { Nav = Street() };
            var me = WithTalents(sim, LancelotTalents.HurlPrey);
            var enemy = Spawn(sim, 1, 250f, Loadouts.Proto);
            var q = LancelotQ.Of(me);
            var e = LancelotE.Of(me);
            Assert.IsTrue(Press(sim, me, E, enemy.Position));
            StepUntil(sim, () => e.PreyRemaining > 0f, 2f, "E beats the enemy down");
            enemy.Position = new Vector2(1500f, 0f);
            Assert.IsNull(e.PreyFor(sim, me, q.DistanceFor(me)));
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, new Vector2(300f, -300f)));
            SimTest.StepSeconds(sim, 1f);
            Assert.IsFalse(q.IsHolding);
            Assert.AreEqual(hp, enemy.Health, 0.01f);
        }
    }
}
