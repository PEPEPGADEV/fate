using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// Valencina's first slice: rhythm and its prediction, counter-hits, evasion (control and pushes included), Cervo,
    /// the E read and the snapshot. The eye / Accelerating Future / overheat loop is in the Loop part.
    /// </summary>
    public sealed partial class ValencinaTests
    {
        /// <summary>Instant area hit around the caster with any LVL, damage and control.</summary>
        sealed class Poke : Ability
        {
            public int Level;
            public float Damage = 100f, Stun, Push;
            public bool PushFirst;

            public override int BaseCombatLevel => Level;
            public override bool HasCombatLevel => true;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                foreach (var enemy in sim.Units)
                {
                    if (!sim.CanHitEnemy(caster, enemy)) continue;
                    if (PushFirst) DoPush(sim, caster, enemy);
                    float dealt = Damage > 0f ? sim.ApplyDamage(caster, enemy, Damage) : 0f;
                    if (Damage > 0f && sim.WasHitCountered(caster, enemy, dealt)) continue;
                    if (!PushFirst) DoPush(sim, caster, enemy);
                    if (Stun > 0f) sim.ApplyModifier<StunModifier>(enemy, caster, Stun);
                }
            }

            void DoPush(Simulation sim, Unit caster, Unit enemy)
            {
                if (Push > 0f) sim.ApplyKnockback(enemy, caster, enemy.Position - caster.Position, Push, 0.2f);
            }
        }

        const int Q = 0, D = 2, E = 3, W = 4, F = 6, R = 9, T = 13;
        static readonly Vector2 East = new Vector2(1000f, 0f);
        ValencinaF Blast => ValencinaF.Of(v);
        ValencinaR Elefante => ValencinaR.Of(v);
        void MarkPrey(Unit prey) => Assert.IsTrue(sim.Apply(v, Order.CastOn(T, prey.Id, prey.Position)));

        Simulation sim;
        Unit v, enemy;
        Poke poke;
        ValencinaD d;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f);
            poke = enemy.AddAbility(new Poke());
            d = ValencinaD.Of(v);
            d.PoiseCritPct = 0f; // exact damage: the crit tests turn the chance on themselves
        }

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        void Until(System.Func<bool> done, double seconds = 2)
        {
            for (int i = Ticks(seconds); i > 0 && !done(); i--) sim.Step();
            Assert.IsTrue(done(), "Condition not reached in time.");
        }

        void Press(int index, Vector2? at = null) => Assert.IsTrue(sim.Apply(v, Order.Cast(index, at ?? East)), $"Press {index} must be accepted.");

        /// <summary>A press on the first tick of the golden zone.</summary>
        void PressGolden(int index, Vector2? at = null)
        {
            Until(() => d.InRhythmZone);
            Press(index, at);
        }

        static bool SeenInZone(SyncTests.Link link) =>
            RhythmScaleState.TryGet(link.Client.OwnUnit, out var scale, link.Client.Remote.TicksPastWorld)
            && (scale.InZone || scale.InSecond);

        /// <summary>Presses at the first frame on which the player sees the zone; the last strike must be off the screen first.</summary>
        static void LinkGolden(SyncTests.Link link, int index, Vector2 at)
        {
            for (int i = 0; i < Ticks(2) && SeenInZone(link); i++) link.Tick(Order.None);
            for (int i = 0; i < Ticks(2) && !SeenInZone(link); i++) link.Tick(Order.None);
            Assert.IsTrue(SeenInZone(link), "No zone to press in.");
            link.Tick(Order.Cast(index, at));
        }

        void PokeNow(int level)
        {
            poke.Level = level;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, v.Position)));
            sim.Step();
        }

        void LoseEyeTo(int eye) => d.LoseEye(sim, v, d.Eye - eye);

        Unit SpawnOther(Vector2 at) => sim.Spawn(1, at, 5000f, 300f);

        // ---- Incoming hits & E read ----

        [TestCase(30, 0)]
        [TestCase(30, 1)]
        [TestCase(30, 2)]
        [TestCase(19, 0)]
        [TestCase(19, 1)]
        [TestCase(9, 0)]
        public void WithoutActiveE_NoPassiveAutoDodge_AndOneCastCostsOneEye(int eye, int level)
        {
            LoseEyeTo(eye);
            poke.Stun = 1f;
            poke.Push = 300f;
            PokeNow(level);
            Assert.AreEqual(eye - 1, d.Eye, "Damage and control of one cast share one verdict.");
            Assert.AreEqual(100f, 2000f - v.Health, 0.01f, "Full damage lands without active E.");
            Assert.IsTrue(v.IsStunned, "Control lands without active E.");
            Run(0.3);
            Assert.Greater(v.Position.Length(), 10f, "Push lands without active E.");
        }

        [TestCase(30, 3, true, false)]
        [TestCase(19, 2, true, true)]
        [TestCase(19, 3, false, false)]
        [TestCase(9, 1, true, true)]
        [TestCase(9, 2, false, false)]
        public void ActiveE_ReadsByEyeTier_AndDropsDamageStunAndPush(int eye, int level, bool expectedRead, bool pushFirst)
        {
            LoseEyeTo(eye);
            poke.Stun = 1f;
            poke.Push = 300f;
            poke.PushFirst = pushFirst;
            Press(E);
            sim.Step();
            PokeNow(level);
            Assert.AreEqual(!expectedRead, v.IsStunned);
            Assert.AreEqual(expectedRead ? 0f : 100f, 2000f - v.Health, 0.01f);
            if (expectedRead)
            {
                Assert.AreEqual(eye, d.Eye, "A read costs no eye.");
                Assert.IsNull(v.Knockback, "Read drops push too.");
            }
            else
            {
                Assert.AreEqual(eye - d.HitTakenEye - v.FindAbility<ValencinaE>().MissEye, d.Eye, "Taken hit plus stun-cancelled E window.");
            }
        }

        [Test]
        public void ActiveE_ReadsControlWithoutDamage_AndWithoutE_ControlLands()
        {
            poke.Damage = 0f;
            poke.Stun = 0.5f;
            Press(E);
            sim.Step();
            PokeNow(0);
            Assert.IsFalse(v.IsStunned);
            Assert.AreEqual(30, d.Eye);
            Run(0.7);
            PokeNow(0);
            Assert.IsTrue(v.IsStunned);
            Assert.AreEqual(29, d.Eye, "A taken control costs the eye like a taken hit.");
        }

        [Test]
        public void ZenitsuFPush_AndVespaHwandoSpin_AreReadByE()
        {
            var zen = sim.Spawn(1, new Vector2(0f, 150f), 2000f, 350f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.RicochetFlash));
            d.Eye = 30;
            var read = v.FindAbility<ValencinaE>();
            SetReadLevel(read, 3); // the route is tested here, not the tier
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, Vector2.Zero)));
            Run(3);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(0f, 900f))));
            Press(E);
            sim.Step();
            Assert.IsTrue(read.WindowOpen);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(2, Vector2.Zero)));
            sim.Step();
            Assert.IsFalse(read.WindowOpen, "The push was read.");
            Assert.IsNull(v.Knockback);
            Assert.AreEqual(30, d.Eye);

            // The free Coniglio flies out first.
            Run(0.6);
            v.Position = Vector2.Zero;
            var vespa = sim.Spawn(1, new Vector2(0f, -150f), 2000f, 300f, Loadouts.Vespa);
            v.FindAbility<ValencinaE>().CooldownRemaining = 0f;
            Run(0.1);
            Press(E);
            sim.Step();
            Assert.IsTrue(read.WindowOpen);
            var hwando = VespaHwandoD.Of(vespa);
            vespa.LastExecuteTick = sim.Tick;
            vespa.LastExecuteAbility = vespa.abilities.IndexOf(hwando);
            using (sim.Acting(vespa, hwando))
                hwando.Execute(sim, vespa, default);
            Assert.IsFalse(read.WindowOpen, "The spin-up was read.");
            Assert.IsFalse(v.IsStunned);
            Assert.IsNull(v.Knockback);
        }

        static void SetReadLevel(ValencinaE read, int level) =>
            typeof(ValencinaE).GetProperty(nameof(ValencinaE.ReadLevelClear)).SetValue(read, level);

        // ---- Clashes ----

        [Test]
        public void CounterHit_WinsTiesAndLoses_ByLevel()
        {
            // Q1 is LVL 1: the last ticks of its windup are active frames.
            foreach (var (level, eye, future, damaged, struck) in new[]
            {
                (0, 30, 2, false, true),
                (1, 30, 2, false, false),
                (2, 27, 0, true, false),
            })
            {
                SetUp();
                Press(Q);
                Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
                PokeNow(level);
                Assert.AreEqual(eye, d.Eye, $"eye, LVL {level}");
                Assert.AreEqual(future, d.Future, $"AF, LVL {level}");
                Assert.AreEqual(damaged, v.Health < 2000f, $"enemy hit goes through, LVL {level}");
                Run(0.2);
                Assert.AreEqual(struck, enemy.Health < 5000f, $"her hit goes through, LVL {level}");
                Assert.Greater(ValencinaQ.Of(v).RecastRemaining, 0f, "Only the strike is lost, the chain is not.");
            }
        }

        /// <summary>A stance that falls with its first parry, like boosted Ikki's W.</summary>
        sealed class BriefStance : Ability
        {
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
            protected internal override void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) => caster.modifiers.RemoveAll(m => m is DefenseModifier);
        }

        void Defend(Unit unit, int level, ParryKind parry, int source = -1)
        {
            var stance = sim.ApplyModifier<DefenseModifier>(unit, unit, 10f);
            stance.Level = level;
            stance.Parry = parry;
            stance.SourceAbility = source;
        }

        [TestCase(1, 30)]
        [TestCase(2, 27)]
        public void ParryOfAStanceThatFallsWithIt_IsJudgedByItsLevel(int level, int eye)
        {
            enemy.AddAbility(new BriefStance());
            Defend(enemy, level, ParryKind.Deflect, source: enemy.Abilities.Count - 1);
            Press(W);
            Until(() => !enemy.Modifiers.Any(m => m is DefenseModifier));
            sim.Step();
            Assert.AreEqual(eye, d.Eye);
        }

        // Elefante is unbreakable by itself and loses half to a stronger block; in overheat everything is, and loses nothing.
        [TestCase(R, false, 2, 1f)]
        [TestCase(R, false, 3, 0.5f)]
        [TestCase(W, true, 5, 1f)]
        [TestCase(D, true, 5, 1f)]
        public void UnbreakablePass_IsWeakenedByAStrongerBlock_ButNotInOverheat(int skill, bool overheated, int level, float scale)
        {
            if (overheated) LoseEyeTo(0);
            sim.Step();
            Assert.AreEqual(overheated, d.Overheated);
            Defend(enemy, level, ParryKind.None);
            Press(skill);
            Until(() => v.Dash != null);
            float seen = 1f;
            for (int i = 0; i < Ticks(1) && v.Dash != null; i++)
            {
                seen = v.Dash.ClashDamageScale;
                sim.Step();
            }
            if (overheated) Assert.Greater(v.Position.X, enemy.Position.X, "She passed through.");
            Assert.AreEqual(scale, seen, 0.01f);
        }

        // The training dummy never strikes: its block is the way to AF and overheat alone.
        [TestCase(1, 30, 2)]
        [TestCase(5, 27, 0)]
        public void BlockOfTheTrainingDummy_IsAClash(int blockLevel, int expectedEye, int expectedFuture)
        {
            sim.Dummy.Enabled = true;
            sim.Dummy.ControlledUnitId = v.Id;
            sim.Dummy.DefenseMode = DummyDefenseMode.Block;
            sim.Dummy.DefenseLevel = blockLevel;
            Run(1);
            Press(Q);
            Run(0.4);
            Assert.AreEqual(expectedFuture, d.Future);
            Assert.AreEqual(expectedEye, d.Eye);
        }

        [Test]
        public void Future_DecaysAfterFourSeconds_OnePerSecond_AndSpeedsUpCooldowns()
        {
            d.Future = 10;
            d.FutureDecayRemaining = d.FutureDecayDelay;
            var read = v.FindAbility<ValencinaE>();
            read.CooldownRemaining = 9f;
            Run(3.9);
            Assert.AreEqual(10, d.Future);
            Assert.AreEqual(9f - 3.9f * 1.3f, read.CooldownRemaining, 0.1f);
            Run(0.2);
            Assert.AreEqual(9, d.Future);
            Run(1);
            Assert.AreEqual(8, d.Future);
        }

        [Test]
        public void StrikeLevel_OnlyGoldenRaisesIt_UpToTheCap()
        {
            d.Future = d.FutureMax;
            Assert.AreEqual(1, d.StrikeLevel(v, 1, false, out _), "Momentum gives speed, not LVL.");
            Assert.AreEqual(2, d.StrikeLevel(v, 1, true, out _));
            Assert.AreEqual(3, d.StrikeLevel(v, 3, true, out _));
        }

        // ---- Rhythm ----

        [TestCase(0.10, false)]
        [TestCase(0.30, false)]
        [TestCase(0.45, true)]
        [TestCase(0.58, false)]
        public void Q2_IsGoldenOnlyInTheZone_AndAMissStrikesButCostsDearly(double pressAfter, bool golden)
        {
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Assert.AreEqual(1, d.Future, "The spin hit a hero.");
            Run(pressAfter);
            float health = enemy.Health;
            Press(Q);
            Until(() => v.Dash != null);
            Assert.AreEqual(golden ? 2 : 1, v.Dash.Params.Level);
            Assert.AreEqual(30, d.Eye, "The price waits for the strike.");
            Until(() => v.Dash == null);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 1.5f * (golden ? 1.3f : 1f), magical: true), health - enemy.Health, 0.5f);
            Assert.AreEqual(golden ? 3 : 0, d.Future);
            Assert.AreEqual(golden ? 30 : 27, d.Eye);
            Assert.AreEqual(golden ? 0f : 0.4f, v.LockRemaining, 0.02f);
        }

        [Test]
        public void Rhythm_PressIsJudgedByThePictureOfThePlayer_ThroughDelay()
        {
            // Press ticks around both edges of the zone: the server must agree with the smooth interpolated bar on every tick.
            int goldens = 0;
            for (int press = Ticks(0.75); press <= Ticks(1.05); press++)
            {
                // An enemy in sight but off her line: a miss costs eye only in a fight.
                var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
                link.Idle(Ticks(0.5));
                link.Tick(Order.Cast(Q, East));
                link.Idle(press);
                link.Tick(Order.Cast(Q, East));
                bool golden = SeenInZone(link);
                if (golden) goldens++;
                link.Idle(Ticks(0.9));
                Assert.AreEqual(golden ? 30 : 27, ValencinaD.Of(link.ServerUnit).Eye, $"a miss costs the eye, press {press}");
                Assert.AreEqual(ValencinaD.Of(link.ServerUnit).Eye, ValencinaD.Of(link.Client.OwnUnit).Eye);
                Assert.Less(link.MaxCorrection, 0.01f, $"press {press}");
            }
            Assert.That(goldens, Is.InRange(8, Ticks(1.05) - Ticks(0.75) - 2), "Both edges of the zone are covered.");
        }

        [Test]
        public void Rhythm_LateZonePressSurvivesJitterSpike_AndPostWindowPressIsDropped()
        {
            // 200 ms RTT (6 ticks one-way) + 4-tick (~67 ms) UDP input loss burst right on the final visible tick of Q2's golden zone.
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(Q, East));
            // Wait until the golden zone opens on the client's smooth bar, then advance near its trailing edge.
            for (int i = 0; i < Ticks(2) && !SeenInZone(link); i++) link.Tick(Order.None);
            Assert.IsTrue(SeenInZone(link), "Golden zone must appear on client.");
            for (int i = 0; i < Ticks(0.16); i++) link.Tick(Order.None);
            Assert.IsTrue(SeenInZone(link), "Press must still be inside the trailing edge of the golden zone.");
            int spikeStart = link.Now + 1;
            link.DropInput = tick => tick >= spikeStart && tick < spikeStart + 4;
            link.Tick(Order.Cast(Q, East));
            Assert.IsTrue(SeenInZone(link), "Pressed frame itself was inside the golden zone.");
            link.Idle(Ticks(1.0));
            Assert.AreEqual(30, ValencinaD.Of(link.ServerUnit).Eye, "Jitter spike at the trailing edge of the zone must still land golden.");
            Assert.Greater(link.ServerUnit.Position.X, 200f, "Q2 dash must execute despite the jitter spike.");

            // Pressing after the visual scale has ended (during server jitter grace) must be dropped instead of firing a phantom miss.
            var lateLink = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
            lateLink.Idle(Ticks(0.5));
            lateLink.Tick(Order.Cast(Q, East));
            for (int i = 0; i < Ticks(2) && !RhythmScaleState.TryGet(lateLink.Client.OwnUnit, out _, lateLink.Client.Remote.TicksPastWorld); i++)
                lateLink.Tick(Order.None);
            for (int i = 0; i < Ticks(2) && RhythmScaleState.TryGet(lateLink.Client.OwnUnit, out _, lateLink.Client.Remote.TicksPastWorld); i++)
                lateLink.Tick(Order.None);
            // One tick after the bar visually closed, Q.RecastRemaining is still > 0 on the server because of RhythmGrace.
            float xBefore = lateLink.ServerUnit.Position.X;
            lateLink.Tick(Order.Cast(Q, East));
            lateLink.Idle(Ticks(0.8));
            Assert.AreEqual(30, ValencinaD.Of(lateLink.ServerUnit).Eye, "Pressing after the bar visually disappeared must not cause a phantom miss.");
            Assert.AreEqual(xBefore, lateLink.ServerUnit.Position.X, 1f, "Post-window press during server grace must not cast Q2.");

            // With Candela in overheat, a remote client still lands golden hits on ViewTick and keeps the full overheatWindow past RhythmLength.
            var candelaLink = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
            Assert.IsTrue(candelaLink.Server.AddTalentCurrency(candelaLink.ServerUnit, TalentTier.Red, 1));
            Assert.IsTrue(candelaLink.Server.UnlockTalent(candelaLink.ServerUnit, ValencinaTalents.Candela));
            candelaLink.Idle(Ticks(0.1));
            var serverD = ValencinaD.Of(candelaLink.ServerUnit);
            serverD.LoseEye(candelaLink.Server, candelaLink.ServerUnit, serverD.Eye);
            candelaLink.Idle(Ticks(0.5));
            Assert.IsTrue(serverD.Overheated && !serverD.NoRhythm, "Candela keeps rhythm active in overheat.");
            candelaLink.Tick(Order.Cast(Q, East));
            LinkGolden(candelaLink, Q, East);
            candelaLink.Idle(Ticks(0.8));
            Assert.AreEqual(1, serverD.Streak, "Candela in overheat must judge remote golden press by ViewTick.");

            // Past RhythmLength during overheatWindow, a Candela overheat recast still executes (not dropped by post-window grace filter).
            candelaLink.ServerUnit.Abilities[Q].CooldownRemaining = 0f;
            candelaLink.Idle(Ticks(0.3));
            candelaLink.Tick(Order.Cast(Q, East));
            for (int i = 0; i < Ticks(2) && !RhythmScaleState.TryGet(candelaLink.Client.OwnUnit, out _, candelaLink.Client.Remote.TicksPastWorld); i++)
                candelaLink.Tick(Order.None);
            for (int i = 0; i < Ticks(2) && RhythmScaleState.TryGet(candelaLink.Client.OwnUnit, out _, candelaLink.Client.Remote.TicksPastWorld); i++)
                candelaLink.Tick(Order.None);
            float candelaXBefore = candelaLink.ServerUnit.Position.X;
            candelaLink.Tick(Order.Cast(Q, East));
            candelaLink.Idle(Ticks(0.8));
            Assert.Greater(candelaLink.ServerUnit.Position.X, candelaXBefore + 200f, "Candela overheat recast past RhythmLength must still cast inside overheatWindow.");
        }

        [Test]
        public void Rhythm_TimeSlow_ReadSlashPause_AndBufferedPress_JudgeAtTrueViewTick()
        {
            // 1. TimeScale slow-motion: exact server rhythm history must match the slowed client frame.
            v.BaseTimeScale = 0.5f;
            v.PressLag = 12f;
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Until(() => d.InRhythmZone);
            double goldenViewTick = sim.Tick + 0.5; // inside the golden zone
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.IsTrue(sim.Apply(v, new InputFrame(1, Order.Cast(Q, East), goldenViewTick)));
            Until(() => v.Dash != null);
            Assert.IsTrue(v.FindAbility<ValencinaQRecast>().Golden, "Time-slowed press at golden ViewTick must judge golden.");

            // 2. ReadSlash dash pauses RhythmElapsed on server: pressing at a golden ViewTick across the dash pause must stay golden.
            SetUp();
            enemy.Position = new Vector2(350f, 0f);
            v.PressLag = 14f;
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Until(() => d.InRhythmZone);
            double prePauseGoldenTick = sim.Tick;
            v.FindAbility<ValencinaE>().Empower();
            Assert.IsTrue(sim.Apply(v, Order.AttackUnit(enemy.Id, enemy.Position)));
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.IsTrue(sim.Apply(v, new InputFrame(2, Order.Cast(Q, East), prePauseGoldenTick)));
            Until(() => v.Dash != null);
            Assert.IsTrue(v.FindAbility<ValencinaQRecast>().Golden, "Press at golden ViewTick across a ReadSlash dash pause must stay golden.");

            // 3. Buffered recast press preserves its original ViewTick even when an intervening Move updates unit.PressLag.
            SetUp();
            v.PressLag = 10f;
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Until(() => d.InRhythmZone);
            double bufferedGoldenTick = sim.Tick;
            // Advance past the golden zone (still inside RhythmLength + RhythmGrace), lock briefly so Q2 buffers.
            for (int i = 0; i < 14; i++) sim.Step();
            v.LockRemaining = Simulation.TickDt * 3f;
            Assert.IsTrue(sim.Apply(v, new InputFrame(3, Order.Cast(Q, East), bufferedGoldenTick)));
            Assert.AreEqual(1, v.BufferedOrderCount, "Q2 press during brief lock must buffer with its original ViewTick.");
            // An intervening Move with a much newer ViewTick (PressLag = 1) must not corrupt the buffered Q2's ViewTick.
            sim.Step();
            sim.Apply(v, new InputFrame(4, Order.Move(new Vector2(0f, 300f)), sim.Tick - 1));
            Until(() => v.Dash != null);
            Assert.IsTrue(v.FindAbility<ValencinaQRecast>().Golden, "Buffered Q2 must be judged by its own saved ViewTick, not the newer Move's PressLag.");
        }

        [Test]
        public void PingCompensation_WindupCompression_LateEGuard_AndGStaggerGrace()
        {
            // 1. Chain follow-up windup compresses on remote PressLag, bounded to >= 50% (and >= 0.08 s) while openers stay full.
            var q1 = ValencinaQ.Of(v);
            var q2 = v.FindAbility<ValencinaQRecast>();
            v.PressLag = 12f; // 200 ms lag
            Press(Q);
            Assert.AreEqual(q1.CastTime, v.CastRemaining, 1e-4f, "Opener windup must never compress.");
            Until(() => q1.RecastRemaining > 0f);
            Until(() => d.InRhythmZone);
            double viewTick = sim.Tick;
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.IsTrue(sim.Apply(v, new InputFrame(1, Order.Cast(Q, East), viewTick)));
            Assert.AreSame(q2, v.Casting);
            Assert.Less(v.CastRemaining, q2.CastTime, "Remote follow-up windup should compress to offset arrival lag.");
            Assert.GreaterOrEqual(v.CastRemaining, 0.08f - 1e-4f, "Compressed windup must preserve minimum opponent telegraph.");

            // Cervo follow-up windup also compresses with the same >= 0.08 s floor and zero change on local host (PressLag = 0).
            SetUp();
            v.PressLag = 0f;
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Until(() => d.InRhythmZone);
            Press(D);
            Assert.AreEqual(d.HitWindup(1), d.StageRemaining, 1e-4f, "Local host Cervo windup must stay unchanged.");

            SetUp();
            v.PressLag = 12f;
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Until(() => d.InRhythmZone);
            double cervoViewTick = sim.Tick;
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.IsTrue(sim.Apply(v, new InputFrame(2, Order.Cast(D, East), cervoViewTick)));
            Assert.AreEqual(ValencinaCervoStage.Windup, d.Stage);
            Assert.Less(d.StageRemaining, d.HitWindup(1), "Remote Cervo windup should compress.");
            Assert.GreaterOrEqual(d.StageRemaining, 0.08f - 1e-4f, "Remote Cervo windup must keep >= 0.08 s floor.");

            // 2. Standalone E pressed on a ViewTick before a readable enemy hit landed waives the -3 Eye miss penalty (no double punishment).
            SetUp();
            double beforeHitViewTick = sim.Tick;
            sim.Step(); // hit lands on a later tick than the player's ViewTick
            PokeNow(1); // lands at sim.Tick; costs -1 Eye (30 -> 29)
            Assert.AreEqual(29, d.Eye);
            sim.Step();
            Assert.IsTrue(sim.Apply(v, new InputFrame(3, Order.Cast(E, East), beforeHitViewTick)));
            Run(0.5);
            Assert.AreEqual(29, d.Eye, "Late standalone E after an already-landed readable hit must not double-punish with -3 Eye.");

            // An empty E pressed AFTER the hit was already seen still pays the normal miss penalty.
            v.FindAbility<ValencinaE>().CooldownRemaining = 0f;
            double afterHitViewTick = sim.Tick;
            sim.Step();
            sim.Step();
            Assert.IsTrue(sim.Apply(v, new InputFrame(4, Order.Cast(E, East), afterHitViewTick)));
            Run(0.5);
            Assert.AreEqual(26, d.Eye, "Empty E pressed after the hit must still pay MissEye.");

            // 3. G1-G3 stagger extends modestly with remote PressLag (0 on host, capped at +0.12 s).
            SetUp();
            var g = ValencinaG.Of(v);
            g.Open = true;
            enemy.Position = new Vector2(220f, 0f);
            v.PressLag = 0f;
            int gSlot = SimTest.AbilityIndex<ValencinaG>(v);
            Assert.IsTrue(sim.Apply(v, Order.Cast(gSlot, enemy.Position)));
            Until(() => enemy.IsStunned);
            float hostStagger = enemy.Modifiers.OfType<StunModifier>().Max(m => m.Remaining);

            SetUp();
            g = ValencinaG.Of(v);
            g.Open = true;
            enemy.Position = new Vector2(220f, 0f);
            for (int i = 0; i < 20; i++) sim.Step();
            gSlot = SimTest.AbilityIndex<ValencinaG>(v);
            Assert.IsTrue(sim.Apply(v, new InputFrame(5, Order.Cast(gSlot, enemy.Position), sim.Tick - 12)));
            Until(() => enemy.IsStunned);
            float remoteStagger = enemy.Modifiers.OfType<StunModifier>().Max(m => m.Remaining);
            Assert.Greater(remoteStagger, hostStagger + 0.05f, "Remote G1 stagger should extend slightly for lag.");
            Assert.LessOrEqual(remoteStagger, g.Stagger + 0.12f + 1e-3f, "G stagger grace must stay strictly capped.");
        }

        [Test]
        public void GoldenStrike_AlwaysFires_WithItsDamageAndBurn_AndAMissedReadCostsEye()
        {
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Assert.IsNull(BurnModifier.Of(enemy), "The spin is no shot.");
            float health = enemy.Health;
            PressGolden(Q);
            Until(() => v.Dash != null);
            Assert.AreEqual(2, v.Dash.Params.Level);
            Assert.IsTrue(v.FindAbility<ValencinaQRecast>().Spent, "Gold always fires.");
            Until(() => v.Dash == null);
            Assert.AreEqual(sim.EstimateHitDamage(v, enemy, v.Agility * 1.5f * 1.3f, magical: true), health - enemy.Health, 0.5f);
            Assert.IsNotNull(BurnModifier.Of(enemy));
            Assert.AreEqual((3, 2), (d.Future, d.Poise));

            Press(E);
            sim.Step();
            Run(0.5);
            Assert.AreEqual(27, d.Eye, "A missed read costs 3 eye.");
        }

        // ---- E ----

        [Test]
        public void E_ReadsUpToItsTier_ForFree_AndLeavesHigherLevels()
        {
            poke.Stun = 1f;
            d.Future = 10;
            d.FutureDecayRemaining = 4f;
            Press(E);
            sim.Step();
            PokeNow(2);
            Assert.AreEqual(2000f, v.Health, 0.01f);
            Assert.IsFalse(v.IsStunned);
            Assert.AreEqual(30, d.Eye);
            Assert.AreEqual(10, d.Future);
            Run(0.5);
            Assert.AreEqual(30, d.Eye, "A used window is not a miss.");

            v.FindAbility<ValencinaE>().CooldownRemaining = 0f;
            LoseEyeTo(d.EyeClear - 1);
            Press(E);
            sim.Step();
            PokeNow(3);
            Assert.IsTrue(v.IsStunned);
            Assert.Less(v.Health, 2000f);
        }

        [Test]
        public void FreePassAfterARead_IsUntouchable_UntilItEnds()
        {
            enemy.Position = new Vector2(1200f, 0f);
            Press(E);
            sim.Step();
            PokeNow(1);
            Until(() => v.Dash != null);
            Assert.IsTrue(Coniglio.Countering);
            poke.Stun = 1f;
            PokeNow(3);
            Assert.AreEqual(2000f, v.Health, 0.01f);
            Assert.IsFalse(v.IsStunned);
            Assert.IsNotNull(v.Dash, "Nothing stops it.");
            Until(() => v.Dash == null, 0.5);
            Assert.IsFalse(Coniglio.Countering);
            Assert.IsFalse(v.IsComboProtected);
            PokeNow(3);
            Assert.IsTrue(v.IsStunned, "Only the pass is safe.");

            SetUp();
            Press(W);
            Until(() => v.Dash != null);
            Assert.IsFalse(v.IsComboProtected, "A cast W is an ordinary dash.");
        }

        // ---- Disposal, Candela, the eye before a fight (hotfix 2026-12-25) ----

        int G => v.abilities.IndexOf(Kill);
        ValencinaG Kill => ValencinaG.Of(v);

        [Test]
        public void G_IsBrokenNeitherByAStunInItsDraw_NorByAPressOfE()
        {
            Kill.Open = true;
            Press(G);
            sim.Step();
            Assert.IsTrue(v.Casting is ValencinaG);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            Assert.IsTrue(v.IsStunned);
            Until(() => Kill.RecastRemaining > 0f);
            sim.Apply(v, Order.Cast(E, East));
            sim.Step();
            Assert.IsFalse(v.FindAbility<ValencinaE>().WindowOpen, "A read would stand through the scale and end the series.");
            for (int strike = 3; strike <= 5; strike++)
            {
                PressGolden(G, enemy.Position);
                Until(() => Kill.NextStrike == strike && Kill.RecastRemaining > 0f);
            }
            Assert.IsTrue(Kill.Running);
        }

        [Test]
        public void KillWithG_ReopensIt_AfterAPause()
        {
            enemy.Health = 1f;
            Kill.Open = true;
            Press(G);
            Until(() => !enemy.IsAlive);
            Assert.IsTrue(Kill.Open);
            Until(() => !Kill.Running);
            float pause = Kill.CooldownRemaining;
            Assert.Greater(pause, 1f);
            sim.Apply(v, Order.Cast(G, East));
            Run(0.6);
            Assert.IsFalse(v.Casting is ValencinaG || Kill.Running, "A stray press does not spend it.");
            Run(pause);
            SpawnOther(v.Position + new Vector2(300f, 0f));
            if (!(v.Casting is ValencinaG) && !Kill.Running) Press(G);
            Until(() => Kill.Running);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Overheat_KeepsTheGoldenZones_OnlyWithCandela_AndWithoutAPrice(bool candela)
        {
            if (candela)
            {
                Assert.IsTrue(sim.AddTalentCurrency(v, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(v, ValencinaTalents.Candela));
            }
            sim.Step();
            LoseEyeTo(0);
            sim.Step();
            Assert.IsTrue(d.Overheated);
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Assert.AreEqual(candela, d.Rhythm == ValencinaRhythmChain.Q);
            if (!candela) return;
            PressGolden(Q);
            Until(() => v.Dash != null);
            Assert.IsTrue(v.FindAbility<ValencinaQRecast>().Golden);
            Until(() => v.Dash == null);
            Assert.IsNotNull(BurnModifier.Of(enemy));

            Run(0.3);
            ValencinaQ.Of(v).CooldownRemaining = 0f;
            Press(Q);
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Run(0.1);
            Press(Q);
            Until(() => v.Dash != null);
            Assert.IsFalse(v.FindAbility<ValencinaQRecast>().Golden);
            Assert.IsFalse(d.MissPending, "A miss is free in overheat.");
        }

        [Test]
        public void HerMistakes_CostEye_NearAnEnemyWhoHides_ButNotAlone()
        {
            enemy.Position = new Vector2(d.FightRange + 300f, 0f);
            d.LoseEyeInFight(sim, v, 3);
            Assert.AreEqual(30, d.Eye);
            enemy.Position = new Vector2(d.FightRange - 300f, 0f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            Assert.IsFalse(sim.IsVisibleTo(enemy, v));
            d.LoseEyeInFight(sim, v, 3);
            Assert.AreEqual(27, d.Eye);
        }

        [TestCase(ItemId.PigBrick, true)]
        [TestCase(ItemId.PigBrick, false)]
        [TestCase(ItemId.PigBrickPoint, true)]
        public void E_ReadsAThrownItem_WhichNothingElseOfHersMeets(ItemId item, bool open)
        {
            enemy.Facing = new Vector2(-1f, 0f);
            Assert.IsTrue(sim.TryAddItem(enemy, item));
            sim.UseItem(enemy, enemy.FindItemSlot(item), v.Position, v.Id);
            Assert.AreEqual(1, sim.Projectiles.Count, "The item must fly.");
            var read = v.FindAbility<ValencinaE>();
            if (open) Press(E);
            Until(() => sim.Projectiles.Count == 0, 0.38);
            Assert.AreEqual(!open, v.IsStunned);
            Assert.AreEqual(!open, v.Health < 2000f);
            Assert.AreEqual(open, read.SlashRemaining > 0f);
            if (open) Assert.IsNull(v.Knockback);
            Assert.AreEqual(30, d.Eye, "An item never costs the eye.");
        }

        // ---- Coniglio ----

        ValencinaW Coniglio => ValencinaW.Of(v);

        [TestCase(0.1, false)]
        [TestCase(0.37, true)]
        public void W_PassesThrough_AndTheRecastComesBack_WithABurst(double pressAfter, bool golden)
        {
            Press(W);
            Until(() => v.Dash != null);
            Assert.AreEqual(1, v.Dash.Params.Level);
            Until(() => Coniglio.RecastRemaining > 0f);
            Assert.AreEqual(450f, v.Position.X, 1f);
            Assert.AreEqual(1, TremorModifier.Of(enemy).Stacks);
            Run(pressAfter);
            float health = enemy.Health;
            // The cursor points aside: the pass back runs toward it.
            Press(W, v.Position + new Vector2(0f, 500f));
            Until(() => v.Dash != null);
            Assert.AreEqual(golden ? 2 : 1, v.Dash.Params.Level);
            Until(() => v.Dash == null);
            Assert.AreEqual(450f, v.Position.X, 2f);
            Assert.AreEqual(450f, v.Position.Y, 2f);
            Assert.AreEqual(health, enemy.Health, 0.01f, "Steered past the target.");
            Assert.IsFalse(Coniglio.HasSnapshotState);
        }

        [Test]
        public void W_PassBack_HitsTheTarget_AndDetonatesTremor()
        {
            Press(W);
            Until(() => Coniglio.RecastRemaining > 0f);
            float health = enemy.Health;
            Press(W, enemy.Position);
            Until(() => enemy.IsStunned);
            Assert.Less(enemy.Health, health);
            Assert.IsNull(TremorModifier.Of(enemy), "The Burst takes every stack.");
            Until(() => v.Dash == null);
            Assert.AreEqual(0f, v.Position.X, 1f);
            Assert.Greater(Coniglio.CooldownRemaining, 8f);
        }

        // The free pass aims itself at the attacker and runs through it, within range, seen or not.
        [TestCase(200f, 450f)]
        [TestCase(650f, 750f)]
        [TestCase(1300f, 1400f)]
        [TestCase(1500f, 0f)]
        public void SuccessfulRead_StartsAFreeConiglio_AtTheAttackerInRange(float attackerAt, float landsAt)
        {
            enemy.Position = new Vector2(attackerAt, 0f);
            Press(E, new Vector2(-100f, 0f));
            sim.Step();
            PokeNow(2);
            float health = enemy.Health;
            Run(0.5);
            Assert.AreEqual(landsAt, v.Position.X, 1f);
            Assert.AreEqual(landsAt > 0f, enemy.Health < health);
            Assert.AreEqual(landsAt > 0f, Coniglio.RecastRemaining > 0f);
            Assert.AreEqual(0f, Coniglio.CooldownRemaining);
            Assert.AreEqual(30, d.Eye);
        }

        // A wall across the map: W and the pass back go through it, D slides into it and stops.
        [Test]
        public void BothPassesOfW_GoThroughWalls_OtherStrikesDoNot()
        {
            const int w = 24, h = 9;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            for (int i = 0; i < w * h; i++) { flags[i] = MapNavGrid.NavWalkable; zones[i] = MapNavGrid.ZoneArena; }
            for (int r = 1; r < h; r++) flags[r * w + 8] = 0; // x 512..576; a gap at the bottom keeps the map one piece
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, new float[w * 2 * h * 2]);
            var walled = new Simulation(isAuthority: true, nav: nav);
            var her = walled.Spawn(0, new Vector2(300f, 288f), 2000f, 310f, Loadouts.Valencina);
            var hd = ValencinaD.Of(her);
            Assert.IsTrue(walled.Apply(her, Order.Cast(W, new Vector2(1400f, 288f))));
            for (int i = Ticks(1); i > 0; i--) walled.Step();
            Assert.Greater(her.Position.X, 576f, $"W passes the wall, at {her.Position}.");
            for (int i = Ticks(2); i > 0 && !hd.InRhythmZone; i--) walled.Step();
            Assert.IsTrue(walled.Apply(her, Order.Cast(W, new Vector2(-1000f, 288f))));
            for (int i = Ticks(1); i > 0; i--) walled.Step();
            Assert.Less(her.Position.X, 512f, "The pass back passes it too.");
            for (int i = Ticks(3); i > 0; i--) walled.Step();
            Assert.IsTrue(walled.Apply(her, Order.Cast(D, new Vector2(1400f, 288f))));
            for (int i = Ticks(0.6); i > 0; i--) walled.Step();
            Assert.Less(her.Position.X, 512f, "The lunge of D stops at the wall.");
        }
        [Test]
        public void SuccessfulReadInsideCervo_KeepsTheSeries()
        {
            Press(D);
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Press(E);
            sim.Step();
            PokeNow(2);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(ValencinaCervoStage.Open, d.Stage);
            PressGolden(D, enemy.Position);
            Until(() => d.CervoHit == 2);
        }

        [Test]
        public void W_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(3000f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(W, East));
            LinkGolden(link, W, new Vector2(-1000f, 0f));
            link.Idle(Ticks(1));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.AreEqual(0f, link.ServerUnit.Position.X, 1f, "There and back.");
        }

        // ---- Cervo and Foresight ----

        [Test]
        public void Cervo_LungeAndThreeHits_EndInAStance_WithDoubleBurst()
        {
            Press(D);
            sim.Step();
            Assert.AreEqual(ValencinaCervoStage.Lunge, d.Stage);
            for (int hit = 1; hit <= 3; hit++)
            {
                Until(() => d.Stage == ValencinaCervoStage.Open);
                Assert.AreEqual(hit, d.CervoHit);
                float health = enemy.Health;
                PressGolden(D, enemy.Position);
                Until(() => d.Stage != ValencinaCervoStage.Windup && d.CervoHit != hit || d.Stage == ValencinaCervoStage.Stance);
                Assert.Less(enemy.Health, health, $"hit {hit}");
            }
            Assert.AreEqual(ValencinaCervoStage.Stance, d.Stage);
            Assert.IsTrue(enemy.IsStunned);
            Assert.IsFalse(sim.Apply(v, Order.Cast(Q, East)) && v.Casting != null, "The stance can be punished.");
            float stunned = 0f;
            for (int i = 0; i < Ticks(2); i++)
            {
                sim.Step();
                if (enemy.IsStunned) stunned += Simulation.TickDt;
            }
            Assert.AreEqual(ValencinaCervoStage.None, d.Stage);
            // Four strikes = 4 Tremor stacks x 0.2 s, split into two stuns.
            Assert.AreEqual(0.8f, stunned, 0.1f);
        }

        // The input drops presses of an ability on cooldown before they reach the simulation, unless it bypasses the cooldown.
        [Test]
        public void Cervo_TakesItsFurtherPressesThroughTheCooldown_ButNotAfterTheSeries()
        {
            Press(D);
            sim.Step();
            Assert.IsFalse(d.IsReady);
            Assert.IsTrue(d.CanBypassCooldown(v), "The lunge.");
            Until(() => d.Stage == ValencinaCervoStage.Open);
            Assert.IsTrue(d.CanBypassCooldown(v), "The hits.");
            Until(() => d.InRhythmZone);
            Assert.IsNull(RhythmScaleState.StrikingOnBeat(v));
            Press(D, enemy.Position);
            Assert.AreSame(d, RhythmScaleState.StrikingOnBeat(v));
            Until(() => d.Stage == ValencinaCervoStage.None);
            Assert.IsFalse(d.IsReady);
            Assert.IsFalse(d.CanBypassCooldown(v));
        }

        // Two dashes of one LVL cancel each other; a second D press in the lunge changes nothing (no Foresight any more).
        [TestCase(false)]
        [TestCase(true)]
        public void Cervo_AnEqualDashCancelsTheLunge_WhateverTheSecondPress(bool pressedAgain)
        {
            enemy.Position = new Vector2(420f, 0f);
            var rush = enemy.AddAbility(new Rush());
            Press(D);
            sim.Step();
            if (pressedAgain) sim.Apply(v, Order.Cast(D, East));
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(enemy.Abilities.Count - 1, Vector2.Zero)));
            Run(0.45);
            Assert.AreNotEqual(DashEnd.Completed, rush.Ended);
            Assert.AreEqual(2000f, v.Health);
            Assert.AreEqual(30, d.Eye);
            Assert.AreEqual(5000f, enemy.Health, "Her lunge was cancelled too.");
        }

        sealed class Rush : Ability
        {
            public DashEnd? Ended;
            public int Level = 1;
            public override int BaseCombatLevel => Level;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
                sim.StartDash(caster, this, caster.Position + new Vector2(-500f, 0f), 1400f, new DashParams { Duration = 500f / 1400f, HitRadius = 110f, ForwardRadius = -1f, CollisionRadius = 100f, Level = Level });
            protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) => sim.ApplyDamage(caster, target, 100f);
            protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => Ended = reason;
        }

        // A grab adds its hold by itself and moves the victim: what she evaded or read must not drag her along.
        [TestCase(1, 1, 300f)]
        [TestCase(5, 2, 250f)]
        public void RicardoGrab_IsReadByE_AndCarriesNobody(int index, int level, float distance)
        {
            var ric = sim.Spawn(1, new Vector2(0f, distance), 5000f, 330f, Loadouts.Ricardo);
            ric.Facing = ric.FacingGoal = new Vector2(0f, -1f);
            Assert.AreEqual(level, ric.Abilities[index].BaseCombatLevel, ric.Abilities[index].GetType().Name);
            var read = v.FindAbility<ValencinaE>();
            typeof(ValencinaE).GetProperty(nameof(ValencinaE.Window)).SetValue(read, 2f);
            Press(E);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(index, v.Position)));
            Until(() => !read.WindowOpen);
            Assert.AreEqual(30, d.Eye, "Read, not missed.");
            Assert.IsNull(RicardoGrabHoldModifier.Of(v));
            Assert.IsFalse(v.IsStunned);
            Assert.AreEqual((RicardoWStage.None, RicardoRStage.None), (ric.FindAbility<RicardoW>().Stage, ric.FindAbility<RicardoR>().Stage), "The grab is over.");
            Assert.AreEqual(2000f, v.Health);
        }

        [Test]
        public void Cervo_IsPredictedThroughDelay()
        {
            // An enemy in sight but off her line: a miss would cost eye in a fight.
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(0f, 1000f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(D, East));
            for (int i = 0; i < 3; i++) LinkGolden(link, D, East);
            link.Idle(Ticks(1.6));
            Assert.Less(link.MaxCorrection, 0.01f);
            Assert.Greater(link.ServerUnit.Position.X, 700f, "Lunge and three steps.");
            Assert.AreEqual(30, ValencinaD.Of(link.Client.OwnUnit).Eye);
            Assert.AreEqual(ValencinaCervoStage.None, ValencinaD.Of(link.Client.OwnUnit).Stage);
        }

        // ---- State ----

        [Test]
        public void Snapshot_RoundTripsEveryStage_AndRejectsBadState()
        {
            // A real loadout instead of the fake poke: the mirror builds abilities by loadout.
            sim = new Simulation();
            v = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            d = ValencinaD.Of(v);
            RoundTrip();
            LoseEyeTo(22);
            d.Future = 4;
            d.FutureDecayRemaining = 2f;
            Press(Q);
            Run(0.1);
            RoundTrip();
            Until(() => ValencinaQ.Of(v).RecastRemaining > 0f);
            Run(0.4);
            RoundTrip();
            Press(Q);
            Until(() => v.Dash != null);
            RoundTrip();
            Until(() => v.Dash == null);
            Press(W);
            Until(() => v.Dash != null);
            RoundTrip();
            Until(() => Coniglio.RecastRemaining > 0f);
            RoundTrip();
            Press(W);
            Until(() => v.Dash != null);
            Assert.IsTrue(d.MissPending);
            RoundTrip();
            Until(() => v.Dash == null);
            enemy.Position = v.Position + new Vector2(300f, 0f);
            Press(F, enemy.Position);
            Until(() => v.Dash != null);
            RoundTrip();
            Until(() => Blast.RecastRemaining > 0f);
            RoundTrip();
            PressGolden(F, enemy.Position);
            Until(() => Blast.NextStrike == 3);
            RoundTrip();
            Press(R, enemy.Position);
            Until(() => v.Dash != null);
            RoundTrip();
            for (int strike = 2; strike <= 4; strike++)
            {
                Until(() => Elefante.NextStrike == strike);
                RoundTrip();
                PressGolden(R, enemy.Position);
                Until(() => v.Dash != null);
            }
            Until(() => v.Dash == null);
            RoundTrip();
            Run(0.5);
            Press(D);
            sim.Step();
            RoundTrip();
            Until(() => d.Stage == ValencinaCervoStage.Open);
            sim.Step();
            d.StartRhythm(v, ValencinaRhythmChain.W, Coniglio.RecastZoneStart);
            d.ResumeChain(v);
            Assert.AreEqual(ValencinaRhythmChain.Cervo, d.RhythmSecond);
            RoundTrip();
            Press(D);
            sim.Step();
            RoundTrip();
            Run(2);
            Press(E);
            sim.Step();
            RoundTrip();
            Run(0.5);
            Coniglio.QueueCounter(sim, enemy);
            Until(() => Coniglio.Countering);
            RoundTrip();
            Until(() => v.Dash == null);
            LoseEyeTo(0);
            Run(1);
            RoundTrip();

            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) d.WriteState(w);
            var bytes = stream.ToArray();
            bytes[0] = 200;
            Assert.Throws<InvalidDataException>(() => d.ReadState(new BinaryReader(new MemoryStream(bytes)), sim, v));
        }

        void RoundTrip()
        {
            var bytes = Bytes(sim);
            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
            Assert.IsTrue(bytes.SequenceEqual(Bytes(mirror)), "Snapshot must survive a round trip.");
        }

        static byte[] Bytes(Simulation world)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) world.WriteState(w);
            return stream.ToArray();
        }

        [Test]
        public void RoundReset_RestoresEye_AndDropsTheChain()
        {
            LoseEyeTo(4);
            d.Future = 10;
            d.FutureDecayRemaining = 4f;
            Run(0.3);
            Press(D);
            sim.Step();
            d.OnRoundReset(sim, v);
            Assert.AreEqual(30, d.Eye);
            Assert.AreEqual(0, d.Future);
            Assert.AreEqual(ValencinaCervoStage.None, d.Stage);
            Assert.IsFalse(d.HasSnapshotState);
        }
    }
}
