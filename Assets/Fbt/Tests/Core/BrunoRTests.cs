using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoRTests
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

        static int IndexOfR(Unit bruno)
        {
            var r = BrunoR.Of(bruno);
            Assert.IsNotNull(r, "Bruno must carry BrunoR");
            return IndexOfAbility(bruno, r);
        }

        [Test]
        public void StandDash_ActivatesOnFirstTarget_DeliversBarrage_AndFinisherKnockupChainsIntoT()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var firstEnemy = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 330f, Loadouts.Ikki);
            var secondEnemy = sim.Spawn(1, new Vector2(410f, 0f), 2000f, 330f, Loadouts.Ikki);
            int rIdx = IndexOfR(bruno);
            int tIdx = IndexOfAbility(bruno, BrunoT.Of(bruno));
            var r = BrunoR.Of(bruno);

            Assert.AreEqual(2, r.BaseCombatLevel, "Bruno R must be LVL 2");
            Assert.IsTrue(r.TotalRushDuration >= 1.15f && r.TotalRushDuration <= 1.45f,
                $"Total rush duration ({r.TotalRushDuration:0.00} s) must stay within 1.15-1.45 s");

            float hp1Before = firstEnemy.Health;
            float hp2Before = secondEnemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(rIdx, new Vector2(500f, 0f))));

            bool sawDashing = false;
            bool sawBarrage = false;
            bool sawFinisher = false;
            bool chainedT = false;
            float barrageElapsed = 0f;

            for (int i = 0; i < TestTime.Ticks(2.6f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.Dashing) sawDashing = true;
                if (r.Phase == BrunoRPhase.Barrage)
                {
                    sawBarrage = true;
                    barrageElapsed += Simulation.TickDt;
                }
                if (r.Phase == BrunoRPhase.FinisherWindup)
                {
                    sawFinisher = true;
                    barrageElapsed += Simulation.TickDt;
                }

                if (sawFinisher && r.Phase == BrunoRPhase.None && !chainedT)
                {
                    Assert.IsTrue(BrunoT.IsAirborneTarget(sim, firstEnemy),
                        "Finisher uppercut must leave the victim airborne for Bruno T");
                    Assert.IsTrue(firstEnemy.IsRooted, "Finisher uppercut must root the victim");
                    Assert.IsFalse(firstEnemy.IsStunned, "Finisher uppercut must NOT stun — only Bruno T stuns");
                    chainedT = sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero));
                }
                else if (chainedT && BrunoT.Of(bruno).Phase == BrunoTPhase.None)
                {
                    break;
                }
            }

            Assert.IsTrue(sawDashing, "Stand must dash forward before latching");
            Assert.IsTrue(sawBarrage, "Stand dash must transition into Barrage on hitting first target");
            Assert.IsTrue(sawFinisher, "Barrage must transition into FinisherWindup");
            Assert.That(barrageElapsed, Is.InRange(1.15f, 1.45f), "Rush sequence duration must be ~1.2-1.4 s");
            Assert.AreEqual(hp2Before, secondEnemy.Health, 1e-2f, "Second enemy behind first target must stay untouched");
            Assert.Less(firstEnemy.Health, hp1Before, "First enemy must take full barrage + finisher damage");
            Assert.IsTrue(chainedT, "Finisher knockup must chain directly into Bruno T");
            Assert.AreEqual(1, BrunoT.Of(bruno).Stacks, "Chained T slam must land and grant 1 stack");
            Assert.IsTrue(firstEnemy.IsStunned, "Chained Bruno T slam must apply stun");
        }

        [Test]
        public void Barrage_PushesVictimForward_StandAdvancesBehind_AndTReachesPastBrunoRadius()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 3000f, 330f, Loadouts.MetalBat);
            var standCtrl = BrunoStandController.Of(bruno);
            var r = BrunoR.Of(bruno);
            var t = BrunoT.Of(bruno);
            int rIdx = IndexOfR(bruno);
            int tIdx = IndexOfAbility(bruno, t);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(rIdx, enemy.Position)));

            float barrageStartEnemyX = 0f;
            float barrageStartStandX = 0f;
            bool capturedStart = false;
            bool sawFinisher = false;
            bool chainedT = false;
            float distFromBrunoAtT = 0f;
            float distFromStandAtT = 0f;

            for (int i = 0; i < TestTime.Ticks(2.6f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.Barrage && !capturedStart)
                {
                    capturedStart = true;
                    barrageStartEnemyX = enemy.Position.X;
                    barrageStartStandX = standCtrl.GetActiveStand(sim).Position.X;
                }
                if (r.Phase == BrunoRPhase.FinisherWindup)
                    sawFinisher = true;

                if (sawFinisher && r.Phase == BrunoRPhase.None && !chainedT)
                {
                    var stand = standCtrl.GetActiveStand(sim);
                    Assert.IsNotNull(stand, "Stand must remain active after R finisher");
                    Assert.IsFalse(standCtrl.Returning, "Leash grace must hold Sticky Fingers near victim for T");
                    Assert.Greater(enemy.Position.X - barrageStartEnemyX, 200f,
                        "Barrage punches must push victim noticeably forward");
                    Assert.Greater(stand.Position.X - barrageStartStandX, 180f,
                        "Sticky Fingers must advance forward behind the pushed victim");

                    distFromBrunoAtT = Vector2.Distance(bruno.Position, enemy.Position);
                    distFromStandAtT = Vector2.Distance(stand.Position, enemy.Position);
                    Assert.Greater(distFromBrunoAtT, t.CastRadius,
                        $"Enemy pushed to {distFromBrunoAtT:0} u must exceed Bruno's own CastRadius ({t.CastRadius:0})");
                    Assert.Less(distFromStandAtT, t.CastRadius,
                        "Enemy must remain well inside CastRadius around Sticky Fingers");

                    chainedT = sim.Apply(bruno, Order.Cast(tIdx, Vector2.Zero));
                }
                else if (chainedT && t.Phase == BrunoTPhase.None)
                {
                    break;
                }
            }

            Assert.IsTrue(capturedStart && sawFinisher, "Full R barrage + finisher must execute");
            Assert.IsTrue(chainedT, "Bruno T must trigger around Sticky Fingers even after far R catch + forward push");
            Assert.AreEqual(1, t.Stacks, "T slam after far R push must complete and grant 1 stack");
            Assert.IsTrue(enemy.IsStunned, "T slam must stun the victim");

            // Wall-blocked push: when a solid wall sits right behind the victim, neither victim nor Stand advances past it.
            var flags = new byte[64 * 64];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            for (int y = 0; y < 64; y++)
                for (int x = 36; x < 64; x++) // x >= 256 u is solid wall
                    flags[y * 64 + x] = 0;
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var wSim = new Simulation(isAuthority: true, nav: nav);
            var wBruno = SpawnBruno(wSim, 0, Vector2.Zero);
            var wEnemy = wSim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.MetalBat);
            var wStandCtrl = BrunoStandController.Of(wBruno);
            var wR = BrunoR.Of(wBruno);
            Assert.IsTrue(wSim.Apply(wBruno, Order.Cast(IndexOfR(wBruno), wEnemy.Position)));

            float maxVictimX = 0f;
            float maxStandX = 0f;
            for (int i = 0; i < TestTime.Ticks(1.9f); i++)
            {
                wSim.Step();
                if (wR.Phase == BrunoRPhase.Barrage || wR.Phase == BrunoRPhase.FinisherWindup)
                {
                    if (wEnemy.Position.X > maxVictimX) maxVictimX = wEnemy.Position.X;
                    var st = wStandCtrl.GetActiveStand(wSim);
                    if (st != null && st.Position.X > maxStandX) maxStandX = st.Position.X;
                }
            }
            Assert.LessOrEqual(maxVictimX, 260f, "Wall right behind victim must stop R barrage forward push");
            Assert.LessOrEqual(maxStandX, 215f, "Sticky Fingers must not advance into the wall when push is blocked");
        }

        [Test]
        public void KnockupRoot_AllowsDashPressWithoutMoving_AllowsNonDashSkill_AndIsDispellable()
        {
            // 1) StartDash hero (Ikki): dash button is pressable & consumes CD, but moves 0 u; shield skill works in air.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var ikki = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var r = BrunoR.Of(bruno);
                int rIdx = IndexOfR(bruno);
                int ikkiWIdx = IndexOfAbility(ikki, ikki.FindAbility<IkkiW>());
                int ikkiEIdx = IndexOfAbility(ikki, ikki.FindAbility<IkkiE>());

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(rIdx, ikki.Position)));
                bool sawFinisher = false;
                for (int i = 0; i < TestTime.Ticks(2.4f); i++)
                {
                    sim.Step();
                    if (r.Phase == BrunoRPhase.FinisherWindup) sawFinisher = true;
                    if (sawFinisher && r.Phase == BrunoRPhase.None) break;
                }

                Assert.IsTrue(ikki.IsRooted, "R finisher must apply RootModifier");
                Assert.IsFalse(ikki.IsStunned, "R finisher must NOT apply StunModifier");

                // Walking is blocked while rooted.
                Assert.IsFalse(sim.Apply(ikki, Order.Move(new Vector2(2000f, 0f))), "Move order must fail while rooted");

                // Dash button IS pressable (like Hei's web), pays CD, and never displaces Ikki along IkkiW's dash!
                // Clear knockback first so we measure pure self-dash displacement under RootModifier.
                ikki.Knockback = null;
                var rootedPos = ikki.Position;
                Assert.IsTrue(sim.Apply(ikki, Order.Cast(ikkiWIdx, rootedPos + new Vector2(0f, 600f))),
                    "Dash button must remain pressable while rooted (Hei web behavior)");
                for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();

                Assert.LessOrEqual(Vector2.Distance(ikki.Position, rootedPos), 1f,
                    "Rooted StartDash ability must not move the hero");
                Assert.Greater(ikki.Abilities[ikkiWIdx].CooldownRemaining, 0f,
                    "Pressed dash ability must still enter cooldown");

                // Non-dash ability (Ikki E projectile) still casts and launches normally while rooted!
                Assert.IsTrue(ikki.IsRooted, "RootModifier must still be active");
                var ikkiE = ikki.FindAbility<IkkiE>();
                Assert.IsTrue(sim.Apply(ikki, Order.Cast(ikkiEIdx, rootedPos + new Vector2(-200f, 0f))),
                    "Non-dash ability must be castable while rooted");
                sim.Step();
                Assert.IsNotNull(sim.ProjectileOf(ikki, ikkiE), "Non-dash projectile must launch cleanly while rooted");

                // Basic debuff dispel removes RootModifier.
                sim.Dispel(ikki, strong: false, buffs: false, debuffs: true);
                Assert.IsFalse(ikki.IsRooted, "RootModifier must be dispellable by basic debuff dispel");
            }

            // 2) Manual-movement dash hero (Ricardo W): button presses, hero stays in place while rooted.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var ric = sim.Spawn(1, new Vector2(300f, 0f), 3000f, 330f, Loadouts.Ricardo);
                int ricWIdx = IndexOfAbility(ric, RicardoW.Of(ric));
                sim.ApplyModifier<RootModifier>(ric, bruno, 1.5f, isDirect: true);
                var startPos = ric.Position;

                Assert.IsTrue(sim.Apply(ric, Order.Cast(ricWIdx, startPos + new Vector2(0f, 500f))),
                    "Manual dash button must remain pressable while rooted");
                for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();

                Assert.LessOrEqual(Vector2.Distance(ric.Position, startPos), 1f,
                    "Manual StepAbility dash (RicardoW) must not move hero while rooted");
            }
        }

        [Test]
        public void StandDash_Lvl2DefenseAndDashClashes_FollowExactLevelRules()
        {
            // 1) Pierces LVL 1 defense and activates rush.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(240f, 0f), 2000f, 330f, Loadouts.MetalBat);
                sim.ApplyDefense(enemy, enemy, level: 1, duration: 3.0f, angle: 360f, parry: ParryKind.None);
                var r = BrunoR.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "LVL 2 Stand dash must pierce LVL 1 defense and start barrage");
            }

            // 2) Blocked by LVL 2 defense -> does NOT activate rush.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(240f, 0f), 2000f, 330f, Loadouts.MetalBat);
                sim.ApplyDefense(enemy, enemy, level: 2, duration: 3.0f, angle: 360f, parry: ParryKind.None);
                var r = BrunoR.Of(bruno);
                float hpBefore = enemy.Health;
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.None, r.Phase, "LVL 2 defense must block LVL 2 Stand dash");
                Assert.AreEqual(hpBefore, enemy.Health, 1e-2f, "Blocked Stand dash must deal no damage");
            }

            // 3) Clashes equally with an incoming LVL 2 dash -> both cancel, no barrage.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f, Loadouts.MetalBat);
                var r = BrunoR.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(r.CastTime); i++) sim.Step();

                // Launch enemy LVL 2 counter-dash straight into Sticky Fingers.
                var enemyDash = new DashParams
                {
                    Duration = 0.40f,
                    HitRadius = 90f,
                    CollisionRadius = 85f,
                    Level = 2,
                    StopOnHit = true,
                };
                sim.StartDash(enemy, enemy.Abilities[0], Vector2.Zero, 1600f, enemyDash);

                bool sawClash = false;
                for (int i = 0; i < TestTime.Ticks(0.45f); i++)
                {
                    sim.Step();
                    for (int e = 0; e < sim.Events.Count; e++)
                        if (sim.Events[e].Kind == SimEventKind.AttackClash) sawClash = true;
                }
                Assert.IsTrue(sawClash, "Equal LVL 2 Stand dash vs enemy LVL 2 dash must produce AttackClash");
                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Clashed Stand dash must NOT start barrage");
                Assert.IsNull(enemy.Dash, "Clashed enemy LVL 2 dash must also stop");
            }

            // 4) Pierces incoming LVL 1 dash and activates barrage on the enemy.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f, Loadouts.MetalBat);
                var r = BrunoR.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(r.CastTime); i++) sim.Step();

                var weakDash = new DashParams
                {
                    Duration = 0.40f,
                    HitRadius = 90f,
                    CollisionRadius = 85f,
                    Level = 1,
                    StopOnHit = true,
                };
                sim.StartDash(enemy, enemy.Abilities[0], Vector2.Zero, 1400f, weakDash);

                for (int i = 0; i < TestTime.Ticks(0.40f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "LVL 2 Stand dash must beat LVL 1 dash and latch into barrage");
            }
        }

        [Test]
        public void StandDash_Miss_EndsCleanlyWithinLeash_AndStandStunBlocksCast()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var standCtrl = BrunoStandController.Of(bruno);
            var r = BrunoR.Of(bruno);
            int rIdx = IndexOfR(bruno);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(rIdx, new Vector2(700f, 0f))));
            float maxStandDist = 0f;
            for (int i = 0; i < TestTime.Ticks(0.60f); i++)
            {
                sim.Step();
                var stand = standCtrl.GetActiveStand(sim);
                if (stand != null)
                {
                    float d = Vector2.Distance(bruno.Position, stand.Position);
                    if (d > maxStandDist) maxStandDist = d;
                }
            }

            Assert.AreEqual(BrunoRPhase.None, r.Phase, "Missed Stand dash must finish cleanly");
            Assert.Greater(maxStandDist, 250f, "Stand must surge forward during the dash");
            Assert.LessOrEqual(maxStandDist, standCtrl.LeashRange + 5f, "Stand dash must stay inside its leash");

            // Stunned Stand must prevent casting Bruno R.
            r.CooldownRemaining = 0f;
            var activeStand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(activeStand);
            sim.ApplyModifier<StunModifier>(activeStand, activeStand, 2.0f);
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(rIdx, new Vector2(400f, 0f))),
                "Bruno R must be blocked while Sticky Fingers is stunned");
        }

        [Test]
        public void InterruptSafety_NeverCancelsStunImmuneCast_OrReactionCharm()
        {
            // 1) Reaction Charm stun guard: Stand deals glancing contact damage only, no hold or barrage.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 330f, Loadouts.MetalBat);
                var charm = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 3.0f);
                charm.StunGuardActive = true;
                var r = BrunoR.Of(bruno);
                float hpBefore = enemy.Health;

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Bruno R must NOT hold a Reaction-Charm-guarded target");
                Assert.IsNull(BrunoRushHoldModifier.Of(enemy), "BrunoRushHoldModifier must not apply through Reaction Charm");
                Assert.Less(enemy.Health, hpBefore, "Glancing contact hit still applies damage");
            }

            // 2) Stun-immune cast (Li Shuwen R cast): never cancelled or grabbed into barrage.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var li = sim.Spawn(1, new Vector2(150f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var liR = LiShuwenR.Of(li);
                int liRIdx = IndexOfAbility(li, liR);
                var r = BrunoR.Of(bruno);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), li.Position)));
                for (int i = 0; i < TestTime.Ticks(r.CastTime - 0.04f); i++) sim.Step();
                Assert.IsTrue(sim.Apply(li, Order.CastOn(liRIdx, bruno.Id, bruno.Position)));
                Assert.AreEqual(liR, li.Casting, "Li Shuwen must actually be in his stun-immune R cast");
                for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Bruno R must NOT grab a stun-immune cast");
                Assert.IsNull(BrunoRushHoldModifier.Of(li), "Stun-immune cast must never receive BrunoRushHoldModifier");
            }
        }

        [Test]
        public void InterruptDuringBarrage_OwnerStun_StandStun_OrVictimDispel_ReleasesVictim()
        {
            // 1) Owner stun mid-barrage aborts and releases victim.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 330f, Loadouts.Ikki);
                var r = BrunoR.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);

                sim.ApplyModifier<StunModifier>(bruno, enemy, 0.5f);
                sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Stunning Bruno must abort R barrage");
                Assert.IsNull(BrunoRushHoldModifier.Of(enemy), "Victim hold must be removed immediately on owner stun");
            }

            // 2) Stand stun mid-barrage aborts and releases victim.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 330f, Loadouts.Ikki);
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);

                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);
                sim.ApplyModifier<StunModifier>(stand, enemy, 0.5f);
                sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Stunning Sticky Fingers must abort R barrage");
                Assert.IsNull(BrunoRushHoldModifier.Of(enemy), "Victim hold must be removed on Stand stun");
            }

            // 3) Basic debuff dispel on victim releases them and aborts barrage.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 330f, Loadouts.Ikki);
                var r = BrunoR.Of(bruno);
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);

                sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
                sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Dispelling victim must end R barrage");
                Assert.IsNull(BrunoRushHoldModifier.Of(enemy), "BrunoRushHoldModifier must be dispellable by debuff dispel");
            }
        }

        [Test]
        public void Snapshot_RoundTripsActiveRushState_InDashingAndBarragePhases()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.MetalBat);
            var r = BrunoR.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), enemy.Position)));

            // Step into Dashing phase and round-trip snapshot.
            bool checkedDash = false;
            for (int i = 0; i < TestTime.Ticks(0.30f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.Dashing)
                {
                    checkedDash = true;
                    AssertSnapshotMatches(sim);
                    break;
                }
            }
            Assert.IsTrue(checkedDash, "Must observe Dashing phase");

            // Step into Barrage phase and round-trip snapshot.
            bool checkedBarrage = false;
            for (int i = 0; i < TestTime.Ticks(0.60f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.Barrage && r.BarrageHitsDone >= 3)
                {
                    checkedBarrage = true;
                    AssertSnapshotMatches(sim);
                    break;
                }
            }
            Assert.IsTrue(checkedBarrage, "Must observe Barrage phase");
            // Step through finisher so RootModifier and LeashGraceRemaining are active, then round-trip snapshot!
            bool checkedPostFinisher = false;
            for (int i = 0; i < TestTime.Ticks(2.1f); i++)
            {
                sim.Step();
                if (r.Phase == BrunoRPhase.None && enemy.IsRooted)
                {
                    checkedPostFinisher = true;
                    AssertSnapshotMatches(sim);
                    break;
                }
            }
            Assert.IsTrue(checkedPostFinisher, "Must observe post-finisher RootModifier + LeashGraceRemaining");
        }

        static void AssertSnapshotMatches(Simulation src)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w);
            ms.Position = 0;
            var dst = new Simulation();
            using (var r = new BinaryReader(ms))
                dst.ReadState(r);

            var srcR = BrunoR.Of(src.Units[0]);
            var dstR = BrunoR.Of(dst.Units[0]);
            var srcStand = BrunoStandController.Of(src.Units[0]);
            var dstStand = BrunoStandController.Of(dst.Units[0]);
            Assert.AreEqual(srcR.Phase, dstR.Phase);
            Assert.AreEqual(srcR.VictimId, dstR.VictimId);
            Assert.AreEqual(srcR.BarrageHitsDone, dstR.BarrageHitsDone);
            Assert.AreEqual(srcR.PhaseElapsed, dstR.PhaseElapsed, 1e-4f);
            if (srcR.Phase != BrunoRPhase.None)
            {
                Assert.AreEqual(srcR.VictimPos.X, dstR.VictimPos.X, 1e-3f);
                Assert.AreEqual(srcR.VictimPos.Y, dstR.VictimPos.Y, 1e-3f);
                Assert.AreEqual(srcR.RushDir.X, dstR.RushDir.X, 1e-3f);
                Assert.AreEqual(srcR.RushDir.Y, dstR.RushDir.Y, 1e-3f);
            }
            Assert.AreEqual(srcStand.LeashGraceRemaining, dstStand.LeashGraceRemaining, 1e-4f);
            Assert.AreEqual(src.Units[1].IsRooted, dst.Units[1].IsRooted);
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
        public void Lvl1Shield_BlocksLvl1InterruptOnBrunoOrStand_PiercedByLvl2_AndClearsOnFinishOrInterrupt()
        {
            // 1) LVL 1 hits on Bruno (during cast & barrage) and on Stand (during barrage) are blocked; shields clear on natural finish.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl1 = interrupter.AddAbility(new TestLvlStrike { Level = 1, RawDamage = 200f, StunDuration = 0.8f });
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);

                Assert.AreEqual(1, r.ShieldLevel);
                Assert.AreEqual(1, r.EffectiveShieldLevel(bruno));
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                sim.Step();
                sim.Step();
                Assert.AreSame(r, bruno.Casting, "Precondition: Bruno must be casting R");
                Assert.IsTrue(HasNonPersistentDefense(bruno), "Bruno must have LVL 1 shield during R cast");

                // LVL 1 attack + stun during R cast is blocked cleanly.
                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreSame(r, bruno.Casting, "LVL 1 hit must not interrupt Bruno R cast");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);
                Assert.IsFalse(bruno.IsStunned);

                // Step into Barrage phase.
                for (int i = 0; i < TestTime.Ticks(0.45f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);
                Assert.IsTrue(HasNonPersistentDefense(bruno), "Bruno must carry LVL 1 shield during Barrage");
                Assert.IsTrue(HasNonPersistentDefense(stand), "Sticky Fingers must carry LVL 1 shield during Barrage");

                // LVL 1 hit on Bruno during Barrage is blocked.
                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "LVL 1 hit on Bruno must not interrupt Ari Rush");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);
                Assert.IsFalse(bruno.IsStunned);

                // LVL 1 hit on Stand during Barrage is blocked.
                Assert.IsTrue(sim.IssueCast(interrupter, lvl1, CastTarget.On(stand)));
                sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase, "LVL 1 hit on Stand must not interrupt Ari Rush");
                Assert.AreEqual(2000f, bruno.Health, 1e-2f);
                Assert.IsFalse(stand.IsStunned);

                // Let Ari Rush finish naturally -> shields must be removed from BOTH Bruno and Stand.
                for (int i = 0; i < TestTime.Ticks(2.2f) && r.Phase != BrunoRPhase.None; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.None, r.Phase);
                Assert.IsFalse(HasNonPersistentDefense(bruno), "Bruno shield must clear after Ari Rush finishes");
                Assert.IsFalse(HasNonPersistentDefense(stand), "Stand shield must clear after Ari Rush finishes");
            }

            // 2) LVL 2 hit on Bruno during Barrage pierces LVL 1 shield, interrupts Ari Rush, and clears both shields.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(bruno)));
                sim.Step();
                Assert.AreEqual(BrunoRPhase.None, r.Phase, "LVL 2 attack must pierce Bruno's LVL 1 shield and abort Ari Rush");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsTrue(bruno.IsStunned);
                Assert.IsNull(BrunoRushHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno), "Bruno shield must be gone after pierce");
                Assert.IsFalse(HasNonPersistentDefense(stand), "Stand shield must clear when Bruno is interrupted");
            }

            // 3) LVL 2 hit on Stand during Barrage pierces Stand's LVL 1 shield, interrupts Ari Rush, and clears Bruno's shield.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(stand)));
                sim.Step();
                Assert.AreEqual(BrunoRPhase.None, r.Phase, "LVL 2 attack must pierce Stand's LVL 1 shield and abort Ari Rush");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsTrue(stand.IsStunned);
                Assert.IsNull(BrunoRushHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno), "Bruno shield must clear when Stand is interrupted");
                Assert.IsFalse(HasNonPersistentDefense(stand), "Stand shield must be gone after pierce");
            }

            // 4) LVL 2 hit on Bruno during Cast pierces cast shield and interrupts the cast cleanly.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var interrupter = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 330f);
                var lvl2 = interrupter.AddAbility(new TestLvlStrike { Level = 2, RawDamage = 200f, StunDuration = 0.8f });
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                sim.Step();
                Assert.AreSame(r, bruno.Casting);
                var stand = standCtrl.GetActiveStand(sim);

                Assert.IsTrue(sim.IssueCast(interrupter, lvl2, CastTarget.On(bruno)));
                sim.Step();
                Assert.IsNull(bruno.Casting, "Piercing LVL 1 cast shield + stunning must interrupt Bruno R cast");
                Assert.IsTrue(bruno.IsStunned);
                Assert.AreEqual(BrunoRPhase.None, r.Phase);
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }
        }

        [Test]
        public void Lvl1Shield_BypassedByLiShuwenTargetedSpells_W_R_T_OnBrunoAndStand()
        {
            // 1) Li Shuwen W (unit-target, LVL 0) during Bruno R Cast windup -> bypasses LVL 1 shield, deals damage, stuns & cancels cast.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-120f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var r = BrunoR.Of(bruno);
                var w = LiShuwenW.Of(shuwen);
                int wIdx = IndexOfAbility(shuwen, w);

                // Start Shuwen W slightly before Bruno R so W lands squarely during R's 0.16 s cast windup.
                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(wIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(0.10f); i++) sim.Step();
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                sim.Step();
                Assert.AreSame(r, bruno.Casting, "Precondition: Bruno must be casting R with LVL 1 cast shield");
                Assert.IsTrue(HasNonPersistentDefense(bruno));

                for (int i = 0; i < TestTime.Ticks(0.16f); i++) sim.Step();
                Assert.IsNull(bruno.Casting, "Li Shuwen W must pierce Bruno R cast LVL 1 shield and cancel the cast");
                Assert.AreEqual(BrunoRPhase.None, r.Phase);
                Assert.Less(bruno.Health, 2000f, "Li Shuwen W must deal damage through LVL 1 cast shield");
                Assert.IsFalse(HasNonPersistentDefense(bruno));
            }

            // 2) Li Shuwen W (unit-target) during Bruno R Barrage on Bruno -> bypasses LVL 1 shield, stuns, aborts R, releases victim.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-120f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var r = BrunoR.Of(bruno);
                int wIdx = IndexOfAbility(shuwen, LiShuwenW.Of(shuwen));

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);
                Assert.IsTrue(HasNonPersistentDefense(bruno));

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(wIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(0.30f); i++) sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Li Shuwen W must interrupt Bruno R barrage through LVL 1 shield");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoRushHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
            }

            // 3) Li Shuwen R (unit-target, LVL 0, 0 stun + knockback) during Bruno R Barrage on Bruno AND on Stand -> bypasses LVL 1 shield & aborts R.
            foreach (bool targetStand in new[] { false, true })
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-110f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var r = BrunoR.Of(bruno);
                var standCtrl = BrunoStandController.Of(bruno);
                int shuRIdx = IndexOfAbility(shuwen, LiShuwenR.Of(shuwen));

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);
                var stand = standCtrl.GetActiveStand(sim);
                Assert.IsNotNull(stand);
                var target = targetStand ? stand : bruno;
                if (targetStand)
                    shuwen.Position = stand.Position + new Vector2(-110f, 0f);

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(shuRIdx, target.Id, target.Position)));
                for (int i = 0; i < TestTime.Ticks(0.65f); i++) sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, $"Li Shuwen R targeting {(targetStand ? "Stand" : "Bruno")} must break through LVL 1 shield and abort Ari Rush");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoRushHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
                Assert.IsFalse(HasNonPersistentDefense(stand));
            }

            // 4) Li Shuwen T (unit-target, LVL 0) during Bruno R Barrage -> bypasses LVL 1 shield, stuns & aborts R.
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var victim = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f, Loadouts.Ikki);
                var shuwen = sim.Spawn(1, new Vector2(-100f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var r = BrunoR.Of(bruno);
                int shuTIdx = IndexOfAbility(shuwen, LiShuwenT.Of(shuwen));

                Assert.IsTrue(sim.Apply(bruno, Order.Cast(IndexOfR(bruno), victim.Position)));
                for (int i = 0; i < TestTime.Ticks(0.50f) && r.Phase != BrunoRPhase.Barrage; i++) sim.Step();
                Assert.AreEqual(BrunoRPhase.Barrage, r.Phase);

                Assert.IsTrue(sim.Apply(shuwen, Order.CastOn(shuTIdx, bruno.Id, bruno.Position)));
                for (int i = 0; i < TestTime.Ticks(1.15f); i++) sim.Step();

                Assert.AreEqual(BrunoRPhase.None, r.Phase, "Li Shuwen T must pierce Bruno R LVL 1 shield and abort Ari Rush");
                Assert.Less(bruno.Health, 2000f);
                Assert.IsNull(BrunoRushHoldModifier.Of(victim));
                Assert.IsFalse(HasNonPersistentDefense(bruno));
            }
        }
    }
}
