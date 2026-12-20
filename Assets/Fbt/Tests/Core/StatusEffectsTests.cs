using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    /// <summary>Shared Burn / Tremor appliers (<see cref="StatusEffects"/>) and split Tremor Burst parts.</summary>
    public class StatusEffectsTests
    {
        static readonly TremorParams Tremor = new TremorParams(maxStacks: 10, duration: 9f, stunPerStack: 0.2f);

        [SetUp]
        public void SetUp() => TestData.EnsureNpcLoaded();

        static Unit SpawnDummy(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 10000f, 300f, Loadouts.Proto);

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static int[] BurstInParts(Simulation sim, Unit burster, Unit target, int parts)
        {
            var removed = new int[parts];
            for (int i = 0; i < parts; i++)
            {
                int before = TremorModifier.Of(target)?.Stacks ?? 0;
                sim.DetonateTremorBurst(burster, target, allowFriendly: false, forceScorch: false,
                    maxStunDuration: 0f, out _, new TremorBurstPart(i, parts));
                removed[i] = before - (TremorModifier.Of(target)?.Stacks ?? 0);
            }
            return removed;
        }

        [TestCase(9, new int[] { 3, 3, 3 })]
        [TestCase(7, new int[] { 3, 2, 2 })]
        public void SplitBurst_RemovesCeilOfStacksPerPartsLeft_AndClearsTremorOnFinalPart(int stacks, int[] expected)
        {
            var sim = new Simulation();
            var caster = SpawnDummy(sim, 0, Vector2.Zero);
            var target = SpawnDummy(sim, 1, new Vector2(300f, 0f));
            Assert.IsTrue(StatusEffects.AddTremor(sim, caster, target, stacks, Tremor));
            Assert.AreEqual(stacks, TremorModifier.Of(target).Stacks);

            var removed = BurstInParts(sim, caster, target, 3);

            CollectionAssert.AreEqual(expected, removed);
            Assert.IsNull(TremorModifier.Of(target), "The final part must consume the rest of the Tremor.");
        }

        [Test]
        public void WholeBurst_DefaultPart_RemovesAllStacks()
        {
            var sim = new Simulation();
            var caster = SpawnDummy(sim, 0, Vector2.Zero);
            var target = SpawnDummy(sim, 1, new Vector2(300f, 0f));
            StatusEffects.AddTremor(sim, caster, target, 7, Tremor);

            float stun = sim.DetonateTremorBurst(caster, target, allowFriendly: false, forceScorch: false,
                maxStunDuration: 0f, out _);

            Assert.IsNull(TremorModifier.Of(target), "A whole burst must consume every Tremor stack.");
            Assert.AreEqual(7 * Tremor.StunPerStack, stun, 1e-4f);
        }

        [Test]
        public void SplitScorchBurst_DealsWholeBurstDamageInTotal_AndAddsBonusBurnOnce()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LeiHengHero);
            var lh = sim.Spawn(0, Vector2.Zero, Kv1.Float(kv, "StatusHealth", 2200f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.LeiHeng);
            var whole = SpawnDummy(sim, 1, new Vector2(300f, 0f));
            var split = SpawnDummy(sim, 1, new Vector2(300f, 300f));
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStarsBlade));
            var d = LeiHengD.Of(lh);
            Assert.Greater(d.ScorchDamagePerBurn, 0f);

            foreach (var enemy in new[] { whole, split })
            {
                d.ApplyBurn(sim, lh, enemy, 5);
                d.AddTremor(sim, lh, enemy, 6);
                Assert.AreEqual(TremorFlavor.Scorch, TremorModifier.Of(enemy).Flavors);
            }

            float wholeHp = whole.Health;
            sim.DetonateTremorBurst(lh, whole, allowFriendly: false, forceScorch: false, maxStunDuration: 1.8f, out bool wholeScorch);
            float wholeDamage = wholeHp - whole.Health;

            float splitHp = split.Health;
            var burnAfterPart = new int[3];
            for (int i = 0; i < 3; i++)
            {
                sim.DetonateTremorBurst(lh, split, allowFriendly: false, forceScorch: false, maxStunDuration: 1.8f,
                    out bool partScorch, new TremorBurstPart(i, 3));
                Assert.IsTrue(partScorch, $"Part {i} must resolve Scorch.");
                burnAfterPart[i] = BurnModifier.Of(split).Stacks;
            }
            float splitDamage = splitHp - split.Health;

            Assert.IsTrue(wholeScorch);
            Assert.Greater(wholeDamage, 0f);
            Assert.AreEqual(wholeDamage, splitDamage, wholeDamage * 1e-3f, "Split Scorch must total one whole burst's damage.");
            int bonus = LeiHengTalents.ScorchBonusBurnStacks;
            CollectionAssert.AreEqual(new[] { 5, 5, 5 + bonus }, burnAfterPart, "Bonus Burn must land only on the final part.");
            Assert.AreEqual(BurnModifier.Of(whole).Stacks, BurnModifier.Of(split).Stacks);
        }

        [Test]
        public void ApplyBurn_StacksRefreshesAllToDurationClampsToCap_AndKeepsHigherCapAndDps()
        {
            var sim = new Simulation();
            var caster = SpawnDummy(sim, 0, Vector2.Zero);
            var ally = SpawnDummy(sim, 0, new Vector2(0f, 300f));
            var target = SpawnDummy(sim, 1, new Vector2(300f, 0f));
            var p = new BurnParams(maxStacks: 5, dpsPerStack: 10f, duration: 4f);

            Assert.IsFalse(StatusEffects.ApplyBurn(sim, caster, ally, 3, p), "Burn must not hit allies without allowFriendly.");
            Assert.IsNull(BurnModifier.Of(ally));

            Assert.IsTrue(StatusEffects.ApplyBurn(sim, caster, target, 3, p));
            var burn = BurnModifier.Of(target);
            Assert.AreEqual(3, burn.Stacks);
            Assert.AreEqual(4f, burn.Remaining, 1e-4f);
            Assert.IsFalse(burn.ChokeActive);

            StepSeconds(sim, 1f);
            Assert.Less(burn.Remaining, 3.1f);
            StatusEffects.ApplyBurn(sim, caster, target, 1, p);
            Assert.AreEqual(4, burn.Stacks);
            Assert.AreEqual(4f, burn.Remaining, 1e-4f, "Reapplying refreshes every stack to the full duration.");

            StatusEffects.ApplyBurn(sim, caster, target, 5, p);
            Assert.AreEqual(5, burn.Stacks, "Stacks clamp to MaxStacks.");

            var weaker = new BurnParams(maxStacks: 8, dpsPerStack: 5f, duration: 2f);
            StatusEffects.ApplyBurn(sim, caster, target, 2, weaker, choke: true);
            Assert.AreEqual(8, burn.MaxStacks, "Higher cap wins.");
            Assert.AreEqual(7, burn.Stacks);
            Assert.AreEqual(10f, burn.DpsPerStack, 1e-4f, "Higher DPS wins.");
            Assert.AreEqual(2f, burn.TotalDuration, 1e-4f, "Total duration takes the latest applier's.");
            Assert.AreEqual(4f, burn.Remaining, 1e-4f, "Remaining never shrinks on reapply.");
            Assert.IsTrue(burn.ChokeActive);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void SplitBurst_WithFewerStacksThanParts_PreservesAllyLeiHengScorchAcrossAllParts(int tremorStacks)
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.LeiHengHero);
            var lh = sim.Spawn(0, Vector2.Zero, Kv1.Float(kv, "StatusHealth", 2200f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.LeiHeng);
            var allyBurster = SpawnDummy(sim, 0, new Vector2(0f, 200f));
            var whole = SpawnDummy(sim, 1, new Vector2(300f, 0f));
            var split = SpawnDummy(sim, 1, new Vector2(300f, 300f));

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStarsBlade));
            var d = LeiHengD.Of(lh);

            foreach (var enemy in new[] { whole, split })
            {
                d.ApplyBurn(sim, lh, enemy, 5);
                d.AddTremor(sim, lh, enemy, tremorStacks);
                Assert.AreEqual(TremorFlavor.Scorch, TremorModifier.Of(enemy).Flavors);
            }

            float wholeHp = whole.Health;
            sim.DetonateTremorBurst(allyBurster, whole, allowFriendly: false, forceScorch: false, maxStunDuration: 1.8f, out bool wholeScorch);
            float wholeDamage = wholeHp - whole.Health;

            float splitHp = split.Health;
            var burnAfterPart = new int[3];
            for (int i = 0; i < 3; i++)
            {
                sim.DetonateTremorBurst(allyBurster, split, allowFriendly: false, forceScorch: false, maxStunDuration: 1.8f,
                    out bool partScorch, new TremorBurstPart(i, 3));
                Assert.IsTrue(partScorch, $"Part {i} of 3 must preserve ally Lei Heng Scorch even with only {tremorStacks} Tremor stack(s).");
                burnAfterPart[i] = BurnModifier.Of(split).Stacks;
            }
            float splitDamage = splitHp - split.Health;

            Assert.IsTrue(wholeScorch);
            Assert.Greater(wholeDamage, 0f);
            Assert.AreEqual(wholeDamage, splitDamage, wholeDamage * 1e-3f, "Total split Scorch damage must match whole burst.");
            Assert.IsNull(TremorModifier.Of(split), "Final part must consume all remaining Tremor.");
            int bonus = LeiHengTalents.ScorchBonusBurnStacks;
            CollectionAssert.AreEqual(new[] { 5, 5, 5 + bonus }, burnAfterPart, "Bonus Burn must land only on the final part.");
        }
    }
}
