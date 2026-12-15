using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoTTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnBruno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 330f, Loadouts.Bruno);

        static int IndexOfAbility(Unit u, Ability a)
        {
            for (int i = 0; i < u.Abilities.Count; i++)
                if (u.Abilities[i] == a) return i;
            return -1;
        }

        static int IndexOfT(Unit bruno)
        {
            var t = BrunoT.Of(bruno);
            Assert.IsNotNull(t, "Bruno must carry BrunoT");
            return IndexOfAbility(bruno, t);
        }

        static void KnockupEnemy(Simulation sim, Unit launcher, Unit enemy, float height = 280f, float duration = 1.0f)
        {
            sim.ApplyKnockback(enemy, launcher, Vector2.UnitX, 30f, duration, height: height, isDirect: true);
            sim.ApplyModifier<StunModifier>(enemy, launcher, duration, isDirect: true);
            sim.Step();
        }

        [Test]
        public void BaseT_RequiresAirborneEnemy_AutoTargetsNearest_SlamsInPlace_AndGrantsStack()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var farEnemy = sim.Spawn(1, new Vector2(460f, 0f), 2000f, 330f, Loadouts.Ikki);
            var nearEnemy = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 330f, Loadouts.Ikki);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);

            Assert.AreEqual(3.0f, t.Cooldown, 1e-4f, "Base Bruno T cooldown must be 3.0 s");
            Assert.AreEqual(14.0f, t.ArrivederciForm.Cooldown, 1e-4f, "Arrivederci cooldown must remain 14.0 s");

            // Grounded enemies cannot be targeted.
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)), "T must reject when no enemy is airborne");

            // Low horizontal push (height < 60) must NOT count as knockup.
            sim.ApplyKnockback(nearEnemy, bruno, Vector2.UnitX, 140f, 0.20f, height: 28f, isDirect: true);
            sim.Step();
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)), "Low horizontal skid must not enable T");
            nearEnemy.Knockback = null;
            nearEnemy.Position = new Vector2(260f, 0f);

            // Both enemies knocked up -> must auto-lock the nearest one regardless of cursor position.
            KnockupEnemy(sim, bruno, farEnemy, height: 260f, duration: 1.0f);
            KnockupEnemy(sim, bruno, nearEnemy, height: 260f, duration: 1.0f);
            var spotBefore = nearEnemy.Position;
            float hpBefore = nearEnemy.Health;

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, new Vector2(-900f, -900f))), "T must auto-cast onto nearest airborne enemy");

            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();

            Assert.AreEqual(1, t.Stacks, "Successful T cast must grant 1 stack");
            Assert.That(t.CooldownRemaining, Is.InRange(2.0f, 3.0f), "Base Bruno T must use its 3.0 s cooldown");
            Assert.AreEqual(BrunoTPhase.None, t.Phase, "Slam must finish cleanly");
            Assert.Less(nearEnemy.Health, hpBefore, "Nearest airborne enemy must take slam damage");
            Assert.AreEqual(2000f, farEnemy.Health, 1e-2f, "Farther airborne enemy must remain untouched");
            Assert.LessOrEqual(Vector2.Distance(nearEnemy.Position, spotBefore), 45f, "Slam must drive victim down on the same spot");
            Assert.AreEqual(0f, sim.UnitHeight(nearEnemy), 1e-2f, "Victim must be slammed back onto the ground");
            Assert.IsTrue(nearEnemy.IsStunned, "Slam impact must stun victim");
        }

        [Test]
        public void BaseT_WorksOffBrunoQ_AndExternalVerticalModifier_AndStacksResetOnlyOnRoundReset()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 330f, Loadouts.Ikki);
            int qIdx = IndexOfAbility(bruno, BrunoQ.Of(bruno));
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);

            // 1) Chain Bruno Q hook -> knockup -> Bruno T slam.
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, enemy.Position)));
            bool castT = false;
            for (int i = 0; i < TestTime.Ticks(1.8f); i++)
            {
                sim.Step();
                if (!castT && BrunoT.IsAirborneTarget(sim, enemy) && sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)))
                    castT = true;
            }
            Assert.IsTrue(castT, "Bruno T must chain directly off Bruno Q knockup");
            Assert.AreEqual(1, t.Stacks);

            // Wait 12 seconds -> stack must NOT expire (no duration).
            for (int i = 0; i < TestTime.Ticks(12.0f); i++) sim.Step();
            Assert.AreEqual(1, t.Stacks, "Stacks must have no duration within a round");

            // 2) Logical external knockup via vertical modifier (e.g. LenJuggleModifier).
            enemy.Position = new Vector2(220f, 0f);
            var jug = sim.ApplyModifier<LenJuggleModifier>(enemy, bruno, 1.0f);
            jug.StartPosition = enemy.Position;
            jug.BaseHeight = 140f;
            sim.Step();
            Assert.IsTrue(BrunoT.IsAirborneTarget(sim, enemy), "Vertical modifier juggle must count as airborne");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(0.5f); i++) sim.Step();
            Assert.AreEqual(2, t.Stacks);

            // Round reset must clear stacks to 0.
            t.OnRoundReset(sim, bruno);
            Assert.AreEqual(0, t.Stacks, "Stacks must reset at the start of a new round");
        }

        [Test]
        public void BaseT_SearchesAroundActiveStand_AndFallsBackToBrunoWhenRecalled()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var standCtrl = BrunoStandController.Of(bruno);
            var enemy = sim.Spawn(1, new Vector2(760f, 0f), 2000f, 330f, Loadouts.MetalBat);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);

            // Summon Sticky Fingers out at (460, 0) with leash grace active: enemy at (760, 0) is >550 u from Bruno,
            // but only 300 u from Sticky Fingers!
            standCtrl.LeashGraceRemaining = 2.0f;
            var stand = standCtrl.SummonOrCommandStand(sim, bruno, new Vector2(460f, 0f), Vector2.UnitX,
                BrunoStandAction.Idle, actionDuration: 0f, holdDuration: 2.0f, respectLeash: false);
            Assert.IsNotNull(stand);
            Assert.AreEqual(460f, BrunoT.SearchOrigin(sim, bruno).X, 1e-2f,
                "SearchOrigin must center on Sticky Fingers while Stand is active and not returning");

            // Knock up the enemy with RootModifier (no stun!) -> T must find them around Stand and apply StunModifier!
            sim.ApplyKnockback(enemy, bruno, Vector2.UnitX, 30f, 1.0f, height: 280f, isDirect: true);
            sim.ApplyModifier<RootModifier>(enemy, bruno, 1.0f, isDirect: true);
            sim.Step();

            Assert.Greater(Vector2.Distance(bruno.Position, enemy.Position), t.CastRadius,
                "Precondition: enemy must be beyond CastRadius from Bruno's body");
            Assert.IsFalse(enemy.IsStunned, "Precondition: knockup root must not stun");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)),
                "Bruno T must find airborne enemy around Sticky Fingers even when >550 u from Bruno");

            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();

            Assert.AreEqual(1, t.Stacks, "Stand-range T slam must complete and grant 1 stack");
            Assert.IsTrue(enemy.IsStunned, "Bruno T slam must apply StunModifier");

            // When Stand is dismissed (recalled), SearchOrigin falls back to Bruno's position.
            standCtrl.DismissStand(sim, bruno, emitCue: false);
            t.CooldownRemaining = 0f;
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(300f, 0f);
            Assert.AreEqual(bruno.Position, BrunoT.SearchOrigin(sim, bruno),
                "SearchOrigin must fall back to Bruno when Stand is recalled");
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)),
                "Bruno T must still cast around Bruno when Stand is recalled");
        }

        [Test]
        public void ThreeStacks_ReplacesWithArrivederci_3sBarrage_VoiceCue_And500Knockback()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 330f, Loadouts.Ikki);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);
            var arr = t.ArrivederciForm;
            Assert.IsNotNull(arr);

            // Reach 3 stacks via 3 slams.
            sim.Wtf = true;
            for (int s = 0; s < 3; s++)
            {
                enemy.Position = new Vector2(300f, 0f);
                enemy.Health = 2000f;
                KnockupEnemy(sim, bruno, enemy);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)), $"Slam {s + 1} must cast");
                for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            }
            sim.Wtf = false;

            Assert.AreEqual(3, t.Stacks);
            Assert.AreSame(arr, sim.ActiveForm(bruno, tIdx), "At 3 stacks, T slot must switch to Arrivederci");

            // Cast Arrivederci on airborne enemy.
            enemy.Position = new Vector2(360f, 0f);
            enemy.Health = 2000f;
            var startEnemyPos = enemy.Position;
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)), "Arrivederci must cast on airborne enemy");

            int diveCues = 0, barrageStartCues = 0, barrageHitCues = 0, voiceCues = 0, impactCues = 0;
            float peakHeight = 0f;
            bool sawDive = false, sawBarrage = false, sawWindup = false;
            int arrIdx = IndexOfAbility(bruno, arr);
            uint seenEvId = 0;

            for (int i = 0; i < TestTime.Ticks(4.6f); i++)
            {
                sim.Step();
                if (arr.Phase == BrunoArrivederciPhase.Dive) sawDive = true;
                if (arr.Phase == BrunoArrivederciPhase.Barrage)
                {
                    sawBarrage = true;
                    float h = sim.UnitHeight(enemy);
                    if (h > peakHeight) peakHeight = h;
                }
                if (arr.Phase == BrunoArrivederciPhase.FinisherWindup) sawWindup = true;

                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Id <= seenEvId) continue;
                    seenEvId = ev.Id;
                    if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != bruno.Id || ev.AbilityIndex != arrIdx) continue;
                    BrunoTArrivederci.UnpackCue(ev.SecondaryId, out int cue, out _);
                    if (cue == BrunoTArrivederci.CueDiveStart) diveCues++;
                    else if (cue == BrunoTArrivederci.CueBarrageStart) barrageStartCues++;
                    else if (cue == BrunoTArrivederci.CueBarrageHit) barrageHitCues++;
                    else if (cue == BrunoTArrivederci.CueArrivederciVoice) voiceCues++;
                    else if (cue == BrunoTArrivederci.CueFinisherImpact) impactCues++;
                }
            }

            Assert.IsTrue(sawDive && sawBarrage && sawWindup, "Arrivederci must traverse Dive -> Barrage -> FinisherWindup");
            Assert.AreEqual(1, diveCues);
            Assert.AreEqual(1, barrageStartCues);
            Assert.AreEqual(arr.BarrageHitCount, barrageHitCues, "All 18 barrage punches must land over the 3 seconds");
            Assert.AreEqual(1, voiceCues, "Arrivederci voice cue must fire at the end of the barrage");
            Assert.AreEqual(1, impactCues, "Finisher impact cue must fire on surviving target");
            Assert.Greater(peakHeight, 155f, "Upward barrage must lift victim above the zipper within fist range");
            Assert.AreEqual(0, t.Stacks, "Arrivederci must consume stacks back to 0");
            Assert.Greater(t.CooldownRemaining, 1f, "BrunoT must enter post-Arrivederci cooldown");

            // Check 500-unit knockback distance!
            float moved = Vector2.Distance(startEnemyPos, enemy.Position);
            Assert.That(moved, Is.InRange(470f, 540f), $"Arrivederci finisher must knock victim back ~500 u (actual {moved:0.0})");
        }

        [Test]
        public void Arrivederci_LethalFinisher_KeepsBarrageNonLethal_AndEmitsKillShatterCue()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f, Loadouts.Ikki);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);
            var arr = t.ArrivederciForm;
            int arrIdx = IndexOfAbility(bruno, arr);

            t.Stacks = 3;
            enemy.Health = 120f; // Easily lethal during barrage if barrage weren't non-lethal!
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));

            bool diedBeforeFinisher = false;
            int shatterVictimId = -1;
            int voiceCues = 0;
            uint seenEvId = 0;

            for (int i = 0; i < TestTime.Ticks(4.3f); i++)
            {
                sim.Step();
                if (arr.Phase == BrunoArrivederciPhase.Barrage && !enemy.IsAlive)
                    diedBeforeFinisher = true;
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Id <= seenEvId) continue;
                    seenEvId = ev.Id;
                    if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != bruno.Id || ev.AbilityIndex != arrIdx) continue;
                    BrunoTArrivederci.UnpackCue(ev.SecondaryId, out int cue, out int vid);
                    if (cue == BrunoTArrivederci.CueArrivederciVoice) voiceCues++;
                    if (cue == BrunoTArrivederci.CueFinisherKillShatter) shatterVictimId = vid;
                }
            }

            Assert.IsFalse(diedBeforeFinisher, "Barrage hits must keep victim alive at >=1 HP until the Arrivederci finisher");
            Assert.AreEqual(1, voiceCues, "Arrivederci voice cue must still play before lethal shatter");
            Assert.IsFalse(enemy.IsAlive, "Finisher punch must kill the low-HP enemy");
            Assert.AreEqual(enemy.Id, shatterVictimId, "Lethal finisher must emit CueFinisherKillShatter with the victim id");
        }

        [Test]
        public void InterruptSafety_And_SnapshotRoundTrip_ForBrunoTAndArrivederci()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Ikki);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);
            var arr = t.ArrivederciForm;

            // 1) Reaction Charm blocks Bruno T targeting.
            KnockupEnemy(sim, bruno, enemy);
            var rc = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 2.0f);
            rc.StunGuardActive = true;
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)), "T must not grab Reaction Charm guarded enemy");
            enemy.modifiers.RemoveAll(m => m is ReactionCharmModifier);

            // 2) Higher-LVL defense blocks Arrivederci cleanly.
            t.Stacks = 3;
            sim.ApplyDefense(enemy, enemy, level: 4, angle: 360f, duration: 2.0f, parry: ParryKind.None);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(0.20f); i++) sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "LVL 4 shield must block LVL 3 Arrivederci");

            // 3) Dispel mid-barrage aborts Arrivederci cleanly + snapshot round-trip mid-barrage.
            enemy.modifiers.Clear();
            t.CooldownRemaining = 0f;
            t.Stacks = 3;
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);

            // Snapshot round-trip during active Barrage!
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var copy = new Simulation();
                using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    copy.ReadState(br);
                var copyArr = BrunoTArrivederci.Of(copy.GetUnit(bruno.Id));
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, copyArr.Phase);
                Assert.AreEqual(arr.VictimId, copyArr.VictimId);
                Assert.AreEqual(arr.BarrageHitsDone, copyArr.BarrageHitsDone);
            }

            // Basic debuff dispel frees victim and cleanly aborts Arrivederci.
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "Debuff dispel on victim must abort Arrivederci cleanly");
            Assert.IsNull(BrunoArrivederciHoldModifier.Of(enemy));
            var standCtrl = BrunoStandController.Of(bruno);
            var standAfterDispel = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(standAfterDispel);
            Assert.AreEqual(BrunoStandAction.Idle, BrunoStandCore.Of(standAfterDispel).Action,
                "Dispel-aborted Arrivederci must immediately reset Stand action to Idle");
            Assert.AreEqual(0f, BrunoStandCore.Of(standAfterDispel).ActionRemaining, 1e-4f);
            Assert.AreEqual(0f, standCtrl.AnchorOverrideRemaining, 1e-4f,
                "Dispel-aborted Arrivederci must release Stand anchor override immediately");
        }

        [Test]
        public void Arrivederci_InterruptedByBrunoStun_StandStun_OrFinisherInterrupt_ResetsStandToIdle()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f, Loadouts.Ikki);
            var allyInterrupter = sim.Spawn(1, new Vector2(-120f, 0f), 2000f, 330f, Loadouts.Ikki);
            int tIdx = IndexOfT(bruno);
            var t = BrunoT.Of(bruno);
            var arr = t.ArrivederciForm;
            var standCtrl = BrunoStandController.Of(bruno);

            // 1) Stunning Bruno mid-barrage aborts Arrivederci and immediately stops Sticky Fingers' barrage pose & anchor.
            t.Stacks = 3;
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
            var stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.AreEqual(BrunoStandAction.ArrivederciBarrage, BrunoStandCore.Of(stand).Action);

            sim.ApplyModifier<StunModifier>(bruno, allyInterrupter, 0.8f, isDirect: true);
            sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "Stunning Bruno must abort Arrivederci");
            Assert.IsNull(BrunoArrivederciHoldModifier.Of(enemy), "Victim hold must end on Bruno stun");
            Assert.AreEqual(BrunoStandAction.Idle, BrunoStandCore.Of(stand).Action,
                "Stand must not keep playing ArrivederciBarrage into empty air when Bruno is stunned");
            Assert.AreEqual(0f, BrunoStandCore.Of(stand).ActionRemaining, 1e-4f);
            Assert.AreEqual(0f, standCtrl.AnchorOverrideRemaining, 1e-4f);

            // 2) Stunning Sticky Fingers mid-barrage aborts Arrivederci and Stand stays Idle after stun ends (never resumes barrage).
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(320f, 0f);
            enemy.Health = 2000f;
            bruno.Position = Vector2.Zero;
            t.CooldownRemaining = 0f;
            t.Stacks = 3;
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
            stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);

            sim.ApplyModifier<StunModifier>(stand, allyInterrupter, 0.35f, isDirect: true);
            sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "Stunning Stand must abort Arrivederci");
            Assert.AreEqual(BrunoStandAction.Idle, BrunoStandCore.Of(stand).Action);
            for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
            Assert.IsFalse(stand.IsStunned);
            Assert.AreEqual(BrunoStandAction.Idle, BrunoStandCore.Of(stand).Action,
                "Stand must stay Idle after stun wears off instead of resuming ArrivederciBarrage");

            // 3) Stunning Bruno during FinisherWindup aborts Arrivederci and resets ArrivederciFinish back to Idle.
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(320f, 0f);
            enemy.Health = 2000f;
            bruno.Position = Vector2.Zero;
            t.CooldownRemaining = 0f;
            t.Stacks = 3;
            KnockupEnemy(sim, bruno, enemy);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(4.2f) && arr.Phase != BrunoArrivederciPhase.FinisherWindup; i++) sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.FinisherWindup, arr.Phase, "Precondition: must reach FinisherWindup");
            stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.AreEqual(BrunoStandAction.ArrivederciFinish, BrunoStandCore.Of(stand).Action);

            sim.ApplyModifier<StunModifier>(bruno, allyInterrupter, 0.6f, isDirect: true);
            sim.Step();
            Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase);
            Assert.AreEqual(BrunoStandAction.Idle, BrunoStandCore.Of(stand).Action,
                "Stunning Bruno during FinisherWindup must cancel ArrivederciFinish on Stand");
            Assert.AreEqual(0f, BrunoStandCore.Of(stand).ActionRemaining, 1e-4f);
            Assert.AreEqual(0f, standCtrl.AnchorOverrideRemaining, 1e-4f);
        }

        sealed class TestLvlStrike : Ability
        {
            public int Level = 1;
            public float RawDamage = 200f;
            public float StunDuration = 0.8f;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (target.Unit == null) return;
                var victim = target.Unit;
                var dir = Simulation.SafeDirection(caster.Position, victim.Position, Vector2.UnitX, out _);
                float est = sim.EstimateHitDamage(caster, victim, RawDamage, magical: true);
                var def = sim.ResolveDefense(victim, Level, dir, caster.Position, canParry: false, out _,
                    blockedDamage: est, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;
                if (RawDamage > 0f) sim.ApplyMagicalDamage(caster, victim, RawDamage);
                if (StunDuration > 0f) sim.ApplyModifier<StunModifier>(victim, caster, StunDuration);
            }
        }

        static bool HasNonPersistentDefense(Unit unit, int minLevel = 1)
        {
            if (unit == null) return false;
            for (int i = 0; i < unit.Modifiers.Count; i++)
                if (unit.Modifiers[i] is DefenseModifier d && !d.Persistent && d.Level >= minLevel)
                    return true;
            return false;
        }

        [Test]
        public void Arrivederci_Lvl1Shield_BlocksLvl1InterruptOnBrunoOrStand_PiercedByLvl2_AndClearsOnFinishOrInterrupt()
        {
            // 1) LVL 1 hits on Bruno (Cast, Dive, Barrage) and Stand (Barrage) are blocked; shields clear on natural finish.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(320f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl1 = interrupter.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 200f, StunDuration = 0.8f });
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                var standCtrl = BrunoStandController.Of(bruno);

                Assert.AreEqual(1, arr.ShieldLevel);
                Assert.AreEqual(1, arr.EffectiveShieldLevel(bruno));
                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                sim.Step();
                sim.Step();
                Assert.AreSame(arr, bruno.Casting, "Precondition: Bruno must be casting Arrivederci");
                Assert.IsTrue(HasNonPersistentDefense(bruno), "Bruno must have LVL 1 shield during Arrivederci cast");

                // LVL 1 hit during cast is blocked.
                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreSame(arr, bruno.Casting, "LVL 1 hit must not interrupt Arrivederci cast");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);
                Assert.IsFalse(bruno.IsStunned);

                // Step into Dive phase -> LVL 1 hit on Bruno is blocked.
                for (int i = 0; i < TestTime.Ticks(0.20f) && arr.Phase != BrunoArrivederciPhase.Dive; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Dive, arr.Phase);
                Assert.IsTrue(HasNonPersistentDefense(bruno), "Bruno must keep LVL 1 shield during Dive");
                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Dive, arr.Phase, "LVL 1 hit during Dive must not interrupt Arrivederci");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);

                // Step into Barrage phase -> Stand erupts with LVL 1 shield; LVL 1 hits on Bruno OR Stand are blocked.
                for (int i = 0; i < TestTime.Ticks(0.60f) && arr.Phase != BrunoArrivederciPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);
                Assert.IsTrue(HasNonPersistentDefense(bruno), "Bruno must keep LVL 1 shield during Barrage");
                Assert.IsTrue(HasNonPersistentDefense(stand), "Stand must get LVL 1 shield on erupting for Barrage");

                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase, "LVL 1 hit on Bruno must not interrupt Arrivederci barrage");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(stand)));
                sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase, "LVL 1 hit on Stand must not interrupt Arrivederci barrage");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);
                Assert.IsFalse(stand.IsStunned);

                // Let Arrivederci finish naturally -> shields must clear from BOTH Bruno and Stand.
                for (int i = 0; i < TestTime.Ticks(4.2f) && arr.Phase != BrunoArrivederciPhase.None; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase);
                Assert.IsFalse(HasNonPersistentDefense(bruno), "Bruno shield must clear after Arrivederci finishes");
                Assert.IsFalse(HasNonPersistentDefense(stand), "Stand shield must clear after Arrivederci finishes");
            }

            // 2) LVL 2 hit on Bruno during Barrage pierces LVL 1 shield, aborts Arrivederci, and clears both shields.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(320f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                var standCtrl = BrunoStandController.Of(bruno);

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                for (int i = 0; i < TestTime.Ticks(1.0f) && arr.Phase != BrunoArrivederciPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "LVL 2 attack must pierce Bruno's LVL 1 shield and abort Arrivederci");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsTrue(bruno.IsStunned);
                Assert.IsNull(BrunoArrivederciHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }

            // 3) LVL 2 hit on Stand during Barrage pierces Stand's LVL 1 shield, aborts Arrivederci, and clears Bruno's shield.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(320f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                var standCtrl = BrunoStandController.Of(bruno);

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                for (int i = 0; i < TestTime.Ticks(1.0f) && arr.Phase != BrunoArrivederciPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(stand)));
                sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "LVL 2 attack must pierce Stand's LVL 1 shield and abort Arrivederci");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsTrue(stand.IsStunned);
                Assert.IsNull(BrunoArrivederciHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }

            // 4) LVL 2 hit on Bruno during Cast pierces cast shield and interrupts cast cleanly (clearing Stand's shield too).
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(320f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                var standCtrl = BrunoStandController.Of(bruno);
                var stand = standCtrl.SummonOrCommandStand(sim, bruno, new Vector2(80f, 0f), Vector2.UnitX,
                    BrunoStandAction.Summon, 0.3f, 0f);
                Assert.IsNotNull(stand);

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                sim.Step();
                Assert.AreSame(arr, bruno.Casting);
                Assert.IsTrue(HasNonPersistentDefense(bruno));
                Assert.IsTrue(HasNonPersistentDefense(stand));

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(bruno)));
                sim.Step();
                Assert.IsNull(bruno.Casting, "Piercing LVL 1 cast shield + stunning must interrupt Arrivederci cast");
                Assert.IsTrue(bruno.IsStunned);
                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase);
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }
        }

        [Test]
        public void Arrivederci_Lvl1Shield_BypassedByLiShuwenTargetedSpells_W_R_T_OnBrunoAndStand()
        {
            // 1) Li Shuwen W (unit-target, LVL 0) during Arrivederci Dive & Barrage -> bypasses LVL 1 shield, stuns & aborts.
            foreach (var targetPhase in new[] { BrunoArrivederciPhase.Dive, BrunoArrivederciPhase.Barrage })
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(300f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-110f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                int wIdx = IndexOfAbility(shuwen, LiShuwenW.Of(shuwen));

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                for (int i = 0; i < TestTime.Ticks(1.0f) && arr.Phase != targetPhase; i++) sim.Step();
                Assert.AreEqual(targetPhase, arr.Phase);
                Assert.IsTrue(HasNonPersistentDefense(bruno));

                shuwen.Position = bruno.Position + new Vector2(-110f, 0f);
                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(wIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(0.30f); i++) sim.Step();

                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, $"Li Shuwen W must interrupt Arrivederci during {targetPhase} through LVL 1 shield");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoArrivederciHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
            }

            // 2) Li Shuwen R (unit-target, LVL 0) during Arrivederci Barrage targeting Bruno OR Stand -> bypasses LVL 1 shield & aborts.
            foreach (bool targetStand in new[] { false, true })
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(300f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-110f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                var standCtrl = BrunoStandController.Of(bruno);
                int shuRIdx = IndexOfAbility(shuwen, LiShuwenR.Of(shuwen));

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                for (int i = 0; i < TestTime.Ticks(1.0f) && arr.Phase != BrunoArrivederciPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);
                var target = targetStand ? stand : bruno;
                shuwen.Position = target.Position + new Vector2(-110f, 0f);

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(shuRIdx, target.Id, target.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++) sim.Step();

                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, $"Li Shuwen R targeting {(targetStand ? "Stand" : "Bruno")} must pierce LVL 1 shield and abort Arrivederci");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoArrivederciHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }

            // 3) Li Shuwen T (unit-target, LVL 0) during Arrivederci Barrage -> bypasses LVL 1 shield, stuns & aborts.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(300f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-110f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                int tIdx = IndexOfT(bruno);
                var t = BrunoT.Of(bruno);
                var arr = t.ArrivederciForm;
                int shuTIdx = IndexOfAbility(shuwen, LiShuwenT.Of(shuwen));

                t.Stacks = 3;
                KnockupEnemy(sim, bruno, victim);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero)));
                for (int i = 0; i < TestTime.Ticks(1.0f) && arr.Phase != BrunoArrivederciPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoArrivederciPhase.Barrage, arr.Phase);
                shuwen.Position = bruno.Position + new Vector2(-100f, 0f);

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(shuTIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(1.15f); i++) sim.Step();

                Assert.AreEqual(BrunoArrivederciPhase.None, arr.Phase, "Li Shuwen T must pierce Arrivederci LVL 1 shield and abort");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoArrivederciHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
            }
        }
    }
}
