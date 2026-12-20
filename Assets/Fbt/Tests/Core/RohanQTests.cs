using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanQTests
    {
        Simulation sim;
        Unit rohan;
        Unit victim;
        RohanQ Paper => RohanQ.Of(rohan);
        RohanMeleeQ Melee => Paper.Melee;
        RohanE Rip => RohanE.Of(rohan);
        int Slot => Loadouts.Slots(Loadouts.Rohan)[0];

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void Spawn()
        {
            sim = new Simulation();
            rohan = sim.Spawn(0, Vector2.Zero, 1950f, 325f, Loadouts.Rohan);
            victim = sim.Spawn(1, new Vector2(520f, 0f), 4000f, 320f, Loadouts.Ikki);
            victim.MagicResistance = 0.25f;
        }

        void Step(float seconds)
        {
            for (int i = 0; i < TestTime.Ticks(seconds); i++)
                sim.Step();
        }

        void RoundTrip()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            sim.WriteState(writer);
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            sim = new Simulation();
            sim.ReadState(reader);
            rohan = sim.GetUnit(rohan.Id);
            victim = sim.GetUnit(victim.Id);
        }

        void CastQ(Vector2 cursor)
        {
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(Slot, cursor)));
        }

        RohanPaperMarkModifier MarkInReach(float distance = 220f)
        {
            victim.Position = new Vector2(distance, 0f);
            var mark = sim.ApplyModifier<RohanPaperMarkModifier>(victim, rohan, Paper.MarkDuration);
            mark.Hits = Paper.HitsRequired;
            mark.TotalDuration = Paper.MarkDuration;
            return mark;
        }

        [Test]
        public void SameSlot_UsesVisibleEnemyInRange_AndTwoIndependentCooldowns()
        {
            victim.Position = new Vector2(250f, 0f);
            sim.ApplyModifier<InvisibleModifier>(victim, victim, 0.2f);
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            Step(0.25f);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            victim.Position = new Vector2(251f, 0f);
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            CastQ(-Vector2.UnitX * 800f);
            Step(Paper.CastTime + 0.05f);
            Assert.AreEqual(2f, Paper.Cooldown);
            Assert.IsFalse(Paper.IsReady);
            Assert.IsTrue(Melee.IsReady);

            victim.Position = new Vector2(180f, 0f);
            float hp = victim.Health;
            Assert.AreEqual(170f, Melee.KnockbackDistance, 0.01f);
            CastQ(-Vector2.UnitX * 800f);
            Step(Melee.CastTime + Melee.HitCount * Melee.HitInterval + Melee.KnockbackDuration);
            Assert.AreEqual(5f, Melee.Cooldown);
            Assert.IsFalse(Melee.IsReady);
            Assert.AreEqual(180f + Melee.KnockbackDistance, victim.Position.X, 4f);
            Assert.AreEqual(rohan.Intelligence * Melee.DamageMultiplier * Melee.HitCount
                * (1f - victim.MagicResistance), hp - victim.Health, 0.02f);
            Step(Paper.Cooldown);
            Assert.IsTrue(Paper.IsReady);
            Assert.IsFalse(Melee.IsReady);
        }

        [Test]
        public void FullMark_OverridesPaperOnlyWhileVisibleWithin600_ThenRestoresNormalForms()
        {
            Assert.AreEqual(600f, Paper.EmpoweredRange);
            var mark = MarkInReach(600f);
            mark.Hits = 2;
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            mark.Hits = 3;
            sim.ApplyModifier<InvisibleModifier>(victim, victim, 0.2f);
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            Step(0.25f);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.IsTrue(Melee.IsEmpoweredFor(rohan));
            Assert.AreEqual(600f, Melee.RangeHintFor(rohan));

            victim.Position = new Vector2(601f, 0f);
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            Assert.IsFalse(Melee.IsEmpoweredFor(rohan));
            var close = sim.Spawn(1, new Vector2(0f, 150f), 2000f, 320f, Loadouts.Ikki);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.AreSame(close, Paper.FindMeleeTarget(sim, rohan));
            Assert.AreEqual(Paper.MeleeRange, Melee.RangeHintFor(rohan));

            victim.Position = new Vector2(600f, 0f);
            Assert.AreSame(victim, Paper.FindMeleeTarget(sim, rohan));
            Assert.IsTrue(Melee.IsEmpoweredFor(rohan));
            sim.Dispel(victim, strong: false);
            Assert.AreSame(close, Paper.FindMeleeTarget(sim, rohan));
            Assert.IsFalse(Melee.IsEmpoweredFor(rohan));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EmpoweredWindup_LosingMarkOrRange_CannotSlashAtDistance(bool expires)
        {
            var mark = MarkInReach(600f);
            if (expires) mark.Remaining = Melee.CastTime * 0.5f;
            CastQ(victim.Position);
            Assert.IsTrue(Melee.IsEmpowered);
            if (!expires) victim.Position = new Vector2(601f, 0f);
            Step(Melee.CastTime + Melee.HitCount * Melee.HitInterval);
            Assert.AreEqual(victim.MaxHealth, victim.Health);
            Assert.IsFalse(Melee.IsActive);
            Assert.IsFalse(victim.IsStunned);
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            Assert.AreEqual(!expires, Paper.IsEmpowered(rohan, victim));
        }

        [Test]
        public void Paper_CrossesIntactPropAndSolidWall_ThenDamagesAndMarksEnemy()
        {
            const int size = 16;
            var flags = new byte[size * size];
            var zones = new byte[flags.Length];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            System.Array.Fill(zones, MapNavGrid.ZoneArena);
            for (int row = 0; row < size; row++)
                flags[row * size + 9] = 0; // Wall from x = 320 to 384, beyond the car.
            var nav = MapNavGrid.Create(size, size, 64f, -256f, -512f, size, size, 64f,
                flags, zones, new float[flags.Length]);
            nav.SetProps(new[] { new MapPropDef(0, MapPropKind.Car, new Vector2(160f, 0f), 0f, 0f, 70f, 100f, 60f, 120f) });
            sim.Nav = nav;
            Assert.IsFalse(sim.Nav.TraceDashSegment(rohan.Position, victim.Position, out _));
            Assert.IsTrue(sim.TryFindPropSegmentHit(rohan.Position, victim.Position, 0f, out _, out _, out _));

            float hp = victim.Health;
            CastQ(victim.Position);
            Step(Paper.CastTime + Paper.Cooldown);
            Assert.IsEmpty(sim.Projectiles);
            Assert.IsTrue(sim.IsMapPropAtOrigin(0));
            Assert.AreEqual(rohan.Intelligence * Paper.DamageMultiplier * (1f - victim.MagicResistance),
                hp - victim.Health, 0.02f);
            Assert.AreEqual(1, RohanPaperMarkModifier.Of(victim, rohan)?.Hits);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Paper_FirstCollisionStopsFlight_ShieldDeniesDamageAndMark(bool shield)
        {
            // Spawn order is deliberately opposite to collision order.
            var front = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 320f, Loadouts.Ikki);
            if (shield)
                sim.ApplyDefense(front, front, 1, 2f, 360f, ParryKind.None);
            float hp = front.Health;
            CastQ(victim.Position);
            Step(Paper.CastTime + 0.05f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            var sheet = sim.Projectiles[0];
            // Both opponents can slow an incoming sheet. Check the collision against its actual flight clock.
            for (int i = 0; i < TestTime.Ticks(4f) && sim.Projectiles.Count != 0; i++)
                sim.Step();
            Assert.IsEmpty(sim.Projectiles);
            Assert.Less(sheet.Traveled, Paper.Range);
            Assert.AreEqual(victim.MaxHealth, victim.Health);
            Assert.IsNull(RohanPaperMarkModifier.Of(victim, rohan));
            Assert.AreEqual(shield ? 0 : 1, RohanPaperMarkModifier.Of(front, rohan)?.Hits ?? 0);
            Assert.AreEqual(shield ? 0f : rohan.Intelligence * Paper.DamageMultiplier
                * (1f - front.MagicResistance), hp - front.Health, 0.02f);
        }

        [Test]
        public void RippedSlot_BlocksBothFormsUntilCleansed()
        {
            var page = sim.ApplyModifier<RohanRippedPageModifier>(rohan, victim, Rip.DisableDuration);
            Assert.IsTrue(page.AddOrRefreshSlot(Slot, 0, Rip.DisableDuration));
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(Slot, victim.Position)));
            victim.Position = new Vector2(180f, 0f);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(Slot, victim.Position)));
            sim.Dispel(rohan, strong: false);
            CastQ(victim.Position);
            Assert.AreSame(Melee, rohan.Casting);
        }

        [Test]
        public void Paper_ThirdHitRefreshesSixSeconds_StacksBelongToOneTargetAndOneCaster()
        {
            var other = sim.Spawn(1, new Vector2(0f, 520f), 4000f, 320f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(-600f, 0f), 1950f, 325f, Loadouts.Rohan);
            foreach (var target in new[] { victim, other, victim })
            {
                CastQ(target.Position);
                Step(Paper.CastTime + Paper.Cooldown + 0.1f);
            }
            Assert.AreEqual(1, RohanPaperMarkModifier.Of(other, rohan)?.Hits);
            Assert.AreEqual(2, RohanPaperMarkModifier.Of(victim, rohan)?.Hits);
            Assert.IsFalse(Paper.IsEmpowered(rohan, victim));
            CastQ(victim.Position);
            Step(Paper.CastTime + 0.5f);
            Assert.IsFalse(Paper.IsEmpowered(ally, victim));
            RoundTrip();
            Assert.AreEqual(1, RohanPaperMarkModifier.Of(sim.GetUnit(other.Id), rohan)?.Hits);
            var mark = RohanPaperMarkModifier.Of(victim, rohan);
            Assert.AreEqual(3, mark?.Hits);
            Assert.That(mark.Remaining, Is.InRange(5.5f, 6f));
            Step(mark.Remaining - 0.1f);
            Assert.IsTrue(Paper.IsEmpowered(rohan, victim));
            Assert.IsNull(RohanPaperMarkModifier.Of(sim.GetUnit(other.Id), rohan));
            Step(0.2f);
            Assert.IsNull(RohanPaperMarkModifier.Of(victim, rohan));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Rip_SplitsTenPercentMaxHealthBeforeResistance_AndDisablesOneSkill(bool empoweredQ)
        {
            float hp = victim.Health;
            if (empoweredQ)
            {
                MarkInReach(600f);
                var nearer = sim.Spawn(1, new Vector2(0f, 150f), 2000f, 320f, Loadouts.Ikki);
                CastQ(nearer.Position);
                Step(Melee.CastTime + 0.1f);
                Assert.IsTrue(Melee.IsEmpowered);
                Assert.IsNotNull(victim.FindModifier<RohanPunchHoldModifier>());
                Assert.IsNull(RohanPaperMarkModifier.Of(victim, rohan));
                Assert.AreEqual(nearer.MaxHealth, nearer.Health);
                Assert.AreEqual(rohan.Intelligence * Melee.PunchMultiplier * (1f - victim.MagicResistance),
                    hp - victim.Health, 0.02f);
                hp = victim.Health;
                RoundTrip();
                Assert.IsTrue(Melee.IsActive && Melee.IsEmpowered);
                Assert.IsNotNull(victim.FindModifier<RohanPunchHoldModifier>());
                Step(Melee.PunchDuration);
                Assert.IsTrue(Melee.IsJumping);
                RoundTrip();
                Assert.IsTrue(Melee.IsJumping);
                Assert.Less(rohan.Dash.Clock.Scale, 1f, "The nearby enemy slows the hop.");
                for (int i = 0; i < TestTime.Ticks(4f) && Melee.IsJumping; i++)
                {
                    Assert.IsTrue(victim.IsStunned, "The grab must last through a slowed hop.");
                    sim.Step();
                }
                Assert.IsFalse(Melee.IsActive);
                Assert.IsNull(victim.FindModifier<RohanPunchHoldModifier>());
                Assert.IsTrue(Melee.IsReady);
                Assert.IsTrue(Rip.IsReady);
            }
            else
            {
                victim.Position = new Vector2(140f, 0f);
                int e = Loadouts.Slots(Loadouts.Rohan)[2];
                Assert.IsTrue(sim.Apply(rohan, Order.CastOn(e, victim.Id, victim.Position)));
                Step(Rip.CastTime + 0.05f);
                Assert.IsFalse(Rip.IsReady);
            }

            Assert.IsTrue(Rip.IsRipping);
            Assert.AreEqual(victim.Id, Rip.RipVictimId);
            float total = victim.MaxHealth * 0.10f * (1f - victim.MagicResistance);
            Assert.AreEqual(total * 0.40f, hp - victim.Health, 0.02f);
            Step(Rip.RipRemaining + 0.05f);
            Assert.AreEqual(total, hp - victim.Health, 0.02f);
            Assert.IsFalse(Rip.IsRipping);
            var page = RohanRippedPageModifier.Of(victim, rohan);
            Assert.AreEqual(1, page?.Count);
            Assert.IsTrue(page.TryGetSlot(0, out int index, out _, out _, out _));
            Assert.IsTrue(victim.IsAbilityDisabled(index));
        }

        [Test]
        public void ThreePaperHits_ImmediatelyReplaceRangedQ_WhilePaperAndEAreOnCooldown()
        {
            for (int i = 1; i <= 3; i++)
            {
                CastQ(victim.Position);
                if (i < 3)
                    Step(Paper.CastTime + Paper.Cooldown + 0.1f);
                else
                {
                    Step(Paper.CastTime + 0.05f);
                    for (int tick = 0; tick < TestTime.Ticks(Paper.Cooldown) && sim.Projectiles.Count > 0; tick++)
                        sim.Step();
                }
                Assert.AreEqual(i, RohanPaperMarkModifier.Of(victim, rohan)?.Hits);
            }
            Assert.IsFalse(Paper.IsReady);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.IsTrue(Melee.IsEmpoweredFor(rohan));
            float paperCooldown = Paper.CooldownRemaining;
            Rip.CooldownRemaining = 8f;
            CastQ(-Vector2.UnitX * 800f);
            Step(Melee.CastTime + 0.1f);
            Assert.IsTrue(Melee.IsEmpowered);
            Assert.IsTrue(Melee.IsReady);
            Assert.Less(Paper.CooldownRemaining, paperCooldown);
            Assert.IsNull(RohanPaperMarkModifier.Of(victim, rohan));
            for (int i = 0; i < TestTime.Ticks(4f) && Melee.IsActive; i++)
                sim.Step();
            Assert.IsTrue(Rip.IsRipping);
            RoundTrip();
            Assert.IsTrue(Rip.RipFromMelee);
            Assert.IsTrue(Melee.IsEmpoweredFor(rohan));
            Step(Rip.RipRemaining + 0.1f);
            Assert.AreEqual(1, RohanRippedPageModifier.Of(victim, rohan)?.Count);
            Assert.That(Rip.CooldownRemaining, Is.InRange(1f, 8f));
            Step(Paper.CooldownRemaining + 0.05f);
            Assert.IsTrue(Paper.IsReady);
            Assert.IsTrue(Melee.IsReady);
        }

        [Test]
        public void EmpoweredGrab_NeedsNoCooldown_AndLeavesMeleeCooldownUntouched()
        {
            victim.Position = new Vector2(180f, 0f);
            CastQ(victim.Position);
            Step(Melee.CastTime + Melee.HitCount * Melee.HitInterval + 0.05f);
            Assert.IsFalse(Melee.IsReady);
            float meleeCdBefore = Melee.CooldownRemaining;
            Assert.Greater(meleeCdBefore, 3.5f);

            MarkInReach(450f);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.IsTrue(Melee.IsEmpoweredFor(rohan));
            Assert.IsTrue(Melee.IsReadyFor(rohan));
            Assert.IsTrue(Melee.CanBypassCooldown(rohan));
            Assert.AreEqual(0f, Melee.CooldownRemainingFor(rohan));
            Assert.AreEqual(0f, Melee.EffectiveCooldown(rohan));

            CastQ(victim.Position);
            Step(Melee.CastTime + 0.05f);
            Assert.IsTrue(Melee.IsEmpowered);
            Assert.Less(Melee.CooldownRemaining, meleeCdBefore,
                "Casting empowered Q must not reset regular melee Q cooldown.");

            // Interrupting empowered Q windup must also leave melee Q cooldown untouched.
            for (int i = 0; i < TestTime.Ticks(4f) && (Melee.IsActive || Rip.IsRipping); i++)
                sim.Step();
            Step(Melee.CooldownRemaining + 0.05f);
            Assert.IsTrue(Melee.IsReady);

            MarkInReach(450f);
            CastQ(victim.Position);
            Assert.AreSame(Melee, rohan.Casting);
            sim.CancelCast(rohan, startCooldown: true);
            Assert.IsTrue(Melee.IsReady, "Interrupted empowered Q must not start melee Q cooldown.");
        }

        [Test]
        public void EmpoweredPunchAndEContact_TriggerStandard75DamageReactionCharm()
        {
            var target2k = sim.Spawn(1, new Vector2(150f, 0f), 2000f, 320f, Loadouts.Ikki);
            var charm = sim.ApplyModifier<ReactionCharmModifier>(target2k, target2k, 2f);
            charm.DamageThreshold = 75f;
            var mark = sim.ApplyModifier<RohanPaperMarkModifier>(target2k, rohan, Paper.MarkDuration);
            mark.Hits = Paper.HitsRequired;
            mark.TotalDuration = Paper.MarkDuration;

            CastQ(target2k.Position);
            Step(Melee.CastTime + 0.05f);
            Assert.IsTrue(charm.Triggered, "Empowered Q punch must exceed 75 raw damage to trigger Reaction Charms.");

            // Verify unit-targeted E contact hit also exceeds 75 raw damage on a 2000 HP hero.
            var targetE = sim.Spawn(1, new Vector2(0f, 140f), 2000f, 320f, Loadouts.Ikki);
            var charmE = sim.ApplyModifier<ReactionCharmModifier>(targetE, targetE, 2f);
            charmE.DamageThreshold = 75f;
            int eSlot = Loadouts.Slots(Loadouts.Rohan)[2];
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(eSlot, targetE.Id, targetE.Position)));
            Step(Rip.CastTime + 0.05f);
            Assert.IsTrue(charmE.Triggered, "E initial contact hit must exceed 75 raw damage on a 2000 HP hero.");
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void InterruptedGrab_ReleasesHoldAndStopsJumpWithoutPageDamage(bool cleanse, bool duringJump)
        {
            MarkInReach();
            CastQ(rohan.Position);
            Step(Melee.CastTime + 0.1f);
            if (duringJump)
            {
                Step(Melee.PunchDuration);
                Assert.IsTrue(Melee.IsJumping);
                Assert.IsNotNull(rohan.Dash);
            }
            Assert.IsTrue(victim.IsStunned);
            float hp = victim.Health;
            if (cleanse) sim.Dispel(victim, strong: false);
            else sim.ApplyModifier<StunModifier>(rohan, victim, 1f);
            sim.Step();
            Assert.IsFalse(Melee.IsActive);
            Assert.IsNull(rohan.Dash);
            Assert.IsFalse(victim.IsStunned);
            Step(Melee.PunchDuration + Melee.JumpDuration + Rip.StunDuration);
            Assert.AreEqual(hp, victim.Health, 0.01f);
            Assert.IsNull(RohanRippedPageModifier.Of(victim));
        }

        [Test]
        public void EmpoweredPunch_CannotGrabThroughReactionCharm()
        {
            MarkInReach();
            var charm = sim.ApplyModifier<ReactionCharmModifier>(victim, victim, 3f);
            charm.StunGuardActive = true;
            charm.DamageThreshold = 10000f; // Isolate StunGuardActive without triggering charm's dispel on punch damage.
            CastQ(rohan.Position);
            Step(Melee.CastTime + 0.1f);
            Assert.IsFalse(victim.IsStunned);
            Assert.IsNull(victim.FindModifier<RohanPunchHoldModifier>());
            Assert.IsFalse(Melee.IsActive);
            Assert.IsTrue(Paper.IsEmpowered(rohan, victim));
        }

        [Test]
        public void FullMark_ShowsAmbientRangeAndSlotHighlight_EvenOutOfRange()
        {
            Assert.AreEqual(0f, Paper.AmbientRangeHintFor(rohan));
            Assert.AreEqual(0f, Paper.InnerRangeHintFor(rohan));
            Assert.IsFalse(Paper.IsSlotHighlighted(sim, rohan));
            Assert.Less(Paper.ActiveWindowFraction(sim, rohan, out _), 0f);

            var mark = MarkInReach(850f);
            mark.Hits = 2;
            Assert.AreEqual(0f, Paper.AmbientRangeHintFor(rohan));
            Assert.IsFalse(Paper.IsSlotHighlighted(sim, rohan));

            mark.Hits = 3;
            Assert.AreSame(Paper, sim.ActiveForm(rohan, Slot));
            Assert.AreEqual(600f, Paper.AmbientRangeHintFor(rohan));
            Assert.AreEqual(600f, Paper.InnerRangeHintFor(rohan));
            Assert.IsTrue(Paper.IsSlotHighlighted(sim, rohan));
            Assert.IsTrue(Melee.IsSlotHighlighted(sim, rohan));
            Assert.Greater(Paper.ActiveWindowFraction(sim, rohan, out float rem), 0.9f);
            Assert.AreEqual(mark.Remaining, rem, 0.01f);

            sim.ApplyModifier<InvisibleModifier>(victim, victim, 0.2f);
            Assert.AreEqual(0f, Paper.AmbientRangeHintFor(rohan));
            Assert.IsFalse(Paper.IsSlotHighlighted(sim, rohan));
            Assert.Less(Paper.ActiveWindowFraction(sim, rohan, out _), 0f);
            Step(0.25f);

            victim.Position = new Vector2(500f, 0f);
            Assert.AreSame(Melee, sim.ActiveForm(rohan, Slot));
            Assert.AreEqual(600f, Paper.AmbientRangeHintFor(rohan));
            Assert.IsTrue(Melee.IsSlotHighlighted(sim, rohan));
            Assert.Greater(Melee.ActiveWindowFraction(sim, rohan, out _), 0.8f);

            sim.Dispel(victim, strong: false);
            Assert.AreEqual(0f, Paper.AmbientRangeHintFor(rohan));
            Assert.IsFalse(Paper.IsSlotHighlighted(sim, rohan));
            Assert.IsFalse(Melee.IsSlotHighlighted(sim, rohan));
        }
    }
}
