using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoBarrierTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnBruno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 330f, Loadouts.Bruno);

        static int BarrierIndex(Unit bruno)
        {
            var slots = Loadouts.Slots(Loadouts.Bruno);
            return slots[3]; // Slot D
        }

        static int OpenZipperIndex(Unit bruno)
        {
            var slots = Loadouts.Slots(Loadouts.Bruno);
            return slots[4]; // Slot F
        }

        static void RaiseBarrier(Simulation sim, Unit bruno, Vector2 aimPoint)
        {
            int idx = BarrierIndex(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(idx, aimPoint)), "Bruno D Stand Barrier must activate");
            sim.Step();
            var b = BrunoStandBarrier.Of(bruno);
            Assert.IsNotNull(b);
            Assert.IsTrue(b.BarrierActive, "BarrierActive must be true after casting D");
        }

        sealed class TestLvlStrike : Ability
        {
            public int Level = 1;
            public float RawDamage = 200f;
            public float StunDuration = 1.0f;
            public float KnockbackDist = 240f;
            public bool StunBeforeDamage;
            public bool AoE;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (AoE)
                {
                    for (int i = 0; i < sim.Units.Count; i++)
                    {
                        var u = sim.Units[i];
                        if (!sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                        HitOne(sim, caster, u);
                    }
                    return;
                }
                if (target.Unit != null)
                    HitOne(sim, caster, target.Unit);
            }

            void HitOne(Simulation sim, Unit caster, Unit victim)
            {
                var dir = Simulation.SafeDirection(caster.Position, victim.Position, Vector2.UnitX, out _);
                float est = sim.EstimateHitDamage(caster, victim, RawDamage, magical: true);
                var def = sim.ResolveDefense(victim, Level, dir, caster.Position, canParry: true, out _,
                    blockedDamage: est, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

                if (StunBeforeDamage)
                {
                    if (StunDuration > 0f) sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
                    sim.ApplyMagicalDamage(caster, victim, RawDamage);
                }
                else
                {
                    sim.ApplyMagicalDamage(caster, victim, RawDamage);
                    if (StunDuration > 0f) sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
                }
                if (KnockbackDist > 0f)
                    sim.ApplyKnockback(victim, caster, dir, KnockbackDist, 0.35f, 80f, source: this);
            }
        }

        [Test]
        public void Slots_PlaceStandBarrierOnD_AndOpenZipperOnF()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var slots = Loadouts.Slots(Loadouts.Bruno);

            Assert.IsInstanceOf<BrunoStandBarrier>(bruno.Abilities[slots[3]], "Slot D (index 3) must be BrunoStandBarrier");
            Assert.IsInstanceOf<BrunoD>(bruno.Abilities[slots[4]], "Slot F (index 4) must be BrunoD (Open Zipper)");

            Assert.IsTrue(sim.TryGetResourceBar(bruno, out var bar));
            Assert.AreEqual(ResourceBarStyle.Barrier, bar.Style);
            Assert.AreEqual(500f, bar.Max, 1e-3f, "Barrier max must be 25% of Bruno's 2000 Max HP");
            Assert.AreEqual(500f, bar.Value, 1e-3f, "Barrier must start at 100% charge");
        }

        [Test]
        public void Activate_SummonsStandInFront_AndBlocksAllOtherActions_UntilReleaseOrStop()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.BlinkDagger));
            int blinkSlot = bruno.FindItemSlot(ItemId.BlinkDagger);
            Assert.GreaterOrEqual(blinkSlot, 0);

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));

            var ctrl = BrunoStandController.Of(bruno);
            var stand = ctrl.GetActiveStand(sim);
            Assert.IsNotNull(stand, "Activating D must summon Sticky Fingers in front of Bruno");
            Assert.Greater(stand.Position.X, bruno.Position.X + 40f, "Stand must stand in front of Bruno");
            Assert.AreEqual(BrunoStandAction.Guard, BrunoStandCore.Of(stand).Action);
            Assert.AreEqual(500f, bruno.Barrier, 1e-3f, "Unit.Barrier must expose active barrier charge");
            Assert.AreSame(bruno, sim.HealthPoolUnit(stand), "HealthPoolUnit must resolve shared-health Stand to Bruno");
            Assert.AreEqual(500f, sim.HealthPoolUnit(stand).Barrier, 1e-3f, "Stand shared HP/barrier pool must expose active D barrier");
            Assert.IsTrue(sim.TryGetResourceBar(stand, out var standBar), "Stand must mirror Bruno's shared barrier resource bar");
            Assert.AreEqual(ResourceBarStyle.Barrier, standBar.Style);
            Assert.AreEqual(500f, standBar.Value, 1e-3f);

            // While holding barrier, Bruno cannot move, attack, cast other skills, or use items.
            Assert.IsFalse(sim.Apply(bruno, Order.Move(new Vector2(0f, 400f))), "Move must be blocked while holding barrier");
            Assert.IsFalse(sim.Apply(bruno, Order.AttackMove(new Vector2(200f, 0f))), "AttackMove must be blocked while holding barrier");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(OpenZipperIndex(bruno), new Vector2(200f, 0f))), "Other skill casts must be blocked");
            Assert.IsFalse(sim.Apply(bruno, Order.UseItem(blinkSlot, new Vector2(200f, 0f))), "Items must be blocked while holding barrier");

            // Pressing D again lowers the barrier cleanly.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(BarrierIndex(bruno), new Vector2(300f, 0f))), "Recasting D must release barrier");
            Assert.IsFalse(BrunoStandBarrier.IsHolding(bruno));
            Assert.AreEqual(0f, bruno.Barrier, 1e-3f, "Unit.Barrier must clear when lowered");

            // Step past short release CD and test Stop (S) release.
            for (int i = 0; i < TestTime.Ticks(0.65f); i++) sim.Step();
            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            Assert.IsTrue(sim.Apply(bruno, Order.Stop()), "Stop (S) must release barrier");
            Assert.IsFalse(BrunoStandBarrier.IsHolding(bruno));
        }

        [Test]
        public void FrontalLvl1Attack_IgnoresEffects_DrainsBarrier_AndOverflowsOnBreak()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f);
            var strike = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 300f, StunDuration = 1.2f, KnockbackDist = 250f });

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var barrier = BrunoStandBarrier.Of(bruno);

            // First frontal LVL 1 hit (300 raw -> 270 after 10% MR vs 500 barrier): stun & knockback ignored, barrier drops to 230, HP untouched!
            Assert.IsTrue(sim.IssueCast(enemy, strike, CastTarget.On(bruno)));
            Assert.IsFalse(bruno.IsStunned, "Frontal LVL 1 attack must not stun Bruno");
            Assert.IsNull(bruno.Knockback, "Frontal LVL 1 attack must not knock back Bruno");
            Assert.AreEqual(2000f, bruno.Health, 1e-2f, "Bruno HP must stay full while barrier absorbs hit");
            Assert.AreEqual(230f, barrier.CurrentCharge(bruno), 1e-2f, "Barrier must take the 270 LVL 1 magic damage");
            Assert.IsTrue(barrier.BarrierActive, "Barrier must remain active above 0");

            // Second frontal LVL 1 hit (270 dmg vs 230 remaining barrier): breaks barrier, 40 overflow hits HP, still blocks breaking stun!
            sim.Step();
            Assert.IsTrue(sim.IssueCast(enemy, strike, CastTarget.On(bruno)));
            Assert.IsFalse(bruno.IsStunned, "Breaking LVL 1 hit's effects were blocked by active LVL 1 barrier");
            Assert.AreEqual(0f, barrier.CurrentCharge(bruno), 1e-2f);
            Assert.IsFalse(barrier.BarrierActive, "Barrier must end when broken to 0");
            Assert.IsTrue(barrier.BrokenLockout, "Shattered barrier must enter BrokenLockout until recharged");
            Assert.AreEqual(1960f, bruno.Health, 1e-2f, "40 overflow damage must carry through to Bruno's HP");
        }

        [Test]
        public void FrontalLvl1AoE_HittingBothBrunoAndStand_Splits5050WithoutDoubleDrain()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f);
            var aoe = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 200f, StunDuration = 1.0f, AoE = true });

            RaiseBarrier(sim, bruno, new Vector2(320f, 0f));
            var stand = BrunoStandController.Of(bruno).GetActiveStand(sim);
            var barrier = BrunoStandBarrier.Of(bruno);

            Assert.IsTrue(sim.IssueCast(enemy, aoe, CastTarget.At(bruno.Position)));

            Assert.IsFalse(bruno.IsStunned, "AoE LVL 1 must not stun Bruno");
            Assert.IsFalse(stand.IsStunned, "AoE LVL 1 must not stun Sticky Fingers");
            Assert.AreEqual(2000f, bruno.Health, 1e-2f);
            // Bruno (10% MR -> 180) + Stand (30% MR -> 140), 50/50 split = 160 total barrier drain (not 320!).
            Assert.AreEqual(340f, barrier.CurrentCharge(bruno), 1e-2f, "AoE hitting both Bruno and Stand must drain 160 (50/50 MR split), never 320");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FrontalLvl2Attack_DamagesBarrierFirst_AndStunsBruno(bool stunBeforeDamage)
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f);
            var lvl2 = enemy.AddAbility(new TestLvlStrike
            {
                Level = 2,
                RawDamage = 300f,
                StunDuration = 1.0f,
                KnockbackDist = 200f,
                StunBeforeDamage = stunBeforeDamage,
            });

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var barrier = BrunoStandBarrier.Of(bruno);

            Assert.IsTrue(sim.IssueCast(enemy, lvl2, CastTarget.On(bruno)));
            sim.Step();

            Assert.IsTrue(bruno.IsStunned, "Frontal LVL 2+ attack must pierce LVL 1 barrier and stun Bruno");
            Assert.IsNotNull(bruno.Knockback, "Frontal LVL 2+ attack must apply knockback");
            Assert.AreEqual(2000f, bruno.Health, 1e-2f, "Frontal LVL 2+ damage must hit the barrier pool first");
            Assert.AreEqual(230f, barrier.CurrentCharge(bruno), 1e-2f, "Barrier must absorb the 270 LVL 2+ magic damage");
            Assert.IsFalse(barrier.BarrierActive, "Stance must end once Bruno is pierced/stunned");
        }

        [Test]
        public void RearAttack_Bypasses180DegreeBarrier_HitsHpAndStuns()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            // Enemy stands directly BEHIND Bruno (-X while Bruno guards +X).
            var enemy = sim.Spawn(1, new Vector2(-280f, 0f), 2000f, 330f);
            var lvl1Back = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 250f, StunDuration = 1.0f, KnockbackDist = 0f });

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var barrier = BrunoStandBarrier.Of(bruno);

            Assert.IsTrue(sim.IssueCast(enemy, lvl1Back, CastTarget.On(bruno)));
            sim.Step();

            Assert.AreEqual(500f, barrier.CurrentCharge(bruno), 1e-2f, "Rear attack must not touch the 180-degree frontal barrier");
            Assert.AreEqual(1775f, bruno.Health, 1e-2f, "Rear attack must hit Bruno's HP directly (250 raw -> 225 after 10% MR)");
            Assert.IsTrue(bruno.IsStunned, "Rear attack must stun Bruno directly");
            Assert.IsFalse(barrier.BarrierActive, "Stunning Bruno from behind must drop the barrier");
        }

        [Test]
        public void FrontalDirectDamage_DrainsBarrier_WhileRearDirectDamage_BypassesBarrier()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var frontEnemy = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 330f);
            var rearEnemy = sim.Spawn(1, new Vector2(-140f, 0f), 2000f, 330f);

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var barrier = BrunoStandBarrier.Of(bruno);

            // Frontal non-skill hit (e.g. basic attack) hits barrier pool.
            sim.ApplyDamage(frontEnemy, bruno, 120f);
            Assert.AreEqual(380f, barrier.CurrentCharge(bruno), 1e-2f);
            Assert.AreEqual(2000f, bruno.Health, 1e-2f);

            // Rear non-skill hit bypasses frontal 180-degree barrier and hits Bruno's HP directly!
            sim.Step();
            sim.ApplyDamage(rearEnemy, bruno, 120f);
            Assert.AreEqual(380f, barrier.CurrentCharge(bruno), 1e-2f, "Rear direct hit must bypass 180-degree barrier");
            Assert.AreEqual(1880f, bruno.Health, 1e-2f, "Rear direct hit must damage Bruno's HP");
        }

        [Test]
        public void StandStun_DoesNotCancelBarrier()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f);

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var stand = BrunoStandController.Of(bruno).GetActiveStand(sim);
            var barrier = BrunoStandBarrier.Of(bruno);

            // Stun Sticky Fingers directly (e.g., from a rear stun or LVL 2+ hit on the Stand).
            sim.ApplyModifier<StunModifier>(stand, enemy, 1.5f);
            for (int i = 0; i < TestTime.Ticks(0.5f); i++) sim.Step();

            Assert.IsTrue(stand.IsStunned, "Stand must be stunned");
            Assert.IsTrue(barrier.BarrierActive, "Stunning Sticky Fingers must NOT cancel Bruno's active barrier");
            Assert.AreEqual(500f, bruno.Barrier, 1e-2f, "Barrier pool must stay active while Stand is stunned");

            // Frontal LVL 1 attack on Bruno is still blocked while Stand is stunned!
            var lvl1 = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 150f, StunDuration = 1.0f, KnockbackDist = 0f });
            Assert.IsTrue(sim.IssueCast(enemy, lvl1, CastTarget.On(bruno)));
            Assert.IsFalse(bruno.IsStunned, "Bruno's LVL 1 barrier must still block frontal LVL 1 effects while Stand is stunned");
            Assert.AreEqual(365f, barrier.CurrentCharge(bruno), 1e-2f);
        }

        [Test]
        public void Regeneration_Waits4SecondsAfterDamage_ThenRegensSlowly()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f);
            var strike = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 600f, StunDuration = 0f, KnockbackDist = 0f });

            RaiseBarrier(sim, bruno, new Vector2(300f, 0f));
            var barrier = BrunoStandBarrier.Of(bruno);

            // Shatter barrier to 0.
            Assert.IsTrue(sim.IssueCast(enemy, strike, CastTarget.On(bruno)));
            Assert.AreEqual(0f, barrier.CurrentCharge(bruno), 1e-2f);
            Assert.IsTrue(barrier.BrokenLockout);

            // Step 3.5 s: still inside 4.0 s no-damage delay -> charge stays 0.
            for (int i = 0; i < TestTime.Ticks(3.5f); i++) sim.Step();
            Assert.AreEqual(0f, barrier.CurrentCharge(bruno), 1e-2f, "Barrier must not regenerate before 4 s without damage");

            // Taking HP damage at 3.5 s resets the 4.0 s timer!
            sim.ApplyDamage(enemy, bruno, 50f);
            for (int i = 0; i < TestTime.Ticks(3.5f); i++) sim.Step();
            Assert.AreEqual(0f, barrier.CurrentCharge(bruno), 1e-2f, "Taking damage must reset the 4 s no-damage regen delay");

            // Wait remaining 0.5 s + 2.0 s of regen -> 2.0 s * 6%/s = 12% = 60 barrier -> unlocks BrokenLockout!
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim.Step();
            Assert.Greater(barrier.CurrentCharge(bruno), 52f, "Barrier must slowly regenerate after 4 s without damage");
            Assert.Less(barrier.CurrentCharge(bruno), 70f, "Barrier regen rate must stay slow (~6%/s = 30/s)");
            Assert.IsFalse(barrier.BrokenLockout, "Crossing 10% threshold must clear BrokenLockout");
        }

        [Test]
        public void SnapshotRoundTrip_PreservesBarrierState()
        {
            var server = new Simulation();
            var bruno = SpawnBruno(server, 0, new Vector2(50f, 20f));
            var enemy = server.Spawn(1, new Vector2(220f, 20f), 2000f, 330f, Loadouts.Ikki);

            RaiseBarrier(server, bruno, new Vector2(220f, 20f));
            // Frontal direct damage drains barrier and triggers 4 s regen delay cleanly with a real loadout enemy.
            server.ApplyDamage(enemy, bruno, 180f);
            server.Step();

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                server.WriteState(w);
                bytes = ms.ToArray();
            }

            var client = new Simulation();
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                client.ReadState(r);

            var sb = BrunoStandBarrier.Of(bruno);
            var cb = BrunoStandBarrier.Of(client.GetUnit(bruno.Id));
            Assert.IsNotNull(cb);
            Assert.AreEqual(sb.BarrierActive, cb.BarrierActive);
            Assert.AreEqual(sb.BrokenLockout, cb.BrokenLockout);
            Assert.AreEqual(sb.ChargeFraction, cb.ChargeFraction, 1e-4f);
            Assert.AreEqual(sb.RegenDelayRemaining, cb.RegenDelayRemaining, 1e-4f);
            Assert.AreEqual(sb.SeenDamageTick, cb.SeenDamageTick);
            Assert.AreEqual(bruno.Barrier, client.GetUnit(bruno.Id).Barrier, 1e-2f);
        }

        [Test]
        public void Audit_SameTickAoEShatter_DeduplicatesSecondPartnerHit_NoDoubleDamage()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);
            var aoe = enemy.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 600f, StunDuration = 1.0f, AoE = true });

            RaiseBarrier(sim, bruno, enemy.Position);
            var b = BrunoStandBarrier.Of(bruno);
            // Barrier max = 500 HP.
            // AoE hits Bruno (10% MR -> 540) AND Stand (30% MR -> 420) in the same tick!
            // 50/50 split desired total = 0.5*540 + 0.5*420 = 480 (absorbed completely by 500 barrier -> 0 HP loss!).
            // Without shatter-dedup fix, Hit 1 on Bruno shatters barrier (500 + 40 overflow) AND Hit 2 hits Stand for +420 HP!
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, bruno.Position)));
            sim.Step();

            Assert.AreEqual(2000f, bruno.Health, 1.0f, "50/50 AoE total (480) fits in 500 barrier — Bruno must NOT take a double hit after barrier shatters on Hit 1");
            Assert.IsFalse(Simulation.IsEffectivelyStunned(bruno), "Shatter-deduped partner hit must not stun Bruno");
        }

        [Test]
        public void Audit_MixedBlockedAndUnblockedSameTickAoE_BothOrders_Splits5050Without160PercentDrain()
        {
            // Order A: Bruno blocks LVL 1 AoE frontally (180), Stand is hit unblocked (behind radial AoE center, 140).
            // Unified 50/50 split = 0.5*180 + 0.5*140 = 160 total (never 180 barrier + 140 HP = 320!).
            var simA = new Simulation();
            var brunoA = SpawnBruno(simA, 0, Vector2.Zero);
            var enemyA = simA.Spawn(1, new Vector2(45f, 0f), 2000f, 330f);
            enemyA.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 200f, StunDuration = 0f, KnockbackDist = 0f, AoE = true });

            RaiseBarrier(simA, brunoA, new Vector2(200f, 0f)); // Stand at +92, enemy at +45 sits between Bruno (0) and Stand (+92).
            var barA = BrunoStandBarrier.Of(brunoA);
            var standA = BrunoStandController.Of(brunoA).GetActiveStand(simA);
            Assert.IsNotNull(standA);
            // Enemy at +45 strikes Bruno (+0) from the front (travel -X vs Bruno +X -> Blocked)
            // and strikes Stand (+92) from behind (travel +X vs Stand +X -> NoDefense!).
            Assert.IsTrue(simA.Apply(enemyA, Order.Cast(0, brunoA.Position)));
            simA.Step();

            float totalLossA = (500f - barA.CurrentCharge(brunoA)) + (2000f - brunoA.Health);
            Assert.AreEqual(160f, totalLossA, 1.0f, "Order A (Bruno blocked, Stand unblocked) must split 50/50 = 160 total, never 320.");

            // Order B: Stand hit unblocked FIRST (140 HP), Bruno blocks LVL 1 AoE SECOND (180 barrier).
            // Place enemy at +45 and summon Stand BEFORE spawning a second test where Stand is struck first directly via Simulation.
            var simB = new Simulation();
            var brunoB = SpawnBruno(simB, 0, Vector2.Zero);
            var enemyB = simB.Spawn(1, new Vector2(200f, 0f), 2000f, 330f);
            RaiseBarrier(simB, brunoB, enemyB.Position);
            var barB = BrunoStandBarrier.Of(brunoB);
            var standB = BrunoStandController.Of(brunoB).GetActiveStand(simB);
            Assert.IsNotNull(standB);

            // Simulate same-tick AoE hitting Stand unblocked (120) first, then Bruno blocked frontally (200) second.
            using (simB.BeginAbilityDamageScope(enemyB, 0))
            {
                simB.ApplyMagicalDamage(enemyB, standB, 200f, isDirect: false);
                var def = simB.ResolveDefense(brunoB, 1, new Vector2(-1f, 0f), enemyB.Position, canParry: false, out _,
                    blockedDamage: simB.EstimateHitDamage(enemyB, brunoB, 200f, magical: true), attacker: enemyB);
                Assert.AreEqual(DefenseResult.Blocked, def);
            }

            float totalLossB = (500f - barB.CurrentCharge(brunoB)) + (2000f - brunoB.Health);
            Assert.AreEqual(160f, totalLossB, 1.0f, "Order B (Stand unblocked, Bruno blocked) must split 50/50 = 160 total, never 320.");
        }

        [Test]
        public void FrontalLvl1Barrier_BypassedByLiShuwenTargetedSpells_W_R_T()
        {
            static int FindAbility(Unit u, Ability a)
            {
                for (int i = 0; i < u.Abilities.Count; i++)
                    if (u.Abilities[i] == a) return i;
                return -1;
            }

            // 1) Li Shuwen W from the FRONT -> bypasses LVL 1 defense, stuns/knocks back Bruno, drops D barrier (frontal damage hits barrier pool first).
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var shuwen = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                RaiseBarrier(sim, bruno, shuwen.Position);
                var barrier = BrunoStandBarrier.Of(bruno);
                int wIdx = FindAbility(shuwen, LiShuwenW.Of(shuwen));

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(wIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(0.30f); i++) sim.Step();

                Assert.IsFalse(barrier.BarrierActive, "Li Shuwen W must bypass LVL 1 frontal defense and drop D barrier");
                Assert.Less(barrier.CurrentCharge(bruno) + bruno.Health, 2500f, "Li Shuwen W damage must apply");
                Assert.Greater(Vector2.Distance(bruno.Position, Vector2.Zero), 40f, "Li Shuwen W knockback must push Bruno through LVL 1 barrier");
            }

            // 2) Li Shuwen R from the FRONT -> Strike 1 drops D barrier via displacement; subsequent strikes hit Bruno's HP directly.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var shuwen = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                RaiseBarrier(sim, bruno, shuwen.Position);
                var barrier = BrunoStandBarrier.Of(bruno);
                int rIdx = FindAbility(shuwen, LiShuwenR.Of(shuwen));

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(rIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(1.20f); i++) sim.Step();

                Assert.IsFalse(barrier.BarrierActive, "Li Shuwen R must drop D barrier");
                Assert.Less(bruno.Health, 2000f, "Li Shuwen R strikes after barrier drop must damage Bruno's HP");
            }

            // 3) Li Shuwen T from the FRONT -> Jab stun drops D barrier before Burst; Burst deals full HP damage + knockback.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var shuwen = sim.Spawn(1, new Vector2(100f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                RaiseBarrier(sim, bruno, shuwen.Position);
                var barrier = BrunoStandBarrier.Of(bruno);
                int tIdx = FindAbility(shuwen, LiShuwenT.Of(shuwen));

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(tIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(1.25f); i++) sim.Step();

                Assert.IsFalse(barrier.BarrierActive, "Li Shuwen T jab must drop D barrier");
                Assert.Less(bruno.Health, 2000f, "Li Shuwen T burst must hit Bruno's HP after barrier drops");
            }
        }
    }
}
