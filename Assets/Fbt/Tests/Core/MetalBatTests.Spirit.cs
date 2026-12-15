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
            Assert.AreEqual(72f * 0.60f, dmgBase, 1.0f, "Airborne batted Cone must keep Cone's own 0.60x STR damage.");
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
            // At 100 Spirit: STR is 72 + 20 = 92 (vs 72) AND +75% damage bonus (x1.75) -> ~2.19x higher after 0.58 s windup heal!
            Assert.Greater(dmg100, dmg0 * 2.15f, "Unbroken T must boost damage by +0.75% per Spirit spent plus Spirit Strength.");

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

            // Zenitsu charges Q enough to exceed the 75 post-MR counter threshold, then dashes straight through Metal Bat toward (+1200, 0).
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f))));
            Run(sim, 1.40);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);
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
            Assert.Less(zen.Health, zenHpBeforeSlam - 125f, "Staggered Zenitsu must take full Red 1 T Unbroken counter slam damage.");

            // Interrupt safety: countering an enemy under Reaction Charm or active combo (MetalBatCombo) must NOT cancel their cast/combo or stagger them.
            var simSafe = new Simulation();
            var mbSafe = simSafe.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var charmFoe = simSafe.Spawn(1, new Vector2(260f, 0f), 3000f, 320f, Loadouts.Ikki);
            Assert.IsTrue(simSafe.AddTalentCurrency(mbSafe, TalentTier.Red, 1));
            Assert.IsTrue(simSafe.UnlockTalent(mbSafe, MetalBatTalents.UnbrokenSpirit));
            mbSafe.Health = mbSafe.MaxHealth * 0.25f;
            var charm = simSafe.ApplyModifier<ReactionCharmModifier>(charmFoe, charmFoe, 3f);
            charm.StunGuardActive = true;
            Assert.IsTrue(simSafe.Apply(charmFoe, Order.Cast(0, mbSafe.Position)));
            Assert.IsNotNull(charmFoe.Casting);
            Assert.IsTrue(simSafe.Apply(mbSafe, Order.Cast(7, Vector2.Zero)));
            Assert.AreEqual(0f, simSafe.ApplyDamage(charmFoe, mbSafe, 150f), 1e-4f);
            Assert.AreEqual(MetalBatUnbrokenStage.Windup, MetalBatTUnbroken.Of(mbSafe).Stage);
            Assert.IsNotNull(charmFoe.Casting, "T Unbroken must not cancel a cast protected by Reaction Charm.");
            Assert.IsFalse(charmFoe.IsStunned, "T Unbroken must not stagger a target protected by Reaction Charm.");
        }

        [Test]
        public void UndyingDeath_CancelsDanteClockRevive_AndStartsRoundDefeat_WhileNormalDeathStillRevives()
        {
            // 1. Dante's Clock popped BEFORE entering Undying -> Spirit hits 0 -> ForceKill strips Clock,
            //    clears RoundRevivePending, starts round defeat immediately, and never revives Metal Bat.
            var sim1 = new Simulation();
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var mb1 = sim1.Spawn(0, s0, 2300f, 315f, Loadouts.MetalBat);
            var foe1 = sim1.Spawn(1, s1, 3000f, 315f, Loadouts.Ikki);
            sim1.StartMatch(s0, s1, Vector2.Zero);
            Assert.IsTrue(sim1.AddTalentCurrency(mb1, TalentTier.Red, 1));
            Assert.IsTrue(sim1.UnlockTalent(mb1, MetalBatTalents.UnbrokenSpirit));

            mb1.Health = 600f;
            MetalBatD.Of(mb1).Spirit = 1f; // Lethal hit deals 599 -> ~44.4 Spirit total -> drains in ~2.22 s (< 5 s Dante's Clock).
            Assert.IsTrue(sim1.TryAddItem(mb1, ItemId.DanteClock));
            Assert.IsTrue(sim1.Apply(mb1, Order.UseItem(mb1.FindItemSlot(ItemId.DanteClock))));
            Assert.IsNotNull(DanteClockModifier.Of(mb1));
            Assert.IsTrue(mb1.RoundRevivePending);

            sim1.ApplyDamage(foe1, mb1, 99999f);
            Assert.IsTrue(mb1.IsAlive);
            Assert.IsNotNull(MetalBatUndyingModifier.Of(mb1));

            Run(sim1, 2.5);
            Assert.IsFalse(mb1.IsAlive, "Undying must kill Metal Bat when Spirit hits 0.");
            Assert.IsNull(DanteClockModifier.Of(mb1), "Undying death must strip DanteClockModifier.");
            Assert.IsFalse(mb1.RoundRevivePending, "Undying death must clear RoundRevivePending.");
            Assert.Greater(sim1.Rounds.DefeatRemaining0, 0f, "Round defeat countdown must start immediately when Undying death cancels Dante's Clock.");

            Run(sim1, 3.5);
            Assert.IsFalse(mb1.IsAlive, "Metal Bat must NOT resurrect after Dante's Clock window passes.");

            // 2. Dante's Clock popped DURING Undying -> 10 s Undying cap kills Metal Bat before Clock finishes -> no revive.
            var sim2 = new Simulation();
            var mb2 = sim2.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var foe2 = sim2.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Proto);
            var d2 = MetalBatD.Of(mb2);
            Assert.IsTrue(sim2.AddTalentCurrency(mb2, TalentTier.Red, 1));
            Assert.IsTrue(sim2.UnlockTalent(mb2, MetalBatTalents.UnbrokenSpirit));
            d2.Spirit = 150f;
            sim2.ApplyDamage(foe2, mb2, 99999f);
            Assert.IsNotNull(MetalBatUndyingModifier.Of(mb2));

            for (int sec = 0; sec < 7; sec++)
            {
                d2.Spirit = 150f;
                Run(sim2, 1.0);
            }
            Assert.IsTrue(mb2.IsAlive);
            Assert.IsTrue(sim2.TryAddItem(mb2, ItemId.DanteClock));
            Assert.IsTrue(sim2.Apply(mb2, Order.UseItem(mb2.FindItemSlot(ItemId.DanteClock))));
            Assert.IsNotNull(DanteClockModifier.Of(mb2));

            for (int sec = 0; sec < 3; sec++)
            {
                d2.Spirit = 150f;
                Run(sim2, 1.0);
            }
            Run(sim2, 0.25);
            Assert.IsFalse(mb2.IsAlive, "Undying 10 s timeout must kill Metal Bat even with Dante's Clock active.");
            Assert.IsNull(DanteClockModifier.Of(mb2));
            Assert.IsFalse(mb2.RoundRevivePending);

            Run(sim2, 2.5);
            Assert.IsFalse(mb2.IsAlive, "Metal Bat must remain dead after Clock expires.");

            // 3. Control: normal lethal death (0 Spirit, no Undying) with Dante's Clock STILL revives normally.
            var sim3 = new Simulation();
            var mb3 = sim3.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var foe3 = sim3.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Proto);
            Assert.IsTrue(sim3.AddTalentCurrency(mb3, TalentTier.Red, 1));
            Assert.IsTrue(sim3.UnlockTalent(mb3, MetalBatTalents.UnbrokenSpirit));
            mb3.Health = 1200f;
            MetalBatD.Of(mb3).Spirit = 0f;
            Assert.IsTrue(sim3.TryAddItem(mb3, ItemId.DanteClock));
            Assert.IsTrue(sim3.Apply(mb3, Order.UseItem(mb3.FindItemSlot(ItemId.DanteClock))));

            sim3.ApplyDamage(foe3, mb3, 99999f);
            Assert.IsFalse(mb3.IsAlive, "At 0 Spirit Metal Bat dies normally without entering Undying.");
            Assert.IsNotNull(DanteClockModifier.Of(mb3));
            Assert.IsTrue(mb3.RoundRevivePending);

            Run(sim3, ItemCatalog.DanteClockDuration + 0.15);
            Assert.IsTrue(mb3.IsAlive, "Normal death with Dante's Clock must still resurrect Metal Bat.");
            Assert.AreEqual(1200f, mb3.Health, 1f);
        }

        [Test]
        public void WAndR_AirborneProps_NoShieldByDefault_Lvl1ShieldOnlyWithPitchKing()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Ikki);
            var w = MetalBatW.Of(mb);

            // 1. Base W and R airborne objects have ShieldLevel == 0 and do NOT block LVL 1 attacks.
            Assert.AreEqual(0, w.EffectiveShieldLevel(mb));
            Assert.AreEqual(0, w.EffectiveCombatLevel(mb));
            Assert.IsFalse(w.HasCombatLevel);

            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, enemy.Position)));
            Run(sim, 0.25);
            Assert.AreEqual(1, sim.DynamicProps.Count);
            var baseWProp = sim.DynamicProps[0];
            Assert.AreEqual(DynamicPropState.Airborne, baseWProp.State);
            Assert.AreEqual(0, baseWProp.ShieldLevel, "Base W airborne prop must have ShieldLevel 0 (no shield).");

            var baseMelee = sim.ResolveDefense(mb, 1, new Vector2(-1f, 0f), enemy.Position, canParry: false, out _, attacker: enemy);
            Assert.AreEqual(DefenseResult.NoDefense, baseMelee, "Base W airborne prop must NOT block melee/AoE skills.");

            // Use 6000 u/s (720 u/s inside D's 0.12x slow cone) so the shot crosses x=135 (prop) and reaches x=0 within 0.45 s.
            sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 6000f, 600f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: true), origin: new Vector2(260f, 0f), sourceItem: ItemId.PigBrickPoint);
            float hpBeforeBase = mb.Health;
            Run(sim, 0.45);
            Assert.Less(mb.Health, hpBeforeBase, "Base W airborne prop must NOT block enemy LVL 1 projectiles.");
            Assert.AreEqual(DynamicPropState.Airborne, baseWProp.State, "Base W airborne prop must remain untouched while non-shield.");
            Assert.IsFalse(HasEvent(sim, mb.Id, SimEventKind.DefenseBlocked));

            // Base R popped debris also has ShieldLevel == 0.
            sim.ResetMapProps();
            sim.Dispel(mb, strong: true, buffs: false, debuffs: true);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, enemy.Position)));
            Run(sim, 0.52);
            Assert.AreEqual(2, sim.DynamicProps.Count);
            for (int i = 0; i < sim.DynamicProps.Count; i++)
                Assert.AreEqual(0, sim.DynamicProps[i].ShieldLevel, "Base R airborne props must have ShieldLevel 0.");

            // 2. With White 6 Pitch King, W and R airborne objects gain LVL 1 shields (block LVL 1, pierced by LVL 2).
            sim.ResetMapProps();
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.PitchKing));
            Assert.AreEqual(1, w.EffectiveShieldLevel(mb));
            Assert.AreEqual(1, w.EffectiveCombatLevel(mb));

            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, enemy.Position)));
            Run(sim, 0.25);
            Assert.AreEqual(1, sim.DynamicProps.Count);
            var pkWProp = sim.DynamicProps[0];
            Assert.AreEqual(DynamicPropState.Airborne, pkWProp.State);
            Assert.AreEqual(1, pkWProp.ShieldLevel, "Pitch King W airborne prop must have LVL 1 shield.");

            var pkMelee = sim.ResolveDefense(mb, 1, new Vector2(-1f, 0f), enemy.Position, canParry: false, out _, attacker: enemy);
            Assert.AreEqual(DefenseResult.Blocked, pkMelee, "Pitch King W airborne prop must block LVL 1 skills.");

            float hpBeforeBlock = mb.Health;
            sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 6000f, 600f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: true), origin: new Vector2(260f, 0f), sourceItem: ItemId.PigBrickPoint);
            Run(sim, 0.45);
            Assert.AreEqual(hpBeforeBlock, mb.Health, 1e-3f, "Pitch King W LVL 1 shield must block LVL 1 enemy projectiles.");
            Assert.AreEqual(DynamicPropState.Airborne, pkWProp.State, "Blocking a LVL 1 projectile must keep the LVL 1 shield prop airborne.");
            Assert.IsTrue(HasEvent(sim, mb.Id, SimEventKind.DefenseBlocked));

            // LVL 2 projectile pierces the LVL 1 shield, knocks the prop down to Resting, and hits Metal Bat!
            float hpBeforePierce = mb.Health;
            sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 6000f, 600f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 2, destroyOnHit: true), origin: new Vector2(260f, 0f), sourceItem: ItemId.PigBrickPoint);
            Run(sim, 0.45);
            Assert.AreEqual(DynamicPropState.Resting, pkWProp.State, "LVL 2 attack must pierce Pitch King's LVL 1 shield prop.");
            Assert.Less(mb.Health, hpBeforePierce, "LVL 2 projectile piercing Pitch King's LVL 1 shield must hit Metal Bat.");
            Assert.IsTrue(HasEvent(sim, mb.Id, SimEventKind.DefensePierced));

            // Pitch King R popped debris also has LVL 1 shield.
            sim.ResetMapProps();
            sim.Dispel(mb, strong: true, buffs: false, debuffs: true);
            MetalBatR.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, enemy.Position)));
            Run(sim, 0.52);
            Assert.AreEqual(2, sim.DynamicProps.Count);
            for (int i = 0; i < sim.DynamicProps.Count; i++)
                Assert.AreEqual(1, sim.DynamicProps[i].ShieldLevel, "Pitch King R airborne props must have LVL 1 shield.");
        }

        [Test]
        public void HeavyBallD_RefreshesQAndDealsIncreasedDamage_AndQAndRLockDirectionDuringCast()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var front = sim.Spawn(1, new Vector2(200f, 0f), 3000f, 315f, Loadouts.Ikki);
            var behind = sim.Spawn(1, new Vector2(-200f, 0f), 3000f, 315f, Loadouts.Zenitsu);
            var q = MetalBatQ.Of(mb);
            var r = MetalBatR.Of(mb);
            var hb = MetalBatDHeavyBall.Of(mb);

            // 1. Q and R lock cast direction on press (CanSteerCast == false, Order.Aim rejected mid-cast).
            Assert.IsFalse(q.CanSteerCast, "MetalBatQ must not allow steering during cast.");
            Assert.IsFalse(r.CanSteerCast, "MetalBatR must not allow steering during cast.");

            float frontHp0 = front.Health;
            float behindHp0 = behind.Health;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, front.Position)));
            Run(sim, 0.10);
            Assert.AreSame(q, mb.Casting);
            Assert.IsFalse(sim.Apply(mb, Order.Aim(behind.Position)), "Order.Aim must be rejected during Q cast.");
            Run(sim, 0.25);
            Assert.Less(front.Health, frontHp0, "Q must hit the originally clicked forward direction.");
            Assert.AreEqual(behindHp0, behind.Health, 1e-3f, "Q must NOT steer backward toward Order.Aim.");
            Assert.Greater(q.CooldownRemaining, 3.0f);

            // R also locks direction on press.
            front.Position = new Vector2(260f, 0f);
            front.Knockback = null;
            behind.Position = new Vector2(-260f, 0f);
            behind.Knockback = null;
            float frontHpR = front.Health;
            float behindHpR = behind.Health;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, front.Position)));
            Run(sim, 0.15);
            Assert.AreSame(r, mb.Casting);
            Assert.IsFalse(sim.Apply(mb, Order.Aim(behind.Position)), "Order.Aim must be rejected during R cast.");
            Run(sim, 0.40);
            Assert.Less(front.Health, frontHpR, "R must strike the originally clicked forward direction.");
            Assert.AreEqual(behindHpR, behind.Health, 1e-3f, "R must NOT steer backward toward Order.Aim.");

            // 2. D Heavy Ball deals 1.2x STR magical damage and refreshes 1-charge Q cooldown.
            sim.ResetMapProps();
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.HeavyBall));
            Assert.AreEqual(1.2f, hb.DamageMultiplier, 1e-3f);

            mb.Position = Vector2.Zero;
            front.Position = new Vector2(180f, 0f);
            front.Knockback = null;
            sim.Dispel(front, strong: true, buffs: false, debuffs: true);
            q.CooldownRemaining = 4.0f;

            // Stun-canceling D mid-windup must NOT refresh Q for free!
            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, front.Id, front.Position)));
            Run(sim, 0.08);
            Assert.AreSame(hb, mb.Casting);
            sim.ApplyModifier<StunModifier>(mb, front, 0.2f);
            Run(sim, 0.25);
            Assert.Greater(q.CooldownRemaining, 2.0f, "Interrupted D cast must not reset Q cooldown.");

            hb.CooldownRemaining = 0f;
            MetalBatD.Of(mb).Spirit = 0f;
            MetalBatD.Of(mb).SyncSpiritAura(sim, mb);
            float frontHpD = front.Health;
            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, front.Id, front.Position)));
            Run(sim, 0.30);
            float expectedDmg = 72f * 1.2f * (1f - front.MagicResistance);
            Assert.AreEqual(expectedDmg, frontHpD - front.Health, 0.5f, "Heavy Ball D must deal 1.2x STR magical damage.");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-4f, "Completing Heavy Ball D must immediately refresh Q cooldown.");

            // 3. With 2-charge Q (Pro Athlete), D restores +1 charge (0->1, 1->2) and clears ChargeRestoreRemaining at max.
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.ProAthlete));
            // Drain both Q charges (2 -> 0)
            front.Position = new Vector2(800f, 0f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.26);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.26);
            Assert.AreEqual(0, q.Charges);

            front.Position = new Vector2(180f, 0f);
            front.Knockback = null;
            hb.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, front.Id, front.Position)));
            Assert.AreSame(hb, mb.Casting);
            Run(sim, 0.30);
            Assert.AreEqual(1, q.Charges, "Heavy Ball D at 0/2 Q charges must restore 1 charge immediately.");
            Assert.IsFalse(q.NextCastBaseballFunded);

            hb.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, front.Id, front.Position)));
            Assert.AreSame(hb, mb.Casting);
            Run(sim, 0.30);
            Assert.AreEqual(2, q.Charges, "Heavy Ball D at 1/2 Q charges must top Q up to 2/2 charges.");
            Assert.AreEqual(0f, q.ChargeRestoreRemaining, 1e-4f);
        }
    }
}
