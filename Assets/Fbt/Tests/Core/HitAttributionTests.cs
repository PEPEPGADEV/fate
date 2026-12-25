using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// A hit that lands after its cast or dash is over still reaches <see cref="IIncomingHitInterceptor"/> with its real
    /// ability, LVL and cast, for every hero with delayed strikes.
    /// </summary>
    public sealed class HitAttributionTests
    {
        sealed class Recorder : Ability, IIncomingHitInterceptor, IIncomingControlInterceptor
        {
            public readonly List<IncomingHit> Hits = new List<IncomingHit>();
            public readonly List<IncomingHit> Controls = new List<IncomingHit>();
            public readonly HashSet<(int abilityIndex, CastRef cast)> DistinctJudgements = new HashSet<(int, CastRef)>();
            public float GrazeScale = 1f;
            public bool BlockControl;
            public bool BlockFollowUpOnGraze;
            long grazedTick = -1;
            int grazedAttackerId = -1;
            int grazedAbilityIndex = -1;
            CastRef grazedCast = CastRef.None;

            public void Clear()
            {
                Hits.Clear();
                Controls.Clear();
                DistinctJudgements.Clear();
                grazedTick = -1;
                grazedAttackerId = -1;
                grazedAbilityIndex = -1;
                grazedCast = CastRef.None;
            }

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }

            bool IIncomingHitInterceptor.InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount)
            {
                Hits.Add(hit);
                DistinctJudgements.Add((hit.AbilityIndex, hit.Cast));
                if (GrazeScale < 1f)
                {
                    amount *= GrazeScale;
                    grazedTick = sim.Tick;
                    grazedAttackerId = hit.Source?.Id ?? -1;
                    grazedAbilityIndex = hit.AbilityIndex;
                    grazedCast = hit.Cast;
                }
                return false;
            }

            bool IIncomingHitInterceptor.BlocksSameTickAbilityFollowUp(Simulation sim, Unit owner, Unit attacker, int abilityIndex, in CastRef cast, bool includeGraze) =>
                BlockFollowUpOnGraze && includeGraze && sim.Tick == grazedTick
                && attacker != null && attacker.Id == grazedAttackerId
                && abilityIndex == grazedAbilityIndex && cast.Equals(grazedCast);

            bool IIncomingControlInterceptor.InterceptControl(Simulation sim, Unit owner, in IncomingHit hit)
            {
                Controls.Add(hit);
                DistinctJudgements.Add((hit.AbilityIndex, hit.Cast));
                return BlockControl;
            }
        }

        /// <summary>Strikes 0.3 s after its cast, whatever the caster does meanwhile.</summary>
        sealed class LateStrike : Ability
        {
            float wait;
            int targetId;
            public int Level = 3;
            public override int BaseCombatLevel => Level;
            public override bool RequiresUnitTarget => true;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                wait = 0.3f;
                targetId = target.Unit.Id;
            }
            internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
            {
                if (wait <= 0f) return;
                wait -= dt;
                if (wait <= 0f) sim.ApplyDamage(caster, sim.GetUnit(targetId), 100f);
            }
        }

        sealed class LongCast : Ability
        {
            public override int BaseCombatLevel => 1;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
        }

        Simulation sim;
        Unit dummy;
        Recorder recorder;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            dummy = sim.Spawn(0, Vector2.Zero, 50000f, 300f);
            recorder = dummy.AddAbility(new Recorder());
        }

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        Unit CastAt(string loadout, int index, float distance, double seconds)
        {
            var enemy = sim.Spawn(1, new Vector2(distance, 0f), 5000f, 350f, loadout);
            enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
            var order = enemy.Abilities[index].RequiresUnitTarget ? Order.CastOn(index, dummy.Id, dummy.Position) : Order.Cast(index, dummy.Position);
            Assert.IsTrue(sim.Apply(enemy, order));
            Run(seconds);
            return enemy;
        }

        string Levels => string.Join(",", recorder.Hits.Select(h => h.Level));

        [TestCase(Loadouts.LeiHeng, 5, 250f, "2,2,3")]
        [TestCase(Loadouts.LeiHeng, 6, 500f, "2")]
        [TestCase(Loadouts.LiShuwen, 3, 300f, "-1,-1,-1,-1,-1,-1")] // no LVL of its own
        [TestCase(Loadouts.Ikki, 1, 0f, "1")]
        [TestCase(Loadouts.Ikki, 10, 150f, "1,1")]
        public void DelayedHits_CarryTheirAbilityLevelAndCast(string loadout, int index, float distance, string levels)
        {
            // 0 = just past the dash: only the strike at its end reaches.
            if (distance == 0f) distance = HeroData.Value(IkkiW.Name, "dash_distance") + 150f;
            var enemy = CastAt(loadout, index, distance, 4);
            Assert.AreEqual(levels, Levels, $"Last dash ended by {enemy.LastDashEnd} at {enemy.Position}.");
            Assert.IsTrue(recorder.Hits.All(h => h.AbilityIndex == index), "Every hit names its ability.");
            Assert.AreEqual(1, recorder.Hits.Select(h => h.Cast).Distinct().Count(), "One cast, one identity.");
            Assert.AreEqual((int)enemy.LastCastTick, recorder.Hits[0].Cast.Tick);
            Assert.AreEqual(enemy.Abilities[index].RequiresUnitTarget, recorder.Hits[0].Targeted);
        }

        [TestCase(Loadouts.LeiHeng, 0, 250f, 1)]
        [TestCase(Loadouts.LiShuwen, 8, 100f, 3)]
        [TestCase(Loadouts.LiShuwen, 2, 250f, 2)]
        public void EveryHitOfASeries_KeepsItsLevel(string loadout, int index, float distance, int level)
        {
            CastAt(loadout, index, distance, 4);
            Assert.Greater(recorder.Hits.Count, 0);
            Assert.IsTrue(recorder.Hits.All(h => h.AbilityIndex == index && h.Level == level),
                string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void ZenitsuFinisher_HasNoLevelOfItsOwn_AndCountsAsUnknown()
        {
            var zen = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, dummy.Position)));
            Run(2);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, dummy.Position)));
            Run(2);
            Assert.AreEqual("7:1 1:-1", string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void LateHit_IsNotCreditedToTheSkillStartedMeanwhile()
        {
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f);
            enemy.AddAbility(new LateStrike());
            enemy.AddAbility(new LongCast { CastTime = 1f });
            Assert.IsTrue(sim.Apply(enemy, Order.CastOn(0, dummy.Id, dummy.Position)));
            int castTick = (int)enemy.LastCastTick;
            sim.Step();
            sim.Step();
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, dummy.Position)));
            Run(0.4);
            Assert.IsNotNull(enemy.Casting, "The other skill is still being cast.");
            var hit = recorder.Hits.Single();
            Assert.AreEqual(0, hit.AbilityIndex);
            Assert.AreEqual(3, hit.Level);
            Assert.AreEqual(castTick, hit.Cast.Tick);
            Assert.IsTrue(hit.Targeted);
        }

        [Test]
        public void LeiHengCounterSlashes_HaveTheirOwnLevel_NotOfTheReloadDefense()
        {
            var lei = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 350f, Loadouts.LeiHeng);
            sim.AddTalentCurrency(lei, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lei, LeiHengTalents.CapoIIII));
            LeiHengD.Of(lei).Ammo = 1;
            Assert.IsTrue(sim.Apply(lei, Order.Cast(4, dummy.Position)));
            sim.Step();
            sim.ApplyDamage(dummy, lei, 10f);
            Run(0.6);
            Assert.AreEqual("4:3 4:3", string.Join(" ", recorder.Hits.Select(h => $"{h.AbilityIndex}:{h.Level}")));
        }

        [Test]
        public void HitOutsideAnySkill_HasAnUnknownLevel()
        {
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f);
            sim.ApplyDamage(enemy, dummy, 10f);
            Assert.AreEqual(-1, recorder.Hits.Single().AbilityIndex);
            Assert.AreEqual(IncomingHit.UnknownLevel, recorder.Hits.Single().Level);
        }

        [Test]
        public void VespaD_SplitTremorBurst_PreservesFullReverbAndHemorrhage()
        {
            var vespa = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));

            VespaD.ApplyTremor(sim, vespa, dummy, 9);
            dummy.modifiers.RemoveAll(m => m is VespaBleedModifier);
            Assert.AreEqual(9, TremorModifier.Of(dummy)?.Stacks);

            for (int part = 0; part < 3; part++)
                sim.DetonateTremorBurst(vespa, dummy, allowFriendly: false, forceScorch: false, maxStunDuration: 0f, out _, new TremorBurstPart(part, 3));

            Assert.IsNull(TremorModifier.Of(dummy), "All 9 Tremor stacks must be consumed across the 3 split parts.");
            var reverb = dummy.FindModifier<TremorReverbDebuffModifier>();
            Assert.IsNotNull(reverb);
            Assert.AreEqual(9, reverb.Stacks, "Split 3-part burst must accumulate full 9-stack Waspsting Reverb.");
            var bleed = VespaBleedModifier.Of(dummy);
            Assert.IsNotNull(bleed);
            Assert.AreEqual(6, bleed.Stacks, "Split 3-part burst must yield Floor(9 * 0.75) = 6 Beesting Bleed without per-part truncation loss.");

            // Small stack count (< part count) starts with 0 removed on part 0 and must reset cleanly without leaking the previous 9.
            dummy.modifiers.RemoveAll(m => m is VespaBleedModifier || m is TremorReverbDebuffModifier);
            VespaD.ApplyTremor(sim, vespa, dummy, 2);
            dummy.modifiers.RemoveAll(m => m is VespaBleedModifier);
            for (int part = 0; part < 3; part++)
                sim.DetonateTremorBurst(vespa, dummy, allowFriendly: false, forceScorch: false, maxStunDuration: 0f, out _, new TremorBurstPart(part, 3));

            Assert.AreEqual(2, dummy.FindModifier<TremorReverbDebuffModifier>()?.Stacks);
            Assert.AreEqual(1, VespaBleedModifier.Of(dummy)?.Stacks);
        }

        [TestCase(Loadouts.Bruno, 14, 2)]
        [TestCase(Loadouts.Rohan, 2, 2)]
        public void StandDashes_AttributeToOwnerWithProperLevelAndCast(string loadout, int abilityIndex, int expectedLevel)
        {
            var owner = CastAt(loadout, abilityIndex, 260f, 1.2);
            Assert.Greater(recorder.Hits.Count, 0, "Stand dash must land at least one hit.");
            Assert.IsTrue(recorder.Hits.All(h => h.Source == owner && h.AbilityIndex == abilityIndex && h.Level == expectedLevel),
                string.Join(" ", recorder.Hits.Select(h => $"{h.Source?.Id}:{h.AbilityIndex}:{h.Level}")));
            Assert.AreEqual(1, recorder.Hits.Select(h => h.Cast).Distinct().Count(),
                "Stand dash opening hit and follow-up hits must share one owner CastRef.");
            Assert.AreEqual(owner.Id, recorder.Hits[0].Cast.UnitId);
            Assert.AreEqual(abilityIndex, recorder.Hits[0].Cast.AbilityIndex);
        }

        [Test]
        public void RicardoF_CounterLock_RespectsSkillControlInterceptor()
        {
            var ricardo = sim.Spawn(1, new Vector2(180f, 0f), 5000f, 350f, Loadouts.Ricardo);
            ricardo.Facing = ricardo.FacingGoal = new Vector2(-1f, 0f);
            Assert.IsTrue(sim.Apply(ricardo, Order.Cast(4, dummy.Position)));
            Run(0.1);
            Assert.IsTrue(RicardoF.Of(ricardo).Guarding);

            recorder.BlockControl = true;
            using (sim.BeginDamageSourceScope(DamageSourceKind.BasicAttack))
                sim.ApplyDamage(dummy, ricardo, 500f);

            Assert.IsNull(RicardoGrabHoldModifier.Of(dummy, ricardo), "Intercepted counter lock must not apply RicardoGrabHoldModifier.");
            Assert.IsTrue(recorder.Controls.Any(c => c.Source == ricardo && c.AbilityIndex == 4 && c.Level == 2),
                string.Join(" ", recorder.Controls.Select(c => $"{c.AbilityIndex}:{c.Level}")));
        }

        [Test]
        public void HeiW_AirComboGrab_RespectsSkillControlInterceptor()
        {
            var hei = sim.Spawn(1, new Vector2(450f, 0f), 5000f, 350f, Loadouts.Hei);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));

            recorder.BlockControl = true;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, dummy.Id, dummy.Position)));
            Run(1.0);

            Assert.IsFalse(HeiW.Of(hei).IsAirComboActive, "Intercepted Sky Reaper grab must not enter AirCombo.");
            Assert.IsNull(dummy.FindModifier<HeiAirComboModifier>());
            Assert.IsTrue(recorder.Controls.Any(c => c.Source == hei && c.AbilityIndex == 1 && c.Level == 2),
                string.Join(" ", recorder.Controls.Select(c => $"{c.AbilityIndex}:{c.Level}")));
        }

        [Test]
        public void BrunoT_SlamHold_RespectsSkillControlInterceptor()
        {
            var bruno = sim.Spawn(1, new Vector2(250f, 0f), 5000f, 350f, Loadouts.Bruno);
            sim.ApplyKnockback(dummy, bruno, Vector2.UnitX, 10f, 1.0f, height: 220f);
            Run(0.15);
            Assert.Greater(sim.UnitHeight(dummy), 50f);

            recorder.Clear();
            recorder.BlockControl = true;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(11, dummy.Position)));
            Run(0.35);

            var t = BrunoT.Of(bruno);
            Assert.IsNull(BrunoSlamHoldModifier.Of(dummy, bruno), "Intercepted Bruno T must not apply slam hold.");
            Assert.AreEqual(BrunoTPhase.None, t.Phase, "Intercepted Bruno T must abort without entering SlamWindup.");
            Assert.AreEqual(0, t.Stacks);
            Assert.IsTrue(recorder.Controls.Any(c => c.Source == bruno && c.AbilityIndex == 11 && c.Level == 2));
        }

        [Test]
        public void ZenitsuChargedDash_DoesNotMarkTarget_WhenHitIsGrazed()
        {
            var zen = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 350f, Loadouts.Zenitsu);
            ZenitsuD.Of(zen).StoredCharge = 3f;
            recorder.GrazeScale = 0.5f;
            recorder.BlockFollowUpOnGraze = true;

            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, dummy.Position)));
            Run(0.5);

            Assert.Greater(recorder.Hits.Count, 0, "Zenitsu Q dash must reach dummy and trigger graze.");
            Assert.IsFalse(ZenitsuD.Of(zen).HasMark(dummy.Id), "Grazed Zenitsu charged dash must not apply a ZenitsuD mark.");
        }

        [Test]
        public void BrunoD_ExitW_Uppercut_JudgesSingleCastWithoutDoubleDrain()
        {
            sim.Wtf = true;
            var bruno = sim.Spawn(1, new Vector2(390f, 0f), 5000f, 350f, Loadouts.Bruno);
            var d = BrunoD.Of(bruno);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, new Vector2(450f, 0f))));
            Run(0.35);
            bruno.Position = new Vector2(60f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(0, Vector2.Zero)));
            Run(0.35);
            Assert.IsTrue(d.ArePortalsLinked());

            var zEntry = d.GetPortal(0);
            var zExit = d.GetPortal(1);
            bruno.Position = zEntry.Position;
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(zEntry.Position)));
            for (int i = 0; i < Ticks(2.0) && d.Phase != BrunoZipperPhase.Hidden; i++) sim.Step();
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase);
            Run(0.24);

            recorder.Clear();
            recorder.GrazeScale = 0.5f;
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(zExit.Position)));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(4, zExit.Position)));
            Run(0.35);

            int exitWIdx = bruno.abilities.IndexOf(d.ExitW);
            Assert.AreEqual(1, recorder.Hits.Count, "Uppercut must land one damaging hit.");
            Assert.GreaterOrEqual(recorder.Controls.Count, 1, "Uppercut knockback must query control interceptor.");
            Assert.AreEqual(1, recorder.DistinctJudgements.Count, "Uppercut hit and knockback must share one (AbilityIndex, CastRef) without double-judgement.");
            Assert.AreEqual(exitWIdx, recorder.Hits[0].AbilityIndex);
            Assert.AreEqual(1, recorder.Hits[0].Level);
        }

        [Test]
        public void HeiW_SpinThrow_JudgesSingleCastWithoutDoubleDrain()
        {
            var hei = sim.Spawn(1, new Vector2(450f, 0f), 5000f, 350f, Loadouts.Hei);
            hei.Facing = hei.FacingGoal = new Vector2(-1f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, dummy.Position)));
            Run(1.2);
            var q = HeiQ.Of(hei);
            Assert.IsTrue(q.HasActiveTether, "Hei Q must tether dummy before recast.");

            recorder.Clear();
            recorder.GrazeScale = 0.5f;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(200f, 0f))));
            Run(1.6);

            int recastIdx = hei.abilities.IndexOf(q.Recast);
            Assert.GreaterOrEqual(recorder.Hits.Count, 1, "Spin-throw must land damage.");
            Assert.GreaterOrEqual(recorder.Controls.Count, 1, "Spin-throw must apply control/knockback.");
            Assert.AreEqual(1, recorder.DistinctJudgements.Count,
                "HeiW spin-throw damage, knockback, and landing stun must share one (AbilityIndex, CastRef) without double-judgement.");
            Assert.IsTrue(recorder.Hits.All(h => h.AbilityIndex == recastIdx));
            Assert.IsTrue(recorder.Controls.All(c => c.AbilityIndex == recastIdx));
        }
    }
}