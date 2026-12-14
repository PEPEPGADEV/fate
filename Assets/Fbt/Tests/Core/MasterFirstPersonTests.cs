using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class MasterFirstPersonTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        static void UnlockBillyFirstPerson(Simulation sim, Unit billy)
        {
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w, includeHistory: false);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            sim.ReadState(r);
        }

        [Test]
        public void LenCat_FirstPersonMoveFacing_PreservesLookYaw_RoundTripsSnapshot_AndAttackMovePounces()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            UnlockBillyFirstPerson(sim, billy);
            var len = sim.SpawnMaster(billy, Loadouts.Len);

            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, billy.Position).WithMaster(true)));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);

            // Strafe North (+Y) while looking East (yaw = 0): position moves North, look-yaw stays East.
            float startY = len.Position.Y;
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(len.Position + new Vector2(0f, 300f), 0f).WithMaster(true)));
            Run(sim, 0.25);

            Assert.Greater(len.Position.Y, startY + 40f, "Len cat should strafe North under first-person MoveFacing.");
            Assert.IsTrue(len.MasterDirectFacingMove, "Direct first-person movement flag must remain set while strafing.");
            Assert.Greater(len.Facing.X, 0.99f, "Strafing Len cat must keep look-yaw facing East.");

            // Snapshot & restore into a mirror simulation: MasterDirectFacingMove and look-yaw persist and continue strafing.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            var mirrorLen = mirror.GetUnit(len.Id);
            Assert.IsNotNull(mirrorLen);
            Assert.IsTrue(mirrorLen.MasterDirectFacingMove, "MasterDirectFacingMove must round-trip in snapshots.");
            Assert.Greater(mirrorLen.Facing.X, 0.99f, "Mirror Len cat facing must match snapshot.");

            float mirrorYBefore = mirrorLen.Position.Y;
            Run(mirror, 0.15);
            Assert.Greater(mirrorLen.Position.Y, mirrorYBefore + 20f, "Restored mirror Len cat must continue strafing North.");
            Assert.IsTrue(mirrorLen.MasterDirectFacingMove);
            Assert.Greater(mirrorLen.Facing.X, 0.99f, "Restored mirror Len cat must preserve look-yaw while strafing.");

            // StandFacing stops movement while keeping MasterDirectFacingMove and updating look-yaw.
            var standPos = len.Position;
            Assert.IsTrue(sim.Apply(billy, Order.StandFacing(MathF.PI * 0.5f).WithNoCancel().WithMaster(true)));
            Assert.IsTrue(len.MasterDirectFacingMove);
            Assert.IsNull(len.MoveTarget);
            Assert.Greater(len.Facing.Y, 0.99f);
            Run(sim, 0.05);
            Assert.AreEqual(standPos, len.Position);

            // Plain MOBA Move clears MasterDirectFacingMove and turns toward movement direction (-X).
            Assert.IsTrue(sim.Apply(billy, Order.Move(len.Position + new Vector2(-300f, 0f)).WithMaster(true)));
            Assert.IsFalse(len.MasterDirectFacingMove, "Plain MOBA Move must clear MasterDirectFacingMove.");
            Run(sim, 0.25);
            Assert.Less(len.Facing.X, -0.95f, "Plain MOBA Move must turn Len cat toward -X.");

            // AttackMove triggers LenCatDash pounce cleanly.
            Assert.IsTrue(sim.Apply(billy, Order.AttackMove(len.Position + new Vector2(500f, 0f)).WithMaster(true)));
            Assert.IsNotNull(len.Dash, "AttackMove on active Len cat must trigger LenCatDash pounce.");
            Assert.AreEqual(LenDashStage.CatDash, LenCatDash.Of(len).Stage);
        }

        [Test]
        public void LenCat_WithoutHeroFirstPerson_IgnoresDirectMoveFacing()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var len = sim.SpawnMaster(billy, Loadouts.Len);

            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, billy.Position).WithMaster(true)));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);

            float startY = len.Position.Y;
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(len.Position + new Vector2(0f, 300f), 0f).WithMaster(true)));
            Assert.IsFalse(len.MasterDirectFacingMove, "Without hero first-person mode, MoveFacing must not enable MasterDirectFacingMove.");

            Run(sim, 0.25);
            Assert.Greater(len.Position.Y, startY + 40f, "Len cat should still walk North normally.");
            Assert.Greater(len.Facing.Y, 0.9f, "Normal MOBA Len cat must turn toward its movement direction.");
        }

        [Test]
        public void MasterFirstPersonHooks_ShiroSelfEnemyTargeting_RinAltClose_KiritsuguMasterSnap()
        {
            // 1. Shirou: Stage 7 upgraded IsValidTarget for SelfOrbit, EnemyHoming, Ally Orbit + SelfOrbit cast.
            var shiroSim = new Simulation();
            var shiroBilly = shiroSim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var shiro = shiroSim.SpawnMaster(shiroBilly, Loadouts.Shiro);
            var ally = shiroSim.Spawn(0, new Vector2(0f, 450f), 2000f, 300f, Loadouts.Ikki);
            var enemy = shiroSim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var shiroBarrage = ShiroSwordBarrage.Of(shiro);
            Assert.IsNotNull(shiroBarrage);

            Assert.IsFalse(shiroBarrage.IsValidTarget(shiroSim, shiro, CastTarget.On(shiroBilly)),
                "Unupgraded Stage 1 Shirou must not accept self unit targeting.");
            Assert.IsFalse(shiroBarrage.IsValidTarget(shiroSim, shiro, CastTarget.On(enemy)),
                "Unupgraded Stage 1 Shirou must not accept enemy unit targeting.");

            shiro.MasterMaxMana = 6;
            shiro.MasterMana = 20;
            MasterCore.SpendMana(shiro, 20, wtf: false);
            shiro.MasterUpgraded = true;
            shiro.MasterMana = 6;
            ShiroEvolution.Sync(shiroSim, shiro);
            Assert.IsTrue(ShiroEvolution.HasStage(shiro, 7));

            Assert.IsTrue(shiroBarrage.IsValidTarget(shiroSim, shiro, CastTarget.On(shiroBilly)),
                "Upgraded Stage 7 Shirou must accept self target (Alt self-orbit).");
            Assert.IsTrue(shiroBarrage.IsValidTarget(shiroSim, shiro, CastTarget.On(enemy)),
                "Stage 7 Shirou must accept visible enemy target within range (EnemyHoming).");
            Assert.IsTrue(shiroBarrage.IsValidTarget(shiroSim, shiro, CastTarget.On(ally)),
                "Upgraded Stage 5+ Shirou must accept allied hero target within range (Ally Orbit).");

            Assert.IsTrue(shiroSim.Apply(shiroBilly, Order.CastOn(4, shiroBilly.Id, shiroBilly.Position).WithMaster(true)));
            Assert.AreSame(shiroBarrage, shiro.Casting);
            Assert.AreEqual(ShiroCastMode.SelfOrbit, shiroBarrage.ActiveMode);
            Run(shiroSim, shiroBarrage.CastTime + 0.1);
            Assert.IsNotNull(ShiroSwordOrbitModifier.Of(shiroBilly),
                "Self-targeted Shirou F must grant ShiroSwordOrbitModifier to the owner hero.");

            // 2. Rin: point-targeted Bounded Field clamps aim point within CastRange and deploys crystal cage.
            var rinSim = new Simulation();
            var rinBilly = rinSim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var rin = rinSim.SpawnMaster(rinBilly, Loadouts.Rin);
            var rinField = RinBoundedField.Of(rin);
            Assert.IsNotNull(rinField);

            Assert.AreEqual(rinField.FieldRadius, rinField.AreaHintFor(rin), 1e-4f);
            rin.MasterUpgraded = true;
            Assert.IsTrue(rinSim.Apply(rinBilly, Order.Cast(4, rinBilly.Position + new Vector2(1500f, 0f)).WithMaster(true)));
            Assert.AreSame(rinField, rin.Casting);
            Assert.LessOrEqual(Vector2.Distance(rinBilly.Position, rinField.AimCenter), rinField.CastRange + 1e-2f,
                "Rin F aim center must clamp within CastRange.");
            Run(rinSim, rinField.CastTime + 0.05);
            Assert.IsTrue(rinField.FieldActive && rinField.FieldUpgraded, "Upgraded Rin F must deploy active upgraded Bounded Field.");

            // 3. Kiritsugu: SnapsToLockedEnemyMaster (false base, true upgraded).
            var kiriSim = new Simulation();
            var kiriBilly = kiriSim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var kiri = kiriSim.SpawnMaster(kiriBilly, Loadouts.Kiritsugu);
            var kiriShot = KiritsuguShot.Of(kiri);
            Assert.IsNotNull(kiriShot);

            Assert.IsFalse(kiriShot.SnapsToLockedEnemyMaster(kiri));
            kiri.MasterUpgraded = true;
            Assert.IsTrue(kiriShot.SnapsToLockedEnemyMaster(kiri));
        }
    }
}
