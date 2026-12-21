using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class KiraFTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnKira(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 315f, Loadouts.Kira);

        static Unit SpawnEnemy(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2500f, 330f, Loadouts.Ikki);

        static (Unit sha, SheerHeartAttackAbility ab) DeploySha(Simulation sim, Unit kira, Vector2 aimPoint)
        {
            int fIdx = SimTest.AbilityIndex<KiraF>(kira);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, aimPoint)));
            SimTest.StepSeconds(sim, 0.22f);
            var sha = KiraF.Of(kira).GetActiveSha(sim);
            Assert.IsNotNull(sha, "Sheer Heart Attack must deploy after cast time");
            var ab = SheerHeartAttackAbility.Of(sha);
            Assert.IsNotNull(ab);
            return (sha, ab);
        }

        [Test]
        public void DeployHop_AndPounceLeap_ElevateAirborne_AndRecoilAfterBlast()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(560f, 0f));

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // SHA must be a targetable Decoy with breakable armor HP, starting in DeployHop arc.
            Assert.AreEqual(UnitKind.Decoy, sha.Kind);
            Assert.IsTrue(sha.IsTargetable, "Enemy must be able to target, hit, stun, and knock back Sheer Heart Attack");
            Assert.IsTrue(sim.CanHitEnemy(enemy, sha, isDirect: true), "CanHitEnemy must allow enemies to hit SHA");
            Assert.LessOrEqual(sha.MaxHealth, 700f, "SHA armor HP must be realistically destroyable in combat");

            float maxDeployHeight = 0f;
            float maxPounceHeight = 0f;
            float maxRecoilHeight = 0f;
            bool sawWindup = false;
            bool sawLocked = false;
            bool sawPounce = false;
            bool sawFuse = false;
            bool sawRecoil = false;

            for (int i = 0; i < TestTime.Ticks(3.0f); i++)
            {
                sim.Step();
                float h = sim.UnitHeight(sha);
                switch (ab.Stage)
                {
                    case ShaStage.DeployHop:
                        maxDeployHeight = MathF.Max(maxDeployHeight, h);
                        break;
                    case ShaStage.Windup:
                        sawWindup = true;
                        if (ab.TrajectoryLocked) sawLocked = true;
                        break;
                    case ShaStage.Pouncing:
                        sawPounce = true;
                        maxPounceHeight = MathF.Max(maxPounceHeight, h);
                        break;
                    case ShaStage.Fuse:
                        sawFuse = true;
                        break;
                    case ShaStage.RecoilHop:
                        sawRecoil = true;
                        maxRecoilHeight = MathF.Max(maxRecoilHeight, h);
                        break;
                }
                if (sawRecoil && ab.Stage == ShaStage.Chasing)
                    break;
            }

            Assert.Greater(maxDeployHeight, 45f, "Deploy hop must arc visibly through the air");
            Assert.IsTrue(sawWindup && sawLocked, "SHA must crouch in Windup and commit TrajectoryLocked before jumping");
            Assert.IsTrue(sawPounce, "SHA must leap in Pouncing stage");
            Assert.Greater(maxPounceHeight, 110f, "Pounce leap must reach high parabolic apex");
            Assert.IsTrue(sawFuse, "SHA must land into a short impact Fuse beat");
            Assert.IsTrue(sawRecoil && maxRecoilHeight > 30f, "SHA must bounce back in RecoilHop after detonating");
        }

        [Test]
        public void Counterplay_WalkingOutAfterTrajectoryLock_EvadesBlast()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(460f, 0f));

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Wait until Windup starts and commits its landing point, then walk straight away (+X) from SHA's landing spot.
            bool startedDodge = false;
            float hpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(3.0f); i++)
            {
                sim.Step();
                if (!startedDodge && ab.Stage == ShaStage.Windup && ab.TrajectoryLocked)
                {
                    startedDodge = true;
                    Assert.IsTrue(sim.Apply(enemy, Order.Move(enemy.Position + new Vector2(800f, 0f))));
                }
                if (startedDodge && ab.Stage == ShaStage.RecoilHop)
                    break;
            }

            Assert.IsTrue(startedDodge, "Enemy must receive TrajectoryLocked signal during Windup");
            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "Walking cleanly away after trajectory lock must evade the blast");
        }

        [Test]
        public void ChaseAcceleration_RampsFromCrawlToOverdrive_AndResetsOnPunt()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(1050f, 0f));

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Wait until DeployHop finishes into Chasing.
            for (int i = 0; i < TestTime.Ticks(0.5f); i++)
            {
                sim.Step();
                if (ab.Stage == ShaStage.Chasing) break;
            }
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);
            float initialSpeed = ab.CurrentChaseSpeed;
            Assert.LessOrEqual(initialSpeed, 240f, "SHA must start from a slow heavy crawl");
            Assert.IsNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "Startup crawl must NOT falsely trigger left-hand slow on Kira");

            // Step 1.25 s of uninterrupted pursuit -> speed must noticeably ramp up!
            SimTest.StepSeconds(sim, 1.25f);
            float rampedSpeed = ab.CurrentChaseSpeed;
            Assert.Greater(rampedSpeed, initialSpeed + 140f, "SHA must smoothly accelerate while chasing");
            Assert.Greater(sha.MoveSpeed, initialSpeed + 140f);

            // Punting SHA kills its built-up momentum back to crawl speed!
            sim.ApplyDamage(enemy, sha, 65f);
            Assert.LessOrEqual(ab.CurrentChaseSpeed, 225f, "Punting SHA must kill its built-up acceleration");
        }

        [Test]
        public void RearmingStandoff_NeverDrivesInsideEnemy_AndBlastRadiusReaches340()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(460f, 0f));
            var bystander = SpawnEnemy(sim, 1, new Vector2(730f, 0f)); // ~315 u away from SHA's short landing (~415, 0)

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Let first pounce detonate -> verify wide 340 u blast hits bystander ~315 u away, and landing stayed outside enemy center!
            float bystanderHp = bystander.Health;
            bool sawFuse = false;
            float fuseDistToEnemy = 0f;
            for (int i = 0; i < TestTime.Ticks(3.5f); i++)
            {
                sim.Step();
                if (!sawFuse && ab.Stage == ShaStage.Fuse)
                {
                    sawFuse = true;
                    fuseDistToEnemy = Vector2.Distance(sha.Position, enemy.Position);
                }
                if (sawFuse && ab.Stage == ShaStage.RecoilHop)
                    break;
            }
            Assert.IsTrue(sawFuse);
            Assert.Greater(fuseDistToEnemy, 30f, "Pounce must land right in front of enemy feet instead of clipping inside center");
            Assert.Less(bystander.Health, bystanderHp - 80f, "Expanded 340 u blast radius must hit targets up to 340 u away");

            // Now while RearmRemaining > 0, let SHA stalk the stationary enemy for 1.5 s: it must NEVER drive inside enemy!
            float minDistDuringRearm = float.MaxValue;
            for (int i = 0; i < TestTime.Ticks(1.5f); i++)
            {
                sim.Step();
                if (ab.Stage == ShaStage.Chasing && ab.RearmRemaining > 0.1f)
                    minDistDuringRearm = MathF.Min(minDistDuringRearm, Vector2.Distance(sha.Position, enemy.Position));
            }
            Assert.Greater(minDistDuringRearm, 95f, "While rearming, SHA must keep standoff distance instead of driving inside enemy");
        }

        [Test]
        public void Counterplay_EnemyHitPuntsChasingSha_AndInterceptFlipsMidPounce()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(560f, 0f));

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Wait for DeployHop to finish into Chasing.
            for (int i = 0; i < TestTime.Ticks(0.5f); i++)
            {
                sim.Step();
                if (ab.Stage == ShaStage.Chasing) break;
            }
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);

            // 1. A basic-attack-sized hit while Chasing physically punts SHA backward in an arc!
            float xBeforePunt = sha.Position.X;
            sim.ApplyDamage(enemy, sha, 65f);
            Assert.IsNotNull(sha.Knockback, "Hitting chasing SHA (>= 30 dmg) must punt it away");
            SimTest.StepSeconds(sim, 0.35f);
            Assert.Less(sha.Position.X, xBeforePunt - 90f, "Punt must push SHA back away from the enemy");

            // 2. Let SHA enter Pouncing (airborne), then hit it with an intercept strike (>= 110 dmg)!
            bool hitMidAir = false;
            float enemyHpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(3.5f); i++)
            {
                sim.Step();
                if (!hitMidAir && ab.Stage == ShaStage.Pouncing)
                {
                    hitMidAir = true;
                    sim.ApplyDamage(enemy, sha, 140f);
                    break;
                }
            }
            Assert.IsTrue(hitMidAir, "SHA must enter airborne Pouncing");
            Assert.AreEqual(ShaStage.Flipped, ab.Stage, "Strong mid-air intercept hit must cancel pounce and flip SHA upside-down");
            Assert.IsFalse(ab.IsTelegraphing);
            Assert.IsNotNull(sha.Knockback, "Flipping SHA must bat it backward through the air");
            Assert.IsNotNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "Flipping SHA must weigh down Kira's left hand");

            // Confirm the cancelled pounce does NOT explode while flipped.
            SimTest.StepSeconds(sim, 0.70f);
            Assert.AreEqual(enemyHpBefore, enemy.Health, 1e-3f, "Flipped SHA must not detonate");
            Assert.AreEqual(ShaStage.Flipped, ab.Stage);

            // Round-trip snapshot while Flipped.
            var mirror = SimTest.RoundTrip(sim);
            var mirrorSha = KiraF.Of(mirror.GetUnit(kira.Id)).GetActiveSha(mirror);
            Assert.AreEqual(ShaStage.Flipped, SheerHeartAttackAbility.Of(mirrorSha).Stage);
        }

        [Test]
        public void Counterplay_ParryOrShieldBlocksBlast_AndFlipsShaBackward()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(360f, 0f));
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Raise a LVL 2 frontal parry defense right before detonation.
            bool raisedShield = false;
            float hpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (!raisedShield && ab.Stage == ShaStage.Fuse)
                {
                    raisedShield = true;
                    sim.ApplyDefense(enemy, enemy, level: 2, duration: 0.6f, angle: 360f, ParryKind.Deflect);
                }
                if (raisedShield && ab.Stage == ShaStage.Flipped)
                    break;
            }

            Assert.IsTrue(raisedShield);
            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "LVL 2 shield/parry must completely block SHA blast");
            Assert.AreEqual(ShaStage.Flipped, ab.Stage, "Blocking/parrying SHA's detonation must flip it backward");
            Assert.IsNotNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "Parry-flipped SHA must weigh down Kira's left hand");
        }

        [Test]
        public void Counterplay_DestroyingShaArmor_EndsAbilityOnFullCooldown_AndSlowsKira()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(460f, 0f));
            var kiraF = KiraF.Of(kira);

            var (sha, _) = DeploySha(sim, kira, enemy.Position);
            SimTest.StepSeconds(sim, 0.30f);

            // Destroy SHA's armor shell outright.
            sim.ApplyDamage(enemy, sha, 1000f);
            Assert.IsFalse(sha.IsAlive, "SHA must die when its armor HP reaches 0");
            Assert.AreEqual(0f, kiraF.ShaRemaining, 1e-4f, "Destroying SHA must end KiraF active duration");
            Assert.GreaterOrEqual(kiraF.CooldownRemaining, kiraF.EffectiveCooldown(kira) - 0.1f,
                "Destroying SHA must put KiraF on FULL cooldown without recall refund");
            Assert.IsNotNull(kira.FindModifier<KiraLeftHandWeightModifier>(),
                "Destroying SHA must apply left-hand backlash slow to Kira");
        }

        [Test]
        public void Counterplay_InvisibilityBreaksShaLock_NoMaphack()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(420f, 0f));

            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5.0f);
            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            SimTest.StepSeconds(sim, 0.60f);
            Assert.AreEqual(-1, ab.TargetUnitId, "SHA must not lock onto an invisible enemy without True Sight");
            Assert.IsFalse(ab.IsTelegraphing, "SHA must not pounce on an invisible enemy");
        }

        [Test]
        public void Snapshot_RoundTripsAllShaPounceStages()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(420f, 0f));
            var (sha, ab) = DeploySha(sim, kira, enemy.Position);

            // Round-trip during DeployHop
            Assert.AreEqual(ShaStage.DeployHop, ab.Stage);
            var m1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(ShaStage.DeployHop, SheerHeartAttackAbility.Of(KiraF.Of(m1.GetUnit(kira.Id)).GetActiveSha(m1)).Stage);

            // Advance to Pouncing and round-trip height + landing point
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (ab.Stage == ShaStage.Pouncing && ab.StageProgress > 0.35f)
                    break;
            }
            Assert.AreEqual(ShaStage.Pouncing, ab.Stage);
            float hOrig = sim.UnitHeight(sha);
            Assert.Greater(hOrig, 80f);

            var m2 = SimTest.RoundTrip(sim);
            var mSha2 = KiraF.Of(m2.GetUnit(kira.Id)).GetActiveSha(m2);
            var mAb2 = SheerHeartAttackAbility.Of(mSha2);
            Assert.AreEqual(ShaStage.Pouncing, mAb2.Stage);
            Assert.AreEqual(ab.LandPosition.X, mAb2.LandPosition.X, 1e-2f);
            Assert.AreEqual(hOrig, m2.UnitHeight(mSha2), 1e-2f);
        }
    }
}
