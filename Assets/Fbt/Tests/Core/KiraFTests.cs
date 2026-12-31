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
            Assert.AreEqual(KiraF.Of(kira).ShaMaxHealth, sha.MaxHealth, 1e-3f);
            Assert.AreEqual(KiraF.Of(kira).ShaMagicResist, sha.MagicResistance, 1e-4f);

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

            // 1. A normal magical skill hit (>= 80 raw -> >= 36 post-MR) while Chasing physically punts SHA backward!
            float xBeforePunt = sha.Position.X;
            sim.ApplyMagicalDamage(enemy, sha, 90f);
            Assert.IsNotNull(sha.Knockback, "Hitting chasing SHA with a normal magic skill must punt it away");
            SimTest.StepSeconds(sim, 0.35f);
            Assert.Less(sha.Position.X, xBeforePunt - 90f, "Punt must push SHA back away from the enemy");

            // 2. Let SHA enter Pouncing (airborne), then hit it with a strong magical intercept (>= 210 raw -> >= 94.5 post-MR)!
            bool hitMidAir = false;
            float enemyHpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(3.5f); i++)
            {
                sim.Step();
                if (!hitMidAir && ab.Stage == ShaStage.Pouncing)
                {
                    hitMidAir = true;
                    sim.ApplyMagicalDamage(enemy, sha, 220f);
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
                "Destroying SHA must put KiraF on full cooldown");
            Assert.IsNotNull(kira.FindModifier<KiraLeftHandWeightModifier>(),
                "Destroying SHA must apply left-hand backlash slow to Kira");
        }

        [Test]
        public void ManualRecall_DespawnsSha_ClearsLeftHandSlow_AndAppliesFullCooldown()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(1050f, 0f));
            int fIdx = SimTest.AbilityIndex<KiraF>(kira);
            var kiraF = KiraF.Of(kira);

            var (sha, ab) = DeploySha(sim, kira, enemy.Position);
            SimTest.StepSeconds(sim, 0.45f); // past recast guard cooldown and DeployHop
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);

            // Punt SHA so Kira gets left-hand weight, then manually recall F.
            sim.ApplyDamage(enemy, sha, 65f);
            sim.Step();
            Assert.IsNotNull(kira.FindModifier<KiraLeftHandWeightModifier>());

            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, kira.Position)), "Recasting F must recall active SHA");
            sim.Step();

            Assert.IsNull(kiraF.GetActiveSha(sim), "Recalling F must despawn SHA");
            Assert.AreEqual(0f, kiraF.ShaRemaining, 1e-4f);
            Assert.IsNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "Recalling SHA must clear left-hand weight slow");
            Assert.AreEqual(kiraF.EffectiveCooldown(kira), kiraF.CooldownRemaining, 0.05f,
                "Recalling SHA must put KiraF on full cooldown with no refund");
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

        [Test]
        public void ChasingAndRearming_AlwaysFacesTravelDirection_NeverDriftsSideways()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            // Enemy is perpendicular to Kira's cast direction so SHA must turn sharply after DeployHop,
            // then detonate, recoil, and circle during the 2 s rearming standoff.
            var enemy = SpawnEnemy(sim, 1, new Vector2(0f, 620f));
            var (sha, ab) = DeploySha(sim, kira, new Vector2(600f, 0f));

            Vector2 prevPos = sha.Position;
            int chasingMoveTicks = 0;
            int rearmMoveTicks = 0;
            float worstAngleDeg = 0f;

            for (int t = 0; t < TestTime.Ticks(6.5f); t++)
            {
                if (t == TestTime.Ticks(1.0f))
                    sim.Apply(enemy, Order.Move(new Vector2(-420f, 360f)));
                sim.Step();
                if (!sha.IsAlive) break;

                Vector2 delta = sha.Position - prevPos;
                float moved = delta.Length();
                if (ab.Stage == ShaStage.Chasing && sha.Knockback == null && moved > 0.5f)
                {
                    chasingMoveTicks++;
                    if (ab.RearmRemaining > 0.05f) rearmMoveTicks++;
                    var moveDir = delta / moved;
                    float dot = Math.Clamp(Vector2.Dot(moveDir, Simulation.SafeForward(sha)), -1f, 1f);
                    float angDeg = MathF.Acos(dot) * (180f / MathF.PI);
                    if (angDeg > worstAngleDeg) worstAngleDeg = angDeg;
                    Assert.LessOrEqual(angDeg, 25f,
                        $"SHA drifted {angDeg:F1} deg off travel heading at tick {t} (rearm={ab.RearmRemaining:F2})");
                }
                prevPos = sha.Position;
            }

            Assert.Greater(chasingMoveTicks, 30, "SHA must drive during chasing");
            Assert.Greater(rearmMoveTicks, 30, "SHA must drive during rearming orbit");
            Assert.LessOrEqual(worstAngleDeg, 25f);
        }

        [Test]
        public void KiraD_SmartDefaultAndVectorMagnet_AimIntoSha_AndAnchorPreviewOnEnemy()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(360f, 0f));
            var kiraD = KiraD.Of(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);

            var coinPos = new Vector2(220f, -40f); // enemy is inside BlastRadius (235) but offset 145 u from coin!
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, coinPos, 16f, armDelay: 0f);
            // Age the coin to 4.0 s on the ground before deploying SHA so it is knockback-ready.
            SimTest.StepSeconds(sim, KiraD.DefaultCoinKnockbackDelay);

            // Deploy SHA above-left so it lands outside PounceRange (360) and stays in Chasing, then verify both Chasing and Windup assist.
            var (sha, ab) = DeploySha(sim, kira, new Vector2(0f, 400f));
            SimTest.StepSeconds(sim, 0.30f);
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);

            // 0. While SHA is Chasing (offset northwest of enemy), quick-tap default aims toward SHA's live position.
            Assert.IsTrue(kiraD.ComputeVectorRoute(sim, kira, coinPos, null, out var chaseHit, out var chaseDir, out _));
            Assert.AreEqual(enemy.Position.X, chaseHit.X, 1e-2f, "Preview arrow must originate at the enemy, not the offset coin");
            Assert.AreEqual(enemy.Position.Y, chaseHit.Y, 1e-2f);
            var expectedChaseDir = Vector2.Normalize(sha.Position - enemy.Position);
            Assert.Greater(Vector2.Dot(chaseDir, expectedChaseDir), 0.99f, "Smart default must aim toward active chasing SHA");

            // Put SHA into Windup with a known LandPosition north of the enemy so both quick-tap and magnet have a fixed target.
            ab.Stage = ShaStage.Windup;
            ab.StageElapsed = 0.20f;
            ab.StageDuration = 0.42f;
            ab.TrajectoryLocked = true;
            ab.LandPosition = new Vector2(360f, 340f);

            // 1. Preview without drag must start right on the enemy and point straight toward SHA's LandPosition (+Y).
            Assert.IsTrue(kiraD.ComputeVectorRoute(sim, kira, coinPos, null, out var firstHit, out var defaultDir, out var endPt));
            Assert.AreEqual(enemy.Position.X, firstHit.X, 1e-2f, "Preview arrow must originate at the enemy, not the offset coin");
            Assert.AreEqual(enemy.Position.Y, firstHit.Y, 1e-2f);
            Assert.Greater(defaultDir.Y, 0.99f, "Smart default must auto-aim straight into SHA's locked LandPosition");
            Assert.Greater(endPt.Y, enemy.Position.Y + 300f);

            // 2. Explicit drag within ~15 deg of SHA magnetically snaps straight onto SHA (+Y).
            float slightlyOffAngle = MathF.PI * 0.5f - 0.22f; // ~12.6 deg off straight north
            Assert.IsTrue(kiraD.ComputeVectorRoute(sim, kira, coinPos, slightlyOffAngle, out _, out _, out var snappedEnd));
            var snappedDir = Vector2.Normalize(snappedEnd - enemy.Position);
            Assert.Greater(snappedDir.Y, 0.995f, "Dragging within magnet cone must snap cleanly onto SHA's LandPosition");

            // 3. Explicit drag far off SHA (~55 deg) preserves full manual angle without snapping.
            float manualAngle = MathF.PI * 0.5f - 0.96f;
            Assert.IsTrue(kiraD.ComputeVectorRoute(sim, kira, coinPos, manualAngle, out _, out _, out var manualEnd));
            var manualDir = Vector2.Normalize(manualEnd - enemy.Position);
            Assert.Less(manualDir.Y, 0.70f, "Dragging outside magnet cone must keep manual direction");

            // 4. Quick-tap D on the coin launches the enemy straight north toward SHA's LandPosition!
            var startEnemyPos = enemy.Position;
            Assert.IsTrue(sim.Apply(kira, Order.Cast(dIdx, coinPos)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Greater(enemy.Position.Y, startEnemyPos.Y + 260f, "Quick-tap D must knock enemy straight toward SHA's blast zone");
            Assert.Less(MathF.Abs(enemy.Position.X - startEnemyPos.X), 40f);
        }

        [Test]
        public void YellowSeveredHand_OncePerRound_WorksInStun_CutsMaxHp25Percent_ClampsOnlyIfAboveMax_AndResetsOnRound()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(180f, 0f));
            var kiraF = KiraF.Of(kira);
            var severed = KiraSeveredHand.Of(kira);
            var kiraD = KiraD.Of(kira);
            int handIdx = SimTest.AbilityIndex<KiraSeveredHand>(kira);

            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.SeveredHand));

            float fullMaxHp = kira.MaxHealth;
            // Case A: full HP (above new 75% MaxHealth) -> current Health MUST clamp down to newMaxHealth!
            kira.Health = fullMaxHp;

            // 1. Interrupt-safety: NEVER triggers during an undispellable (combo) stun!
            sim.ApplyModifier<LeiHengComboHoldModifier>(kira, enemy, 2.0f, isDirect: true);
            Assert.IsFalse(sim.Apply(kira, Order.CastOn(handIdx, kira.Id, kira.Position)),
                "SeveredHand must NEVER fire inside an undispellable combo stun");
            Assert.IsFalse(severed.UsedThisRound);
            kira.modifiers.Clear();

            // 2. Works via dedicated KiraSeveredHand ability inside a normal stun AND even while F is on full cooldown!
            kiraF.CooldownRemaining = 15f;
            sim.ApplyModifier<StunModifier>(kira, enemy, 2.0f, isDirect: true);
            Assert.IsTrue(kira.IsStunned);

            Assert.IsTrue(sim.Apply(kira, Order.CastOn(handIdx, kira.Id, kira.Position)),
                "Dedicated SeveredHand bind must trigger while normally stunned and on F cooldown");
            Assert.IsTrue(severed.UsedThisRound);
            Assert.IsFalse(kira.IsStunned, "SeveredHand must dispel normal stuns");
            Assert.AreEqual(fullMaxHp * 0.75f, kira.MaxHealth, 1e-2f, "SeveredHand must reduce MaxHealth by 25% until round end");
            Assert.AreEqual(fullMaxHp * 0.75f, kira.Health, 1e-2f, "Current Health above the new 75% max must clamp down to newMaxHealth");
            Assert.IsNotNull(kira.FindModifier<InvisibleModifier>(), "SeveredHand must grant invisibility");
            Assert.IsNotNull(kira.FindModifier<KiraSeveredHandStealthModifier>(), "SeveredHand must grant stealth haste");
            Assert.IsNotNull(kira.Knockback, "SeveredHand must launch Kira in an escape leap");
            Assert.AreEqual(1, kiraD.Mines.Count);
            Assert.AreEqual(KiraMineKind.SeveredHand, kiraD.Mines[0].Kind);

            // Snapshot round-trip preserves KiraSeveredHand.UsedThisRound and crawling hand mine.
            var mirror = SimTest.RoundTrip(sim);
            var mirrorKira = mirror.GetUnit(kira.Id);
            Assert.IsTrue(KiraSeveredHand.Of(mirrorKira).UsedThisRound);
            Assert.AreEqual(kira.MaxHealth, mirrorKira.MaxHealth, 1e-2f);
            Assert.AreEqual(kira.Health, mirrorKira.Health, 1e-2f);

            // 3. Crawling hand mine hunts enemy and auto-detonates on proximity!
            float enemyHpBefore = enemy.Health;
            SimTest.StepSeconds(sim, 1.2f);
            Assert.AreEqual(0, kiraD.Mines.Count, "SeveredHand crawling mine must auto-detonate near enemy");
            Assert.Less(enemy.Health, enemyHpBefore);

            // 4. Strictly once per round.
            sim.ApplyModifier<StunModifier>(kira, enemy, 2.0f, isDirect: true);
            Assert.IsFalse(sim.Apply(kira, Order.CastOn(handIdx, kira.Id, kira.Position)),
                "SeveredHand must only trigger once per round");

            // 5. Round reset restores full MaxHealth and refreshes SeveredHand; Case B: Health <= newMaxHealth stays unchanged!
            kira.modifiers.Clear();
            severed.OnRoundReset(sim, kira);
            Assert.IsFalse(severed.UsedThisRound);
            Assert.AreEqual(fullMaxHp, kira.MaxHealth, 1e-2f);

            float lowHp = fullMaxHp * 0.50f;
            kira.Health = lowHp;
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(handIdx, kira.Id, kira.Position)));
            Assert.AreEqual(fullMaxHp * 0.75f, kira.MaxHealth, 1e-2f);
            Assert.AreEqual(lowHp, kira.Health, 1e-2f, "Current Health already <= newMaxHealth must remain unchanged");
        }

        [Test]
        public void RedNoWeaknesses_NoLeftHandSlow_NoDamagePuntFlip_HeatGauge_MineChain_3sControlOverrideLock_AndAltFRecall()
        {
            var sim = new Simulation();
            var kira = SpawnKira(sim, 0, Vector2.Zero);
            var enemy = SpawnEnemy(sim, 1, new Vector2(300f, 0f));
            enemy.MaxHealth = 4000f;
            enemy.Health = 4000f;
            var kiraF = KiraF.Of(kira);
            var kiraD = KiraD.Of(kira);
            int fIdx = SimTest.AbilityIndex<KiraF>(kira);
            int dIdx = SimTest.AbilityIndex<KiraD>(kira);

            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.HeavyArmor));
            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.NoWeaknesses));

            var (sha, ab) = DeploySha(sim, kira, new Vector2(0f, 350f));
            Assert.AreEqual(
                kiraF.ShaMaxHealth + KiraTalents.HeavyArmorBonusShaHp + KiraTalents.NoWeaknessesBonusShaHp,
                sha.MaxHealth, 1e-2f);
            Assert.Greater(kiraF.ShaRemaining, kiraF.Duration + 3.0f);

            // Let deploy hop finish; SHA locks onto enemy in Chasing!
            SimTest.StepSeconds(sim, 0.30f);
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);
            Assert.AreEqual(enemy.Id, ab.TargetUnitId, "SHA should be locked onto enemy hero before manual F command");

            // 1. Ignores small damage punts (<200 dmg), decays spaced-out hits after 2 s, flips at >=200 dmg within 2 s, and zero left-hand slow!
            sim.ApplyMagicalDamage(enemy, sha, 200f, isDirect: true); // 90 post-MR damage (< 200 threshold)
            Assert.IsNull(sha.Knockback, "NoWeaknesses SHA must NOT be punted by sub-threshold damage");
            Assert.AreEqual(ShaStage.Chasing, ab.Stage, "Sub-threshold damage must NOT flip NoWeaknesses SHA");
            Assert.Greater(ab.BurstStaggerDamage, 80f);
            Assert.Greater(ab.BurstStaggerWindowRemaining, 1.5f);

            // Snapshot round-trip preserves burst stagger progress.
            var staggerMirror = SimTest.RoundTrip(sim);
            var staggerMirrorAb = SheerHeartAttackAbility.Of(staggerMirror.GetUnit(sha.Id));
            Assert.AreEqual(ab.BurstStaggerDamage, staggerMirrorAb.BurstStaggerDamage, 1e-2f);
            Assert.AreEqual(ab.BurstStaggerWindowRemaining, staggerMirrorAb.BurstStaggerWindowRemaining, 1e-2f);

            // Letting the 2.0 s window expire resets accumulated burst damage so spaced hits don't flip SHA.
            SimTest.StepSeconds(sim, KiraTalents.NoWeaknessesBurstStaggerWindow + 0.10f);
            Assert.AreEqual(0f, ab.BurstStaggerDamage, 1e-4f, "Burst stagger damage must reset after 2.0 s window");
            sim.ApplyDamage(enemy, sha, 120f, isDirect: true);
            Assert.AreNotEqual(ShaStage.Flipped, ab.Stage, "120 dmg alone after decay must NOT flip NoWeaknesses SHA (even during Windup)");

            // Reaching >= 200 damage within 2.0 s flips/stuns NoWeaknesses SHA cleanly without slowing Kira!
            sim.ApplyDamage(enemy, sha, 90f, isDirect: true);
            Assert.AreEqual(ShaStage.Flipped, ab.Stage, "Dealing >= 200 damage within 2.0 s must flip/stun NoWeaknesses SHA");
            Assert.AreEqual(0f, ab.BurstStaggerDamage, 1e-4f, "Triggering burst flip must reset stagger counter");
            Assert.IsNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "NoWeaknesses must still apply zero left-hand slow on burst flip");

            // Recover SHA cleanly back to Chasing & full HP before verifying normal stuns and subsequent talent perks.
            sha.Health = sha.MaxHealth;
            sha.Knockback = null;
            sha.Position = new Vector2(0f, 200f);
            enemy.Position = new Vector2(520f, 200f);
            SimTest.StepSeconds(sim, kiraF.FlippedDuration + 0.25f);
            Assert.AreEqual(ShaStage.Chasing, ab.Stage);
            ab.RearmRemaining = 0f;

            sim.ApplyModifier<StunModifier>(sha, enemy, 0.5f, isDirect: true);
            sim.Step();
            Assert.IsNull(kira.FindModifier<KiraLeftHandWeightModifier>(), "NoWeaknesses must completely remove left-hand weight slow");
            sha.modifiers.Clear();

            // 2. Heat Gauge builds from Kira D explosion (+20) and enemy hero cast (+15) and round-trips cleanly!
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, new Vector2(0f, 200f), 16f, armDelay: 0f);
            Assert.IsTrue(sim.Apply(kira, Order.CastVector(dIdx, new Vector2(0f, 200f), 0f)));
            sim.Step();
            Assert.AreEqual(KiraTalents.NoWeaknessesHeatPerKiraBlast, ab.Heat, 1e-2f);

            ((ICastAndItemObserver)kiraF).OnAnyAbilityCastStarted(sim, kira, enemy, enemy.Abilities[0]);
            Assert.AreEqual(KiraTalents.NoWeaknessesHeatPerKiraBlast + KiraTalents.NoWeaknessesHeatPerEnemyCast, ab.Heat, 1e-2f);

            // 3. Ground recast F redirects SHA EVEN WHILE LOCKED ON TARGET, and applies a 3 s cooldown!
            SimTest.StepSeconds(sim, 0.40f);
            var redirectPoint = sha.Position + new Vector2(-260f, 180f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, redirectPoint)));
            Assert.AreEqual(KiraTalents.NoWeaknessesCommandPounceCooldown, kiraF.CooldownRemaining, 0.05f,
                "F SHA command control must use a 3 s cooldown");
            Assert.IsTrue(sha.IsAlive, "Ground recast F with NoWeaknesses must control SHA, NOT recall it");
            Assert.AreEqual(ShaStage.Windup, ab.Stage);
            Assert.IsTrue(ab.TrajectoryLocked);
            Assert.Less(Vector2.Distance(ab.LandPosition, redirectPoint), 10f, "SHA must redirect away from locked enemy toward aimed point");

            // 3b. Ground recast F also redirects SHA even when ALREADY LOCKED in Windup (TrajectoryLocked == true)!
            kiraF.CooldownRemaining = 0f;
            var secondPoint = sha.Position + new Vector2(220f, -120f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, secondPoint)));
            Assert.AreEqual(ShaStage.Windup, ab.Stage);
            Assert.Less(Vector2.Distance(ab.LandPosition, secondPoint), 10f, "F must re-aim SHA even during locked Windup");

            // Place a coin near landing zone + Heat Mark enemy -> SHA blast chains coin and cuts rearm in half!
            kiraD.TryAddMine(sim, kira, KiraMineKind.Coin, ab.LandPosition, 16f, armDelay: 0f);
            kiraD.ApplyHeatMark(sim, kira, enemy, isChainLink: false);
            enemy.Position = ab.LandPosition;
            SimTest.StepSeconds(sim, kiraF.TelegraphDuration + 0.10f);
            Assert.AreEqual(0, kiraD.Mines.Count, "NoWeaknesses SHA blast must chain-detonate Kira mines in radius");
            Assert.LessOrEqual(ab.RearmRemaining, kiraF.RearmDelay * KiraTalents.NoWeaknessesMarkedRearmScale + 0.05f);

            // 3c. Ground recast F while SHA is rearming sets HasCommandPoint (overriding target lock) & round-trips in snapshot!
            kiraF.CooldownRemaining = 0f;
            var moveCmd = sha.Position + new Vector2(-380f, 0f);
            Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, moveCmd)));
            Assert.IsTrue(ab.HasCommandPoint, "F command during rearm must set manual command point");
            Assert.AreEqual(KiraTalents.NoWeaknessesCommandPounceCooldown, kiraF.CooldownRemaining, 0.05f);

            var mirror = SimTest.RoundTrip(sim);
            var mirrorAb = SheerHeartAttackAbility.Of(mirror.GetUnit(sha.Id));
            Assert.AreEqual(ab.Heat, mirrorAb.Heat, 1e-2f);
            Assert.IsTrue(mirrorAb.HasCommandPoint);
            Assert.Less(Vector2.Distance(moveCmd, mirrorAb.CommandPoint), 1e-2f);

            // 4. Alt+F recalls SHA cleanly EVEN WHILE the 3 s F command cooldown is still running!
            Assert.Greater(kiraF.CooldownRemaining, 2.0f);
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(fIdx, kira.Id, kira.Position)));
            Assert.IsFalse(sha.IsAlive, "Alt+F with NoWeaknesses must recall SHA even during the 3 s F control CD");

            // 5. Bites the Dust (G) locks and dismisses Sheer Heart Attack while Killer Queen is sealed.
            kiraF.CooldownRemaining = 0f;
            var (shaBtd, _) = DeploySha(sim, kira, enemy.Position);
            Assert.IsTrue(shaBtd.IsAlive);
            int gIdx = SimTest.AbilityIndex<KiraCombo>(kira);
            Assert.IsTrue(sim.Apply(kira, Order.CastOn(gIdx, kira.Id, kira.Position)));
            SimTest.StepSeconds(sim, KiraCombo.Of(kira).CastTime + 0.08f);
            Assert.IsTrue(KiraCombo.Of(kira).LocksStand);
            Assert.IsFalse(shaBtd.IsAlive, "Active SHA must despawn when Bites the Dust seals Killer Queen");
            Assert.IsTrue(kiraF.IsLocked(sim, kira), "KiraF must report locked while Bites the Dust seals Killer Queen");
            kiraF.CooldownRemaining = 0f;
            Assert.IsFalse(sim.Apply(kira, Order.Cast(fIdx, enemy.Position)), "KiraF must not deploy while Bites the Dust seals Killer Queen");
        }

        [Test]
        public void SafetyLock_OnKiraAndOnSha_RespectsHarmPrevention_AllowsDeployAndRecall_AndChecksCommandAreaFromSha()
        {
            // 1. Safety Lock on Kira (with Rohan right beside Kira inside 388 u):
            //    deploying SHA and recalling SHA (normal F & Alt+F) must NOT be blocked;
            //    SHA skips Rohan, aborts unlocked Windup on Rohan, and NoWeaknesses F command checks blast area from SHA.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var rohan = sim.Spawn(1, new Vector2(180f, 0f), 2500f, 330f, Loadouts.Rohan);
                var otherEnemy = SpawnEnemy(sim, 1, new Vector2(0f, 760f));
                int fIdx = SimTest.AbilityIndex<KiraF>(kira);
                var kiraF = KiraF.Of(kira);

                Assert.IsNotNull(RohanSafetyLockModifier.Apply(sim, kira, rohan, rohan.Id, 8.0f, isDirect: true));

                Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, otherEnemy.Position)),
                    "Safety Lock on Kira must NOT block deploying SHA even when Rohan stands next to Kira");
                SimTest.StepSeconds(sim, 0.60f);
                var sha = kiraF.GetActiveSha(sim);
                Assert.IsNotNull(sha);
                var ab = SheerHeartAttackAbility.Of(sha);
                Assert.AreEqual(otherEnemy.Id, ab.TargetUnitId, "SHA must ignore Safety-Locked Rohan and hunt other enemy");

                // Manual recall without NoWeaknesses must NOT be blocked even with Rohan right beside Kira.
                Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, kira.Position)),
                    "Safety Lock on Kira must NOT block recalling SHA");
                sim.Step();
                Assert.IsNull(kiraF.GetActiveSha(sim));

                // With NoWeaknesses: deploy again, verify command F checks area from SHA (not Kira) & Alt+F recall works.
                Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(kira, KiraTalents.NoWeaknesses));
                kiraF.CooldownRemaining = 0f;
                var (sha2, ab2) = DeploySha(sim, kira, new Vector2(0f, 600f));
                SimTest.StepSeconds(sim, 0.40f);
                Assert.AreEqual(ShaStage.Chasing, ab2.Stage);

                // Commanding SHA to pounce directly onto Rohan must be blocked by Safety Lock.
                Assert.IsFalse(sim.Apply(kira, Order.Cast(fIdx, rohan.Position)),
                    "NoWeaknesses F command aiming SHA blast onto Safety-Locked Rohan must be blocked");

                // Commanding SHA to pounce far away from Rohan (toward otherEnemy) must succeed even though Rohan stands next to Kira.
                Assert.IsTrue(sim.Apply(kira, Order.Cast(fIdx, otherEnemy.Position)),
                    "NoWeaknesses F command aiming SHA away from Rohan must succeed");
                Assert.AreEqual(ShaStage.Windup, ab2.Stage);

                // Alt+F self-recall must NEVER be blocked by Safety Lock even with Rohan next to Kira.
                Assert.IsTrue(sim.Apply(kira, Order.CastOn(fIdx, kira.Id, kira.Position)),
                    "Alt+F recall with NoWeaknesses must NOT be blocked by Safety Lock");
                Assert.IsNull(kiraF.GetActiveSha(sim));

                // Early unlocked Windup targeting Rohan must abort back to Chasing if Safety Lock lands on Kira.
                kira.modifiers.Clear();
                kiraF.CooldownRemaining = 0f;
                otherEnemy.Position = new Vector2(3000f, 3000f);
                var (sha3, ab3) = DeploySha(sim, kira, rohan.Position);
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    if (ab3.Stage == ShaStage.Windup && !ab3.TrajectoryLocked)
                        break;
                }
                Assert.AreEqual(ShaStage.Windup, ab3.Stage);
                Assert.IsFalse(ab3.TrajectoryLocked);
                Assert.IsNotNull(RohanSafetyLockModifier.Apply(sim, kira, rohan, rohan.Id, 6.0f, isDirect: true));
                sim.Step();
                Assert.AreEqual(ShaStage.Chasing, ab3.Stage, "Unlocked Windup tracking a newly Safety-Locked target must abort to Chasing");
            }

            // 2. Safety Lock applied directly to SHA (e.g. Rohan R hits SHA instead of Kira):
            //    SHA must stop targeting Rohan AND deal zero damage/stun to Rohan if detonated next to him.
            {
                var sim = new Simulation();
                var kira = SpawnKira(sim, 0, Vector2.Zero);
                var rohan = sim.Spawn(1, new Vector2(520f, 0f), 2500f, 330f, Loadouts.Rohan);
                var (sha, ab) = DeploySha(sim, kira, rohan.Position);
                SimTest.StepSeconds(sim, 0.30f);
                Assert.AreEqual(rohan.Id, ab.TargetUnitId);

                Assert.IsNotNull(RohanSafetyLockModifier.Apply(sim, sha, rohan, rohan.Id, 6.0f, isDirect: true));
                Assert.IsTrue(sim.IsHarmPrevented(sha, rohan));
                sim.Step();
                Assert.AreEqual(-1, ab.TargetUnitId, "SHA carrying Safety Lock directly must stop targeting protected Rohan");

                // Force a Fuse detonation right beside Rohan -> must deal 0 damage and 0 stun to Rohan!
                sha.Position = rohan.Position + new Vector2(-40f, 0f);
                ab.Stage = ShaStage.Fuse;
                ab.StageElapsed = 0f;
                ab.StageDuration = 0.05f;
                float rohanHpBefore = rohan.Health;
                SimTest.StepSeconds(sim, 0.12f);
                Assert.AreEqual(rohanHpBefore, rohan.Health, 1e-3f, "Safety Lock on SHA must prevent SHA blast from damaging protected Rohan");
                Assert.IsFalse(rohan.IsStunned, "Safety Lock on SHA must prevent SHA blast from stunning protected Rohan");
            }
        }
    }
}
