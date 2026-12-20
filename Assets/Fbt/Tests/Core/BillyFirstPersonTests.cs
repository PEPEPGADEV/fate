using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class BillyFirstPersonTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        static void UnlockRed1(Simulation sim, Unit billy)
        {
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
        }

        [Test]
        public void ReleasedMovementKeyAfterJumpPress_StopsAtServerPositionAndKeepsJump()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, new Vector2(400f, 50f), 1900f, 330f, Loadouts.Billy);
            UnlockRed1(sim, billy);
            var goal = billy.Position + Vector2.UnitX * 180f;
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(goal, 0f)));
            var queue = new ClientOrderQueue();
            queue.Enqueue(Order.MoveFacing(goal, 0f, jump: true));
            queue.Enqueue(Order.StandFacing(0f).WithNoCancel());
            Run(sim, 0.1);
            var atDelivery = billy.Position;
            Assert.IsTrue(sim.Apply(billy, queue.DequeueTick()));
            sim.Step();
            Assert.AreEqual(atDelivery, billy.Position);
            Assert.Greater(sim.UnitHeight(billy), 0f);
        }

        [Test]
        public void Red1_RemovesDToggleAndKeepsAlwaysArmedAcrossRounds()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);

            Assert.IsFalse(Simulation.HasFirstPersonMode(billy));
            Assert.IsFalse(d.IsPassiveFor(billy));
            Assert.IsFalse(d.Armed);

            UnlockRed1(sim, billy);

            Assert.IsTrue(Simulation.HasFirstPersonMode(billy));
            Assert.IsTrue(d.IsPassiveFor(billy), "D must become passive once Red 1 is unlocked.");
            Assert.IsTrue(d.Armed, "D must be permanently armed under Red 1.");
            Assert.IsTrue(d.IsToggleOn(billy));
            Assert.IsFalse(d.CanUseInCurrentState(sim, billy));
            Assert.IsFalse(sim.Apply(billy, Order.Cast(3, Vector2.Zero)), "Pressing D must not toggle off under Red 1.");
            Assert.IsTrue(d.Armed);

            d.OnRoundReset(sim, billy);
            Assert.IsTrue(d.Armed, "Round reset must keep D permanently armed under Red 1.");
        }

        [Test]
        public void Red1_Q_FastCooldownSpendsBulletNoRicochetAndRequiresAmmo()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy1 = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Proto);
            var enemy2 = sim.Spawn(1, new Vector2(650f, 120f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);
            var q = BillyQ.Of(billy);

            UnlockRed1(sim, billy);
            Assert.IsFalse(q.CanVectorCast(billy), "FPS Q must disable vector ricochet aim.");
            Assert.AreEqual(BillyTalents.FirstPersonQCooldown, q.EffectiveCooldown(billy), 1e-4f);
            Assert.AreEqual(0f, q.CastTimeFor(billy), 1e-4f, "FPS Q must have zero cast point.");
            Assert.AreEqual(q.EffectiveRange(billy), BillyW.Of(billy).EffectiveRange(billy), 1e-4f,
                "Q and W must share identical range under Red 1.");

            // Place an enemy observer ward on the shot line too: FPS Q must damage wards (1 hit) without stopping.
            Assert.IsTrue(sim.TryAddItem(enemy1, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy1, Order.UseItem(0, new Vector2(250f, 0f))));
            Run(sim, 0.35);
            Unit ward = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == 1) { ward = sim.Units[i]; break; }
            Assert.IsNotNull(ward);
            float wardHpBefore = ward.Health;

            // Start walking and shoot slightly downward toward the ground ward & enemy1: instant 0 s cast must fire immediately on the same tick without stopping movement!
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(new Vector2(0f, 300f), 0f)));
            float hp1Before = enemy1.Health;
            float hp2Before = enemy2.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(1000f, 0f), -0.30f)));
            Assert.IsNull(billy.Casting, "Zero cast-point FPS Q must complete instantaneously without entering Casting.");
            Assert.AreEqual(5, d.Bullets, "FPS Q must spend 1 bullet immediately on the cast tick.");
            Assert.IsTrue(billy.MoveTarget.HasValue, "Instant FPS Q must preserve WASD movement.");
            Run(sim, 0.25);

            Assert.AreEqual(wardHpBefore - 1f, ward.Health, 1e-3f, "FPS Q must deal 1 hit to wards along the shot line.");
            Assert.Less(enemy1.Health, hp1Before, "FPS Q must damage enemy1 along the line.");
            Assert.AreEqual(hp2Before, enemy2.Health, 1e-4f, "FPS Q must NOT ricochet to enemy2.");
            Assert.LessOrEqual(q.CooldownRemaining, BillyTalents.FirstPersonQCooldown);

            // Spend remaining 5 bullets and verify Q cannot fire at 0 bullets.
            for (int i = 0; i < 5; i++)
            {
                Run(sim, 0.55);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(0, new Vector2(1000f, 0f))), $"Shot #{i + 2} should succeed.");
                Run(sim, 0.15);
            }
            Assert.AreEqual(0, d.Bullets);
            Run(sim, 0.55);
            Assert.IsFalse(sim.Apply(billy, Order.Cast(0, new Vector2(1000f, 0f))), "FPS Q must refuse to fire at 0 bullets.");
        }

        [Test]
        public void Red1_W_FreeAlwaysEmpoweredAndShattersOnEnemyHit()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Proto);
            var behind = sim.Spawn(1, new Vector2(720f, 70f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);
            var w = BillyW.Of(billy);

            UnlockRed1(sim, billy);
            Assert.AreEqual(BillyTalents.FirstPersonWCastTime, w.CastTimeFor(billy), 1e-4f,
                "FPS W must use faster FirstPersonWCastTime.");
            Assert.Less(w.CastTimeFor(billy), w.CastTime, "FPS W must cast faster than MOBA W.");
            // Empty cylinder completely to prove W does NOT require or spend bullets.
            for (int i = 0; i < 6; i++)
                Assert.IsTrue(d.TrySpend(sim, billy, 1, requireArmed: false));
            Assert.AreEqual(0, d.Bullets);
            Assert.IsFalse(w.CanVectorCast(billy));

            float enemyHpBefore = enemy.Health;
            float behindHpBefore = behind.Health;

            // Aim far past enemy; primary slug must shatter immediately upon hitting enemy into D-empowered pellets (stun + behind hit).
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, new Vector2(1000f, 0f))));
            Run(sim, 0.75);

            Assert.AreEqual(0, d.Bullets, "FPS W must not spend bullets.");
            Assert.Less(enemy.Health, enemyHpBefore);
            Assert.Less(behind.Health, behindHpBefore, "Shattered pellets from enemy hit must fan out and hit enemies behind.");
            Assert.IsTrue(enemy.IsStunned || enemy.Modifiers.Count > 0, "FPS W must apply D-empowered stun/slow effects.");

            // Compare FPS W vs MOBA D-empowered W direct damage: FPS W must deal exact FirstPersonWDamageMult (0.80x).
            var simMoba = new Simulation();
            var bMoba = simMoba.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eMoba = simMoba.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simMoba.Apply(bMoba, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(simMoba.Apply(bMoba, Order.CastVector(1, new Vector2(450f, 0f), 0f)));
            Run(simMoba, 0.85);
            float mobaDmg = 4000f - eMoba.Health;

            var simFp = new Simulation();
            var bFp = simFp.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eFp = simFp.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);
            UnlockRed1(simFp, bFp);
            Assert.IsTrue(simFp.Apply(bFp, Order.Cast(1, new Vector2(1000f, 0f))));
            Run(simFp, 0.85);
            float fpDmg = 4000f - eFp.Health;
            Assert.AreEqual(mobaDmg * BillyTalents.FirstPersonWDamageMult, fpDmg, 2.0f,
                "FPS W must deal reduced damage matching FirstPersonWDamageMult.");
        }

        [Test]
        public void Red1_E_DashesInWasdVectorDirectionAndShootsOppositeToDash()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemyEast = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Proto);
            var enemySouth = sim.Spawn(1, new Vector2(0f, -500f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);

            UnlockRed1(sim, billy);

            // Look east (+X), dash north (+Y): 3-bullet fan must fire OPPOSITE to the dash (-Y), hitting enemySouth and missing enemyEast!
            float dashAngle = MathF.PI * 0.5f;
            float eastHpBefore = enemyEast.Health;
            float southHpBefore = enemySouth.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(2, new Vector2(1000f, 0f), dashAngle)));
            Run(sim, 0.45);

            Assert.Greater(billy.Position.Y, 450f, "Shift+A/W directional dash must move along the provided WASD angle (+Y).");
            Assert.Less(MathF.Abs(billy.Position.X), 60f, "Pure +Y strafe dash must not push backward along -X.");
            Assert.Greater(billy.Facing.X, 0.9f, "Billy must keep facing forward (+X) during directional Shift dash.");
            Assert.AreEqual(5, d.Bullets, "E must still spend 1 D bullet to fire the 3-bullet fan.");
            Assert.Less(enemySouth.Health, southHpBefore, "E fan bullets must fire opposite to the dash direction (-Y).");
            Assert.AreEqual(eastHpBefore, enemyEast.Health, 1e-4f, "Sideways +Y dash must shoot -Y, not +X.");
            Assert.AreEqual(BillyQ.Of(billy).EffectiveRange(billy), BillyW.Of(billy).EffectiveRange(billy), 1e-4f,
                "Q and W ranges must stay identical under E buff (+600).");

            // Standing-still Shift (no WASD vector): dashes backward (-X) and shoots opposite (+X), hitting enemyEast.
            billy.Position = Vector2.Zero;
            BillyE.Of(billy).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(2, new Vector2(1000f, 0f))));
            Run(sim, 0.45);
            Assert.Less(billy.Position.X, -450f, "Standing-still Shift must dash backward (-X).");
            Assert.Less(enemyEast.Health, eastHpBefore, "Backward dash must shoot opposite (+X) into enemyEast.");
        }

        [Test]
        public void Red1_F_TwoSecondReloadAndTenSecondStashInternalCooldown_RoundTripsSnapshot()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);
            var f = BillyF.Of(billy);
            var e = BillyE.Of(billy);

            UnlockRed1(sim, billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Stash));

            Assert.AreEqual(BillyTalents.FirstPersonReloadCooldown, f.EffectiveCooldown(billy), 1e-4f);

            // Put E on 10 s cooldown, spend a bullet, press Reload -> 2 s CD on F, Stash triggers (-6 s CDR + haste + 10 s ICD).
            e.CooldownRemaining = 10f;
            Assert.IsTrue(d.TrySpend(sim, billy, 1, requireArmed: false));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));

            Assert.AreEqual(6, d.Bullets);
            Assert.AreEqual(BillyTalents.FirstPersonReloadCooldown, f.CooldownRemaining, 0.05f);
            Assert.AreEqual(4f, e.CooldownRemaining, 0.1f, "First Reload must trigger Stash -6 s CDR.");
            Assert.IsNotNull(BillyStashHasteModifier.Of(billy), "First Reload must grant Stash haste.");
            Assert.AreEqual(BillyTalents.FirstPersonStashInternalCooldown, f.StashCooldownRemaining, 0.05f);

            // Snapshot roundtrip preserves BillyF StashCooldownRemaining and BillyD Armed.
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            var copy = new Simulation(isAuthority: false);
            copy.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            using (var r = new BinaryReader(new MemoryStream(ms.ToArray()))) copy.ReadState(r);
            var copyBilly = copy.GetUnit(billy.Id);
            Assert.AreEqual(f.StashCooldownRemaining, BillyF.Of(copyBilly).StashCooldownRemaining, 1e-4f);
            Assert.IsTrue(BillyD.Of(copyBilly).Armed);

            // Advance 2.2 s: Reload is ready again, but Stash ICD still has ~7.8 s -> refills ammo WITHOUT re-triggering Stash!
            Run(sim, 2.2);
            Assert.IsTrue(f.IsReady);
            e.CooldownRemaining = 10f;
            Assert.IsTrue(d.TrySpend(sim, billy, 2, requireArmed: false));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(6, d.Bullets, "Second Reload at 2.2 s must still refill all 6 bullets.");
            Assert.AreEqual(10f, e.CooldownRemaining, 0.1f, "Stash must NOT re-trigger while its 10 s ICD is active.");
            Assert.IsNull(BillyStashHasteModifier.Of(billy), "Stash haste must NOT re-trigger during ICD.");

            // Wait out remaining ~8 s of Stash ICD -> next Reload triggers Stash again!
            Run(sim, 8.2);
            Assert.AreEqual(0f, f.StashCooldownRemaining, 1e-4f);
            e.CooldownRemaining = 10f;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(4f, e.CooldownRemaining, 0.1f, "Stash must trigger again once 10 s ICD expires.");
        }

        [Test]
        public void Red1_DirectMoveFacingPreservesLookAngle()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);

            UnlockRed1(sim, billy);

            // Move left (+Y) while facing east (yaw = 0): Billy must strafe north without turning away from east!
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(new Vector2(0f, 300f), 0f)));
            Run(sim, 0.4);
            Assert.Greater(billy.Position.Y, 90f, "Direct FPS move must step along +Y.");
            Assert.Greater(billy.Facing.X, 0.95f, "Strafe movement in FPS must keep facing along camera yaw (+X).");
        }

        [Test]
        public void Red1_TargetedPigBrickRequiresInRangeTargetWithoutChase_WhilePigBrickPointFiresLinearly()
        {
            var sim = new Simulation();
            float brickRange = ItemCatalog.CastRange(ItemId.PigBrick);
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var nearEnemy = sim.Spawn(1, new Vector2(brickRange - 120f, 0f), 2000f, 300f, Loadouts.Proto);
            var farEnemy = sim.Spawn(1, new Vector2(brickRange + 250f, 0f), 2000f, 300f, Loadouts.Proto);

            UnlockRed1(sim, billy);
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.PigBrick));
            ushort chargesBefore = billy.Inventory[0].Charges;
            Assert.Greater(chargesBefore, 0);

            // 1. Targeted PigBrick with no target (targetUnitId = -1) must NEVER cast or consume a charge in FPS mode.
            Assert.IsFalse(sim.Apply(billy, Order.UseItem(0, new Vector2(1000f, 0f), -1)),
                "Targeted PigBrick in FPS mode must fail when targetUnitId is -1.");
            Assert.AreEqual(chargesBefore, billy.Inventory[0].Charges, "Rejected no-target PigBrick must consume 0 charges.");
            Assert.IsTrue(billy.Inventory[0].IsReady, "Rejected no-target PigBrick must not start cooldown.");
            Assert.AreEqual(0, sim.Projectiles.Count, "Rejected no-target PigBrick must launch no projectile.");

            // 2. Targeted PigBrick on an out-of-range enemy must fail immediately without consuming a charge, setting PendingItemSlot, or hijacking movement to chase.
            Assert.IsNull(billy.MoveTarget);
            Assert.IsFalse(sim.Apply(billy, Order.UseItem(0, farEnemy.Position, farEnemy.Id)),
                "Targeted PigBrick in FPS mode must fail when target is outside cast range.");
            Assert.AreEqual(chargesBefore, billy.Inventory[0].Charges, "Out-of-range PigBrick must consume 0 charges.");
            Assert.IsTrue(billy.Inventory[0].IsReady, "Out-of-range PigBrick must not start cooldown.");
            Assert.IsFalse(billy.HasPendingItem, "Out-of-range FPS PigBrick must not set PendingItemSlot.");
            Assert.IsNull(billy.MoveTarget, "Out-of-range FPS PigBrick must not issue a chase move.");
            Assert.AreEqual(0, sim.Projectiles.Count);

            // Also verify active sideways WASD movement is NOT overwritten by an out-of-range targeted item press.
            var strafeGoal = new Vector2(0f, 350f);
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(strafeGoal, 0f)));
            Assert.IsFalse(sim.Apply(billy, Order.UseItem(0, farEnemy.Position, farEnemy.Id)));
            Assert.AreEqual(strafeGoal, billy.MoveTarget, "Out-of-range FPS PigBrick must preserve current movement instead of chasing.");
            Assert.IsFalse(billy.HasPendingItem);
            billy.MoveTarget = null;

            // 3. Targeted PigBrick on an in-range enemy launches a tracking homing projectile that hits, damages, and stuns even if the target strafes away.
            float nearHpBefore = nearEnemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(0, nearEnemy.Position, nearEnemy.Id)),
                "Targeted PigBrick in FPS mode must succeed on an in-range enemy.");
            Assert.AreEqual(chargesBefore - 1, billy.Inventory[0].Charges, "Valid PigBrick cast must consume 1 charge.");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(ItemId.PigBrick, sim.Projectiles[0].SourceItem);
            Assert.AreEqual(nearEnemy.Id, sim.Projectiles[0].TargetUnitId, "Targeted PigBrick must launch a tracking projectile.");

            Assert.IsTrue(sim.Apply(nearEnemy, Order.Move(new Vector2(nearEnemy.Position.X, 400f))));
            Run(sim, 0.75);
            Assert.Less(nearEnemy.Health, nearHpBefore, "Tracking PigBrick must home onto and damage the locked target.");
            Assert.IsTrue(nearEnemy.IsStunned, "Tracking PigBrick hit must stun the locked target.");

            // 4. Non-targeted PigBrickPoint (ItemTargetKind.Point) still launches linearly along look direction and hits enemies.
            var simPoint = new Simulation();
            var billyPoint = simPoint.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var lineEnemy = simPoint.Spawn(1, new Vector2(520f, 0f), 2000f, 300f, Loadouts.Proto);
            UnlockRed1(simPoint, billyPoint);
            Assert.IsTrue(simPoint.TryAddItem(billyPoint, ItemId.PigBrickPoint));
            float lineHpBefore = lineEnemy.Health;
            Assert.IsTrue(simPoint.Apply(billyPoint, Order.UseItem(0, new Vector2(1000f, 0f), -1)),
                "Non-targeted PigBrickPoint must still fire linearly along look direction in FPS mode.");
            Assert.AreEqual(1, simPoint.Projectiles.Count);
            Assert.AreEqual(ItemId.PigBrickPoint, simPoint.Projectiles[0].SourceItem);
            Assert.AreEqual(-1, simPoint.Projectiles[0].TargetUnitId, "PigBrickPoint must launch a linear projectile.");
            Run(simPoint, 0.75);
            Assert.Less(lineEnemy.Health, lineHpBefore, "Linear PigBrickPoint must travel along look direction and damage the enemy.");
            Assert.IsTrue(lineEnemy.IsStunned, "Linear PigBrickPoint hit must stun the enemy.");
        }

        [Test]
        public void Red1_Q_HeadshotsDealBonusDamage_HitsFlyingAirborneTargets_AndRoundTripsRaySnapshot()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var bodyTarget = sim.Spawn(1, new Vector2(500f, 0f), 4000f, 300f, Loadouts.Proto);
            var headTarget = sim.Spawn(1, new Vector2(0f, 500f), 4000f, 300f, Loadouts.Proto);
            var q = BillyQ.Of(billy);

            UnlockRed1(sim, billy);

            // 1. Body shot vs Headshot on grounded enemies: headshot must deal exact FirstPersonHeadshotMult (1.35x) & emit headshot cue.
            float bodyHpBefore = bodyTarget.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(1000f, 0f), -0.14f)));
            Run(sim, 0.20);
            float bodyDmg = bodyHpBefore - bodyTarget.Health;
            float expectedBodyRaw = billy.Agility * q.AgiMult * BillyTalents.FirstPersonQDamageMult;
            float expectedBodyDmg = sim.EstimateHitDamage(billy, bodyTarget, expectedBodyRaw, magical: true);
            Assert.AreEqual(expectedBodyDmg, bodyDmg, 0.5f, "Body-pitched FPS Q must deal exact FirstPersonQDamageMult Q damage.");

            Run(sim, 0.50);
            float headPitch = BillyCombo.HeadshotPitchTo(sim, billy, headTarget, BillyTalents.FirstPersonQMaxPitchRad);
            float headHpBefore = headTarget.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(0f, 1000f), headPitch)));

            // Snapshot roundtrip while pitched FPS Q projectile is in flight preserves TryGetShotRay.
            int projId = sim.Projectiles[sim.Projectiles.Count - 1].Id;
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            var copy = new Simulation(isAuthority: false);
            copy.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            copy.Spawn(1, new Vector2(500f, 0f), 4000f, 300f, Loadouts.Proto);
            copy.Spawn(1, new Vector2(0f, 500f), 4000f, 300f, Loadouts.Proto);
            using (var r = new BinaryReader(new MemoryStream(ms.ToArray()))) copy.ReadState(r);
            Assert.IsTrue(BillyQ.Of(copy.GetUnit(billy.Id)).TryGetShotRay(projId, out _, out _, out float copiedPitch));
            Assert.AreEqual(headPitch, copiedPitch, 1e-4f);

            bool sawHeadshotCue = false;
            for (int i = TestTime.Ticks(0.20); i > 0; i--)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == billy.Id
                        && BillyQ.TryDecodeHeadshotCue(ev.SecondaryId, out int hsId) && hsId == headTarget.Id)
                        sawHeadshotCue = true;
                }
            }
            float headDmg = headHpBefore - headTarget.Health;
            Assert.IsTrue(sawHeadshotCue, "Headshot FPS Q must emit headshot cue for target.");
            Assert.AreEqual(bodyDmg * BillyTalents.FirstPersonHeadshotMult, headDmg, 1.5f,
                "FPS Q headshot must deal 1.35x body shot damage.");

            // 2. Flying/airborne target (height = 450 u at close horizontal range 280 u -> steep upward pitch > 50°):
            //    horizontal shot misses underneath, while aiming up at head scores an airborne headshot!
            var flyer = sim.Spawn(1, new Vector2(-280f, 0f), 4000f, 300f, Loadouts.Proto);
            sim.ApplyKnockback(flyer, billy, Vector2.UnitX, distance: 1f, duration: 1.5f, height: 450f);
            Run(sim, 0.70); // near apex (~450 u height)
            Assert.Greater(sim.UnitHeight(flyer), 380f, "Flyer must be high in the air.");

            float flyerHpBefore = flyer.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(-1000f, 0f), 0f)));
            Run(sim, 0.12);
            Assert.AreEqual(flyerHpBefore, flyer.Health, 1e-4f, "Horizontal shot at pitch 0 must pass underneath a high-flying enemy.");

            Run(sim, 0.45);
            Assert.Greater(sim.UnitHeight(flyer), 200f, "Flyer must still be airborne for air-headshot.");
            float airHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, flyer, BillyTalents.FirstPersonQMaxPitchRad);
            Assert.Greater(airHeadPitch, 0.65f, "Aiming up at close flying target must require steep upward pitch.");
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(-1000f, 0f), airHeadPitch)));
            Run(sim, 0.15);
            float airHeadDmg = flyerHpBefore - flyer.Health;
            Assert.Greater(airHeadDmg, bodyDmg * 1.25f, "Steep upward FPS Q must cleanly headshot flying airborne targets.");
        }

        [Test]
        public void Red1_JumpIsVisibleInUnitHeight_BunnyHopRampsUpTo600CapAndDecays_SnapshotRoundTrips()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);

            UnlockRed1(sim, billy);
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f);

            // 1. Standing jump lifts UnitHeight (visible to all clients), emits CueJump, and does NOT gain bhop speed.
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position, 0f, jump: true)));
            bool sawJumpCue = false;
            float peakHeight = 0f;
            for (int i = TestTime.Ticks(0.75); i > 0; i--)
            {
                sim.Step();
                peakHeight = MathF.Max(peakHeight, sim.UnitHeight(billy));
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == billy.Id && ev.SecondaryId == BillyD.CueJump)
                        sawJumpCue = true;
                }
            }
            Assert.IsTrue(sawJumpCue, "FPS jump must emit CueJump for network-visible SFX.");
            Assert.Greater(peakHeight, 70f, "FPS jump must lift Simulation.UnitHeight so every player sees Billy jump.");
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f, "Billy must land cleanly back at height 0.");
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f, "Standing jump must not build bunny-hop speed.");

            // 2. Chained moving jumps + air-strafing build bunny-hop speed smoothly up to hard 600 MS cap (even with Lucky Coin).
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.LuckyCoin));
            Assert.AreEqual(360f, billy.CurrentMoveSpeed, 1e-3f);

            float maxSeenMs = 0f;
            float msAfterTwoHops = 0f;
            int jumpCount = 0;
            float yaw = 0f;
            for (int hop = 0; hop < 12; hop++)
            {
                for (int t = 0; t < TestTime.Ticks(0.72); t++)
                {
                    uint evBefore = LastEventId(sim);
                    yaw += (hop % 2 == 0 ? 0.025f : -0.025f);
                    var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
                    Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + dir * 200f, yaw, jump: true)));
                    sim.Step();
                    if (HasCueSince(sim, evBefore, billy.Id, BillyD.CueJump))
                    {
                        jumpCount++;
                        if (jumpCount == 2)
                            msAfterTwoHops = billy.CurrentMoveSpeed;
                    }
                    maxSeenMs = MathF.Max(maxSeenMs, billy.CurrentMoveSpeed);
                }
            }
            Assert.Greater(msAfterTwoHops, 360f, "Second chained hop must build some bunny-hop speed.");
            Assert.Less(msAfterTwoHops, 460f,
                "Slower bunny-hop accumulation must stay well below the 500 MS cap after 2 hops.");
            Assert.AreEqual(BillyTalents.FirstPersonBhopMaxMoveSpeed, maxSeenMs, 1e-3f,
                "Chained FPS bunny-hops must ramp speed up to the exact 500 MS cap and never exceed it.");
            Assert.Greater(d.BhopSpeedBonus, 140f);

            // 3. Snapshot roundtrip while airborne with active bhop bonus preserves exact jump height, velocity, and bhop MS.
            float yawSnap = yaw;
            var dirSnap = new Vector2(MathF.Cos(yawSnap), MathF.Sin(yawSnap));
            while (sim.UnitHeight(billy) < 25f)
            {
                Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + dirSnap * 200f, yawSnap, jump: true)));
                sim.Step();
            }
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            var copy = new Simulation(isAuthority: false);
            copy.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            using (var r = new BinaryReader(new MemoryStream(ms.ToArray()))) copy.ReadState(r);
            var copyBilly = copy.GetUnit(billy.Id);
            Assert.AreEqual(sim.UnitHeight(billy), copy.UnitHeight(copyBilly), 1e-4f);
            Assert.AreEqual(d.BhopSpeedBonus, BillyD.Of(copyBilly).BhopSpeedBonus, 1e-4f);
            Assert.AreEqual(billy.CurrentMoveSpeed, copyBilly.CurrentMoveSpeed, 1e-3f);

            // 4. Stopping jumps on the ground decays bhop speed back to base (360 with Lucky Coin).
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position, yawSnap, jump: false)));
            Run(sim, 1.8);
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
            Assert.AreEqual(0f, d.BhopSpeedBonus, 1e-3f, "Missing bhop window on the ground must decay bhop bonus back to 0.");
            Assert.AreEqual(360f, billy.CurrentMoveSpeed, 1e-3f);
        }

        static bool HasCueSince(Simulation sim, uint afterEventId, int unitId, short secondaryId)
        {
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Id > afterEventId && ev.Kind == SimEventKind.AbilityCue
                    && ev.UnitId == unitId && ev.SecondaryId == secondaryId)
                    return true;
            }
            return false;
        }

        static uint LastEventId(Simulation sim) =>
            sim.Events.Count > 0 ? sim.Events[sim.Events.Count - 1].Id : 0u;

        [Test]
        public void Red1_KnifeWeaponSwitch_WorksInBuyPhaseAndCombat_AutoHolstersOnSkills_RoundTripsSnapshot()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, new Vector2(-500f, 0f), 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);
            var q = BillyQ.Of(billy);
            var w = BillyW.Of(billy);
            var e = BillyE.Of(billy);
            var f = BillyF.Of(billy);
            var r = BillyR.Of(billy);

            // Weapon switch fails before unlocking Red 1.
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(0)));
            Assert.IsFalse(d.KnifeEquipped);

            UnlockRed1(sim, billy);

            // 1. Buy Phase: weapon switch works, LMB/RMB swallowed cleanly, unusable E/F does NOT holster knife.
            sim.StartMatch(new Vector2(-500f, 0f), new Vector2(500f, 0f), startRoundImmediately: true, buyTime: 5f);
            Assert.IsTrue(sim.Rounds.InBuyPhase);

            uint evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(0)), "WeaponSwitch toggle must work in Buy Phase.");
            Assert.IsTrue(d.KnifeEquipped);
            Assert.IsTrue(Simulation.IsFirstPersonSecondaryWeapon(billy));
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeSwitch));

            // Invalid/redundant modes return false with no state change.
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(2)), "Equipping knife when already equipped must return false.");
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(99)), "Invalid mode must return false.");

            // LMB/RMB in Buy Phase with knife equipped are swallowed cleanly without firing Q/W or swinging knife.
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(0f, d.KnifeAttackCooldown, 1e-4f);
            Assert.AreEqual(6, d.Bullets);
            Assert.IsTrue(q.IsReady && w.IsReady);

            // Pressing E in Buy Phase cannot cast and must NOT spuriously holster the knife.
            Assert.IsFalse(sim.Apply(billy, Order.Cast(2, Vector2.Zero)));
            Assert.IsTrue(d.KnifeEquipped, "Blocked Buy Phase cast must not holster the knife.");

            // Toggle off and back on in Buy Phase.
            evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(1)));
            Assert.IsFalse(d.KnifeEquipped);
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHolster));
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(1)));

            // 2. Exit Buy Phase into Combat.
            Run(sim, 5.2);
            Assert.IsFalse(sim.Rounds.InBuyPhase);

            // Equip knife, swing to create active KnifeAttackCooldown, and verify snapshot round-trip.
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, new Vector2(1000f, 0f))));
            Assert.Greater(d.KnifeAttackCooldown, 0.7f);
            Assert.AreEqual(d.KnifeAttackCooldown, Simulation.FirstPersonSecondaryCooldown(billy), 1e-4f);

            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) sim.WriteState(bw);
            var copy = new Simulation(isAuthority: false);
            copy.Spawn(0, new Vector2(-500f, 0f), 1900f, 330f, Loadouts.Billy);
            copy.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Proto);
            using (var br = new BinaryReader(new MemoryStream(ms.ToArray()))) copy.ReadState(br);
            var copyBilly = copy.GetUnit(billy.Id);
            var copyD = BillyD.Of(copyBilly);
            Assert.IsTrue(copyD.KnifeEquipped, "Snapshot must preserve KnifeEquipped.");
            Assert.AreEqual(d.KnifeAttackCooldown, copyD.KnifeAttackCooldown, 1e-4f, "Snapshot must preserve KnifeAttackCooldown.");
            Assert.IsTrue(Simulation.IsFirstPersonSecondaryWeapon(copyBilly));

            // 3. Auto-holster on usable E (dash), F (reload), and R (Highnoon), while ignoring on-cooldown E.
            Run(sim, 1.0);
            Assert.AreEqual(0f, d.KnifeAttackCooldown, 1e-4f);

            // Cast E -> auto-holsters knife and dashes.
            evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(2, new Vector2(500f, 0f))));
            Assert.IsFalse(d.KnifeEquipped, "Casting E must auto-holster the knife.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHolster));
            Run(sim, 0.45);
            Assert.Greater(e.CooldownRemaining, 1f);

            // Re-equip knife; pressing on-cooldown E must NOT holster knife.
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.IsFalse(sim.Apply(billy, Order.Cast(2, new Vector2(500f, 0f))));
            Assert.IsTrue(d.KnifeEquipped, "Unusable on-cooldown E must not holster the knife.");

            // Cast F (Reload) -> auto-holsters knife and refills bullets.
            evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));
            Assert.IsFalse(d.KnifeEquipped, "Casting F must auto-holster the knife.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHolster));
            Assert.AreEqual(6, d.Bullets);
            Assert.Greater(f.CooldownRemaining, 0f);

            // Re-equip knife and cast R (Highnoon) -> auto-holsters knife and starts Highnoon.
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(5, enemy.Position)));
            Assert.IsFalse(d.KnifeEquipped, "Casting R must auto-holster the knife.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHolster));
            Assert.IsTrue(billy.Casting == r || r.Stage != HighnoonStage.None);

            // Round reset clears knife state cleanly.
            Run(sim, 0.5);
            r.CancelActive(sim, billy);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, Vector2.Zero)));
            d.OnRoundReset(sim, billy);
            Assert.IsFalse(d.KnifeEquipped);
            Assert.AreEqual(0f, d.KnifeAttackCooldown, 1e-4f);
        }

        [Test]
        public void Red1_KnifeSpeedBoostAnd850BhopCap_ClampsBackTo600OnRevolverSwitch()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);

            UnlockRed1(sim, billy);
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f);

            // Equipping knife adds +70 MS passive run speed (330 -> 400).
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.AreEqual(330f + BillyTalents.FirstPersonKnifeMoveSpeedBonus, billy.CurrentMoveSpeed, 1e-3f,
                "Equipping knife must grant +70 MS run speed.");

            // Lucky Coin stacks cleanly (400 -> 430) while knife bhop cap stays exact 850 MS.
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.LuckyCoin));
            Assert.AreEqual(330f + BillyTalents.LuckyCoinMoveSpeedBonus + BillyTalents.FirstPersonKnifeMoveSpeedBonus,
                billy.CurrentMoveSpeed, 1e-3f);

            // Chained moving jumps + air-strafing with knife equipped ramp speed gradually up to exact 850 MS cap.
            float maxSeenMs = 0f;
            float msAfterTwoHops = 0f;
            int jumpCount = 0;
            float yaw = 0f;
            for (int hop = 0; hop < 12; hop++)
            {
                for (int t = 0; t < TestTime.Ticks(0.72); t++)
                {
                    uint evBefore = LastEventId(sim);
                    yaw += (hop % 2 == 0 ? 0.025f : -0.025f);
                    var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
                    Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + dir * 200f, yaw, jump: true)));
                    sim.Step();
                    if (HasCueSince(sim, evBefore, billy.Id, BillyD.CueJump))
                    {
                        jumpCount++;
                        if (jumpCount == 2)
                            msAfterTwoHops = billy.CurrentMoveSpeed;
                    }
                    maxSeenMs = MathF.Max(maxSeenMs, billy.CurrentMoveSpeed);
                }
            }
            Assert.Greater(msAfterTwoHops, 430f, "Second chained knife hop must build some bunny-hop speed.");
            Assert.Less(msAfterTwoHops, 560f,
                "Slower knife bunny-hop accumulation must stay well below the 750 MS cap after 2 hops.");
            Assert.AreEqual(BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed, maxSeenMs, 1e-3f,
                "Chained knife bunny-hops must ramp speed to exact 750 MS cap and never exceed it.");
            Assert.Greater(d.BhopSpeedBonus, BillyTalents.FirstPersonBhopMaxBonus + 100f);

            // Switching back to Revolver immediately clamps BhopSpeedBonus to 170 and CurrentMoveSpeed to 500 MS.
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(1)));
            Assert.IsFalse(d.KnifeEquipped);
            Assert.AreEqual(BillyTalents.FirstPersonBhopMaxBonus, d.BhopSpeedBonus, 1e-3f,
                "Switching off knife must clamp bhop bonus to the revolver max bonus.");
            Assert.AreEqual(BillyTalents.FirstPersonBhopMaxMoveSpeed, billy.CurrentMoveSpeed, 1e-3f,
                "Switching off knife must drop move speed cleanly back to the 500 MS revolver bhop cap.");
        }

        [Test]
        public void Red1_KnifeCombat_LightHeavyBackstabDefenseWards_ZeroBulletsAndPreservesMovement()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 5000f, 300f, Loadouts.Proto);
            enemy.MagicResistance = 0.50f; // Prove knife deals unmitigated physical damage (ignores MR).
            var d = BillyD.Of(billy);
            var q = BillyQ.Of(billy);
            var w = BillyW.Of(billy);

            UnlockRed1(sim, billy);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));

            // Face enemy toward Billy (-X) for frontal hits.
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            // Start moving so we verify knife attacks never cancel movement.
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(new Vector2(0f, 400f), 0f)));
            Assert.IsTrue(billy.MoveTarget.HasValue);

            // 1. Light slash (LMB, slot 0) from front.
            uint evBefore = LastEventId(sim);
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            float lightFrontDmg = hpBefore - enemy.Health;
            Assert.AreEqual(BillyTalents.FirstPersonKnifeLightDamage, lightFrontDmg, 0.5f,
                "Front light slash must deal flat 40 physical damage.");
            Assert.AreEqual(6, d.Bullets, "Knife slash must spend 0 bullets.");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-4f, "Knife slash must NOT put Q on cooldown.");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "Knife slash must NOT put W on cooldown.");
            Assert.IsTrue(billy.MoveTarget.HasValue, "Knife slash must preserve movement.");
            Assert.AreEqual(BillyTalents.FirstPersonKnifeLightCooldown, d.KnifeAttackCooldown, 1e-3f);
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeLightSwing));
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHit));

            // Clicking LMB/RMB again while on cooldown must be swallowed (no Q/W cast, 0 bullets spent, no extra dmg).
            float hpWhileCd = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, enemy.Position)));
            Assert.AreEqual(hpWhileCd, enemy.Health, 1e-4f);
            Assert.AreEqual(6, d.Bullets);
            Assert.IsTrue(q.IsReady && w.IsReady);

            // 2. Heavy stab (RMB, slot 1) from front once cooldown expires.
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            Run(sim, BillyTalents.FirstPersonKnifeLightCooldown + 0.05f);
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(180f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            evBefore = LastEventId(sim);
            hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, enemy.Position)));
            float heavyFrontDmg = hpBefore - enemy.Health;
            Assert.AreEqual(BillyTalents.FirstPersonKnifeHeavyDamage, heavyFrontDmg, 0.5f,
                "Front heavy stab must deal flat 80 physical damage.");
            Assert.AreEqual(BillyTalents.FirstPersonKnifeHeavyCooldown, d.KnifeAttackCooldown, 1e-3f);
            Assert.AreEqual(6, d.Bullets);
            Assert.IsTrue(q.IsReady && w.IsReady);
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHeavySwing));
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHitHeavy));

            // 3. Backstab (enemy facing away along +X, Billy attacking along +X from behind):
            //    LMB stays flat 40 with normal hit cue; RMB deals flat 120 with backstab cue.
            Run(sim, BillyTalents.FirstPersonKnifeHeavyCooldown + 0.05f);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);

            evBefore = LastEventId(sim);
            hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            float lightBackDmg = hpBefore - enemy.Health;
            Assert.AreEqual(BillyTalents.FirstPersonKnifeLightDamage, lightBackDmg, 0.5f,
                "Back light slash must deal flat 40 physical damage with no backstab bonus.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHit));
            Assert.IsFalse(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeBackstab),
                "Light slash from behind must NOT emit CueKnifeBackstab.");

            Run(sim, BillyTalents.FirstPersonKnifeLightCooldown + 0.05f);
            evBefore = LastEventId(sim);
            hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, enemy.Position)));
            float heavyBackDmg = hpBefore - enemy.Health;
            Assert.AreEqual(BillyTalents.FirstPersonKnifeHeavyBackstabDamage, heavyBackDmg, 0.5f,
                "Heavy backstab must deal flat 120 physical damage.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeBackstab));

            // 4. LVL 1 frontal defense blocks knife melee swing.
            Run(sim, BillyTalents.FirstPersonKnifeHeavyCooldown + 0.05f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 1f, angle: 180f, ParryKind.None);
            hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, enemy.Position)));
            Assert.AreEqual(hpBefore, enemy.Health, 1e-4f, "Frontal LVL 1 defense must block LVL 1 knife melee hit.");

            // 5. Knife hits enemy wards (1 hit + CueKnifeHit).
            Run(sim, BillyTalents.FirstPersonKnifeHeavyCooldown + 0.05f);
            enemy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, new Vector2(140f, 0f))));
            Run(sim, 0.35);
            Unit ward = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == 1) { ward = sim.Units[i]; break; }
            Assert.IsNotNull(ward);
            float wardHpBefore = ward.Health;
            evBefore = LastEventId(sim);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, ward.Position)));
            Assert.AreEqual(wardHpBefore - 1f, ward.Health, 1e-3f, "Knife swing must deal 1 hit to enemy ward.");
            Assert.IsTrue(HasCueSince(sim, evBefore, billy.Id, BillyD.CueKnifeHit));
        }

        [Test]
        public void Red1_TakingDamageResetsBunnyHopSpeedAndGraceImmediately()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);

            UnlockRed1(sim, billy);
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f);

            // 1. Build bunny-hop speed and take damage mid-air: speed bonus & grace clear immediately while jump lands naturally.
            float yaw = 0f;
            for (int hop = 0; hop < 5; hop++)
            {
                for (int t = 0; t < TestTime.Ticks(0.72); t++)
                {
                    yaw += (hop % 2 == 0 ? 0.025f : -0.025f);
                    var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
                    Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + dir * 200f, yaw, jump: true)));
                    sim.Step();
                }
            }
            var airDir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
            while (sim.UnitHeight(billy) < 25f)
            {
                Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + airDir * 200f, yaw, jump: true)));
                sim.Step();
            }
            Assert.Greater(d.BhopSpeedBonus, 100f);
            Assert.Greater(billy.CurrentMoveSpeed, 430f);

            sim.ApplyDamage(enemy, billy, 25f, isDirect: true);
            Assert.AreEqual(0f, d.BhopSpeedBonus, 1e-4f, "Taking damage mid-air must reset BhopSpeedBonus immediately to 0.");
            Assert.AreEqual(0f, d.BhopGraceRemaining, 1e-4f, "Taking damage mid-air must reset BhopGraceRemaining to 0.");
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f, "Taking damage must immediately drop CurrentMoveSpeed to base.");
            Assert.Greater(sim.UnitHeight(billy), 20f, "Taking damage must leave mid-air jump height alone so Billy lands naturally.");

            // Land cleanly and stop moving briefly.
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position, yaw, jump: false)));
            Run(sim, 0.85);
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);

            // 2. Build bunny-hop speed again, land into active bhop grace window on the ground, then take damage:
            //    both BhopSpeedBonus and BhopGraceRemaining clear immediately to 0.
            for (int hop = 0; hop < 4; hop++)
            {
                for (int t = 0; t < TestTime.Ticks(0.72); t++)
                {
                    yaw += (hop % 2 == 0 ? 0.025f : -0.025f);
                    var dir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
                    Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + dir * 200f, yaw, jump: true)));
                    sim.Step();
                }
            }
            var landDir = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw));
            for (int t = 0; t < TestTime.Ticks(0.90) && (sim.UnitHeight(billy) > 0f || d.BhopGraceRemaining <= 0f); t++)
            {
                Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + landDir * 200f, yaw, jump: false)));
                sim.Step();
            }
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f, "Billy must be grounded in bhop grace window.");
            Assert.Greater(d.BhopSpeedBonus, 80f);
            Assert.Greater(d.BhopGraceRemaining, 0.05f);
            Assert.Greater(billy.CurrentMoveSpeed, 410f);

            sim.ApplyDamage(enemy, billy, 15f, isDirect: true);
            Assert.AreEqual(0f, d.BhopSpeedBonus, 1e-4f, "Taking damage on ground must reset BhopSpeedBonus immediately to 0.");
            Assert.AreEqual(0f, d.BhopGraceRemaining, 1e-4f, "Taking damage on ground must reset BhopGraceRemaining immediately to 0.");
            Assert.AreEqual(330f, billy.CurrentMoveSpeed, 1e-3f, "Taking damage must drop CurrentMoveSpeed back to base run speed.");
        }

        [Test]
        public void Red1_KnifeAttackCooldown_BlocksWeaponSwitchAndSkillCastsUntilReady()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 5000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);
            var e = BillyE.Of(billy);
            var f = BillyF.Of(billy);
            var r = BillyR.Of(billy);

            UnlockRed1(sim, billy);
            Assert.IsTrue(d.TrySpend(sim, billy, 1, requireArmed: false));
            Assert.AreEqual(5, d.Bullets);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.IsTrue(d.KnifeEquipped);

            // 1. After light knife swing (0.42 s CD): WeaponSwitch(0/1) and casting E/F/R must all fail to holster/cast.
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            Assert.Greater(d.KnifeAttackCooldown, 0.35f);

            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(0)), "WeaponSwitch(0) must fail during light knife cooldown.");
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(1)), "WeaponSwitch(1) must fail during light knife cooldown.");
            Assert.IsTrue(d.KnifeEquipped);

            sim.Apply(billy, Order.Cast(2, enemy.Position)); // E
            Assert.IsTrue(d.KnifeEquipped, "Casting E during knife cooldown must not holster knife.");
            Assert.IsNull(billy.Dash, "E must not dash while knife cooldown is active.");
            Assert.IsTrue(e.IsReady);

            sim.Apply(billy, Order.Cast(4, Vector2.Zero)); // F
            Assert.IsTrue(d.KnifeEquipped, "Casting F during knife cooldown must not holster knife.");
            Assert.AreEqual(5, d.Bullets, "F must not reload while knife cooldown is active.");
            Assert.IsTrue(f.IsReady);

            sim.Apply(billy, Order.Cast(5, enemy.Position)); // R
            Assert.IsTrue(d.KnifeEquipped, "Casting R during knife cooldown must not holster knife.");
            Assert.IsNull(billy.Casting, "R must not cast while knife cooldown is active.");
            Assert.AreEqual(HighnoonStage.None, r.Stage);
            Assert.IsTrue(r.IsReady);

            // Once light cooldown expires, switching back to Revolver succeeds.
            Run(sim, BillyTalents.FirstPersonKnifeLightCooldown + 0.05f);
            Assert.AreEqual(0f, d.KnifeAttackCooldown, 1e-4f);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(1)), "Switching to Revolver must succeed once light knife CD ends.");
            Assert.IsFalse(d.KnifeEquipped);

            // 2. After heavy knife swing (0.85 s CD): switching and E/F/R remain blocked past 0.45 s until full 0.85 s CD ends.
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(2)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, enemy.Position)));
            Assert.Greater(d.KnifeAttackCooldown, 0.75f);

            Run(sim, 0.45);
            Assert.Greater(d.KnifeAttackCooldown, 0.30f);

            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(0)), "WeaponSwitch(0) must stay blocked mid-heavy knife cooldown.");
            Assert.IsFalse(sim.Apply(billy, Order.WeaponSwitch(1)), "WeaponSwitch(1) must stay blocked mid-heavy knife cooldown.");
            Assert.IsTrue(d.KnifeEquipped);

            sim.Apply(billy, Order.Cast(2, enemy.Position));
            sim.Apply(billy, Order.Cast(4, Vector2.Zero));
            sim.Apply(billy, Order.Cast(5, enemy.Position));
            Assert.IsTrue(d.KnifeEquipped, "E/F/R must remain blocked without holstering during heavy knife cooldown.");
            Assert.IsNull(billy.Dash);
            Assert.IsNull(billy.Casting);
            Assert.AreEqual(HighnoonStage.None, r.Stage);
            Assert.AreEqual(5, d.Bullets);
            Assert.IsTrue(e.IsReady && f.IsReady && r.IsReady);

            // Once heavy cooldown finishes, toggle switch back to Revolver succeeds.
            Run(sim, 0.45);
            Assert.AreEqual(0f, d.KnifeAttackCooldown, 1e-4f);
            Assert.IsTrue(sim.Apply(billy, Order.WeaponSwitch(0)), "Switching to Revolver must succeed once heavy knife CD ends.");
            Assert.IsFalse(d.KnifeEquipped);
        }

        [Test]
        public void Red1_Q_IsWeakLevelZero_BlockedByLevel1Shield_LosesToLevel1Dash_AndScalesWithLevelBonus()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = BillyQ.Of(billy);
            var w = BillyW.Of(billy);

            Assert.AreEqual(1, q.EffectiveCombatLevel(billy));
            Assert.IsTrue(q.HasCombatLevelFor(billy));

            UnlockRed1(sim, billy);
            Assert.AreEqual(0, q.EffectiveCombatLevel(billy), "FPS Q must be weak combat LVL 0.");
            Assert.IsTrue(q.HasCombatLevelFor(billy), "FPS Q must display its LVL 0 combat badge.");
            Assert.AreEqual(1, w.EffectiveCombatLevel(billy), "FPS W must keep its LVL 1.");
            Assert.IsTrue(w.HasCombatLevelFor(billy));

            // 1. Frontal LVL 1 shield blocks LVL 0 FPS Q (0 damage dealt, shield stays intact).
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            var shield = sim.ApplyDefense(enemy, enemy, level: 1, duration: 2f, angle: 180f, ParryKind.None);
            Assert.IsNotNull(shield);
            float hpBefore = enemy.Health;
            float torsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, Vector2.Distance(billy.Position, enemy.Position));
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, enemy.Position, torsoPitch)));
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(0, sim.Projectiles[0].Params.Level);
            Assert.IsTrue(sim.Projectiles[0].Params.CollideWithAttacks, "LVL 0 FPS Q projectile must participate in blocks and clashes.");
            Run(sim, 0.25);

            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "LVL 0 FPS Q must be blocked by frontal LVL 1 defense.");
            bool shieldStillPresent = false;
            for (int i = 0; i < enemy.Modifiers.Count; i++)
                if (enemy.Modifiers[i] == shield) { shieldStillPresent = true; break; }
            Assert.IsTrue(shieldStillPresent, "LVL 0 FPS Q must not pierce LVL 1 defense.");

            // 2. Loses clash against incoming LVL 1 enemy dash (dash continues uninterrupted, 0 damage to dasher).
            Run(sim, 0.35);
            enemy.Position = new Vector2(500f, 0f);
            var dashParams = new DashParams
            {
                Duration = 0.5f,
                HitRadius = 90f,
                CollisionRadius = 90f,
                Level = 1,
                NoUnitHits = true,
            };
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(50f, 0f), 1200f, dashParams);
            Assert.IsNotNull(enemy.Dash);

            float dashPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, Vector2.Distance(billy.Position, enemy.Position));
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, enemy.Position, dashPitch)));
            Run(sim, 0.15);

            Assert.IsNotNull(enemy.Dash, "Enemy LVL 1 dash must defeat LVL 0 FPS Q without being cancelled.");
            Assert.AreEqual(hpBefore, enemy.Health, 1e-3f, "LVL 0 FPS Q losing clash must not damage LVL 1 dasher.");

            // 3. Clashes equally against a LVL 0 dash (Vespa Q style ClashesAtZeroLevel).
            Run(sim, 0.50);
            enemy.Position = new Vector2(500f, 0f);
            var zeroDashParams = new DashParams
            {
                Duration = 0.5f,
                HitRadius = 90f,
                CollisionRadius = 90f,
                Level = 0,
                ClashesAtZeroLevel = true,
                NoUnitHits = true,
            };
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(50f, 0f), 1200f, zeroDashParams);
            int clashBefore = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AttackClash) clashBefore++;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, enemy.Position, dashPitch)));
            Run(sim, 0.15);
            int clashAfter = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.AttackClash) clashAfter++;
            Assert.Greater(clashAfter, clashBefore, "LVL 0 FPS Q must clash equally with LVL 0 dashes.");
            Assert.IsNull(enemy.Dash, "Equal LVL 0 clash must cancel the enemy LVL 0 dash.");

            // 4. +1 LVL Master blessing boosts weak LVL 0 FPS Q to LVL 1 (and W to LVL 2).
            var ilya = sim.SpawnMaster(billy, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            var bless = IlyasvielBlessing.Of(ilya);
            Assert.IsNotNull(bless);
            int blessIdx = -1;
            for (int i = 0; i < ilya.Abilities.Count; i++)
                if (ilya.Abilities[i] == bless) { blessIdx = i; break; }
            Assert.IsTrue(sim.Apply(billy, Order.Cast(blessIdx, Vector2.Zero).WithMaster(true)));
            Run(sim, bless.CastTime + 0.05);
            Assert.AreEqual(1, q.EffectiveCombatLevel(billy), "+1 LVL buff must boost weak LVL 0 FPS Q to LVL 1.");
            Assert.AreEqual(2, w.EffectiveCombatLevel(billy), "FPS W still receives +1 LVL.");
        }
    }
}
