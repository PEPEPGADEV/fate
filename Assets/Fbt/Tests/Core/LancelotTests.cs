using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed partial class LancelotTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit Spawn(Simulation sim, int team, float x, string loadout = Loadouts.Lancelot) =>
            sim.Spawn(team, new Vector2(x, 0f), 20000f, 325f, loadout);

        static MapNavGrid Street(params MapPropDef[] props)
        {
            const int n = 64;
            const float cell = 64f;
            var flags = new byte[n * n];
            var zones = new byte[n * n];
            for (int i = 0; i < flags.Length; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(n, n, cell, -2048f, -2048f, n, n, cell, flags, zones, new float[n * n]);
            if (props.Length > 0) nav.SetProps(props);
            return nav;
        }

        static MapPropDef Prop(ushort id, MapPropKind kind, float x) =>
            new MapPropDef(id, kind, new Vector2(x, 200f), 0f, 0f, 40f, 40f, 40f, 100f);

        static bool Press(Simulation sim, Unit unit, int slot, Vector2 at) => sim.Apply(unit, Order.Cast(Loadouts.Slots(unit.Loadout)[slot], at));

        const int Q = 0, W = 1, E = 2, D = 3, R = 5;

        static Unit WithTrophy(Simulation sim, Unit owner, float x = 0f)
        {
            var lancelot = Spawn(sim, 0, x);
            LancelotD.Of(lancelot).TakeTrophy(lancelot, owner);
            return lancelot;
        }

        [Test]
        public void Intercept_StopsRealDash_GivesTrophyOfItsOwner_AndAnEmptyPressLeavesHimOpen()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 400f);
            Assert.IsTrue(Press(sim, enemy, E, me.Position));
            SimTest.StepSeconds(sim, LancelotE.Of(enemy).CastTime + 0.05f);
            float hp = me.Health;
            Assert.IsTrue(Press(sim, me, W, enemy.Position));
            SimTest.StepSeconds(sim, LancelotW.Of(me).StanceDuration);

            var d = LancelotD.Of(me);
            Assert.AreEqual(LancelotWeapon.Trophy, d.Weapon);
            Assert.AreEqual(enemy.Id, d.TrophyOwnerId);
            Assert.AreEqual(Loadouts.Lancelot, d.TrophyLoadout);
            Assert.AreEqual(hp, me.Health, 0.01f, "A caught attack deals no damage.");
            Assert.IsNull(enemy.Dash);
            Assert.LessOrEqual(me.Abilities[1].CooldownRemaining, LancelotW.Of(me).SuccessCooldown);
            SimTest.RoundTrip(sim);

            var empty = new Simulation();
            var alone = Spawn(empty, 0, 0f);
            Assert.IsTrue(Press(empty, alone, W, new Vector2(100f, 0f)));
            SimTest.StepSeconds(empty, LancelotW.Of(alone).StanceDuration + 0.05f);
            Assert.IsTrue(LancelotW.Of(alone).IsExposed);
            Press(empty, alone, Q, new Vector2(100f, 0f));
            empty.Step();
            Assert.IsNull(alone.Casting, "He cannot act while open.");
            SimTest.RoundTrip(empty);
            SimTest.StepSeconds(empty, LancelotW.Of(alone).WhiffDuration + 0.05f);
            Assert.IsFalse(LancelotW.Of(alone).IsExposed);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(alone).Weapon);
        }

        [Test]
        public void Intercept_ThrownItemGivesNoWeapon_WhateverItsOwnerDoes()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 500f);
            Assert.IsTrue(Press(sim, enemy, E, new Vector2(1200f, 0f)));
            SimTest.StepSeconds(sim, LancelotE.Of(enemy).CastTime + 0.02f);
            Assert.IsNotNull(enemy.Dash);
            Assert.IsTrue(Press(sim, me, W, enemy.Position));
            sim.Step();
            sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1500f, 600f, 1f, ProjectileParams.Linear(radius: 40f, level: 1),
                origin: new Vector2(150f, 0f), sourceItem: ItemId.PigBrick);
            float hp = me.Health;
            SimTest.StepSeconds(sim, 0.15f);
            Assert.AreEqual(0, sim.Projectiles.Count, "The stance stops the item.");
            Assert.AreEqual(hp, me.Health, 0.01f);
            Assert.IsNotNull(enemy.Dash, "The owner is still dashing.");
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
        }

        [Test]
        public void Intercept_HigherLevelProjectilePierces()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            var enemy = Spawn(sim, 1, 500f);
            LancelotD.Of(enemy).TakeTrophy(enemy, me);
            Assert.IsTrue(Press(sim, enemy, R, me.Position));
            SimTest.StepSeconds(sim, LancelotR.Of(enemy).CastTime + 0.05f);
            float hp = me.Health;
            Assert.IsTrue(Press(sim, me, W, enemy.Position));
            SimTest.StepSeconds(sim, LancelotW.Of(me).StanceDuration);
            Assert.Less(me.Health, hp);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
        }

        [Test]
        public void EveryHeroGivesAMove_AndTheMoveCanBeCast()
        {
            foreach (var loadout in Loadouts.SandboxHeroes)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 1500f, loadout);
                var me = WithTrophy(sim, enemy);
                var form = sim.ActiveForm(me, 0);
                Assert.IsInstanceOf<LancelotTechnique>(form, loadout);
                Assert.IsTrue(Press(sim, me, Q, new Vector2(300f, 0f)), loadout);
                SimTest.StepSeconds(sim, form.CastTime + 0.1f);
                Assert.IsTrue(LancelotD.Of(me).IsSpent(LancelotButton.Hit), loadout);
            }
        }

        [Test]
        public void Palm_WallAddsDamageAndStun()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = sim.Spawn(1, new Vector2(1880f, 0f), 20000f, 325f, Loadouts.LiShuwen);
            var me = WithTrophy(sim, enemy, 1600f);
            var palm = me.FindAbility<LancelotPalm>();
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, palm.CastTime + 0.12f);
            float palmDamage = hp - enemy.Health;
            Assert.Greater(palmDamage, 0f);
            SimTest.StepSeconds(sim, palm.KnockbackDuration);
            Assert.Greater(hp - enemy.Health, palmDamage + 1f);
            Assert.IsTrue(enemy.IsStunned);
        }

        [Test]
        public void Drag_CarriesTheEnemy_KeepsTheWeaponUntilTheEnd_AndABreakLetsGo()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 180f, Loadouts.Ricardo);
            var me = WithTrophy(sim, enemy);
            var drag = me.FindAbility<LancelotDrag>();
            SimTest.StepSeconds(sim, LancelotD.Of(me).WeaponDuration - drag.CastTime - 0.1f);
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, drag.CastTime + drag.DragDuration * 0.5f);
            Assert.IsTrue(drag.IsDragging);
            Assert.IsTrue(enemy.IsStunned);
            Assert.AreEqual(LancelotWeapon.Trophy, LancelotD.Of(me).Weapon, "Its time ran out during the grab.");
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, drag.DragDuration * 0.5f + 0.1f);
            Assert.IsFalse(drag.IsDragging);
            Assert.AreEqual(drag.DragDistance, me.Position.X, 30f);
            Assert.Greater(enemy.Position.X, me.Position.X);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);

            var broken = new Simulation { Nav = Street() };
            enemy = Spawn(broken, 1, 180f, Loadouts.Ricardo);
            me = WithTrophy(broken, enemy);
            drag = me.FindAbility<LancelotDrag>();
            Assert.IsTrue(Press(broken, me, Q, enemy.Position));
            SimTest.StepSeconds(broken, drag.CastTime + 0.1f);
            broken.ApplyModifier<StunModifier>(me, enemy, 1f);
            broken.Step();
            Assert.IsFalse(drag.IsDragging);
            SimTest.StepSeconds(broken, drag.HitInterval + 0.1f);
            Assert.IsFalse(enemy.IsStunned);
        }

        [Test]
        public void Rift_RipsOpenLater_OncePerMark()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 300f, Loadouts.Bruno);
            var me = WithTrophy(sim, enemy);
            var rift = me.FindAbility<LancelotRift>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, rift.CastTime + rift.Distance / rift.Speed + 0.1f);
            Assert.Greater(me.Position.X, enemy.Position.X);
            var mark = enemy.FindModifier<LancelotRiftModifier>();
            Assert.AreEqual(rift.RipCount, mark.RipsLeft);
            SimTest.RoundTrip(sim);
            int hits = 0;
            float hp = enemy.Health;
            for (int i = 0; i < 120; i++)
            {
                sim.Step();
                if (enemy.Health < hp - 1f) hits++;
                hp = enemy.Health;
            }
            Assert.AreEqual(rift.RipCount, hits);
            Assert.IsNull(enemy.FindModifier<LancelotRiftModifier>());
        }

        [Test]
        public void Rift_SecondDashLosesNoRips()
        {
            float Damage(int dashes)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 300f, Loadouts.Bruno);
                var me = Spawn(sim, 0, 0f);
                for (int i = 0; i < dashes; i++)
                {
                    LancelotD.Of(me).DropAll();
                    LancelotD.Of(me).TakeTrophy(me, enemy);
                    Assert.IsTrue(Press(sim, me, Q, enemy.Position));
                    SimTest.StepSeconds(sim, 0.7f);
                }
                SimTest.StepSeconds(sim, 2f);
                return 20000f - enemy.Health;
            }
            Assert.AreEqual(2f, Damage(2) / Damage(1), 0.02f);
        }

        [Test]
        public void Page_TakesExactlyOneSkill()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 200f, Loadouts.Rohan);
            var me = WithTrophy(sim, enemy);
            var move = me.FindAbility<LancelotPage>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, move.CastTime + 0.05f);
            var page = enemy.FindModifier<LancelotTornPageModifier>();
            Assert.GreaterOrEqual(page.AbilityIndex, 0);
            SimTest.RoundTrip(sim);
            foreach (var ability in enemy.Abilities) ability.CooldownRemaining = 0f;
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(page.AbilityIndex, me.Position)));
            SimTest.StepSeconds(sim, move.DisableDuration + 0.1f);
            Assert.IsNull(enemy.FindModifier<LancelotTornPageModifier>());
        }

        [Test]
        public void Touch_SecondPressBlowsTheBomb_EvenWithoutTheWeapon()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 200f, Loadouts.Kira);
            var me = WithTrophy(sim, enemy);
            var touch = me.FindAbility<LancelotTouch>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, touch.CastTime + 0.05f);
            Assert.IsNotNull(LancelotTouch.BombOf(me));
            SimTest.RoundTrip(sim);
            LancelotD.Of(me).Drop();
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
            float hp = enemy.Health;
            SimTest.StepSeconds(sim, 1f);
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, 0.05f);
            Assert.Less(enemy.Health, hp);
            Assert.IsNull(LancelotTouch.BombOf(me));
            Assert.IsInstanceOf<LancelotQ>(sim.ActiveForm(me, 0));
        }
        [Test]
        public void Shadow_SecondPressBringsHimOutOfIt_AndCutsAround()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 700f, Loadouts.Ikki);
            var me = WithTrophy(sim, enemy);
            var move = me.FindAbility<LancelotShadow>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, move.CastTime + 0.1f);
            SimTest.RoundTrip(sim);
            Assert.Greater(move.ShadowPosition.X, 60f);
            Assert.AreEqual(0f, me.Position.X, 1f, "Only the shadow runs.");
            LancelotD.Of(me).Drop();
            SimTest.StepSeconds(sim, 0.6f);
            float hp = enemy.Health;
            Assert.AreEqual(20000f, hp, 1f);
            Assert.IsTrue(Press(sim, me, Q, new Vector2(-500f, 0f)));
            SimTest.StepSeconds(sim, move.CastTimeFor(me) + 0.05f);
            Assert.Greater(me.Position.X, 550f);
            Assert.Less(enemy.Health, hp);
            Assert.IsInstanceOf<LancelotQ>(sim.ActiveForm(me, 0));
        }

        [Test]
        public void Shadow_FadesWhenNobodyPresses()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 700f, Loadouts.Ikki);
            var me = WithTrophy(sim, enemy);
            var move = me.FindAbility<LancelotShadow>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, move.CastTime + move.Window + 0.1f);
            Assert.IsFalse(move.AwaitsSecondPress(me));
            Press(sim, me, Q, enemy.Position);
            SimTest.StepSeconds(sim, 0.5f);
            Assert.AreEqual(0f, me.Position.X, 1f);
        }

        [Test]
        public void Ambush_ComesOutBehind_AndCutsBackThrough()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 300f, Loadouts.Okada);
            var me = WithTrophy(sim, enemy);
            var move = me.FindAbility<LancelotAmbush>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, move.CastTime + 0.03f);
            Assert.Greater(me.Position.X, 350f);
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 0.4f);
            Assert.Less(enemy.Health, 20000f);
            Assert.Less(me.Position.X, 200f, "He ends in front of the enemy again.");
        }

        [Test]
        public void Web_SeventeenCutsAtTheTouch_AndAStunBreaksIt()
        {
            float? one = null;
            int Cuts(bool stunned)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 400f, Loadouts.TohnoShiki);
                var me = WithTrophy(sim, enemy);
                var move = me.FindAbility<LancelotWeb>();
                Assert.IsTrue(Press(sim, me, Q, enemy.Position));
                int cuts = 0;
                float hp = enemy.Health;
                for (int i = 0; i < 90; i++)
                {
                    sim.Step();
                    if (enemy.Health < hp - 0.5f) cuts += (int)System.Math.Round((hp - enemy.Health) / (one ??= hp - enemy.Health));
                    hp = enemy.Health;
                    if (move.HitsDone == 5)
                    {
                        SimTest.RoundTrip(sim);
                        if (stunned) sim.ApplyModifier<StunModifier>(me, enemy, 0.3f);
                    }
                }
                Assert.IsFalse(move.IsRunning);
                return cuts;
            }
            Assert.AreEqual(17, Cuts(false));
            Assert.Less(Cuts(true), 8);
        }

        [Test]
        public void Pass_ReturnsOnTheSecondPress_AndTheBeatHitsHarder()
        {
            float Return(float wait)
            {
                var sim = new Simulation { Nav = Street() };
                var enemy = Spawn(sim, 1, 250f, Loadouts.Valencina);
                var me = WithTrophy(sim, enemy);
                var move = me.FindAbility<LancelotPass>();
                Assert.IsTrue(Press(sim, me, Q, enemy.Position));
                SimTest.StepSeconds(sim, move.CastTime + 0.05f);
                for (int i = 0; i < 60 && me.Dash != null; i++) sim.Step();
                Assert.Greater(me.Position.X, 400f);
                float hp = enemy.Health;
                Assert.Less(hp, 20000f);
                SimTest.StepSeconds(sim, wait);
                SimTest.RoundTrip(sim);
                Assert.IsTrue(Press(sim, me, Q, new Vector2(900f, 0f)));
                SimTest.StepSeconds(sim, 0.05f);
                SimTest.RoundTrip(sim);
                SimTest.StepSeconds(sim, 0.35f);
                Assert.Less(me.Position.X, 100f);
                return hp - enemy.Health;
            }
            var data = LancelotPass.FromData();
            float early = Return(0.05f), beat = Return(data.BeatStart + data.BeatLength * 0.5f);
            Assert.AreEqual((data.ReturnMultiplier + data.BeatBonus) / data.ReturnMultiplier, beat / early, 0.02f);
        }

        [Test]
        public void Triple_ThreeCuts_LastOneThrowsUp()
        {
            var sim = new Simulation { Nav = Street() };
            var enemy = Spawn(sim, 1, 200f, Loadouts.LeiHeng);
            var me = WithTrophy(sim, enemy);
            var move = me.FindAbility<LancelotTriple>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            int hits = 0;
            float hp = enemy.Health, height = 0f;
            for (int i = 0; i < 90; i++)
            {
                sim.Step();
                if (enemy.Health < hp - 1f) hits++;
                hp = enemy.Health;
                height = System.Math.Max(height, enemy.Knockback?.CurrentHeight ?? 0f);
                if (move.HitsDone == 1) SimTest.RoundTrip(sim);
            }
            Assert.AreEqual(3, hits);
            Assert.Greater(height, 100f);
            Assert.Greater(me.Position.X, 60f, "He steps forward between the cuts.");
            Assert.Less(me.Position.X, enemy.Position.X);
        }
        [Test]
        public void Weapon_EachButtonOnce_WithAPause_ThenGone_AndFullCircleShortensD()
        {
            var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.Bench, 0f)) };
            var me = Spawn(sim, 0, 0f);
            Assert.IsTrue(Press(sim, me, D, new Vector2(0f, 200f)));
            SimTest.StepSeconds(sim, LancelotD.Of(me).CastTime + 0.05f);
            var d = LancelotD.Of(me);
            Assert.AreEqual(LancelotWeapon.Club, d.Weapon);
            Assert.IsFalse(sim.IsMapPropAvailable(0));
            Assert.AreEqual(new LancelotProp(0, MapPropKind.Bench, false), d.Prop);
            SimTest.RoundTrip(sim);

            Assert.IsTrue(Press(sim, me, Q, new Vector2(300f, 0f)));
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 0.35f);
            Assert.IsTrue(d.IsSpent(LancelotButton.Hit));
            Assert.IsFalse(sim.ActiveForm(me, 0) is LancelotQ, "A spent club button stays a club button.");
            Press(sim, me, Q, new Vector2(300f, 0f));
            Assert.IsNull(me.Casting, "The same button works once.");
            SimTest.StepSeconds(sim, d.ButtonGap);
            Assert.IsTrue(Press(sim, me, E, new Vector2(300f, 0f)));
            SimTest.StepSeconds(sim, 1f);
            Assert.IsTrue(d.IsSpent(LancelotButton.Move));
            Assert.Greater(me.Abilities[2].CooldownRemaining, 0f, "One E locks the bare-handed E.");

            float before = me.Abilities[3].CooldownRemaining;
            float full = LancelotR.Of(me).DamageMultiplier + 2f * LancelotR.Of(me).UsedButtonBonus;
            Assert.AreEqual(full, LancelotR.Of(me).MultiplierFor(me), 1e-4f);
            Assert.IsTrue(Press(sim, me, R, new Vector2(900f, 0f)));
            SimTest.StepSeconds(sim, LancelotR.Of(me).CastTimeFor(me) + 0.05f);
            Assert.AreEqual(LancelotWeapon.None, d.Weapon);
            Assert.IsTrue(d.Prop.IsNone);
            Assert.AreEqual(MapPropKind.Bench, LancelotR.Of(me).FlyingProp.Kind);
            Assert.Less(me.Abilities[3].CooldownRemaining, before - d.FullCircleRefund + 0.01f);
            SimTest.RoundTrip(sim);
        }

        [Test]
        public void Vault_StrikesWhereTheHeadOfThePropComesDown()
        {
            float Lost(float enemyX, out float landed)
            {
                var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.StreetLamp, 0f)) };
                var me = Spawn(sim, 0, 0f);
                Assert.IsTrue(Press(sim, me, D, new Vector2(0f, 200f)));
                SimTest.StepSeconds(sim, LancelotD.Of(me).CastTime + 0.05f);
                var enemy = Spawn(sim, 1, enemyX);
                float hp = enemy.Health;
                Assert.IsTrue(Press(sim, me, E, new Vector2(600f, 0f)));
                SimTest.StepSeconds(sim, 1f);
                landed = me.Position.X;
                return hp - enemy.Health;
            }

            Assert.Greater(Lost(600f, out float x), 0f, "The aimed point is struck.");
            Assert.AreEqual(600f, x + LancelotClubVaultReach(), 5f);
            Assert.AreEqual(0f, Lost(x - 150f, out _), "Nothing falls on what is behind him.");

            float LancelotClubVaultReach()
            {
                var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.StreetLamp, 0f)) };
                var me = Spawn(sim, 0, 0f);
                Press(sim, me, D, new Vector2(0f, 200f));
                SimTest.StepSeconds(sim, LancelotD.Of(me).CastTime + 0.05f);
                return LancelotClubVault.SlamReachFor(me);
            }
        }

        [Test]
        public void ClubSweep_StepsUpToTheEnemy_AndNeverThrough()
        {
            float Travel(float enemyX, out bool hit)
            {
                var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.Bench, 0f)) };
                var me = Spawn(sim, 0, 0f);
                var enemy = Spawn(sim, 1, enemyX);
                Assert.IsTrue(Press(sim, me, D, new Vector2(0f, 200f)));
                SimTest.StepSeconds(sim, LancelotD.Of(me).CastTime + 0.05f);
                float hp = enemy.Health;
                // The cursor is closer than the step: the blow still goes forward.
                Assert.IsTrue(Press(sim, me, Q, new Vector2(40f, 0f)));
                var sweep = sim.ActiveForm(me, 0);
                SimTest.StepSeconds(sim, sweep.CastTime - 0.05f);
                SimTest.RoundTrip(sim);
                SimTest.StepSeconds(sim, 0.1f);
                hit = enemy.Health < hp;
                return me.Position.X;
            }
            var data = LancelotClubSweep.FromData();
            float reach = LancelotD.FromData().StatsOf(MapPropKind.Bench).Reach;
            Assert.AreEqual(data.StepDistance, Travel(data.StepDistance + reach, out bool far), 1f);
            Assert.IsTrue(far, "The step adds to the reach.");
            Assert.Less(Travel(100f, out bool near), 100f);
            Assert.IsTrue(near);
        }

        [Test]
        public void FullCircleThrow_TurnsTwice_KeepsTheTotal_AndACancelledCastGivesNoExtraTurns()
        {
            var sim = new Simulation();
            var owner = Spawn(sim, 1, 1500f, Loadouts.Proto);
            var enemy = Spawn(sim, 1, 120f, Loadouts.Proto);
            var me = WithTrophy(sim, owner);
            var d = LancelotD.Of(me);
            var r = LancelotR.Of(me);
            d.Spend(LancelotButton.Hit);
            d.Spend(LancelotButton.Move);
            SimTest.StepSeconds(sim, d.ButtonGap + 0.02f);
            float total = r.MultiplierFor(me);

            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, R, enemy.Position));
            SimTest.StepSeconds(sim, r.FirstSpinTime + 0.03f);
            float turn = hp - enemy.Health;
            Assert.Greater(turn, 0f);
            Assert.AreEqual(1, d.SpinsDone);
            SimTest.RoundTrip(sim);
            sim.CancelCast(me, startCooldown: false);
            Assert.AreEqual(LancelotWeapon.Trophy, d.Weapon, "An interrupted throw keeps the weapon.");

            Assert.IsTrue(Press(sim, me, R, enemy.Position));
            SimTest.StepSeconds(sim, r.FirstSpinTime + 0.03f);
            Assert.AreEqual(turn, hp - enemy.Health, 0.01f, "The first turn is given once.");
            SimTest.StepSeconds(sim, r.CastTimeFor(me));
            Assert.AreEqual(LancelotWeapon.None, d.Weapon);
            Assert.AreEqual(owner.Id, r.FlyingTrophyOwnerId);
            SimTest.RoundTrip(sim);
            Assert.AreEqual(total - LancelotR.SpinCount * r.SpinMultiplier, r.FlyingMultiplier, 1e-4f);
            Assert.AreEqual(turn / r.SpinMultiplier * total, hp - enemy.Health, 1f, "Turns and throw add up to the promised damage.");
        }

        [Test]
        public void Weapon_BurnsOut_AndNeverOutlivesDeathOrRound()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 1500f, Loadouts.Zenitsu);
            var me = WithTrophy(sim, enemy);
            SimTest.StepSeconds(sim, LancelotD.Of(me).WeaponDuration + 0.05f);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);

            LancelotD.Of(me).TakeTrophy(me, enemy);
            sim.ApplyDamage(enemy, me, me.Health * 10f);
            Assert.IsFalse(me.IsAlive);
            Assert.AreEqual(LancelotWeapon.None, LancelotD.Of(me).Weapon);
        }

        [Test]
        public void TwoHeroesCannotTakeOneProp()
        {
            var sim = new Simulation { Nav = Street(Prop(0, MapPropKind.TrashBin, 0f)) };
            var a = Spawn(sim, 0, -150f);
            var b = Spawn(sim, 1, 150f);
            Assert.IsTrue(Press(sim, a, D, new Vector2(0f, 200f)));
            Assert.IsTrue(Press(sim, b, D, new Vector2(0f, 200f)));
            SimTest.StepSeconds(sim, LancelotD.Of(a).CastTime + 0.05f);
            var da = LancelotD.Of(a);
            var db = LancelotD.Of(b);
            Assert.AreNotEqual(da.Weapon, db.Weapon);
            var (holder, loser) = da.Weapon == LancelotWeapon.Club ? (da, db) : (db, da);
            Assert.IsTrue(holder.IsLight);
            Assert.IsFalse(holder.CanUse(LancelotButton.Move), "A small prop has no vault.");
            Assert.AreEqual(0f, loser.CooldownRemaining, 1e-3f, "Nothing taken, nothing spent.");
        }

        [Test]
        public void Throw_FliesStraight_WhenTheTrophyOwnerIsDead()
        {
            var sim = new Simulation();
            var owner = Spawn(sim, 1, -600f, Loadouts.MetalBat);
            var other = Spawn(sim, 1, 600f, Loadouts.Proto);
            var me = WithTrophy(sim, owner);
            sim.ApplyDamage(me, owner, owner.Health * 10f);
            float hp = other.Health;
            Assert.IsTrue(Press(sim, me, R, other.Position));
            SimTest.StepSeconds(sim, 1f);
            Assert.Less(other.Health, hp);
        }

        [Test]
        public void ThunderCharge_ReleasedEarly_GoesShorter()
        {
            float Travel(float hold)
            {
                var sim = new Simulation();
                var enemy = Spawn(sim, 1, -1500f, Loadouts.Zenitsu);
                var me = WithTrophy(sim, enemy);
                Assert.IsTrue(Press(sim, me, Q, new Vector2(1000f, 0f)));
                SimTest.StepSeconds(sim, hold);
                if (me.Casting != null) Assert.IsTrue(Press(sim, me, Q, new Vector2(1000f, 0f)));
                SimTest.RoundTrip(sim);
                SimTest.StepSeconds(sim, 0.6f);
                return me.Position.X;
            }
            float quick = Travel(0.1f);
            Assert.Greater(quick, 300f);
            Assert.Greater(Travel(1f), quick + 100f);
        }

        [Test]
        public void Harpoon_StaysInTheEnemyOrInTheGround_AndTheSecondPressFliesToIt()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 600f, Loadouts.Vespa);
            var me = WithTrophy(sim, enemy);
            var harpoon = me.FindAbility<LancelotHarpoon>();
            float hp = enemy.Health;
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, harpoon.CastTime + 0.08f);
            Assert.IsTrue(harpoon.IsFlying);
            SimTest.RoundTrip(sim);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(harpoon.IsStuck);
            Assert.AreEqual(enemy.Id, harpoon.StuckUnitId);
            float first = hp - enemy.Health;
            Assert.Greater(first, 0f);
            enemy.SnapPosition(new Vector2(700f, 0f), sim.Tick);
            sim.Step();
            Assert.AreEqual(700f, harpoon.StuckPoint.X, 1f, "It moves with the one who carries it.");
            SimTest.RoundTrip(sim);
            Assert.IsTrue(Press(sim, me, Q, new Vector2(-500f, 0f)));
            SimTest.StepSeconds(sim, 0.4f);
            Assert.Greater(me.Position.X, 500f);
            Assert.AreEqual(first * harpoon.FlyMultiplier / harpoon.DamageMultiplier, hp - enemy.Health - first, 1f);
            Assert.IsFalse(harpoon.AwaitsSecondPress(me));

            var empty = new Simulation();
            var alone = WithTrophy(empty, Spawn(empty, 1, -3000f, Loadouts.Vespa));
            harpoon = alone.FindAbility<LancelotHarpoon>();
            Assert.IsTrue(Press(empty, alone, Q, new Vector2(300f, 0f)));
            SimTest.StepSeconds(empty, harpoon.CastTime + harpoon.Distance / harpoon.Speed + 0.1f);
            Assert.AreEqual(-1, harpoon.StuckUnitId);
            Assert.AreEqual(harpoon.Distance, harpoon.StuckPoint.X, 60f);
            Assert.IsTrue(Press(empty, alone, Q, Vector2.Zero));
            SimTest.StepSeconds(empty, 0.6f);
            Assert.AreEqual(harpoon.StuckPoint.X, alone.Position.X, 1f);
        }

        [Test]
        public void Wire_KeepsTheEnemyFromLeaving_AndTheSecondPressYanksThem()
        {
            var sim = new Simulation();
            var enemy = Spawn(sim, 1, 600f, Loadouts.Hei);
            var me = WithTrophy(sim, enemy);
            var wire = me.FindAbility<LancelotWire>();
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, wire.CastTime + 0.3f);
            Assert.IsNotNull(LancelotWire.HoldOf(me));
            float hp = enemy.Health;
            float held = enemy.Position.X;
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(2000f, 0f))));
            SimTest.StepSeconds(sim, 0.5f);
            Assert.AreEqual(held, enemy.Position.X, 2f);
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, 0.3f);
            Assert.Less(enemy.Position.X, held - 50f, "They may come closer.");
            SimTest.RoundTrip(sim);
            Assert.IsTrue(Press(sim, me, Q, enemy.Position));
            SimTest.StepSeconds(sim, 0.3f);
            Assert.Less(enemy.Health, hp);
            Assert.Less(Vector2.Distance(me.Position, enemy.Position), wire.PullStopDistance + 80f, "They walk on after the pull.");
            Assert.IsNull(LancelotWire.HoldOf(me));
        }

        [Test]
        public void Ricochet_HitsTheSameEnemyOnlyFromBehind_AndOthersFromAnywhere()
        {
            (float first, float second) Shoot(float aim, bool withOther)
            {
                var sim = new Simulation();
                var enemy = Spawn(sim, 1, 500f, Loadouts.Billy);
                var other = withOther ? sim.Spawn(1, new Vector2(500f, 300f), 20000f, 325f, Loadouts.Billy) : null;
                var me = WithTrophy(sim, enemy);
                var shot = me.FindAbility<LancelotRicochet>();
                float hp = enemy.Health, otherHp = other?.Health ?? 0f;
                Assert.IsTrue(Press(sim, me, Q, new Vector2(aim, 0f)));
                SimTest.StepSeconds(sim, shot.CastTime + 0.13f);
                SimTest.RoundTrip(sim);
                SimTest.StepSeconds(sim, 0.4f);
                return (hp - enemy.Health, otherHp - (other?.Health ?? 0f));
            }
            var data = LancelotRicochet.FromData();
            float once = Shoot(510f, false).first;
            Assert.Greater(once, 0f);
            Assert.AreEqual(once * (1f + data.RicochetMultiplier / data.DamageMultiplier), Shoot(750f, false).first, 1f);
            var (first, second) = Shoot(510f, true);
            Assert.AreEqual(once, first, 1f);
            Assert.Greater(second, 0f);
        }

        [Test]
        public void Relic_OnlyShowsTheHorse()
        {
            var sim = new Simulation();
            var me = Spawn(sim, 0, 0f);
            Assert.IsTrue(sim.GiveHeroRelic(me));
            int slot = me.FindItemSlot(ItemId.LancelotRelic);
            Assert.GreaterOrEqual(slot, 0);
            Assert.IsTrue(sim.Apply(me, Order.UseItem(slot)));
            Assert.IsFalse(sim.Apply(me, Order.UseItem(slot)), "It has a cooldown.");
            Assert.IsTrue(me.HasItem(ItemId.LancelotRelic), "It is not consumed.");
            Assert.AreEqual(0, me.Modifiers.Count);
            SimTest.RoundTrip(sim);
        }
    }
}
