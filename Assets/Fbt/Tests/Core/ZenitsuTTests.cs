using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuTTests
    {
        Simulation sim;
        Unit caster;
        ZenitsuT T => ZenitsuT.Of(caster);
        static readonly Vector2 East = new Vector2(3000f, 0f);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            caster = sim.Spawn(0, Vector2.Zero, 10000f, 350f, Loadouts.Zenitsu);
        }

        Unit Enemy(float x, float y = 0f) => sim.Spawn(1, new Vector2(x, y), 10000f, 350f, Loadouts.Zenitsu);
        static void Position(Unit unit, Vector2 at) => typeof(Unit).GetProperty(nameof(Unit.Position)).SetValue(unit, at);
        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Start(Unit target, double charge)
        {
            // Reserve avoids pulses changing the health assertions for the released attack.
            typeof(ZenitsuD).GetMethod("AddCharge", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ZenitsuD.Of(caster), new object[] { (float)charge });
            Assert.IsTrue(sim.Apply(caster, Order.CastOn(8, target.Id, target.Position)));
            if (caster.Casting != null) Assert.IsTrue(sim.Apply(caster, Order.Cast(8, -East)));
        }
        void Until(ThunderDanceStage stage)
        {
            for (int i = Ticks(8); i > 0 && T.Stage != stage; i--) sim.Step();
            Assert.AreEqual(stage, T.Stage);
        }

        [Test]
        public void UnitTargetValidation_AndReleaseRetainsCapturedTarget()
        {
            var target = Enemy(1200f); var ally = sim.Spawn(0, East, 2000f, 350f);
            Assert.IsFalse(sim.Apply(caster, Order.Cast(8, East)));
            Assert.IsFalse(sim.Apply(caster, Order.CastOn(8, ally.Id, East)));
            Position(target, new Vector2(T.CastRange + 1f, 0f));
            Assert.IsTrue(sim.Apply(caster, Order.CastOn(8, target.Id, East)));
            Assert.IsNull(caster.Casting);
            Assert.IsTrue(caster.HasPendingCast);
            Assert.IsNotNull(caster.MoveTarget);
            Assert.IsTrue(sim.Apply(caster, Order.Stop()));
            Assert.IsFalse(caster.HasPendingCast);
            Position(target, new Vector2(1200f, 0f));
            Assert.IsTrue(sim.Apply(caster, Order.CastOn(8, target.Id, East)));
            Run(0.5);
            Position(target, new Vector2(200f, 0f));
            Assert.IsTrue(sim.Apply(caster, Order.Cast(8, -East)));
            Assert.AreEqual(target.Id, T.TargetId);
            Assert.AreEqual(ThunderDanceStage.Passes, T.Stage);
            Assert.AreEqual(8, Loadouts.Slots(Loadouts.Zenitsu)[6]);
        }

        [TestCase(0d, 4, 1, 31.2609375f)]
        [TestCase(3d, 6, 1, 31.2609375f)]
        [TestCase(6d, 8, 2, 41.68125f)]
        public void CloseSeries_HitsPrimaryAndCollateralOnceEveryPass(double charge, int passes, int level, float hit)
        {
            if (charge >= 6d) { sim.AddTalentCurrency(caster, TalentTier.Yellow, 1); Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm)); }
            var target = Enemy(300f); var other = Enemy(300f, 10f);
            Start(target, charge);
            Assert.AreEqual(10000f - hit, target.Health, 0.01f);
            Assert.AreEqual(level, caster.Dash.Params.Level);
            Assert.IsFalse(caster.IsDirectOnly);
            float expectedSpeed = (800f + ((4 + MathF.Floor(8f * (float)charge / 6f)) - 1)
                * 1000f * (1f + MathF.Sin(MathF.PI / 24f))) / (0.75f + 0.45f * (float)charge / 6f) / 2f;
            Assert.AreEqual(expectedSpeed, caster.Dash.Speed, 0.01f);
            Until(charge >= 3d ? ThunderDanceStage.CloseWindup : ThunderDanceStage.None);
            Assert.AreEqual(10000f - hit * (passes + 1), target.Health, 0.03f);
            Assert.AreEqual(10000f - hit * passes, other.Health, 0.03f);
            Assert.IsFalse(other.IsStunned);
            Assert.IsFalse(ZenitsuD.Of(caster).HasMark(target.Id));
            Assert.IsFalse(ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, caster));
        }

        [TestCase(3d, 2000f, 62.521875f)]
        [TestCase(6d, 3000f, 83.3625f)]
        public void ChargedClose_HoldsThenUsesFixedFinisherDamageAndD(double charge, float speed, float damage)
        {
            if (charge >= 6d) { sim.AddTalentCurrency(caster, TalentTier.Yellow, 1); Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm)); }
            var target = Enemy(300f);
            Start(target, charge); Until(ThunderDanceStage.CloseWindup);
            float before = target.Health;
            var from = caster.Position;
            Assert.IsFalse(sim.Apply(caster, Order.Move(East)));
            Run(0.6);
            Assert.AreEqual(ThunderDanceStage.CloseWindup, T.Stage);
            Until(ThunderDanceStage.Final);
            Assert.AreEqual(speed, caster.Dash.Speed, 0.02f);
            Assert.AreEqual(T.FinalRange, Vector2.Distance(from, caster.Dash.Destination), 0.02f);
            Until(ThunderDanceStage.None);
            Assert.AreEqual(before - damage, target.Health, 0.03f);
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            Run(0.6);
            Assert.AreEqual(before - damage - 64.125f, target.Health, 0.03f);
        }

        [TestCase(299f, false)]
        [TestCase(300f, true)]
        public void CloseSeries_BreaksAtExactHorizontalDisplacement(float displacement, bool breaks)
        {
            var target = Enemy(300f); Start(target, 3d);
            Position(target, new Vector2(300f, displacement)); sim.Step();
            Assert.AreEqual(breaks ? ThunderDanceStage.None : ThunderDanceStage.Passes, T.Stage);
            if (breaks) { Assert.IsNull(caster.Dash); Run(2); Assert.IsFalse(T.Sequencing); }
        }

        [TestCase(0d, 1000f, 31.2609375f)]
        [TestCase(3d, 2000f, 78.15234375f)]
        [TestCase(6d, 3000f, 166.725f)]
        public void DistantInReach_SkipsApproach_HitsAllAndTravelsFullRange(double charge, float speed, float damage)
        {
            if (charge >= 6d) { sim.AddTalentCurrency(caster, TalentTier.Yellow, 1); Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm)); }
            var target = Enemy(700f); var other = Enemy(1000f);
            Start(target, charge);
            Assert.AreEqual(ThunderDanceStage.Final, T.Stage);
            Assert.AreEqual(speed, caster.Dash.Speed, 0.01f);
            Assert.IsFalse(caster.IsDirectOnly);
            Until(ThunderDanceStage.None);
            Assert.AreEqual(new Vector2(1200f, 0f), caster.Position);
            Assert.AreEqual(10000f - damage, target.Health, 0.02f);
            Assert.AreEqual(target.Health, other.Health);
            Assert.AreEqual(charge >= 3d, ZenitsuD.Of(caster).Finishing);
        }

        [Test]
        public void LongApproach_IsHarmless_ReaimsAtWindupStart_ThenLocksThroughHalfSecondWindup()
        {
            var target = Enemy(2500f); var other = Enemy(1000f, 420f);
            Start(target, 3d);
            Assert.AreEqual(ThunderDanceStage.Approach, T.Stage);
            Assert.IsTrue(caster.Dash.Params.NoUnitHits);
            // Enemy walks laterally during the zigzag approach: DistantWindup re-aims toward their live position.
            Position(target, new Vector2(2500f, 400f));
            Until(ThunderDanceStage.DistantWindup);
            var windupPos = caster.Position;
            Assert.AreEqual(2250f, windupPos.X, 0.02f);
            Assert.AreEqual(0f, windupPos.Y, 0.02f);
            Assert.AreEqual(10000f, other.Health);
            Assert.AreEqual(10000f, target.Health);
            var aimedAtWindup = Vector2.Normalize(new Vector2(2500f, 400f) - windupPos);
            Assert.Greater(Vector2.Dot(Vector2.Normalize(caster.Facing), aimedAtWindup), 0.99f,
                "Entering DistantWindup must re-aim toward visible target's live position.");
            // Enemy then blinks away during the 0.5s windup: Final dash stays locked to windup aim.
            Position(target, new Vector2(2400f, -600f));
            Run(0.4); Assert.AreEqual(ThunderDanceStage.DistantWindup, T.Stage);
            Until(ThunderDanceStage.Final);
            var dashDir = Vector2.Normalize(caster.Dash.Destination - windupPos);
            Assert.Greater(Vector2.Dot(dashDir, aimedAtWindup), 0.99f,
                "Zenitsu T Final must not follow a target displaced during the 0.5s windup.");
            Assert.AreEqual(T.FinalRange, Vector2.Distance(windupPos, caster.Dash.Destination), 0.5f);
            Until(ThunderDanceStage.None);
            Assert.AreEqual(10000f, target.Health, 0.02f, "Enemy who blinked off the windup line must not be hit.");
        }

        [Test]
        public void CloseWindup_DoesNotFollowEnemyWhoTeleportsAway()
        {
            var target = Enemy(300f);
            Start(target, 3d);
            Until(ThunderDanceStage.CloseWindup);
            float hpBefore = target.Health;
            var expectedFacing = Vector2.Normalize(new Vector2(300f, 0f) - caster.Position);

            Position(target, new Vector2(2500f, 1200f));
            Until(ThunderDanceStage.Final);
            var dashDir = Vector2.Normalize(caster.Dash.Destination - caster.Position);
            Assert.Greater(Vector2.Dot(dashDir, expectedFacing), 0.99f, "Close T Final must dash through locked center, not follow teleported enemy.");
            Until(ThunderDanceStage.None);
            Assert.AreEqual(hpBefore, target.Health, 0.02f, "Teleported enemy must take no Close T Final damage.");
        }

        [Test]
        public void TargetEscapesBeforeFinal_NoGuaranteedHit()
        {
            var target = Enemy(2500f); Start(target, 3d); Until(ThunderDanceStage.DistantWindup);
            Position(target, new Vector2(5000f, 0f));
            Until(ThunderDanceStage.None);
            Assert.AreEqual(10000f, target.Health);
            Assert.IsFalse(ZenitsuD.Of(caster).Finishing);
        }

        [Test]
        public void ChargePulses_StartAtThree_OverlapStuns_AndEndWithCharge()
        {
            var target = Enemy(200f); var outside = Enemy(257f);
            sim.Apply(caster, Order.CastOn(8, target.Id, target.Position));
            Run(2.9); Assert.AreEqual(10000f, target.Health);
            Run(0.1); Assert.AreEqual(9989.5796875f, target.Health, 0.02f); Assert.IsFalse(target.IsStunned);
            Assert.AreEqual(10000f, outside.Health);
            Run(0.25); Assert.AreEqual(9979.159375f, target.Health, 0.02f); Assert.IsFalse(target.IsStunned);
            Assert.GreaterOrEqual(T.LastPulseTick, 0);
            sim.Apply(caster, Order.Cast(8, -East));
            Position(target, new Vector2(3000f, 0f)); Run(0.1);
            Assert.AreEqual(9979.159375f - 31.2609375f, target.Health, 0.02f); // Only the close opening preceded the escape.
        }

        [Test]
        public void ChargeInterruption_RefundsStoredAndHeldCharge_WithoutCooldown()
        {
            var target = Enemy(1000f);
            sim.Apply(caster, Order.Cast(1, East)); Run(0.4);
            sim.Apply(caster, Order.CastOn(8, target.Id, target.Position));
            float remainingAtStart = caster.CastRemaining;
            Assert.AreEqual(3f - ZenitsuD.BasePassiveChargePerSecond * 0.4f, remainingAtStart, 0.01f);
            Run(0.5); sim.ApplyModifier<StunModifier>(caster, target, 0.1f); sim.Step();
            Assert.IsNull(caster.Casting);
            Assert.AreEqual(3.5f + ZenitsuD.BasePassiveChargePerSecond * (0.4f + 0.5f + Simulation.TickDt), ZenitsuD.Of(caster).StoredCharge, 0.02f);
            Assert.AreEqual(0f, T.CooldownRemaining, 0.02f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WindupCancelsOnStunOrForcedMotion(bool force)
        {
            var target = Enemy(300f); Start(target, 3d); Until(ThunderDanceStage.CloseWindup);
            if (force) sim.ApplyKnockback(caster, target, Vector2.UnitY, 100f, 0.1f);
            else sim.ApplyModifier<StunModifier>(caster, target, Simulation.TickDt / 4f);
            Assert.AreEqual(ThunderDanceStage.None, T.Stage);
            Assert.AreEqual(0f, caster.LockRemaining); Run(1); Assert.IsNull(caster.Dash);
        }

        [Test]
        public void DeadPrimaryCancelsPasses_ButFinalStillHitsLaterCollateral()
        {
            var target = Enemy(300f); Start(target, 3d); Until(ThunderDanceStage.Final);
            var other = Enemy(300f);
            sim.ApplyDamage(caster, target, 20000f);
            Until(ThunderDanceStage.None);
            Assert.AreEqual(9937.478125f, other.Health, 0.02f);
        }

        static byte[] Snapshot(Simulation world)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) world.WriteState(w);
            return stream.ToArray();
        }
        static Simulation Restore(byte[] bytes, bool authority)
        {
            var world = new Simulation(authority);
            using (var reader = new BinaryReader(new MemoryStream(bytes))) world.ReadState(reader);
            return world;
        }

        [TestCase(300f)]
        [TestCase(2500f)]
        public void SnapshotEveryStage_ResumesIdenticalDamageAndRoute(float distance)
        {
            var target = Enemy(distance); Start(target, 3d);
            for (int i = 0; i < Ticks(7) && (T.Sequencing || ZenitsuD.Of(caster).Finishing); i++)
            {
                var resumed = Restore(Snapshot(sim), true);
                sim.Step(); resumed.Step();
                var other = resumed.GetUnit(caster.Id);
                Assert.Less(Vector2.Distance(caster.Position, other.Position), 0.002f);
                Assert.AreEqual(target.Health, resumed.GetUnit(target.Id).Health, 0.001f);
                Assert.AreEqual(T.Stage, ZenitsuT.Of(other).Stage);
            }
            Assert.IsFalse(T.Sequencing);
        }

        [Test]
        public void MirrorPredictsPulsesAndMovement_WithoutApplyingDamageOrStun()
        {
            var target = Enemy(200f);
            sim.Apply(caster, Order.CastOn(8, target.Id, target.Position)); Run(2.9);
            var mirror = Restore(Snapshot(sim), false); var own = mirror.GetUnit(caster.Id);
            for (int i = Ticks(0.4); i > 0; i--) mirror.Step();
            Assert.AreEqual(10000f, mirror.GetUnit(target.Id).Health);
            Assert.IsFalse(mirror.GetUnit(target.Id).IsStunned);
            mirror.Apply(own, Order.Cast(8, East));
            for (int i = Ticks(0.5); i > 0; i--) mirror.Step();
            Assert.AreEqual(10000f, mirror.GetUnit(target.Id).Health);
            Assert.Greater(own.Position.Length(), 100f);
        }

        [Test]
        public void DelayedLossyLink_ReconcilesTheWholeCloseSequence()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(300f, 0f));
            link.DropInput = t => t % 11 == 0; link.DropChunk = (t, i) => t % 13 == 0;
            for (int i = 0; i < Ticks(9); i++)
                link.Tick(i == Ticks(0.5) ? Order.CastOn(8, link.ServerRemote.Id, link.ServerRemote.Position)
                    : i == Ticks(3.5) ? Order.Cast(8, East) : Order.None);
            Assert.Greater(link.SnapshotsApplied, 20);
            Assert.Less(Vector2.Distance(link.ServerUnit.Position, link.Client.OwnUnit.Position), 0.1f);
            Assert.AreEqual(ZenitsuT.Of(link.ServerUnit).Stage, ZenitsuT.Of(link.Client.OwnUnit).Stage);
            Assert.Less(link.ServerRemote.Health, 1000f);
        }

        // Defenses, lost targets and malformed sequence state are independent release cases.
        [Test]
        public void ParriedPasses_KeepTheirReflectedRouteAfterTargetLoss_AndNeverPrepareFinal()
        {
            var target = Enemy(300f);
            var ally = sim.Spawn(0, new Vector2(0f, 0f), 10000f, 350f);
            sim.ApplyDefense(target, target, 2, 3f, 360f, ParryKind.Reflect);
            Start(target, 3d);
            for (int i = Ticks(1); i > 0 && caster.Dash?.Parried != true; i--) sim.Step();
            Assert.IsTrue(caster.Dash?.Parried);
            sim.ApplyDamage(caster, target, 20000f);
            sim.Step(); Assert.AreEqual(ThunderDanceStage.Passes, T.Stage);
            Until(ThunderDanceStage.None);
            Assert.Less(ally.Health, 10000f);
            Assert.IsFalse(ZenitsuD.Of(caster).Finishing);
        }

        [Test]
        public void DirectOnlyPrimary_IgnoresOpeningAndPasses_ButAcceptsDirectFinal()
        {
            var target = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 350f, Loadouts.Ikki);
            int bookIdx = -1;
            for (int i = 0; i < target.Abilities.Count; i++) if (target.Abilities[i] is IkkiR) { bookIdx = i; break; }
            Assert.IsTrue(sim.Apply(target, Order.Cast(bookIdx, East)));
            Assert.IsTrue(sim.Apply(target, Order.Cast(1, East)));
            Assert.IsTrue(target.IsDirectOnly);
            // Slow the protected dash before charging so target stays in Book W IsDirectOnly during T.
            target.TimeScale = 0f;
            Start(target, 3d);
            Assert.AreEqual(10000f, target.Health);
            Until(ThunderDanceStage.CloseWindup);
            Assert.AreEqual(10000f, target.Health);
            Until(ThunderDanceStage.Final);
            Until(ThunderDanceStage.None);
            Assert.Less(target.Health, 10000f);
        }

        [Test]
        public void LethalOpening_DoesNotLaunchPasses_AndDeadCasterLeavesNoLock()
        {
            var target = sim.Spawn(1, new Vector2(300f, 0f), 20f, 350f);
            Start(target, 0d);
            Assert.IsFalse(target.IsAlive); Assert.IsNull(caster.Dash); Assert.IsFalse(T.Sequencing);
            sim.Wtf = true; target = Enemy(300f); Start(target, 3d); Until(ThunderDanceStage.CloseWindup);
            sim.ApplyDamage(target, caster, 20000f);
            Assert.IsFalse(T.Sequencing); Assert.AreEqual(0f, caster.LockRemaining);
        }

        [Test]
        public void InvalidStageOrNonfiniteTimer_IsRejectedAtSnapshotBoundary()
        {
            var target = Enemy(300f); Start(target, 3d);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            byte[] state;
            using (var stream = new MemoryStream())
            {
                typeof(ZenitsuT).GetMethod("Write", flags).Invoke(T, new object[] { new BinaryWriter(stream) });
                state = stream.ToArray();
            }
            var badStage = (byte[])state.Clone(); badStage[0] = 255;
            foreach (var bytes in new[] { badStage, state })
            {
                if (bytes == state) Array.Copy(BitConverter.GetBytes(float.NaN), 0, bytes, 1, 4);
                var error = Assert.Throws<TargetInvocationException>(() => typeof(ZenitsuT).GetMethod("Read", flags)
                    .Invoke(T, new object[] { new BinaryReader(new MemoryStream(bytes)), sim, caster }));
                Assert.IsInstanceOf<InvalidDataException>(error.InnerException);
            }
        }

        [Test]
        public void CloseSeries_PassesThroughWallWithoutCancellingOnLineOfSightOcclusion()
        {
            // Sight-blocking wall right behind target (col 20) so Zenitsu's 500u passes fly behind the wall and lose LOS.
            const int w = 40, h = 40;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool border = c == 0 || r == 0 || c == w - 1 || r == h - 1;
                if (border || c == 20)
                {
                    flags[idx] = c == 20 ? MapNavGrid.NavSightBlocked : (byte)0;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
                else
                {
                    flags[idx] = MapNavGrid.NavWalkable;
                    zones[idx] = MapNavGrid.ZoneArena;
                }
            }
            var grid = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);

            sim = new Simulation(isAuthority: true, nav: grid);
            caster = sim.Spawn(0, grid.CellCenter(16, 20), 10000f, 350f, Loadouts.Zenitsu);
            var target = sim.Spawn(1, grid.CellCenter(18, 20), 10000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.IsVisibleToTeam(target, caster.Team));

            Start(target, 3d);
            Assert.AreEqual(ThunderDanceStage.Passes, T.Stage);
            bool sawWallOcclusion = false;
            for (int i = Ticks(4); i > 0 && T.Stage == ThunderDanceStage.Passes; i--)
            {
                sim.Step();
                if (!sim.IsVisibleToTeam(target, caster.Team)) sawWallOcclusion = true;
            }
            Assert.IsTrue(sawWallOcclusion, "Passes should fly behind the sight-blocking wall");
            Assert.AreEqual(ThunderDanceStage.CloseWindup, T.Stage, "Wall LOS break during close passes must not cancel close T");
            Until(ThunderDanceStage.Final);
            Until(ThunderDanceStage.None);
            Assert.Less(target.Health, 9800f);
        }

        [Test]
        public void CloseT_AppliesStrong70PctSlowWithoutStun_AndRoundTripsSnapshot()
        {
            var target = Enemy(300f);
            Start(target, 3d);
            Assert.IsFalse(target.IsStunned, "Close T opening must not stun");
            var slow = ZenitsuCloseTSlowModifier.Of(target);
            Assert.IsNotNull(slow, "Close T must apply ZenitsuCloseTSlowModifier");
            Assert.AreEqual(70f, slow.SlowPercent, 0.01f);
            Assert.AreEqual(350f * 0.3f, target.CurrentMoveSpeed, 0.5f);

            var snap = Snapshot(sim);
            var restored = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(restored));
            var rSlow = ZenitsuCloseTSlowModifier.Of(restored.GetUnit(target.Id));
            Assert.IsNotNull(rSlow);
            Assert.AreEqual(70f, rSlow.SlowPercent, 0.01f);

            Until(ThunderDanceStage.CloseWindup);
            Assert.IsFalse(target.IsStunned, "Close T passes must not stun");
            Assert.IsNotNull(ZenitsuCloseTSlowModifier.Of(target), "Close T passes must refresh 70% slow");
        }
    }
}
