using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanGrabTests
    {
        const int W = 1, E = 2, R = 5;
        Simulation sim;
        Unit rohan;
        Unit victim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void Spawn()
        {
            sim = new Simulation();
            rohan = sim.Spawn(0, Vector2.Zero, 1950f, 325f, Loadouts.Rohan);
            victim = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 320f, Loadouts.Ikki);
        }

        void Step(float seconds)
        {
            for (int i = 0; i < TestTime.Ticks(seconds); i++)
                sim.Step();
        }

        void Cast(int slot)
        {
            int index = Loadouts.Slots(Loadouts.Rohan)[slot];
            var order = slot == W
                ? Order.CastUnitVector(index, victim.Id, victim.Position + Vector2.UnitX * 400f, 0f)
                : slot == R
                    ? Order.Cast(index, victim.Position)
                    : Order.CastOn(index, victim.Id, victim.Position);
            Assert.IsTrue(sim.Apply(rohan, order));
            Step(rohan.Abilities[index].CastTime + (slot == R ? 0.14f : 0.05f));
            Assert.Greater(rohan.Abilities[index].CooldownRemaining, 0f);
        }

        void AssertNoGrab()
        {
            Assert.IsFalse(victim.IsStunned);
            Assert.IsNull(victim.Knockback);
            Assert.IsNull(RohanThrowCarryModifier.Of(victim));
            Assert.IsFalse(RohanE.Of(rohan).IsRipping);
            Assert.IsFalse(RohanR.Of(rohan).IsFlexing);
        }

        [TestCase(W, 1)]
        [TestCase(E, 2)]
        [TestCase(R, 3)]
        public void Grab_DoesNotStopEqualOrStrongerDash(int slot, int level)
        {
            sim.StartDash(victim, null, new Vector2(550f, 0f), 100f,
                new DashParams { Level = level, Duration = 2f, HitRadius = 1f });
            Cast(slot);
            AssertNoGrab();
            Assert.IsNotNull(victim.Dash);
        }

        [Test]
        public void RohanR_Lvl2Dash_ClashesWithEqualLvl2EnemyDash()
        {
            victim.Position = new Vector2(220f, 0f);
            sim.StartDash(victim, null, new Vector2(-100f, 0f), 600f,
                new DashParams { Level = 2, Duration = 1.5f, HitRadius = 60f, CollisionRadius = 80f });
            Cast(R);
            AssertNoGrab();
            Assert.IsNull(victim.Dash, "Equal LVL 2 dash clash must stop both dashes.");
            Assert.IsFalse(RohanR.Of(rohan).IsDashing);
        }

        sealed class ProtectedCast : Ability
        {
            public bool Combo;
            public override bool IsCombo => Combo;
            internal override bool IgnoresStunDuringCast(Unit caster) => !Combo;
            protected internal override void Execute(Simulation world, Unit caster, CastTarget target) { }
        }

        [TestCase(W, true)]
        [TestCase(E, true)]
        [TestCase(R, true)]
        [TestCase(E, false)]
        [TestCase(R, false)]
        public void Grab_DoesNotInterruptComboOrLeaveStunOnImmuneCast(int slot, bool combo)
        {
            var ability = victim.AddAbility(new ProtectedCast { CastTime = 1f, Combo = combo });
            Assert.IsTrue(sim.Apply(victim, Order.Cast(victim.Abilities.Count - 1, rohan.Position)));
            Cast(slot);
            AssertNoGrab();
            Assert.AreSame(ability, victim.Casting);
        }

        [TestCase(E)]
        [TestCase(R)]
        public void ReactionCharm_PreventsGrabAndDisplacementButAllowsDamage(int slot)
        {
            sim.ApplyModifier<ReactionCharmModifier>(victim, victim, 4f).StunGuardActive = true;
            float hp = victim.Health;
            Cast(slot);
            AssertNoGrab();
            Assert.Less(victim.Health, hp);
            Assert.AreEqual(140f, victim.Position.X, 0.01f);
        }

        [Test]
        public void Throw_StandInterruptReleasesOnlyTheThrowStun()
        {
            Cast(W);
            Assert.IsTrue(victim.IsStunned);
            var stand = RohanStandController.Of(rohan).GetActiveStand(sim);
            sim.ApplyModifier<StunModifier>(stand, victim, 1f);
            sim.Step();
            AssertNoGrab();
        }

        [Test]
        public void Throw_TakesOverKnockbackButYieldsToFirstTeleport()
        {
            sim.ApplyKnockback(victim, rohan, Vector2.UnitX, 100f, 1f);
            Cast(W);
            Assert.IsNotNull(RohanThrowCarryModifier.Of(victim));
            Assert.IsNull(victim.Knockback);
            var landing = new Vector2(-450f, 0f);
            victim.LastTeleportTick = sim.Tick;
            victim.Position = landing;
            sim.Step();
            AssertNoGrab();
            Assert.AreEqual(landing, victim.Position);
        }

        [Test]
        public void Throw_AreaShieldBypassedOnGrabBlocksLanding()
        {
            sim.ApplyDefense(victim, victim, 1, 2f, 360f, ParryKind.None, bypassedByUnitTarget: true);
            float hp = victim.Health;
            Cast(W);
            Assert.IsNotNull(RohanThrowCarryModifier.Of(victim));
            Step(0.8f);
            Assert.AreEqual(540f, victim.Position.X, 1f);
            Assert.AreEqual(hp, victim.Health, 0.01f);
            Assert.IsNull(RohanThrowSlowModifier.Of(victim));
        }

        [TestCase(E)]
        [TestCase(R)]
        public void CleanseOnFinalTickEndsHoldWithoutDelayedHit(int slot)
        {
            Cast(slot);
            var e = RohanE.Of(rohan);
            var r = RohanR.Of(rohan);
            float remaining = slot == E ? e.RipRemaining : r.FlexRemaining;
            Step(remaining - Simulation.TickDt);
            Assert.IsTrue(slot == E ? e.IsRipping : r.IsFlexing);
            float hp = victim.Health;
            sim.Dispel(victim, strong: false);
            Assert.IsFalse(e.IsRipping || r.IsFlexing);
            sim.Step();
            Assert.IsNull(RohanRippedPageModifier.Of(victim));
            Assert.AreEqual(hp, victim.Health, 0.01f);
        }

        [Test]
        public void Rip_NewShieldBlocksDelayedSnap()
        {
            Cast(E);
            Assert.IsTrue(RohanE.Of(rohan).IsRipping);
            float hp = victim.Health;
            sim.ApplyDefense(victim, victim, 1, 2f, 360f, ParryKind.None);
            Step(0.6f);
            AssertNoGrab();
            Assert.GreaterOrEqual(victim.Health, hp);
            Assert.AreEqual(140f, victim.Position.X, 0.01f);
            foreach (var modifier in victim.Modifiers)
                Assert.IsNotInstanceOf<RohanRippedPageModifier>(modifier);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Flurry_ReleasesRohanOnKillOrCleanse(bool lethal)
        {
            if (lethal) victim.Health = 1f;
            Cast(R);
            if (lethal)
                Assert.IsFalse(victim.IsAlive);
            else
            {
                Assert.IsTrue(RohanR.Of(rohan).IsFlexing);
                sim.Dispel(victim, strong: false, buffs: false, debuffs: true);
                sim.Step();
            }
            Assert.IsFalse(RohanR.Of(rohan).IsFlexing);
        }

        [Test]
        public void MeleeQStun_RespectsEqualOrHigherDashAndCombo()
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, RohanTalents.MeleeQStun, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, RohanTalents.MeleeQStun));

            int qSlot = Loadouts.Slots(Loadouts.Rohan)[0];
            sim.StartDash(victim, null, new Vector2(600f, 0f), 100f,
                new DashParams { Level = 2, Duration = 2f, HitRadius = 1f });
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qSlot, victim.Position)));
            Step(RohanQ.Of(rohan).Melee.CastTime + 0.05f);
            Assert.IsFalse(victim.IsStunned, "LVL 1 Melee Q white talent stun must not stun a LVL 2 dasher.");
            Assert.IsNotNull(victim.Dash, "LVL 1 Melee Q white talent stun must not interrupt a LVL 2 dash.");
        }

        [Test]
        public void SelfThrowW_BlockedWhileRooted_AndAllyCastingCannotBeGrabbed()
        {
            int wIndex = Loadouts.Slots(Loadouts.Rohan)[W];
            sim.ApplyModifier<RootModifier>(rohan, victim, 2f);
            Assert.IsFalse(sim.Apply(rohan, Order.CastUnitVector(wIndex, rohan.Id, new Vector2(400f, 0f), 0f)),
                "Rooted Rohan must not be able to self-cast W to escape root.");
            sim.Dispel(rohan, strong: true, buffs: false, debuffs: true);

            var ally = sim.Spawn(0, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var slowCast = ally.AddAbility(new ProtectedCast { CastTime = 1f, Combo = false });
            Assert.IsTrue(sim.Apply(ally, Order.Cast(ally.Abilities.Count - 1, victim.Position)));
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wIndex, ally.Id, new Vector2(500f, 0f), 0f)));
            Step(RohanW.Of(rohan).CastTime + 0.05f);
            Assert.IsNull(RohanThrowCarryModifier.Of(ally), "W must not grab an ally mid-cast.");
            Assert.AreSame(slowCast, ally.Casting);
        }

        [Test]
        public void RohanEAndR_OnEnemyStand_RedirectPageRipAndSafetyLockToOwnerHero()
        {
            victim.Position = new Vector2(-1000f, 0f);
            var enemyRohan = sim.Spawn(1, new Vector2(360f, 0f), 1950f, 325f, Loadouts.Rohan);
            var stand = RohanStandController.Of(enemyRohan).SummonOrCommandStand(
                sim, enemyRohan, new Vector2(140f, 0f), -Vector2.UnitX, RohanStandAction.Summon, 0.5f, 3f);
            Assert.IsNotNull(stand);

            int eIdx = Loadouts.Slots(Loadouts.Rohan)[E];
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(eIdx, stand.Id, stand.Position)));
            Step(RohanE.Of(rohan).CastTime + RohanE.Of(rohan).StunDuration + 0.1f);
            Assert.IsNotNull(RohanRippedPageModifier.Of(enemyRohan, rohan),
                "Ripping a page from an enemy Stand must disable a QWER slot on its owner hero.");

            int rIdx = Loadouts.Slots(Loadouts.Rohan)[R];
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(rIdx, stand.Position)));
            Step(RohanR.Of(rohan).CastTime + 0.14f);
            Assert.IsNotNull(RohanSafetyLockModifier.Of(enemyRohan, rohan),
                "Casting R on an enemy Stand must apply Safety Lock onto the owner hero.");
            Assert.IsTrue(sim.IsHarmPrevented(enemyRohan, rohan));
            Assert.IsTrue(sim.IsHarmPrevented(stand, rohan));
        }
    }
}
