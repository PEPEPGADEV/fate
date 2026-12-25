using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class MetalBatTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--)
                sim.Step();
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

        static MapNavGrid CreateFlatGridWithProps(bool roadOnPositiveY, params MapPropDef[] props)
        {
            const int w = 64, h = 64;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            // Solid wall along x = +480..+640 for wall-slam and blocked-curb-prop tests.
            for (int y = 0; y < h; y++)
            {
                float wy = -2048f + (y + 0.5f) * cell;
                for (int x = 0; x < w; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    bool wall = wx >= 480f && wx <= 640f;
                    byte flag = wall ? (byte)0 : MapNavGrid.NavWalkable;
                    if (!wall && roadOnPositiveY && wy >= 128f)
                        flag |= MapNavGrid.NavRoad;
                    flags[y * w + x] = flag;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null && props.Length > 0)
                nav.SetProps(props);
            return nav;
        }

        static MapNavGrid CreateFlatGridWithProps(params MapPropDef[] props) =>
            CreateFlatGridWithProps(roadOnPositiveY: false, props);

        [Test]
        public void SpawnAndKvData_LoadsV3AbilitiesSlotsPassiveDAndDynamicTSlot()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.MetalBatHero);
            Assert.AreEqual(2000f, Kv1.Float(kv, "StatusHealth", 0f), 1e-3f);
            var hero = sim.Spawn(0, Vector2.Zero, Kv1.Float(kv, "StatusHealth", 2000f), 315f, Loadouts.MetalBat);

            Assert.AreEqual(72f, hero.BaseStrength, 1e-3f);
            Assert.AreEqual(58f, hero.BaseAgility, 1e-3f);
            Assert.AreEqual(40f, hero.BaseIntelligence, 1e-3f);
            Assert.AreEqual(0.25f, hero.MagicResistance, 1e-3f);
            Assert.AreEqual(10, hero.Abilities.Count);

            var slots = Loadouts.Slots(Loadouts.MetalBat);
            Assert.AreEqual(8, slots.Count);
            Assert.AreEqual(3, slots[3], "D slot points to MetalBatD.");
            Assert.AreEqual(7, slots[6], "T slot points to MetalBatTUnbroken carrier.");
            Assert.AreEqual(6, slots[7], "G combo slot points to index 6.");

            Assert.IsInstanceOf<MetalBatQ>(hero.Abilities[0]);
            Assert.IsInstanceOf<MetalBatW>(hero.Abilities[1]);
            Assert.IsInstanceOf<MetalBatE>(hero.Abilities[2]);
            Assert.IsInstanceOf<MetalBatD>(hero.Abilities[3]);
            Assert.IsInstanceOf<MetalBatF>(hero.Abilities[4]);
            Assert.IsInstanceOf<MetalBatR>(hero.Abilities[5]);
            Assert.IsInstanceOf<MetalBatCombo>(hero.Abilities[6]);
            Assert.IsInstanceOf<MetalBatTUnbroken>(hero.Abilities[7]);
            Assert.IsInstanceOf<MetalBatDHeavyBall>(hero.Abilities[8]);
            Assert.IsInstanceOf<MetalBatTCatch>(hero.Abilities[9]);

            // Slowed v3 base cast times.
            Assert.AreEqual(0.28f, hero.Abilities[0].CastTime, 1e-3f);
            Assert.AreEqual(0.20f, hero.Abilities[1].CastTime, 1e-3f);
            Assert.AreEqual(0.24f, hero.Abilities[2].CastTime, 1e-3f);
            Assert.AreEqual(0.26f, hero.Abilities[4].CastTime, 1e-3f);
            Assert.AreEqual(0.46f, hero.Abilities[5].CastTime, 1e-3f);
            Assert.AreEqual(1.0f, hero.Abilities[6].CastTime, 1e-3f);

            // Base D is pure passive; T is hidden until a Red capstone is unlocked.
            Assert.IsTrue(hero.Abilities[3].IsPassive);
            Assert.IsFalse(sim.Apply(hero, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(hero.Abilities[7].IsHiddenSlot(hero));

            // Yellow 2 switches D's ActiveForm to MetalBatDHeavyBall.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hero, MetalBatTalents.HeavyBall));
            Assert.IsInstanceOf<MetalBatDHeavyBall>(sim.ActiveForm(hero, 3));

            // Red 1 reveals T as MetalBatTUnbroken; resetting & picking Red 2 switches T to MetalBatTCatch.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hero, MetalBatTalents.UnbrokenSpirit));
            Assert.IsFalse(hero.Abilities[7].IsHiddenSlot(hero));
            Assert.IsInstanceOf<MetalBatTUnbroken>(sim.ActiveForm(hero, 7));

            sim.ResetTalents(hero);
            Assert.IsTrue(hero.Abilities[7].IsHiddenSlot(hero));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hero, MetalBatTalents.Technicality));
            Assert.IsFalse(hero.Abilities[7].IsHiddenSlot(hero));
            Assert.IsInstanceOf<MetalBatTCatch>(sim.ActiveForm(hero, 7));
            Assert.AreEqual(ItemId.MetalBatRelic, ItemCatalog.RelicForHero(Loadouts.MetalBat));
        }

        [Test]
        public void PropLaunch_FromBlockedWallOrFenceEdge_ExitsCurbAndFliesCleanly()
        {
            // Screenshot 1 repro: a street lamp anchored inside a solid wall/fence cell (x=500, wall is 480..640)
            // right beside Metal Bat standing in the open arena (x=420). Launching away from wall (-X) must fly cleanly!
            var fenceLamp = new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(500f, 0f), 0f, 0f, 48f, 30f, 30f, 390f);
            var nav = CreateFlatGridWithProps(fenceLamp);
            Assert.IsFalse(nav.IsDashTraversablePoint(500f, 0f), "Setup check: lamp sits on a blocked fence/wall cell.");

            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, new Vector2(410f, 0f), 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(-120f, 0f), 3000f, 315f, Loadouts.Proto);

            // Swing Q toward -X while standing point-blank beside the fence lamp (within PointBlankPropGraceExtra).
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.34);

            var dp = sim.FindDynamicProp(0);
            Assert.IsNotNull(dp, "Q must pick up the wall-edge lamp via point-blank grace.");
            Assert.AreEqual(DynamicPropState.InFlight, dp.State, "Lamp must exit the blocked fence cell and fly instead of blocking on tick 1.");

            float enemyHpBefore = enemy.Health;
            Run(sim, 0.45);
            Assert.Less(enemy.Health, enemyHpBefore - 35f, "Launched fence-edge lamp must fly across arena and hit enemy.");
        }

        [Test]
        public void PropLaunchCaps_Q1_E1BaseE2Technicality_R2BaseR3Technicality_AndENoMultiBat()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.TrashBin, new Vector2(120f, 0f), 0f, 0f, 46f, 46f, 46f, 92f),
                new MapPropDef(1, MapPropKind.Hydrant, new Vector2(180f, 20f), 0f, 0f, 42f, 42f, 42f, 88f),
                new MapPropDef(2, MapPropKind.Bench, new Vector2(220f, -20f), 0f, 0f, 64f, 80f, 32f, 78f),
                new MapPropDef(3, MapPropKind.Cone, new Vector2(250f, 40f), 0f, 0f, 36f, 36f, 36f, 72f),
            };
            var nav = CreateFlatGridWithProps(props);

            // 1. Q launches strictly at most 1 prop.
            var simQ = new Simulation { Nav = nav };
            var mbQ = simQ.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simQ.Apply(mbQ, Order.Cast(0, new Vector2(400f, 0f))));
            Run(simQ, 0.34);
            Assert.AreEqual(1, simQ.DynamicProps.Count, "Q must launch strictly at most 1 prop per swing.");

            // 2. E launches strictly at most 1 prop base (and never re-bats its own launched prop to supersonic speed!),
            //    and 2 props TOTAL with Red 2 Technicality.
            var dashProps = new[]
            {
                new MapPropDef(0, MapPropKind.TrashBin, new Vector2(120f, 0f), 0f, 0f, 46f, 46f, 46f, 92f),
                new MapPropDef(1, MapPropKind.Hydrant, new Vector2(260f, 0f), 0f, 0f, 42f, 42f, 42f, 88f),
                new MapPropDef(2, MapPropKind.Cone, new Vector2(360f, 0f), 0f, 0f, 36f, 36f, 36f, 72f),
                new MapPropDef(3, MapPropKind.Tire, new Vector2(420f, 0f), 0f, 0f, 54f, 54f, 54f, 34f),
            };
            var simEBase = new Simulation { Nav = CreateFlatGridWithProps(dashProps) };
            var mbEBase = simEBase.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simEBase.Apply(mbEBase, Order.Cast(2, new Vector2(800f, 0f))));
            float maxObservedPropSpeed = 0f;
            for (int tick = 0; tick < TestTime.Ticks(0.70); tick++)
            {
                simEBase.Step();
                for (int pi = 0; pi < simEBase.Projectiles.Count; pi++)
                    if (simEBase.Projectiles[pi].MapPropId >= 0)
                        maxObservedPropSpeed = Math.Max(maxObservedPropSpeed, simEBase.Projectiles[pi].Speed);
            }
            Assert.AreEqual(1, simEBase.DynamicProps.Count, "Base E dash must launch strictly at most 1 prop total.");
            Assert.LessOrEqual(maxObservedPropSpeed, 2700f, "E dash must NOT re-bat its own just-launched prop on subsequent ticks.");

            var simETech = new Simulation { Nav = CreateFlatGridWithProps(dashProps) };
            var mbETech = simETech.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simETech.AddTalentCurrency(mbETech, TalentTier.Red, 1));
            Assert.IsTrue(simETech.UnlockTalent(mbETech, MetalBatTalents.Technicality));
            Assert.IsTrue(simETech.Apply(mbETech, Order.Cast(2, new Vector2(800f, 0f))));
            Run(simETech, 0.70);
            Assert.AreEqual(2, simETech.DynamicProps.Count, "Technicality E dash must launch strictly at most 2 props total.");

            // 3. R launches strictly at most 2 existing props base (+2 airborne debris), and 3 existing props (+3 airborne debris) with Red 2 Technicality.
            var simRBase = new Simulation { Nav = nav };
            var mbRBase = simRBase.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simRBase.Apply(mbRBase, Order.Cast(5, new Vector2(400f, 0f))));
            Run(simRBase, 0.52);
            int launchedStaticBase = 0, poppedBase = 0;
            for (int i = 0; i < simRBase.DynamicProps.Count; i++)
            {
                if (simRBase.DynamicProps[i].IsTemporary) poppedBase++;
                else launchedStaticBase++;
            }
            Assert.AreEqual(2, launchedStaticBase, "Base R must launch strictly at most 2 existing map props.");
            Assert.AreEqual(2, poppedBase, "Base R must pop 2 airborne shield props.");

            var simRTech = new Simulation { Nav = nav };
            var mbRTech = simRTech.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simRTech.AddTalentCurrency(mbRTech, TalentTier.Red, 1));
            Assert.IsTrue(simRTech.UnlockTalent(mbRTech, MetalBatTalents.Technicality));
            Assert.IsTrue(simRTech.Apply(mbRTech, Order.Cast(5, new Vector2(400f, 0f))));
            Run(simRTech, 0.52);
            int launchedStaticTech = 0, poppedTech = 0;
            for (int i = 0; i < simRTech.DynamicProps.Count; i++)
            {
                if (simRTech.DynamicProps[i].IsTemporary) poppedTech++;
                else launchedStaticTech++;
            }
            Assert.AreEqual(3, launchedStaticTech, "Technicality R must launch strictly at most 3 existing map props.");
            Assert.AreEqual(3, poppedTech, "Technicality R must pop 3 airborne shield props.");

            // 4. Procedural street clutter (TrashBin, Tire, Crate, Hydrant, Cone) is hidden when no prop-batting hero is in the match!
            var simNoBat = new Simulation { Nav = CreateFlatGridWithProps(dashProps) };
            simNoBat.Spawn(0, Vector2.Zero, 2000f, 315f, Loadouts.Ikki);
            Assert.IsFalse(simNoBat.HasInteractivePropBatter(), "Ikki-only match must not enable procedural street clutter.");
            Assert.IsFalse(simNoBat.IsMapPropAvailable(0), "Procedural clutter must be hidden when no prop batter is in match.");
            simNoBat.Spawn(1, new Vector2(500f, 0f), 2300f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(simNoBat.HasInteractivePropBatter(), "Match with Metal Bat must enable procedural street clutter.");
            Assert.IsTrue(simNoBat.IsMapPropAvailable(0), "Procedural clutter must become active when Metal Bat is in match.");
        }

        [Test]
        public void PropPersistence_SmallPropsBreakOnEnemyHit_StayOnMiss_CarsAlwaysStay()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Hydrant, new Vector2(130f, 0f), 0f, 0f, 42f, 42f, 42f, 88f),
                new MapPropDef(1, MapPropKind.Tree, new Vector2(-130f, 0f), 0f, 0f, 68f, 68f, 68f, 520f),
                new MapPropDef(2, MapPropKind.Car, new Vector2(0f, 140f), 0f, 0f, 95f, 110f, 55f, 90f),
            };
            var nav = CreateFlatGridWithProps(props);
            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 315f, Loadouts.Proto);

            // 1. Small static prop (Hydrant #0) hits enemy -> shatters into Broken (unavailable until round reset).
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.70);
            var hydrant = sim.FindDynamicProp(0);
            Assert.IsNotNull(hydrant);
            Assert.AreEqual(DynamicPropState.Broken, hydrant.State, "Small static prop must shatter into Broken on enemy collision.");

            // 2. Small W-spawned temporary prop hits enemy -> shattered & completely removed from DynamicProps!
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, enemy.Position)));
            Run(sim, 0.28);
            int tempId = -1;
            for (int i = 0; i < sim.DynamicProps.Count; i++)
                if (sim.DynamicProps[i].IsTemporary) tempId = sim.DynamicProps[i].Id;
            Assert.GreaterOrEqual(tempId, 0);

            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.75);
            Assert.IsNull(sim.FindDynamicProp(tempId), "Small temporary W prop must shatter and disappear on enemy collision.");

            // 3. Small prop (Tree #1) misses enemies -> stays Resting where it stopped!
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-500f, 0f))));
            Run(sim, 1.30);
            var tree = sim.FindDynamicProp(1);
            Assert.IsNotNull(tree);
            Assert.AreEqual(DynamicPropState.Resting, tree.State, "Small prop that misses enemies must stay permanently Resting.");
            Assert.Less(tree.Position.X, -300f);

            // 4. Car #2 hits enemy -> ALWAYS stays permanently Resting!
            enemy.Position = new Vector2(0f, 400f);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.85);
            var car = sim.FindDynamicProp(2);
            Assert.IsNotNull(car);
            Assert.AreEqual(DynamicPropState.Resting, car.State, "Cars must ALWAYS remain Resting even after colliding with an enemy.");

            // Snapshot preserves Broken + Resting states accurately.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false) { Nav = nav };
            Restore(mirror, snap);
            Assert.AreEqual(DynamicPropState.Broken, mirror.FindDynamicProp(0).State);
            Assert.AreEqual(DynamicPropState.Resting, mirror.FindDynamicProp(1).State);
            Assert.AreEqual(DynamicPropState.Resting, mirror.FindDynamicProp(2).State);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            // Round reset restores broken props back to origin.
            sim.ResetMapProps();
            Assert.AreEqual(0, sim.DynamicProps.Count);
            Assert.IsTrue(sim.IsMapPropAtOrigin(0));
        }

        [Test]
        public void RoadSurface_WAndR_PopCastIronManholeCovers()
        {
            var nav = CreateFlatGridWithProps(roadOnPositiveY: true);
            Assert.IsTrue(nav.IsRoadPoint(0f, 260f));
            Assert.IsFalse(nav.IsRoadPoint(0f, -260f));

            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, new Vector2(0f, 260f), 2300f, 315f, Loadouts.MetalBat);

            // Cast W on road -> spawns MapPropKind.Manhole!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(200f, 260f))));
            Run(sim, 0.28);
            Assert.AreEqual(1, sim.DynamicProps.Count);
            Assert.AreEqual(MapPropKind.Manhole, sim.DynamicProps[0].Kind, "W cast on road must pop a cast-iron Manhole cover.");

            // Cast R on road -> pops 2 Manhole covers base!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, new Vector2(200f, 260f))));
            Run(sim, 0.52);
            int manholeCount = 0;
            for (int i = 0; i < sim.DynamicProps.Count; i++)
                if (sim.DynamicProps[i].Kind == MapPropKind.Manhole) manholeCount++;
            Assert.AreEqual(3, manholeCount, "Base R cast on road must pop 2 Manhole covers (3 total with W).");

            // Move off-road (y = -260) and cast W -> pops regular urban clutter (TrashBin), NOT a manhole.
            mb.Position = new Vector2(0f, -260f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(200f, -260f))));
            Run(sim, 0.28);
            var offRoad = sim.DynamicProps[sim.DynamicProps.Count - 1];
            Assert.AreNotEqual(MapPropKind.Manhole, offRoad.Kind, "Off-road W must spawn regular urban street clutter.");
        }

        [Test]
        public void F_SavageTornado_FinalStun_Lvl2DefensePiercedByTargetedSkills_NoProps()
        {
            var carProp = new MapPropDef(0, MapPropKind.Car, new Vector2(140f, 0f), 0f, 0f, 95f, 110f, 55f, 90f);
            var nav = CreateFlatGridWithProps(carProp);
            var sim = new Simulation { Nav = nav };

            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 315f, Loadouts.MetalBat);
            var f = MetalBatF.Of(mb);

            // Start F spinning -> LVL 2 defense + never kicks Car #0.
            Assert.IsTrue(sim.Apply(mb, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.34);
            Assert.IsTrue(f.IsSpinning);
            Assert.IsTrue(sim.IsMapPropAtOrigin(0), "Savage Tornado F must NEVER kick map props.");

            // 1. Non-targeted LVL 2 skill is BLOCKED by F's LVL 2 defense.
            var nonTargetedDef = sim.ResolveDefense(mb, 2, new Vector2(-1f, 0f), enemy.Position, canParry: false, out _,
                attacker: enemy, isUnitTargeted: false);
            Assert.AreEqual(DefenseResult.Blocked, nonTargetedDef, "F must grant LVL 2 defense against non-targeted attacks.");

            // 2. Unit-targeted LVL 2 skill BYPASSES F's defense!
            var targetedDef = sim.ResolveDefense(mb, 2, new Vector2(-1f, 0f), enemy.Position, canParry: false, out _,
                attacker: enemy, isUnitTargeted: true);
            Assert.AreEqual(DefenseResult.NoDefense, targetedDef, "Unit-targeted skills must pierce F's defense.");

            // 3. Unit-targeted tracking projectile (TargetUnitId == mb.Id) is NOT deflected by F and hits Metal Bat!
            var trackingParams = ProjectileParams.Tracking(mb.Id, radius: 42f, level: 2);
            var trackingProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 1400f, 1000f, 2.0f,
                trackingParams, origin: new Vector2(280f, 0f));
            Run(sim, 0.08);
            Assert.AreEqual(1, trackingProj.Team, "Unit-targeted tracking projectile must not be deflected by F.");

            // 4. Non-targeted linear LVL 2 projectile at 340 u IS deflected cleanly.
            var linearParams = ProjectileParams.Linear(radius: 48f, level: 2, destroyOnHit: true);
            var linearProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 900f, 1200f, 2.0f,
                linearParams, origin: new Vector2(340f, 0f));
            Run(sim, 0.05);
            Assert.AreEqual(0, linearProj.Team, "Non-targeted LVL 2 projectile must be deflected by F.");

            // 5. Let spin run to final tick -> enemy receives final 0.65 s stun + knockback!
            enemy.Position = new Vector2(0f, 200f); // Clear of Car #0 at (140, 0)
            Run(sim, 2.50);
            Assert.IsFalse(f.IsSpinning);
            Assert.IsTrue(enemy.IsStunned, "Savage Tornado final tick must apply stun.");
            Assert.Greater(enemy.Position.Y, 340f, "Savage Tornado final tick must knock enemy back.");

            // 6. Yellow 3 Hurricane Tornado: +0.8 s duration, LVL 3 defense, +7.5% extra MS (+17.5% total),
            //    ignores move-speed slows (NOT time slows!), and no longer ignores stuns.
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.HurricaneTornado));
            f.CooldownRemaining = 0f;
            Assert.AreEqual(25f, f.EffectiveCooldown(mb), 1e-3f, "F Savage Tornado CD must be 25 s.");
            Assert.IsTrue(sim.Apply(mb, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.34);
            Assert.IsTrue(f.IsSpinning);
            Assert.AreEqual(3, f.EffectiveDeflectLevel(mb));
            Assert.AreEqual(17.5f, f.EffectiveSpinMoveSpeedPct(mb), 1e-3f);
            float msDuringHurricane = mb.CurrentMoveSpeed;
            // Move-speed slow debuffs (-50% crippled & -99% Kiritsugu bullet) must NOT reduce CurrentMoveSpeed while spinning!
            sim.ApplyModifier<MetalBatCrippledModifier>(mb, enemy, 1.0f);
            Assert.AreEqual(msDuringHurricane, mb.CurrentMoveSpeed, 1e-2f, "Hurricane Tornado must ignore move-speed slows.");
            // Time slow MUST still slow movement distance per second!
            mb.TimeScale = 0.5f;
            mb.Position = Vector2.Zero;
            sim.Apply(mb, Order.Move(new Vector2(600f, 0f)));
            Run(sim, 0.40);
            Assert.AreEqual(msDuringHurricane * 0.5f * 0.40f, mb.Position.X, 12f, "Hurricane Tornado must NOT ignore time slows.");
            mb.TimeScale = 1f;
            // Dispellable stun now interrupts Hurricane Tornado!
            sim.ApplyModifier<StunModifier>(mb, enemy, 0.5f);
            Run(sim, 0.05);
            Assert.IsFalse(f.IsSpinning, "Hurricane Tornado must no longer ignore stuns.");
        }

        [Test]
        public void FightingSpirit_ScalesStrengthMsCastSpeed_NeverGrantsLevel_AndNeverSlowsOwnProjectiles()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 315f, Loadouts.Proto);
            var d = MetalBatD.Of(mb);
            var q = MetalBatQ.Of(mb);
            var r = MetalBatR.Of(mb);

            float strAt0 = mb.Strength;
            float msAt0 = mb.CurrentMoveSpeed;
            float qCastAt0 = q.CastTimeFor(mb);
            Assert.AreEqual(1, q.EffectiveCombatLevel(mb));
            Assert.AreEqual(2, r.EffectiveCombatLevel(mb));

            d.FillMaxSpirit(sim, mb);
            Run(sim, 0.05);

            Assert.AreEqual(100f, d.Spirit, 0.5f);
            Assert.AreEqual(strAt0 + 15f, mb.Strength, 0.2f, "100 Spirit must grant +15 Strength (+1.5 per 10 Spirit).");
            Assert.AreEqual(1f, mb.OutgoingDamageMultiplier, 1e-4f, "Fighting Spirit must no longer grant % outgoing damage.");
            Assert.AreEqual(msAt0 + 56f, mb.CurrentMoveSpeed, 1.5f, "100 Spirit must grant +56 Move Speed.");
            Assert.AreEqual(qCastAt0 / 1.15f, q.CastTimeFor(mb), 0.01f, "100 Spirit must accelerate cast/animation speed by +15%.");
            Assert.AreEqual(1, q.EffectiveCombatLevel(mb), "Fighting Spirit must NEVER grant bonus Combat Level to Q.");
            Assert.AreEqual(2, r.EffectiveCombatLevel(mb), "Fighting Spirit must NEVER grant bonus Combat Level to R.");

            // Own non-prop projectiles (e.g. PigBrick) must NOT be slowed by Metal Bat's own D passive!
            Simulation.Face(mb, Vector2.UnitX, instant: true);
            var ownProj = sim.LaunchProjectile(mb, null, Vector2.UnitX, 1200f, 1000f, 2f,
                ProjectileParams.Linear(radius: 40f, level: 1), origin: new Vector2(60f, 90f), sourceItem: ItemId.PigBrick);
            var foeProj = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 1000f, 2f,
                ProjectileParams.Linear(radius: 40f, level: 1), origin: new Vector2(220f, -90f));
            Run(sim, 0.10);
            Assert.Greater(ownProj.Traveled, 100f, "D passive must NOT slow Metal Bat's own projectiles.");
            Assert.Less(foeProj.Traveled, 30f, "D passive must still strongly slow enemy projectiles in front.");
        }

        [Test]
        public void YellowTalents_Baseball_HeavyBallSweepingBowling_ProAthlete()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var e1 = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 315f, Loadouts.Ikki);
            var e2 = sim.Spawn(1, new Vector2(460f, 0f), 3000f, 315f, Loadouts.Zenitsu);
            var q = MetalBatQ.Of(mb);

            // Base Q has 1 charge (no slot counter badge); Yellow 4 Pro Athlete grants a 2nd charge (2/2)!
            Assert.AreEqual(1, q.EffectiveMaxCharges(mb));
            Assert.AreEqual((0, 0), q.SlotCounter(mb));

            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.Baseball));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.HeavyBall));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.ProAthlete));
            Assert.AreEqual(2, q.EffectiveMaxCharges(mb));
            Assert.AreEqual((2, 2), q.SlotCounter(mb));

            // 1. Yellow 1 (Baseball) + Yellow 4 (Pro Athlete): 2 Q charges & +20% faster Q cast.
            //    With 2 charges, Baseball activates only once 0 charges remain (1st throw 2->1, 2nd throw 1->0->refund to 1).
            Assert.AreEqual(0.28f / MetalBatTalents.ProAthleteQCastSpeedScale, q.CastTimeFor(mb), 0.005f, "Pro Athlete must accelerate Q cast by +20%.");
            Assert.AreEqual(350f, MetalBatDHeavyBall.Of(mb).CastRange, 1e-3f, "Heavy Ball cast range must be 350 u.");
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(0f, 200f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(0f, 400f))));
            Run(sim, 0.30);
            Assert.AreEqual(1, q.Charges, "With 2 Q charges, 1st airborne bat spends own charge (2 -> 1) without Baseball penalty.");
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(0f, 200f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(0f, 400f))));
            Run(sim, 0.30);
            Assert.AreEqual(1, q.Charges, "When 2nd charge hits 0, Baseball must refund Q back to 1 charge.");
            Assert.IsTrue(q.NextCastBaseballFunded);
            q.RefillCharges(mb);
            MetalBatW.Of(mb).RefillCharges(mb);

            // 2. Yellow 2 (Heavy Ball): Active D launches e1 airborne; Q hits e1 at +1 LVL (piercing LVL 1 defense!),
            //    launches e1 960 u with SweepEnemies, carrying e2 forward along with e1!
            e1.Position = new Vector2(180f, 0f);
            e1.Knockback = null;
            e2.Position = new Vector2(460f, 0f);
            Assert.IsTrue(sim.Apply(mb, Order.CastOn(3, e1.Id, e1.Position)));
            Run(sim, 0.34);
            var launchedMod = MetalBatLaunchedModifier.Of(e1);
            Assert.IsNotNull(launchedMod, "Active D Heavy Ball must apply MetalBatLaunchedModifier.");
            Assert.IsFalse(e1.IsStunned, "Active D Heavy Ball must NOT stun.");
            Assert.IsTrue(e1.IsRooted, "Active D Heavy Ball must root while airborne.");
            Assert.Greater(sim.UnitHeight(e1), 40f, "Launched enemy must float up in the air.");

            // Give e1 a LVL 1 defense -> normal LVL 1 Q would be blocked, but Heavy Ball Q (+1 LVL = LVL 2) must pierce!
            sim.ApplyDefense(e1, e1, level: 1, duration: 2.0f, angle: 360f, ParryKind.None);
            float e2HpBefore = e2.Health;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(600f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(1, q.Charges, "Casting Q on hero with Pro Athlete must spend 1 of 2 charges.");
            Assert.Greater(q.ChargeRestoreRemaining, 0f);

            Assert.IsNull(MetalBatLaunchedModifier.Of(e1));
            Assert.IsNotNull(e1.Knockback);
            Assert.IsTrue(e1.Knockback.SweepEnemies, "Q on Heavy Ball target must enable sweeping multi-enemy bowling.");
            Run(sim, 0.58);
            Assert.Greater(e1.Position.X, 820f, "Heavy Ball Q must launch e1 ~680 u.");
            Assert.Less(e2.Health, e2HpBefore, "Sweeping e1 must collide with and damage e2.");
            Assert.Greater(e2.Position.X, 650f, "Sweeping e1 must carry collided e2 forward together!");

            // 3. Yellow 4 (Pro Athlete): 2nd Q charge casts immediately without waiting for recharge, snapshot round-trips
            //    charges + restore timer, 0 charges rejects cast until recharged, and off-axis click aims knockback!
            var e3 = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 315f, Loadouts.Proto);
            var clickPoint = new Vector2(180f, 520f); // Far off-axis +Y from e3
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, clickPoint)), "Pro Athlete 2nd Q charge must cast immediately while 1st recharges.");
            Run(sim, 0.34);
            Assert.AreEqual(0, q.Charges, "Spending 2nd Q charge must reach 0/2.");
            Assert.IsFalse(sim.Apply(mb, Order.Cast(0, clickPoint)), "Q must reject cast when 0/2 charges remain.");

            var qSnap = Snapshot(sim);
            var qMirror = new Simulation(isAuthority: false);
            Restore(qMirror, qSnap);
            var mq = MetalBatQ.Of(qMirror.GetUnit(mb.Id));
            Assert.AreEqual(0, mq.Charges);
            Assert.AreEqual(q.ChargeRestoreRemaining, mq.ChargeRestoreRemaining, 1e-4f);
            CollectionAssert.AreEqual(qSnap, Snapshot(qMirror));

            Run(sim, 0.50);
            Assert.Greater(e3.Position.Y, 240f, "Pro Athlete must aim knockback straight toward off-axis clicked point.");

            // Recharge restores 1st charge; Zelretch/RefillCharges restores remaining charge time accurately.
            Run(sim, 5.0);
            Assert.AreEqual(1, q.Charges, "Q must recharge 1st charge after 6.0 s.");
            float restoredCd = q.RefillCharges(mb);
            Assert.Greater(restoredCd, 0f);
            Assert.AreEqual(2, q.Charges);
            Assert.AreEqual(0f, q.ChargeRestoreRemaining, 1e-4f);

            var e4 = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 315f, Loadouts.Proto);
            // Click slightly short (30 u in front of e4's center, between mb and e4): must knock FORWARD (+X), not backward!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(150f, 0f))));
            Run(sim, 0.80);
            Assert.Greater(e4.Position.X, 420f, "Pro Athlete clicking on/slightly short of target must still knock forward.");

            // Resetting talents at 0/2 charges migrates ChargeRestoreRemaining back into ordinary CooldownRemaining!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(0, q.Charges);
            float remBeforeReset = q.ChargeRestoreRemaining;
            Assert.Greater(remBeforeReset, 0.5f);
            sim.ResetTalents(mb);
            Assert.AreEqual(1, q.EffectiveMaxCharges(mb));
            Assert.AreEqual(remBeforeReset, q.CooldownRemaining, 0.05f);
            Assert.AreEqual(0f, q.ChargeRestoreRemaining, 1e-4f);
        }

        [Test]
        public void Knockback_PassesSmallSidewalkObstaclesAndFlatManholes_OnlySlamsRealWalls()
        {
            const int w = 64, h = 64;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float wy = -2048f + (y + 0.5f) * cell;
                for (int x = 0; x < w; x++)
                {
                    float wx = -2048f + (x + 0.5f) * cell;
                    // Put a 2x2 small sidewalk obstacle (pole/curb) at x=192..256, y=-64..64 right behind enemy!
                    bool smallObs = wx >= 192f && wx <= 256f && wy >= -64f && wy <= 64f;
                    flags[y * w + x] = smallObs ? MapNavGrid.NavDashPassable : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 3000f, 315f, Loadouts.Proto);

            // Spawn a flat resting manhole cover right along the knockback path (x = 320).
            var manhole = sim.SpawnAirborneProp(mb, MapPropKind.Manhole, new Vector2(320f, 0f), 0f, 0.1f, 40f, 0);
            Run(sim, 0.15);
            Assert.AreEqual(DynamicPropState.Resting, manhole.State);

            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(600f, 0f))));
            Run(sim, 0.85);
            Assert.Greater(enemy.Position.X, 400f, "Knocked enemy must fly cleanly over 1-cell sidewalk poles/curbs and flat resting manholes.");
        }

        [Test]
        public void Red1_UnbrokenSpirit_150Cap_Drain20To40_ForcedDeathAt10s_CappedHeal_AndCounterTUnbroken()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Ikki);
            var d = MetalBatD.Of(mb);
            var tUnbroken = MetalBatTUnbroken.Of(mb);

            Assert.AreEqual(100f, d.MaxSpirit(mb), 1e-3f, "Base Spirit cap must be 100 before Unbroken Spirit.");
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.UnbrokenSpirit));

            // 1. Unbroken Spirit raises Fighting Spirit cap to 150, adds +0.5 extra STR/10 Spirit (+2.0 total = +30 STR),
            //    and grants up to +10% Magic Resistance (no incoming DR).
            Assert.AreEqual(150f, d.MaxSpirit(mb), 1e-3f, "Unbroken Spirit must raise Fighting Spirit cap to 150.");
            d.FillMaxSpirit(sim, mb);
            Assert.AreEqual(150f, d.Spirit, 1e-3f);
            Assert.AreEqual(72f + 30f, mb.Strength, 0.2f, "Unbroken Spirit at 150 Spirit must grant +30 STR (+2.0 per 10).");
            Assert.AreEqual(315f + 70f, mb.CurrentMoveSpeed, 1.5f, "Unbroken Spirit at 150 Spirit must grant +70 Move Speed.");
            Assert.AreEqual(0.35f, mb.MagicResistance, 1e-3f, "Unbroken Spirit at 150 Spirit must grant +10% MR (0.25 -> 0.35).");
            Assert.AreEqual(0f, mb.IncomingDamageReduction, 1e-4f, "Unbroken Spirit must no longer grant IncomingDamageReduction.");
            Assert.IsTrue(sim.TryGetResourceBar(mb, out var bar));
            Assert.AreEqual(150f, bar.Max, 1e-3f);

            // 2. T «НЕ УПАЛ» is NoTarget counter stance (25 s CD), rejected when >= 50% HP.
            Assert.AreEqual(25f, tUnbroken.EffectiveCooldown(mb), 1e-3f);
            Assert.IsFalse(tUnbroken.RequiresUnitTarget, "T Unbroken must be a NoTarget counter ability.");
            Assert.IsFalse(sim.Apply(mb, Order.Cast(7, Vector2.Zero)), "T Unbroken must be unusable at >= 50% HP.");

            // 3. Passive <50% HP heal (0.45..1.25%/s), stops strictly at 49% MaxHP,
            //    and hard-caps per round at 25% MaxHP!
            mb.Health = mb.MaxHealth * 0.40f; // 920 HP; 49% = 1127 HP
            float remBefore = d.UnbrokenRoundHealRemaining(mb);
            Assert.Greater(remBefore, 280f);
            Run(sim, 12.0);
            Assert.LessOrEqual(mb.Health, mb.MaxHealth * 0.49f + 0.5f, "Passive Unbroken heal must never exceed 49% MaxHP.");
            Assert.Greater(mb.Health, mb.MaxHealth * 0.48f, "Passive Unbroken heal must heal up to 49% MaxHP.");
            Assert.Less(d.UnbrokenRoundHealRemaining(mb), remBefore - 180f, "UnbrokenRoundHealRemaining must decrease as Metal Bat heals.");

            // Even with huge RoundSpiritGained, round heal cap never exceeds 25% MaxHP!
            d.RoundSpiritGained = 5000f;
            Assert.AreEqual(mb.MaxHealth * 0.25f, d.UnbrokenRoundHealCap(mb), 0.5f, "Unbroken round heal cap must hard-cap at 25% MaxHP.");
            float roundCap = d.UnbrokenRoundHealCap(mb);
            mb.Health = 100f;
            d.Spirit = 150f;
            d.OutOfCombatElapsed = 0f;
            Run(sim, 25.0);
            Assert.LessOrEqual(d.RoundSpiritHealed, roundCap + 1.0f, "Passive heal must strictly respect 25% MaxHP round cap.");
            Assert.LessOrEqual(d.UnbrokenRoundHealRemaining(mb), 1.0f);

            // 4. T «НЕ УПАЛ» counter stance at <50% HP -> negates hit, teleports behind attacker, slowly charges
            //    with LVL 3 defense + stun & knockback immunity -> strips ALL Spirit (+0.75%/Spirit dmg) and lands lethal slam!
            Simulation.Face(enemy, new Vector2(1f, 0f), instant: true);
            enemy.Health = 220f;
            mb.Position = Vector2.Zero;
            mb.Health = mb.MaxHealth * 0.20f;
            d.Spirit = 40f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)), "T Unbroken must activate counter stance at < 50% HP.");
            Run(sim, 0.05);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);

            // Snapshot round-trip during Stance.
            var snapStance = Snapshot(sim);
            var mirrorStance = new Simulation(isAuthority: false);
            Restore(mirrorStance, snapStance);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, MetalBatTUnbroken.Of(mirrorStance.GetUnit(mb.Id)).Stage);
            CollectionAssert.AreEqual(snapStance, Snapshot(mirrorStance));

            // Enemy hits below 75 damage do NOT proc counter stance; exact 75+ damage negates hit, teleports behind enemy, starts 0.58 s Windup with LVL 3 defense!
            Assert.AreEqual(75f, tUnbroken.CounterMinDamage, 1e-4f);
            float hpBeforeChip = mb.Health;
            Assert.AreEqual(74f, sim.ApplyDamage(enemy, mb, 74f), 0.01f, "Hits below 75 damage must pass through without proccing T Unbroken.");
            Assert.AreEqual(hpBeforeChip - 74f, mb.Health, 0.01f);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage, "74 damage must leave T Unbroken in Stance.");
            Assert.AreEqual(0f, mb.Position.X, 1e-3f, "74 damage must not teleport Metal Bat.");

            d.Spirit = 40f;
            float hpBeforeCounter = mb.Health;
            float dealtCountered = sim.ApplyDamage(enemy, mb, 75f);
            Assert.AreEqual(0f, dealtCountered, 1e-4f, "Counter stance must negate incoming enemy damage >= 75.");
            Assert.AreEqual(hpBeforeCounter, mb.Health, 1e-3f);
            Assert.AreEqual(MetalBatUnbrokenStage.Windup, tUnbroken.Stage);
            Assert.Less(mb.Position.X, enemy.Position.X, "Counter proc must teleport Metal Bat behind enemy's back.");
            Assert.AreEqual(40f, d.Spirit, 1e-3f, "Counter proc must not grant free extra Spirit before consuming Spirit on slam.");
            var chargeDef = mb.FindModifier<DefenseModifier>();
            Assert.IsNotNull(chargeDef, "Slow charge windup must grant active defense.");
            Assert.AreEqual(3, chargeDef.Level, "Slow charge windup must grant LVL 3 defense.");

            // Snapshot round-trip during Windup.
            var snapWindup = Snapshot(sim);
            var mirrorWindup = new Simulation(isAuthority: false);
            Restore(mirrorWindup, snapWindup);
            Assert.AreEqual(MetalBatUnbrokenStage.Windup, MetalBatTUnbroken.Of(mirrorWindup.GetUnit(mb.Id)).Stage);
            CollectionAssert.AreEqual(snapWindup, Snapshot(mirrorWindup));

            // Knockback during slow charge must still be blocked while Windup finishes.
            var posBeforeCc = mb.Position;
            sim.ApplyKnockback(mb, enemy, new Vector2(-1f, 0f), 400f, 0.30f);
            Assert.IsNull(mb.Knockback, "Slow charge windup must block knockback.");

            bool sawKillCue = false;
            for (int tick = 0; tick < 45; tick++)
            {
                sim.Step();
                for (int i = 0; i < sim.Events.Count; i++)
                    if (sim.Events[i].Kind == SimEventKind.AbilityCue && sim.Events[i].SecondaryId == MetalBatTUnbroken.CueUnbrokenKill)
                        sawKillCue = true;
            }
            Assert.AreEqual(posBeforeCc.X, mb.Position.X, 1f, "Metal Bat must remain anchored during slow charge.");
            Assert.AreEqual(MetalBatUnbrokenStage.None, tUnbroken.Stage);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "T Unbroken slam must completely strip Fighting Spirit from Metal Bat.");
            Assert.IsNull(mb.FindModifier<DefenseModifier>(), "Temporary charge defense must clear after slam.");
            Assert.IsFalse(enemy.IsAlive, "Low-HP counter T Unbroken slam must obliterate low-HP enemy.");
            Assert.IsTrue(sawKillCue, "Lethal T Unbroken must emit CueUnbrokenKill for arterial blood explosion.");

            // Sub-case: dispellable stun during T Unbroken Windup MUST now interrupt the charge!
            var simStun = new Simulation();
            var mbStun = simStun.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var foeStun = simStun.Spawn(1, new Vector2(200f, 0f), 3000f, 315f, Loadouts.Proto);
            Assert.IsTrue(simStun.AddTalentCurrency(mbStun, TalentTier.Red, 1));
            Assert.IsTrue(simStun.UnlockTalent(mbStun, MetalBatTalents.UnbrokenSpirit));
            mbStun.Health = mbStun.MaxHealth * 0.25f;
            var tStun = MetalBatTUnbroken.Of(mbStun);
            Assert.IsTrue(simStun.Apply(mbStun, Order.Cast(7, Vector2.Zero)));
            simStun.ApplyDamage(foeStun, mbStun, 120f);
            Assert.AreEqual(MetalBatUnbrokenStage.Windup, tStun.Stage);
            simStun.Step();
            simStun.ApplyModifier<StunModifier>(mbStun, foeStun, 0.40f);
            Run(simStun, 0.05);
            Assert.AreEqual(MetalBatUnbrokenStage.None, tStun.Stage, "Stun must interrupt T Unbroken windup.");
            Assert.IsNull(mbStun.FindModifier<DefenseModifier>(), "Interrupted T Unbroken windup must clear temporary charge defense.");

            // 5. Lethal damage with Spirit > 0 enters Undying at 1 HP, drains 20/s -> dies when Spirit reaches 0!
            mb.Health = 1f;
            d.Spirit = 40f; // At 20/s lasts ~2.0 s
            sim.ApplyDamage(enemy, mb, 99999f);
            Assert.IsTrue(mb.IsAlive);
            Assert.AreEqual(1f, mb.Health, 0.01f);
            Assert.IsNotNull(MetalBatUndyingModifier.Of(mb));
            Run(sim, 1.0);
            Assert.IsTrue(mb.IsAlive);
            Assert.AreEqual(20f, d.Spirit, 1.5f, "Undying must drain 20 Spirit/s during first 5 s.");
            Run(sim, 1.2);
            Assert.IsFalse(mb.IsAlive, "Metal Bat must die immediately once Fighting Spirit reaches 0 during Undying.");

            // 6. Guaranteed death at 10.0 s even if Spirit is continuously refilled, and drain escalates to 40/s after 5 s!
            var sim2 = new Simulation();
            var mb2 = sim2.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var foe2 = sim2.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Proto);
            var d2 = MetalBatD.Of(mb2);
            Assert.IsTrue(sim2.AddTalentCurrency(mb2, TalentTier.Red, 1));
            Assert.IsTrue(sim2.UnlockTalent(mb2, MetalBatTalents.UnbrokenSpirit));
            d2.Spirit = 150f;
            sim2.ApplyDamage(foe2, mb2, 99999f);
            Assert.IsNotNull(MetalBatUndyingModifier.Of(mb2));

            // Keep Spirit topped up across 5.5 s to verify 40/s post-5s drain rate.
            for (int sec = 0; sec < 5; sec++)
            {
                d2.Spirit = 150f;
                Run(sim2, 1.0);
            }
            Assert.IsTrue(mb2.IsAlive);
            d2.Spirit = 150f;
            Run(sim2, 1.0); // 5..6 s -> drains 40/s!
            Assert.AreEqual(110f, d2.Spirit, 1.5f, "Undying Spirit drain must escalate to 40/s after 5 seconds.");

            for (int sec = 0; sec < 4; sec++)
            {
                d2.Spirit = 150f;
                Run(sim2, 1.0);
            }
            Run(sim2, 0.25);
            Assert.IsFalse(mb2.IsAlive, "Undying must ALWAYS kill Metal Bat after 10 seconds even with full Spirit.");
        }

        [Test]
        public void Red2_Technicality_360Slow_ExtraBatLvl_AndTCatchObjectAndTwoStageHero()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 3000f, 315f, Loadouts.Proto);
            var d = MetalBatD.Of(mb);
            var tCatch = MetalBatTCatch.Of(mb);

            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.Technicality));

            // 1. Passive D slows projectiles 360° all around (even behind Metal Bat!).
            Simulation.Face(mb, new Vector2(1f, 0f), instant: true);
            Assert.AreEqual(360f, d.EffectiveSlowAngle(mb), 1e-3f);
            var rearProj = sim.LaunchProjectile(enemy, null, new Vector2(1f, 0f), 1500f, 1200f, 2.0f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: true), origin: new Vector2(-260f, 0f));
            Run(sim, 0.12);
            Assert.Less(rearProj.Position.X, -200f, "Technicality must slow projectiles behind Metal Bat (360°).");

            // 2. Batted enemy projectile gains standard +1 LVL (no extra LVL from Technicality), Q gets -1.5 s CD & 1.73x STR dmg,
            //    T Catch has 18.75 s CD, and batted projectile arms T Catch for object/projectile slam!
            var q = MetalBatQ.Of(mb);
            Assert.AreEqual(4.5f, q.EffectiveCooldown(mb), 1e-3f, "Technicality must reduce Q cooldown by 1.5 s (6.0 -> 4.5).");
            Assert.AreEqual(1.73f, q.EffectiveDamageMultiplier(mb), 1e-3f, "Technicality must raise Q damage multiplier to 1.73x STR.");
            Assert.AreEqual(18.75f, tCatch.EffectiveCooldown(mb), 1e-3f, "Technicality T Catch cooldown must be 18.75 s.");
            var frontProj = sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 1000f, 1200f, 2.5f,
                ProjectileParams.Linear(radius: 44f, level: 1, destroyOnHit: true), origin: new Vector2(140f, 0f));
            enemy.Position = new Vector2(900f, 0f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.32);
            Assert.AreEqual(2, frontProj.Params.Level, "Technicality must no longer add an extra +1 LVL (base +1 only).");
            Assert.AreEqual(MetalBatCatchTargetKind.Projectile, tCatch.TargetKind);

            // Press T (slot index 7 -> resolves to MetalBatTCatch) -> zips to projectile/impact and ground-slams!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Run(sim, 0.22);
            Assert.Greater(mb.Position.X, 400f, "T Catch on batted projectile must zip Metal Bat forward and slam.");
            Assert.Greater(tCatch.CooldownRemaining, 1f);

            // 3. Two-stage Hero T Catch: knock hero with Q -> 1st T intercepts & reverse-bats (0 CD, Stage 1) -> 2nd T zips & slams!
            tCatch.CooldownRemaining = 0f;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            mb.Position = Vector2.Zero;
            enemy.Knockback = null;
            enemy.Position = new Vector2(160f, 0f);
            enemy.Health = 3000f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.34);
            Assert.AreEqual(MetalBatCatchTargetKind.Hero, tCatch.TargetKind);
            Assert.AreEqual(0, tCatch.CatchStage);

            // 1st T press: reverse-bats enemy back toward -X and keeps T off cooldown in Stage 1!
            Run(sim, 0.10);
            float enemyXBeforeReverse = enemy.Position.X;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Run(sim, 0.22);
            Assert.AreEqual(1, tCatch.CatchStage, "1st T press on knocked hero must open Stage 1 recast.");
            Assert.AreEqual(0f, tCatch.CooldownRemaining, 1e-4f, "1st T press on hero must defer cooldown for Stage 1 slam.");

            // Snapshot round-trips Stage 1 T Catch cleanly!
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            Assert.AreEqual(1, MetalBatTCatch.Of(mirror.GetUnit(mb.Id)).CatchStage);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            Run(sim, 0.20);
            Assert.Less(enemy.Position.X, enemyXBeforeReverse - 80f, "1st T press must reverse-bat hero back in opposite direction.");

            // 2nd T press: zips to reverse-batted hero and delivers AoE ground slam + starts cooldown!
            float enemyHpBeforeSlam = enemy.Health;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Run(sim, 0.22);
            Assert.AreEqual(MetalBatCatchTargetKind.None, tCatch.TargetKind);
            Assert.Greater(tCatch.CooldownRemaining, 1f, "2nd T press slam must put T Catch on cooldown.");
            Assert.Less(enemy.Health, enemyHpBeforeSlam - 85f, "2nd T press must deliver heavy ground-slam damage.");
        }

        [Test]
        public void WhiteTalents_MechanicsAndZeroCooldownReductions()
        {
            var nav = CreateFlatGridWithProps();
            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, Vector2.Zero, 2000f, 315f, Loadouts.MetalBat);
            var victim = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 315f, Loadouts.Ikki);
            var bystander = sim.Spawn(1, new Vector2(200f, 150f), 3000f, 315f, Loadouts.Zenitsu);

            float qBaseCd = mb.Abilities[0].EffectiveCooldown(mb);
            float wBaseRestore = MetalBatW.Of(mb).EffectiveChargeRestoreTime(mb);
            float eBaseCd = mb.Abilities[2].EffectiveCooldown(mb);
            float fBaseCd = mb.Abilities[4].EffectiveCooldown(mb);
            float rBaseCd = mb.Abilities[5].EffectiveCooldown(mb);

            Assert.AreEqual(0, MetalBatW.Of(mb).EffectiveShieldLevel(mb), "Base W airborne objects must have no shield before Pitch King.");

            // Unlock all 8 White talents.
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.White, 8));
            for (int i = 0; i < 8; i++)
                Assert.IsTrue(sim.UnlockTalent(mb, i));

            // Zero cooldown reductions across all abilities!
            Assert.AreEqual(qBaseCd, mb.Abilities[0].EffectiveCooldown(mb), 1e-4f);
            Assert.AreEqual(wBaseRestore, MetalBatW.Of(mb).EffectiveChargeRestoreTime(mb), 1e-4f);
            Assert.AreEqual(eBaseCd, mb.Abilities[2].EffectiveCooldown(mb), 1e-4f);
            Assert.AreEqual(fBaseCd, mb.Abilities[4].EffectiveCooldown(mb), 1e-4f);
            Assert.AreEqual(rBaseCd, mb.Abilities[5].EffectiveCooldown(mb), 1e-4f);

            // W0 HeavyAlloy (+150 MaxHP: 2000 -> 2150, +10 STR) & W6 PitchKing (3 W charges, LVL 1 airborne shield).
            Assert.AreEqual(2150f, mb.MaxHealth, 1e-2f);
            Assert.AreEqual(2150f, mb.Health, 1e-2f);
            Assert.AreEqual(82f, mb.Strength, 1e-2f);
            Assert.AreEqual(3, MetalBatW.Of(mb).EffectiveMaxCharges(mb));
            Assert.AreEqual(1, MetalBatW.Of(mb).EffectiveShieldLevel(mb));

            // W1 TemperedBat (+100 u KB, wall-slam -50% slow for 1.0 s with zero heal reduction).
            Assert.AreEqual(350f, MetalBatQ.Of(mb).EffectiveKnockbackDistance(mb), 1e-2f);
            mb.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.55);
            var crip = MetalBatCrippledModifier.Of(victim);
            Assert.IsNotNull(crip, "Tempered Bat must apply Crippled -50% slow on wall-slam.");
            Assert.AreEqual(50f, crip.SlowPct, 1e-3f);
            Assert.AreEqual(1.0f, crip.TotalDuration, 1e-3f);
            Assert.AreEqual(1.0f, victim.IncomingHealingMultiplier, 1e-4f, "Tempered Bat must no longer reduce incoming healing.");

            // W2 CurbRicochet: launched street object bounces once off solid wall (x=480) and flies back!
            mb.Position = new Vector2(260f, 0f);
            victim.Position = new Vector2(-1200f, 1200f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(460f, 0f))));
            Run(sim, 0.25);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(560f, 0f))));
            Run(sim, 0.42);
            Projectile bouncedProj = null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].MapPropId >= 0) bouncedProj = sim.Projectiles[i];
            Assert.IsNotNull(bouncedProj, "Curb Ricochet must keep launched prop alive after wall bounce.");
            Assert.IsTrue(bouncedProj.Ricocheted, "Launched prop must mark Ricocheted after bouncing off wall.");
            Assert.Less(bouncedProj.Direction.X, -0.5f, "Launched prop must reflect back off wall along -X.");

            // W4 RecklessCharge: E dash grants 10% MaxHP barrier on enemy hero hit.
            mb.Position = Vector2.Zero;
            bystander.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(2, bystander.Position)));
            Run(sim, 0.45);
            var barrier = MetalBatBarrierModifier.Of(mb);
            Assert.IsNotNull(barrier, "Reckless Charge must grant a barrier on E hero hit.");
            Assert.Greater(barrier.CurrentAmount, 200f);

            // W3 UrbanArsenal (shrapnel splash) + W7 SpiritGrip (+12 Spirit & Haste on bat).
            mb.Position = Vector2.Zero;
            victim.Position = new Vector2(360f, 0f);
            bystander.Position = new Vector2(360f, 160f); // Within 240 u shrapnel splash radius!
            float bystanderHpBefore = bystander.Health;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, victim.Position)));
            Run(sim, 0.28);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.65);
            Assert.IsNotNull(MetalBatHasteModifier.Of(mb), "Spirit Grip must grant Haste after batting.");
            Assert.Less(bystander.Health, bystanderHpBefore, "Urban Arsenal must deal 240 u shrapnel splash damage.");
            Assert.IsFalse(bystander.IsStunned, "Urban Arsenal shrapnel splash must NOT stun.");
        }

        [Test]
        public void Q_AndLaunchedProps_ApplyNoDirectOrSplashStun()
        {
            var carProp = new MapPropDef(0, MapPropKind.Car, new Vector2(-120f, 0f), 0f, 0f, 95f, 110f, 55f, 90f);
            var nav = CreateFlatGridWithProps(carProp);
            var sim = new Simulation { Nav = nav };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var victim = sim.Spawn(1, new Vector2(-180f, -600f), 5000f, 315f, Loadouts.Proto);
            var bystander = sim.Spawn(1, new Vector2(-460f, 150f), 5000f, 315f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.UrbanArsenal));

            // 1. Direct Q melee hit knocks back without stunning (open ground toward -X, clear of x=480 wall).
            mb.Position = new Vector2(0f, -600f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.30);
            Assert.IsFalse(victim.IsStunned, "Base Q direct hit must NOT stun.");
            Assert.Less(victim.Position.X, -200f, "Base Q direct hit must still knock back.");

            // 2. Launched Car direct hit + Car splash deal damage & knock back without stunning.
            mb.Position = Vector2.Zero;
            victim.Position = new Vector2(-460f, 0f);
            float bystanderHp = bystander.Health;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.50);
            Assert.IsFalse(victim.IsStunned, "Launched Car direct hit must NOT stun.");
            Assert.Less(bystander.Health, bystanderHp, "Launched Car splash must still damage bystander.");
            Assert.IsFalse(bystander.IsStunned, "Launched Car splash must NOT stun.");

            // 3. Launched small W prop + Urban Arsenal shrapnel splash deal damage without stunning.
            mb.Position = new Vector2(0f, 600f);
            victim.Position = new Vector2(-400f, 600f);
            bystander.Position = new Vector2(-400f, 760f);
            bystanderHp = bystander.Health;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, victim.Position)));
            Run(sim, 0.28);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.50);
            Assert.IsFalse(victim.IsStunned, "Launched W prop direct hit must NOT stun.");
            Assert.Less(bystander.Health, bystanderHp, "Urban Arsenal shrapnel splash must still damage bystander.");
            Assert.IsFalse(bystander.IsStunned, "Urban Arsenal shrapnel splash must NOT stun.");

            // 4. Direct E dash hit in open field knocks back without stunning.
            mb.Position = new Vector2(0f, -1200f);
            victim.Position = new Vector2(-240f, -1200f);
            victim.Knockback = null;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(2, new Vector2(-600f, -1200f))));
            Run(sim, 0.45);
            Assert.IsFalse(victim.IsStunned, "E dash direct hit must NOT stun.");
            Assert.Less(victim.Position.X, -350f, "E dash direct hit must still knock back.");

            // 5. With Red 2 Technicality, direct hits from launched objects (Q or E) stun for 0.40 s, while shrapnel splash still does NOT stun!
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.Technicality));

            mb.Position = new Vector2(0f, 600f);
            victim.Position = new Vector2(-400f, 600f);
            victim.Knockback = null;
            bystander.Position = new Vector2(-400f, 760f);
            bystander.Knockback = null;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            MetalBatW.Of(mb).RefillCharges(mb);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, victim.Position)));
            Run(sim, 0.28);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, victim.Position)));
            Run(sim, 0.45);
            Assert.IsTrue(victim.IsStunned, "Red 2 Technicality must stun on direct hit from a Q-launched object.");
            Assert.IsFalse(bystander.IsStunned, "Red 2 Technicality must NOT add stun to Urban Arsenal shrapnel splash.");

            // E-launched object also stuns on direct hit with Red 2 Technicality (victim beyond E's 900 u dash so only the launched prop hits)!
            Run(sim, 0.60);
            Assert.IsFalse(victim.IsStunned);
            mb.Position = new Vector2(0f, 900f);
            victim.Position = new Vector2(-1050f, 900f);
            victim.Knockback = null;
            MetalBatE.Of(mb).CooldownRemaining = 0f;
            sim.SpawnAirborneProp(mb, MapPropKind.TrashBin, new Vector2(-120f, 900f), 0f, 1.5f, 120f, 0);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(2, new Vector2(-300f, 900f))));
            Run(sim, 0.65);
            Assert.IsTrue(victim.IsStunned, "Red 2 Technicality must also stun on direct hit from an E-launched object.");
        }

        static DefenseModifier FindRegularDefense(Unit unit)
        {
            for (int i = 0; i < unit.Modifiers.Count; i++)
                if (unit.Modifiers[i] is DefenseModifier d && !d.Persistent)
                    return d;
            return null;
        }

        static bool HasEvent(Simulation sim, int unitId, SimEventKind kind)
        {
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].UnitId == unitId && sim.Events[i].Kind == kind)
                    return true;
            return false;
        }

        [Test]
        public void BrutalPoundingComboG_RequiresRelic_SlowWalks_Lvl3Defense_StunsAoe_TracksVictimsAndSnapshots()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var victim1 = sim.Spawn(1, new Vector2(240f, 0f), 3000f, 315f, Loadouts.Ikki);
            var victim2 = sim.Spawn(1, new Vector2(-140f, 220f), 3000f, 315f, Loadouts.Zenitsu);
            var bystander = sim.Spawn(1, new Vector2(640f, 0f), 3000f, 315f, Loadouts.Vespa);
            sim.StartMatch(s0, s1, Vector2.Zero);
            mb.Position = Vector2.Zero;
            victim1.Position = new Vector2(240f, 0f);
            victim2.Position = new Vector2(-140f, 220f);
            bystander.Position = new Vector2(640f, 0f);

            var g = MetalBatCombo.Of(mb);
            var d = MetalBatD.Of(mb);

            // 1. Locked without MetalBatRelic in round mode; unlocked after GiveHeroRelic.
            Assert.IsTrue(g.IsLocked(sim, mb), "G combo must be locked without MetalBatRelic in round mode.");
            Assert.IsFalse(sim.Apply(mb, Order.Cast(6, victim1.Position)));

            Assert.IsTrue(sim.GiveHeroRelic(mb));
            Assert.IsFalse(g.IsLocked(sim, mb));

            // 2. Exact 1.0 s windup transitions into 6.0 s Slamming with UsedThisRound (Spirit fills on first enemy hit, not whiff).
            Assert.IsTrue(sim.Apply(mb, Order.Cast(6, victim1.Position)));
            Assert.AreSame(g, mb.Casting);
            Assert.AreEqual(0f, d.Spirit, 1e-3f, "G combo windup alone must not grant Fighting Spirit before hitting an enemy.");

            Run(sim, 0.95);
            Assert.AreSame(g, mb.Casting, "G combo must hold its exact 1.0 s windup.");
            Assert.AreEqual(MetalBatComboStage.None, g.Stage);

            Run(sim, 0.08);
            Assert.IsNull(mb.Casting);
            Assert.AreEqual(MetalBatComboStage.Slamming, g.Stage);
            Assert.AreEqual(6.0f, g.StageDuration, 1e-3f);
            Assert.IsTrue(g.UsedThisRound, "Executing G combo in round mode must mark UsedThisRound.");

            // 3. 360-degree LVL 3 DefenseModifier blocks a LVL 3 enemy attack from behind; first slam hit fills Spirit to max.
            var gDef = FindRegularDefense(mb);
            Assert.IsNotNull(gDef, "Slamming must grant a temporary LVL 3 DefenseModifier.");
            Assert.AreEqual(3, gDef.Level);
            Assert.AreEqual(360f, gDef.Angle, 1e-3f);
            Assert.AreEqual(ParryKind.None, gDef.Parry);

            float mbHpBeforeLvl3 = mb.Health;
            sim.LaunchProjectile(bystander, VespaE.Of(bystander), Vector2.UnitX, 3000f, 600f, 0.5f,
                ProjectileParams.Linear(radius: 60f, level: 3, destroyOnHit: true),
                origin: mb.Position - Vector2.UnitX * 180f);
            Run(sim, 0.12);
            Assert.AreEqual(mbHpBeforeLvl3, mb.Health, 1e-3f, "360-degree LVL 3 DefenseModifier must block LVL 3 attacks from behind.");
            Assert.IsTrue(HasEvent(sim, mb.Id, SimEventKind.DefenseBlocked), "Blocking a LVL 3 attack must emit DefenseBlocked.");
            Assert.IsNotNull(FindRegularDefense(mb), "Blocked LVL 3 attack must leave LVL 3 DefenseModifier intact.");
            Assert.AreEqual(d.MaxSpirit(mb), d.Spirit, 0.5f, "First G slam hitting an enemy hero must fill Fighting Spirit to max.");
            Assert.AreEqual(1.0f, g.CastTimeFor(mb), 1e-3f, "G combo cast time must stay 1.0 s even at max Fighting Spirit.");

            // 4. Slow walking (~40% normal speed, -60% MoveSpeedPercent) works via Order.Move while other casts (Q) are blocked.
            float roundStartHaste = mb.FindModifier<RoundStartHasteModifier>()?.MoveSpeedBonus ?? 0f;
            float normalSpeedAtMaxSpirit = mb.MoveSpeed + d.MaxSpiritMoveSpeed + roundStartHaste;
            var aura = MetalBatSpiritAuraModifier.Of(mb);
            Assert.IsNotNull(aura);
            Assert.AreEqual(-60f, aura.MoveSpeedPctAdd, 1e-3f, "Slamming must apply -60% MoveSpeedPercent.");
            Assert.AreEqual(normalSpeedAtMaxSpirit * 0.40f, mb.CurrentMoveSpeed, 1e-2f, "Slamming move speed must be ~40% of normal speed.");
            Assert.IsFalse(sim.Apply(mb, Order.Cast(0, victim1.Position)), "Other ability casts (Q) must be blocked during Slamming.");

            float xBeforeWalk = mb.Position.X;
            Assert.IsTrue(sim.Apply(mb, Order.Move(new Vector2(200f, 0f))), "Order.Move must work during Slamming.");
            Run(sim, 0.50);
            Assert.AreEqual(normalSpeedAtMaxSpirit * 0.40f * 0.50f, mb.Position.X - xBeforeWalk, 6f,
                "Metal Bat must slow-walk at ~40% normal speed during Slamming.");

            // 5. Dispellable StunModifier & enemy knockback do NOT cancel Slamming or stop slow walking.
            float xBeforeStunWalk = mb.Position.X;
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(mb, bystander, 0.8f));
            sim.ApplyKnockback(mb, bystander, -Vector2.UnitX, 400f, 0.30f);
            Assert.IsTrue(mb.IsStunned, "Dispellable StunModifier should be present on Metal Bat.");
            Assert.IsFalse(Simulation.IsEffectivelyStunned(mb), "Active Slamming must ignore dispellable stuns.");
            Assert.IsNull(mb.Knockback, "Active Slamming must block enemy knockbacks.");
            Assert.AreEqual(MetalBatComboStage.Slamming, g.Stage);

            Assert.IsTrue(sim.Apply(mb, Order.Move(new Vector2(200f, 0f))), "Order.Move must still work while dispellably stunned during Slamming.");
            Run(sim, 0.25);
            Assert.AreEqual(MetalBatComboStage.Slamming, g.Stage, "Dispellable stun must not cancel Slamming.");
            Assert.Greater(mb.Position.X, xBeforeStunWalk + 30f, "Metal Bat must keep slow-walking through dispellable stun.");
            Assert.IsTrue(sim.Apply(mb, Order.Stop()));

            // 6. Multiple enemies inside 420 u AoE take repeated magical damage/stuns, are tracked for victim camera, and emit decodable cues.
            Assert.GreaterOrEqual(g.SlamsDone, 3);
            Assert.Less(victim1.Health, 3000f - 80f, "Victim 1 inside 420 u AoE must take repeated slam damage.");
            Assert.Less(victim2.Health, 3000f - 80f, "Victim 2 inside 420 u AoE must take repeated slam damage.");
            Assert.AreEqual(3000f, bystander.Health, 1e-3f, "Out-of-range bystander must not be damaged by regular slams.");
            Assert.IsTrue(victim1.IsStunned, "Victim 1 inside 420 u AoE must be stunned by slams.");
            Assert.IsTrue(victim2.IsStunned, "Victim 2 inside 420 u AoE must be stunned by slams.");
            Assert.IsFalse(bystander.IsStunned, "Out-of-range bystander must not be stunned.");

            Assert.AreEqual(2, g.HitVictims.Count);
            Assert.IsTrue(g.IsVictimCameraActive(victim1.Id));
            Assert.IsTrue(g.IsVictimCameraActive(victim2.Id));
            Assert.IsFalse(g.IsVictimCameraActive(bystander.Id));

            bool sawSlamCue = false, sawVictim1Cue = false, sawVictim2Cue = false, sawBystanderCue = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != mb.Id || ev.AbilityIndex != 6) continue;
                if (MetalBatCombo.TryDecodeSlamCue(ev.SecondaryId, out int sIdx, out bool hitEnemy, out bool isFinal)
                    && !isFinal && hitEnemy && sIdx >= 1)
                    sawSlamCue = true;
                if (MetalBatCombo.TryDecodeVictimHitCue(ev.SecondaryId, out int vId, out int vSlamIdx, out bool vFinal)
                    && !vFinal && vSlamIdx >= 1)
                {
                    if (vId == victim1.Id) sawVictim1Cue = true;
                    else if (vId == victim2.Id) sawVictim2Cue = true;
                    else if (vId == bystander.Id) sawBystanderCue = true;
                }
            }
            Assert.IsTrue(sawSlamCue, "Regular AoE slams must emit decodable slam cues via sim.Events.");
            Assert.IsTrue(sawVictim1Cue, "Victim 1 hits must emit decodable victim-hit cues via sim.Events.");
            Assert.IsTrue(sawVictim2Cue, "Victim 2 hits must emit decodable victim-hit cues via sim.Events.");
            Assert.IsFalse(sawBystanderCue, "Out-of-range bystander must not emit victim-hit cues.");

            // 7. Byte-exact snapshot round-trip mid-Slamming with tracked HitVictims.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var gMirror = MetalBatCombo.Of(mirror.GetUnit(mb.Id));
            Assert.AreEqual(MetalBatComboStage.Slamming, gMirror.Stage);
            Assert.AreEqual(g.SlamsDone, gMirror.SlamsDone);
            Assert.AreEqual(2, gMirror.HitVictims.Count);
            Assert.IsTrue(gMirror.IsVictimCameraActive(victim1.Id));
            Assert.IsTrue(gMirror.IsVictimCameraActive(victim2.Id));
            Assert.IsFalse(gMirror.IsVictimCameraActive(bystander.Id));

            // Confirm repeated hits keep landing over subsequent slams.
            float v1HpMid = victim1.Health;
            float v2HpMid = victim2.Health;
            int slamsMid = g.SlamsDone;
            Run(sim, 0.50);
            Assert.Greater(g.SlamsDone, slamsMid);
            Assert.Less(victim1.Health, v1HpMid - 20f, "Ongoing slams must keep damaging Victim 1.");
            Assert.Less(victim2.Health, v2HpMid - 20f, "Ongoing slams must keep damaging Victim 2.");

            // 8. Run through the full 6.0 s rampage -> Final Cataclysm Smash (heavy damage + 550 u radial bowling knockback) -> FinisherHold -> None.
            float prevV1Hp = victim1.Health, prevV2Hp = victim2.Health;
            int maxRemainingTicks = TestTime.Ticks(5.2);
            for (int i = 0; i < maxRemainingTicks && g.Stage == MetalBatComboStage.Slamming; i++)
            {
                prevV1Hp = victim1.Health;
                prevV2Hp = victim2.Health;
                sim.Step();
            }
            Assert.AreEqual(MetalBatComboStage.FinisherHold, g.Stage, "Completing the 6.0 s rampage must deliver Final Cataclysm Smash and enter FinisherHold.");
            Assert.Greater(prevV1Hp - victim1.Health, 100f, "Final Cataclysm Smash must deal heavy burst damage to Victim 1.");
            Assert.Greater(prevV2Hp - victim2.Health, 100f, "Final Cataclysm Smash must deal heavy burst damage to Victim 2.");
            Assert.IsNotNull(victim1.Knockback, "Final Cataclysm Smash must launch Victim 1 radially outward.");
            Assert.IsNotNull(victim2.Knockback, "Final Cataclysm Smash must launch Victim 2 radially outward.");
            Assert.AreEqual(380f, Vector2.Distance(victim1.Knockback.Start, victim1.Knockback.End), 1e-2f);
            Assert.AreEqual(380f, Vector2.Distance(victim2.Knockback.Start, victim2.Knockback.End), 1e-2f);

            bool sawFinalSlamCue = false, sawFinalV1Cue = false, sawFinalV2Cue = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != mb.Id || ev.AbilityIndex != 6) continue;
                if (MetalBatCombo.TryDecodeSlamCue(ev.SecondaryId, out _, out bool hitEnemy, out bool isFinal) && isFinal && hitEnemy)
                    sawFinalSlamCue = true;
                if (MetalBatCombo.TryDecodeVictimHitCue(ev.SecondaryId, out int vId, out _, out bool vFinal) && vFinal)
                {
                    if (vId == victim1.Id) sawFinalV1Cue = true;
                    else if (vId == victim2.Id) sawFinalV2Cue = true;
                }
            }
            Assert.IsTrue(sawFinalSlamCue, "Final Cataclysm Smash must emit a decodable finisher slam cue.");
            Assert.IsTrue(sawFinalV1Cue && sawFinalV2Cue, "Final Cataclysm Smash must emit decodable finisher victim-hit cues.");

            Run(sim, 0.55);
            Assert.AreEqual(MetalBatComboStage.None, g.Stage, "Combo must return to None after FinisherHold.");
            Assert.IsTrue(g.UsedThisRound);
            Assert.IsNull(FindRegularDefense(mb), "Temporary LVL 3 DefenseModifier must be cleared when combo finishes.");
            Assert.AreEqual(0f, MetalBatSpiritAuraModifier.Of(mb).MoveSpeedPctAdd, 1e-3f, "Slam move-speed slow must clear after combo ends.");
            Assert.AreEqual(normalSpeedAtMaxSpirit, mb.CurrentMoveSpeed, 1e-2f, "Normal MoveSpeed must be restored after combo ends.");
            Assert.AreEqual(0, g.HitVictims.Count);
            Assert.IsFalse(g.IsVictimCameraActive(victim1.Id));
            Assert.Less(bystander.Health, 3000f - 35f, "Final Cataclysm Smash 550 u knockback must bowl Victim 1 into out-of-range bystander.");
            Assert.Greater(bystander.Position.X, 640f + 50f, "Bowling collision must displace bystander outward.");
            Assert.AreEqual(380f, Vector2.Distance(new Vector2(-140f, 220f), victim2.Position), 5f,
                "Final Cataclysm Smash must carry unobstructed Victim 2 the full 380 u outward.");

            // 9. Sub-case: LVL 4 enemy attack pierces 360-degree LVL 3 DefenseModifier and deals actual damage to Metal Bat.
            var simPierce = new Simulation();
            var mbP = simPierce.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var vespaP = simPierce.Spawn(1, new Vector2(-600f, 0f), 3000f, 315f, Loadouts.Vespa);
            Assert.IsTrue(simPierce.Apply(mbP, Order.Cast(6, new Vector2(200f, 0f))));
            Run(simPierce, 1.05);
            Assert.AreEqual(MetalBatComboStage.Slamming, MetalBatCombo.Of(mbP).Stage);
            Assert.AreEqual(3, FindRegularDefense(mbP)?.Level);

            float hpBeforeLvl4 = mbP.Health;
            simPierce.LaunchProjectile(vespaP, VespaE.Of(vespaP), Vector2.UnitX, 3000f, 600f, 0.5f,
                ProjectileParams.Linear(radius: 60f, level: 4, destroyOnHit: true),
                origin: mbP.Position - Vector2.UnitX * 180f);
            Run(simPierce, 0.12);
            Assert.IsTrue(HasEvent(simPierce, mbP.Id, SimEventKind.DefensePierced), "LVL 4 attack must pierce Metal Bat's LVL 3 defense.");
            Assert.IsNull(FindRegularDefense(mbP), "Pierced temporary LVL 3 DefenseModifier must break.");
            Assert.Less(mbP.Health, hpBeforeLvl4 - 150f, "LVL 4 attack piercing G's defense must actually damage Metal Bat.");

            // 10. Sub-case: undispellable stun cleanly cancels Slamming.
            var simCancel = new Simulation();
            var mbC = simCancel.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemyC = simCancel.Spawn(1, new Vector2(220f, 0f), 3000f, 315f, Loadouts.Ikki);
            var gC = MetalBatCombo.Of(mbC);
            Assert.IsTrue(simCancel.Apply(mbC, Order.Cast(6, enemyC.Position)));
            Run(simCancel, 1.20);
            Assert.AreEqual(MetalBatComboStage.Slamming, gC.Stage);
            Assert.IsTrue(gC.IsVictimCameraActive(enemyC.Id));
            Assert.IsNotNull(FindRegularDefense(mbC));

            Assert.IsNotNull(simCancel.ApplyModifier<TestUndispellableStunModifier>(mbC, enemyC, 1.0f));
            Run(simCancel, 0.05);
            Assert.AreEqual(MetalBatComboStage.None, gC.Stage, "Undispellable stun must cleanly cancel Slamming.");
            Assert.IsNull(FindRegularDefense(mbC), "Canceled Slamming must remove temporary LVL 3 DefenseModifier.");
            Assert.AreEqual(0f, MetalBatSpiritAuraModifier.Of(mbC)?.MoveSpeedPctAdd ?? 0f, 1e-3f, "Canceled Slamming must clear -60% move-speed slow.");
            Assert.AreEqual(mbC.MoveSpeed + MetalBatD.Of(mbC).MaxSpiritMoveSpeed, mbC.CurrentMoveSpeed, 1e-2f,
                "Canceled Slamming must restore normal MoveSpeed.");
            Assert.AreEqual(0, gC.HitVictims.Count, "Canceled Slamming must clear tracked HitVictims.");
            Assert.IsFalse(gC.IsVictimCameraActive(enemyC.Id));
        }

        [Test]
        public void TUnbroken_AccumulatesSubThresholdDamageTo150_IncludingAt1HpUndying_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 3000f, 315f, Loadouts.Ikki);
            Assert.IsTrue(sim.AddTalentCurrency(mb, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(mb, MetalBatTalents.UnbrokenSpirit));

            // Put Metal Bat into 1-HP Undying so SubtractHpPool would report dealt == 0 on incoming hits.
            var d = MetalBatD.Of(mb);
            d.Spirit = 80f;
            sim.ApplyDamage(enemy, mb, 5000f);
            Assert.IsNotNull(MetalBatUndyingModifier.Of(mb), "Lethal hit with Spirit must activate Undying.");
            Assert.AreEqual(1f, mb.Health, 1e-3f);

            var tUnbroken = MetalBatTUnbroken.Of(mb);
            Assert.AreEqual(75f, tUnbroken.CounterMinDamage, 1e-4f);
            Assert.AreEqual(150f, tUnbroken.CounterAccumulatedDamage, 1e-4f);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(7, Vector2.Zero)));
            Run(sim, 0.05);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);

            // 50 + 50 + 49 = 149 < 150 (all single hits < 75): accumulates even at 1 HP Undying without triggering yet.
            sim.ApplyDamage(enemy, mb, 50f);
            sim.ApplyDamage(enemy, mb, 50f);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage, "100 accumulated from <75 hits must not proc before 150.");
            Assert.AreEqual(100f, tUnbroken.AccumulatedDamage, 1e-2f);

            sim.ApplyDamage(enemy, mb, 49f);
            Assert.AreEqual(MetalBatUnbrokenStage.Stance, tUnbroken.Stage);
            Assert.AreEqual(149f, tUnbroken.AccumulatedDamage, 1e-2f);

            // Snapshot preserves AccumulatedDamage cleanly.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            var mT = MetalBatTUnbroken.Of(mirror.GetUnit(mb.Id));
            Assert.AreEqual(149f, mT.AccumulatedDamage, 1e-2f);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            // Next 1 damage crosses 150 -> triggers counter windup and clears AccumulatedDamage.
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, mb, 1f), 1e-4f);
            Assert.AreEqual(MetalBatUnbrokenStage.Windup, tUnbroken.Stage);
            Assert.AreEqual(0f, tUnbroken.AccumulatedDamage, 1e-4f);
        }
    }
}
