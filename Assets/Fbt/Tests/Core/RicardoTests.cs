using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class RicardoTests
    {
        static MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public static void LoadData()
        {
            TestData.EnsureNpcLoaded();
            fuyukiNav = TestData.FuyukiNav();
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        static Unit SpawnRic(Simulation sim, Vector2 pos, int team = 0) =>
            sim.Spawn(team, pos, 2100f, 320f, Loadouts.Ricardo);

        static Unit SpawnIkki(Simulation sim, Vector2 pos, int team = 1, float hp = 5000f) =>
            sim.Spawn(team, pos, hp, 320f, Loadouts.Ikki);

        static (Simulation sim, Unit ric, Unit enemy) Pair(float enemyX = 200f, float enemyHp = 5000f)
        {
            var sim = new Simulation();
            return (sim, SpawnRic(sim, Vector2.Zero), SpawnIkki(sim, new Vector2(enemyX, 0f), hp: enemyHp));
        }

        static (Simulation sim, Unit ric, Unit enemy) NavPair(Vector2 ricPos, Vector2 enemyPos, float enemyHp = 5000f)
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            return (sim, SpawnRic(sim, ricPos), SpawnIkki(sim, enemyPos, hp: enemyHp));
        }

        static byte[] Snapshot(Simulation sim)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static void Unlock(Simulation sim, Unit hero, TalentTier tier, int nodeIndex)
        {
            Assert.IsTrue(sim.AddTalentCurrency(hero, tier, 1));
            Assert.IsTrue(sim.UnlockTalent(hero, nodeIndex), $"Failed to unlock talent node {nodeIndex}.");
        }

        static float MaxStunRemaining(Unit unit)
        {
            float best = 0f;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is StunModifier s && s.Remaining > best) best = s.Remaining;
            return best;
        }

        static float SamplePeakStun(Simulation sim, Unit unit, double seconds)
        {
            float peak = 0f;
            for (int i = 0; i < TestTime.Ticks(seconds); i++)
            {
                sim.Step();
                peak = Math.Max(peak, MaxStunRemaining(unit));
            }
            return peak;
        }

        static RoundRuleViewState GetRuleState(Simulation sim, Unit ric)
        {
            Assert.IsTrue(((IRoundRuleAbility)RicardoD.Of(ric)).TryGetRoundRuleState(sim, ric, out var state));
            return state;
        }

        static Vector2 FindOpenArenaOrigin(MapNavGrid nav)
        {
            for (int r = 4; r < nav.Height - 10; r++)
            for (int c = 4; c < nav.Width - 18; c++)
            {
                var s = nav.CellCenter(c, r);
                if (nav.ZoneId(s.X, s.Y) != MapNavGrid.ZoneArena || !nav.IsWalkablePoint(s.X, s.Y)) continue;
                bool clear = true;
                for (int dy = 0; dy <= 256; dy += 64)
                {
                    var p0 = new Vector2(s.X, s.Y + dy);
                    var p1 = new Vector2(s.X + 860f, s.Y + dy);
                    if (!nav.IsWalkablePoint(p0.X, p0.Y) || !nav.IsWalkablePoint(p1.X, p1.Y)
                        || !nav.TraceDashSegment(p0, p1, out _)) { clear = false; break; }
                }
                if (clear && nav.TraceDashSegment(s, new Vector2(s.X + 860f, s.Y + 256f), out _))
                    return s;
            }
            Assert.Fail("Expected an open walkable 860x256 corridor in Fuyuki ZoneArena.");
            return default;
        }

        static bool TryFindSolidWallPair(MapNavGrid nav, out Vector2 start, out Vector2 across, out float barrierX)
        {
            for (int r = 10; r < nav.Height - 10; r += 2)
            for (int c = 10; c < nav.Width - 12; c += 2)
            {
                var a = nav.CellCenter(c, r);
                if (nav.ZoneId(a.X, a.Y) != MapNavGrid.ZoneArena || !nav.IsWalkablePoint(a.X, a.Y)) continue;
                for (int sep = 3; sep <= 7; sep++)
                {
                    var b = nav.CellCenter(c + sep, r);
                    if (nav.ZoneId(b.X, b.Y) != MapNavGrid.ZoneArena || !nav.IsWalkablePoint(b.X, b.Y)) continue;
                    if (nav.TraceDashSegment(a, b, out var stop)) continue;
                    float maxStopX = stop.X;
                    bool solidBand = true;
                    for (int dr = -6; dr <= 6; dr++)
                    {
                        var pa = nav.CellCenter(c, r + dr);
                        var pb = nav.CellCenter(c + sep, r + dr);
                        if (nav.TraceDashSegment(pa, pb, out var s)) { solidBand = false; break; }
                        if (Math.Abs(dr) <= 2 && MathF.Abs(s.X - stop.X) > 32f) { solidBand = false; break; }
                        if (s.X > maxStopX) maxStopX = s.X;
                    }
                    if (solidBand && maxStopX < b.X - 48f) { start = a; across = b; barrierX = maxStopX + 16f; return true; }
                }
            }
            start = across = default;
            barrierX = 0f;
            return false;
        }

        static void FindWestWallSlamSpot(MapNavGrid nav, out Vector2 ricPos, out Vector2 enemyPos)
        {
            for (int r = 8; r < nav.Height - 8; r += 2)
            for (int c = 8; c < nav.Width - 12; c += 2)
            {
                var e = nav.CellCenter(c, r);
                if (nav.ZoneId(e.X, e.Y) != MapNavGrid.ZoneArena
                    || !nav.IsWalkablePoint(e.X, e.Y) || !nav.IsDashTraversablePoint(e.X, e.Y)) continue;
                if (nav.TraceDashSegment(e, e + new Vector2(-200f, 0f), out var stop)) continue;
                float distToWall = e.X - stop.X;
                if (distToWall < 48f || distToWall > 180f) continue;

                var ric = e + new Vector2(115f, 0f);
                if (nav.ZoneId(ric.X, ric.Y) != MapNavGrid.ZoneArena
                    || !nav.IsWalkablePoint(ric.X, ric.Y) || !nav.IsDashTraversablePoint(ric.X, ric.Y)) continue;
                if (!nav.TraceDashSegment(ric, e, out _) || !nav.TraceDashSegment(e, e + new Vector2(95f, 0f), out _)) continue;
                if (!nav.IsTraversableInZone(e.X + 95f, e.Y, MapNavGrid.ZoneArena)) continue;
                ricPos = ric;
                enemyPos = e;
                return;
            }
            Assert.Fail("Expected a west-wall slam spot in Fuyuki ZoneArena.");
            ricPos = enemyPos = default;
        }

        [Test]
        public void Spawn_LoadsRicardoKvStatsAndEightSlotKit()
        {
            var kv = HeroData.Hero(Loadouts.RicardoHero);
            Assert.AreEqual(2100f, Kv1.Float(kv, "StatusHealth", 0f), 0.1f);
            Assert.AreEqual(320f, Kv1.Float(kv, "MovementSpeed", 0f), 0.1f);
            Assert.AreEqual(25f, Kv1.Float(kv, "MagicalResistance", 0f), 0.1f);

            var sim = new Simulation();
            var ric = SpawnRic(sim, Vector2.Zero);

            Assert.AreEqual(2100f, ric.MaxHealth, 0.1f);
            Assert.AreEqual(72f, ric.Strength, 0.1f);
            Assert.AreEqual(42f, ric.Agility, 0.1f);
            Assert.AreEqual(30f, ric.Intelligence, 0.1f);
            Assert.AreEqual(320f, ric.MoveSpeed, 0.1f);
            Assert.AreEqual(0.25f, ric.MagicResistance, 0.001f);
            Assert.AreEqual(8, Loadouts.Slots(Loadouts.Ricardo).Count);
            Assert.IsNotNull(RicardoQ.Of(ric)); Assert.IsNotNull(RicardoW.Of(ric));
            Assert.IsNotNull(RicardoE.Of(ric)); Assert.IsNotNull(RicardoD.Of(ric));
            Assert.IsNotNull(RicardoDFamily.Of(ric)); Assert.IsNotNull(RicardoDMiddle.Of(ric));
            Assert.IsNotNull(RicardoF.Of(ric)); Assert.IsNotNull(RicardoR.Of(ric));
            Assert.IsNotNull(RicardoT.Of(ric)); Assert.IsNotNull(RicardoCombo.Of(ric));
            Assert.AreSame(RicardoD.Of(ric), sim.ActiveForm(ric, 3));
            Assert.AreSame(RicardoT.Of(ric), sim.ActiveForm(ric, 6));
            Assert.AreSame(TalentCatalog.RicardoTree, TalentCatalog.TreeForHero(Loadouts.Ricardo));
            Assert.AreEqual(ItemId.RicardoRelic, ItemCatalog.RelicForHero(Loadouts.Ricardo));
        }

        [Test]
        public void PassiveD_StacksFromOwnAndAllyDamage_ScalesStr_DecaysAtTenStacks_AndAppliesStrengthBleed()
        {
            var sim = new Simulation();
            var ric = SpawnRic(sim, Vector2.Zero);
            var nearAlly = SpawnIkki(sim, new Vector2(300f, 0f), team: 0, hp: 2000f);
            var farAlly = SpawnIkki(sim, new Vector2(900f, 0f), team: 0, hp: 2000f);
            var enemy1 = SpawnIkki(sim, new Vector2(180f, 0f), hp: 4000f);
            var enemy2 = SpawnIkki(sim, new Vector2(400f, 0f), hp: 4000f);
            var d = RicardoD.Of(ric);

            // 1. Every 200 enemy damage to Ricardo grants +1 stack (+2 STR/stack) and a non-stacking Mark (MaxStacks = 1).
            sim.ApplyDamage(enemy1, ric, 450f, isDirect: true);
            Assert.AreEqual(2, d.Stacks);
            Assert.AreEqual(76f, ric.Strength, 0.01f);
            var mark1 = RicardoVendettaModifier.Of(enemy1, ric);
            Assert.IsNotNull(mark1);
            Assert.AreEqual(1, mark1.Stacks);
            Assert.AreEqual(1, mark1.MaxStacks);

            sim.ApplyDamage(enemy1, ric, 200f, isDirect: true);
            Assert.AreEqual(3, d.Stacks);
            Assert.AreEqual(78f, ric.Strength, 0.01f);
            Assert.AreEqual(1, mark1.Stacks, "Mark does not stack by default.");

            // 2. Ally damage outside 600 u grants 0 stacks; inside radius grants +1 per 200 dmg + non-stacking Mark.
            sim.ApplyDamage(enemy2, farAlly, 450f, isDirect: true);
            Assert.AreEqual(3, d.Stacks);
            Assert.IsNull(RicardoVendettaModifier.Of(enemy2, ric));

            sim.ApplyDamage(enemy2, nearAlly, 220f, isDirect: true);
            Assert.AreEqual(4, d.Stacks);
            Assert.AreEqual(80f, ric.Strength, 0.01f);
            var mark2 = RicardoVendettaModifier.Of(enemy2, ric);
            Assert.IsNotNull(mark2);
            Assert.AreEqual(1, mark2.Stacks);
            Assert.AreEqual(1, mark2.MaxStacks);

            // 3. At 10 stacks: 10 s decay timer resets Stacks to 0 unless refreshed by taking damage before 10 s.
            d.GrantStacks(sim, ric, 10);
            Assert.AreEqual(10, d.Stacks);
            Assert.AreEqual(92f, ric.Strength, 0.01f);
            Assert.AreEqual(10f, d.MaxStackDecayRemaining, 0.05f);

            Run(sim, 6.0);
            Assert.AreEqual(10, d.Stacks);
            Assert.AreEqual(4.0f, d.MaxStackDecayRemaining, 0.15f);

            sim.ApplyDamage(enemy1, ric, 50f, isDirect: true);
            Assert.AreEqual(10.0f, d.MaxStackDecayRemaining, 0.15f, "Damage before 10 s refreshes decay timer.");

            Run(sim, 6.0);
            Assert.AreEqual(10, d.Stacks);
            Run(sim, 4.2);
            Assert.AreEqual(0, d.Stacks, "10 s without taking damage resets full stacks to 0.");
            Assert.AreEqual(0f, d.MaxStackDecayRemaining, 0.01f);
            Assert.AreEqual(72f, ric.Strength, 0.01f);

            // 4. Shared VespaBleedModifier scales with Strength (not Agility) and procs on target skill cast (-2 stacks).
            d.ApplyBleed(sim, ric, enemy1, baseStacks: 4);
            var bleed = VespaBleedModifier.Of(enemy1);
            Assert.IsNotNull(bleed);
            Assert.IsTrue(bleed.ScaleWithStrength);
            Assert.AreEqual(4, bleed.Stacks);

            float hpBefore = enemy1.Health;
            float expectedBleedNet = ric.Strength * d.BleedStrMultiplier * 4 * (1f - enemy1.MagicResistance);
            Assert.IsTrue(sim.Apply(enemy1, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(2, bleed.Stacks, "Casting a skill reduces Bleed stacks by 2.");
            Assert.AreEqual(expectedBleedNet, hpBefore - enemy1.Health, 0.5f);
        }

        [Test]
        public void Q_RecastChainScalesWithStacksAndDontResist_AndFinishingKickWallSlamsWithCrushingImpact()
        {
            static void RunQChain(Simulation sim, Unit ric, Unit enemy, int stacks, int expectedHits)
            {
                var d = RicardoD.Of(ric);
                var q = RicardoQ.Of(ric);
                d.ClearStacksFromSelfViolation();
                if (stacks > 0) d.GrantStacks(sim, ric, stacks);
                q.CooldownRemaining = 0f;
                ric.Position = Vector2.Zero;
                enemy.Position = new Vector2(90f, 0f);
                enemy.modifiers.Clear();
                enemy.Knockback = null;

                Assert.AreEqual(expectedHits, q.MaxHitsFor(ric));
                for (int step = 1; step <= expectedHits; step++)
                {
                    Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position)), $"Q cast #{step}/{expectedHits} failed.");
                    Run(sim, 0.12);
                    if (step < expectedHits)
                    {
                        Assert.IsFalse(enemy.IsStunned, $"Non-final Q punch #{step}/{expectedHits} must not stun.");
                    }
                    else
                    {
                        Assert.IsTrue(enemy.IsStunned, "Final Q finishing kick must stun.");
                    }
                    Run(sim, 0.22);
                    if (step < expectedHits)
                    {
                        Assert.AreEqual(step, q.ChainStep);
                        Assert.IsTrue(q.InRecastWindow);
                        Assert.AreEqual(0f, q.CooldownRemaining, 0.01f);
                    }
                    else
                    {
                        Assert.AreEqual(0, q.ChainStep);
                        Assert.IsTrue(q.ChainHitFinal);
                        Assert.Greater(q.CooldownRemaining, 5.0f);
                    }
                }
            }

            // 1. Base: 2 casts (0..4 stacks), 3 casts (5+ stacks); DontResist: 3 / 4 / 5 at 0 / 5+ / 10 stacks.
            {
                var (sim, ric, enemy) = Pair(90f, 8000f);

                RunQChain(sim, ric, enemy, stacks: 0, expectedHits: 2);
                Assert.IsTrue(VespaBleedModifier.Of(enemy).ScaleWithStrength);
                RunQChain(sim, ric, enemy, stacks: 5, expectedHits: 3);

                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.DontResist);
                RunQChain(sim, ric, enemy, stacks: 0, expectedHits: 3);
                RunQChain(sim, ric, enemy, stacks: 5, expectedHits: 4);
                RunQChain(sim, ric, enemy, stacks: 10, expectedHits: 5);

                // Mid-chain stack drop: final currently available hit is always the finishing kick.
                var d = RicardoD.Of(ric); var q = RicardoQ.Of(ric);
                d.ClearStacksFromSelfViolation(); d.GrantStacks(sim, ric, 5);
                q.CooldownRemaining = 0f; ric.Position = Vector2.Zero; enemy.Position = new Vector2(90f, 0f);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position))); Run(sim, 0.34);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position))); Run(sim, 0.34);
                Assert.IsFalse(q.IsFinalKickNext(ric));
                d.ClearStacksFromSelfViolation();
                Assert.IsTrue(q.IsFinalKickNext(ric));
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position))); Run(sim, 0.34);
                Assert.AreEqual(0, q.ChainStep); Assert.IsTrue(q.ChainHitFinal);
            }

            // 2. Finishing kick wall-slam bonus damage + stun, boosted by CrushingImpact (+35% dmg, +0.25 s stun).
            FindWestWallSlamSpot(fuyukiNav, out var wallRicPos, out var wallEnemyPos);
            var open = FindOpenArenaOrigin(fuyukiNav);

            (float dmg, float peakStun) RunTwoHitQ(Vector2 startRic, Vector2 startEnemy, bool crushingImpact)
            {
                var (sim, ric, enemy) = NavPair(startRic, startEnemy);
                if (crushingImpact) Unlock(sim, ric, TalentTier.White, RicardoTalents.CrushingImpact);
                var aim = startEnemy + (startEnemy - startRic) * 4f;
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, aim)));
                Run(sim, 0.34);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, aim)));
                float peakStun = SamplePeakStun(sim, enemy, 0.50);
                return (5000f - enemy.Health, peakStun);
            }

            var (openDmg, openStun) = RunTwoHitQ(open, open + new Vector2(105f, 0f), false);
            var (wallDmg, wallStun) = RunTwoHitQ(wallRicPos, wallEnemyPos, false);
            var (crushDmg, crushStun) = RunTwoHitQ(wallRicPos, wallEnemyPos, true);

            var qRef = RicardoQ.FromData();
            float ikkiMr = 1f - SpawnIkki(new Simulation(), Vector2.Zero).MagicResistance;
            float expectedWallBonus = 72f * qRef.WallSlamDamageMultiplier * ikkiMr;
            float expectedCrushExtra = expectedWallBonus * (RicardoTalents.CrushingImpactWallDamagePct / 100f);

            Assert.AreEqual(expectedWallBonus, wallDmg - openDmg, 1.5f);
            Assert.Less(openStun, 0.55f);
            Assert.GreaterOrEqual(wallStun, qRef.WallSlamStun - 0.05f);
            Assert.AreEqual(expectedCrushExtra, crushDmg - wallDmg, 1.5f);
            Assert.GreaterOrEqual(crushStun, qRef.WallSlamStun + RicardoTalents.CrushingImpactWallStunBonus - 0.06f);
        }

        [Test]
        public void W_SteerableDashGrab_CompletesThreeHitDriveAndAppliesSlowAndStrengthBleed()
        {
            var (sim, ric, enemy) = Pair(260f, 3000f);
            var w = RicardoW.Of(ric);

            Assert.IsTrue(sim.Apply(ric, Order.Cast(1, new Vector2(600f, 0f))));
            Run(sim, 0.25);
            Assert.AreEqual(RicardoWStage.Driving, w.Stage);
            Assert.IsTrue(sim.Apply(ric, Order.Aim(new Vector2(600f, 400f))));
            Run(sim, 1.50);

            float expectedDmg = (w.Hit12DamageMultiplier * 2f + w.Hit3DamageMultiplier) * 72f * (1f - enemy.MagicResistance);
            Assert.AreEqual(3000f - expectedDmg, enemy.Health, 1.0f);
            Assert.IsNotNull(RicardoSlowModifier.Of(enemy));
            Assert.IsTrue(VespaBleedModifier.Of(enemy).ScaleWithStrength);
            Assert.AreEqual(3, VespaBleedModifier.Of(enemy).Stacks);
            Assert.AreEqual(RicardoWStage.None, w.Stage);
        }

        [Test]
        public void E_BehindDashAndEmpoweredWallSlam_AndBrushItOffRegenAndTerrainPointDash()
        {
            // 1. Base unit-target E dashes behind enemy, strikes once, and rejects ground point without BrushItOff.
            {
                var (sim, ric, enemy) = Pair(300f, 3000f);
                enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
                var e = RicardoE.Of(ric);

                Assert.AreEqual(0f, e.Hit1Stun, 1e-4f);
                Assert.IsFalse(sim.Apply(ric, Order.Cast(2, new Vector2(300f, 200f))));
                Assert.IsTrue(sim.Apply(ric, Order.CastOn(2, enemy.Id, enemy.Position)));
                float hit1PeakStun = SamplePeakStun(sim, enemy, 0.70);

                Assert.AreEqual(RicardoEStage.None, e.Stage);
                Assert.AreEqual(0f, hit1PeakStun, 1e-4f, "First E strike must not stun.");
                Assert.Greater(ric.Position.X, enemy.Position.X + 40f, "E dashes behind enemy.");
                Assert.AreEqual(3000f - 72f * e.Hit1DamageMultiplier * (1f - enemy.MagicResistance), enemy.Health, 1.0f);
                Assert.AreEqual(300f, enemy.Position.X, 1.0f, "Unempowered E does not push target.");
                Assert.IsTrue(VespaBleedModifier.Of(enemy).ScaleWithStrength);
            }

            // 2. Marked E (< 10 stacks): strikes twice, consumes mark, pushes into wall for wall slam bonus + stun.
            FindWestWallSlamSpot(fuyukiNav, out var wallRicPos, out var wallEnemyPos);
            {
                var (sim, ric, enemy) = NavPair(wallRicPos, wallEnemyPos);
                enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
                var e = RicardoE.Of(ric);
                RicardoD.Of(ric).ApplyVendettaMark(sim, ric, enemy);

                Assert.IsTrue(sim.Apply(ric, Order.CastOn(2, enemy.Id, enemy.Position)));
                float peakStun = SamplePeakStun(sim, enemy, 1.10);

                Assert.AreEqual(RicardoEStage.None, e.Stage);
                Assert.IsNull(RicardoVendettaModifier.Of(enemy, ric), "Marked E at < 10 stacks consumes mark.");
                float expected = 72f * (e.Hit1DamageMultiplier + e.Hit2DamageMultiplier + e.WallSlamDamageMultiplier)
                    * (1f - enemy.MagicResistance);
                Assert.AreEqual(5000f - expected, enemy.Health, 1.5f);
                Assert.GreaterOrEqual(peakStun, e.WallSlamStun - 0.05f);
                Assert.Less(enemy.Position.X, wallEnemyPos.X - 20f);
                Assert.AreEqual(4, VespaBleedModifier.Of(enemy).Stacks);
            }

            // 3. 10-stack E (without Mark) still strikes twice and knocks enemy back.
            {
                var (sim, ric, enemy) = Pair(260f);
                enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
                RicardoD.Of(ric).GrantStacks(sim, ric, 10);
                var e = RicardoE.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.CastOn(2, enemy.Id, enemy.Position)));
                Run(sim, 1.00);
                float expected = ric.Strength * (e.Hit1DamageMultiplier + e.Hit2DamageMultiplier) * (1f - enemy.MagicResistance);
                Assert.AreEqual(5000f - expected, enemy.Health, 1.5f);
                Assert.Less(enemy.Position.X, 10f);
            }

            // 4. BrushItOff regeneration starts strictly above 75% HP. Point E crosses terrain with an 8 s cooldown.
            {
                Assert.IsTrue(TryFindSolidWallPair(fuyukiNav, out var wallStart, out var wallAcross, out float barrierX));
                var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
                var ric = SpawnRic(sim, wallStart);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.BrushItOff);

                ric.Health = ric.MaxHealth * 0.75f;
                float hp75 = ric.Health;
                Run(sim, 1.5);
                Assert.AreEqual(hp75, ric.Health, 0.01f);

                ric.Health = hp75 + 1f;
                Run(sim, 2.0);
                Assert.AreEqual(hp75 + 1f + ric.MaxHealth * (RicardoTalents.BrushItOffRegenPctPerSec / 100f) * 2.0f, ric.Health, 1.5f);

                var e = RicardoE.Of(ric);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(2, wallAcross)));
                Run(sim, 0.10);
                Assert.AreEqual(RicardoEStage.PointDash, e.Stage);
                Assert.IsTrue(ric.HasFreePathing);
                Assert.AreEqual(RicardoTalents.BrushItOffPointDashCooldown, e.CooldownRemaining, 0.20f);

                Run(sim, 0.50);
                Assert.AreEqual(RicardoEStage.None, e.Stage);
                Assert.Greater(ric.Position.X, barrierX, "Point-dash E must cross terrain.");
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(ric.Position.X, ric.Position.Y));
            }
        }

        [Test]
        public void F_StackScaledCounter_TiersAt0_5_10_AndMarkedAttackerExtendsStunAndResetsCooldown()
        {
            // 1. 0..4 stacks: missing-HP barrier, self-dispel, direct weak counter strike; F stays on CD.
            float unmarkedStun;
            float unmarkedDamage;
            int unmarkedBleed;
            {
                var (sim, ric, enemy) = Pair(400f, 4000f);
                ric.Health = 1100f; // 1000 missing HP -> 180 barrier
                sim.ApplyModifier<RicardoSlowModifier>(ric, enemy, 5f);
                var f = RicardoF.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.AreEqual(RicardoFStage.Guard, f.Stage);
                Assert.AreEqual(180f, RicardoBarrierModifier.Of(ric).CurrentAmount, 1.0f);

                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 250f, isDirect: true), 0.01f);
                Assert.AreEqual(RicardoFStage.CounterDash, f.Stage);
                Assert.IsTrue(ric.IsComboProtected);
                Assert.Greater(f.CooldownRemaining, 10f);

                unmarkedStun = SamplePeakStun(sim, enemy, 0.90);
                unmarkedDamage = 4000f - enemy.Health;
                Assert.AreEqual(RicardoFStage.None, f.Stage);
                Assert.IsNull(RicardoSlowModifier.Of(ric));
                Assert.AreEqual(72f * f.CounterDamageMultiplier * (1f - enemy.MagicResistance), unmarkedDamage, 1.0f);
                Assert.AreEqual(f.CounterStun, unmarkedStun, 0.05f);
                var bleed = VespaBleedModifier.Of(enemy);
                Assert.IsNotNull(bleed);
                unmarkedBleed = bleed.Stacks;
            }

            // 2. 5..9 stacks: executes free E on attacker without putting E on cooldown — strictly stronger than 0..4 stacks even unmarked.
            {
                var (sim, ric, enemy) = Pair(360f, 4000f);
                RicardoD.Of(ric).GrantStacks(sim, ric, 6);
                var e = RicardoE.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 250f, isDirect: true), 0.01f);
                Assert.AreEqual(RicardoEStage.BehindDash, e.Stage);
                Assert.AreEqual(0f, e.CooldownRemaining, 0.01f);

                float tier2Stun = SamplePeakStun(sim, enemy, 0.80);
                float tier2Damage = 4000f - enemy.Health;
                Assert.AreEqual(RicardoEStage.None, e.Stage);
                Assert.AreEqual(0f, e.CooldownRemaining, 0.01f);
                float expectedE = ric.Strength * e.Hit1DamageMultiplier * (1f - enemy.MagicResistance);
                Assert.AreEqual(expectedE, tier2Damage, 1.5f);
                Assert.AreEqual(RicardoF.CounterEBaseStun, tier2Stun, 0.05f);
                Assert.Greater(tier2Damage, unmarkedDamage * 1.4f, "6-stack counter E must deal noticeably more damage than 0-stack counter F.");
                Assert.Greater(tier2Stun, unmarkedStun + 0.05f, "6-stack counter E must stun longer than 0-stack counter F.");
                Assert.Greater(VespaBleedModifier.Of(enemy).Stacks, unmarkedBleed, "6-stack counter E must apply more bleed stacks than 0-stack counter F.");
            }

            // 3. 10 stacks: executes free T ground slam without putting T on cooldown.
            {
                var (sim, ric, enemy) = Pair(380f);
                RicardoD.Of(ric).GrantStacks(sim, ric, 10);
                var t = RicardoT.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 250f, isDirect: true), 0.01f);
                Assert.IsTrue(t.CounterSlamActive);
                Assert.AreEqual(0f, t.CooldownRemaining, 0.01f);

                Run(sim, 0.50);
                float expectedT = ric.Strength * (t.DamageMultiplier + t.MarkedBonusDamageMultiplier) * (1f - enemy.MagicResistance);
                Assert.AreEqual(5000f - expectedT, enemy.Health, 1.5f);
                Assert.AreEqual(0f, t.CooldownRemaining, 0.01f);
            }

            // 4. Marked attacker: consumes mark, extends stun, and resets F cooldown to 0.
            {
                var (sim, ric, enemy) = Pair(360f, 4000f);
                RicardoD.Of(ric).ApplyVendettaMark(sim, ric, enemy);
                var f = RicardoF.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 250f, isDirect: true), 0.01f);
                Assert.IsNull(RicardoVendettaModifier.Of(enemy, ric));
                Assert.AreEqual(0f, f.CooldownRemaining, 0.01f);

                float markedStun = SamplePeakStun(sim, enemy, 0.90);
                Assert.AreEqual(f.CounterStun + f.MarkBonusStun, markedStun, 0.06f);
                Assert.Greater(markedStun, unmarkedStun + 0.45f);
            }
        }

        [Test]
        public void R_SkyCarryDiveAndMissRefund_AndT_StandaloneShieldedSlamEmpoweredVsMarked()
        {
            // 1. R: miss refunds MissCooldown; grab elevates into SkyCarry, dives, and splashes.
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                var target = SpawnIkki(sim, new Vector2(240f, 0f));
                var bystander = SpawnIkki(sim, new Vector2(380f, 120f), hp: 4000f);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, new Vector2(-800f, 0f))));
                Run(sim, 0.65);
                Assert.AreEqual(RicardoRStage.None, r.Stage);
                Assert.LessOrEqual(r.CooldownRemaining, r.MissCooldown + 0.05f);
                Assert.Greater(r.CooldownRemaining, r.MissCooldown - 1.5f);

                r.CooldownRemaining = 0f;
                ric.Position = Vector2.Zero;
                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, new Vector2(600f, 0f))));
                float peakRicH = 0f, peakVicH = 0f;
                bool sawSkyCarry = false;
                for (int i = 0; i < TestTime.Ticks(2.20); i++)
                {
                    sim.Step();
                    peakRicH = Math.Max(peakRicH, sim.UnitHeight(ric));
                    peakVicH = Math.Max(peakVicH, sim.UnitHeight(target));
                    if (r.Stage == RicardoRStage.SkyCarry) { sawSkyCarry = true; sim.Apply(ric, Order.Aim(bystander.Position)); }
                }
                Assert.IsTrue(sawSkyCarry);
                Assert.Greater(peakRicH, 300f);
                Assert.Greater(peakVicH, peakRicH + 40f);
                Assert.AreEqual(RicardoRStage.None, r.Stage);
                Assert.IsNull(RicardoGrabHoldModifier.Of(target, ric));
                Assert.AreEqual(5000f - 72f * r.PrimaryDamageMultiplier * (1f - target.MagicResistance), target.Health, 1.5f);
                Assert.AreEqual(4000f - 72f * r.SplashDamageMultiplier * (1f - bystander.MagicResistance), bystander.Health, 1.5f);
                Assert.IsNotNull(VespaBleedModifier.Of(target));
                Assert.Greater(r.CooldownRemaining, r.MissCooldown + 10f);
            }

            // 2. T: standalone LVL 3 shielded slam (no T2 swap); marked target takes extra damage & longer stun.
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                var unmarked = SpawnIkki(sim, new Vector2(220f, 0f));
                var marked = SpawnIkki(sim, new Vector2(-220f, 0f));
                var d = RicardoD.Of(ric);
                var t = RicardoT.Of(ric);

                d.GrantStacks(sim, ric, 10);
                Assert.AreSame(t, sim.ActiveForm(ric, 6), "T is standalone with no T2 swap.");
                d.ClearStacksFromSelfViolation();

                d.ApplyVendettaMark(sim, ric, marked);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(6, Vector2.Zero)));
                Run(sim, 0.25);
                sim.ApplyModifier<StunModifier>(ric, unmarked, 0.5f, isDirect: true);
                Run(sim, 0.55);

                float unmarkedDmg = 5000f - unmarked.Health;
                float markedDmg = 5000f - marked.Health;
                Assert.AreEqual(72f * t.DamageMultiplier * (1f - unmarked.MagicResistance), unmarkedDmg, 1.5f);
                Assert.AreEqual(72f * (t.DamageMultiplier + t.MarkedBonusDamageMultiplier) * (1f - marked.MagicResistance), markedDmg, 1.5f);
                Assert.AreEqual(0.30f, t.StunDuration, 1e-4f);
                Assert.AreEqual(1.00f, t.MarkedStunDuration, 1e-4f);
                Assert.AreEqual(t.StunDuration, MaxStunRemaining(unmarked), 0.12f);
                Assert.AreEqual(t.MarkedStunDuration, MaxStunRemaining(marked), 0.12f);
                Assert.IsNull(RicardoVendettaModifier.Of(marked, ric));
                Assert.AreEqual(3, VespaBleedModifier.Of(marked).Stacks);
            }
        }

        [Test]
        public void Snapshot_RoundTripsFullRicardoAbilitiesStrictRulesAndModifiers()
        {
            var sim = new Simulation();
            sim.StartMatch(new Vector2(-5000f, 0f), new Vector2(5000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);

            // Lane 0 setup early so StrictRules (min 10 s delay) activates right after Lane 2 finishes Overload (8.2 s).
            var ric1 = SpawnRic(sim, Vector2.Zero);
            var ally1 = SpawnIkki(sim, new Vector2(250f, 0f), team: 0, hp: 2000f);
            var enemy1 = SpawnIkki(sim, new Vector2(110f, 0f));
            var enemy1b = SpawnIkki(sim, new Vector2(500f, 0f));
            Unlock(sim, ric1, TalentTier.Red, RicardoTalents.TheFamily);
            Unlock(sim, ric1, TalentTier.Yellow, RicardoTalents.StrictRules);
            Assert.IsTrue(sim.SelectRoundRule(ric1, RicardoTalents.RuleNoBeer, activationSeconds: RicardoTalents.StrictRuleMinActivationSeconds));

            // Lane 2: run Tatoos Overload to expiry for live RicardoTattooCrashModifier.
            var ric3 = SpawnRic(sim, new Vector2(0f, 8000f));
            Unlock(sim, ric3, TalentTier.Red, RicardoTalents.TheMiddle);
            Assert.IsTrue(sim.Apply(ric3, Order.Cast(3, Vector2.Zero)));
            Run(sim, 8.20);
            Assert.IsNotNull(RicardoTattooCrashModifier.Of(ric3));

            // Lane 0: stacks + mid-decay + active StrictRules + Q recast + FamilyGuard (1.0 s) + VespaBleed(ScaleWithStrength).
            var d1 = RicardoD.Of(ric1);
            d1.GrantStacks(sim, ric1, 10);
            d1.ApplyVendettaMark(sim, ric1, enemy1);
            d1.ApplyBleed(sim, ric1, enemy1, baseStacks: 4);
            Run(sim, 2.00);
            Assert.IsTrue(GetRuleState(sim, ric1).IsActive);
            Assert.IsTrue(sim.Apply(ric1, Order.CastOn(3, ally1.Id, ally1.Position)));
            Run(sim, 0.10);

            // Lane 1: Tatoos Overload active + E Strike1 empowered + 2/3 TheMiddle marks.
            var ric2 = SpawnRic(sim, new Vector2(0f, 4000f));
            var enemy2 = SpawnIkki(sim, new Vector2(240f, 4000f));
            Unlock(sim, ric2, TalentTier.Red, RicardoTalents.TheMiddle);
            RicardoD.Of(ric2).ApplyVendettaMark(sim, ric2, enemy2, 2);
            // Use a non-default bonus to catch snapshots that silently reconstruct from local KV.
            RicardoDMiddle.Of(ric2).MagicResistBonus = 0.11f;
            Assert.IsTrue(sim.Apply(ric2, Order.Cast(3, Vector2.Zero)));
            Run(sim, 0.10);

            // Lanes 3, 4, 5: R SkyCarry, G Holding -> ThrowFollow, F CounterDash.
            var ric4 = SpawnRic(sim, new Vector2(0f, 12000f));
            var enemy4 = SpawnIkki(sim, new Vector2(220f, 12000f));
            var ric5 = SpawnRic(sim, new Vector2(0f, 16000f));
            var enemy5 = SpawnIkki(sim, new Vector2(220f, 16000f));
            var enemy5b = SpawnIkki(sim, new Vector2(560f, 16000f));
            Assert.IsTrue(sim.GiveHeroRelic(ric5));
            var ric6 = SpawnRic(sim, new Vector2(0f, 20000f));
            var enemy6 = SpawnIkki(sim, new Vector2(550f, 20000f));
            RicardoD.Of(ric6).ApplyVendettaMark(sim, ric6, enemy6);

            Assert.IsTrue(sim.Apply(ric1, Order.Cast(0, enemy1.Position)));
            Assert.IsTrue(sim.Apply(ric2, Order.CastOn(2, enemy2.Id, enemy2.Position)));
            Assert.IsTrue(sim.Apply(ric4, Order.Cast(5, enemy4.Position)));
            Assert.IsTrue(sim.Apply(ric5, Order.Cast(7, enemy5.Position)));
            Run(sim, 0.16);
            Assert.IsTrue(sim.Apply(ric6, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.08);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy6, ric6, 200f, isDirect: true), 0.01f);
            Run(sim, 0.04);

            var q1 = RicardoQ.Of(ric1);
            var e2 = RicardoE.Of(ric2);
            var r4 = RicardoR.Of(ric4);
            var g5 = RicardoCombo.Of(ric5);
            var f6 = RicardoF.Of(ric6);
            Assert.AreEqual(1, q1.ChainStep);
            Assert.AreEqual(RicardoEStage.Strike1, e2.Stage);
            Assert.AreEqual(RicardoRStage.SkyCarry, r4.Stage);
            Assert.AreEqual(RicardoComboStage.Holding, g5.Stage);
            Assert.AreEqual(RicardoFStage.CounterDash, f6.Stage);

            // Snapshot 1 round-trip.
            var m1 = new Simulation(isAuthority: false);
            Restore(m1, Snapshot(sim));

            var mRic1 = m1.GetUnit(ric1.Id);
            Assert.AreEqual(d1.Stacks, RicardoD.Of(mRic1).Stacks);
            Assert.AreEqual(d1.MaxStackDecayRemaining, RicardoD.Of(mRic1).MaxStackDecayRemaining, 1e-4f);
            Assert.AreEqual(GetRuleState(sim, ric1).ActiveRemaining, GetRuleState(m1, mRic1).ActiveRemaining, 1e-4f);
            Assert.AreEqual(q1.ChainStep, RicardoQ.Of(mRic1).ChainStep);
            Assert.AreEqual(q1.RecastRemaining, RicardoQ.Of(mRic1).RecastRemaining, 1e-4f);
            Assert.AreEqual(RicardoFamilyGuardModifier.Of(ally1, ric1).Remaining, RicardoFamilyGuardModifier.Of(m1.GetUnit(ally1.Id), mRic1).Remaining, 1e-4f);
            var mBleed = VespaBleedModifier.Of(m1.GetUnit(enemy1.Id));
            Assert.IsTrue(mBleed.ScaleWithStrength && mBleed.Stacks == VespaBleedModifier.Of(enemy1).Stacks);

            var mRic2 = m1.GetUnit(ric2.Id);
            Assert.AreEqual(RicardoTattooOverloadModifier.Of(ric2).CooldownRate, RicardoTattooOverloadModifier.Of(mRic2).CooldownRate, 1e-4f);
            Assert.AreEqual(0.11f, RicardoTattooOverloadModifier.Of(mRic2).MagicResistAdd, 1e-4f);
            Assert.AreEqual(ric2.MagicResistance, mRic2.MagicResistance, 1e-4f);
            Assert.AreEqual(e2.Stage, RicardoE.Of(mRic2).Stage);
            Assert.AreEqual(e2.Empowered, RicardoE.Of(mRic2).Empowered);
            Assert.AreEqual(2, RicardoVendettaModifier.Of(m1.GetUnit(enemy2.Id), mRic2).Stacks);
            Assert.AreEqual(3, RicardoVendettaModifier.Of(m1.GetUnit(enemy2.Id), mRic2).MaxStacks);

            Assert.AreEqual(RicardoTattooCrashModifier.Of(ric3).Remaining, RicardoTattooCrashModifier.Of(m1.GetUnit(ric3.Id)).Remaining, 1e-4f);

            var mRic4 = m1.GetUnit(ric4.Id);
            Assert.AreEqual(r4.Stage, RicardoR.Of(mRic4).Stage);
            Assert.AreEqual(r4.VictimId, RicardoR.Of(mRic4).VictimId);
            Assert.AreEqual(r4.LandingPoint.X, RicardoR.Of(mRic4).LandingPoint.X, 0.01f);
            Assert.AreEqual(sim.UnitHeight(ric4), m1.UnitHeight(mRic4), 0.1f);
            Assert.IsNotNull(RicardoGrabHoldModifier.Of(m1.GetUnit(enemy4.Id), mRic4));

            var mRic5 = m1.GetUnit(ric5.Id);
            Assert.AreEqual(g5.Stage, RicardoCombo.Of(mRic5).Stage);
            Assert.AreEqual(g5.HoldRemaining, RicardoCombo.Of(mRic5).HoldRemaining, 1e-4f);
            Assert.IsTrue(RicardoCombo.Of(mRic5).UsedThisRound);

            var mRic6 = m1.GetUnit(ric6.Id);
            Assert.AreEqual(f6.Stage, RicardoF.Of(mRic6).Stage);
            Assert.AreEqual(f6.CounterHadMark, RicardoF.Of(mRic6).CounterHadMark);
            Assert.AreEqual(f6.CounterExtraStun, RicardoF.Of(mRic6).CounterExtraStun, 1e-4f);

            // Snapshot 2: recast G into ThrowFollow + StrictRules enemy penalty modifier.
            Assert.IsTrue(sim.Apply(ric5, Order.Cast(7, enemy5b.Position)));
            Assert.IsTrue(sim.TryAddItem(enemy1b, ItemId.CraftBeer) && sim.Apply(enemy1b, Order.UseItem(0)));
            Run(sim, 0.05);
            Assert.AreEqual(RicardoComboStage.ThrowFollow, g5.Stage);

            var m2 = new Simulation(isAuthority: false);
            Restore(m2, Snapshot(sim));

            var mG5Throw = RicardoCombo.Of(m2.GetUnit(ric5.Id));
            Assert.AreEqual(RicardoComboStage.ThrowFollow, mG5Throw.Stage);
            Assert.AreEqual(g5.LandingPoint.X, mG5Throw.LandingPoint.X, 0.01f);
            var thrown = m2.GetUnit(enemy5.Id);
            var mThrownHold = RicardoGrabHoldModifier.Of(thrown, m2.GetUnit(ric5.Id));
            Assert.IsTrue(mThrownHold.AllowKnockback && !mThrownHold.AllowSupportTeleport);
            Assert.IsTrue(thrown.IsStunned && thrown.IsTeleportLocked);
            var mRHold = RicardoGrabHoldModifier.Of(m1.GetUnit(enemy4.Id), m1.GetUnit(ric4.Id));
            Assert.IsNotNull(mRHold);
            Assert.IsTrue(mRHold.AllowSupportTeleport);
            Assert.IsTrue(GetRuleState(m2, m2.GetUnit(ric1.Id)).Violated);
            Assert.AreEqual(enemy1b.Id, GetRuleState(m2, m2.GetUnit(ric1.Id)).ViolatorUnitId);
            var mPen = RicardoStrictRulePenaltyModifier.Of(m2.GetUnit(enemy1b.Id));
            Assert.IsTrue(mPen.HasStrictMark && mPen.RevealsToEnemies && mPen.BlinkAvailable);
            Assert.AreEqual(RicardoStrictRulePenaltyModifier.Of(enemy1b).Remaining, mPen.Remaining, 1e-4f);
        }

        [Test]
        public void FuyukiNavmesh_ReworkedDashesAndLandingsRespectWallsAndSettleWalkable()
        {
            Assert.IsNotNull(fuyukiNav);
            Assert.IsTrue(fuyukiNav.IsLoaded);

            var houseEast = new Vector2(5350f, 3744f);
            var houseWest = new Vector2(4550f, 3744f);
            Assert.IsFalse(fuyukiNav.TraceDashSegment(houseEast, houseWest, out var houseStop));
            Assert.Greater(houseStop.X, 5050f);
            var nearWall = Vector2.Lerp(houseEast, houseStop, 0.60f);
            if (!fuyukiNav.IsWalkablePoint(nearWall.X, nearWall.Y))
                nearWall = fuyukiNav.NearestFree(nearWall, MapNavGrid.ZoneArena);

            // 1. W drive into Fuyuki house wall never snaps caster or victim through wall.
            {
                var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
                var ric = SpawnRic(sim, houseEast);
                var vic = SpawnIkki(sim, nearWall, hp: 3000f);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(1, houseWest)));
                for (int i = 0; i < TestTime.Ticks(1.60); i++)
                {
                    sim.Step();
                    Assert.Greater(ric.Position.X, 5050f);
                    Assert.Greater(vic.Position.X, 5050f);
                }
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(ric.Position.X, ric.Position.Y));
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(vic.Position.X, vic.Position.Y));
            }

            // 2. R SkyCarry aimed over solid house settles both units on walkable ground.
            {
                var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
                var ric = SpawnRic(sim, houseEast);
                var vic = SpawnIkki(sim, nearWall);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, houseWest)));
                Run(sim, 0.30);
                Assert.AreEqual(RicardoRStage.SkyCarry, RicardoR.Of(ric).Stage);
                Assert.IsTrue(sim.Apply(ric, Order.Aim(new Vector2(4960f, 3744f))));
                Run(sim, 1.90);
                Assert.AreEqual(RicardoRStage.None, RicardoR.Of(ric).Stage);
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(ric.Position.X, ric.Position.Y));
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(vic.Position.X, vic.Position.Y));
            }

            // 3. G throw into solid house settles both units on walkable ground.
            {
                var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
                var ric = SpawnRic(sim, houseEast);
                var vic = SpawnIkki(sim, nearWall, hp: 6000f);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(7, houseWest)));
                Run(sim, 0.30);
                Assert.AreEqual(RicardoComboStage.Holding, RicardoCombo.Of(ric).Stage);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(7, houseWest)));
                Run(sim, 3.60);
                Assert.AreEqual(RicardoComboStage.None, RicardoCombo.Of(ric).Stage);
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(ric.Position.X, ric.Position.Y));
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(vic.Position.X, vic.Position.Y));
            }
        }
    }
}
