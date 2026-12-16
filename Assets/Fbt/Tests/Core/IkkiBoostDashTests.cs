using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class IkkiBoostDashTests
    {
        Simulation sim;
        Unit ikki, enemy;
        IkkiFF FF => IkkiFF.Of(ikki);
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();
        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 10000f, 300f, Loadouts.Ikki);
            sim.AddTalentCurrency(ikki, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.ShuraMastery));
            enemy = sim.Spawn(1, new Vector2(500f, 0f), 10000f, 300f);
        }
        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Boost() { Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); Run(IkkiF.StanceTime); }
        void Cast(Vector2? point = null) => Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, point ?? new Vector2(2000f, 0f))));
        void EndStrike()
        {
            for (int i = Ticks(5); i > 0 && FF.Stage != BoostDashStage.Hold; i--) sim.Step();
            Assert.AreEqual(BoostDashStage.Hold, FF.Stage);
        }
        static byte[] Snapshot(Simulation world)
        {
            var stream = new MemoryStream(); using (var writer = new BinaryWriter(stream)) world.WriteState(writer);
            return stream.ToArray();
        }
        static void Restore(Simulation world, byte[] bytes) => world.ReadState(new BinaryReader(new MemoryStream(bytes)));

        [Test]
        public void KvAndSwap_UsesItsOwnCooldownInBothPanels_ExpiryRestoresF()
        {
            Assert.AreEqual((25f, 900f, 4200f, 120f, 120f, 3), (FF.Cooldown, FF.Distance, FF.Speed, FF.HitRadius, FF.ForwardRadius, FF.CombatLevel));
            Assert.AreEqual((2.5f, 22.75f, 1f, 35f, 2f), (FF.DamageMultiplier, FF.LostHealthPercent, FF.StunDuration, FF.MissHealthPercent, FF.MissStunDuration));
            Assert.AreEqual(DamageKind.Pure, FF.DamageKind);
            Assert.IsFalse(sim.IssueCast(ikki, FF, CastTarget.None));
            Boost(); Assert.AreSame(FF, sim.ActiveForm(ikki, 4));
            sim.Apply(ikki, Order.Cast(5, Vector2.Zero)); Assert.AreSame(FF, sim.ActiveForm(ikki, 4));
            Run(30f + Simulation.TickDt); Assert.IsInstanceOf<IkkiF>(sim.ActiveForm(ikki, 4));
        }

        [Test]
        public void Strike_DealsPureDamageIgnoringMagicResistance_AndStunsForOneSecond()
        {
            var resistant = sim.Spawn(1, new Vector2(500f, 0f), 10000f, 300f, Loadouts.Ikki);
            IkkiD.Of(resistant).Radius = 0f;
            Assert.AreEqual(0.25f, resistant.MagicResistance, 1e-4f);
            Boost();
            sim.ApplyDamage(resistant, ikki, 1000f);
            Cast();
            for (int i = Ticks(3); i > 0 && !resistant.IsStunned; i--) sim.Step();
            Assert.IsTrue(resistant.IsStunned, "F2 hit must stun target");
            var stun = resistant.Modifiers.OfType<StunModifier>().Single();
            Assert.AreEqual(1f, stun.Remaining, 0.02f, "F2 hit stun duration must be 1 s on impact");
            EndStrike();
            float expected = 80f * 2.5f + 1000f * 0.2275f;
            Assert.AreEqual(10000f - expected, resistant.Health, 0.05f, "F2 must deal full Pure damage ignoring 25% Magic Resistance");
        }

        [Test]
        public void WindupRampsAndCapturesDirection_ThenCutsThroughEachEnemyOnce()
        {
            var second = sim.Spawn(1, new Vector2(800f, 0f), 10000f, 300f);
            var ally = sim.Spawn(0, new Vector2(600f, 0f), 10000f, 300f);
            var behind = sim.Spawn(1, new Vector2(100f, 0f), 10000f, 300f);
            Boost(); sim.ApplyDamage(enemy, ikki, 1000f); Cast();
            Assert.AreEqual(BoostDashStage.Windup, FF.Stage); Assert.IsTrue(ikki.IsDirectOnly);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(-1000f, 0f))), "the soft lock buffers without moving yet");
            Run(0.6); Assert.AreEqual(56.1f, ikki.Position.X, 0.05f);
            Run(0.6); Assert.AreEqual(147.6f, ikki.Position.X, 0.05f);
            Assert.AreEqual(BoostDashStage.Strike, FF.Stage); Assert.IsFalse(ikki.IsDirectOnly);
            Assert.AreEqual(3, ikki.Dash.Params.Level, "F does not raise F-F's plain combat LVL");
            EndStrike();
            Assert.AreEqual(1047.6f, ikki.Position.X, 0.05f);
            Assert.AreEqual(9572.5f, enemy.Health, 0.01f); Assert.AreEqual(enemy.Health, second.Health);
            // The first snapshot after the dash still carries both impact cues.
            CollectionAssert.AreEqual(new[] { enemy.Id, second.Id }, FF.HitTargetIds);
            var mirror = new Simulation(false); Restore(mirror, Snapshot(sim));
            CollectionAssert.AreEqual(FF.HitTargetIds, IkkiFF.Of(mirror.GetUnit(ikki.Id)).HitTargetIds);
            Assert.AreEqual(10000f, ally.Health); Assert.AreEqual(10000f, behind.Health);
            Assert.IsFalse(ikki.IsStunned); Assert.IsNull(CombatBoostModifier.Of(ikki));
            Assert.AreEqual(0.2f, ikki.LockRemaining, 0.001f);
            Run(0.2); Assert.AreEqual(BoostDashStage.None, FF.Stage);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(1500f, 0f))));
        }

        [TestCase(10000f, 6500f)]
        [TestCase(1f, 1f)]
        public void MissCostsCurrentHealthWithoutKilling_StunsAndKeepsShortFrozenHold(float health, float expected)
        {
            sim.IssueMove(enemy, new Vector2(0f, 2000f)); Run(8f);
            Boost(); sim.ApplyDamage(enemy, ikki, ikki.Health - health); Cast(); EndStrike();
            Assert.AreEqual(expected, ikki.Health, 0.01f); Assert.IsTrue(ikki.IsAlive); Assert.IsTrue(ikki.IsStunned);
            Assert.AreEqual(2f, ikki.Modifiers.OfType<StunModifier>().Single().Remaining, 0.001f);
            Assert.IsInstanceOf<IkkiF>(sim.ActiveForm(ikki, 4));
            Run(0.2); Assert.AreEqual(BoostDashStage.None, FF.Stage); Assert.IsTrue(ikki.IsStunned);
            Run(1.8); Assert.IsFalse(ikki.IsStunned);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StunAbortsWithoutMissPenalty_OnlyStrikeSpendsBoost(bool duringStrike)
        {
            Boost(); Cast(); if (duringStrike) Run(1.2);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 0.5f); sim.Step();
            Assert.AreEqual(BoostDashStage.None, FF.Stage); Assert.IsNull(ikki.Dash); Assert.IsFalse(ikki.IsDirectOnly);
            Assert.AreEqual(10000f, ikki.Health); Assert.AreEqual(!duringStrike, CombatBoostModifier.Of(ikki) != null);
            Assert.AreEqual(0f, ikki.LockRemaining);
        }

        [Test]
        public void WindupIgnoresAreaHitsAndD_ButDirectDamageStillWorks_StrikeCanBeSlowed()
        {
            var opponent = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Ikki);
            Simulation.Face(opponent, -Vector2.UnitX, true);
            Boost(); Cast(); sim.Apply(opponent, Order.Cast(0, Vector2.Zero)); Run(0.4);
            Assert.AreEqual(10000f, ikki.Health); Assert.IsFalse(ikki.IsStunned);
            Assert.IsTrue(ikki.Dash.Clock.SlowImmune); Assert.AreEqual(-1, ikki.Dash.Clock.SlowOwnerId);
            Assert.IsTrue(IkkiD.Of(opponent).IsReady);
            Assert.AreEqual(10f, sim.ApplyDamage(opponent, ikki, 10f));
            Run(0.8); Assert.AreEqual(BoostDashStage.Strike, FF.Stage);
            Assert.AreEqual(opponent.Id, ikki.Dash.Clock.SlowOwnerId); Assert.AreEqual(0.15f, ikki.Dash.Clock.Scale, 0.001f);
            float before = ikki.Position.X; sim.Step(); Assert.AreEqual(4200f * Simulation.TickDt * 0.15f, ikki.Position.X - before, 0.01f);
            sim.ApplyDefense(enemy, enemy, 3, 3f, 360f, ParryKind.None);
            EndStrike(); Assert.AreEqual(DashEnd.Blocked, ikki.LastDashEnd);
            Assert.AreEqual(1f, FF.StrikeClockScale, "ending the strike releases D's factor on the rope");
        }

        [Test]
        public void EqualDefenseBlocksAndCountsAsMiss_WithoutBoostedLevelBonus()
        {
            Boost(); Cast(); Run(1.2);
            sim.ApplyDefense(enemy, enemy, 3, 3f, 360f, ParryKind.None);
            EndStrike(); Assert.AreEqual(DashEnd.Blocked, ikki.LastDashEnd);
            Assert.AreEqual(10000f, enemy.Health); Assert.AreEqual(6500f, ikki.Health); Assert.IsFalse(FF.Hit);
            // A blocked contact produces no victim sound.
            Assert.IsEmpty(FF.HitTargetIds);
        }

        [Test]
        public void PiercesLevel2Defense_WithBaseLevel3()
        {
            Boost(); Cast(); Run(1.2);
            sim.ApplyDefense(enemy, enemy, 2, 3f, 360f, ParryKind.None);
            EndStrike();
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.IsTrue(FF.Hit);
            CollectionAssert.AreEqual(new[] { enemy.Id }, FF.HitTargetIds);
            Assert.AreEqual(10000f - 80f * 2.5f, enemy.Health, 0.01f);
            Assert.AreEqual(10000f, ikki.Health, 0.01f);
            Assert.IsFalse(enemy.Modifiers.Any(m => m is DefenseModifier));
            Assert.IsTrue(sim.Events.Any(e => e.Kind == SimEventKind.DefensePierced && e.UnitId == enemy.Id));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AimNormalizesZeroAndExtremePoints_DeathClearsProtectionAndStages(bool extreme)
        {
            Boost(); Simulation.Face(ikki, Vector2.UnitY, true);
            Cast(extreme ? new Vector2(0f, float.MaxValue) : ikki.Position);
            Assert.AreEqual(Vector2.UnitY, FF.Direction); Assert.Greater(ikki.Dash.Destination.Y, 0f);
            sim.ApplyDamage(enemy, ikki, 20000f);
            Assert.AreEqual(BoostDashStage.None, FF.Stage); Assert.IsFalse(ikki.IsDirectOnly); Assert.IsNull(ikki.Dash);
            Assert.IsInstanceOf<IkkiF>(sim.ActiveForm(ikki, 4));
        }

        [TestCase(0.4)]
        [TestCase(1.25)]
        [TestCase(1.5)]
        public void SnapshotRoundTripsWindupStrikeAndHold_RejectsInvalidPhase(double elapsed)
        {
            Boost(); Cast(); Run(elapsed);
            var copy = new Simulation(false); var bytes = Snapshot(sim); Restore(copy, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(copy));
            Assert.AreEqual(FF.Stage, IkkiFF.Of(copy.GetUnit(ikki.Id)).Stage);
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var state = new MemoryStream(); using (var writer = new BinaryWriter(state)) typeof(IkkiFF).GetMethod("Write", flags).Invoke(FF, new object[] { writer });
            var invalid = state.ToArray(); invalid[0] = 255;
            var error = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                typeof(IkkiFF).GetMethod("Read", flags).Invoke(FF, new object[] { new BinaryReader(new MemoryStream(invalid)), sim, ikki }));
            Assert.IsInstanceOf<InvalidDataException>(error.InnerException);
        }

        [Test]
        public void DelayedNetworkReplaysBothStagesAndRestoresF_AfterSpendingBoost()
        {
            var link = new SyncTests.Link(Ticks(0.08), loadout: Loadouts.Ikki, remoteAt: new Vector2(500f, 0f));
            link.Server.AddTalentCurrency(link.ServerUnit, TalentTier.Yellow, 1);
            Assert.IsTrue(link.Server.UnlockTalent(link.ServerUnit, IkkiTalents.ShuraMastery));
            void Idle(double seconds) { for (int i = Ticks(seconds); i > 0; i--) link.Tick(Order.None); }
            Idle(0.25f);
            link.Tick(Order.Cast(4, Vector2.Zero)); Idle(2f);
            link.Tick(Order.Cast(4, new Vector2(2000f, 0f))); Idle(3f);
            Assert.AreEqual(BoostDashStage.None, IkkiFF.Of(link.ServerUnit).Stage);
            Assert.AreEqual(1, IkkiFF.Of(link.ServerUnit).StrikeEvent);
            Assert.AreEqual(1, IkkiFF.Of(link.Client.World.GetUnit(0)).StrikeEvent);
            Assert.IsInstanceOf<IkkiF>(link.Client.World.ActiveForm(link.Client.World.GetUnit(0), 4));
            Assert.AreEqual(link.ServerUnit.Position.X, link.Client.World.GetUnit(0).Position.X, 0.01f);
            Assert.Less(link.ServerRemote.Health, link.ServerRemote.MaxHealth);
        }

        [Test]
        public void SoftLockKeepsNewestTwoOrders_AcrossSnapshotAndSuccessfulHold()
        {
            Boost(); Cast(); Run(0.4);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(-1000f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(1600f, 0f))));
            var copy = new Simulation(false); var bytes = Snapshot(sim); Restore(copy, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(copy));
            EndStrike(); Run(0.2);
            Assert.IsInstanceOf<IkkiQ>(ikki.Casting);
            Run(0.6); Assert.AreEqual(new Vector2(1600f, 0f), ikki.MoveTarget.Value);
        }

        [Test]
        public void LowHpAtCast_PassesThroughObstacles_WhileAboveHalfHpStopsAtWall()
        {
            // 32x10 grid (64u cells = 2048x640): solid building obstacle at cols 8..9 (x = 512..640), rows 2..7 (same arena component).
            int w = 32, h = 10;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool wall = (c == 8 || c == 9) && r >= 2 && r <= 7;
                flags[idx] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            var navSim = new Simulation(nav: nav);

            Unit SpawnIkkiAt(float x, float y)
            {
                var u = navSim.Spawn(0, new Vector2(x, y), 10000f, 300f, Loadouts.Ikki);
                navSim.AddTalentCurrency(u, TalentTier.Yellow, 1);
                Assert.IsTrue(navSim.UnlockTalent(u, IkkiTalents.ShuraMastery));
                return u;
            }

            // 1. Cast above 50% HP (51%) -> stops before the wall at x = 512.
            var highHp = SpawnIkkiAt(250f, 320f);
            var target = navSim.Spawn(1, new Vector2(850f, 320f), 10000f, 300f);
            Assert.IsTrue(navSim.Apply(highHp, Order.Cast(4, Vector2.Zero)));
            for (int i = Ticks(IkkiF.StanceTime); i > 0; i--) navSim.Step();
            highHp.Health = highHp.MaxHealth * 0.51f;
            Assert.IsTrue(navSim.Apply(highHp, Order.Cast(4, target.Position)));
            var highFf = IkkiFF.Of(highHp);
            Assert.IsFalse(highFf.PassThroughTerrain);
            Assert.AreEqual(25f, highFf.CooldownRemaining, 0.05f);
            for (int i = Ticks(IkkiFF.WindupDuration + 0.6); i > 0 && highFf.Stage != BoostDashStage.Hold; i--) navSim.Step();
            Assert.Less(highHp.Position.X, 512f, "F-F cast above 50% HP must stop at solid obstacles");
            Assert.AreEqual(target.MaxHealth, target.Health, 1e-3f);

            // 2. Cast at <= 50% HP (exact 50%) -> passes through the wall (even if healed during windup!) and hits enemy behind it.
            var lowHp = SpawnIkkiAt(250f, 320f);
            Assert.IsTrue(navSim.Apply(lowHp, Order.Cast(4, Vector2.Zero)));
            for (int i = Ticks(IkkiF.StanceTime); i > 0; i--) navSim.Step();
            lowHp.Health = lowHp.MaxHealth * 0.50f;
            Assert.IsTrue(navSim.Apply(lowHp, Order.Cast(4, target.Position)));
            var lowFf = IkkiFF.Of(lowHp);
            Assert.IsTrue(lowFf.PassThroughTerrain, "F-F cast at <= 50% HP must enable terrain pass-through");

            // Snapshot round-trip preserves PassThroughTerrain during Windup.
            var snapCopy = new Simulation(isAuthority: false, nav: nav);
            Restore(snapCopy, Snapshot(navSim));
            Assert.IsTrue(IkkiFF.Of(snapCopy.GetUnit(lowHp.Id)).PassThroughTerrain);

            // Heal back to full HP mid-windup -> cast-time condition still grants pass-through on Strike.
            lowHp.Health = lowHp.MaxHealth;
            for (int i = Ticks(IkkiFF.WindupDuration + 0.6); i > 0 && lowFf.Stage != BoostDashStage.Hold; i--) navSim.Step();
            Assert.Greater(lowHp.Position.X, 640f, "F-F cast at <= 50% HP must pass cleanly through solid obstacles");
            Assert.IsTrue(nav.IsTraversable(lowHp.Position.X, lowHp.Position.Y));
            Assert.Less(target.Health, target.MaxHealth, "F-F passing through wall must strike enemy behind it");
        }

        [Test]
        public void PathInitializerWalksReversedPairsAndPingPongs_AndSavesOffsets()
        {
            var s = Particle(@"m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 5 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateSequentialPathV2"" m_flNumToAssign = 4 m_bCPPairs = true m_bLoop = false m_bSaveOffset = true
                    m_PathParams = { m_nStartControlPointNumber = 3 m_nEndControlPointNumber = 0 } } ]");
            for (int cp = 0; cp < 4; cp++) s.SetControlPoint(cp, ControlPoint.At(new Vector3(cp * 10f, 0f, 0f)));
            s.Step(Simulation.TickDt);
            CollectionAssert.AreEqual(new[] { 30f, 20f, 10f, 0f, 10f }, s.Particles.Vectors(Field.Position).Take(5).Select(p => p.X).ToArray());
            Assert.AreEqual(new Vector3(1f, 1f, 0f), s.Particles.Vectors(Field.HitboxOffsetPosition)[3]);
        }

        [Test]
        public void PositionWarpUsesLocalFrameCountRampRadiusAndPreviousScale()
        {
            var s = Particle(@"m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" }
                    { _class = ""C_INIT_PositionOffset"" m_OffsetMin = [2,0,0] m_OffsetMax = [2,0,0] m_bLocalCoords = true }
                    { _class = ""C_INIT_PositionWarp"" m_vecWarpMin = [1,1,1] m_vecWarpMax = [3,3,3]
                      m_nScaleControlPointNumber = 5 m_nRadiusComponent = 0 m_flWarpTime = 2 m_bUseCount = true m_flPrevPosScale = 0.5 } ]");
            var cp = ControlPoint.At(new Vector3(10f, 20f, 0f)); cp.Forward = Vector3.UnitY; cp.Left = -Vector3.UnitX;
            s.SetControlPoint(0, cp); s.Step(Simulation.TickDt);
            Assert.AreEqual(Vector3.One, s.ControlPoint(5).Position, "unset scale CP defaults to identity");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(new Vector3(10f, 20f + 2f * (i + 1), 0f), s.Particles.Vectors(Field.Position)[i]);
                Assert.AreEqual(new Vector3(10f, 20f + i + 1, 0f), s.Particles.Vectors(Field.PositionPrevious)[i]);
                Assert.AreEqual(5f * (i + 1), s.Particles.Floats(Field.Radius)[i]);
            }
        }

        static Fbt.Vfx.ParticleSystem Particle(string body) => new Fbt.Vfx.ParticleSystem(
            new ParticleSystemDefinition("test.vpcf", "{ _class = \"CParticleSystemDefinition\" m_nBehaviorVersion = 12 " + body + " }", null), 1);

        [Test]
        public void FfParticleClosureHasNoUnsupportedFunctionsOrUnreadFields_AndSpansTheRoute()
        {
            KvAudit.Enabled = true;
            try
            {
                var loaded = new Dictionary<string, ParticleSystemDefinition>();
                ParticleSystemDefinition Load(string path)
                {
                    if (loaded.TryGetValue(path, out var old)) return old;
                    var def = new ParticleSystemDefinition(path, File.ReadAllText("Assets/Art/Vfx/Resources/vfx/" + path + ".txt"), Load);
                    loaded[path] = def; Assert.IsEmpty(def.Unsupported, path);
                    foreach (string list in ParticleSystemDefinition.FunctionLists)
                    foreach (var item in new Kv(def.Source).List(list).OfType<Dictionary<string, object>>())
                        if (!new Kv(item).Bool("m_bDisableOperator")) Assert.IsEmpty(KvAudit.Unread(item), path + ": " + new Kv(item).Str("_class"));
                    return def;
                }
                Load("particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf");
                var rope = new Fbt.Vfx.ParticleSystem(Load("particles/main/heroes/ikki/ikki_f/ikki_f_rope.vpcf"), 1);
                rope.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 128f)));
                rope.SetControlPoint(3, ControlPoint.At(new Vector3(1000f, 0f, 128f)));
                rope.Step(Simulation.TickDt);
                Assert.Greater(rope.Particles.Count, 0); var positions = rope.Particles.Vectors(Field.Position).Take(rope.Particles.Count).ToArray();
                Assert.Greater(positions.Max(p => p.X) - positions.Min(p => p.X), 850f);
                Assert.AreEqual(5, loaded.Count, "disabled child branches are excluded");
            }
            finally { KvAudit.Enabled = false; }
        }

        [Test]
        public void Wc3BeamAndHitAssetsParseAndAnimateCleanly()
        {
            const string root = "Assets/Art/VfxWc3/Resources/wc3/";
            Assert.IsTrue(File.Exists(root + "zhanji-blue.png"));
            var cam = Wc3MdxTests.DefaultCam;
            Wc3Vertex[] verts = null;
            var draws = new List<Wc3DrawCommand>();
            foreach (var (path, scale) in new[] { ("war3mapimported/zhanji-blue-shu.mdx", 0.75f), ("war3mapimported/zhanji-bluex-shu.mdx", 3.25f) })
            {
                string bytesPath = root + MdxPath.StripExtension(path) + ".mdx.bytes";
                Assert.IsTrue(File.Exists(bytesPath), bytesPath);
                var def = MdxDefinition.Parse(path, File.ReadAllBytes(bytesPath));
                Assert.IsEmpty(def.UnsupportedChunks, path);
                var inst = new MdxInstance(def, 1) { UnitScale = 0.65f, Scale = scale };
                inst.Step(0.2f);
                int vCount = 0; draws.Clear();
                inst.Fill(in cam, 1f, ref verts, ref vCount, draws);
                Assert.Greater(vCount, 0, path);
                Assert.AreEqual(MdxFilterMode.Additive, draws[0].FilterMode, path);
                Assert.Greater(inst.BoundsMax.X - inst.BoundsMin.X, 1500f, path);
                for (int i = 0; i < 60 && !inst.IsFinished; i++) inst.Step(Simulation.TickDt);
                Assert.IsTrue(inst.IsFinished, path);
            }
            foreach (var (path, scale) in new[]
            {
                ("war3mapimported/qqqqq.mdx", 1f),
                ("war3mapimported/bloodex2.mdx", 2f),
                ("war3mapimported/kuriyamaq.mdx", 1f),
            })
            {
                string bytesPath = root + MdxPath.StripExtension(path) + ".mdx.bytes";
                Assert.IsTrue(File.Exists(bytesPath), bytesPath);
                var def = MdxDefinition.Parse(path, File.ReadAllBytes(bytesPath));
                Assert.IsEmpty(def.UnsupportedChunks, path);
                var inst = new MdxInstance(def, 1) { UnitScale = 0.65f, Scale = scale };
                for (int i = 0; i < 10; i++) inst.Step(Simulation.TickDt);
                int vCount = 0; draws.Clear();
                inst.Fill(in cam, 1f, ref verts, ref vCount, draws);
                Assert.Greater(vCount, 0, path);
                for (int d = 0; d < draws.Count; d++)
                    Assert.IsTrue(File.Exists(root + draws[d].TexturePath + ".png"), path + ": " + draws[d].TexturePath);
            }
        }
    }
}
