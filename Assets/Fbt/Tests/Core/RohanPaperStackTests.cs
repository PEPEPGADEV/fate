using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanPaperStackTests
    {
        Simulation sim;
        Unit rohan;
        Unit enemy;

        RohanE Rip => RohanE.Of(rohan);
        RohanPaperStack Stack => RohanPaperStack.Of(rohan);
        RohanQ PaperQ => RohanQ.Of(rohan);
        RohanW ThrowW => RohanW.Of(rohan);
        int ESlot => Loadouts.Slots(Loadouts.Rohan)[2];
        int WSlot => Loadouts.Slots(Loadouts.Rohan)[1];

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            rohan = sim.Spawn(0, Vector2.Zero, 1950f, 325f, Loadouts.Rohan);
            enemy = sim.Spawn(1, new Vector2(900f, 0f), 4000f, 320f, Loadouts.Ikki);
            enemy.MagicResistance = 0.25f;
        }

        void Step(float seconds)
        {
            int ticks = TestTime.Ticks(seconds) + 1;
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        void RoundTrip()
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            sim.WriteState(w);
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            sim = new Simulation();
            sim.ReadState(r);
            rohan = sim.GetUnit(rohan.Id);
            enemy = sim.GetUnit(enemy.Id);
        }

        float ExpectedSingleSheetDamage() =>
            rohan.Intelligence * PaperQ.DamageMultiplier * (1f - enemy.MagicResistance);

        [Test]
        public void GroundCast_PlacesStackFor20Seconds_IndependentCooldownFromUnitE()
        {
            Assert.IsTrue(Rip.AllowsPointTarget(rohan));
            Assert.AreSame(Stack, Rip.AltSlotAbility(sim, rohan));

            var targetPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, targetPos)));
            Step(Stack.CastTime + 0.04f);

            Assert.AreEqual(1, Stack.ActiveStacks.Count);
            Assert.AreEqual(targetPos.X, Stack.ActiveStacks[0].Position.X, 1e-2f);
            Assert.Greater(Stack.ActiveStacks[0].Remaining, 19.5f);
            Assert.IsFalse(Stack.IsReady, "Ground placement must start PaperStack cooldown");
            Assert.IsTrue(Rip.IsReady, "Ground placement must NEVER put unit-targeted E on cooldown");

            // Unit-targeted E still works immediately while PaperStack is on cooldown
            // (placed along +Y so E's knockback does not slam the enemy into stack #1 at +X).
            enemy.Position = new Vector2(0f, 140f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(ESlot, enemy.Id, enemy.Position)));
            Step(Rip.CastTime + Rip.StunDuration + 0.05f);
            Assert.IsFalse(Rip.IsReady, "Unit-targeted E must enter its own cooldown");

            // Wait for PaperStack cooldown to finish while unit-targeted E is still cooling.
            Step(Stack.Cooldown - Rip.CastTime - Rip.StunDuration + 0.2f);
            Assert.IsTrue(Stack.IsReady);
            Assert.IsFalse(Rip.IsReady);
            Assert.IsTrue(Rip.CanBypassCooldown(rohan));

            // Ground placement works even while unit-targeted E is on cooldown.
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, new Vector2(-260f, 0f))));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(2, Stack.ActiveStacks.Count);
            Assert.IsFalse(Stack.IsReady);

            // Stacks survive Rohan's death and expire cleanly after 20 s total.
            sim.ForceKill(rohan);
            Step(20.1f);
            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Paper stacks must expire after 20 s");
        }

        [Test]
        public void WalkContact_BurstsIntoSheets_MaxOneHitAndOneQStackPerEnemy()
        {
            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            // Second enemy further along the burst path to verify flying Q sheets still travel outward.
            var bystander = sim.Spawn(1, new Vector2(620f, 0f), 4000f, 320f, Loadouts.Ikki);
            bystander.MagicResistance = 0.25f;

            // Primary enemy simply walks into the paper stack.
            enemy.Position = new Vector2(440f, 0f);
            float enemyHpBefore = enemy.Health;
            float bystanderHpBefore = bystander.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Move(stackPos)));

            // Step until the stack triggers and all flying sheets travel past both enemies.
            Step(1.2f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Touching the stack must consume it");
            float expected = ExpectedSingleSheetDamage();
            Assert.AreEqual(expected, enemyHpBefore - enemy.Health, 0.5f,
                "Simple contact must deal at most 1 sheet hit of damage");

            var mark = RohanPaperMarkModifier.Of(enemy, rohan);
            Assert.IsNotNull(mark, "Simple contact must apply a Q paper mark");
            Assert.AreEqual(1, mark.Hits, "Simple contact must grant at most 1 Q stack");
            Assert.IsNull(RohanRippedPageModifier.Of(enemy, rohan),
                "Simple contact must NOT rip a skill page");

            Assert.AreEqual(expected, bystanderHpBefore - bystander.Health, 0.5f,
                "Outward flying sheets must hit other enemies along their path at most once");
            Assert.AreEqual(1, RohanPaperMarkModifier.Of(bystander, rohan)?.Hits,
                "Outward flying sheet must grant 1 Q stack to bystander");
        }

        [Test]
        public void KnockbackIntoStack_Deals3xDamageAndRipsRandomSkillPage()
        {
            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            // Knock enemy into the stack using a hostile knockback.
            enemy.Position = new Vector2(180f, 0f);
            float hpBefore = enemy.Health;
            sim.ApplyKnockback(enemy, rohan, Vector2.UnitX, 140f, 0.14f, isDirect: false);
            Step(0.6f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count);
            float expected3x = ExpectedSingleSheetDamage() * Stack.KnockbackDamageMultiplier;
            Assert.AreEqual(expected3x, hpBefore - enemy.Health, 0.75f,
                "Knocking an enemy into the paper stack must deal 3x normal Q sheet damage");

            var ripped = RohanRippedPageModifier.Of(enemy, rohan);
            Assert.IsNotNull(ripped, "Knocking an enemy into the paper stack must rip a page");
            Assert.AreEqual(1, ripped.Count, "Exactly one QWER skill must be disabled");
            Assert.AreEqual(Rip.DisableDuration, ripped.Remaining, 0.7f);
            Assert.AreEqual(Stack.KnockbackMarkStacks, RohanPaperMarkModifier.Of(enemy, rohan)?.Hits ?? 0);
        }

        [Test]
        public void RohanWThrowIntoStack_Triggers3xDamageAndPageRip()
        {
            var stackPos = new Vector2(460f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            enemy.Position = new Vector2(200f, 0f);
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(WSlot, enemy.Id, stackPos, 0f)));
            Step(ThrowW.CastTime + ThrowW.GrabHoldDuration + 0.55f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Throwing enemy onto the stack with W must burst it");
            float expectedW = rohan.Intelligence * ThrowW.DamageMultiplier * (1f - enemy.MagicResistance);
            float expectedStack3x = ExpectedSingleSheetDamage() * Stack.KnockbackDamageMultiplier;
            Assert.AreEqual(expectedW + expectedStack3x, hpBefore - enemy.Health, 1.0f,
                "W throw into paper stack must combine W landing damage with 3x paper stack damage");
            Assert.IsNotNull(RohanRippedPageModifier.Of(enemy, rohan),
                "W throw into paper stack must rip a random QWER skill");
        }

        [Test]
        public void ShieldBlocksStackHit_AndProtectedEnemyDoesNotTrigger()
        {
            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);

            // Invulnerable / protected enemy passes through without triggering or wasting the stack.
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, 0.5f);
            enemy.Position = stackPos;
            Step(0.1f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count, "Protected enemies must not trigger the paper stack");

            // Remove protection, add a LVL 2 shield, and knock enemy into the stack -> blocked!
            enemy.Position = new Vector2(180f, 0f);
            Step(0.5f);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 1.0f, angle: 360f, parry: ParryKind.None);
            float hpBefore = enemy.Health;
            sim.ApplyKnockback(enemy, rohan, Vector2.UnitX, 140f, 0.14f, isDirect: false);
            Step(0.5f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count);
            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "Higher-LVL shield must block paper stack damage");
            Assert.IsNull(RohanRippedPageModifier.Of(enemy, rohan), "Blocked paper stack must not rip a page");
            Assert.IsNull(RohanPaperMarkModifier.Of(enemy, rohan), "Blocked paper stack must not apply Q stacks");
        }

        [Test]
        public void SnapshotRoundTrip_PreservesActiveStacksCooldownAndBurstDedupe()
        {
            var stackPos = new Vector2(320f, 80f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);
            float remBefore = Stack.ActiveStacks[0].Remaining;
            float cdBefore = Stack.CooldownRemaining;

            RoundTrip();

            Assert.AreEqual(1, Stack.ActiveStacks.Count);
            Assert.AreEqual(stackPos.X, Stack.ActiveStacks[0].Position.X, 1e-3f);
            Assert.AreEqual(stackPos.Y, Stack.ActiveStacks[0].Position.Y, 1e-3f);
            Assert.AreEqual(remBefore, Stack.ActiveStacks[0].Remaining, 1e-3f);
            Assert.AreEqual(cdBefore, Stack.CooldownRemaining, 1e-3f);
            Assert.IsTrue(Rip.IsReady);

            // Trigger burst, round-trip mid-flight, and verify triggering enemy still takes only 1 hit total.
            enemy.Position = stackPos;
            float hpBefore = enemy.Health;
            sim.Step();
            RoundTrip();
            Step(0.5f);

            Assert.AreEqual(ExpectedSingleSheetDamage(), hpBefore - enemy.Health, 0.5f,
                "Burst hit deduplication must survive snapshot round-trip");
            Assert.AreEqual(1, RohanPaperMarkModifier.Of(enemy, rohan)?.Hits ?? 0);
        }

        [Test]
        public void HigherLevelDash_OverpowersPaperStackWithoutTakingDamageOrMark()
        {
            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            enemy.Position = new Vector2(180f, 0f);
            float hpBefore = enemy.Health;
            sim.StartDash(enemy, null, new Vector2(520f, 0f), 1400f,
                new DashParams { Level = 2, Duration = 0.4f, HitRadius = 60f });
            Step(0.35f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Paper stack should burst on contact");
            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "LVL 2 dash must overpower LVL 1 paper stack without taking damage");
            Assert.IsNull(RohanPaperMarkModifier.Of(enemy, rohan), "Overpowered paper stack must not apply Q stacks");
        }

        [Test]
        public void PaperStack_RejectsPlacementTooCloseToExistingStack()
        {
            var firstPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, firstPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            Step(Stack.Cooldown + 0.1f);
            Assert.IsTrue(Stack.IsReady);

            // Same spot and closer than MinStackSpacing (200) must be rejected without spending cooldown.
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(ESlot, firstPos)));
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(ESlot, firstPos + new Vector2(Stack.MinStackSpacing - 20f, 0f))));
            Assert.IsTrue(Stack.IsReady);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            // At or beyond MinStackSpacing succeeds cleanly.
            var secondPos = firstPos + new Vector2(Stack.MinStackSpacing + 10f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, secondPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(2, Stack.ActiveStacks.Count);
        }

        void UnlockManuscriptDetonation()
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(rohan.Loadout, RohanTalents.ManuscriptDetonation, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(rohan, RohanTalents.ManuscriptDetonation));
        }

        [Test]
        public void ManuscriptDetonation_IncreasesMaxStacksTo4_ReducesCooldown_AndExtendsDuration()
        {
            Assert.AreEqual(3, Stack.EffectiveMaxStacks(rohan));
            Assert.AreEqual(Stack.Cooldown, Stack.EffectiveCooldown(rohan), 1e-3f);
            Assert.AreEqual(Stack.StackDuration, Stack.EffectiveStackDuration(rohan), 1e-3f);

            UnlockManuscriptDetonation();
            Assert.AreEqual(4, Stack.EffectiveMaxStacks(rohan));
            Assert.AreEqual(Stack.Cooldown - RohanTalents.ManuscriptCooldownReduction, Stack.EffectiveCooldown(rohan), 1e-3f);
            Assert.AreEqual(Stack.StackDuration + RohanTalents.ManuscriptDurationBonus, Stack.EffectiveStackDuration(rohan), 1e-3f);

            var points = new[]
            {
                new Vector2(220f, 0f),
                new Vector2(0f, 220f),
                new Vector2(-220f, 0f),
                new Vector2(0f, -220f),
            };
            for (int i = 0; i < points.Length; i++)
            {
                Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, points[i])));
                Step(Stack.CastTime + 0.04f);
                Assert.AreEqual(i + 1, Stack.ActiveStacks.Count);
                Assert.LessOrEqual(Stack.CooldownRemaining, Stack.Cooldown - RohanTalents.ManuscriptCooldownReduction + 0.05f);
                if (i < points.Length - 1)
                    Step(Stack.EffectiveCooldown(rohan) + 0.05f);
            }
            Assert.AreEqual(4, Stack.ActiveStacks.Count, "Manuscript Detonation must allow 4 simultaneous paper stacks");
        }

        [Test]
        public void ManuscriptDetonation_QSheetPiercesStack_ExplodesAoE_AndMarksTargetToFull3()
        {
            UnlockManuscriptDetonation();
            int qSlot = Loadouts.Slots(Loadouts.Rohan)[0];
            var target = sim.Spawn(1, new Vector2(560f, 0f), 4000f, 320f, Loadouts.LiShuwen);
            target.MagicResistance = 0.25f;
            enemy.Position = new Vector2(-2000f, 0f);

            var stackPos = new Vector2(320f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);

            // Enemy sits behind the stack inside the 320 explosion radius: Q sheet pierces stack, detonates it (+2 marks, AoE dmg, knockback),
            // and then the same Q sheet continues flying into the enemy (+1 mark -> 3 total!).
            float hpBefore = target.Health;
            float xBefore = target.Position.X;

            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qSlot, target.Position)));
            Step(PaperQ.CastTime + 0.65f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Q sheet must detonate the paper stack");
            float expectedExpl = rohan.Intelligence * RohanTalents.ManuscriptDamageMultiplier * (1f - target.MagicResistance);
            float expectedQ = rohan.Intelligence * PaperQ.DamageMultiplier * (1f - target.MagicResistance);
            Assert.AreEqual(expectedExpl + expectedQ, hpBefore - target.Health, 1.0f,
                "Piercing Q sheet must deal Manuscript Detonation AoE damage plus the Q sheet hit (without duplicate fan sheet hits)");
            Assert.AreEqual(3, RohanPaperMarkModifier.Of(target, rohan)?.Hits ?? 0,
                "Explosion (+2) + piercing Q sheet (+1) must stack Q mark straight to 3");
            Assert.Greater(target.Position.X, xBefore + 100f,
                "Manuscript Detonation must knock affected enemies outward from the stack");
        }

        [Test]
        public void ManuscriptDetonation_ChainsNeighboringStacksAfterDelay_AndSurvivesSnapshotRoundTrip()
        {
            UnlockManuscriptDetonation();
            int qSlot = Loadouts.Slots(Loadouts.Rohan)[0];
            var target = sim.Spawn(1, new Vector2(410f, 490f), 4000f, 320f, Loadouts.LiShuwen);
            target.MagicResistance = 0.25f;
            enemy.Position = new Vector2(-2000f, 0f);

            var stack1 = new Vector2(300f, 0f);
            var stack2 = new Vector2(300f, 260f); // within 320 chain radius, off the Q line
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stack1)));
            Step(Stack.CastTime + Stack.EffectiveCooldown(rohan) + 0.05f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stack2)));
            Step(Stack.CastTime + 0.04f);
            Assert.AreEqual(2, Stack.ActiveStacks.Count);

            float hpBefore = target.Health;

            // Fire Q along +X through stack1 only.
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qSlot, new Vector2(900f, 0f))));
            Step(PaperQ.CastTime + 0.14f);

            // Stack1 has detonated and armed stack2's chain timer.
            Assert.AreEqual(1, Stack.ActiveStacks.Count, "Stack1 should detonate while stack2 is still armed for chain delay");
            Assert.Greater(Stack.ActiveStacks[0].ChainRemaining, 0f, "Neighboring stack must have a live chain timer");

            // Round-trip snapshot while chain timer is ticking.
            int targetId = target.Id;
            RoundTrip();
            target = sim.GetUnit(targetId);
            Assert.AreEqual(1, Stack.ActiveStacks.Count);
            Assert.Greater(Stack.ActiveStacks[0].ChainRemaining, 0f, "Chain timer must survive snapshot round-trip");

            Step(RohanTalents.ManuscriptChainDelay + 0.25f);
            Assert.AreEqual(0, Stack.ActiveStacks.Count, "Chained stack2 must detonate after chain delay");
            float expectedExpl = rohan.Intelligence * RohanTalents.ManuscriptDamageMultiplier * (1f - target.MagicResistance);
            Assert.AreEqual(expectedExpl, hpBefore - target.Health, 1.0f,
                "Chained stack2 detonation must damage enemies in its 320 radius");
            Assert.AreEqual(RohanTalents.ManuscriptMarkStacks, RohanPaperMarkModifier.Of(target, rohan)?.Hits ?? 0);
        }

        [Test]
        public void ManuscriptDetonation_KnockbackIntoStack_RipsVictimAndExplodesNearbyEnemies()
        {
            UnlockManuscriptDetonation();
            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);

            var bystander = sim.Spawn(1, new Vector2(300f, 220f), 4000f, 320f, Loadouts.Ikki);
            bystander.MagicResistance = 0.25f;
            float bystanderHp = bystander.Health;

            enemy.Position = new Vector2(180f, 0f);
            float victimHp = enemy.Health;
            sim.ApplyKnockback(enemy, rohan, Vector2.UnitX, 140f, 0.14f, isDirect: false);
            Step(0.5f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count);
            float expectedVictim = ExpectedSingleSheetDamage() * Stack.KnockbackDamageMultiplier;
            float expectedBystander = rohan.Intelligence * RohanTalents.ManuscriptDamageMultiplier * (1f - bystander.MagicResistance);
            Assert.AreEqual(expectedVictim, victimHp - enemy.Health, 1.0f, "Knocked-in victim receives 3x stack damage");
            Assert.IsNotNull(RohanRippedPageModifier.Of(enemy, rohan), "Knocked-in victim still gets a skill page ripped");
            Assert.AreEqual(RohanTalents.ManuscriptMarkStacks, RohanPaperMarkModifier.Of(enemy, rohan)?.Hits ?? 0);

            Assert.AreEqual(expectedBystander, bystanderHp - bystander.Health, 1.0f,
                "Nearby enemies in 320 radius receive Manuscript Detonation AoE damage");
            Assert.AreEqual(RohanTalents.ManuscriptMarkStacks, RohanPaperMarkModifier.Of(bystander, rohan)?.Hits ?? 0);
            Assert.Greater(bystander.Position.Y, 320f, "Bystander must be knocked outward by Manuscript Detonation");
        }

        [Test]
        public void ManuscriptDetonation_RespectsShieldsHigherDashAndReactionCharm()
        {
            UnlockManuscriptDetonation();
            int qSlot = Loadouts.Slots(Loadouts.Rohan)[0];
            enemy.Position = new Vector2(-2000f, 0f);

            var stackPos = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(ESlot, stackPos)));
            Step(Stack.CastTime + 0.04f);

            // Shielded enemy (LVL 2) and Reaction-Charm stun-guarded enemy inside 320 radius.
            var shielded = sim.Spawn(1, new Vector2(300f, 180f), 4000f, 320f, Loadouts.LiShuwen);
            sim.ApplyDefense(shielded, shielded, level: 2, duration: 1.5f, angle: 360f, parry: ParryKind.None);
            float shieldedHp = shielded.Health;
            var shieldedPos = shielded.Position;

            var charmed = sim.Spawn(1, new Vector2(300f, -180f), 4000f, 320f, Loadouts.LiShuwen);
            var charm = sim.ApplyModifier<ReactionCharmModifier>(charmed, charmed, 2f);
            charm.StunGuardActive = true;
            charm.DamageThreshold = 10000f;
            var charmedPos = charmed.Position;

            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qSlot, new Vector2(800f, 0f))));
            Step(PaperQ.CastTime + 0.45f);

            Assert.AreEqual(0, Stack.ActiveStacks.Count);
            Assert.AreEqual(shieldedHp, shielded.Health, 1e-3f, "LVL 2 shield must block Manuscript Detonation damage");
            Assert.AreEqual(shieldedPos.Y, shielded.Position.Y, 1e-2f, "Shielded enemy must not be knocked back");
            Assert.IsNull(RohanPaperMarkModifier.Of(shielded, rohan), "Blocked detonation must not apply Q marks");

            Assert.AreEqual(charmedPos.Y, charmed.Position.Y, 1e-2f,
                "Reaction Charm StunGuardActive must block Manuscript Detonation knockback");
        }
    }
}
