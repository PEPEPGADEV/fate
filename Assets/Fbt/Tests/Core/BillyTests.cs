using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class BillyTests
    {
        static readonly string[] BillyRootEffects =
        {
            "particles/billy/billy_bullet_1.vpcf",
            "particles/billy/billy_trail.vpcf",
            "particles/billy/billy_bullet_d.vpcf",
            "particles/billy/billy_trail_d.vpcf",
            "particles/billy/billy_combo_bullet.vpcf",
            "particles/billy/billy_combo_trail.vpcf",
            "particles/billy/billy_combo_bullet_d.vpcf",
            "particles/billy/billy_combo_trail_d.vpcf",
            "particles/billy/billy_combo_shot.vpcf",
            "particles/billy/billy_combo_shot_trail.vpcf",
            "particles/billy/billy_burst_d.vpcf",
            "particles/billy/billy_gunflash.vpcf",
            "particles/billy/billy_gunflash_d.vpcf",
            "particles/billy/billy_gunflash_t.vpcf",
            "particles/billy/billy_ricochet_dust.vpcf",
            "particles/billy/billy_hitsparks.vpcf",
            "particles/billy/billy_knife_hit.vpcf",
            "particles/billy/billy_knife_backstab.vpcf",
            "particles/billy/billy_blood_s.vpcf",
            "particles/billy/billy_blood_m.vpcf",
            "particles/units/heroes/hero_phantom_assassin_persona/pa_persona_crit_impact.vpcf",
            "particles/billy/billy_crosshair.vpcf",
            "particles/billy/billy_highnoon_cone.vpcf",
            "particles/billy/billy_standoff_floor.vpcf",
            "particles/billy/billy_highnoon_wall.vpcf",
            "particles/billy/billy_standoff_wall.vpcf",
            "particles/billy/billy_standoff_edge.vpcf",
            "particles/billy/billy_combo_aura.vpcf",
            "particles/units/heroes/hero_windrunner/windrunner_windrun.vpcf",
            "particles/units/heroes/hero_brewmaster/brewmaster_storm_ambient_dust.vpcf",
            "particles/billy/billy_combo_ring_burst.vpcf",
            "particles/units/heroes/hero_gyrocopter/gyro_guided_missile_explosion.vpcf",
            "particles/billy/billy_combo_mark_1.vpcf",
            "particles/billy/billy_combo_mark_2.vpcf",
            "particles/billy/billy_combo_mark_3.vpcf",
            "particles/billy/billy_wanted_mark.vpcf",
            "particles/billy/billy_wanted_line.vpcf",
            "particles/units/heroes/hero_bounty_hunter/bounty_hunter_track_shield.vpcf",
        };

        [OneTimeSetUp]
        public static void LoadData()
        {
            TestData.EnsureNpcLoaded();
            VfxClosureAuditHelper.PreloadAll(BillyRootEffects);
        }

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

        static MapNavGrid CreateWallAndPropGrid(params MapPropDef[] props)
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
                    bool wall = wx >= 480f && wx <= 640f && wy >= -800f && wy <= 800f;
                    flags[y * w + x] = wall ? (byte)0 : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null && props.Length > 0) nav.SetProps(props);
            return nav;
        }

        [Test]
        public void SpawnAndData_HasExpectedSlotsLevelsRelicAndDefaultTalents()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);

            Assert.AreEqual(9, billy.Abilities.Count);
            Assert.IsInstanceOf<BillyQ>(billy.Abilities[0]);
            Assert.IsInstanceOf<BillyW>(billy.Abilities[1]);
            Assert.IsInstanceOf<BillyE>(billy.Abilities[2]);
            Assert.IsInstanceOf<BillyD>(billy.Abilities[3]);
            Assert.IsInstanceOf<BillyF>(billy.Abilities[4]);
            Assert.IsInstanceOf<BillyR>(billy.Abilities[5]);
            Assert.IsInstanceOf<BillyT>(billy.Abilities[6]);
            Assert.IsInstanceOf<BillyCombo>(billy.Abilities[7]);
            Assert.IsInstanceOf<BillyComboShot>(billy.Abilities[8]);

            var slots = Loadouts.Slots(Loadouts.Billy);
            Assert.AreEqual(8, slots.Count);
            Assert.AreEqual(6, slots[6], "T slot must bind BillyT.");
            Assert.AreEqual(7, slots[7], "Combo slot G must bind BillyCombo.");

            Assert.AreEqual(1, billy.Abilities[0].BaseCombatLevel, "Q must be LVL 1.");
            Assert.AreEqual(1, billy.Abilities[1].BaseCombatLevel, "W must be LVL 1.");
            Assert.AreEqual(1, billy.Abilities[2].BaseCombatLevel, "E must be LVL 1.");
            Assert.AreEqual(2, billy.Abilities[5].BaseCombatLevel, "R must be LVL 2.");
            Assert.AreEqual(2, billy.Abilities[6].BaseCombatLevel, "T must be LVL 2.");
            Assert.AreEqual(3, billy.Abilities[7].BaseCombatLevel, "G must be LVL 3.");

            Assert.AreEqual(ItemId.BillyRelic, ItemCatalog.RelicForHero(Loadouts.Billy));
            Assert.AreSame(TalentCatalog.BillyTree, TalentCatalog.TreeForHero(Loadouts.Billy));
            Assert.AreEqual(6, BillyD.Of(billy).Bullets);

            Assert.AreEqual(10f, BillyW.Of(billy).Cooldown, 1e-3f, "W cooldown must be 10 s.");
            Assert.AreEqual(10f, BillyE.Of(billy).Cooldown, 1e-3f, "E cooldown must be 10 s.");
            Assert.AreEqual(30f, BillyR.Of(billy).Cooldown, 1e-3f, "R cooldown must be 30 s.");
            Assert.AreEqual(40f, BillyT.Of(billy).Cooldown, 1e-3f, "T cooldown must be 40 s.");
            Assert.IsFalse(sim.IsSlotVisible(billy, 6), "T must be hidden until Yellow 3 Thunderer is unlocked.");
            Assert.IsFalse(sim.Apply(billy, Order.Cast(6, new Vector2(500f, 0f))), "T must not be castable without Yellow 3.");

            // Verify pure Agility scaling (zero flat base damage) on Q.
            var dummy1 = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(600f, 0f), 0f)));
            Run(sim, 0.5);
            float dmgAt1xAgi = 4000f - dummy1.Health;
            Assert.Greater(dmgAt1xAgi, 50f);

            var sim2 = new Simulation();
            var billy2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            billy2.BaseAgility *= 2f;
            var dummy2 = sim2.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim2.Apply(billy2, Order.CastVector(0, new Vector2(600f, 0f), 0f)));
            Run(sim2, 0.5);
            float dmgAt2xAgi = 4000f - dummy2.Health;
            Assert.AreEqual(dmgAt1xAgi * 2f, dmgAt2xAgi, 1.5f, "Billy ability damage must scale purely from Agility with zero flat base damage.");
        }

        [Test]
        public void D_InstantToggleDoesNotInterruptMovementInvisOrR_AndFReloadsWhileMoving()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);

            sim.ApplyModifier<InvisibleModifier>(billy, billy, 5f);
            Assert.IsTrue(sim.Apply(billy, Order.Move(new Vector2(800f, 0f))));
            Run(sim, 0.1);

            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(d.Armed);
            Assert.IsTrue(billy.MoveTarget.HasValue, "Toggling D must preserve movement.");
            Assert.IsTrue(billy.IsInvisible, "Toggling D must preserve invisibility.");

            // Spend a bullet, then reload with F while still moving.
            Assert.IsTrue(d.TrySpend(sim, billy, 1));
            Assert.AreEqual(5, d.Bullets);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.05);
            Assert.AreEqual(6, d.Bullets);
            Assert.Greater(d.ReloadSeq, 0);
            Assert.IsTrue(billy.MoveTarget.HasValue, "Reload F must preserve movement.");

            // Toggling D during R channel must not trigger early firing or cancel R.
            Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(500f, 0f))));
            Run(sim, 0.7);
            Assert.AreEqual(HighnoonStage.Channeling, BillyR.Of(billy).Stage);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            Assert.IsFalse(d.Armed);
            Assert.AreEqual(HighnoonStage.Channeling, BillyR.Of(billy).Stage, "Toggling D must not interrupt Highnoon channel.");
        }

        [Test]
        public void RangedBasicAttack_FiresAt700u_AndDDoesNotEmpowerOrSpendBulletsOnBasicAttack()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Proto);
            var d = BillyD.Of(billy);

            // Base ranged attack at 600u (within 700u) without D
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(sim, 0.6);
            float baseDmg = hpBefore - enemy.Health;
            Assert.AreEqual(billy.Agility, baseDmg, 0.5f, "Base ranged attack deals 1.0x AGI.");
            Assert.AreEqual(6, d.Bullets);

            // Armed D must NOT empower basic attacks or spend bullets: still 1.0x AGI and 6/6 bullets
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            Run(sim, 2.1);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(d.Armed);
            hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(sim, 0.6);
            float armedDmg = hpBefore - enemy.Health;
            Assert.AreEqual(billy.Agility, armedDmg, 0.5f, "Armed D basic attack must still deal 1.0x AGI with no extra shots.");
            Assert.AreEqual(6, d.Bullets, "Basic attack must not spend D bullets.");

            // Observer ward (3 HP): 1 basic attack with D armed deals 1 hit (ward stays alive) and spends 0 bullets
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            Run(sim, 2.1);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, new Vector2(400f, 100f))));
            Run(sim, 0.35);
            var ward = sim.Units.First(u => u.Kind == UnitKind.Ward && u.Team == 1);
            Assert.IsTrue(ward.IsAlive);

            Assert.IsTrue(sim.Apply(billy, Order.AttackUnit(ward.Id, ward.Position)));
            Run(sim, 0.6);
            Assert.IsTrue(ward.IsAlive, "Single basic attack under D must only deal 1 hit to a 3-hit Observer Ward.");
            Assert.AreEqual(2f, ward.Health, 0.01f);
            Assert.AreEqual(6, d.Bullets);
        }

        [Test]
        public void Q_VectorTargetRicochetsInChosenDirection_AndDAutoChainsExtraTargets()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var firstEnemy = sim.Spawn(1, new Vector2(400f, 250f), 2000f, 300f, Loadouts.Proto);
            var chainEnemy = sim.Spawn(1, new Vector2(620f, 250f), 2000f, 300f, Loadouts.Proto);

            // Turn on D and vector-cast Q: anchor at (400, 0), bounce +Y (+90 deg) toward firstEnemy (400, 250).
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            float angleUp = MathF.PI * 0.5f;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(400f, 0f), angleUp)));
            Run(sim, 0.8);

            Assert.Less(firstEnemy.Health, 2000f, "Vector 1st ricochet must hit firstEnemy along chosen vector direction.");
            Assert.Less(chainEnemy.Health, 2000f, "D auto-chain must bounce from firstEnemy to nearby chainEnemy.");
            Assert.AreEqual(5, BillyD.Of(billy).Bullets);
            Assert.IsNotNull(BillyQuickTurnModifier.Of(billy), "Q must grant Quick Turn buff.");
        }

        [Test]
        public void W_ShattersOffGroundWallAndProp_CapsAt3Hits_AndDStunsPerPellet()
        {
            // 1. Ground shatter with D: verify max_hits=3 cap, slow stacks, NO Dimensional Lock, and per-pellet stacking stun.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(445f, 0f), 2000f, 300f, Loadouts.Proto);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));

                // Anchor at (400, 0), vector aiming +X (0 rad) directly into close enemy at (445, 0) so multiple pellets connect.
                Assert.IsTrue(sim.Apply(billy, Order.CastVector(1, new Vector2(400f, 0f), 0f)));
                Run(sim, 0.62);

                Assert.Less(enemy.Health, 2000f);
                var slow = BillyTripleShotSlowModifier.Of(enemy);
                Assert.IsNotNull(slow);
                Assert.GreaterOrEqual(slow.Stacks, 2, "Close target in cone should absorb multiple pellets.");
                Assert.LessOrEqual(slow.Stacks, 3, "Pellet hits per cast must cap at max_hits=3.");
                Assert.IsFalse(enemy.IsTeleportLocked, "D-empowered W must no longer lock teleports.");
                Assert.IsTrue(enemy.IsStunned, "D-empowered W pellets must stun the target.");
                StunModifier stun = null;
                for (int i = 0; i < enemy.Modifiers.Count; i++)
                    if (enemy.Modifiers[i] is StunModifier sm) { stun = sm; break; }
                Assert.IsNotNull(stun);
                float expectedMinStun = BillyW.Of(billy).DStunPerPellet * slow.Stacks - 0.15f;
                Assert.Greater(stun.Remaining, expectedMinStun, "Stun duration must scale with each hit pellet.");
            }

            // 2. Solid wall shatter: aim past wall at x=480..640, bounce back (-X) into enemy standing at (300, 80).
            {
                var sim = new Simulation { Nav = CreateWallAndPropGrid() };
                var billy = sim.Spawn(0, new Vector2(0f, 0f), 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(300f, 80f), 2000f, 300f, Loadouts.Proto);

                Assert.IsTrue(sim.Apply(billy, Order.CastVector(1, new Vector2(900f, 0f), MathF.PI)));
                Run(sim, 0.8);
                Assert.Less(enemy.Health, 2000f, "W primary bullet must shatter on solid wall and launch pellets along vector direction.");
            }

            // 3. Intact map prop shatter: place car prop at (350, 0), aim past it to (900, 0) with bounce angle +Y.
            {
                var car = new MapPropDef(1, MapPropKind.Car, new Vector2(350f, 0f), 0f, 0f, 70f, 100f, 60f, 120f);
                var sim = new Simulation { Nav = CreateWallAndPropGrid(car) };
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(280f, 180f), 2000f, 300f, Loadouts.Proto);

                Assert.IsTrue(sim.Apply(billy, Order.CastVector(1, new Vector2(900f, 0f), MathF.PI * 0.5f)));
                Run(sim, 0.8);
                Assert.Less(enemy.Health, 2000f, "W primary bullet must shatter on intact map prop and hit enemy with pellets.");
            }
        }

        [Test]
        public void E_StopsOnWallsByDefault_AndYellow2PassesWallsAndCapsVisionTo200()
        {
            // 1. Base E (without Yellow 2): stops before the solid wall at x=480..640 and does NOT blind hit enemy.
            {
                var sim = new Simulation { Nav = CreateWallAndPropGrid() };
                var billy = sim.Spawn(0, new Vector2(700f, 0f), 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(1050f, 0f), 2000f, 300f, Loadouts.Proto);
                float baseAgi = billy.Agility;

                Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
                Assert.IsTrue(sim.Apply(billy, Order.Cast(2, new Vector2(1050f, 0f))));
                Run(sim, 0.6);

                Assert.GreaterOrEqual(billy.Position.X, 635f, "Base Skedaddle must stop on solid terrain instead of jumping through walls.");
                Assert.IsNotNull(BillySkedaddleBuffModifier.Of(billy));
                Assert.AreEqual(baseAgi + 10f, billy.Agility, 0.5f);
                Assert.AreEqual(1600f, BillyQ.Of(billy).EffectiveRange(billy), 1f);
                Assert.AreEqual(1600f, BillyW.Of(billy).EffectiveRange(billy), 1f);
                Assert.Less(enemy.Health, 2000f, "D-empowered Skedaddle must shoot 3 LVL 1 bullets toward cursor.");
                Assert.IsNull(BillyEscapeBlindModifier.Of(enemy), "Without Yellow 2, E bullets must not blind.");
                Assert.AreEqual(5, BillyD.Of(billy).Bullets);
            }

            // 2. With Yellow 2 (EscapeArt): jumps through solid wall AND empowered E bullets cap victim vision to 200 u for 1.5 s.
            {
                var sim = new Simulation { Nav = CreateWallAndPropGrid() };
                var billy = sim.Spawn(0, new Vector2(700f, 0f), 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(1050f, 0f), 2000f, 300f, Loadouts.Billy);
                Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.EscapeArt));
                // Give victim a +600 vision bonus too to verify VisionRadiusCap overrides flat bonuses cleanly.
                sim.ApplyModifier<BillySkedaddleBuffModifier>(enemy, enemy, 3f);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
                Assert.IsTrue(sim.Apply(billy, Order.Cast(2, new Vector2(1050f, 0f))));
                Run(sim, 0.5);

                Assert.Less(billy.Position.X, 460f, "Yellow 2 Escape Art must allow Skedaddle to jump through walls.");
                var blind = BillyEscapeBlindModifier.Of(enemy);
                Assert.IsNotNull(blind, "Yellow 2 empowered E bullets must apply vision-cap blind.");
                Assert.AreEqual(200f, sim.GetUnitVision(enemy).MaxRadius, 0.5f, "Vision must be capped to 200 u even with bonus vision buffs.");
                Run(sim, 1.3);
                Assert.IsNull(BillyEscapeBlindModifier.Of(enemy), "Escape Art blind must expire after 1.5 s.");
                Assert.Greater(sim.GetUnitVision(enemy).MaxRadius, 800f);
            }
        }

        [Test]
        public void R_Highnoon_MarksAndFiresLeftToRight_RespectsGraceAndStunCancel_AndDPureSplit()
        {
            // Full channel + D Pure split + slow
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(900f, 0f))));
            Run(sim, 0.5);

            var r = BillyR.Of(billy);
            Assert.AreEqual(3f, r.MaxDamageMult, 1e-4f, "Highnoon max damage multiplier must be 3x.");
            Assert.AreEqual(HighnoonStage.Channeling, r.Stage);
            Assert.IsTrue(r.HasTargetMark(billy, enemy.Id, out _));

            // Order during 0.3 s grace is ignored (we are at 0.2 s into channel)
            Assert.IsTrue(sim.Apply(billy, Order.Move(new Vector2(-200f, 0f))));
            Assert.AreEqual(HighnoonStage.Channeling, r.Stage, "Orders during 0.3s cancel grace must not release R early.");

            // Order after 0.3 s grace releases volley early
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(billy, Order.Move(new Vector2(-200f, 0f))));
            Assert.AreEqual(HighnoonStage.Firing, r.Stage, "Order after cancel grace must release Highnoon volley early.");

            Run(sim, 0.8);
            Assert.Less(enemy.Health, 2000f);
            Assert.IsNotNull(BillyHighnoonSlowModifier.Of(enemy), "D-empowered R must apply 30% slow.");
            Assert.AreEqual(5, BillyD.Of(billy).Bullets);

            // Stun cancels R channel without firing
            var sim2 = new Simulation();
            var b2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var e2 = sim2.Spawn(1, new Vector2(700f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim2.Apply(b2, Order.Cast(5, new Vector2(700f, 0f))));
            Run(sim2, 0.7);
            sim2.ApplyModifier<StunModifier>(b2, e2, 0.5f);
            Run(sim2, 0.8);
            Assert.AreEqual(HighnoonStage.None, BillyR.Of(b2).Stage);
            Assert.AreEqual(2000f, e2.Health, 0.1f, "Stun-cancelled Highnoon must not fire any shots.");
        }

        [Test]
        public void R_Highnoon_LocksTargetsAtReleaseMoment_DropsOutOfConeAndOutOfRadius()
        {
            // 1. Marked early in wide 150° cone, then cone narrows past target before release -> dropped, 0 damage.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(900f, 700f), 2000f, 300f, Loadouts.Ikki);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(1000f, 0f))));
                Run(sim, 0.5);
                var r = BillyR.Of(billy);
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage);
                Assert.IsTrue(r.HasTargetMark(billy, enemy.Id, out _), "Target inside wide 150° cone must be marked.");

                // Advance until cone narrows below ~37.9° half-angle (~1.6 s into channel -> ~54° full / 27° half).
                Run(sim, 1.4);
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage);
                Assert.IsFalse(r.HasTargetMark(billy, enemy.Id, out _), "Mark must clear as soon as cone narrows past target.");
                Assert.IsTrue(sim.Apply(billy, Order.Move(new Vector2(-100f, 0f))));
                Assert.AreEqual(HighnoonStage.None, r.Stage, "Release with zero targets inside cone must cancel cleanly.");
                Run(sim, 0.8);
                Assert.AreEqual(2000f, enemy.Health, 0.1f, "Enemy outside cone at release must not be shot.");
            }

            // 2. Marked inside Radius (2000), then moves past Radius (2200 < MaxRange 3000) before release -> dropped.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(1900f, 0f), 2000f, 300f, Loadouts.Ikki);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(1900f, 0f))));
                Run(sim, 0.5);
                var r = BillyR.Of(billy);
                Assert.IsTrue(r.HasTargetMark(billy, enemy.Id, out _));

                enemy.Position = new Vector2(2200f, 0f);
                Run(sim, 0.2);
                Assert.IsFalse(r.HasTargetMark(billy, enemy.Id, out _), "Enemy past Radius (2000) must lose active cone mark.");
                Assert.IsTrue(sim.Apply(billy, Order.Stop()));
                Assert.AreEqual(HighnoonStage.None, r.Stage);
                Run(sim, 0.8);
                Assert.AreEqual(2000f, enemy.Health, 0.1f, "Enemy beyond cone Radius at release must not be shot.");
            }

            // 3. Enemy steps into cone right before release (between 0.1 s mark ticks) while sibling is outside -> only in-cone enemy locked & shot.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var outside = sim.Spawn(1, new Vector2(900f, 800f), 2000f, 300f, Loadouts.Ikki);
                var lateEntry = sim.Spawn(1, new Vector2(-500f, 0f), 2000f, 300f, Loadouts.Ikki);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(1000f, 0f))));
                Run(sim, 1.9);
                var r = BillyR.Of(billy);
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage);
                Assert.IsFalse(r.HasTargetMark(billy, outside.Id, out _));
                Assert.IsFalse(r.HasTargetMark(billy, lateEntry.Id, out _));

                lateEntry.Position = new Vector2(900f, 0f);
                Assert.IsTrue(sim.Apply(billy, Order.Stop()));
                Assert.AreEqual(HighnoonStage.Firing, r.Stage);
                Assert.AreEqual(1, r.Marks.Count);
                Assert.AreEqual(lateEntry.Id, r.Marks[0].UnitId);
                Assert.AreEqual(1, r.Marks[0].Count);

                Run(sim, 0.8);
                Assert.AreEqual(2000f, outside.Health, 0.1f, "Out-of-cone target must be dropped at release.");
                Assert.Less(lateEntry.Health, 2000f, "Target inside cone at release must be locked and shot.");
            }

            // 4. Targets locked at release: moving out of cone during FireDelay still gets hit within MaxRange (3000), > MaxRange skipped.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var lockedNear = sim.Spawn(1, new Vector2(900f, 100f), 2000f, 300f, Loadouts.Ikki);
                var lockedFar = sim.Spawn(1, new Vector2(900f, -100f), 2000f, 300f, Loadouts.Ikki);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(1000f, 0f))));
                Run(sim, 0.8);
                var r = BillyR.Of(billy);
                Assert.IsTrue(sim.Apply(billy, Order.Stop()));
                Assert.AreEqual(HighnoonStage.Firing, r.Stage);
                Assert.AreEqual(2, r.Marks.Count);

                lockedNear.Position = new Vector2(-800f, 0f);
                lockedFar.Position = new Vector2(3500f, 0f);
                Run(sim, 0.8);
                Assert.Less(lockedNear.Health, 2000f, "Locked target leaving cone during FireDelay within MaxRange must still be shot.");
                Assert.AreEqual(2000f, lockedFar.Health, 0.1f, "Locked target moving beyond MaxRange (3000) before shot must be skipped.");
            }
        }

        [Test]
        public void T_Thunderer_UnlockedByYellow3_IgnoresStun_ReactsToInvisibleAndProtected_AndStacksMrPerHole()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(1200f, 0f), 2000f, 300f, Loadouts.Ikki);
            float baseMr = enemy.MagicResistance;

            Assert.IsFalse(sim.IsSlotVisible(billy, 6), "T slot must stay hidden without Yellow 3.");
            Assert.IsFalse(sim.Apply(billy, Order.Cast(6, new Vector2(1200f, 0f))), "T cast must fail without Yellow 3.");

            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Thunderer));
            Assert.IsTrue(sim.IsSlotVisible(billy, 6), "Yellow 3 Thunderer must reveal T slot.");

            Assert.IsTrue(sim.Apply(billy, Order.Cast(6, new Vector2(1200f, 0f))));
            Run(sim, 1.1);
            var t = BillyT.Of(billy);
            Assert.AreEqual(ThundererStage.Ambush, t.Stage);
            Assert.AreEqual(40f, t.Cooldown, 1e-3f);

            // Stun on Billy must NOT cancel Thunderer ambush stance
            sim.ApplyModifier<StunModifier>(billy, enemy, 0.5f);
            Run(sim, 0.15);
            Assert.AreEqual(ThundererStage.Ambush, t.Stage, "Thunderer ambush stance must survive stuns.");

            // Make enemy invisible AND protected (invulnerable), then start any non-item ability inside cone
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, 1.5f);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, Vector2.Zero)));
            Assert.AreEqual(ThundererStage.Firing, t.Stage, "Thunderer must trigger on invisible & invulnerable enemy skill cast.");

            // Advance past all 3 shot impacts while stun from the 3rd bullet (0.5 s) is still active.
            Run(sim, 0.75);
            Assert.Less(enemy.Health, 2000f, "Thunderer LVL 2 shots must bypass invulnerability and deal damage.");
            var mark = BillyThundererMarkModifier.Of(enemy);
            Assert.IsNotNull(mark, "Thunderer must apply mark through Protection.");
            Assert.AreEqual(3, mark.Holes, $"All 3 Thunderer shots should stack 3 bullet holes (fired={t.ShotsFired}, stage={t.Stage}, projs={sim.Projectiles.Count}, enemyPos={enemy.Position}).");
            Assert.AreEqual(baseMr - 0.225f, enemy.MagicResistance, 1e-3f, "Thunderer mark must reduce Magic Resistance by 7.5% per hole (22.5% at 3 holes).");
            Assert.IsTrue(enemy.IsStunned);
            StunModifier stun = null;
            for (int i = 0; i < enemy.Modifiers.Count; i++)
                if (enemy.Modifiers[i] is StunModifier sm) { stun = sm; break; }
            Assert.IsNotNull(stun);
            Assert.LessOrEqual(stun.Remaining, 0.51f, "Thunderer stun per bullet must be capped at 0.5 s.");
            Assert.IsTrue(sim.HasModifierFogReveal(enemy, billy.Team), "Thunderer mark must reveal victim through fog to Billy's team.");
            Assert.IsTrue(sim.HasModifierTrueSightReveal(enemy, billy.Team), "Thunderer mark must grant True Sight over invisible victim.");
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, billy.Team), "Marked invisible victim must be visible to Billy's team.");
            Assert.IsNotNull(BillyThundererSlowModifier.Of(enemy));

            // Verify 1-hole and 2-hole scaling explicitly.
            mark.Holes = 1;
            Assert.AreEqual(baseMr - 0.075f, enemy.MagicResistance, 1e-3f, "1 hole must reduce MR by 7.5%.");
            mark.Holes = 2;
            Assert.AreEqual(baseMr - 0.150f, enemy.MagicResistance, 1e-3f, "2 holes must reduce MR by 15%.");
        }

        [Test]
        public void Yellow1_Stash_ReloadReducesAllOtherAbilityCooldownsBy6s()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Stash));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Thunderer));

            // Put Q, W, E, R, T on known cooldowns.
            BillyQ.Of(billy).CooldownRemaining = 2.5f;
            BillyW.Of(billy).CooldownRemaining = 10f;
            BillyE.Of(billy).CooldownRemaining = 10f;
            BillyR.Of(billy).CooldownRemaining = 30f;
            BillyT.Of(billy).CooldownRemaining = 40f;

            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(0f, BillyQ.Of(billy).CooldownRemaining, 1e-3f, "Q CD below 6 s must clamp to 0.");
            Assert.AreEqual(4f, BillyW.Of(billy).CooldownRemaining, 1e-3f, "W CD must drop by 6 s (10 -> 4).");
            Assert.AreEqual(4f, BillyE.Of(billy).CooldownRemaining, 1e-3f, "E CD must drop by 6 s (10 -> 4).");
            Assert.AreEqual(24f, BillyR.Of(billy).CooldownRemaining, 1e-3f, "R CD must drop by 6 s (30 -> 24).");
            Assert.AreEqual(34f, BillyT.Of(billy).CooldownRemaining, 1e-3f, "T CD must drop by 6 s (40 -> 34).");
            Assert.AreEqual(10f, BillyF.Of(billy).CooldownRemaining, 1e-3f, "Reload must NOT reduce its own 10 s cooldown.");

            // Stash also grants 600 move speed with move-speed slow immunity for 2 s.
            var haste = BillyStashHasteModifier.Of(billy);
            Assert.IsNotNull(haste, "Yellow 1 Stash must apply BillyStashHasteModifier on Reload.");
            Assert.AreEqual(600f, billy.CurrentMoveSpeed, 1e-2f);
            var slow = sim.ApplyModifier<BillyThundererSlowModifier>(billy, billy, 3f);
            slow.SlowPercent = 100f;
            Assert.AreEqual(600f, billy.CurrentMoveSpeed, 1e-2f, "Stash haste must ignore -100% move-speed slow.");
            Run(sim, 2.05);
            Assert.IsNull(BillyStashHasteModifier.Of(billy), "Stash haste must expire after 2 s.");
            Assert.Less(billy.CurrentMoveSpeed, 1f, "Once Stash haste expires, remaining -100% slow takes effect.");
        }

        [Test]
        public void Yellow4_Wanted_PickPersistRandomSensePingAndClaimRewards()
        {
            // 1. Round match: buy phase pick window + target persistence across rounds + switching target + claim rewards.
            var sim = new Simulation { Nav = CreateWallAndPropGrid() };
            var billy = sim.Spawn(0, new Vector2(0f, 0f), 1900f, 330f, Loadouts.Billy);
            var nearAlly = sim.Spawn(0, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            var farAlly = sim.Spawn(0, new Vector2(1800f, 0f), 2000f, 300f, Loadouts.Vespa);
            var enemy1 = sim.Spawn(1, new Vector2(900f, 0f), 1000f, 300f, Loadouts.Proto);
            var enemy2 = sim.Spawn(1, new Vector2(950f, 120f), 1000f, 300f, Loadouts.Zenitsu);
            sim.StartMatch(new Vector2(0f, 0f), new Vector2(900f, 0f), buyTime: 5f);

            // Unlock Yellow 4 during Buy Phase -> pick window opens and pauses countdown until Buy Phase ends.
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Wanted));
            var d = BillyD.Of(billy);
            Assert.IsTrue(d.WantedPickOpen, "Unlocking Wanted in Buy Phase must open manual pick window.");
            Assert.AreEqual(15f, d.WantedPickRemaining, 0.05f);
            Run(sim, 3.0);
            Assert.AreEqual(15f, d.WantedPickRemaining, 0.05f, "Pick timer must pause during Buy Phase.");

            // Pick enemy1 -> marks enemy1, closes pick window; clicking same target or while closed is rejected.
            Assert.IsTrue(sim.SelectBountyTarget(billy, enemy1.Id));
            Assert.AreEqual(enemy1.Id, d.WantedTargetId);
            Assert.IsFalse(d.WantedClaimed);
            Assert.IsFalse(d.WantedPickOpen);
            Assert.IsFalse(sim.SelectBountyTarget(billy, enemy2.Id), "Closed pick window must reject further clicks.");

            // Advance past buy phase, place Billy at (-500,0) and enemy1 at (1600,0) (2100 u away: beyond 1800 u HeroVisionRange, inside 3000 u WantedSenseRadius).
            Run(sim, 2.5);
            billy.Position = new Vector2(-500f, 0f);
            nearAlly.Position = new Vector2(-400f, 0f);
            farAlly.Position = new Vector2(-1800f, 0f);
            enemy1.Position = new Vector2(1600f, 0f);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy1, billy.Team), "Enemy beyond 1800 u HeroVisionRange should be hidden in fog.");

            Run(sim, 0.1);
            Assert.IsTrue(((IBountyHunterAbility)d).TryGetBountyPing(out var pingPos, out float pingRem), "Sense ping must fire when Wanted target is unseen within 3000 u.");
            Assert.AreEqual(enemy1.Position.X, pingPos.X, 1f);
            Assert.Greater(pingRem, 1.5f);

            // Bringing target into vision immediately extinguishes the sense ping.
            enemy1.Position = new Vector2(-200f, 0f);
            Run(sim, 0.05);
            Assert.IsFalse(((IBountyHunterAbility)d).TryGetBountyPing(out _, out _), "Sense ping must extinguish as soon as target becomes visible.");

            // End round 1 without claiming -> enemy1 stays Wanted into round 2, and pick window re-opens so Billy can switch!
            sim.EndRound(0);
            Run(sim, 0.1);
            Assert.AreEqual(enemy1.Id, d.WantedTargetId, "Unclaimed Wanted target must persist into next round.");
            Assert.IsFalse(d.WantedClaimed);
            Assert.IsTrue(d.WantedPickOpen, "Next round must open pick window to allow switching target.");
            Assert.IsFalse(sim.SelectBountyTarget(billy, enemy1.Id), "Clicking the already-marked target must do nothing.");
            Assert.IsTrue(sim.SelectBountyTarget(billy, enemy2.Id), "Clicking a different enemy must switch the Wanted target.");
            Assert.AreEqual(enemy2.Id, d.WantedTargetId);

            // Finish Buy Phase, move allies into test positions: nearAlly within 1500 u, farAlly beyond 1500 u.
            Run(sim, 5.2);
            billy.Position = new Vector2(0f, 0f);
            nearAlly.Position = new Vector2(500f, 0f);
            farAlly.Position = new Vector2(2000f, 0f);
            enemy2.Position = new Vector2(300f, 0f);

            int billyGoldBefore = billy.Gold;
            int nearGoldBefore = nearAlly.Gold;
            int farGoldBefore = farAlly.Gold;

            // Billy deals assist damage, nearAlly delivers killing blow -> both Billy (+1500) and nearAlly (+750) paid!
            sim.ApplyDamage(billy, enemy2, 100f);
            sim.ApplyDamage(nearAlly, enemy2, 1500f);
            Assert.IsFalse(enemy2.IsAlive);
            Assert.IsTrue(d.WantedClaimed, "Billy assist on Wanted target must claim the bounty.");
            Assert.AreEqual(billyGoldBefore + 1500, billy.Gold, "Billy must earn +1500 bonus gold.");
            Assert.AreEqual(nearGoldBefore + 750, nearAlly.Gold, "Participating ally must earn +750 bonus gold.");
            Assert.AreEqual(farGoldBefore, farAlly.Gold, "Non-participating ally must not earn bounty gold.");

            var billyReward = BillyWantedRewardModifier.Of(billy);
            var nearReward = BillyWantedRewardModifier.Of(nearAlly);
            Assert.IsNotNull(billyReward, "Billy must receive Wanted reward barrier + MS buff.");
            Assert.IsNotNull(nearReward, "Living ally within 1500 u must receive Wanted reward buff.");
            Assert.IsNull(BillyWantedRewardModifier.Of(farAlly), "Ally beyond 1500 u must NOT receive Wanted reward buff.");
            Assert.AreEqual(500f, billyReward.BarrierAmount, 0.1f);
            Assert.AreEqual(30f, billyReward.MoveSpeedPercent, 0.1f);

            // Breaking the 500 barrier must absorb 500 damage while keeping +30% MS alive for the full 10 s.
            float hpBeforeHit = billy.Health;
            sim.ApplyDamage(enemy1, billy, 500f);
            Assert.AreEqual(hpBeforeHit, billy.Health, 0.1f, "500 barrier must absorb 500 damage.");
            Assert.AreEqual(0f, billyReward.BarrierAmount, 0.1f);
            Assert.IsNotNull(BillyWantedRewardModifier.Of(billy), "+30% MS must remain active after barrier breaks.");
            Assert.AreEqual(30f, billyReward.MoveSpeedPercent, 0.1f);

            // Next round after claim resets target to -1 and opens pick window cleanly.
            sim.EndRound(0);
            Run(sim, 0.1);
            Assert.AreEqual(-1, d.WantedTargetId, "Claimed target must clear on next round start.");
            Assert.IsFalse(d.WantedClaimed);
            Assert.IsTrue(d.WantedPickOpen);

            // 2. Acquiring Yellow 4 mid-fight (after buy phase) picks a random enemy immediately.
            var simMid = new Simulation();
            var bMid = simMid.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eMid = simMid.Spawn(1, new Vector2(500f, 0f), 1000f, 300f, Loadouts.Proto);
            simMid.StartMatch(Vector2.Zero, new Vector2(500f, 0f), buyTime: 0f);
            Assert.IsTrue(simMid.AddTalentCurrency(bMid, TalentTier.Yellow, 1));
            Assert.IsTrue(simMid.UnlockTalent(bMid, BillyTalents.Wanted));
            Assert.AreEqual(eMid.Id, BillyD.Of(bMid).WantedTargetId, "Unlocking Wanted mid-fight must assign a random enemy immediately.");
            Assert.IsFalse(BillyD.Of(bMid).WantedPickOpen);
        }

        [Test]
        public void White1To8_AllEightWhiteTalentsWorkEndToEnd()
        {
            // 1. White 1 (LongBarrel): +100 Q & W range; White 3 (QuickHands): +8 AGI; White 4 (EagleEye): +300 vision; White 7 (LuckyCoin): +100 HP & +30 MS.
            var sim = new Simulation { Nav = CreateWallAndPropGrid() };
            var billy = sim.Spawn(0, new Vector2(-1000f, 1000f), 1900f, 330f, Loadouts.Billy);
            var farEnemy = sim.Spawn(1, new Vector2(1000f, 1000f), 4000f, 300f, Loadouts.Proto);
            var q = BillyQ.Of(billy);
            var w = BillyW.Of(billy);
            float baseAgi = billy.Agility;

            Assert.AreEqual(1000f, q.EffectiveRange(billy), 1e-3f);
            Assert.AreEqual(1000f, w.EffectiveRange(billy), 1e-3f);
            Assert.AreEqual(Simulation.HeroVisionRange, sim.GetUnitVision(billy).Radius, 1e-3f);
            Assert.IsFalse(sim.IsVisibleToTeam(farEnemy, billy.Team), "Enemy at 2000 u must be hidden before Eagle Eye.");

            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.White, 8));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.LongBarrel));
            Assert.AreEqual(1100f, q.EffectiveRange(billy), 1e-3f);
            Assert.AreEqual(1100f, w.EffectiveRange(billy), 1e-3f);

            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.QuickHands));
            Assert.AreEqual(baseAgi + BillyTalents.QuickHandsAgilityBonus, billy.Agility, 1e-3f);

            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.LuckyCoin));
            Assert.AreEqual(2000f, billy.MaxHealth, 1e-3f, "White 7 Lucky Coin must add +100 MaxHealth (1900 -> 2000).");
            Assert.AreEqual(2000f, billy.Health, 1e-3f, "Unlocking Lucky Coin must add the +100 HP delta.");
            Assert.AreEqual(360f, billy.CurrentMoveSpeed, 1e-3f, "White 7 Lucky Coin must add +30 MoveSpeed (330 -> 360).");

            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.EagleEye));
            Assert.AreEqual(Simulation.HeroVisionRange + BillyTalents.EagleEyeVisionBonus, sim.GetUnitVision(billy).Radius, 1e-3f);
            Assert.IsTrue(sim.IsVisibleToTeam(farEnemy, billy.Team), "Enemy at 2000 u must be visible with +300 vision (2100 u).");
            var blind = sim.ApplyModifier<BillyEscapeBlindModifier>(billy, farEnemy, 1.5f);
            blind.VisionCap = 200f;
            Assert.AreEqual(200f, sim.GetUnitVision(billy).Radius, 1e-3f, "Vision cap must still clamp Eagle Eye vision.");

            // 2. White 2 (HollowPoint): Q primary (2.35 -> 2.70) and ricochet (1.60 -> 1.80) damage scale up cleanly.
            var simBaseQ = new Simulation();
            var bBaseQ = simBaseQ.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eBaseQ = simBaseQ.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simBaseQ.Apply(bBaseQ, Order.CastVector(0, new Vector2(450f, 0f), MathF.PI)));
            Run(simBaseQ, 0.55);
            float baseQComboDmg = 4000f - eBaseQ.Health;

            var simHpQ = new Simulation();
            var bHpQ = simHpQ.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eHpQ = simHpQ.Spawn(1, new Vector2(300f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simHpQ.AddTalentCurrency(bHpQ, TalentTier.White, 1));
            Assert.IsTrue(simHpQ.UnlockTalent(bHpQ, BillyTalents.HollowPoint));
            Assert.IsTrue(simHpQ.Apply(bHpQ, Order.CastVector(0, new Vector2(450f, 0f), MathF.PI)));
            Run(simHpQ, 0.55);
            float hpQComboDmg = 4000f - eHpQ.Health;
            float expectedQRatio = (2.35f + BillyTalents.HollowPointQPrimaryAgiBonus + 1.60f + BillyTalents.HollowPointQRicochetAgiBonus) / (2.35f + 1.60f);
            Assert.AreEqual(baseQComboDmg * expectedQRatio, hpQComboDmg, 2.0f, "White 2 must scale Q primary + ricochet damage cleanly.");

            // 3. White 5 (Deadeye): R base damage (+0.40x AGI) + D pure split (15% -> 30%).
            var simBaseR = new Simulation();
            var bBaseR = simBaseR.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eBaseR = simBaseR.Spawn(1, new Vector2(700f, 0f), 6000f, 300f, Loadouts.Proto);
            eBaseR.MagicResistance = 0.50f;
            Assert.IsTrue(simBaseR.Apply(bBaseR, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(simBaseR.Apply(bBaseR, Order.Cast(5, eBaseR.Position)));
            Run(simBaseR, 3.0);
            float baseRDmg = 6000f - eBaseR.Health;

            var simDeadeyeR = new Simulation();
            var bDeadeyeR = simDeadeyeR.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eDeadeyeR = simDeadeyeR.Spawn(1, new Vector2(700f, 0f), 6000f, 300f, Loadouts.Proto);
            eDeadeyeR.MagicResistance = 0.50f;
            Assert.IsTrue(simDeadeyeR.AddTalentCurrency(bDeadeyeR, TalentTier.White, 1));
            Assert.IsTrue(simDeadeyeR.UnlockTalent(bDeadeyeR, BillyTalents.Deadeye));
            Assert.IsTrue(simDeadeyeR.Apply(bDeadeyeR, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(simDeadeyeR.Apply(bDeadeyeR, Order.Cast(5, eDeadeyeR.Position)));
            Run(simDeadeyeR, 3.0);
            float deadeyeRDmg = 6000f - eDeadeyeR.Health;
            // At 50% MR: 15% pure -> 0.575 eff mult; 30% pure -> 0.650 eff mult.
            float baseRAgi = BillyR.Of(bBaseR).AgiMult;
            float expectedRRatio = ((baseRAgi + BillyTalents.DeadeyeRAgiMultBonus) / baseRAgi) * (0.65f / 0.575f);
            Assert.AreEqual(baseRDmg * expectedRRatio, deadeyeRDmg, 3.0f, "White 5 must boost R damage and D pure split.");

            // 4. White 6 (SlipGuard): 360-deg LVL 1 shield strictly during E backdash; White 8 (SteadyAim): E buff +1.5 s (3 -> 4.5 s) & +10 AGI (+10 -> +20).
            var simE = new Simulation();
            var bE = simE.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var attacker = simE.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Proto);
            float eBaseAgi = bE.Agility;
            Assert.IsTrue(simE.AddTalentCurrency(bE, TalentTier.White, 2));
            Assert.IsTrue(simE.UnlockTalent(bE, BillyTalents.SlipGuard));
            Assert.IsTrue(simE.UnlockTalent(bE, BillyTalents.SteadyAim));
            Assert.IsTrue(simE.Apply(bE, Order.Cast(2, attacker.Position)));
            Run(simE, 0.12); // CastTime is 0.1 s -> mid-dash
            Assert.IsNotNull(bE.Dash, "Billy must be mid-backdash.");
            var def = bE.FindModifier<DefenseModifier>();
            Assert.IsNotNull(def, "White 6 must apply a LVL 1 DefenseModifier during E backdash.");
            Assert.AreEqual(1, def.Level);
            Assert.AreEqual(360f, def.Angle, 1e-3f);
            Assert.AreEqual(ParryKind.None, def.Parry);
            Assert.AreEqual(DefenseResult.Blocked, simE.ResolveDefense(bE, 1, new Vector2(-1f, 0f), attacker.Position, canParry: false, out _));
            Assert.AreEqual(DefenseResult.Blocked, simE.ResolveDefense(bE, 1, new Vector2(1f, 0f), new Vector2(-800f, 0f), canParry: false, out _), "360-deg shield must also block from behind.");
            Assert.AreEqual(eBaseAgi + 20f, bE.Agility, 0.5f, "White 8 Steady Aim must grant +20 AGI on E buff (+10 base + 10 talent).");
            Run(simE, 0.35); // Dash ends at ~0.30 s
            Assert.IsNull(bE.Dash);
            Assert.IsNull(bE.FindModifier<DefenseModifier>(), "E shield must expire immediately once E backdash finishes.");
            Run(simE, 3.2); // 3.57 s after E execute: still active under 4.5 s Steady Aim!
            Assert.IsNotNull(BillySkedaddleBuffModifier.Of(bE), "Steady Aim E buff must still be active past 3.0 s.");
            Run(simE, 1.2); // Past 4.5 s: expired.
            Assert.IsNull(BillySkedaddleBuffModifier.Of(bE), "Steady Aim E buff must expire after 4.5 s.");
        }

        [Test]
        public void SnapshotRoundTrip_PreservesAllBillyAbilityAndModifierStates()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(700f, 0f), 2000f, 300f, Loadouts.Ikki);

            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Wanted));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(400f, 0f), 0.4f)));
            Run(sim, 0.35);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(5, new Vector2(700f, 0f))));
            Run(sim, 0.6);

            var mark = sim.ApplyModifier<BillyThundererMarkModifier>(enemy, billy, 3f);
            mark.MrReductionPct = 7.5f;
            mark.Holes = 2;
            var blind = sim.ApplyModifier<BillyEscapeBlindModifier>(enemy, billy, 1.5f);
            blind.VisionCap = 200f;
            var reward = sim.ApplyModifier<BillyWantedRewardModifier>(billy, billy, 10f);
            reward.CurrentBarrier = 320f;
            reward.MaxBarrier = 500f;
            var stashHaste = sim.ApplyModifier<BillyStashHasteModifier>(billy, billy, 2f);
            stashHaste.MoveSpeed = 600f;

            byte[] bytes = Snapshot(sim);
            var mirror = new Simulation();
            Restore(mirror, bytes);

            var mb = mirror.GetUnit(billy.Id);
            var me = mirror.GetUnit(enemy.Id);
            Assert.AreEqual(BillyD.Of(billy).Bullets, BillyD.Of(mb).Bullets);
            Assert.AreEqual(BillyD.Of(billy).Armed, BillyD.Of(mb).Armed);
            Assert.AreEqual(enemy.Id, BillyD.Of(mb).WantedTargetId);
            Assert.AreEqual(BillyR.Of(billy).Stage, BillyR.Of(mb).Stage);
            Assert.AreEqual(BillyR.Of(billy).Marks.Count, BillyR.Of(mb).Marks.Count);
            Assert.AreEqual(BillyR.Of(billy).Marks[0].InCone, BillyR.Of(mb).Marks[0].InCone);
            Assert.AreEqual(2, BillyThundererMarkModifier.Of(me)?.Holes);
            Assert.AreEqual(7.5f, BillyThundererMarkModifier.Of(me)?.MrReductionPct ?? 0f, 1e-3f);
            Assert.AreEqual(200f, BillyEscapeBlindModifier.Of(me)?.VisionCap ?? 0f, 1e-3f);
            Assert.AreEqual(320f, BillyWantedRewardModifier.Of(mb)?.CurrentBarrier ?? 0f, 1e-3f);
            Assert.AreEqual(600f, BillyStashHasteModifier.Of(mb)?.MoveSpeed ?? 0f, 1e-3f);
        }

        [Test]
        public void G_LeapReloadsGrantsWallhackVision_Fires6WallPiercingShotsWithDelay_AndFinalMultiplier()
        {
            var sim = new Simulation { Nav = CreateWallAndPropGrid() };
            var billy = sim.Spawn(0, new Vector2(100f, 0f), 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(1050f, 0f), 4000f, 300f, Loadouts.Vespa);
            var d = BillyD.Of(billy);
            var g = BillyCombo.Of(billy);

            // Spend bullets first to confirm G refills to 6/6 on leap.
            Assert.IsTrue(d.TrySpend(sim, billy, 4, requireArmed: false));
            Assert.AreEqual(2, d.Bullets);

            // Enemy behind the wall (x=480..640) is initially unseen without vision bypass.
            Assert.IsFalse(sim.HasTeamEnemyFogVision(billy.Team));

            Assert.IsTrue(sim.Apply(billy, Order.Cast(7, new Vector2(1050f, 0f))));
            Run(sim, 0.28);
            Assert.AreEqual(BillyComboStage.Leap, g.Stage, "Billy must leap backward after 0.25 s cast windup.");
            Assert.AreEqual(6, d.Bullets, "G leap must reload revolver to 6 bullets.");
            Assert.AreEqual(6, g.ShotsRemaining);
            Assert.IsTrue(sim.HasTeamEnemyFogVision(billy.Team), "G must reveal enemies through fog/walls.");
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, billy.Team));
            Assert.Greater(sim.UnitHeight(billy), 10f, "Leap must lift Billy off ground.");

            // Finish leap into Aiming stance.
            Run(sim, 0.40);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage);
            Assert.Less(billy.Position.X, -50f, "Leap must move Billy backward away from aim.");
            Assert.AreSame(g.ShotAbility, sim.ActiveForm(billy, 0), "Slot Q must swap to BillyComboShot while aiming.");

            // Steer aim via Order.Aim and verify live facing update.
            Assert.IsTrue(sim.Apply(billy, Order.Aim(new Vector2(billy.Position.X, 1000f))));
            Assert.Greater(billy.Facing.Y, 0.9f);
            Assert.IsTrue(sim.Apply(billy, Order.Aim(enemy.Position)));

            // Fire shot 1 through the solid wall at x=480..640 aiming squarely into Vespa's torso.
            float torsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, Vector2.Distance(billy.Position, enemy.Position));
            float hpBeforeShot1 = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, torsoPitch)));
            Assert.AreEqual(5, g.ShotsRemaining);
            Assert.IsFalse(sim.Apply(billy, Order.CastLine(0, enemy.Position, torsoPitch)), "Second shot during shot_cooldown must reject.");
            Run(sim, 0.25);
            float dmg1 = hpBeforeShot1 - enemy.Health;
            Assert.Greater(dmg1, 100f, "LVL 3 shot must pierce the wall and damage the enemy.");
            Assert.IsFalse(enemy.IsStunned, "Body shot must not stun.");

            // Fire shots 2..5 respecting shot delay (0.55 s).
            for (int shot = 2; shot <= 5; shot++)
            {
                Run(sim, 0.35);
                Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, torsoPitch)), $"Shot {shot} should fire after delay.");
                Run(sim, 0.25);
            }
            Assert.AreEqual(1, g.ShotsRemaining);

            // Snapshot mid-aiming and verify round-trip fidelity!
            byte[] snap = Snapshot(sim);
            var mirror = new Simulation { Nav = CreateWallAndPropGrid() };
            Restore(mirror, snap);
            var mg = BillyCombo.Of(mirror.GetUnit(billy.Id));
            Assert.AreEqual(BillyComboStage.Aiming, mg.Stage);
            Assert.AreEqual(1, mg.ShotsRemaining);
            Assert.AreEqual(5, mg.ShotsFired);

            // Wait out shot delay and fire the 6th amplified final round into Vespa's torso.
            Run(sim, 0.35);
            float hpBeforeShot6 = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, torsoPitch)));
            Assert.AreEqual(0, g.ShotsRemaining);
            Assert.AreEqual(BillyComboStage.FinishHold, g.Stage, "6th shot must enter FinishHold.");
            Run(sim, 0.30);
            float dmg6 = hpBeforeShot6 - enemy.Health;
            Assert.AreEqual(dmg1 * g.FinalShotMult, dmg6, 2.0f, "6th shot must deal final_shot_mult amplified damage.");

            // FinishHold expires cleanly back to None.
            Run(sim, 0.40);
            Assert.AreEqual(BillyComboStage.None, g.Stage);
            Assert.IsFalse(sim.HasTeamEnemyFogVision(billy.Team));
        }

        [Test]
        public void G_GlobalRangeAnd3DHeightHeadshots_HitBodyHeadAndMissOverOrUnder_AndRoundTripShotRays()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var closeEnemy = sim.Spawn(1, new Vector2(1000f, 0f), 8000f, 300f, Loadouts.Vespa);
            var farEnemy = sim.Spawn(1, new Vector2(18000f, 0f), 8000f, 300f, Loadouts.Vespa);
            var g = BillyCombo.Of(billy);

            Assert.IsTrue(sim.Apply(billy, Order.Cast(7, closeEnemy.Position)));
            Run(sim, 0.70);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage);

            // 1. Aiming high over the model's head must miss completely (3D height check).
            float hpBefore = closeEnemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, closeEnemy.Position, 0.25f)));
            Run(sim, 0.60);
            Assert.AreEqual(hpBefore, closeEnemy.Health, 0.01f, "Shot aimed over the model's head must miss.");
            Assert.IsFalse(closeEnemy.IsStunned);

            // 2. Aiming low into the ground in front of feet must miss completely.
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, closeEnemy.Position, -0.25f)));
            Run(sim, 0.60);
            Assert.AreEqual(hpBefore, closeEnemy.Health, 0.01f, "Shot aimed below the model's feet must miss.");

            // 3. Aiming into empty air beside the head (outside narrower head radius at head height) must miss.
            float headPitchClose = BillyCombo.HeadshotPitchTo(sim, billy, closeEnemy);
            var besideHeadPoint = new Vector2(closeEnemy.Position.X, closeEnemy.Position.Y + 34f);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, besideHeadPoint, headPitchClose)));
            Run(sim, 0.60);
            Assert.AreEqual(hpBefore, closeEnemy.Health, 0.01f, "Empty air beside the head must not count as a hit.");

            // 4. Aiming cleanly at torso hits body (1.0x zone, no stun).
            float closeDist = Vector2.Distance(billy.Position, closeEnemy.Position);
            float torsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, closeDist);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, closeEnemy.Position, torsoPitch)));
            Run(sim, 0.12);
            float bodyDmg = hpBefore - closeEnemy.Health;
            Assert.Greater(bodyDmg, 100f, "Shot into torso must hit.");
            Assert.IsFalse(closeEnemy.IsStunned, "Body shot must not stun.");
            Run(sim, 0.48);

            // 5. Aiming cleanly at head (re-computed after Vespa enters combat crouch!) hits headshot (>= 1000 u -> stuns).
            float hpBeforeHead = closeEnemy.Health;
            int evStart = sim.Events.Count;
            float headPitchAfterHit = BillyCombo.HeadshotPitchTo(sim, billy, closeEnemy);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, closeEnemy.Position, headPitchAfterHit)));
            Run(sim, 0.12);
            float headDmg = hpBeforeHead - closeEnemy.Health;
            Assert.AreEqual(bodyDmg * g.HeadshotMult, headDmg, 2.0f, "Headshot must deal headshot_mult amplified damage.");
            Assert.IsTrue(closeEnemy.IsStunned);
            var stunMod = closeEnemy.FindModifier<StunModifier>();
            Assert.IsNotNull(stunMod);
            Assert.Greater(stunMod.Remaining, 0.15f, "Long-range headshot must apply headshot_stun.");
            bool sawHeadshotCue = false;
            for (int i = evStart; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Kind == SimEventKind.AbilityCue)
                {
                    BillyCombo.DecodeCue(sim.Events[i].SecondaryId, out int cueKind, out _);
                    if (cueKind == BillyCombo.CueHeadshotHit) sawHeadshotCue = true;
                }
            }
            Assert.IsTrue(sawHeadshotCue, "Headshot must emit CueHeadshotHit.");
            Run(sim, 0.55);

            // 6. Final 6th shot across the ENTIRE map (18,000 u) aimed at farEnemy's head (closeEnemy moved aside):
            //    verify snapshot round-trip of in-flight 3D shot ray AND full-range stacked FinalShotMult * HeadshotMult!
            closeEnemy.Position = new Vector2(1000f, 1000f);
            float farHpBefore = farEnemy.Health;
            float farHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, farEnemy);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, farEnemy.Position, farHeadPitch)));
            Assert.AreEqual(BillyComboStage.FinishHold, g.Stage);

            Run(sim, 0.10);
            byte[] midFlightSnap = Snapshot(sim);
            var mirror = new Simulation();
            Restore(mirror, midFlightSnap);
            var mirrorBilly = mirror.GetUnit(billy.Id);
            var mirrorFar = mirror.GetUnit(farEnemy.Id);
            var mirrorG = BillyCombo.Of(mirrorBilly);
            var latestProj = mirror.ProjectileOf(mirrorBilly, mirrorG);
            Assert.IsNotNull(latestProj, "Global bullet must still be in flight across the map.");
            Assert.IsTrue(mirrorG.TryGetShotRay(latestProj.Id, out _, out _, out float restoredPitch));
            Assert.AreEqual(farHeadPitch, restoredPitch, 1e-4f, "Snapshot must preserve in-flight 3D shot pitch.");

            // Let both live sim and restored mirror finish cross-map flight (~1.2 s at 16,000 u/s).
            Run(sim, 1.35);
            Run(mirror, 1.35);
            float farFinalHeadDmg = farHpBefore - farEnemy.Health;
            float mirrorFinalHeadDmg = farHpBefore - mirrorFar.Health;
            float fullRangeBodyDmg = bodyDmg / g.DistanceDamageMultiplier(closeDist);
            Assert.AreEqual(fullRangeBodyDmg * g.FinalShotMult * g.HeadshotMult, farFinalHeadDmg, 3.0f,
                "Cross-map 6th headshot must reach full distance scaling and stack final_shot_mult * headshot_mult.");
            Assert.AreEqual(farFinalHeadDmg, mirrorFinalHeadDmg, 0.5f,
                "Snapshot-restored global bullet must score the identical cross-map headshot.");

            // Verify crouched Zenitsu (stand head ~120 u, forward lean +24 u) scores headshot at crouched head height
            // and misses in empty air above his crouch (~170 u).
            var zenitsu = sim.Spawn(1, new Vector2(1000f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            zenitsu.Facing = new Vector2(-1f, 0f);
            float originZ = BillyCombo.FirstPersonEyeHeight;
            var dirToZen = Vector2.Normalize(zenitsu.Position - billy.Position);
            float zenHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, zenitsu);
            float zenOverPitch = MathF.Atan2(170f - originZ, Vector2.Distance(billy.Position, zenitsu.Position));
            Assert.AreEqual(BillyShotZone.Head, g.EvaluateShotZone(sim, billy.Position, originZ, dirToZen, zenHeadPitch, zenitsu),
                "Aiming at crouched Zenitsu's real animated head must register Head.");
            Assert.AreEqual(BillyShotZone.Miss, g.EvaluateShotZone(sim, billy.Position, originZ, dirToZen, zenOverPitch, zenitsu),
                "Aiming at 1.70 m above ground over crouched Zenitsu must miss.");
        }

        [Test]
        public void G_RespectsRelicOncePerRoundEarlyCancelAndStunInterrupt()
        {
            var sim = new Simulation();
            sim.Rounds.Enabled = true;
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Ikki);
            var g = BillyCombo.Of(billy);

            Assert.IsTrue(g.IsLocked(sim, billy), "G must be locked without BillyRelic in rounds.");
            Assert.IsFalse(sim.Apply(billy, Order.Cast(7, enemy.Position)));

            sim.GiveHeroRelic(billy);
            Assert.IsFalse(g.IsLocked(sim, billy));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(7, enemy.Position)));
            Run(sim, 0.70);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage);
            Assert.IsTrue(g.UsedThisRound);

            // Stop during cancel grace must not exit; after grace exits cleanly.
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage, "Stop during cancel_grace must be ignored.");
            Run(sim, 0.40);
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            Assert.AreEqual(BillyComboStage.None, g.Stage, "Stop after cancel_grace must exit first-person aim.");

            // Cannot recast a second time in the same round even if cooldown cleared.
            g.CooldownRemaining = 0f;
            Assert.IsTrue(g.IsExhausted(sim, billy));
            Assert.IsFalse(sim.Apply(billy, Order.Cast(7, enemy.Position)));

            // Reset round usage and verify regular stun does NOT interrupt Aiming, while strong (undispellable combo) stun DOES.
            g.ResetRoundUsage();
            Assert.IsTrue(sim.Apply(billy, Order.Cast(7, enemy.Position)));
            Run(sim, 0.70);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage);
            sim.ApplyModifier<StunModifier>(billy, enemy, 0.5f);
            Run(sim, 0.05);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage, "Regular dispellable stun must NOT cancel Billy G.");
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, -0.04f)), "Billy must still fire through a regular stun.");
            sim.ApplyModifier<LeiHengComboHoldModifier>(billy, enemy, 2.0f);
            Run(sim, 0.05);
            Assert.AreEqual(BillyComboStage.None, g.Stage, "Strong undispellable combo stun must cancel Billy G.");
        }

        [Test]
        public void ProjectileSpeedScale_ReflectsMetalBatSlowZoneAndResetsAfterBatting()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var mb = sim.Spawn(1, new Vector2(700f, 0f), 2000f, 315f, Loadouts.MetalBat);
            Simulation.Face(mb, new Vector2(-1f, 0f), instant: true);
            float expectedSlow = MetalBatD.Of(mb).SlowSpeedScale;

            // Cast Billy W (heavy slug) toward Metal Bat.
            Assert.IsTrue(sim.Apply(billy, Order.Cast(1, mb.Position)));
            Projectile slug = null;
            for (int t = 0; t < TestTime.Ticks(0.6); t++)
            {
                sim.Step();
                if (sim.Projectiles.Count > 0) { slug = sim.Projectiles[0]; break; }
            }
            Assert.IsNotNull(slug, "Billy W must spawn a live slug projectile.");
            Assert.AreEqual(1f, sim.ProjectileSpeedScale(slug), 1e-4f,
                "Projectile outside Metal Bat slow zone must report 1.0x speed scale.");

            // Advance until the slug enters Metal Bat's frontal Batter's Eye slow zone (360 u).
            bool sawSlow = false;
            for (int t = 0; t < TestTime.Ticks(1.0); t++)
            {
                sim.Step();
                if (!sim.Projectiles.Contains(slug)) break;
                if (Vector2.Distance(slug.Position, mb.Position) < 300f)
                {
                    Assert.AreEqual(expectedSlow, sim.ProjectileSpeedScale(slug), 1e-4f,
                        "Projectile inside Metal Bat slow zone must report MetalBatD.SlowSpeedScale.");
                    sawSlow = true;
                    break;
                }
            }
            Assert.IsTrue(sawSlow, "Billy W slug must enter Metal Bat slow zone and report slowed scale.");

            // Metal Bat Q bats the slowed slug back; once batted, slow scale returns to 1.0x.
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, billy.Position)));
            bool sawBatted = false;
            for (int t = 0; t < TestTime.Ticks(0.5); t++)
            {
                sim.Step();
                if (!sim.Projectiles.Contains(slug)) break;
                if (slug.BatBoostCount > 0)
                {
                    Assert.AreEqual(1f, sim.ProjectileSpeedScale(slug), 1e-4f,
                        "Batted projectile must no longer be slowed by Metal Bat.");
                    sawBatted = true;
                    break;
                }
            }
            Assert.IsTrue(sawBatted, "Metal Bat Q must bat the slowed Billy slug.");
        }

        [Test]
        public void FirstPerson_LmbShotIsHardLockedLevelZero_AndDamageAndBhopCapsMatchBalance()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 330f, Loadouts.Ikki);
            var allyMb = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 315f, Loadouts.MetalBat);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            var q = BillyQ.Of(billy);
            var d = BillyD.Of(billy);
            Assert.IsNotNull(q);
            Assert.IsNotNull(d);

            // 1. Apply every combat-level buff: Illya F (IlyasvielBlessingModifier), Mang, Rohan Protagonist.
            var illyaBuff = sim.ApplyModifier<IlyasvielBlessingModifier>(billy, billy, 10f);
            Assert.IsNotNull(illyaBuff);
            illyaBuff.LevelBonus = 1;
            var mang = sim.ApplyModifier<MangModifier>(billy, billy, 10f);
            Assert.IsNotNull(mang);
            mang.Stacks = 2;
            var protag = sim.ApplyModifier<RohanProtagonistModifier>(billy, billy, 10f);
            Assert.IsNotNull(protag);
            protag.LevelChargeAvailable = true;

            Assert.AreEqual(0, q.EffectiveCombatLevel(billy),
                "First-person LMB Q must stay hardcoded LVL 0 despite Illya F, Mang, and Rohan Protagonist.");
            Assert.Greater(BillyW.Of(billy).EffectiveCombatLevel(billy), 1,
                "Other Billy abilities (W) must still receive combat level bonuses normally.");

            // Firing FP LMB produces a LVL 0 LevelLocked projectile and must NOT consume Rohan Protagonist's +LVL charge.
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, 0f)));
            sim.Step();
            Assert.AreEqual(1, sim.Projectiles.Count, "FP LMB must spawn a projectile.");
            var proj = sim.Projectiles[0];
            Assert.AreEqual(0, proj.Params.Level, "FP LMB projectile must launch at LVL 0.");
            Assert.IsTrue(proj.Params.CollideWithAttacks, "FP LMB projectile must still clash at LVL 0.");
            Assert.IsTrue(proj.Params.LevelLocked, "FP LMB projectile must have LevelLocked set.");
            Assert.IsTrue(protag.LevelChargeAvailable,
                "Hardcoded LVL 0 FP LMB must not waste Rohan Protagonist's +LVL charge.");

            // Snapshot round-trip must preserve ProjectileParams.LevelLocked.
            var snap = Snapshot(sim);
            var mirror = new Simulation();
            Restore(mirror, snap);
            Assert.AreEqual(1, mirror.Projectiles.Count);
            Assert.AreEqual(0, mirror.Projectiles[0].Params.Level);
            Assert.IsTrue(mirror.Projectiles[0].Params.LevelLocked,
                "ProjectileParams.LevelLocked must round-trip cleanly through snapshots.");

            // Batting by ally Metal Bat must NOT raise FP LMB projectile above LVL 0.
            int batted = sim.BatProjectilesInArc(allyMb, new Vector2(1f, 0f), 400f, 360f, maxEnemyLevel: 1,
                minSpeed: 2900f, speedMultiplier: 1.5f, minRemainingDistance: 600f, bonusDuration: 1f,
                levelBonus: 2, maxLevelCap: 5, includeOwn: false, includeAlly: true, includeEnemy: false);
            Assert.AreEqual(1, batted);
            Assert.AreEqual(0, proj.Params.Level, "Metal Bat batting must not raise LevelLocked FP LMB above LVL 0.");

            // Even with Illya F + Mang + Rohan Protagonist active, FP LMB must still be blocked by a LVL 1 shield
            // and lose clashes to a LVL 1 enemy projectile.
            var sim2 = new Simulation();
            var b2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var e2 = sim2.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.Proto);
            Assert.IsTrue(sim2.AddTalentCurrency(b2, TalentTier.Red, 1));
            Assert.IsTrue(sim2.UnlockTalent(b2, BillyTalents.FirstPerson));
            sim2.ApplyModifier<IlyasvielBlessingModifier>(b2, b2, 10f).LevelBonus = 1;
            sim2.ApplyDefense(e2, e2, 1, 2f, 360f, ParryKind.None);
            float hpBeforeShield = e2.Health;
            float shieldTorsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, 500f);
            Assert.IsTrue(sim2.Apply(b2, Order.CastVector(0, e2.Position, shieldTorsoPitch)));
            Run(sim2, 0.25);
            Assert.AreEqual(hpBeforeShield, e2.Health, 1e-3f,
                "LVL 1 shield must block Illya-buffed FP LMB shot.");

            // Clash against an enemy LVL 1 projectile: LVL 1 wins and survives while FP LMB loses.
            var sim3 = new Simulation();
            var b3 = sim3.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var e3 = sim3.Spawn(1, new Vector2(400f, 0f), 2000f, 330f, Loadouts.Proto);
            Assert.IsTrue(sim3.AddTalentCurrency(b3, TalentTier.Red, 1));
            Assert.IsTrue(sim3.UnlockTalent(b3, BillyTalents.FirstPerson));
            sim3.ApplyModifier<IlyasvielBlessingModifier>(b3, b3, 10f).LevelBonus = 1;
            var enemyProj = sim3.LaunchProjectile(e3, e3.Abilities[0], new Vector2(-1f, 0f), 1500f, 1000f, 2f,
                ProjectileParams.Linear(radius: 80f, level: 1, destroyOnHit: true));
            float clashTorsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, 400f);
            Assert.IsTrue(sim3.Apply(b3, Order.CastVector(0, e3.Position, clashTorsoPitch)));
            Run(sim3, 0.08);
            Assert.IsTrue(sim3.Projectiles.Contains(enemyProj),
                "Illya-buffed FP LMB shot must lose clash to an enemy LVL 1 projectile and never cancel it.");
            Assert.AreEqual(2000f, e3.Health, 1e-3f, "Cancelled FP LMB shot must deal zero damage.");

            // 2. Verify -30% nerfed FP LMB shot damage (0.42x of base Q) on body and headshot.
            var sim4 = new Simulation();
            var b4 = sim4.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var e4 = sim4.Spawn(1, new Vector2(400f, 0f), 2000f, 330f, Loadouts.Proto);
            e4.MagicResistance = 0f;
            Assert.IsTrue(sim4.AddTalentCurrency(b4, TalentTier.Red, 1));
            Assert.IsTrue(sim4.UnlockTalent(b4, BillyTalents.FirstPerson));
            float torsoPitch = MathF.Atan2(95f - BillyCombo.FirstPersonEyeHeight, 400f);
            Assert.IsTrue(sim4.Apply(b4, Order.CastVector(0, e4.Position, torsoPitch)));
            Run(sim4, 0.20);
            float expectedBody = b4.Agility * BillyQ.Of(b4).AgiMult * 0.42f;
            Assert.AreEqual(expectedBody, 2000f - e4.Health, 1.5f,
                "FP LMB body shot must deal 0.42x base Q Agility damage.");

            Run(sim4, 0.50);
            float hpBeforeHead = e4.Health;
            float headPitch = BillyCombo.HeadshotPitchTo(sim4, b4, e4, BillyTalents.FirstPersonQMaxPitchRad);
            Assert.IsTrue(sim4.Apply(b4, Order.CastVector(0, e4.Position, headPitch)));
            Run(sim4, 0.20);
            Assert.AreEqual(expectedBody * BillyTalents.FirstPersonHeadshotMult, hpBeforeHead - e4.Health, 1.5f,
                "FP LMB headshot must deal 0.42x * 1.35 base Q Agility damage.");

            // 3. Verify bhop move speed caps: 450 without knife (with & without LuckyCoin) and 650 with knife.
            var sim5 = new Simulation();
            var b5 = sim5.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim5.AddTalentCurrency(b5, TalentTier.Red, 1));
            Assert.IsTrue(sim5.AddTalentCurrency(b5, TalentTier.White, 1));
            Assert.IsTrue(sim5.UnlockTalent(b5, BillyTalents.FirstPerson));
            var d5 = BillyD.Of(b5);
            void ChainHops(int count)
            {
                for (int h = 0; h < count; h++)
                {
                    sim5.Apply(b5, Order.MoveFacing(b5.Position + new Vector2(1000f, 0f), 0f, jump: true));
                    for (int t = 0; t < TestTime.Ticks(1.0); t++)
                    {
                        sim5.Step();
                        if (!d5.IsAirborne && t > 2) break;
                    }
                }
            }

            ChainHops(12);
            Assert.AreEqual(450f, b5.CurrentMoveSpeed, 0.5f, "Revolver bhop must cap at 450 MS.");

            // LuckyCoin (+30 MS) must still stay capped at 450 MS during revolver bhop.
            Assert.IsTrue(sim5.UnlockTalent(b5, BillyTalents.LuckyCoin));
            ChainHops(4);
            Assert.AreEqual(450f, b5.CurrentMoveSpeed, 0.5f, "Revolver bhop with LuckyCoin must still cap at 450 MS.");

            // Switch to knife: bhop caps at 650 MS.
            Assert.IsTrue(sim5.Apply(b5, Order.WeaponSwitch(2)));
            Assert.IsTrue(d5.KnifeEquipped);
            ChainHops(15);
            Assert.AreEqual(650f, b5.CurrentMoveSpeed, 0.5f, "Knife bhop must cap at 650 MS.");

            // Holstering knife clamps bhop bonus back down to 450 MS.
            Assert.IsTrue(sim5.Apply(b5, Order.WeaponSwitch(1)));
            Assert.IsFalse(d5.KnifeEquipped);
            Assert.LessOrEqual(b5.CurrentMoveSpeed, 450.5f, "Returning to revolver must clamp bhop speed to <= 450 MS.");
        }

        [TestCaseSource(nameof(BillyRootEffects))]
        public void BillyVfx_ClosureHasZeroMissingTexturesAndZeroUnreadFields_AndStepsFinitely(string effectPath)
        {
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(effectPath);

            var def = VfxClosureAuditHelper.GetDefinition(effectPath);
            var sys = new ParticleSystem(def, seed: 42);
            sys.SetControlPointPosition(0, new System.Numerics.Vector3(0f, 0f, 100f));
            sys.SetControlPointPosition(1, new System.Numerics.Vector3(3000f, 0f, 0f));
            sys.SetControlPointPosition(2, new System.Numerics.Vector3(600f, 0f, 100f));
            sys.SetControlPointPosition(3, new System.Numerics.Vector3(250f, 0f, 100f));
            sys.SetControlPointPosition(4, new System.Numerics.Vector3(255f, 90f, 60f));
            sys.SetControlPointPosition(5, new System.Numerics.Vector3(0.5f, 200f, 200f));
            sys.SetControlPointPosition(6, new System.Numerics.Vector3(1f, 0f, 0f));
            sys.SetControlPointPosition(7, new System.Numerics.Vector3(0f, 1f, 0f));
            for (int step = 0; step < 30; step++)
            {
                sys.Step(1f / 30f);
                VfxClosureAuditHelper.CheckFinite(sys);
            }
        }
    }
}
