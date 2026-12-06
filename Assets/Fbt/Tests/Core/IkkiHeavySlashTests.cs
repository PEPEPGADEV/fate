using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class IkkiHeavySlashTests
    {
        Simulation sim;
        Unit ikki, enemy;
        IkkiT T => IkkiT.Of(ikki);
        const int Slot = 10;
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();
        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 10000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, new Vector2(250f, 0f), 10000f, 300f);
        }
        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Cast() => Assert.IsTrue(sim.Apply(ikki, Order.Cast(Slot, Vector2.Zero)));
        void FirstStrike()
        {
            int before = T.StrikeEvent;
            for (int i = Ticks(4); i > 0 && T.StrikeEvent == before; i--) sim.Step();
            Assert.Greater(T.StrikeEvent, before);
        }
        static byte[] Snapshot(Simulation world)
        {
            var stream = new MemoryStream(); using (var w = new BinaryWriter(stream)) world.WriteState(w);
            return stream.ToArray();
        }
        static void Restore(Simulation world, byte[] bytes) => world.ReadState(new BinaryReader(new MemoryStream(bytes)));

        [Test]
        public void NumbersComeFromCurrentKv_AndTStaysAvailableInBook()
        {
            Assert.AreEqual((1.2f, 50f, 2.91525f, 2.429375f), (T.CastTime, T.Cooldown, T.DamageMultiplier, T.SecondDamageMultiplier));
            Assert.AreEqual((1.2f, 0.75f), (T.StunDuration, T.SecondStunDuration));
            Assert.AreEqual((385f, 270f, 500f), (T.HitRadius, T.HitAngle, T.ReactionRadius));
            Assert.AreEqual(0, T.MinRecastTicks(1f, wtf: true), "a reaction can complete preparation instantly");
            sim.Apply(ikki, Order.Cast(5, Vector2.Zero));
            Assert.AreSame(T, sim.ActiveForm(ikki, Slot)); Cast();
            Assert.AreSame(T, ikki.Casting);
        }

        [Test]
        public void NormalSequenceHasPreparationWindupSwingRecoveryAndUnlockedTail()
        {
            Cast(); Run(1.2);
            Assert.AreEqual(HeavySlashStage.Windup, T.Stage);
            Assert.AreEqual(50f, T.CooldownRemaining, 0.001f);
            Assert.AreEqual(2f, ikki.LockRemaining, 0.001f);
            Run(0.5); Assert.AreEqual(HeavySlashStage.Swing, T.Stage);
            Assert.AreEqual(1, T.SwingEvent); Assert.AreEqual(0, T.StrikeEvent);
            Run(0.15); Assert.AreEqual(0, T.StrikeEvent);
            sim.Step(); Assert.AreEqual(HeavySlashStage.Recovery, T.Stage);
            Assert.AreEqual(1, T.StrikeEvent);
            Run(1.34); Assert.AreEqual(HeavySlashStage.Tail, T.Stage);
            Assert.AreEqual(0f, ikki.LockRemaining);
            Run(0.05); Assert.AreEqual(HeavySlashStage.None, T.Stage);
        }

        [Test]
        public void PreparationSlowUsesSectorAndVictimsClock_AndDoesNotSlowActions()
        {
            var behind = sim.Spawn(1, new Vector2(-200f, 0f), 10000f, 300f);
            var outside = sim.Spawn(1, new Vector2(386f, 0f), 10000f, 300f);
            var ally = sim.Spawn(0, new Vector2(100f, 0f), 10000f, 300f);
            enemy.TimeScale = 0.5f;
            Cast();
            Assert.AreEqual(1, enemy.Modifiers.OfType<HeavySlashSlowModifier>().Count());
            Assert.AreEqual(60f, enemy.CurrentMoveSpeed, 0.001f);
            Assert.AreEqual(enemy.TurnRate * 0.02f, enemy.CurrentTurnRate, 0.0001f);
            Assert.IsEmpty(behind.Modifiers); Assert.IsEmpty(outside.Modifiers); Assert.IsEmpty(ally.Modifiers);
            sim.IssueMove(enemy, new Vector2(1250f, 0f)); Run(1);
            Assert.AreEqual(280f, enemy.Position.X, 0.01f);
            Assert.AreEqual(1f, enemy.Modifiers.OfType<HeavySlashSlowModifier>().Single().Remaining, 0.001f);
            Assert.AreEqual(0.5f, enemy.TimeScale);
        }

        [Test]
        public void InterruptingBeforeStrikeRemovesOnlyThisCastsSlows_AndPaysCooldown()
        {
            var other = sim.Spawn(0, new Vector2(0f, 50f), 10000f, 300f, Loadouts.Ikki);
            Cast(); sim.Apply(other, Order.Cast(Slot, Vector2.Zero));
            Assert.AreEqual(2, enemy.Modifiers.OfType<HeavySlashSlowModifier>().Count());
            sim.ApplyModifier<StunModifier>(ikki, enemy, 1f); sim.Step();
            Assert.AreEqual(HeavySlashStage.None, T.Stage);
            Assert.AreEqual(50f, T.CooldownRemaining);
            Assert.AreEqual(other, enemy.Modifiers.OfType<HeavySlashSlowModifier>().Single().Caster);
            Assert.AreEqual(0, T.StrikeEvent); Assert.AreEqual(0f, ikki.LockRemaining);
        }

        [TestCase(1.3)]
        [TestCase(1.75)]
        public void StunDuringWindupOrSwingCancelsDamageAndReleasesLock(double time)
        {
            Cast(); Run(time);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 0.2f); sim.Step(); Run(2);
            Assert.AreEqual(HeavySlashStage.None, T.Stage);
            Assert.AreEqual(0, T.StrikeEvent); Assert.AreEqual(10000f, enemy.Health);
            Assert.IsEmpty(enemy.Modifiers.OfType<HeavySlashSlowModifier>());
        }

        [Test]
        public void StrikeIgnoresGuard_GrantsBoostableDefense_AndHitsSameVictimsAgainAtRange()
        {
            var guard = sim.ApplyDefense(enemy, enemy, 6, 10f, 360f, ParryKind.Reflect);
            Cast(); FirstStrike();
            Assert.AreEqual(10000f - 65f * 2.91525f, enemy.Health, 1e-2f);
            Assert.Contains(guard, enemy.Modifiers.ToList());
            var defense = ikki.Modifiers.OfType<DefenseModifier>().Single();
            Assert.AreEqual((1, 270f, ParryKind.None), (defense.Level, defense.Angle, defense.Parry));
            Assert.AreEqual(0.2f, defense.Remaining);
            Assert.IsNull(enemy.Knockback);
            sim.ApplyKnockback(enemy, enemy, Vector2.UnitX, 2000f, 0.2f);
            Run(0.98); Assert.AreEqual(0, T.SecondHitEvent);
            sim.Step();
            Assert.AreEqual(10000f - 65f * (2.91525f + 2.429375f), enemy.Health, 1e-2f);
            Assert.Greater(enemy.Position.X, T.HitRadius);
            Assert.IsTrue(enemy.IsStunned);
            Assert.AreEqual(0.75f - Simulation.TickDt, enemy.MaxStunRemaining, 1e-4f);
            Assert.Contains(guard, enemy.Modifiers.ToList());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecondHitSurvivesRecoveryInterruptionAndCasterDeath(bool death)
        {
            Cast(); FirstStrike();
            if (death) sim.ApplyDamage(enemy, ikki, 10000f);
            else sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Run(1);
            Assert.AreEqual(10000f - 65f * (2.91525f + 2.429375f), enemy.Health, 1e-2f);
            Assert.AreEqual(1, T.SecondHitEvent);
            Assert.AreEqual(HeavySlashStage.None, T.Stage);
        }

        [Test]
        public void SecondHitReadsCurrentAgility_AndSkipsDeadVictims()
        {
            var victim = sim.Spawn(1, new Vector2(200f, 0f), 10000f, 300f);
            Cast(); FirstStrike();
            sim.ApplyDamage(ikki, victim, 10000f); ikki.BaseAgility = 100f;
            Run(1);
            Assert.AreEqual(10000f - 65f * 2.91525f - 100f * 2.429375f, enemy.Health, 1e-2f);
            Assert.AreEqual(0f, victim.Health);
            CollectionAssert.AreEqual(new[] { enemy.Id }, T.SecondHitIds);
        }

        [TestCase(0.1)]
        [TestCase(1.3)]
        public void EnemyCastInReactionRadiusImmediatelyStrikes_AndCanInterruptItsOwnStart(double when)
        {
            var ability = enemy.AddAbility(new LinearDash { CastTime = 0.4f });
            Cast(); Run(when);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(1, T.StrikeEvent); Assert.AreEqual(1, T.SwingEvent);
            Assert.AreEqual(HeavySlashStage.Recovery, T.Stage);
            Assert.IsNull(ikki.Casting); Assert.IsNull(enemy.Casting); Assert.IsNull(enemy.Dash);
            Assert.IsTrue(enemy.IsStunned); Assert.AreEqual(ability.Cooldown, ability.CooldownRemaining);
        }

        [Test]
        public void ReactionUsesInclusiveRadius_OnlyEnemies_AndStopsAtSwing()
        {
            var ally = sim.Spawn(0, Vector2.Zero, 10000f, 300f);
            ally.AddAbility(new LinearDash());
            var far = sim.Spawn(1, new Vector2(501f, 0f), 10000f, 300f); far.AddAbility(new LinearDash());
            var edge = sim.Spawn(1, new Vector2(500f, 0f), 10000f, 300f); edge.AddAbility(new LinearDash());
            Cast(); sim.Apply(ally, Order.Cast(0, Vector2.Zero)); sim.Apply(far, Order.Cast(0, Vector2.Zero));
            Assert.AreEqual(0, T.StrikeEvent);
            sim.Apply(edge, Order.Cast(0, Vector2.Zero));
            Assert.AreEqual(1, T.StrikeEvent);
            var later = enemy.AddAbility(new LinearDash());
            sim.IssueCast(far, far.Abilities[0], CastTarget.At(Vector2.Zero));
            Assert.AreEqual(1, T.StrikeEvent);
        }

        [Test]
        public void EnemyCastAfterSwingStartsDoesNotSkipHitDelay()
        {
            enemy.AddAbility(new LinearDash()); Cast(); Run(1.7);
            sim.Apply(enemy, Order.Cast(0, Vector2.Zero));
            Assert.AreEqual(0, T.StrikeEvent); sim.Step(); Assert.AreEqual(0, T.StrikeEvent);
            FirstStrike(); Assert.AreEqual(1, T.StrikeEvent);
        }

        [Test]
        public void OrdinaryInstantCastStillExecutesAfterReactionListeners()
        {
            enemy.AddAbility(IkkiE.FromData()); Cast();
            sim.Apply(enemy, Order.Cast(0, Vector2.UnitX * 1000f));
            Assert.AreEqual(1, T.StrikeEvent);
            Assert.IsTrue(enemy.IsStunned);
            Assert.AreEqual(1, sim.Projectiles.Count, "CustomCastAbility executes ordinary instant casts after notifying listeners");
        }

        [Test]
        public void BoostCapturesShortStagesAtCastCompletion_AndDoesNotShortenPreparation()
        {
            var f = (IkkiF)ikki.Abilities[4]; f.Duration = 1.3f;
            sim.Apply(ikki, Order.Cast(4, Vector2.Zero)); Run(IkkiF.StanceTime);
            Cast(); Run(1.2);
            Assert.AreEqual(0.2f, T.StageRemaining); Assert.AreEqual(1.1f, T.CapturedRecovery);
            Run(0.2); Assert.AreEqual(HeavySlashStage.Swing, T.Stage);
            Assert.IsNull(CombatBoostModifier.Of(ikki));
            FirstStrike(); Assert.AreEqual(1.1f - (Simulation.TickDt * 10f - 0.16f), T.StageRemaining, 0.001f);
        }

        [Test]
        public void RecoveryBuffersNewestTwoOrders_AndReplaysAfterRelease()
        {
            Cast(); Run(1.2);
            sim.Apply(ikki, Order.Move(new Vector2(100f, 0f)));
            sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            sim.Apply(ikki, Order.Move(new Vector2(0f, 1000f)));
            Run(2);
            Assert.AreSame(ikki.Abilities[0], ikki.Casting, "the oldest of three orders was discarded");
            Run(0.55);
            Assert.Greater(ikki.Position.Y, 0f, "the second buffered order follows Q's recovery");
            Assert.AreEqual(0f, ikki.Position.X);
        }

        [Test]
        public void SnapshotRoundTripsSlowsStagesPendingHitsAndBufferedOrders()
        {
            Cast(); Run(1.3); sim.Apply(ikki, Order.Cast(0, Vector2.Zero));
            var bytes = Snapshot(sim); var mirror = new Simulation(false); Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            FirstStrike(); bytes = Snapshot(sim); Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Run(1.6); Restore(mirror, Snapshot(sim));
            CollectionAssert.AreEqual(Snapshot(sim), Snapshot(mirror));
        }

        [Test]
        public void DelayedSnapshotsReconcileAReactionThatCancelsTheLocalCast()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Ikki, remoteAt: new Vector2(300f, 0f),
                remoteSetup: (world, remote) =>
                {
                    Simulation.Face(remote, -Vector2.UnitX, true);
                    world.Apply(remote, Order.Cast(Slot, Vector2.Zero));
                });
            link.Idle(Ticks(0.2)); link.Tick(Order.Cast(Slot, Vector2.Zero)); link.Idle(Ticks(4));
            Assert.AreEqual(1, IkkiT.Of(link.ServerRemote).StrikeEvent);
            Assert.AreEqual(0, IkkiT.Of(link.ServerUnit).StrikeEvent);
            Assert.AreEqual(link.ServerUnit.Health, link.Client.World.GetUnit(link.ServerUnit.Id).Health);
            Assert.AreEqual(HeavySlashStage.None, IkkiT.Of(link.Client.World.GetUnit(link.ServerRemote.Id)).Stage);
        }

        [Test]
        public void TParticleClosureHasNoUnsupportedFunctionsOrUnreadFields_AndSlashUsesFacing()
        {
            KvAudit.Enabled = true;
            try
            {
                ParticleSystemDefinition Load(string path)
                {
                    var def = new ParticleSystemDefinition(path, File.ReadAllText("Assets/Art/Vfx/Resources/vfx/" + path + ".txt"), Load);
                    Assert.IsEmpty(def.Unsupported, path);
                    foreach (string list in ParticleSystemDefinition.FunctionLists)
                    foreach (var item in new Kv(def.Source).List(list).OfType<System.Collections.Generic.Dictionary<string, object>>())
                        Assert.IsEmpty(KvAudit.Unread(item), path + ": " + new Kv(item).Str("_class"));
                    return def;
                }
                Load("particles/main/heroes/ikki/ikki_t/ikki_t_slash.vpcf");
                Load("particles/main/vfx/vfx_hit_red.vpcf");
                var slash = new Fbt.Vfx.ParticleSystem(Load("particles/main/heroes/ikki/ikki_t/blade_slash.vpcf"), 1);
                slash.SetControlPoint(2, ControlPoint.At(new Vector3(90f, 0f, 0f)));
                slash.Step(Simulation.TickDt);
                Assert.Greater(slash.Particles.Count, 0);
                var zero = new Fbt.Vfx.ParticleSystem(slash.Definition, 1);
                zero.SetControlPoint(2, ControlPoint.At(Vector3.Zero)); zero.Step(Simulation.TickDt);
                Assert.That(slash.Particles.Floats(Field.Roll)[0] - zero.Particles.Floats(Field.Roll)[0], Is.EqualTo(MathF.PI / 2f).Within(0.001f));
            }
            finally { KvAudit.Enabled = false; }
        }

        [Test]
        public void Wc3HeavySlashAssetsParseAndAnimateCleanly()
        {
            const string root = "Assets/Art/VfxWc3/Resources/wc3/";
            var cam = Wc3MdxTests.DefaultCam;
            Wc3Vertex[] verts = null;
            var draws = new System.Collections.Generic.List<Wc3DrawCommand>();
            var specs = new[]
            {
                ("war3mapimported/sprint_cast_base.mdx", 2.50f, true),
                ("war3mapimported/az_airfloww12.mdx", 1.45f, true),
                ("war3mapimported/tx_white1.mdx", 1.45f, false),
                ("war3mapimported/rb7 orange.mdx", 8.50f, false),
                ("abilities/spells/other/stampede/stampedemissiledeath.mdx", 1.00f, false),
            };
            foreach (var (path, scale, loopsUntilStop) in specs)
            {
                string bytesPath = root + MdxPath.StripExtension(path) + ".mdx.bytes";
                Assert.IsTrue(File.Exists(bytesPath), bytesPath);
                var def = MdxDefinition.Parse(path, File.ReadAllBytes(bytesPath));
                Assert.IsEmpty(def.UnsupportedChunks, path);
                var inst = new MdxInstance(def, 1) { UnitScale = 0.65f, Scale = scale };
                for (int i = 0; i < 15; i++) inst.Step(Simulation.TickDt);
                int vCount = 0; draws.Clear();
                inst.Fill(in cam, 1f, ref verts, ref vCount, draws);
                Assert.Greater(vCount, 0, path);
                for (int d = 0; d < draws.Count; d++)
                    Assert.IsTrue(File.Exists(root + draws[d].TexturePath + ".png"), path + ": " + draws[d].TexturePath);
                if (loopsUntilStop)
                {
                    Assert.IsFalse(inst.IsFinished, path);
                    inst.EndCap();
                    Assert.AreEqual("Death", inst.ActiveSequenceName, path);
                }
                else if (path.EndsWith("tx_white1.mdx"))
                {
                    inst.EndCap();
                    Assert.AreEqual("birth - 1", inst.ActiveSequenceName, "XXdeath must not trigger as Death sequence");
                }
                for (int i = 0; i < 360 && !inst.IsFinished; i++) inst.Step(Simulation.TickDt);
                Assert.IsTrue(inst.IsFinished, path);
            }
        }
    }
}
