using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class MetalBatTests
    {
        [Test]
        public void FightingSpirit_GainedOnlyOnSkillHits_NeverOnWhiffOrEmptyPropLaunches()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.TrashBin, new Vector2(120f, 0f), 0f, 0f, 46f, 46f, 46f, 92f),
                new MapPropDef(1, MapPropKind.Hydrant, new Vector2(170f, 20f), 0f, 0f, 42f, 42f, 42f, 88f),
                new MapPropDef(2, MapPropKind.Bench, new Vector2(210f, -20f), 0f, 0f, 64f, 80f, 32f, 78f),
                new MapPropDef(3, MapPropKind.Cone, new Vector2(-130f, 0f), 0f, 0f, 36f, 36f, 36f, 72f),
            };
            var sim = new Simulation { Nav = CreateFlatGridWithProps(props) };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(-1200f, 1200f), 3000f, 315f, Loadouts.Ikki);
            var d = MetalBatD.Of(mb);

            // 1. Whiffing W + Q (bats airborne W prop into empty space) and Q on static street prop -> 0 Spirit!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(200f, 0f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "W + Q launching airborne prop into empty space must grant 0 Spirit.");
            Assert.AreEqual(0f, d.RoundSpiritGained, 1e-4f);

            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "Q launching a street prop into empty space must grant 0 Spirit.");

            // 2. Whiffing E dash through street props -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(2, new Vector2(800f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "E dashing through street props without hitting enemies must grant 0 Spirit.");

            // 3. Whiffing R slam (launching nearby props + popping 3 airborne props) -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, new Vector2(-300f, 0f))));
            Run(sim, 1.50);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "R slamming empty ground and launching props must grant 0 Spirit.");

            // 4. Whiffing F spin over own launched prop projectile -> 0 Spirit!
            mb.Position = Vector2.Zero;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(150f, 0f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.30);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(4, Vector2.Zero)));
            Run(sim, 2.80);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "F spinning and batting own projectiles with no enemy hit must grant 0 Spirit.");

            // 5. Whiffing G rampage completely out of enemy range -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(6, Vector2.Zero)));
            Run(sim, 7.80);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "G rampage missing all enemies must grant 0 Spirit.");

            // 6. Hitting an enemy Ward with Q -> 0 Spirit!
            var ward = sim.Spawn(1, new Vector2(140f, 0f), 200f, 0f, Loadouts.WardObserver);
            ward.Kind = UnitKind.Ward;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, ward.Position)));
            Run(sim, 0.34);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "Hitting an enemy ward must grant 0 Spirit.");

            // 7. Hitting an enemy Hero directly with Q -> grants SpiritOnAbilityHit (4) + SpiritOnHit (6) = 10!
            mb.Position = new Vector2(-600f, 0f);
            enemy.Position = new Vector2(-600f, -160f);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.34);
            Assert.AreEqual(d.SpiritOnAbilityHit + MetalBatQ.Of(mb).SpiritOnHit, d.Spirit, 0.5f,
                "Hitting an enemy hero with Q must grant Fighting Spirit.");

            // 8. Launching a W prop that actually HITS an enemy hero -> grants SpiritOnAbilityHit (4) + SpiritOnBat (8) = 12!
            d.Spirit = 0f;
            mb.Position = new Vector2(-600f, 0f);
            enemy.Knockback = null;
            enemy.Position = new Vector2(-600f, -360f);
            enemy.Health = 3000f;
            MetalBatW.Of(mb).RefillCharges(mb);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, enemy.Position)));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.65);
            Assert.AreEqual(d.SpiritOnAbilityHit + d.SpiritOnBat, d.Spirit, 0.5f,
                "A launched prop that hits an enemy hero must grant Fighting Spirit.");

            // 9. Batting an ENEMY projectile grants SpiritOnBat (8); re-batting that same now-allied projectile grants 0!
            d.Spirit = 0f;
            mb.Position = new Vector2(-600f, 0f);
            enemy.Position = new Vector2(-1200f, 1200f);
            var enemyProj = sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 900f, 1200f, 2.5f,
                ProjectileParams.Linear(radius: 44f, level: 1, destroyOnHit: true), origin: new Vector2(-460f, 0f));
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-200f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(0, enemyProj.Team, "Q must bat the enemy projectile.");
            Assert.AreEqual(d.SpiritOnBat, d.Spirit, 0.5f, "Batting an enemy projectile must grant SpiritOnBat.");

            // Re-batting the same projectile (now on Metal Bat's team!) must NOT grant additional Spirit.
            float spiritAfterEnemyBat = d.Spirit;
            enemyProj.Position = new Vector2(-480f, 0f);
            enemyProj.From = enemyProj.Position;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-200f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(spiritAfterEnemyBat, d.Spirit, 0.5f, "Re-batting an own/already-parried projectile must grant 0 extra Spirit.");
        }

        [Test]
        public void v061_ContractMirror_DoesNotProcTUnbroken_And_TCatchRespectsStealthAndSetsTeleportTick()
        {
            // 1. Contract 150% mirror damage must NOT be intercepted by MetalBatTUnbroken stance.
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var partner = sim.Spawn(1, new Vector2(600f, 0f), 2500f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.UnbrokenSpirit));

            var cMb = sim.ApplyModifier<ContractModifier>(mb, mb, 120f);
            cMb.PartnerUnitId = partner.Id;
            cMb.IsInitiator = true;
            var cPartner = sim.ApplyModifier<ContractModifier>(partner, mb, 120f);
            cPartner.PartnerUnitId = mb.Id;

            mb.Health = 800f;
            var tUnbroken = MetalBatTUnbroken.Of(mb);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);

            float hpBefore = mb.Health;
            sim.ApplyDamage(mb, partner, 200f);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage, "Contract mirror damage must NOT proc TUnbroken counter stance.");
            Assert.AreEqual(hpBefore - 300f, mb.Health, 0.1f, "150% Contract mirror damage must still land on Metal Bat.");
            Assert.AreEqual(0f, mb.Position.X, 1f, "Metal Bat must NOT teleport behind Contract partner on mirror damage.");

            // 2. Red 2 TCatch respects invisibility/Kawarimi stealth and marks LastTeleportTick on blink.
            var sim2 = new Simulation();
            var mb2 = sim2.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var target = sim2.Spawn(1, new Vector2(180f, 0f), 2500f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim2.AddTalentCurrency(mb2, TalentTier.Red, 1));
            Assert.IsTrue(sim2.UnlockTalent(mb2, MetalBatTalents.Technicality));
            var tCatch = MetalBatTCatch.Of(mb2);

            Assert.IsTrue(sim2.Apply(mb2, Order.Cast(0, target.Position)));
            Run(sim2, 0.32);
            Assert.IsTrue(tCatch.CanCast(sim2, mb2), "Knocked-back visible hero must be catchable.");

            sim2.ApplyModifier<KawarimiStealthModifier>(target, target, 3.5f);
            Assert.IsFalse(tCatch.CanCast(sim2, mb2), "TCatch must not target an enemy hidden by Kawarimi stealth.");
            var dust = sim2.ApplyModifier<DustRevealModifier>(target, mb2, 10f);
            dust.ViewerTeam = mb2.Team;
            Assert.IsTrue(tCatch.CanCast(sim2, mb2), "TCatch can target the stealthed enemy once Dust reveals them.");

            Assert.IsTrue(sim2.Apply(mb2, Order.Cast(7, target.Position)));
            Run(sim2, 0.20);
            Assert.GreaterOrEqual(mb2.LastTeleportTick, 0, "TCatch blink must record Unit.LastTeleportTick.");
        }

        [Test]
        public void Baseball_DiminishingDamageWithin1s_2ChargeStartsAtZero_AndSnapshots()
        {
            // 1. Single-charge Q + Baseball: shot 1 = 100%, shot 2 = 80%, shot 3 = 60%, shot 4 = 40%, shot 5 = 40% (cap -60%).
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var q = MetalBatQ.Of(mb);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.Baseball));

            float[] scales = new float[5];
            for (int shot = 0; shot < 5; shot++)
            {
                sim.SpawnAirborneProp(mb, MapPropKind.Cone, new Vector2(120f, 0f), 0f, 2.0f, 160f, 1);
                Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))), $"Shot {shot + 1} must cast immediately.");
                Run(sim, 0.30);
                var proj = sim.Projectiles[sim.Projectiles.Count - 1];
                scales[shot] = proj.DamageScale;
            }
            Assert.AreEqual(1.00f, scales[0], 1e-3f);
            Assert.AreEqual(0.80f, scales[1], 1e-3f);
            Assert.AreEqual(0.60f, scales[2], 1e-3f);
            Assert.AreEqual(0.40f, scales[3], 1e-3f);
            Assert.AreEqual(0.40f, scales[4], 1e-3f, "Baseball penalty must cap at -60% (0.40 scale).");

            // Snapshot round-trips Baseball state + projectile DamageScale cleanly!
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mq = MetalBatQ.Of(mirror.GetUnit(mb.Id));
            Assert.AreEqual(q.BaseballPenaltySteps, mq.BaseballPenaltySteps);
            Assert.AreEqual(q.NextCastBaseballFunded, mq.NextCastBaseballFunded);

            // Waiting > 1.0 s resets penalty back to 100%!
            Run(sim, 1.15);
            Assert.AreEqual(0, q.BaseballPenaltySteps);
            sim.SpawnAirborneProp(mb, MapPropKind.Cone, new Vector2(120f, 0f), 0f, 2.0f, 160f, 1);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.30);
            Assert.AreEqual(1.00f, sim.Projectiles[sim.Projectiles.Count - 1].DamageScale, 1e-3f);

            // 2. Two-charge Q (Pro Athlete + Baseball): own 2 charges deal 100% each; 3rd (Baseball-funded) deals 80%!
            var sim2 = new Simulation();
            var mb2 = sim2.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(sim2.AddTalentCurrency(mb2, TalentTier.Yellow, 2));
            Assert.IsTrue(sim2.UnlockTalent(mb2, MetalBatTalents.Baseball));
            Assert.IsTrue(sim2.UnlockTalent(mb2, MetalBatTalents.ProAthlete));

            float[] twoChargeScales = new float[4];
            for (int shot = 0; shot < 4; shot++)
            {
                sim2.SpawnAirborneProp(mb2, MapPropKind.Cone, new Vector2(120f, 0f), 0f, 2.0f, 160f, 1);
                Assert.IsTrue(sim2.Apply(mb2, Order.Cast(0, new Vector2(400f, 0f))), $"2-charge shot {shot + 1} must cast.");
                Run(sim2, 0.25);
                twoChargeScales[shot] = sim2.Projectiles[sim2.Projectiles.Count - 1].DamageScale;
            }
            Assert.AreEqual(1.00f, twoChargeScales[0], 1e-3f, "2-charge own charge #1 must deal 100%.");
            Assert.AreEqual(1.00f, twoChargeScales[1], 1e-3f, "2-charge own charge #2 must deal 100%.");
            Assert.AreEqual(0.80f, twoChargeScales[2], 1e-3f, "3rd shot (Baseball-funded after 0 charges) must deal 80%.");
            Assert.AreEqual(0.60f, twoChargeScales[3], 1e-3f, "4th shot within 1 s must deal 60%.");
        }

        [Test]
        public void HeavyBallWithNearbyProp_KeepsFullKnockback_UrbanArsenalNoSingleTargetBonus_AndWPropNoStatOverride()
        {
            // 1. Launching a street prop in the same Q swing as a Heavy Ball hero must NOT shorten the 960 u knockback!
            var cone = new MapPropDef(0, MapPropKind.Cone, new Vector2(90f, 0f), 0f, 0f, 36f, 36f, 36f, 72f);
            var sim = new Simulation { Nav = CreateFlatGridWithProps(cone) };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(170f, 0f), 4000f, 315f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.HeavyBall));

            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, enemy.Id, enemy.Position)));
            Run(sim, 0.30);
            Assert.IsNotNull(MetalBatLaunchedModifier.Of(enemy));

            // Swing Q toward -X (away from wall at +480) with cone between Metal Bat and enemy.
            enemy.Position = new Vector2(-170f, 0f);
            mb.Position = Vector2.Zero;
            var cone2 = sim.SpawnAirborneProp(mb, MapPropKind.Cone, new Vector2(-80f, 0f), 0f, 2.0f, 120f, 0);
            Assert.IsNotNull(cone2);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-500f, 0f))));
            Run(sim, 0.90);
            Assert.Less(enemy.Position.X, -1080f, "Prop hitting Heavy Ball target in mid-flight must NOT overwrite 960 u knockback.");

            // 2. Urban Arsenal must NOT increase damage dealt to a single enemy target, and airborne W Cone keeps Cone base stats!
            float MeasureSingleTargetConeDamage(bool urbanArsenal, out float knockbackDist)
            {
                var s = new Simulation();
                var b = s.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
                var foe = s.Spawn(1, new Vector2(450f, 0f), 4000f, 315f, Loadouts.Proto);
                if (urbanArsenal)
                {
                    s.AddTalentCurrency(b, TalentTier.White, 1);
                    s.UnlockTalent(b, MetalBatTalents.UrbanArsenal);
                }
                s.SpawnAirborneProp(b, MapPropKind.Cone, new Vector2(120f, 0f), 0f, 2.0f, 160f, 1);
                float hp0 = foe.Health;
                s.Apply(b, Order.Cast(0, foe.Position));
                Run(s, 0.85);
                knockbackDist = foe.Position.X - 450f;
                return hp0 - foe.Health;
            }
            float dmgBase = MeasureSingleTargetConeDamage(false, out float kbCone);
            float dmgUrban = MeasureSingleTargetConeDamage(true, out _);
            Assert.AreEqual(dmgBase, dmgUrban, 0.1f, "Urban Arsenal must NOT increase damage to a single target.");
            Assert.AreEqual(72f * 0.80f, dmgBase, 1.0f, "Airborne batted Cone must keep Cone's own 0.80x STR damage.");
            Assert.AreEqual(320f, kbCone, 10f, "Airborne batted Cone must keep Cone's own 320 u knockback.");
        }

        [Test]
        public void WallPinCombo_WWRQQ_OneWallSlamPerCastInCorner_AndDoesNotOneShot()
        {
            var nav = CreateFlatGridWithProps(); // Solid wall at x = 480..640

            // 1. Single W + Q must trigger strictly 1 wall slam both at 120 u from the wall AND pinned 20 u in a corner!
            int MeasureSingleWQWallSlams(float wallDist, out float dmgDealt)
            {
                var s = new Simulation { Nav = nav };
                float vx = 480f - wallDist;
                var b = s.Spawn(0, new Vector2(vx - 180f, 0f), 2300f, 315f, Loadouts.MetalBat);
                var foe = s.Spawn(1, new Vector2(vx, 0f), 2000f, 300f, Loadouts.Ikki);
                int slams = 0;
                uint lastId = 0;
                s.Apply(b, Order.Cast(1, foe.Position));
                Run(s, 0.25);
                s.Apply(b, Order.Cast(0, foe.Position));
                for (int t = 0; t < TestTime.Ticks(0.85); t++)
                {
                    s.Step();
                    for (int e = 0; e < s.Events.Count; e++)
                    {
                        var ev = s.Events[e];
                        if (ev.Id <= lastId) continue;
                        lastId = ev.Id;
                        if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == b.Id && ev.AbilityIndex == 3 && ev.SecondaryId == MetalBatD.CueWallSlam)
                            slams++;
                    }
                }
                dmgDealt = 2000f - foe.Health;
                return slams;
            }
            int slamsFar = MeasureSingleWQWallSlams(120f, out float dmgFar);
            int slamsCorner = MeasureSingleWQWallSlams(20f, out float dmgCorner);
            Assert.AreEqual(1, slamsFar, "Single W + Q at 120 u from wall must slam wall once.");
            Assert.AreEqual(1, slamsCorner, "Single W + Q pinned 20 u against wall must NOT double-slam wall from melee + same-cast prop.");
            Assert.AreEqual(dmgFar, dmgCorner, 5.0f, "Single W + Q damage pinned against a wall must match 120 u away (no extra wall slam).");

            // 2. Full W -> W -> R -> Q -> Q pinned in a corner: 3 casts (R, Q1, Q2) -> strictly 3 wall slams (no ICD, no double-slams)!
            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, new Vector2(240f, 0f), 2300f, 315f, Loadouts.MetalBat);
            var victim = sim.Spawn(1, new Vector2(455f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.ProAthlete));

            int wallSlamCues = 0;
            uint lastEventId = 0;
            void StepAndCount(double seconds)
            {
                for (int i = TestTime.Ticks(seconds); i > 0; i--)
                {
                    sim.Step();
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        var ev = sim.Events[e];
                        if (ev.Id <= lastEventId) continue;
                        lastEventId = ev.Id;
                        if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == mb.Id && ev.AbilityIndex == 3 && ev.SecondaryId == MetalBatD.CueWallSlam)
                            wallSlamCues++;
                    }
                }
            }

            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, victim.Position)));
            StepAndCount(0.47);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, victim.Position)));
            StepAndCount(0.22);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, victim.Position)));
            StepAndCount(0.50);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            StepAndCount(0.28);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            StepAndCount(0.38);

            Assert.AreEqual(3, wallSlamCues, "WW R QQ pinned against wall must slam wall strictly once per cast (R, Q1, Q2 = 3), not 6-7 times.");
            Assert.IsTrue(victim.IsAlive, "WW R QQ wall-pin combo must not one-shot a full-HP 2000 HP hero.");
            Assert.Greater(victim.Health, 1100f, "With same-cast knockback dedup and trimmed R/prop damage, WW R QQ must not delete a 2000 HP hero.");
            Assert.Less(victim.Health, 1550f, "WW R QQ wall-pin combo must still deal meaningful burst damage.");

            // Snapshot byte-exact round-trips MetalBatD cast knockback group state.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false) { Nav = nav };
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
        }

        [Test]
        public void UnbrokenT_ConsumesAllSpiritForBonusDamage_AndSurvivesUndyingWindup()
        {
            float RunUnbrokenTSlam(float startingSpirit, bool undying, out float spiritAfter, out bool casterAliveAfterDelay)
            {
                var sim = new Simulation();
                var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
                var foe = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 315f, Loadouts.Proto);
                var d = MetalBatD.Of(mb);
                sim.AddTalentCurrency(mb, TalentTier.Red, 1);
                sim.UnlockTalent(mb, MetalBatTalents.UnbrokenSpirit);
                mb.Health = undying ? 1f : mb.MaxHealth * 0.25f;
                d.Spirit = startingSpirit;
                d.SyncSpiritAura(sim, mb);
                if (undying)
                    sim.ApplyDamage(foe, mb, 999f);

                Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
                sim.ApplyDamage(foe, mb, 200f); // trigger counter -> Windup!
                float hpBefore = foe.Health;
                Run(sim, 0.65);
                spiritAfter = d.Spirit;
                float dealt = hpBefore - foe.Health;
                Run(sim, 0.10);
                casterAliveAfterDelay = mb.IsAlive;
                return dealt;
            }

            float dmg0 = RunUnbrokenTSlam(0f, undying: false, out float sp0, out bool alive0);
            float dmg100 = RunUnbrokenTSlam(100f, undying: false, out float sp100, out bool alive100);
            Assert.AreEqual(0f, sp0, 1e-4f);
            Assert.AreEqual(0f, sp100, 1e-4f, "Unbroken T must completely strip Fighting Spirit on slam.");
            Assert.IsTrue(alive0 && alive100);
            // At 100 Spirit: STR is 72 + 25 = 97 (vs 72) AND +75% damage bonus (x1.75) -> > 2.3x higher!
            Assert.Greater(dmg100, dmg0 * 2.25f, "Unbroken T must boost damage by +0.75% per Spirit spent plus Spirit Strength.");

            // Undying with tiny Spirit (8 Spirit) still completes the 0.58 s Windup slam before dying at 0 Spirit!
            float dmgUndying = RunUnbrokenTSlam(8f, undying: true, out float spUndying, out bool aliveUndying);
            Assert.Greater(dmgUndying, 200f, "Undying Metal Bat must survive T windup to land his final slam.");
            Assert.AreEqual(0f, spUndying, 1e-4f);
            Assert.IsFalse(aliveUndying, "After T strips all Spirit during Undying, Metal Bat must die once the slam finishes.");
        }

        [Test]
        public void Red1_CounterTUnbroken_HaltsZenitsuHighSpeedDashes_AndStaggersThroughCharge()
        {
            // Verify Zenitsu Q (high-speed linear dash) and Zenitsu R (approach + launch) cannot fly past Metal Bat's T counter.
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var zen = sim.Spawn(1, new Vector2(-500f, 0f), 2500f, 340f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.UnbrokenSpirit));

            mb.Health = mb.MaxHealth * 0.25f;
            var tUnbroken = MetalBatTUnbroken.Of(mb);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);

            // Zenitsu charges Q and dashes straight through Metal Bat toward (+1200, 0).
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f))));
            Run(sim, 0.35);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f)))); // release Q dash!

            bool procced = false;
            for (int tick = 0; tick < 30; tick++)
            {
                sim.Step();
                if (tUnbroken.Stage == MetalBatUnbrokenStage.Windup)
                {
                    procced = true;
                    break;
                }
            }
            Assert.IsTrue(procced, "Zenitsu Q dash passing through Metal Bat must trigger T Unbroken counter.");
            Assert.IsNull(zen.Dash, "Counter proc must immediately halt Zenitsu's dash instead of letting him fly past.");
            Assert.IsTrue(zen.IsStunned, "Counter proc must stagger Zenitsu so simple movement/dashes cannot escape the charge.");
            Assert.Less(zen.Position.X, 260f, "Halted Zenitsu must stop near contact instead of flying to +1200.");

            // Even if Zenitsu tries to issue move/dash orders during the slow charge, he stays staggered and eats the slam!
            float zenHpBeforeSlam = zen.Health;
            sim.Apply(zen, Order.Move(new Vector2(2000f, 0f)));
            Run(sim, 0.72);
            Assert.AreEqual(MetalBatUnbrokenStage.None, tUnbroken.Stage);
            Assert.Less(zen.Health, zenHpBeforeSlam - 170f, "Staggered Zenitsu must take full Red 1 T Unbroken counter slam damage.");
        }
    }
}
