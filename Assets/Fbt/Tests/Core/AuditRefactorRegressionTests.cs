using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class AuditRefactorRegressionTests
    {
        [OneTimeSetUp]
        public void OneTimeSetUp() => TestData.EnsureNpcLoaded();

        [Test]
        public void HeiW_And_HeiDaggerNetwork_RefillCharges_ReturnRefundedSeconds()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2200f, 340f, Loadouts.Hei);
            var w = HeiW.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            Assert.IsNotNull(w);
            Assert.IsNotNull(net);

            int wIdx = SimTest.AbilityIndex<HeiW>(hei);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(300f, 0f), 320f)));
            for (int tick = 0; tick < TestTime.Ticks(0.8f) && w.ChargeRestoreRemaining <= 0f; tick++)
                sim.Step();
            float expectedWRefund = w.ChargeRestoreRemaining;
            Assert.Greater(expectedWRefund, 0f, "Casting HeiW must start charge restoration.");
            float wRefund = w.RefillCharges(hei);
            Assert.AreEqual(expectedWRefund, wRefund, 1e-3f, "HeiW.RefillCharges must report refunded charge seconds for Upgraded Zelretch.");
            Assert.AreEqual(w.EffectiveMaxCharges(hei), w.Charges);

            net.Charges = 1;
            net.ChargeRestoreRemaining = 4.5f;
            int missing = net.EffectiveMaxCharges(hei) - 1;
            float perCharge = net.EffectiveChargeRestoreTime(hei) * hei.CooldownMultiplier;
            float expectedNetRefund = 4.5f + System.Math.Max(0, missing - 1) * perCharge;
            float netRefund = net.RefillCharges(hei);
            Assert.AreEqual(expectedNetRefund, netRefund, 1e-3f, "HeiDaggerNetwork.RefillCharges must report total refunded seconds.");
            Assert.AreEqual(net.EffectiveMaxCharges(hei), net.Charges);
        }

        [Test]
        public void HeiF_SteelThreadDefense_HasSourceAndIsRemovedOnCancel()
        {
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2200f, 340f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2500f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SteelThreadMastery));

            var f = HeiF.Of(hei);
            int fIdx = SimTest.AbilityIndex<HeiF>(hei);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)));
            DefenseModifier found = null;
            for (int tick = 0; tick < TestTime.Ticks(0.9f) && found == null; tick++)
            {
                sim.Step();
                if (!f.Weaving) continue;
                for (int i = 0; i < hei.Modifiers.Count; i++)
                    if (hei.Modifiers[i] is DefenseModifier dm && dm.SourceAbility == fIdx)
                    {
                        found = dm;
                        break;
                    }
            }
            Assert.IsNotNull(found, "HeiF SteelThreadMastery defense must record SourceAbility so cancel/interrupt removes it.");

            f.CancelActive(sim, hei);
            bool stillHas = false;
            for (int i = 0; i < hei.Modifiers.Count; i++)
                if (hei.Modifiers[i] is DefenseModifier dm && dm.SourceAbility == fIdx)
                    stillHas = true;
            Assert.IsFalse(stillHas, "Cancelling HeiF must remove its weave defense.");
        }

        [Test]
        public void RohanStand_StunnedPastLeash_RecallsAfterMaxStunnedLeashHold_AndUsesEffectiveLeashRange()
        {
            var sim = new Simulation();
            var rohan = sim.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);
            var enemy = sim.Spawn(1, new Vector2(250f, 0f), 2500f, 320f, Loadouts.Ikki);
            var ctrl = RohanStandController.Of(rohan);
            Assert.IsNotNull(ctrl);

            var stand = ctrl.SummonOrCommandStand(sim, rohan, new Vector2(300f, 0f), Vector2.UnitX,
                RohanStandAction.Summon, actionDuration: 0.2f, holdDuration: 0.5f);
            Assert.IsNotNull(stand);

            // Push Stand past leash and apply a long stun; MaxStunnedLeashHold cap must force recall instead of hanging forever.
            stand.Position = new Vector2(ctrl.EffectiveLeashRange(rohan) + 250f, 0f);
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(stand, enemy, 5.0f));
            ctrl.MaxStunnedLeashHold = 0.5f;

            SimTest.StepSeconds(sim, 0.6f);
            Assert.IsNull(ctrl.GetActiveStand(sim), "Stunned Rohan Stand beyond leash must recall once MaxStunnedLeashHold elapses.");
            Assert.Greater(ctrl.ResummonRemaining, 0f, "Recalled Rohan Stand must schedule resummon.");

            // Snapshot round-trip preserves StunnedLeashElapsed cleanly on StandControllerAbility.
            var mirror = SimTest.RoundTrip(sim);
            Assert.AreEqual(ctrl.ResummonRemaining, RohanStandController.Of(mirror.GetUnit(rohan.Id)).ResummonRemaining, 1e-4f);
        }

        [Test]
        public void VespaW_ChargeRestore_ScalesWithCooldownMultiplier()
        {
            var sim = new Simulation();
            var vespa = sim.Spawn(0, Vector2.Zero, 2200f, 330f, Loadouts.Vespa);
            var w = VespaW.Of(vespa);
            Assert.IsNotNull(w);
            int wIdx = SimTest.AbilityIndex<VespaW>(vespa);

            float baseTime = w.EffectiveChargeRestoreTime(vespa);
            vespa.modifiers.Add(new TestCooldownReductionModifier { Parent = vespa, Caster = vespa, Remaining = 10f });
            float scaledTime = w.EffectiveChargeRestoreTime(vespa);
            Assert.AreEqual(baseTime * 0.75f, scaledTime, 1e-3f, "VespaW charge restore time must scale with owner CooldownMultiplier.");

            Assert.IsTrue(sim.Apply(vespa, Order.Cast(wIdx, new Vector2(300f, 0f))));
            SimTest.StepSeconds(sim, 0.1f);
            Assert.LessOrEqual(w.ChargeRestoreRemaining, scaledTime + 1e-3f);
        }

        [Test]
        public void Simulation_HasBlockingDefense_RespectsItemDefenseBonusAndBypassedByUnitTarget()
        {
            var sim = new Simulation();
            var attacker = sim.Spawn(0, Vector2.Zero, 2200f, 330f, Loadouts.LeiHeng);
            var defender = sim.Spawn(1, new Vector2(120f, 0f), 2200f, 330f, Loadouts.Ikki);

            // Item shield (SourceAbility == -1) must NOT receive non-item matchup CasterVsParentLevelBonus,
            // and MUST receive CombatLevelAppliesToItems CasterVsParentLevelBonus.
            sim.ApplyDefense(defender, defender, level: 1, duration: 2f, angle: 360f, parry: ParryKind.None, source: null);
            var nonItemMod = new TestMatchupBoostModifier(appliesToItems: false) { Parent = attacker, Caster = defender, Remaining = 2f };
            attacker.modifiers.Add(nonItemMod);
            Assert.IsFalse(Simulation.HasBlockingDefense(defender, attacker, attackLevel: 2, Vector2.UnitX),
                "HasBlockingDefense must pass isItem: d.SourceAbility < 0 so non-item matchup bonuses do not boost item shields.");
            attacker.modifiers.Remove(nonItemMod);
            attacker.modifiers.Add(new TestMatchupBoostModifier(appliesToItems: true) { Parent = attacker, Caster = defender, Remaining = 2f });
            Assert.IsTrue(Simulation.HasBlockingDefense(defender, attacker, attackLevel: 2, Vector2.UnitX),
                "HasBlockingDefense must apply CombatLevelAppliesToItems matchup bonuses to item shields.");

            // BypassedByUnitTarget shields must not block unit-targeted checks.
            sim.ApplyDefense(defender, defender, level: 3, duration: 2f, angle: 360f, parry: ParryKind.None, source: null, bypassedByUnitTarget: true);
            Assert.IsTrue(Simulation.HasBlockingDefense(defender, attacker, attackLevel: 2, Vector2.UnitX, isUnitTargeted: false));
            Assert.IsFalse(Simulation.HasBlockingDefense(defender, attacker, attackLevel: 2, Vector2.UnitX, isUnitTargeted: true));
        }

        [Test]
        public void Bruno_CanGrabChecksBoostedDashLevel_AndBlocksEqualLevelDash()
        {
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2200f, 330f, Loadouts.Bruno);
            var runner = sim.Spawn(1, new Vector2(200f, 0f), 2200f, 330f, Loadouts.Ikki);

            runner.Dash = new DashState(
                runner.Position + new Vector2(400f, 0f),
                speed: 1200f,
                abilityIndex: 0,
                p: new DashParams { Level = 1, Duration = 0.5f });

            Assert.IsFalse(Simulation.CanGrabEnemy(sim, bruno, runner, combatLevel: 1),
                "Equal-LVL dash must not be grabbable by a LVL 1 grab.");
            Assert.IsTrue(Simulation.CanGrabEnemy(sim, bruno, runner, combatLevel: 2),
                "Strictly higher-LVL grab must still catch a stoppable lower-LVL dash.");
        }

        sealed class TestMatchupBoostModifier : Modifier
        {
            readonly bool appliesToItems;
            public TestMatchupBoostModifier(bool appliesToItems) => this.appliesToItems = appliesToItems;
            public override int CasterVsParentLevelBonus => 1;
            public override bool CombatLevelAppliesToItems => appliesToItems;
        }

        sealed class TestCooldownReductionModifier : Modifier
        {
            public override float CooldownPercent => -25f;
        }
    }
}
