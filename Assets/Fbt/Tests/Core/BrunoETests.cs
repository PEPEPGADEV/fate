using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoETests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnBruno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 330f, Loadouts.Bruno);

        static int SlotIndex(int slot) => Loadouts.Slots(Loadouts.Bruno)[slot];

        static int EIndex() => SlotIndex(2);
        static int FIndex() => SlotIndex(4);

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static void CastE(Simulation sim, Unit bruno, Vector2 aimPoint)
        {
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(EIndex(), aimPoint)), "Bruno E must cast");
            // CastTime = 0.06 s -> step 5 ticks so Execute has fired and Bruno is mid-dash.
            for (int i = 0; i < 5; i++) sim.Step();
        }

        sealed class TestStrike : Ability
        {
            public int Level = 2;
            public float RawDamage = 250f;
            public float StunDuration = 1.0f;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (target.Unit == null) return;
                var victim = target.Unit;
                var dir = Simulation.SafeDirection(caster.Position, victim.Position, Vector2.UnitX, out _);
                float est = sim.EstimateHitDamage(caster, victim, RawDamage, magical: true);
                var def = sim.ResolveDefense(victim, Level, dir, caster.Position, canParry: true, out _,
                    blockedDamage: est, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;
                if (RawDamage > 0f) sim.ApplyMagicalDamage(caster, victim, RawDamage);
                if (StunDuration > 0f) sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
            }
        }

        sealed class TestShield : Ability
        {
            public int Level = 2;
            public float Duration = 1.5f;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                sim.ApplyDefense(caster, caster, Level, Duration, 360f, ParryKind.None, source: this);
            }
        }

        sealed class TestComboAnchor : Ability
        {
            public override bool IsCombo => true;
            public bool Holding;
            internal override bool IsComboProtectedActive(Unit caster) => Holding;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Holding = true;
        }

        [Test]
        public void Slots_PlaceZipperSplitOnE_AndHiddenPortalOverridesToExitE()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);

            Assert.IsInstanceOf<BrunoE>(bruno.Abilities[EIndex()], "Slot E must be BrunoE");
            var e = BrunoE.Of(bruno);
            Assert.IsNotNull(e.UnzipForm, "BrunoE must have UnzipForm wired");
            Assert.AreSame(e, sim.ActiveForm(bruno, EIndex()));

            // Place a zipper portal (F) and dive inside: slot E must switch cleanly to BrunoZipperExitE.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(FIndex(), new Vector2(80f, 0f))));
            StepSeconds(sim, 0.35f);
            var d = BrunoD.Of(bruno);
            Assert.AreEqual(1, d.PortalCount);

            Assert.IsTrue(sim.Apply(bruno, Order.Interact(d.GetPortal(0).Position)));
            StepSeconds(sim, 0.85f);
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Bruno must be hidden inside portal");
            Assert.IsInstanceOf<BrunoZipperExitE>(sim.ActiveForm(bruno, EIndex()),
                "While hidden inside F portal, slot E must override to BrunoZipperExitE");
        }

        [Test]
        public void SplitStep_WorksEvenWhenStandIsStunned_AndSlidesFullDistance()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ctrl = BrunoStandController.Of(bruno);
            var stand = ctrl.SummonOrCommandStand(sim, bruno, new Vector2(100f, 0f), Vector2.UnitX,
                BrunoStandAction.Summon, 0.4f, 0f);
            Assert.IsNotNull(stand);
            sim.ApplyModifier<StunModifier>(stand, null, 2.0f);
            Assert.IsTrue(ctrl.IsStandStunned(sim));

            // Stand skills (like Q) are blocked while Stand is stunned, but Bruno E still works.
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(SlotIndex(0), new Vector2(400f, 0f))),
                "Bruno Q must remain blocked while Sticky Fingers is stunned");
            CastE(sim, bruno, new Vector2(400f, 0f));

            var e = BrunoE.Of(bruno);
            Assert.IsTrue(e.IsDashing, "Bruno E must be dashing even while Sticky Fingers is stunned");

            StepSeconds(sim, 0.55f);
            Assert.IsFalse(e.IsDashing, "Split dash must complete cleanly");
            Assert.Greater(bruno.Position.X, 570f, "Bruno must glide ~600 u forward");
            Assert.Less(bruno.Position.X, 620f);
        }

        [Test]
        public void PassThroughEnemy_AppliesCutAndMark_AndE2UnzipDetonatesEvenWhileStandStunned()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);

            CastE(sim, bruno, new Vector2(400f, 0f));
            StepSeconds(sim, 0.55f);

            var e = BrunoE.Of(bruno);
            Assert.IsFalse(e.IsDashing);
            Assert.Greater(bruno.Position.X, enemy.Position.X + 350f, "Bruno must slip cleanly behind the enemy over 600 u");

            Assert.AreEqual(1.00f, e.PassDamageMultiplier, 1e-4f, "Pass-through multiplier must be 1.00x AGI");
            float expectedPassDmg = bruno.Agility * e.PassDamageMultiplier;
            Assert.AreEqual(2000f - expectedPassDmg, enemy.Health, 0.5f, "Pass-through must deal 1.00x AGI magic damage");

            var mark = BrunoBodyZipperModifier.Of(enemy, bruno);
            Assert.IsNotNull(mark, "Pass-through must attach BrunoBodyZipperModifier");
            Assert.AreEqual(3, mark.TotalRips, "Bruno E must create 3 zipper rifts");
            Assert.AreEqual(3, mark.RemainingRips);
            Assert.AreEqual(0.20f, mark.RipInterval, 1e-4f);
            Assert.IsFalse(mark.IsDetonating);
            Assert.Less(enemy.CurrentMoveSpeed, 330f * 0.80f, "Body zipper mark must slow enemy movement by 25%");
            Assert.AreSame(e.UnzipForm, sim.ActiveForm(bruno, EIndex()),
                "Slot E must swap to BrunoEUnzip while an enemy carries Bruno's body zipper");

            // Stun Sticky Fingers — E2 («Расстегнуть!») must STILL work while base E is on cooldown!
            var ctrl = BrunoStandController.Of(bruno);
            var stand = ctrl.SummonOrCommandStand(sim, bruno, bruno.Position + new Vector2(80f, 0f), Vector2.UnitX,
                BrunoStandAction.Summon, 0.4f, 0f);
            sim.ApplyModifier<StunModifier>(stand, enemy, 2.0f);
            Assert.Greater(e.CooldownRemaining, 5.0f, "Base E must still be on cooldown");

            float hpBeforeUnzip = enemy.Health;
            float perRipDmg = bruno.Agility * e.EffectivePerRipDamageMultiplier(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(EIndex(), enemy.Position)),
                "E2 Unzip must cast bypassing base E cooldown and Stand stun");

            // Cast completes at 0.06 s -> Rip #1 fires immediately, leaving 2 rips queued 0.20 s apart; slot E returns to BrunoE.
            StepSeconds(sim, 0.08f);
            var midMark = BrunoBodyZipperModifier.Of(enemy, bruno);
            Assert.IsNotNull(midMark, "Modifier must stay active while rips #2 and #3 are pending");
            Assert.IsTrue(midMark.IsDetonating);
            Assert.AreEqual(2, midMark.RemainingRips, "Rip #1 must leave 2 rips remaining");
            Assert.AreEqual(hpBeforeUnzip - perRipDmg, enemy.Health, 0.5f, "Rip #1 must deal 1/3 of total rip damage");
            Assert.AreSame(e, sim.ActiveForm(bruno, EIndex()), "Slot E must return to BrunoE once detonation starts");

            // +0.10 s -> still inside 0.20 s rip interval, Rip #2 must NOT have fired yet.
            StepSeconds(sim, 0.10f);
            Assert.AreEqual(2, midMark.RemainingRips, "Rip #2 must wait for the full 0.20 s rip interval");

            // +0.10 s (total +0.20 s) -> Rip #2 fires.
            StepSeconds(sim, 0.10f);
            Assert.AreEqual(1, midMark.RemainingRips, "Rip #2 must leave 1 rip remaining");
            Assert.AreEqual(hpBeforeUnzip - perRipDmg * 2f, enemy.Health, 0.5f, "Rip #2 must deal 2/3 of total rip damage");

            // +0.22 s -> Rip #3 finishes detonation and clears modifier.
            StepSeconds(sim, 0.22f);
            Assert.IsNull(BrunoBodyZipperModifier.Of(enemy, bruno), "Final E2 rip must consume the body zipper modifier");
            float expectedRipDmg = bruno.Agility * e.RipDamageMultiplier;
            Assert.AreEqual(hpBeforeUnzip - expectedRipDmg, enemy.Health, 0.5f, "All 3 E2 rips must sum to RipDamageMultiplier * AGI");

            var ripSlow = BrunoZipperRipSlowModifier.Of(enemy, bruno);
            Assert.IsNotNull(ripSlow, "Ripping the zipper must apply BrunoZipperRipSlowModifier");
            Assert.AreEqual(-e.RipMoveSlowPercent, ripSlow.MoveSpeedPercent, 1e-3f);
            Assert.AreEqual(-e.RipDashSlowPercent, ripSlow.DashSpeedPercent, 1e-3f);
            Assert.AreSame(e, sim.ActiveForm(bruno, EIndex()), "Slot E must return to BrunoE after detonation");
        }

        [Test]
        public void BodyZipperMark_AutoDetonatesOnExpiry_AndBasicDispelCancelsIt()
        {
            // Case A: natural expiry auto-detonates all 3 rifts with 0.20 s delay.
            var simA = new Simulation();
            var brunoA = SpawnBruno(simA, 0, Vector2.Zero);
            var enemyA = simA.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);

            CastE(simA, brunoA, new Vector2(400f, 0f));
            StepSeconds(simA, 0.55f);
            float hpAfterPass = enemyA.Health;
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(enemyA, brunoA));

            StepSeconds(simA, 3.00f);
            Assert.IsNull(BrunoBodyZipperModifier.Of(enemyA, brunoA));
            float expectedRipDmg = brunoA.Agility * BrunoE.Of(brunoA).RipDamageMultiplier;
            Assert.AreEqual(hpAfterPass - expectedRipDmg, enemyA.Health, 0.5f, "Natural expiry must auto-detonate all 3 rifts");
            Assert.IsNotNull(BrunoZipperRipSlowModifier.Of(enemyA, brunoA));

            // Case B: basic debuff dispel before expiry cancels detonation cleanly.
            var simB = new Simulation();
            var brunoB = SpawnBruno(simB, 0, Vector2.Zero);
            var enemyB = simB.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);

            CastE(simB, brunoB, new Vector2(400f, 0f));
            StepSeconds(simB, 0.55f);
            float hpAfterPassB = enemyB.Health;
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(enemyB, brunoB));

            simB.Dispel(enemyB, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(BrunoBodyZipperModifier.Of(enemyB, brunoB), "Basic debuff dispel must remove body zipper");
            StepSeconds(simB, 2.60f);
            Assert.AreEqual(hpAfterPassB, enemyB.Health, 1e-3f, "Dispelled mark must never detonate");
            Assert.IsNull(BrunoZipperRipSlowModifier.Of(enemyB, brunoB));

            // Case C: basic debuff dispel mid-detonation (after rip #1) cancels rips #2 and #3 cleanly.
            var simC = new Simulation();
            var brunoC = SpawnBruno(simC, 0, Vector2.Zero);
            var enemyC = simC.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);

            CastE(simC, brunoC, new Vector2(400f, 0f));
            StepSeconds(simC, 0.55f);
            float hpBeforeC = enemyC.Health;
            Assert.IsTrue(simC.Apply(brunoC, Order.Cast(EIndex(), enemyC.Position)));
            StepSeconds(simC, 0.08f);
            float hpAfterRip1 = enemyC.Health;
            Assert.Less(hpAfterRip1, hpBeforeC, "Rip #1 must have fired");
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(enemyC, brunoC));

            simC.Dispel(enemyC, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(BrunoBodyZipperModifier.Of(enemyC, brunoC));
            StepSeconds(simC, 0.55f);
            Assert.AreEqual(hpAfterRip1, enemyC.Health, 1e-3f, "Dispelling after rip #1 must cancel rips #2 and #3");
        }

        [Test]
        public void EvadeLvl2Attack_BlocksHit_RefundsCooldown_RestoresBarrier_AndMarksOnlyCloseAttacker()
        {
            // Close attacker (220 u <= 320 u): gets marked + Bruno gets CD refund & barrier restore.
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var closeEnemy = sim.Spawn(1, new Vector2(0f, 220f), 2000f, 330f);
            var strike = closeEnemy.AddAbility(new TestStrike { Level = 2, RawDamage = 260f, StunDuration = 1.2f });

            var barrier = BrunoStandBarrier.Of(bruno);
            barrier.ChargeFraction = 0.40f;
            barrier.RegenDelayRemaining = 4.0f;

            CastE(sim, bruno, new Vector2(400f, 0f));
            var e = BrunoE.Of(bruno);
            float cdBeforeEvade = e.CooldownRemaining;

            Assert.IsTrue(sim.Apply(closeEnemy, Order.CastOn(0, bruno.Id, bruno.Position)));
            sim.Step();

            Assert.AreEqual(2000f, bruno.Health, 1e-3f, "LVL 2 attack must deal 0 damage to split Bruno");
            Assert.IsFalse(bruno.IsStunned, "LVL 2 attack must not stun split Bruno");
            Assert.IsTrue(e.IsDashing, "Evading LVL 2 must not cancel Bruno's split dash");
            Assert.IsTrue(e.EvadedThisDash);
            Assert.LessOrEqual(e.CooldownRemaining, cdBeforeEvade - e.EvadeCooldownRefund + 0.10f,
                "Evade must refund 2.5 s of E cooldown");
            Assert.GreaterOrEqual(barrier.ChargeFraction, 0.59f, "Evade must restore +20% of Stand Barrier");
            Assert.AreEqual(0f, barrier.RegenDelayRemaining, 1e-3f, "Evade must reset Stand Barrier regen delay");
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(closeEnemy, bruno),
                "Close attacker within 320 u must be tagged with body zipper on evade");

            // Distant attacker (600 u > 320 u): evaded cleanly, CD/barrier rewarded, NO remote body mark.
            var simFar = new Simulation();
            var brunoFar = SpawnBruno(simFar, 0, Vector2.Zero);
            var farEnemy = simFar.Spawn(1, new Vector2(0f, 600f), 2000f, 330f);
            farEnemy.AddAbility(new TestStrike { Level = 2, RawDamage = 260f, StunDuration = 1.2f });

            CastE(simFar, brunoFar, new Vector2(400f, 0f));
            Assert.IsTrue(simFar.Apply(farEnemy, Order.CastOn(0, brunoFar.Id, brunoFar.Position)));
            simFar.Step();

            Assert.AreEqual(2000f, brunoFar.Health, 1e-3f, "Distant LVL 2 attack must be evaded");
            Assert.IsTrue(BrunoE.Of(brunoFar).EvadedThisDash);
            Assert.IsNull(BrunoBodyZipperModifier.Of(farEnemy, brunoFar),
                "Distant attacker beyond 320 u must NOT receive body zipper mark");
        }

        [Test]
        public void Lvl3Attack_PiercesSplitDefense_AndInterruptsSplitDash()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(0f, 200f), 2000f, 330f);
            enemy.AddAbility(new TestStrike { Level = 3, RawDamage = 250f, StunDuration = 1.0f });

            CastE(sim, bruno, new Vector2(400f, 0f));
            var e = BrunoE.Of(bruno);
            Assert.IsTrue(e.IsDashing);

            Assert.IsTrue(sim.Apply(enemy, Order.CastOn(0, bruno.Id, bruno.Position)));
            sim.Step();

            Assert.Less(bruno.Health, 2000f, "LVL 3 attack must pierce LVL 2 split evade and deal damage");
            Assert.IsTrue(bruno.IsStunned, "LVL 3 attack must stun Bruno");
            Assert.IsFalse(e.IsDashing, "Piercing LVL 3 attack must end split dash cleanly");
        }

        [Test]
        public void Lvl2Shield_BlocksRipDetonation_AndComboProtectedTargetIsUntouched()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var shieldedEnemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);
            shieldedEnemy.AddAbility(new TestShield { Level = 2, Duration = 2.0f });

            CastE(sim, bruno, new Vector2(400f, 0f));
            StepSeconds(sim, 0.55f);
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(shieldedEnemy, bruno));

            // Raise LVL 2 shield before Bruno snaps E2.
            Assert.IsTrue(sim.Apply(shieldedEnemy, Order.Cast(0, bruno.Position)));
            sim.Step();
            float hpBeforeRip = shieldedEnemy.Health;

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(EIndex(), shieldedEnemy.Position)));
            StepSeconds(sim, 0.60f);
            Assert.AreEqual(hpBeforeRip, shieldedEnemy.Health, 1e-3f, "LVL 2 shield must block all 3 E2 rip detonations");
            Assert.IsNull(BrunoZipperRipSlowModifier.Of(shieldedEnemy, bruno), "Blocked rips must not slow");

            // Passing through a combo-protected enemy must not mark or hurt them.
            var simCombo = new Simulation();
            var brunoC = SpawnBruno(simCombo, 0, Vector2.Zero);
            var comboEnemy = simCombo.Spawn(1, new Vector2(180f, 0f), 2000f, 330f);
            var anchor = comboEnemy.AddAbility(new TestComboAnchor());
            anchor.Holding = true;

            CastE(simCombo, brunoC, new Vector2(400f, 0f));
            StepSeconds(simCombo, 0.55f);
            Assert.AreEqual(2000f, comboEnemy.Health, 1e-3f, "Combo-protected enemy must take 0 pass-through damage");
            Assert.IsNull(BrunoBodyZipperModifier.Of(comboEnemy, brunoC), "Combo-protected enemy must not be marked");
            Assert.IsTrue(anchor.Holding, "Regular E skill must never disrupt an active combo");
        }

        [Test]
        public void Snapshot_RoundTripsMidSplitAndMarkedEnemy()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 330f);

            CastE(sim, bruno, new Vector2(400f, 0f));
            // Step a few ticks so Bruno is mid-dash AND has already passed through enemy (attaching mark).
            StepSeconds(sim, 0.14f);

            var e = BrunoE.Of(bruno);
            Assert.IsTrue(e.IsDashing);
            var mark = BrunoBodyZipperModifier.Of(enemy, bruno);
            Assert.IsNotNull(mark);

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                bytes = ms.ToArray();
            }

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);

            var mBruno = mirror.GetUnit(bruno.Id);
            var mEnemy = mirror.GetUnit(enemy.Id);
            var mE = BrunoE.Of(mBruno);
            var mMark = BrunoBodyZipperModifier.Of(mEnemy, mBruno);

            Assert.IsTrue(mE.IsDashing);
            Assert.AreEqual(e.DashElapsed, mE.DashElapsed, 1e-4f);
            Assert.AreEqual(e.DashTotalDuration, mE.DashTotalDuration, 1e-4f);
            Assert.IsNotNull(mMark);
            Assert.AreEqual(mark.Remaining, mMark.Remaining, 1e-4f);
            Assert.AreEqual(mark.ArmElapsed, mMark.ArmElapsed, 1e-4f);
            Assert.AreEqual(mark.SlowPercent, mMark.SlowPercent, 1e-4f);
            Assert.AreEqual(mark.TotalRips, mMark.TotalRips);
            Assert.AreEqual(mark.RemainingRips, mMark.RemainingRips);
            Assert.AreEqual(mark.IsDetonating, mMark.IsDetonating);
            Assert.AreEqual(mark.RipInterval, mMark.RipInterval, 1e-4f);

            // Finish dash, trigger E2, and verify mid-detonation state (2 rips left) round-trips too!
            StepSeconds(sim, 0.45f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(EIndex(), enemy.Position)));
            StepSeconds(sim, 0.08f);
            var detMark = BrunoBodyZipperModifier.Of(enemy, bruno);
            Assert.IsNotNull(detMark);
            Assert.IsTrue(detMark.IsDetonating);
            Assert.AreEqual(2, detMark.RemainingRips);

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                bytes = ms.ToArray();
            }
            var mirrorDet = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var br = new BinaryReader(ms))
                mirrorDet.ReadState(br);

            var mDetMark = BrunoBodyZipperModifier.Of(mirrorDet.GetUnit(enemy.Id), mirrorDet.GetUnit(bruno.Id));
            Assert.IsNotNull(mDetMark);
            Assert.IsTrue(mDetMark.IsDetonating);
            Assert.AreEqual(detMark.RemainingRips, mDetMark.RemainingRips);
            Assert.AreEqual(detMark.NextRipDelay, mDetMark.NextRipDelay, 1e-4f);
        }

        [Test]
        public void SplitStep_PassesThroughWall_SettlesIfEndingInsideWall_AndKeepsLvl2DefenseDuringDash()
        {
            static MapNavGrid MakeWallNav(float wallMinX, float wallMaxX)
            {
                const int w = 64, h = 64;
                const float cell = 64f;
                var flags = new byte[w * h];
                var zones = new byte[w * h];
                var heights = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float wx = -2048f + (x + 0.5f) * cell;
                        float wy = -2048f + (y + 0.5f) * cell;
                        bool wall = wx >= wallMinX && wx <= wallMaxX && System.MathF.Abs(wy) <= 512f;
                        flags[y * w + x] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                        zones[y * w + x] = MapNavGrid.ZoneArena;
                    }
                }
                return MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            }

            // 1) Wall between Bruno and far side: Bruno passes straight through and keeps LVL 2 defense while phasing!
            {
                var nav = MakeWallNav(192f, 320f);
                var sim = new Simulation(isAuthority: true, nav: nav);
                var bruno = SpawnBruno(sim, 0, new Vector2(64f, 0f));
                var enemy = sim.Spawn(1, new Vector2(256f, 220f), 2000f, 330f);
                enemy.AddAbility(new TestStrike { Level = 2, RawDamage = 260f, StunDuration = 1.0f });

                CastE(sim, bruno, new Vector2(800f, 0f));
                StepSeconds(sim, 0.14f);
                var e = BrunoE.Of(bruno);
                Assert.IsTrue(e.IsDashing, "Bruno E must stay dashing while phasing across the wall");

                // Incoming LVL 2 hit mid-dash (while crossing the wall) must be blocked by E's LVL 2 defense.
                Assert.IsTrue(sim.Apply(enemy, Order.CastOn(0, bruno.Id, bruno.Position)));
                sim.Step();
                Assert.AreEqual(2000f, bruno.Health, 1e-3f, "LVL 2 defense must remain active while passing through walls");
                Assert.IsFalse(bruno.IsStunned);
                Assert.IsTrue(e.IsDashing);

                StepSeconds(sim, 0.45f);
                Assert.IsFalse(e.IsDashing);
                Assert.Greater(bruno.Position.X, 620f, "Bruno must emerge ~600 u away on the far side of the wall");
                Assert.IsTrue(nav.IsTraversable(bruno.Position.X, bruno.Position.Y), "Landing position must be walkable");
            }

            // 2) Wide wall containing the 600 u endpoint: PassThroughAndSettle settles Bruno cleanly onto walkable ground.
            {
                var nav = MakeWallNav(448f, 960f);
                var sim = new Simulation(isAuthority: true, nav: nav);
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);

                CastE(sim, bruno, new Vector2(800f, 0f));
                StepSeconds(sim, 0.55f);

                Assert.IsFalse(BrunoE.Of(bruno).IsDashing);
                Assert.IsTrue(nav.IsTraversable(bruno.Position.X, bruno.Position.Y),
                    $"Ending inside a wall must settle cleanly onto navmesh (ended at {bruno.Position})");
            }
        }
    }
}
