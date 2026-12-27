using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class MasterAbilitiesTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => MasterSealsTests.LoadAllMasterAndHeroData();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        void ClearCooldowns()
        {
            sim.Wtf = true;
            sim.Wtf = false;
        }

        (Unit hero, Unit master) SpawnPair(string heroLoadout, string masterLoadout, int team = 0, float x = 0f, float y = 0f)
        {
            var hero = sim.Spawn(team, new Vector2(x, y), 2000f, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        [Test]
        public void KiritsuguF_Level6Bullet_StrongDispelsBuffs_StunsSilencesBreaksAndRevokesSealsOnly()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, enemyMaster) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 500f);
            hero.BaseIntelligence = 50f;
            IkkiD.Of(hero).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f; // Test passive break explicitly after hit.

            // Give enemy E Seal RecoveryStats (unpurgable) + CombatBoost (purgable) + IlyasvielBlessing (purgable).
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(2, Vector2.Zero).WithMaster()));
            sim.ApplyModifier<CombatBoostModifier>(enemy, enemy, 20f);
            sim.ApplyModifier<IlyasvielBlessingModifier>(enemy, enemyMaster, 20f);
            Assert.IsNotNull(RecoveryStatsModifier.Of(enemy));

            // Launch an opposing LVL 5 projectile toward Kiritsugu to verify LVL 6 clash superiority.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, enemy.Position).WithMaster()));
            Run(KiritsuguShot.Of(kiri).CastTime);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(6, sim.Projectiles[0].Params.Level);
            Assert.AreEqual(1620f, sim.Projectiles[0].Speed, 0.1f, "Kiritsugu bullet speed buffed +35%");
            Assert.AreEqual(1380f, sim.Projectiles[0].Distance, 0.1f, "Kiritsugu bullet range buffed +15%");

            sim.LaunchProjectile(enemy, enemy.Abilities[0], -Vector2.UnitX, 1200f, 800f, 1f,
                ProjectileParams.Linear(64f, level: 5, destroyOnHit: true), origin: enemy.Position);

            Run(0.6);
            Assert.IsNull(CombatBoostModifier.Of(enemy), "CombatBoost strong-dispelled before damage");
            Assert.IsNull(IlyasvielBlessingModifier.Of(enemy), "IlyasvielBlessing strong-dispelled");
            Assert.IsNotNull(RecoveryStatsModifier.Of(enemy), "E Seal RecoveryStats is unpurgable");

            float expectedMag = 50f * 3f * (1f - enemy.MagicResistance);
            Assert.AreEqual(2000f - expectedMag, enemy.Health, 0.05f);
            Assert.IsTrue(enemy.IsStunned);
            Assert.IsTrue(enemy.IsSilenced);
            Assert.IsTrue(enemy.ArePassivesDisabled);
            Assert.Less(enemy.CurrentMoveSpeed, 5f, "-99% move speed slow");
            Assert.IsTrue(enemy.AreSealsRevoked, "Common seals revoked");
            Assert.IsFalse(enemy.AreMasterAbilitiesRevoked, "Origin Bullet revoke leaves Master F available");

            // Enemy cannot cast W Seal while revoked, and empowered dispel on self cannot purge Revoke/Bullet debuff.
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(1, Vector2.Zero).WithMaster()));
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(KiritsuguBulletModifier.Of(enemy), "Origin Bullet debuff is unpurgable");
            Assert.IsNotNull(RevokeModifier.Of(enemy), "RevokeModifier is unpurgable");

            // Passive break suppresses Ikki D capture.
            IkkiD.Of(enemy).Radius = 750f;
            var testProj = sim.LaunchProjectile(hero, hero.Abilities[2], Vector2.UnitX, 1000f, 600f, 1f);
            sim.Step();
            Assert.AreEqual(1f, testProj.Clock.Scale, 1e-4f, "Broken Ikki D must not slow projectiles");
        }

        [Test]
        public void KiritsuguF_Upgraded_PiercesSealD_Deals25PctMaxHpPure_StunsAndExtendsRevoke()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 450f);
            hero.BaseIntelligence = 40f;
            kiri.MasterUpgraded = true;
            IkkiD.Of(enemy).Radius = 0f;

            // Enemy pops Seal D (ProtectionModifier) right before bullet arrives.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, enemy.Position).WithMaster()));
            Run(KiritsuguShot.Of(kiri).CastTime);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, Vector2.Zero).WithMaster()));
            Assert.IsTrue(enemy.IsProtected);

            Run(0.6);
            Assert.IsFalse(enemy.IsProtected, "Upgraded bullet pierced and dispelled Seal D");
            float expected = 40f * 3f * (1f - enemy.MagicResistance) + 2000f * 0.25f;
            Assert.AreEqual(2000f - expected, enemy.Health, 0.05f);
            Assert.IsTrue(enemy.IsStunned, "Upgraded Origin Bullet also applies stun");
            Assert.Greater(RevokeModifier.Of(enemy).Remaining, 2.4f);
        }

        [Test]
        public void KiritsuguF_UpgradedAmbush_BlinksBehindEnemyMaster_SlowsClockAndDownsEnemyMaster()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemyHero, enemyRin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 700f, y: 250f);
            kiri.MasterUpgraded = true;
            IkkiD.Of(enemyHero).Radius = 0f;

            // Manifest enemy Rin so she is Active within 1200 of hero and 600 of cursor.
            MasterCore.Activate(sim, enemyRin, 5f, new Vector2(600f, 0f));
            Simulation.Face(enemyRin, -Vector2.UnitX, instant: true);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, new Vector2(620f, 0f)).WithMaster()));
            var shot = KiritsuguShot.Of(kiri);
            Assert.IsTrue(shot.IsAmbush);
            Assert.AreEqual(600f + KiritsuguShot.AmbushBehind, kiri.Position.X, 0.1f, "Spawned 135 behind enemy Rin");
            Assert.AreEqual(0.1f, enemyRin.TimeScale, 1e-4f, "Enemy Master slowed to 0.1x during ambush cast");

            Run(shot.AmbushCastTime + 0.25);
            Assert.AreEqual(MasterState.Downed, enemyRin.MasterState, "100% MaxHP pure shot downed enemy Master");
            Assert.AreEqual(1f, enemyRin.BaseTimeScale, 1e-4f, "Ambush slow cleared after shot");
        }

        [Test]
        public void KiritsuguF_UpgradedAmbush_BypassesLenLastStandAndDownsLenImmediately()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemyHero, enemyLen) = SpawnPair(Loadouts.Ikki, Loadouts.Len, team: 1, x: 700f, y: 250f);
            kiri.MasterUpgraded = true;
            IkkiD.Of(enemyHero).Radius = 0f;

            MasterCore.Activate(sim, enemyLen, 5f, new Vector2(600f, 0f));
            Simulation.Face(enemyLen, -Vector2.UnitX, instant: true);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, new Vector2(620f, 0f)).WithMaster()));
            var shot = KiritsuguShot.Of(kiri);
            Assert.IsTrue(shot.IsAmbush);

            bool sawLastStand = false;
            int totalTicks = Ticks(shot.AmbushCastTime + 0.25);
            for (int i = 0; i < totalTicks; i++)
            {
                sim.Step();
                if (enemyLen.MasterState == MasterState.LenLastStand)
                    sawLastStand = true;
            }
            Assert.IsFalse(sawLastStand, "Kiritsugu ambush shot must bypass Len's Last Stand save");
            Assert.AreEqual(MasterState.Downed, enemyLen.MasterState, "Ambush shot must immediately down Len");
            Assert.AreEqual(1f, enemyLen.BaseTimeScale, 1e-4f, "Ambush slow cleared after shot");
        }

        [Test]
        public void Kiritsugu_EnemyHeroKill_Grants3000GoldOnlyWhenMasterUpgraded()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 500f);
            hero.Gold = 0;
            enemy.Gold = 0;

            // Unupgraded Kiritsugu does NOT grant +3000 kill bonus.
            Assert.IsFalse(kiri.MasterUpgraded);
            sim.ApplyDamage(hero, enemy, enemy.MaxHealth * 2f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(0, hero.Gold,
                "Unupgraded Master Kiritsugu must NOT grant +3000 gold on enemy hero kill.");

            // Upgraded Kiritsugu grants +3000 kill bonus.
            kiri.MasterUpgraded = true;
            var (enemyUp, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 550f);
            sim.ApplyDamage(hero, enemyUp, enemyUp.MaxHealth * 2f);
            Assert.IsFalse(enemyUp.IsAlive);
            Assert.AreEqual(KiritsuguShot.KillGoldBonus, hero.Gold,
                "Upgraded Master Kiritsugu must gain +3000 gold on killing an enemy hero.");

            // Non-Kiritsugu hero (even with upgraded Master) does not gain the bonus.
            var (hero2, rin2) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 0, x: 100f);
            rin2.MasterUpgraded = true;
            var (enemy2, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 600f);
            hero2.Gold = 0;
            sim.ApplyDamage(hero2, enemy2, enemy2.MaxHealth * 2f);
            Assert.AreEqual(0, hero2.Gold);
        }

        [Test]
        public void RinF_BoundedField_AllowsTeleportContainsWalkOutStopsLowDashAndLetsHighDashBreak()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            var (enemy, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 500f);
            var (teleporter, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 500f);
            var blinker = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(blinker, ItemId.BlinkDagger));
            hero.BaseIntelligence = 50f;
            IkkiD.Of(hero).Radius = 0f;
            IkkiD.Of(enemy).Radius = 0f;
            IkkiD.Of(teleporter).Radius = 0f;
            IkkiD.Of(blinker).Radius = 0f;

            var field = RinBoundedField.Of(rin);
            Assert.IsNotNull(field);
            Assert.AreEqual(2, field.EffectiveCombatLevel(rin));
            Assert.AreEqual(70f, field.EffectiveCooldown(rin), 1e-3f, "Base Rin F cooldown must be 70 s");
            Assert.AreEqual(675f, field.CastRange, 1e-3f, "Rin F cast range must be 675 (-25%)");
            Assert.AreEqual(360f, field.FieldRadius, 1e-3f, "Rin F radius must be 360 (-15%)");
            rin.MasterUpgraded = true;
            Assert.AreEqual(60f, field.EffectiveCooldown(rin), 1e-3f, "Upgraded Rin F cooldown must be 60 s");
            rin.MasterUpgraded = false;

            // Cast Rin F onto enemy (within 900 range) -> 0.45 s cast deploys 425-radius crystal cage.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, new Vector2(500f, 0f)).WithMaster()));
            Run(field.CastTime + 0.03);
            Assert.IsTrue(field.FieldActive, "Bounded Field must activate on cast completion");
            Assert.IsFalse(enemy.IsTeleportLocked, "Bounded Field must allow teleports and blinks");
            Assert.IsNotNull(RinFieldLockModifier.Of(enemy, rin));

            // Command Seal W teleport escapes the cage cleanly without being snapped back inside.
            Assert.IsTrue(sim.Apply(teleporter, Order.Cast(1, new Vector2(1200f, 0f)).WithMaster()), "Seal W must be usable inside Bounded Field");
            Run(0.10);
            Assert.Greater(Vector2.Distance(teleporter.Position, field.FieldCenter), field.FieldRadius + 50f, "Seal W must escape outside the cage");
            Assert.IsNull(RinFieldLockModifier.Of(teleporter, rin), "Lock modifier clears after teleporting out");

            // Blink Dagger escapes the cage cleanly too.
            Assert.IsTrue(sim.Apply(blinker, Order.UseItem(blinker.FindItemSlot(ItemId.BlinkDagger), new Vector2(1200f, 0f))), "Blink Dagger must be usable inside Bounded Field");
            Run(0.10);
            Assert.Greater(Vector2.Distance(blinker.Position, field.FieldCenter), field.FieldRadius + 50f, "Blink Dagger must escape outside the cage");
            Assert.IsNull(RinFieldLockModifier.Of(blinker, rin), "Lock modifier clears after blinking out");

            // Walking outward past the rim stays contained inside FieldRadius.
            sim.Apply(enemy, Order.Move(new Vector2(1200f, 0f)));
            Run(1.2);
            Assert.LessOrEqual(Vector2.Distance(enemy.Position, field.FieldCenter), field.FieldRadius + 1f, "Walking cannot leave the crystal cage");
            Assert.AreEqual(MasterState.Parked, rin.MasterState, "Rin returns to holding after linger while field persists");

            // Enemy LVL 2 dash outward hits the crystal wall: stopped, damaged, stunned, and knocked inward.
            float hpBefore = enemy.Health;
            var lvl2Dash = new DashParams { Duration = 0.4f, Level = 2, HitRadius = 64f, CollisionRadius = 64f };
            sim.StartDash(enemy, null, new Vector2(1300f, 0f), 2000f, lvl2Dash);
            Run(0.15);
            Assert.IsNull(enemy.Dash, "LVL 2 dash must be halted by base LVL 2 barrier");
            Assert.Less(enemy.Health, hpBefore, "Boundary gem detonation must deal magical damage");
            Assert.IsTrue(enemy.IsStunned, "Boundary detonation must stun enemy");
            Assert.Less(Vector2.Distance(enemy.Position, field.FieldCenter), field.FieldRadius, "Enemy knocked back inside cage");

            // Dispel stun, then dash outward with LVL 3 (> base LVL 2): shatters through cleanly!
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            enemy.Knockback = null;
            float hpBeforeBreak = enemy.Health;
            var lvl3Dash = new DashParams { Duration = 0.4f, Level = 3, HitRadius = 64f, CollisionRadius = 64f };
            sim.StartDash(enemy, null, new Vector2(1300f, 0f), 2200f, lvl3Dash);
            Run(0.35);
            Assert.AreEqual(hpBeforeBreak, enemy.Health, 1e-3f, "LVL 3 dash must shatter through base LVL 2 barrier undamaged");
            Assert.Greater(Vector2.Distance(enemy.Position, field.FieldCenter), field.FieldRadius + 50f, "LVL 3 dash escapes outside");
            Assert.IsNull(RinFieldLockModifier.Of(enemy, rin), "Lock modifier clears on escaping");

            // Remaining field expires cleanly.
            Run(field.Duration);
            Assert.IsFalse(field.FieldActive, "Field expires after duration");
        }

        [Test]
        public void RinF_UpgradedField_StopsLvl3DashRevealsInvisAndBlocksExteriorLvl2Projectiles()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            rin.MasterUpgraded = true;
            hero.BaseIntelligence = 50f;

            var enemyIn = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemyOut = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
            IkkiD.Of(hero).Radius = 0f;
            IkkiD.Of(enemyIn).Radius = 0f;
            IkkiD.Of(enemyOut).Radius = 0f;

            var field = RinBoundedField.Of(rin);
            Assert.AreEqual(3, field.EffectiveCombatLevel(rin));

            // Cast upgraded field centered at (0, 0) covering hero and invisible enemyIn.
            sim.ApplyModifier<InvisibleModifier>(enemyIn, enemyIn, 10f);
            Assert.IsFalse(sim.HasTrueSight(enemyIn, hero.Team));
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Run(field.CastTime + 0.03);
            Assert.IsTrue(field.FieldActive && field.FieldUpgraded);

            // Upgraded field grants True Sight over invisible enemies inside.
            Assert.IsTrue(sim.HasTrueSight(enemyIn, hero.Team), "Upgraded Rin field must reveal invisible enemies inside");

            // Upgraded LVL 3 barrier stops a LVL 3 dash trying to dive IN from outside.
            float outHpBefore = enemyOut.Health;
            var diveLvl3 = new DashParams { Duration = 0.5f, Level = 3, HitRadius = 64f, CollisionRadius = 64f };
            sim.StartDash(enemyOut, null, Vector2.Zero, 2200f, diveLvl3);
            Run(0.35);
            Assert.IsNull(enemyOut.Dash, "Upgraded LVL 3 barrier must halt incoming LVL 3 dive dash");
            Assert.Less(enemyOut.Health, outHpBefore, "Incoming dive dash takes gem detonation damage");
            Assert.Greater(Vector2.Distance(enemyOut.Position, field.FieldCenter), field.FieldRadius, "Blocked diver bounces back outside");

            // Upgraded barrier destroys incoming exterior LVL 2 enemy projectiles before they hit hero inside.
            var lvl2Proj = sim.LaunchProjectile(enemyOut, null, -Vector2.UnitX, 1800f, 1200f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 2, destroyOnHit: true), origin: new Vector2(700f, 0f));
            Run(0.35);
            Assert.IsFalse(sim.Projectiles.Contains(lvl2Proj), "Exterior LVL 2 projectile must be destroyed at upgraded barrier");

            // Exterior LVL 3 enemy projectile pierces through the upgraded LVL 2 projectile shield.
            var lvl3Proj = sim.LaunchProjectile(enemyOut, null, -Vector2.UnitX, 1500f, 1200f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 3, destroyOnHit: false), origin: new Vector2(700f, 0f));
            Run(0.35);
            Assert.Less(lvl3Proj.Position.X, 250f, "Exterior LVL 3 projectile must pass through the LVL 2 projectile shield");
            Assert.AreEqual(0, field.BreachedSectors, "LVL 3 projectile must not shatter an upgraded LVL 3 barrier wall");
        }

        [Test]
        public void RinF_SuperiorLevelDash_ShattersWallSection_LettingWalkAndLowDashPassWhileIntactSideBlocks()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            hero.BaseIntelligence = 50f;
            IkkiD.Of(hero).Radius = 0f;

            var breaker = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            var walker = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            var lowDasherGap = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            var lowDasherIntact = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            IkkiD.Of(breaker).Radius = 0f;
            IkkiD.Of(walker).Radius = 0f;
            IkkiD.Of(lowDasherGap).Radius = 0f;
            IkkiD.Of(lowDasherIntact).Radius = 0f;

            var field = RinBoundedField.Of(rin);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, new Vector2(500f, 0f)).WithMaster()));
            Run(field.CastTime + 0.03);
            Assert.IsTrue(field.FieldActive);
            Assert.AreEqual(0, field.BreachedSectors);

            // Breaker shatters the east (+X) side of the base LVL 2 barrier with a LVL 3 dash.
            var lvl3Dash = new DashParams { Duration = 0.35f, Level = 3, HitRadius = 64f, CollisionRadius = 64f };
            sim.StartDash(breaker, null, new Vector2(1300f, 0f), 2400f, lvl3Dash);
            Run(0.30);
            Assert.AreNotEqual(0, field.BreachedSectors, "LVL 3 dash must shatter a section of the LVL 2 barrier");
            Assert.IsTrue(field.IsDirectionBreached(Vector2.UnitX), "East (+X) wall sector must be breached");
            Assert.IsFalse(field.IsDirectionBreached(-Vector2.UnitX), "Opposite west (-X) wall sector must stay intact");

            // Intact west (-X) side still blocks a LVL 1 dash with detonation & stun.
            float intactHpBefore = lowDasherIntact.Health;
            var lvl1Dash = new DashParams { Duration = 0.35f, Level = 1, HitRadius = 64f, CollisionRadius = 64f };
            sim.StartDash(lowDasherIntact, null, new Vector2(-300f, 0f), 2200f, lvl1Dash);
            Run(0.20);
            Assert.Less(lowDasherIntact.Health, intactHpBefore, "Intact west wall must still detonate LVL 1 dash");
            Assert.IsTrue(lowDasherIntact.IsStunned, "Intact west wall must still stun blocked dash");
            Assert.Less(Vector2.Distance(lowDasherIntact.Position, field.FieldCenter), field.FieldRadius);

            // Breached east (+X) side lets a LVL 1 dash pass through unharmed!
            float gapHpBefore = lowDasherGap.Health;
            sim.StartDash(lowDasherGap, null, new Vector2(1300f, 0f), 2200f, lvl1Dash);
            Run(0.30);
            Assert.AreEqual(gapHpBefore, lowDasherGap.Health, 1e-3f, "LVL 1 dash through breached sector takes no damage");
            Assert.IsFalse(lowDasherGap.IsStunned);
            Assert.Greater(Vector2.Distance(lowDasherGap.Position, field.FieldCenter), field.FieldRadius + 50f, "LVL 1 dash escapes through breach");
            Assert.IsNull(RinFieldLockModifier.Of(lowDasherGap, rin));

            // Walker tries walking west (intact): stays contained; then walks east (breached): walks out freely!
            walker.Position = new Vector2(field.FieldCenter.X - (field.FieldRadius - 45f), 0f); // near intact west rim
            sim.Apply(walker, Order.Move(new Vector2(-300f, 0f)));
            Run(0.6);
            Assert.LessOrEqual(Vector2.Distance(walker.Position, field.FieldCenter), field.FieldRadius + 1f, "Walking into intact west wall stays contained");

            walker.Position = new Vector2(field.FieldCenter.X + (field.FieldRadius - 45f), 0f); // near breached east rim
            sim.Apply(walker, Order.Move(new Vector2(1400f, 0f)));
            Run(0.6);
            Assert.Greater(Vector2.Distance(walker.Position, field.FieldCenter), field.FieldRadius + 40f, "Enemy walks freely out through breached east sector");
            Assert.IsNull(RinFieldLockModifier.Of(walker, rin), "Lock modifier clears after walking out through breach");
        }

        [Test]
        public void RinF_SuperiorLevelProjectile_ShattersWallSection_AndUpgradedBreachLetsLowProjectilesPass()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            rin.MasterUpgraded = true;
            hero.BaseIntelligence = 50f;
            IkkiD.Of(hero).Radius = 0f;

            var enemyEast = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemyWest = sim.Spawn(1, new Vector2(-900f, 0f), 2000f, 300f, Loadouts.Ikki);
            IkkiD.Of(enemyEast).Radius = 0f;
            IkkiD.Of(enemyWest).Radius = 0f;

            var field = RinBoundedField.Of(rin);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Run(field.CastTime + 0.03);
            Assert.IsTrue(field.FieldActive && field.FieldUpgraded);

            // Exterior LVL 4 projectile (> upgraded LVL 3 wall) shatters the east (+X) wall.
            var lvl4Proj = sim.LaunchProjectile(enemyEast, null, -Vector2.UnitX, 1800f, 550f, 1.0f,
                ProjectileParams.Linear(radius: 40f, level: 4, destroyOnHit: false), origin: new Vector2(700f, 0f));
            Run(0.30);
            Assert.IsTrue(field.IsDirectionBreached(Vector2.UnitX), "LVL 4 projectile must shatter east wall of upgraded LVL 3 barrier");
            Assert.IsFalse(field.IsDirectionBreached(-Vector2.UnitX), "West wall must remain intact");

            // Now an exterior LVL 2 projectile from the breached east side passes straight through!
            var lvl2ThroughGap = sim.LaunchProjectile(enemyEast, null, -Vector2.UnitX, 1800f, 650f, 1.0f,
                ProjectileParams.Linear(radius: 36f, level: 2, destroyOnHit: false), origin: new Vector2(700f, 0f));
            // Meanwhile an exterior LVL 2 projectile from the intact west side is still blocked!
            var lvl2BlockedWest = sim.LaunchProjectile(enemyWest, null, Vector2.UnitX, 1800f, 650f, 1.0f,
                ProjectileParams.Linear(radius: 36f, level: 2, destroyOnHit: true), origin: new Vector2(-700f, 0f));
            Run(0.32);
            Assert.Less(lvl2ThroughGap.Position.X, 200f, "Exterior LVL 2 projectile must fly freely through breached east gap");
            Assert.IsFalse(sim.Projectiles.Contains(lvl2BlockedWest), "Exterior LVL 2 projectile must still be blocked on intact west side");

            // Also verify interior LVL 3 projectile shatters base LVL 2 wall from inside.
            Run(field.UpgradedDuration);
            Assert.IsFalse(field.FieldActive);
            rin.MasterUpgraded = false;
            ClearCooldowns();
            var enemyIn = sim.Spawn(1, new Vector2(0f, 0f), 2000f, 300f, Loadouts.Ikki);
            IkkiD.Of(enemyIn).Radius = 0f;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Run(field.CastTime + 0.03);
            Assert.IsTrue(field.FieldActive && !field.FieldUpgraded);
            Assert.AreEqual(0, field.BreachedSectors);

            sim.LaunchProjectile(enemyIn, null, Vector2.UnitY, 2000f, 800f, 1.0f,
                ProjectileParams.Linear(radius: 36f, level: 3, destroyOnHit: false), origin: Vector2.Zero);
            Run(0.30);
            Assert.IsTrue(field.IsDirectionBreached(Vector2.UnitY), "Interior LVL 3 projectile must shatter north (+Y) wall of base LVL 2 barrier");
            Assert.IsFalse(field.IsDirectionBreached(-Vector2.UnitY), "South (-Y) wall must stay intact");
        }

        [Test]
        public void IlyasvielF_CastableWhileHeroStunned_Base15sNoLvl_Upgraded25sCappedLvl2AndNoItems()
        {
            var (zen, ilya) = SpawnPair(Loadouts.Zenitsu, Loadouts.Ilyasviel);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);

            // Base Ilyasviel F: 15 s, +15% hero damage (not items), +25% resource gain, NO LVL boost, no dispel.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, Vector2.Zero).WithMaster()));
            Run(IlyasvielBlessing.Of(ilya).CastTime + 0.02);
            var baseMod = IlyasvielBlessingModifier.Of(zen);
            Assert.IsNotNull(baseMod);
            Assert.AreEqual(15f, baseMod.TotalDuration, 1e-3f);
            Assert.AreEqual(1.15f, zen.OutgoingDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.25f, zen.ResourceGainMultiplier, 1e-4f);
            Assert.AreEqual(0, zen.CombatLevelBonus, "Base Ilyasviel F must not grant LVL");
            Assert.AreEqual(3, ZenitsuF.Of(zen).EffectiveCombatLevel(zen), "Zenitsu F stays LVL 3 without Master upgrade");
            using (sim.BeginItemDamageScope(ItemId.PigBrick))
                Assert.AreEqual(100f, sim.ApplyDamage(zen, enemy, 100f), 1e-2f, "Base Ilyasviel F must not boost item damage");

            ClearCooldowns();
            sim.Heal(enemy, 2000f);
            sim.ApplyModifier<StunModifier>(zen, enemy, 5f);
            ilya.MasterUpgraded = true;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, Vector2.Zero).WithMaster()), "Ilya F usable while hero is stunned");
            Run(IlyasvielBlessing.Of(ilya).CastTime + 0.02);

            Assert.IsFalse(zen.IsStunned, "Upgraded Ilya F strong-dispelled hero stun");
            var mod = IlyasvielBlessingModifier.Of(zen);
            Assert.IsNotNull(mod);
            Assert.AreEqual(25f, mod.TotalDuration, 1e-3f);
            Assert.AreEqual(1.35f, zen.OutgoingDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.50f, zen.ResourceGainMultiplier, 1e-4f);
            Assert.AreEqual(1, zen.CombatLevelBonus, "LVL 1 skills receive +1 LVL");
            Assert.AreEqual(0, zen.CombatLevelBonusFor(2), "LVL 2 skills receive no LVL bonus");
            Assert.AreEqual(0, zen.CombatLevelBonusFor(3), "LVL 3 skills receive no LVL bonus");
            Assert.AreEqual(1, Simulation.BoostWeakCombatLevel(zen, 0), "Weak LVL 0 boosts 0 -> 1");
            Assert.AreEqual(2, Simulation.BoostCombatLevel(zen, 1), "LVL 1 boosts 1 -> 2");
            Assert.AreEqual(2, Simulation.BoostCombatLevel(zen, 2), "LVL 2 stays 2");
            Assert.AreEqual(3, ZenitsuF.Of(zen).EffectiveCombatLevel(zen), "Zenitsu F (LVL 3) must stay LVL 3");
            Assert.AreEqual(2, Simulation.BoostDefenseLevel(zen, 1), "LVL 1 defense boosts 1 -> 2");
            Assert.AreEqual(2, Simulation.BoostDefenseLevel(zen, 2), "LVL 2 defense stays 2");
            Assert.AreEqual(3, Simulation.BoostDefenseLevel(zen, 3), "LVL 3 defense stays 3");

            // Items get neither LVL nor outgoing damage bonuses from Ilyasviel Blessing.
            Assert.AreEqual(0, zen.ItemCombatLevelBonus, "Upgraded Ilya must not boost item combat LVL");
            Assert.AreEqual(0, zen.ItemDefenseLevelBonus, "Upgraded Ilya must not boost item defense LVL");
            Assert.AreEqual(1, Simulation.BoostItemCombatLevel(zen, 1), "LVL 1 item combat stays LVL 1");
            Assert.AreEqual(1, Simulation.BoostItemDefenseLevel(zen, 1), "LVL 1 item defense stays LVL 1");
            using (sim.BeginItemDamageScope(ItemId.PigBrick))
                Assert.AreEqual(100f, sim.ApplyDamage(zen, enemy, 100f), 1e-2f, "Upgraded Ilya must not boost item damage");
            using (sim.BeginAbilityDamageScope(zen, 0))
                Assert.AreEqual(135f, sim.ApplyDamage(zen, enemy, 100f), 1e-2f, "Upgraded Ilya boosts hero ability damage by +35%");

            // Zenitsu Q charges 50% faster (3.0s full charge completes in ~2.00s).
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(900f, 0f))));
            Run(2.05);
            Assert.IsNull(zen.Casting, "3s full charge finished early at 1.50x gain rate");
            Assert.IsNotNull(zen.Dash);

            // Stacking with uncapped +1 (Mang) and -1 debuff (Ikki F only boosts Q/W/E, not F-F):
            // LVL 1 + 1 Mang = 2 (Ilya cap 2 must NOT push it to 3); LVL 3 + 1 Mang = 4 (Ilya must NOT clamp Mang down).
            var (ikki, ilya2) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel, team: 0, x: -1000f);
            sim.ApplyModifier<IlyasvielBlessingModifier>(ikki, ilya2, 20f);
            Assert.AreEqual(2, ikki.Abilities[1].EffectiveCombatLevel(ikki), "Ikki W base LVL 1 boosted by Ilya -> 2");
            Assert.AreEqual(3, IkkiFF.Of(ikki).EffectiveCombatLevel(ikki), "Ikki F-F base LVL 3 untouched by Ilya -> 3");
            sim.ApplyModifier<MangModifier>(ikki, ikki, 20f).Stacks = 1;
            Assert.AreEqual(2, ikki.Abilities[1].EffectiveCombatLevel(ikki), "Ikki W (1 + 1 Mang = 2) must not exceed LVL 2 via Ilya");
            Assert.AreEqual(4, IkkiFF.Of(ikki).EffectiveCombatLevel(ikki), "Ikki F-F (3 + 1 Mang = 4) keeps uncapped Mang bonus");
            Assert.AreEqual(5, Simulation.BoostCombatLevel(ikki, 5), "Capped at LVL 5");
            Assert.AreEqual(6, Simulation.BoostCombatLevel(ikki, 6), "LVL 6 untouched");
        }

        [Test]
        public void IlyasvielUpgradedR_HeraclesCharge_FixedCostAndCooldown_RoarPulses_GrabCarryAndSlam_AndKeepsSealQ()
        {
            var (hero, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel);
            hero.BaseStrength = 60f;
            var qSeal = SealDelayedTeleport.Of(ilya);
            var hCharge = HeraclesCharge.Of(ilya);

            Assert.AreEqual(8, Loadouts.Slots(Loadouts.Ilyasviel)[5], "HeraclesCharge sits on Master R slot (index 5 -> ability 8)");

            // Before Master Upgrade: R slot is hidden and cannot be cast; Q casts SealDelayedTeleport.
            Assert.IsFalse(sim.IsSlotVisible(ilya, 8), "Heracles R slot must be hidden before Master Upgrade");
            Assert.IsFalse(sim.Apply(hero, Order.Cast(8, new Vector2(800f, 0f)).WithMaster()), "Heracles R cannot be cast before Master Upgrade");
            Assert.AreSame(qSeal, sim.ActiveForm(ilya, 0));
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(300f, 0f)).WithMaster()), "Q casts SealDelayedTeleport before Master Upgrade");
            Assert.Greater(qSeal.PendingRemaining, 0f);
            qSeal.CancelActive(sim, ilya);
            ClearCooldowns();
            ilya.MasterMana = ilya.MasterMaxMana;

            // After Master Upgrade: R slot becomes visible, Q keeps SealDelayedTeleport (halved CD), and R casts HeraclesCharge.
            ilya.MasterUpgraded = true;
            Assert.IsTrue(sim.IsSlotVisible(ilya, 8), "Heracles R slot must be visible after Master Upgrade");
            Assert.AreSame(qSeal, sim.ActiveForm(ilya, 0), "Upgraded Ilyasviel must retain SealDelayedTeleport on Q");
            Assert.AreSame(hCharge, sim.ActiveForm(ilya, 8));

            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(300f, 0f)).WithMaster()), "Q still casts SealDelayedTeleport after Master Upgrade");
            Assert.Greater(qSeal.PendingRemaining, 0f);
            Assert.AreEqual(qSeal.Cooldown * 0.5f, qSeal.CooldownRemaining, 0.05f, "Restored Q Seal keeps Ilyasviel -50% cooldown");
            qSeal.CancelActive(sim, ilya);
            ClearCooldowns();
            ilya.MasterMana = ilya.MasterMaxMana;

            ilya.MasterEmpowered = true; // Must NOT discount Heracles R below 1 mana!

            var victim = sim.Spawn(1, new Vector2(220f, 0f), 4000f, 300f);
            var collateral = sim.Spawn(1, new Vector2(1150f, 150f), 4000f, 300f);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, new Vector2(800f, 0f)).WithMaster()));
            Assert.AreEqual(9, ilya.MasterMana, "Heracles R costs 1 mana even when Empowered");
            Assert.AreEqual(30f, hCharge.CooldownRemaining, 0.05f, "Heracles R cooldown is 30s, not halved");

            var heracles = sim.GetUnit(hCharge.HeraclesUnitId);
            Assert.IsNotNull(heracles);
            Assert.IsFalse(heracles.IsTargetable, "Heracles summon is invulnerable/untargetable");

            // 0.75s fire appear -> 1.0s roar (10 pulses).
            Run(hCharge.HoldTime + 0.02);
            Assert.AreEqual(HeraclesStage.Roar, hCharge.Stage);
            Run(HeraclesCharge.RoarTime + 0.02);
            Assert.Less(victim.Health, 4000f, "Roar pulses damaged nearby enemy");
            Assert.AreEqual(HeraclesStage.Charge, hCharge.Stage);

            // Charge grabs victim into 0.50s WC3 E GrabDrag -> directly into E-W FollowupSlam (slam at 0.80s).
            Run(0.3);
            Assert.IsTrue(hCharge.Carried);
            Assert.AreEqual(HeraclesStage.GrabDrag, hCharge.Stage);
            float hpBeforeSlam = victim.Health;

            Run(0.4);
            Assert.AreEqual(HeraclesStage.FollowupSlam, hCharge.Stage, "Transitioned directly from drag to E-W slam");
            Assert.Greater(hCharge.FollowupStartEvent, 0);
            Assert.AreEqual(hpBeforeSlam, victim.Health, 0.01f, "No primary slam damage during drag");
            Assert.IsTrue(victim.IsStunned);

            Run(0.8);
            Assert.Greater(hCharge.SlamEvent, 0, "E-W slam landed");
            Assert.AreEqual(hpBeforeSlam - 60f * 5f, victim.Health, 0.5f, "E-W slam dealt full (3 + 2) * STR to grabbed victim");
            Assert.AreEqual(4000f - 60f * 3f, collateral.Health, 0.5f, "Collateral enemy in 500 AoE took full 3 * STR");
            Assert.IsTrue(victim.IsStunned);

            Run(0.8);
            Assert.AreEqual(HeraclesStage.None, hCharge.Stage);
            Assert.IsFalse(heracles.IsAlive, "Heracles despawned after E-W followup");
        }

        [Test]
        public void IlyasvielUpgradedR_EscapedVictimSkipsGlobalSlamAndFollowup_AndParriedChargeDoesNotGrabAlly()
        {
            var (hero, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel);
            var (enemy, enemyMaster) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 220f);
            IkkiD.Of(enemy).Radius = 0f;
            hero.BaseStrength = 60f;
            ilya.MasterUpgraded = true;
            enemyMaster.MasterEmpowered = true; // Long-range Seal W escape

            var hCharge = HeraclesCharge.Of(ilya);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, new Vector2(800f, 0f)).WithMaster()));
            Run(hCharge.HoldTime + HeraclesCharge.RoarTime + 0.35);
            Assert.AreEqual(HeraclesStage.GrabDrag, hCharge.Stage);
            Assert.IsTrue(hCharge.GrabOwned);

            // Victim blinks far away via Seal W mid-drag: must NOT eat global 1st slam or global 1.5s followup stun.
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, new Vector2(3000f, 1500f)).WithMaster()));
            Assert.IsFalse(hCharge.GrabOwned);
            float hpAfterEscape = enemy.Health;

            Run(1.1);
            Assert.AreEqual(hpAfterEscape, enemy.Health, 0.01f, "Escaped victim must not take 1st slam damage across the map");
            Assert.IsFalse(enemy.IsStunned, "Escaped victim must not eat global followup entry stun");
            Assert.AreEqual(HeraclesStage.None, hCharge.Stage, "Heracles despawns when grabbed victim escaped out of range");

            // Parried charge must not grab Ilyasviel's own hero.
            ClearCooldowns();
            var parrier = sim.Spawn(1, new Vector2(220f, 0f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(parrier).Radius = 0f;
            Simulation.Face(parrier, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, new Vector2(800f, 0f)).WithMaster()));
            Run(hCharge.HoldTime + HeraclesCharge.RoarTime - 0.05);
            sim.ApplyDefense(parrier, parrier, 3, 1.5f, 360f, ParryKind.Reflect); // LVL 3 parry
            Run(0.4);
            Assert.AreNotEqual(hero.Id, hCharge.GrabbedUnitId, "Parried Heracles must never grab its own hero");
            Assert.IsFalse(hero.IsStunned, "Parried Heracles must never stun its own hero");
        }

        [Test]
        public void IlyasvielUpgradedR_WallDragKeepsCarrySeparation_AndFollowupDoesNotTeleport()
        {
            // 32x16 grid @ 64u cells (0..2048 x 0..1024) with a solid vertical building wall at x >= 1152 (cols >= 18).
            const int w = 32, h = 16;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                if (c < 18) { flags[idx] = MapNavGrid.NavWalkable; zones[idx] = MapNavGrid.ZoneArena; }
                else { flags[idx] = 0; zones[idx] = MapNavGrid.ZoneOutside; }
            }
            sim.Nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);

            var (hero, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel, team: 0, x: 400f);
            hero.Position = new Vector2(400f, 512f);
            ilya.Position = hero.Position;
            ilya.MasterUpgraded = true;
            var victim = sim.Spawn(1, new Vector2(820f, 512f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(victim).Radius = 0f;

            var hCharge = HeraclesCharge.Of(ilya);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, victim.Position).WithMaster()));
            Run(hCharge.HoldTime + HeraclesCharge.RoarTime + 0.02);
            var heracles = sim.GetUnit(hCharge.HeraclesUnitId);
            Assert.IsNotNull(heracles);

            // Step through Charge -> GrabDrag into the wall -> FollowupSlam; Heracles must never run into victim or teleport.
            Vector2? posBeforeFollowup = null;
            HeraclesStage prevStage = hCharge.Stage;
            float minGrabSeparation = float.MaxValue;
            for (int tick = 0; tick < 200; tick++)
            {
                sim.Step();
                if (hCharge.Stage == HeraclesStage.GrabDrag)
                {
                    float sep = Vector2.Distance(heracles.Position, victim.Position);
                    if (sep < minGrabSeparation) minGrabSeparation = sep;
                    posBeforeFollowup = heracles.Position;
                }
                if (prevStage == HeraclesStage.GrabDrag && hCharge.Stage == HeraclesStage.FollowupSlam)
                {
                    Assert.IsTrue(posBeforeFollowup.HasValue);
                    Assert.Less(Vector2.Distance(posBeforeFollowup.Value, heracles.Position), 5f,
                        "Transition from GrabDrag to FollowupSlam must not teleport Heracles");
                    Assert.Greater(Vector2.Dot(victim.Position - heracles.Position, hCharge.EndFacing), 150f,
                        "Heracles must stay facing the victim in front of him after wall-stop");
                }
                prevStage = hCharge.Stage;
                if (hCharge.Stage == HeraclesStage.None && tick > 20) break;
            }

            Assert.GreaterOrEqual(minGrabSeparation, HeraclesCharge.GrabCarryOffset - 10f,
                "Heracles must stop at GrabCarryOffset behind a wall-pinned victim instead of running into them");
            Assert.Greater(hCharge.FollowupStartEvent, 0);
            Assert.Greater(hCharge.SlamEvent, 0);
        }

        [Test]
        public void IlyasvielUpgradedR_HeraclesPassesThroughInteriorWalls_DuringChargeAndGrabDrag_AndSettlesSafely()
        {
            // 40x16 grid @ 64u cells (0..2560 x 0..1024) with two solid interior building walls surrounded by walkable ZoneArena:
            // wall 1 at cols 10..12 (x=640..832) between Heracles and victim, wall 2 at cols 19..21 (x=1216..1408) during GrabDrag.
            const int w = 40, h = 16;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool inWall1 = c >= 10 && c <= 12 && r >= 2 && r <= 13;
                bool inWall2 = c >= 19 && c <= 21 && r >= 2 && r <= 13;
                if (inWall1 || inWall2)
                {
                    flags[idx] = MapNavGrid.NavSightBlocked;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
                else
                {
                    flags[idx] = MapNavGrid.NavWalkable;
                    zones[idx] = MapNavGrid.ZoneArena;
                }
            }
            sim.Nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);

            var (hero, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel, team: 0, x: 380f);
            hero.Position = new Vector2(380f, 512f);
            ilya.Position = hero.Position;
            ilya.MasterUpgraded = true;
            var victim = sim.Spawn(1, new Vector2(1024f, 512f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(victim).Radius = 0f;

            var hCharge = HeraclesCharge.Of(ilya);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, new Vector2(1600f, 512f)).WithMaster()));
            Run(hCharge.HoldTime + HeraclesCharge.RoarTime + 0.02);
            var heracles = sim.GetUnit(hCharge.HeraclesUnitId);
            Assert.IsNotNull(heracles);

            bool grabbed = false;
            for (int tick = 0; tick < 240; tick++)
            {
                sim.Step();
                if (hCharge.Stage == HeraclesStage.GrabDrag) grabbed = true;
                if (hCharge.Stage == HeraclesStage.None && tick > 20) break;
            }

            Assert.IsTrue(grabbed, "Heracles must charge straight through interior building wall 1 and grab the victim behind it");
            Assert.Greater(victim.Position.X, 1408f, "Heracles must drag victim cleanly past interior building wall 2");
            Assert.IsTrue(sim.Nav.IsTraversableInZone(victim.Position.X, victim.Position.Y, MapNavGrid.ZoneArena),
                "Victim must settle onto walkable ground after GrabDrag finishes");
            Assert.Greater(hCharge.SlamEvent, 0);
        }

        [Test]
        public void LenProvision_CancelsHeroCastsWithoutCooldown_RefundsZenitsuCharge_AndTriggersLastDream()
        {
            var (zen, len) = SpawnPair(Loadouts.Zenitsu, Loadouts.Len);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero))); // Zenitsu D refill (+3 reserve)
            Run(0.45);
            Assert.AreEqual(3f + ZenitsuD.BasePassiveChargePerSecond * 0.45f, ZenitsuD.Of(zen).StoredCharge, 0.02f);

            // Start Zenitsu R (6s max charge -> spends all 3 reserve, leaving 3s cast), then cancel via Move: 0 CD + refund!
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, new Vector2(800f, 0f))));
            Run(0.3);
            Assert.IsNotNull(zen.Casting);
            Assert.IsTrue(sim.Apply(zen, Order.Move(new Vector2(-300f, 0f))));
            Assert.IsNull(zen.Casting, "Len Provision cancelled hero cast on Move");
            Assert.AreEqual(0f, zen.Abilities[7].CooldownRemaining, 1e-4f, "Cancelled without starting cooldown");
            Assert.Greater(ZenitsuD.Of(zen).StoredCharge, 3.2f, "Spent + gathered charge refunded to reserve");

            // Combo cast (IsCombo) is NOT cancelled by Move.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(9, new Vector2(400f, 0f))));
            Assert.IsFalse(sim.Apply(zen, Order.Move(new Vector2(0f, 500f))));
            Assert.IsNotNull(zen.Casting);
            sim.RestoreTrainingUnits();

            // Active Len taking >=1000 damage enters Last Dream (1.5s, IsDirectOnly, seals usable, F blocked).
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);
            MasterCore.Activate(sim, len, 10f, new Vector2(150f, 0f));
            sim.ApplyDamage(enemy, len, 2000f);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState);
            Assert.IsTrue(len.IsDirectOnly, "Last Dream grants area-attack immunity");
            Assert.IsTrue(len.IsAnchored);

            // Enemy Ikki Q area strike misses Len during Last Dream, and Len can still cast Seal D on Zenitsu!
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, Vector2.Zero)));
            Run(0.4);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState, "Area Q missed Last Dream Len");
            Assert.IsTrue(sim.Apply(zen, Order.Cast(3, Vector2.Zero).WithMaster()), "Seals stay usable in Last Dream");
            Run(1.2);
            Assert.AreEqual(MasterState.Parked, len.MasterState, "Returned safely to Parked after 1.5s Last Dream");

            // Direct unit-target damage during Last Dream downs Len.
            MasterCore.Activate(sim, len, 10f, new Vector2(150f, 0f));
            sim.ApplyDamage(enemy, len, 2000f);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState);
            sim.ApplyDamage(enemy, len, 50f);
            Assert.AreEqual(MasterState.Downed, len.MasterState, "Direct hit during Last Dream downed Len");

            // Len stealth suppresses self-revealing combos (Vespa G / Li Shuwen G) through Fog of War.
            var nav = TestData.FuyukiNav();
            var fogSim = new Simulation(isAuthority: true, nav: nav);
            var pos0 = nav.NearestFree(new Vector2(-2400f, -2400f), MapNavGrid.ZoneArena);
            var pos1 = nav.NearestFree(new Vector2(2400f, 2400f), MapNavGrid.ZoneArena);
            var li = fogSim.Spawn(0, pos0, 2000f, 320f, Loadouts.LiShuwen);
            var liLen = fogSim.SpawnMaster(li, Loadouts.Len);
            var observer = fogSim.Spawn(1, pos1, 2000f, 320f, Loadouts.Ikki);
            fogSim.GiveHeroRelic(li);
            Assert.IsTrue(fogSim.Apply(li, Order.Cast(8, pos1)));
            Assert.IsTrue(li.RevealsOwnerToEnemies);
            Assert.IsTrue(fogSim.HasLenStealth(li));
            Assert.IsFalse(fogSim.IsVisibleToTeam(li, observer.Team), "Len must suppress FoW self-reveal during Li Shuwen G");
            fogSim.SetMasterLoadout(liLen, Loadouts.Rin);
            Assert.IsTrue(fogSim.IsVisibleToTeam(li, observer.Team), "Without Len, Li Shuwen G reveals caster through FoW");
        }

        [Test]
        public void LenF_CatPounce_UpgradedCarryDashTrapsAndJuggle_AndLenSwapDecoy()
        {
            var (hero, len) = SpawnPair(Loadouts.Ikki, Loadouts.Len);
            hero.BaseAgility = 60f;
            len.MasterUpgraded = true;
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 4000f, 300f);

            // Summon upgraded cat (200 ahead, invisible).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);
            Assert.IsTrue(len.IsInvisible);
            Assert.AreEqual(200f, len.Position.X, 0.1f);

            // AttackMove on cat triggers LenCatDash: LVL 1 pounce -> 0.5s pause -> LVL 2 carry dash + clone traps + juggle!
            Assert.IsTrue(sim.Apply(hero, Order.AttackMove(new Vector2(900f, 0f)).WithMaster()));
            Run(0.3);
            Assert.IsFalse(len.MasterIsLenCat, "Transformed to human Len after pounce");
            Assert.AreEqual(LenDashStage.Pause, LenCatDash.Of(len).Stage);
            Assert.Less(enemy.Health, 4000f, "Cat pounce dealt 1 * AGI damage");

            float hpAfterPounce = enemy.Health;
            Run(0.65); // 0.5s pause + 0.1s Trap1 spawn + hit
            Assert.IsNotNull(LenJuggleModifier.Of(enemy), "First clone trap launched enemy into parabolic juggle");
            Run(0.2);
            Assert.Greater(sim.UnitHeight(enemy), 50f, "Juggled victim is airborne");
            Run(1.5);
            Assert.Less(enemy.Health, hpAfterPounce - 60f * 1.5f, "Multiple clone traps hit along juggle line");
            Run(0.8);
            Assert.AreEqual(MasterState.Parked, len.MasterState);

            // Test LenSwap: summon cat again, start hero W cast, press F (swapped to LenSwap).
            ClearCooldowns();
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.AreSame(LenSwap.Of(len), sim.ActiveForm(len, 4));

            Assert.IsTrue(sim.Apply(hero, Order.Cast(1, Vector2.Zero))); // Hero starts Ikki W stance
            Assert.IsNotNull(hero.Casting);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster())); // LenSwap!

            var swap = LenSwap.Of(len);
            var decoy = sim.GetUnit(swap.DecoyUnitId);
            Assert.IsNotNull(decoy);
            Assert.IsTrue(decoy.IsAlive && decoy.IsTargetable);
            Assert.AreEqual(0f, decoy.Position.X, 0.1f, "Decoy stayed at hero's old position");
            Assert.AreEqual(1, swap.DecoyCastAbilityIndex, "Decoy took over Ikki W cast pose");
            Assert.IsNull(hero.Casting, "Hero cast cancelled");
            Assert.Greater(hero.Abilities[1].CooldownRemaining, 10f, "LenSwap starts cancelled hero ability cooldown");
            Assert.AreEqual(200f, hero.Position.X, 0.1f, "Hero teleported to cat");
            Assert.IsTrue(hero.IsInvisible, "Hero gained 1.5s invisibility");
            Assert.AreEqual(MasterState.Parked, len.MasterState);

            // Decoy survives 3s -> Len manifests at decoy in Last Dream keeping her HP!
            Run(3.05);
            Assert.IsFalse(decoy.IsAlive);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState);
            Assert.IsTrue(MasterCoreAbility.Of(len).KeepsHealth);
            Assert.AreEqual(0f, len.Position.X, 0.1f);
        }

        [Test]
        public void LenSwap_RefusesMidDashHero_AndSetMasterLoadoutRoundTripsCleanly()
        {
            var (hero, len) = SpawnPair(Loadouts.Zenitsu, Loadouts.Len);
            len.MasterUpgraded = true;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster())); // Summon cat
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(800f, 0f)))); // Zenitsu Q dash
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(800f, 0f)))); // Release Q dash
            sim.Step();
            Assert.IsNotNull(hero.Dash);
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()),
                "LenSwap must not teleport a hero mid-dash (prevents ValidateSnapshotState crash).");

            // SetMasterLoadout clears stale projectiles/events and round-trips snapshots without throwing.
            sim.SetMasterLoadout(len, Loadouts.Kiritsugu);
            using var ms = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
            var mirror = new Simulation(isAuthority: false);
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())))
                Assert.DoesNotThrow(() => mirror.ReadState(r));
            Assert.AreEqual(Loadouts.Kiritsugu, mirror.GetMaster(mirror.GetUnit(hero.Id)).Loadout);
        }

        [Test]
        public void LowHpMaster_SurvivedHitEntersDownedWithoutMarkingZenitsuThunderclap_WithServerMirrorParity()
        {
            var (zen, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin);
            var enemyHero = sim.Spawn(1, new Vector2(1500f, 0f), 4000f, 300f, Loadouts.Ikki);
            var kiri = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
            kiri.MasterState = MasterState.Active;
            kiri.Position = new Vector2(300f, 0f);
            kiri.Health = 10f;
            ZenitsuD.Of(zen).AddCharge(3f);

            // Mirror before Zenitsu charged Q hits low-HP active Master: both server and client mirror must agree SurvivedHit == false!
            byte[] snapBefore;
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
                snapBefore = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snapBefore)))
                mirror.ReadState(r);

            var qOrder = Order.Cast(0, new Vector2(600f, 0f));
            Assert.IsTrue(sim.Apply(zen, qOrder));
            var mZen = mirror.GetUnit(zen.Id);
            Assert.IsTrue(mirror.Apply(mZen, qOrder));

            for (int i = 0; i < 15; i++) { sim.Step(); mirror.Step(); }
            Assert.AreEqual(MasterState.Downed, kiri.MasterState);
            Assert.AreEqual(0, ZenitsuD.Of(zen).MarkedTargets.Count, "Downing a low-HP Master must not mark SurvivedHit Thunderclap.");
            Assert.AreEqual(0, ZenitsuD.Of(mZen).MarkedTargets.Count, "Client mirror must match server SurvivedHit on low-HP Master.");
        }

        [Test]
        public void SetHeroLoadout_SwitchesKitStatsRelicAndRoundTripsSnapshot()
        {
            var (hero, _) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonStats));
            Assert.IsTrue(sim.GiveHeroRelic(hero));
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlackMarketGuard));
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(600f, 0f))));
            sim.Step();

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
                using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())))
                    mirror.ReadState(r);
            }

            sim.SetHeroLoadout(hero, Loadouts.Zenitsu);
            Assert.AreEqual(Loadouts.Zenitsu, hero.Loadout);
            Assert.IsNull(hero.Casting);
            Assert.IsNull(hero.Dash);
            Assert.IsTrue(hero.HasBlackMarketGuard);
            Assert.IsTrue(hero.HasItem(ItemId.ZenitsuRelic));
            Assert.IsFalse(hero.HasItem(ItemId.IkkiRelic));
            Assert.IsNotNull(ZenitsuD.Of(hero));

            float expectedAgi = Kv1.Float(HeroData.Hero(Loadouts.ZenitsuHero), "AttributeBaseAgility") + RoundState.GrailStatBonus;
            Assert.AreEqual(expectedAgi, hero.BaseAgility, 0.01f);

            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
                using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())))
                    Assert.DoesNotThrow(() => mirror.ReadState(r));
            }
            var mHero = mirror.GetUnit(hero.Id);
            Assert.AreEqual(Loadouts.Zenitsu, mHero.Loadout);
            Assert.IsNotNull(ZenitsuD.Of(mHero));
            Assert.IsTrue(mHero.HasItem(ItemId.ZenitsuRelic));
        }

        [Test]
        public void LenCat_HasTrueSightInVision_RevealsInvisibleAndShadowWalk_ClearsOnHumanOrPark()
        {
            var (hero, len) = SpawnPair(Loadouts.Ikki, Loadouts.Len);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 320f, Loadouts.LiShuwen);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 10f);

            // Parked Len grants no True Sight.
            Assert.IsFalse(sim.HasTrueSight(enemy, hero.Team));
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, hero.Team));

            // Summon Len's cat at (200, 0): enemy at (600, 0) is 400 u away (inside 1200 u MasterVisionRange).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);
            Assert.IsTrue(sim.HasTrueSight(enemy, hero.Team), "Active Len cat must grant True Sight within cat vision");
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, hero.Team), "Active Len cat must reveal invisible enemies");

            // Enemy beyond 1200 u cat vision is NOT revealed by Len's cat.
            enemy.Position = new Vector2(len.Position.X + Simulation.MasterVisionRange + 150f, 0f);
            Assert.IsFalse(sim.HasTrueSight(enemy, hero.Team), "Len cat True Sight must respect cat vision radius");
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, hero.Team));

            // Also reveals camouflaged Shadow-Walking Li Shuwen inside cat vision.
            // Meditate out of enemy sight first (Meditation requires being unseen), then attach inside cat range.
            enemy.modifiers.RemoveAll(m => m is InvisibleModifier);
            hero.Position = new Vector2(len.Position.X + 420f, 0f);
            enemy.Position = new Vector2(len.Position.X + 2600f, 0f);
            Assert.IsTrue(sim.AddTalentCurrency(enemy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(enemy, LiShuwenTalents.GrandmasterFlow));
            var liD = LiShuwenD.Of(enemy);
            for (int i = 0; i < TestTime.Ticks(liD.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(liD.IsMeditating);
            enemy.Position = new Vector2(len.Position.X + 200f, 0f);
            Assert.IsTrue(sim.Apply(enemy, Order.AttackUnit(hero.Id, hero.Position)));
            sim.Step();
            Assert.IsTrue(liD.IsShadowWalking);
            Assert.IsTrue(sim.HasTrueSight(enemy, hero.Team), "Active Len cat must expose Shadow-Walking Li Shuwen");
            Assert.IsFalse(sim.IsCamouflagedFrom(enemy, hero.Team));
            Assert.IsFalse(sim.IsDirectOnlyFrom(enemy, hero.Team));

            // Returning to human form or holding immediately removes cat True Sight.
            len.MasterIsLenCat = false;
            Assert.IsFalse(sim.HasTrueSight(enemy, hero.Team), "Human-form Len must not retain cat True Sight");
            Assert.IsTrue(sim.IsCamouflagedFrom(enemy, hero.Team));

            len.MasterIsLenCat = true;
            Assert.IsTrue(sim.HasTrueSight(enemy, hero.Team));
            MasterCore.ReturnToHolding(sim, len);
            Assert.IsFalse(sim.HasTrueSight(enemy, hero.Team), "Parked Len must not grant True Sight");
        }

        [Test]
        public void LenPassive_GrantsMoveSpeedAndRaisesCapTo700_ScalesWithUpgrade_RoundTripsAndClearsOnSwitch()
        {
            var (hero, len) = SpawnPair(Loadouts.Ikki, Loadouts.Len);
            Assert.IsNotNull(LenPassiveModifier.Of(hero), "Spawning Master Len applies LenPassiveModifier to hero");
            Assert.AreEqual(325f, hero.CurrentMoveSpeed, 0.01f, "Base Len grants +25 MS (300 -> 325)");

            // Upgrading Master Len via Holy Grail bumps bonus from +25 to +50 immediately.
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(LenPassiveModifier.Of(hero).MasterUpgraded);
            Assert.AreEqual(350f, hero.CurrentMoveSpeed, 0.01f, "Upgraded Len grants +50 MS (300 -> 350)");

            // Raises move speed cap from 550 to 700 (breaking past 550 and clamping at 700).
            hero.MoveSpeed = 520f;
            Assert.AreEqual(570f, hero.CurrentMoveSpeed, 0.01f, "Len cap 700 allows move speed past 550");
            hero.MoveSpeed = 680f;
            Assert.AreEqual(700f, hero.CurrentMoveSpeed, 0.01f, "Len move speed clamps at 700 cap");
            hero.MoveSpeed = 300f;

            // Snapshot round-trip preserves LenPassiveModifier and upgraded state.
            using var ms = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
            var mirror = new Simulation(isAuthority: false);
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())))
                Assert.DoesNotThrow(() => mirror.ReadState(r));
            var mHero = mirror.GetUnit(hero.Id);
            Assert.IsNotNull(LenPassiveModifier.Of(mHero));
            Assert.IsTrue(LenPassiveModifier.Of(mHero).MasterUpgraded);
            Assert.AreEqual(350f, mHero.CurrentMoveSpeed, 0.01f);

            // Switching hero loadout while paired with Len keeps LenPassiveModifier synced.
            sim.SetHeroLoadout(hero, Loadouts.Zenitsu);
            Assert.IsNotNull(LenPassiveModifier.Of(hero));
            Assert.IsTrue(LenPassiveModifier.Of(hero).MasterUpgraded);

            // Switching master away from Len strips LenPassiveModifier and restores base move speed.
            float baseMs = hero.MoveSpeed;
            sim.SetMasterLoadout(len, Loadouts.Rin);
            Assert.IsNull(LenPassiveModifier.Of(hero), "Switching master away from Len must remove LenPassiveModifier");
            Assert.AreEqual(baseMs, hero.CurrentMoveSpeed, 0.01f);
        }

        [Test]
        public void KiritsuguPassive_IncreasesGoldGainBy25Percent_AndDoesNotBoostSellRefunds()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (kiriHero, _) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu, team: 0, x: s0.X);
            var (rinHero, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: s1.X);

            Assert.AreEqual(3125, sim.ComputeGoldGain(kiriHero, RoundState.RoundGold));
            Assert.AreEqual(2500, sim.ComputeGoldGain(rinHero, RoundState.RoundGold));
            Assert.AreEqual(1250, sim.ComputeGoldGain(kiriHero, RoundState.RoundWinGold));
            Assert.AreEqual(1000, sim.ComputeGoldGain(rinHero, RoundState.RoundWinGold));

            sim.StartMatch(s0, s1, Vector2.Zero);
            Assert.AreEqual(3125, kiriHero.Gold);
            Assert.AreEqual(2500, rinHero.Gold);

            // Buying and selling an item inside grace returns exact paid cost, never boosted by +25%.
            Assert.IsTrue(sim.BuyShopItem(kiriHero, ItemId.WardObserver));
            Assert.AreEqual(625, kiriHero.Gold);
            Assert.IsTrue(sim.SellItem(kiriHero, 0));
            Assert.AreEqual(3125, kiriHero.Gold, "Sell refund must not be multiplied by Kiritsugu +25%");

            // Winning Round 1 grants +1250 win bonus (1000 * 1.25) to Kiritsugu hero + round 2 gold (+3125 vs +2500).
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(3125 * 2 + 1250, kiriHero.Gold);
            Assert.AreEqual(2500 * 2, rinHero.Gold);
        }

        [Test]
        public void Ilyasviel_BufferedFDuringHeraclesCharge_ExecutesInsteadOfBeingWipedByReturn()
        {
            var (hero, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            var hc = HeraclesCharge.Of(ilya);
            var blessing = IlyasvielBlessing.Of(ilya);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, new Vector2(400f, 0f)).WithMaster()), "Cast HeraclesCharge (R)");
            Assert.AreEqual(MasterState.Active, ilya.MasterState);
            Assert.Greater(ilya.LockRemaining, 0f);

            // Immediately press F during the 1.95s Heracles summon lock -> must buffer and execute once lock expires.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()), "Pressing F during Heracles lock must buffer");
            Assert.AreEqual(1, sim.QueuedCountForSlot(ilya, 4));

            Run(hc.HoldTime + HeraclesCharge.IlyaSummonLinger + blessing.CastTime + 0.15);
            Assert.IsNotNull(IlyasvielBlessingModifier.Of(hero), "Buffered Ilyasviel F must execute instead of being wiped by ReturnToHolding");
        }

        [Test]
        public void LenCatDash_AllowsCommonSeals_AndLenSwapBlocksTeleportLock_AndKiritsuguBulletClearsOnMasterReturn()
        {
            var (hero, len) = SpawnPair(Loadouts.Ikki, Loadouts.Len);
            var (enemy, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu, team: 1, x: 500f);
            len.MasterUpgraded = true;

            // Summon Len cat and trigger LenCatDash (which sets BlocksActions == true).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.IsTrue(sim.Apply(hero, Order.AttackMove(enemy.Position).WithMaster()));
            Assert.IsTrue(len.HasActionBlocker, "LenCatDash should set ability BlocksActions");
            Assert.IsFalse(len.HasModifierActionBlocker);

            // Common seals (BypassesMasterBusy) MUST still work during LenCatDash.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(3, Vector2.Zero).WithMaster()), "Seal D must work during LenCatDash");
            Assert.IsNotNull(ProtectionModifier.Of(hero));

            // While out of cat form (LenCatDash Pause/Linger), ActiveForm must NOT expose LenSwap.
            Run(0.35);
            if (!len.MasterIsLenCat && len.MasterState == MasterState.Active)
                Assert.AreSame(LenDream.Of(len), sim.ActiveForm(len, 4));

            // Re-summon cat and verify LenSwap rejects when hero is teleport-locked or out of range without burning cat.
            MasterCore.ReturnToHolding(sim, len);
            Run(0.3); // Let Seal D ProtectionModifier expire before applying enemy debuff.
            len.Abilities[4].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.IsTrue(len.MasterIsLenCat);
            var swap = LenSwap.Of(len);
            Assert.AreEqual(2000f, swap.MaxRange, 0.1f, "LenSwap should load max_range 2000 from len.kv.txt");
            len.SnapPosition(hero.Position + new Vector2(swap.MaxRange + 50f, 0f));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()), "LenSwap must reject when cat is beyond MaxRange");
            Assert.IsTrue(len.MasterIsLenCat, "Out-of-range LenSwap must not consume cat");
            Assert.AreEqual(0f, swap.CooldownRemaining, 1e-4f, "Out-of-range LenSwap must not start cooldown");
            len.SnapPosition(hero.Position + new Vector2(swap.MaxRange - 1f, 0f));

            sim.ApplyModifier<TestTeleportLockModifier>(hero, enemy, 2f);
            Assert.IsTrue(hero.IsTeleportLocked);
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()), "LenSwap must reject teleport-locked hero");
            Assert.IsTrue(len.MasterIsLenCat, "Rejected LenSwap must not consume cat");

            // Non-ambush KiritsuguBulletModifier applied to active Master clears when Master returns to holding.
            sim.ApplyModifier<KiritsuguBulletModifier>(len, enemy, 3f);
            Assert.IsTrue(len.IsSilenced);
            MasterCore.ReturnToHolding(sim, len);
            Assert.IsFalse(len.IsSilenced, "Returning Master to holding must clear KiritsuguBulletModifier silence");
        }

        [Test]
        public void Shiro_OptionalUnitTargetOutOfRangeFallsBackToPoint_AndProjectionSwitchAndMoveCancelWork()
        {
            var (hero, shiro) = SpawnPair(Loadouts.Ikki, Loadouts.Shiro);
            var (enemy, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: 1050f);
            shiro.MasterUpgraded = true;
            shiro.MasterMaxMana = 6;
            shiro.MasterMana = 6;
            MasterCoreAbility.Of(shiro).TotalManaSpent = ShiroEvolution.Stage4SpentThreshold;
            ShiroEvolution.Sync(sim, shiro);
            Assert.IsTrue(ShiroEvolution.HasStage(shiro, 7));

            // Stage 7 F cast with enemy UnitTarget beyond EnemyCastRange (900) must fall back to Point-Shot instead of dropping.
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(4, enemy.Id, enemy.Position).WithMaster()),
                "Out-of-range optional unit target must fall back to point-targeted barrage");
            Assert.AreEqual(ShiroCastMode.Point, ShiroSwordBarrage.Of(shiro).ActiveMode);

            // While Shiro is casting F, CanStartProjection must reject cleanly instead of silently failing.
            var proj = ShiroProjection.Of(shiro);
            Assert.IsFalse(proj.CanStartProjection(sim, shiro, ItemId.PigBrick, out string busyReason));
            Assert.AreEqual("МАСТЕР ЗАНЯТ", busyReason);

            Run(ShiroSwordBarrage.Of(shiro).CastTime + 0.1);
            // Start projecting PigBrick, then switch directly to Kaleidoscope without needing Stop first.
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(5, default, (int)ItemId.PigBrick).WithMaster()));
            Assert.AreEqual(ItemId.PigBrick, proj.ActiveItem);
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(5, default, (int)ItemId.Kaleidoscope).WithMaster()),
                "Clicking another item while projecting must switch projection cleanly");
            Assert.AreEqual(ItemId.Kaleidoscope, proj.ActiveItem);

            // NoCancel move preserves projection; normal RMB move cancels projection cleanly.
            Assert.IsFalse(sim.Apply(hero, Order.Move(new Vector2(200f, 0f)).WithMaster().WithNoCancel()));
            Assert.AreSame(proj, shiro.Casting);
            Assert.IsTrue(sim.Apply(hero, Order.Move(new Vector2(200f, 0f)).WithMaster()),
                "Normal move must cancel ShiroProjection despite MasterCastFacingLocked");
            Assert.IsNull(shiro.Casting);
        }

        void StartSnowstormBetween(Unit casterHero, Unit lenMaster, Unit enemyHero)
        {
            lenMaster.MasterUpgraded = true;
            var orb = LenSleepOrb.Of(lenMaster);
            var storm = LenSnowstorm.Of(lenMaster);
            Assert.IsNotNull(orb);
            Assert.IsNotNull(storm);
            storm.CooldownRemaining = 0f;
            var mark = sim.ApplyModifier<LenSleepMarkModifier>(enemyHero, lenMaster, 5f);
            Assert.IsNotNull(mark);
            mark.ViewerTeam = (sbyte)lenMaster.Team;
            int rSlot = SimTest.AbilityIndex<LenSleepOrb>(lenMaster);
            Assert.IsTrue(sim.Apply(casterHero, Order.CastOn(rSlot, enemyHero.Id, enemyHero.Position).WithMaster()),
                "LenSnowstorm recast must cast on marked enemy");
            Assert.AreEqual(LenSnowstormStage.Intro, storm.Stage);
            Run(storm.IntroDuration + 0.1);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);
        }

        [Test]
        public void LenSnowstorm_RoundEndDuringActiveStorm_KeepsHeroesAtSpawn_AndTimerEndReturnsRevivePendingDuelist()
        {
            var spawn0 = new Vector2(-4000f, 0f);
            var spawn1 = new Vector2(4000f, 0f);
            var (h0, len0) = SpawnPair(Loadouts.Ikki, Loadouts.Len, team: 0, x: spawn0.X, y: spawn0.Y);
            var (h1, len1) = SpawnPair(Loadouts.Ikki, Loadouts.Len, team: 1, x: spawn1.X, y: spawn1.Y);
            sim.StartMatch(spawn0, spawn1, captureZoneCenter: Vector2.Zero, startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 0f);

            // Case 1: len0 (master after h0) pulls h1 from mid-map; h1 dies and round ends on the same tick.
            var mid0 = new Vector2(-300f, 200f);
            var mid1 = new Vector2(300f, 200f);
            h0.Position = mid0;
            h1.Position = mid1;
            StartSnowstormBetween(h0, len0, h1);
            var storm0 = LenSnowstorm.Of(len0);
            Assert.AreEqual(LenSnowstormStage.Active, storm0.Stage);

            sim.ForceKill(h1);
            sim.EndRound(0, RoundEndReason.Elimination);
            sim.Step(); // Starts next round via PendingNextRound.

            Assert.AreEqual(LenSnowstormStage.None, storm0.Stage, "Snowstorm must close on round end");
            Assert.Less(Vector2.Distance(h0.Position, spawn0), 300f, "Surviving Len owner must stay at team 0 spawn, not HeroReturnPos");
            Assert.Less(Vector2.Distance(h1.Position, spawn1), 300f, "Killed enemy must respawn at team 1 spawn, not EnemyReturnPos");

            // Case 2: len1 (master ID > both h0 and h1) pulls h0; round ends while both duelists are alive.
            h0.Position = mid0;
            h1.Position = mid1;
            StartSnowstormBetween(h1, len1, h0);
            var storm1 = LenSnowstorm.Of(len1);
            sim.EndRound(-1, RoundEndReason.TimeoutDraw);
            sim.Step();

            Assert.AreEqual(LenSnowstormStage.None, storm1.Stage);
            Assert.Less(Vector2.Distance(h0.Position, spawn0), 300f, "Enemy pulled by higher-ID Len must stay at team 0 spawn");
            Assert.Less(Vector2.Distance(h1.Position, spawn1), 300f, "Higher-ID Len owner must stay at team 1 spawn");

            // Case 3: enemy with pending revive (DanteClock) dies right before the 20s snowstorm expires.
            h0.Position = mid0;
            h1.Position = mid1;
            StartSnowstormBetween(h0, len0, h1);
            Run(storm0.StormDuration - 0.5);
            Assert.AreEqual(LenSnowstormStage.Active, storm0.Stage);
            Assert.IsTrue(sim.TryAddItem(h1, ItemId.DanteClock));
            int clockSlot = h1.FindItemSlot(ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(h1, Order.UseItem(clockSlot, h1.Position)));
            Assert.IsTrue(h1.RoundRevivePending);

            sim.ForceKill(h1, preventRevive: false);
            Assert.IsFalse(h1.IsAlive);
            Assert.IsTrue(h1.RoundRevivePending);

            Run(0.75); // Storm timer expires while h1 is dead waiting for DanteClock revive.
            Assert.AreEqual(LenSnowstormStage.None, storm0.Stage);
            Assert.Less(Vector2.Distance(h1.Position, mid1), 350f, "Dead revive-pending duelist must return from snow arena before reviving");

            Run(ItemCatalog.DanteClockDuration);
            Assert.IsTrue(h1.IsAlive, "DanteClock must revive enemy");
            Assert.Less(Vector2.Distance(h1.Position, mid1), 350f, "Revived duelist must wake up in Fuyuki, not stuck in ZoneSnow");
        }

        [Test]
        public void LenSnowstorm_SuspendsCaptureZone_WhenOpposingTeamHasNoLiveHeroOutside_AndRoundTripsSnapshots()
        {
            var spawn0 = new Vector2(-4000f, 0f);
            var spawn1 = new Vector2(4000f, 0f);
            var (h0a, len0) = SpawnPair(Loadouts.Ikki, Loadouts.Len, team: 0, x: spawn0.X, y: spawn0.Y);
            var (h0b, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 0, x: spawn0.X - 100f, y: spawn0.Y);
            var (h1a, len1) = SpawnPair(Loadouts.Ikki, Loadouts.Len, team: 1, x: spawn1.X, y: spawn1.Y);
            var (h1b, _) = SpawnPair(Loadouts.Ikki, Loadouts.Rin, team: 1, x: spawn1.X + 100f, y: spawn1.Y);
            sim.StartMatch(spawn0, spawn1, captureZoneCenter: Vector2.Zero, startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 0f);

            // 2v2 with both enemies alive: Len pulls h1a, h0b stands in zone, h1b is alive outside -> capture works.
            h0a.Position = new Vector2(-1800f, 0f);
            h1a.Position = new Vector2(-1500f, 0f);
            h0b.Position = Vector2.Zero;
            h1b.Position = new Vector2(2600f, 0f);

            StartSnowstormBetween(h0a, len0, h1a);
            Assert.IsFalse(sim.Rounds.ZoneCaptureSuspended, "Capture must stay enabled while another live enemy remains outside");
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            float progBefore = sim.Rounds.ZoneProgress0;
            Run(1.0);
            Assert.Greater(sim.Rounds.ZoneProgress0, progBefore + 0.5f, "Teammate must capture while a 2nd enemy is alive outside");

            // Kill the 2nd enemy outside during the storm -> last enemy is isolated in Len arena -> capture suspends.
            sim.ForceKill(h1b);
            Run(0.1);
            Assert.IsTrue(sim.Rounds.ZoneCaptureSuspended, "Capture must suspend when no live enemies remain outside Len arena");
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            float progPaused = sim.Rounds.ZoneProgress0;
            Run(2.0);
            Assert.AreEqual(progPaused, sim.Rounds.ZoneProgress0, 1e-4f, "Teammate must NOT gain capture progress while last enemy is in Len arena");

            // Snapshot round-trip preserves ZoneCaptureSuspended bit identically.
            var bytes = SimTest.Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            SimTest.Restore(mirror, bytes);
            Assert.IsTrue(mirror.Rounds.ZoneCaptureSuspended);
            Assert.IsFalse(mirror.Rounds.IsCaptureZoneActive);
            CollectionAssert.AreEqual(bytes, SimTest.Snapshot(mirror));

            // Once Len's snowstorm ends, capture resumes from saved progress.
            var storm0 = LenSnowstorm.Of(len0);
            Run(storm0.StormRemaining + 0.2);
            Assert.AreEqual(LenSnowstormStage.None, storm0.Stage);
            Assert.IsFalse(sim.Rounds.ZoneCaptureSuspended);
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            Run(1.0);
            Assert.Greater(sim.Rounds.ZoneProgress0, progPaused + 0.5f, "Capture must resume after snowstorm ends");

            // Anti-abuse: sole surviving Team 1 hero (h1a with Master Len) pulls one of two live Team 0 heroes into own arena.
            // Team 0 still has h0b alive outside -> capture must NOT be suspended!
            h0a.Position = new Vector2(-1800f, 0f);
            h1a.Position = new Vector2(-1500f, 0f);
            h0b.Position = Vector2.Zero;
            StartSnowstormBetween(h1a, len1, h0a);
            Assert.IsFalse(sim.Rounds.ZoneCaptureSuspended, "Outnumbered Len pulling 1 of 2 enemies must not freeze enemy zone capture");
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            float progAntiAbuse = sim.Rounds.ZoneProgress0;
            Run(1.0);
            Assert.Greater(sim.Rounds.ZoneProgress0, progAntiAbuse + 0.5f);

            // Reverse order: 1st enemy is ALREADY dead before Len pulls the 2nd (last) enemy -> capture suspends immediately,
            // and round timeout/overtime holds while the last enemy is trapped in Len's arena.
            h0b.Position = new Vector2(-3000f, 0f);
            var storm1 = LenSnowstorm.Of(len1);
            Run(storm1.StormRemaining + 0.2);
            Assert.AreEqual(LenSnowstormStage.None, storm1.Stage);
            Assert.IsFalse(h1b.IsAlive);
            h0a.Position = new Vector2(-1800f, 0f);
            h1a.Position = new Vector2(-1500f, 0f);
            h0b.Position = Vector2.Zero;
            StartSnowstormBetween(h0a, len0, h1a);
            Assert.IsTrue(sim.Rounds.ZoneCaptureSuspended, "Capture must suspend immediately when 1st enemy died before Len pulled 2nd enemy");
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            float progBeforeOvertime = sim.Rounds.ZoneProgress0;
            sim.Rounds.Remaining = 0.05f;
            Run(4.0);
            Assert.IsTrue(sim.Rounds.Active, "Round must not end by TimeoutZone while Len holds the last enemy in her arena");
            Assert.IsTrue(sim.Rounds.OvertimeActive, "Overtime must hold while capture is suspended by Len Snowstorm");
            Assert.AreEqual(progBeforeOvertime, sim.Rounds.ZoneProgress0, 1e-4f, "Zone progress must stay frozen during suspended overtime");
        }

        [Test]
        public void LenSnowstorm_BlockedDuringRound10MansionAndPepsimanRace()
        {
            var nav = TestData.FuyukiNav();
            sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;

            var shiki = sim.Spawn(0, Vector2.Zero, 2000f, 340f, Loadouts.TohnoShiki);
            var len0 = sim.SpawnMaster(shiki, Loadouts.Len);
            len0.MasterUpgraded = true;
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);

            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = 50; d.NanayaBaseStacks = 50; d.EnterSchizoRoute(sim, shiki);

            sim.StartTohnoMansionEventRound(showBriefing: false);
            sim.Rounds.BuyTimeRemaining = 0f;
            var mark1 = sim.ApplyModifier<LenSleepMarkModifier>(enemy, len0, 10f, bypassInvulnerability: true);
            mark1.ViewerTeam = (sbyte)len0.Team;
            var storm = LenSnowstorm.Of(len0);
            Assert.IsFalse(storm.CanCast(sim, len0), "Len Snowstorm must be blocked during Round 10 Mansion Event.");
            Assert.IsFalse(storm.CanTarget(sim, len0, CastTarget.On(enemy)));

            sim.StartPepsimanEventRound(showBriefing: false);
            sim.SkipPepsimanStartDelay();
            var mark2 = sim.ApplyModifier<LenSleepMarkModifier>(enemy, len0, 10f, bypassInvulnerability: true);
            mark2.ViewerTeam = (sbyte)len0.Team;
            Assert.IsFalse(storm.CanCast(sim, len0), "Len Snowstorm must be blocked during Round 12 Pepsiman Race.");
        }

        [Test]
        public void LenSnowstorm_ComboKillAndTimerOverrun_HoldsArenaUntilComboEndsThenReturnsSurvivorToFuyuki()
        {
            var nav = TestData.FuyukiNav();
            sim = new Simulation(nav: nav);

            // Case 1: Enemy with Master Len pulls Tohno Shiki into Snowstorm; Tohno kills enemy with 23 s Nanaya G
            // (exceeds 20 s storm timer AND has a 0.90 s post-kill tail that anchors caster to CasterAnchorPos).
            var enemyPos = nav.NearestFree(new Vector2(-200f, 150f), MapNavGrid.ZoneArena);
            var tohnoPos = nav.NearestFree(new Vector2(200f, 150f), MapNavGrid.ZoneArena);
            var enemy = sim.Spawn(0, enemyPos, 2000f, 340f, Loadouts.Ikki);
            var len0 = sim.SpawnMaster(enemy, Loadouts.Len);
            var tohno = sim.Spawn(1, tohnoPos, 2000f, 340f, Loadouts.TohnoShiki);
            sim.SpawnMaster(tohno, Loadouts.Rin);

            StartSnowstormBetween(enemy, len0, tohno);
            var storm = LenSnowstorm.Of(len0);
            Assert.AreEqual(MapNavGrid.ZoneSnow, nav.ZoneId(tohno.Position.X, tohno.Position.Y));

            // Switch Tohno to Nanaya stance and cast NanayaCombo (G4) at lethal HP.
            var d = TohnoShikiD.Of(tohno);
            d.NanayaStance = true;
            var nanayaG = NanayaCombo.Of(tohno);
            Assert.IsNotNull(nanayaG);
            int gSlot = SimTest.AbilityIndex<NanayaCombo>(tohno);

            enemy.Health = 120f;
            tohno.Position = nav.NearestFree(enemy.Position + new Vector2(120f, 0f), MapNavGrid.ZoneSnow);
            Assert.IsTrue(sim.Apply(tohno, Order.CastOn(gSlot, enemy.Id, enemy.Position)),
                "Nanaya G must start inside Len Snowstorm");
            Run(nanayaG.CastTime + 0.25);
            Assert.IsTrue(nanayaG.Active, "Nanaya G cutscene must be active");

            // Advance past the 20 s Snowstorm timer while Nanaya G is still running: storm must hold open and snapshot cleanly.
            Run(storm.StormDuration + 0.5);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage,
                "Snowstorm must stay active while Nanaya G is running past the 20 s timer");
            Assert.AreEqual(0f, storm.StormRemaining, 1e-4f);
            Assert.IsTrue(nanayaG.Active, "Snowstorm timer must never cancel an active G combo");
            Assert.AreEqual(MapNavGrid.ZoneSnow, nav.ZoneId(tohno.Position.X, tohno.Position.Y));

            var snap = SimTest.Snapshot(sim);
            var mirror = new Simulation(isAuthority: false, nav: nav);
            SimTest.Restore(mirror, snap);
            Assert.AreEqual(LenSnowstormStage.Active, LenSnowstorm.Of(mirror.GetUnit(len0.Id)).Stage);

            // Step to completion of Nanaya G (kills enemy at 22.10 s, finishes post-kill tail at 23.00 s).
            Run(4.0);
            Assert.IsFalse(enemy.IsAlive, "Nanaya G must kill Len's hero");
            Assert.IsFalse(nanayaG.Active, "Nanaya G must finish cleanly");
            Assert.AreEqual(LenSnowstormStage.None, storm.Stage,
                "Snowstorm must close once Nanaya G finishes");
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(tohno.Position.X, tohno.Position.Y),
                "Tohno must return to Fuyuki instead of staying trapped in ZoneSnow");
            Assert.Less(Vector2.Distance(tohno.Position, tohnoPos), 350f,
                "Tohno must return near his pre-storm Fuyuki position");

            // Case 2: True Tohno G (4.20 s) cast with < 2 s left on Snowstorm kills enemy after 20 s boundary.
            sim = new Simulation(nav: nav);
            enemy = sim.Spawn(0, enemyPos, 2000f, 340f, Loadouts.Ikki);
            len0 = sim.SpawnMaster(enemy, Loadouts.Len);
            tohno = sim.Spawn(1, tohnoPos, 2000f, 340f, Loadouts.TohnoShiki);
            sim.SpawnMaster(tohno, Loadouts.Rin);
            TohnoShikiD.Of(tohno).CompleteEvolution(sim, tohno, TohnoEvolution.TrueTohno);

            StartSnowstormBetween(enemy, len0, tohno);
            storm = LenSnowstorm.Of(len0);
            Run(storm.StormDuration - 1.5);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);

            var trueG = TrueTohnoCombo.Of(tohno);
            Assert.IsNotNull(trueG);
            int trueGSlot = SimTest.AbilityIndex<TrueTohnoCombo>(tohno);
            enemy.Health = enemy.MaxHealth * 0.2f; // Below execute threshold
            tohno.Position = nav.NearestFree(enemy.Position + new Vector2(120f, 0f), MapNavGrid.ZoneSnow);
            Assert.IsTrue(sim.Apply(tohno, Order.CastOn(trueGSlot, enemy.Id, enemy.Position)),
                "True Tohno G must start inside Len Snowstorm");
            Run(trueG.CastTime + 2.0); // Past 20 s storm timer, mid-cutscene
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage,
                "Snowstorm must stay active through True Tohno G cutscene past 20 s timer");
            Assert.IsTrue(trueG.Active);

            Run(trueG.TotalDuration);
            Assert.IsFalse(enemy.IsAlive, "True Tohno G must execute Len's hero");
            Assert.IsFalse(trueG.Active);
            Assert.AreEqual(LenSnowstormStage.None, storm.Stage);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(tohno.Position.X, tohno.Position.Y),
                "True Tohno must return to Fuyuki after killing Len's hero with G");

            // Case 3: Pure Nanaya G (2.72 s counter cutscene) triggered with < 1 s left on Snowstorm kills enemy after 20 s boundary.
            sim = new Simulation(nav: nav);
            enemy = sim.Spawn(0, enemyPos, 2000f, 340f, Loadouts.Ikki);
            len0 = sim.SpawnMaster(enemy, Loadouts.Len);
            tohno = sim.Spawn(1, tohnoPos, 2000f, 340f, Loadouts.TohnoShiki);
            sim.SpawnMaster(tohno, Loadouts.Rin);
            TohnoShikiD.Of(tohno).CompleteEvolution(sim, tohno, TohnoEvolution.PureNanaya);

            StartSnowstormBetween(enemy, len0, tohno);
            storm = LenSnowstorm.Of(len0);
            Run(storm.StormDuration - 0.8);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);

            var pureG = PureNanayaCombo.Of(tohno);
            Assert.IsNotNull(pureG);
            int gHudSlot = Loadouts.Slots(Loadouts.TohnoShiki)[7];
            Assert.AreSame(pureG, sim.ActiveForm(tohno, gHudSlot));
            enemy.Health = 120f;
            tohno.Position = nav.NearestFree(enemy.Position + new Vector2(120f, 0f), MapNavGrid.ZoneSnow);
            Assert.IsTrue(sim.Apply(tohno, Order.Cast(gHudSlot, tohno.Position)),
                "Pure Nanaya G stance must start inside Len Snowstorm");
            Assert.IsTrue(pureG.IsStanceActive);
            sim.ApplyDamage(enemy, tohno, pureG.CounterMinDamage + 25f);
            Assert.IsTrue(pureG.IsCutsceneStage, "Pure Nanaya G counter cutscene must trigger");

            Run(1.2); // Past 20 s storm timer, mid-cutscene
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage,
                "Snowstorm must stay active through Pure Nanaya G cutscene past 20 s timer");
            Assert.IsTrue(pureG.IsCutsceneStage);

            Run(pureG.TotalDuration);
            Assert.IsFalse(enemy.IsAlive, "Pure Nanaya G must kill Len's hero");
            Assert.IsFalse(pureG.Active);
            Assert.AreEqual(LenSnowstormStage.None, storm.Stage);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(tohno.Position.X, tohno.Position.Y),
                "Pure Nanaya must return to Fuyuki after killing Len's hero with G");

            // Case 4: Post-kill combo hold with plenty of storm remaining (Lei Heng G FinisherHold + OriginZone settle).
            sim = new Simulation(nav: nav);
            enemy = sim.Spawn(0, enemyPos, 2000f, 340f, Loadouts.Ikki);
            len0 = sim.SpawnMaster(enemy, Loadouts.Len);
            var leiHeng = sim.Spawn(1, tohnoPos, 2000f, 340f, Loadouts.LeiHeng);
            sim.SpawnMaster(leiHeng, Loadouts.Rin);

            StartSnowstormBetween(enemy, len0, leiHeng);
            storm = LenSnowstorm.Of(len0);
            var lhG = LeiHengCombo.Of(leiHeng);
            Assert.IsNotNull(lhG);
            int lhGSlot = SimTest.AbilityIndex<LeiHengCombo>(leiHeng);
            enemy.Health = 80f;
            leiHeng.Position = nav.NearestFree(enemy.Position + new Vector2(180f, 0f), MapNavGrid.ZoneSnow);
            Assert.IsTrue(sim.Apply(leiHeng, Order.Cast(lhGSlot, enemy.Position)),
                "Lei Heng G must start inside Len Snowstorm");

            Run(12.0);
            Assert.IsFalse(enemy.IsAlive, "Lei Heng G must kill Len's hero");
            Assert.IsFalse(lhG.Active);
            Assert.AreEqual(LenSnowstormStage.None, storm.Stage);
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(leiHeng.Position.X, leiHeng.Position.Y),
                "Lei Heng must return to Fuyuki instead of being snapped back to ZoneSnow by FinisherHold OriginZone settle");
        }

        [Test]
        public void DarkSakura_StartsUpgradedByDefault_DevoursOwnGrailShardsForMaxMana_PreservesYellowTalent_AndRemovesRScaling()
        {
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: -1200f);
            var (enemy, rin) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: 1200f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var slots = Loadouts.Slots(Loadouts.DarkSakura);
            Assert.AreEqual(4, slots[4], "Dark Sakura F (Shadow Giant) is at ability index 4 (unlocked at Stage 2)");
            Assert.AreEqual(8, slots[5], "Dark Sakura R maps to DarkSakuraDevourCorpse at ability index 8");
            Assert.IsNotNull(DarkSakuraShadowGiant.Of(sakura));
            Assert.IsFalse(sim.IsSlotVisible(sakura, 4), "Shadow Giant F must stay hidden before Stage 2");
            Assert.IsNotNull(DarkSakuraCorruption.Of(sakura));
            Assert.IsNotNull(DarkSakuraDevourCorpse.Of(sakura));
            Assert.AreSame(DarkSakuraDevourCorpse.Of(sakura), sim.ActiveForm(sakura, 8), "Before Stage 3, R slot resolves to Corpse Devour");

            Assert.IsTrue(sakura.MasterUpgraded, "Dark Sakura must start upgraded by default");
            Assert.IsFalse(rin.MasterUpgraded, "Other Masters must not start upgraded by default");
            Assert.AreEqual(5, sakura.MasterMaxMana);
            Assert.AreEqual(0, MasterCoreAbility.Of(sakura).DevouredGrailShards);

            // Advance to Round 6 (Holy Grail grant round): Dark Sakura devours her player's shard (+1 max seal & +1 seal),
            // hero still receives Round 6 Yellow Talent, while enemy (Rin) receives their Grail shard normally!
            for (int r = 2; r <= RoundState.GrailGrantRound; r++)
            {
                sim.EndRound(-1);
                sim.Step();
            }
            Assert.AreEqual(RoundState.GrailGrantRound, sim.Rounds.RoundNumber);
            Assert.AreEqual(0, hero.GrailShards, "Dark Sakura must immediately devour her player's Grail shard");
            Assert.IsTrue(hero.GrailYellowTalentGranted, "Hero paired with Dark Sakura must still receive Round 6 Yellow Talent");
            Assert.AreEqual(1, hero.YellowTalentCurrency);
            Assert.AreEqual(1, MasterCoreAbility.Of(sakura).DevouredGrailShards);
            Assert.AreEqual(6, sakura.MasterMaxMana, "Devouring 1 Grail shard must raise Dark Sakura's max seals from 5 to 6");
            Assert.AreEqual(6, sakura.MasterMana, "Devouring a shard must also grant +1 seal");
            Assert.IsFalse(sim.SpendHolyGrailShard(hero, RoundState.BoonStats), "Dark Sakura's player cannot spend Grail boons");
            Assert.AreEqual(1, enemy.GrailShards, "Other players must still receive their own Grail shards normally");

            // Verify R scaling on DarkSakuraCorruption is stripped even with 3 devoured shards.
            sim.AddHolyGrailShards(hero, 2);
            Assert.AreEqual(3, MasterCoreAbility.Of(sakura).DevouredGrailShards);
            Assert.AreEqual(8, sakura.MasterMaxMana);
            var corr = DarkSakuraCorruption.Of(sakura);
            Assert.AreEqual(0f, corr.EffectiveStatBonusPct(sakura), 1e-4f, "Grail shard stat scaling on R must be removed");
            Assert.AreEqual(corr.UpgradedHpDecayPctPerSec, corr.EffectiveDecayPctPerSec(sakura), 1e-4f, "Grail shard decay scaling on R must be removed");

            // Switching enemy (holding 1 unspent shard) to Dark Sakura devours that shard immediately;
            // switching Dark Sakura away to Rin clears Dark Sakura's default upgrade cleanly.
            sim.SetMasterLoadout(rin, Loadouts.DarkSakura);
            Assert.IsTrue(rin.MasterUpgraded);
            Assert.AreEqual(0, enemy.GrailShards);
            Assert.AreEqual(1, MasterCoreAbility.Of(rin).DevouredGrailShards);
            Assert.AreEqual(6, rin.MasterMaxMana);

            sim.SetMasterLoadout(sakura, Loadouts.Rin);
            Assert.IsFalse(sakura.MasterUpgraded, "Switching away from Dark Sakura must not leak default MasterUpgraded");
            Assert.AreEqual(MasterCore.DefaultMaxMana(Loadouts.Rin), sakura.MasterMaxMana);
        }

        [Test]
        public void DarkSakuraR_DevourCorpse_Heals50PctGradually_RestoresOneMana_AddsCorpseMaxHpStageDamage_WorksOnAllyAndEnemyOnce()
        {
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var (allyHero, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 0, x: 240f);
            var enemy = sim.Spawn(1, new Vector2(380f, 0f), 2000f, 300f, Loadouts.MetalBat);
            IkkiD.Of(hero).Radius = 0f;

            var devour = DarkSakuraDevourCorpse.Of(sakura);
            var corr = DarkSakuraCorruption.Of(sakura);
            Assert.IsNotNull(devour);
            Assert.IsNotNull(corr);
            int devourIdx = Loadouts.Slots(Loadouts.DarkSakura)[5];
            Assert.AreEqual(8, devourIdx);
            Assert.AreSame(devour, sakura.Abilities[devourIdx]);
            Assert.AreSame(devour, sim.ActiveForm(sakura, devourIdx));

            // Cannot cast R when no hero corpse exists
            Assert.IsFalse(devour.HasAnyDevourableCorpse(sim, sakura));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(devourIdx, enemy.Position).WithMaster()));

            // Kill enemy hero before Stage 3: R stays manual DevourCorpse (no auto-devour, no soul capture)
            sim.ApplyDamage(hero, enemy, 5000f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsFalse(enemy.CorpseDevoured);
            float dmgBeforeDevour = sim.Rounds.AngraMainyu.SharedSakuraDamage;

            hero.Health = hero.MaxHealth * 0.20f;
            float hpBefore = hero.Health;
            sakura.MasterMana = 0;

            // Cast R on enemy corpse (within snap radius)
            Assert.IsTrue(sim.Apply(hero, Order.Cast(devourIdx, enemy.Position + new Vector2(50f, 15f)).WithMaster()));
            Assert.AreEqual(enemy.Id, devour.TargetCorpseUnitId);
            Assert.AreEqual(MasterState.Active, sakura.MasterState);

            // Killing + devouring 1 enemy (4,000) stays below 1-Sakura Stage 2 (5,000); mana restores +1.
            Run(devour.CastTime + 0.05);
            Assert.IsTrue(enemy.CorpseDevoured, "Devoured enemy corpse must be flagged CorpseDevoured");
            Assert.AreEqual(1, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(devour.ManaRestore, sakura.MasterMana, "Devouring a corpse must restore +1 Master mana (not full)");
            Assert.AreEqual(dmgBeforeDevour + enemy.MaxHealth,
                sim.Rounds.AngraMainyu.SharedSakuraDamage, 0.5f, "Devouring a corpse must add that corpse's MaxHealth to shared Sakura stage damage");

            var healMod = DarkSakuraDevourHealModifier.Of(hero);
            Assert.IsNotNull(healMod, "Hero must receive gradual 50% max HP heal modifier");
            Assert.Less(hero.Health, hpBefore + hero.MaxHealth * 0.15f, "Heal must be gradual, not instant");

            // After full 5 s HoT duration, hero recovers +50% max HP!
            Run(devour.HealDuration + 0.10);
            Assert.IsNull(DarkSakuraDevourHealModifier.Of(hero));
            Assert.AreEqual(hpBefore + hero.MaxHealth * 0.50f, hero.Health, 2f, "Gradual heal must total 50% of hero max HP");

            // Same corpse cannot be devoured a second time!
            devour.CooldownRemaining = 0f;
            Assert.IsFalse(devour.IsDevourableCorpse(sim, sakura, enemy));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(devourIdx, enemy.Position).WithMaster()));

            // Devouring a fallen ALLY corpse works too — and if +allyHero.MaxHealth crosses 1-Sakura Stage 2 (5,000), +1 mana fills into the NEW +1 max mana!
            var killer = sim.Spawn(1, new Vector2(620f, 0f), 2000f, 300f, Loadouts.Ikki);
            sim.ApplyDamage(killer, allyHero, 5000f);
            Assert.IsFalse(allyHero.IsAlive);
            float stage2Target = sim.Rounds.AngraMainyu.StageThreshold(2) - allyHero.MaxHealth * 0.5f;
            if (sim.Rounds.AngraMainyu.SharedSakuraDamage < stage2Target)
                sim.AddSakuraStageDamage(stage2Target - sim.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
            Assert.AreEqual(1, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(5, sakura.MasterMaxMana);
            sakura.MasterMana = 5;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(devourIdx, allyHero.Position).WithMaster()));
            Run(devour.CastTime + 0.05);
            Assert.IsTrue(allyHero.CorpseDevoured, "Fallen ally corpse must also be devourable");
            Assert.AreEqual(2, sim.Rounds.AngraMainyu.SakuraStage, "Devour +MaxHealth crossing 1-Sakura Stage 2 (5,000) must reach Stage 2");
            Assert.AreEqual(6, sakura.MasterMaxMana, "Stage 2 must immediately grant +1 max mana");
            Assert.AreEqual(6, sakura.MasterMana, "+1 mana restore must fit into the new Stage-Up max mana without overflowing");
        }

        [Test]
        public void DarkSakura_Stage3_SwapsRToGrailCorruption_TargetsAnyEnemyOrAllyCorpse_AndCountsAsDevour()
        {
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var (allyHero, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 0, x: 300f);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2200f, 300f, Loadouts.MetalBat);
            IkkiD.Of(hero).Radius = 0f;

            var corr = DarkSakuraCorruption.Of(sakura);
            int rIdx = Loadouts.Slots(Loadouts.DarkSakura)[5];

            // Reach 1-Sakura Stage 3 (15,000): R switches from DevourCorpse -> GrailCorruption!
            float stage3Thr = sim.Rounds.AngraMainyu.StageThreshold(3);
            Assert.AreEqual(AngraMainyuEventState.StageThresholds[2], stage3Thr, 0.01f, "1-Sakura thresholds must equal the 1-Sakura baseline");
            sim.AddSakuraStageDamage(stage3Thr - 200f, sakura);
            Assert.AreEqual(2, sim.Rounds.AngraMainyu.SakuraStage);
            sim.AddSakuraStageDamage(200f, sakura);
            Assert.AreEqual(3, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked);
            Assert.AreSame(corr, sim.ActiveForm(sakura, rIdx), "Stage 3 must switch R slot to DarkSakuraCorruption");

            // Enemy killed by ALLY (not Sakura's player!) — no personal kill required, just target the corpse directly!
            sim.ApplyDamage(allyHero, enemy, 5000f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsFalse(enemy.CorpseDevoured);

            // Wait briefly: no auto-devour should occur
            Run(0.30);
            Assert.IsFalse(enemy.CorpseDevoured, "Auto-devour is removed; corpses must remain until R is cast");

            // Cannot cast R on empty ground away from any corpse
            Assert.IsFalse(sim.Apply(hero, Order.Cast(rIdx, new Vector2(-400f, 400f)).WithMaster()),
                "Stage 3 R must require targeting a dead Servant corpse");

            // Cast R directly on the enemy corpse -> raises corrupted enemy under Sakura's control AND counts as devouring it!
            hero.Health = hero.MaxHealth * 0.25f;
            sakura.MasterMana = 0;
            float dmgBeforeEnemyRaise = sim.Rounds.AngraMainyu.SharedSakuraDamage;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemy.Position + new Vector2(40f, 10f)).WithMaster()),
                "Stage 3 R must target an enemy corpse killed by anyone");
            Assert.AreSame(corr, sakura.Casting);
            Assert.AreEqual(enemy.Id, corr.PendingCorpseUnitId);
            Assert.IsFalse(corr.LastCastWasAllyRaise);

            Run(corr.CastTime + 0.05);
            Assert.IsTrue(enemy.CorpseDevoured, "Raising an enemy corpse via R must count as devouring it");
            Assert.AreEqual(dmgBeforeEnemyRaise + enemy.MaxHealth, sim.Rounds.AngraMainyu.SharedSakuraDamage, 0.5f,
                "Raising an enemy corpse via R must add that corpse's MaxHealth to shared Sakura stage damage");
            Assert.AreEqual(DarkSakuraDevourCorpse.DefaultManaRestore, sakura.MasterMana, "Raising a corpse via R must restore +1 Master Command Seal mana");
            Assert.IsNotNull(DarkSakuraDevourHealModifier.Of(hero), "Raising a corpse via R must apply the gradual 50% max HP heal");

            var summonedEnemy = corr.GetActiveSummon(sim);
            Assert.IsNotNull(summonedEnemy, "Stage 3 R must summon the corrupted enemy Servant");
            Assert.AreEqual(Loadouts.MetalBat, summonedEnemy.Loadout);
            Assert.AreEqual(hero.Id, summonedEnemy.CompanionControllerHeroId, "Corrupted enemy must be controlled by Dark Sakura's player");
            Assert.LessOrEqual(corr.CooldownRemaining, corr.Cooldown + 0.1f, "Enemy raise must use the short enemy cooldown");

            // Same corpse cannot be raised/devoured a second time!
            corr.CooldownRemaining = 0f;
            Assert.IsFalse(corr.IsRaisableCorpse(sim, sakura, enemy));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(rIdx, enemy.Position).WithMaster()));

            // Raising a fallen ALLY corpse via R gives control to the ally, uses AllyRaiseCooldown, AND also counts as devouring it!
            var killer = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
            sim.ApplyDamage(killer, allyHero, 5000f);
            Assert.IsFalse(allyHero.IsAlive);
            sakura.MasterMana = 0;
            float dmgBeforeAllyRaise = sim.Rounds.AngraMainyu.SharedSakuraDamage;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, allyHero.Position).WithMaster()));
            Assert.IsTrue(corr.LastCastWasAllyRaise);
            Run(corr.CastTime + 0.05);

            Assert.IsTrue(allyHero.CorpseDevoured, "Raising an ally corpse via R must also count as devouring it");
            Assert.AreEqual(dmgBeforeAllyRaise + allyHero.MaxHealth, sim.Rounds.AngraMainyu.SharedSakuraDamage, 0.5f,
                "Raising an ally corpse via R must add the ally's MaxHealth to shared Sakura stage damage");
            Assert.AreEqual(DarkSakuraDevourCorpse.DefaultManaRestore, sakura.MasterMana);
            var raisedAlly = corr.GetActiveSummon(sim);
            Assert.IsNotNull(raisedAlly);
            Assert.AreEqual(allyHero.Id, raisedAlly.CompanionControllerHeroId);
            Assert.IsFalse(CorruptedHeroModifier.Of(raisedAlly).AllowDeadAllyControl,
                "Raising an ally's own corpse must stay exclusively controlled by that ally");
            Assert.Greater(corr.CooldownRemaining, corr.Cooldown + 10f, "Ally raise must apply AllyRaiseCooldown");
        }

        [Test]
        public void DarkSakura_Stage4_HalvesRCooldowns_AndAllowsDeadAllyToControlRaisedEnemyCorpse()
        {
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var (allyA, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 0, x: 220f);
            var (allyB, _) = SpawnPair(Loadouts.LiShuwen, Loadouts.Rin, team: 0, x: 320f);
            var enemy1 = sim.Spawn(1, new Vector2(360f, 0f), 2200f, 300f, Loadouts.MetalBat);
            var killer = sim.Spawn(1, new Vector2(800f, 0f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(hero).Radius = 0f;

            var corr = DarkSakuraCorruption.Of(sakura);
            int rIdx = Loadouts.Slots(Loadouts.DarkSakura)[5];

            // Reach Stage 4: enemy CD halves (60 -> 30 s) and ally CD halves (150 -> 75 s)
            sim.AddSakuraStageDamage(sim.Rounds.AngraMainyu.StageThreshold(4), sakura);
            Assert.AreEqual(4, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsGrailCorruptionCooldownReduced);
            Assert.AreEqual(corr.Stage4Cooldown, corr.EffectiveEnemyCooldown(sim), 1e-3f);
            Assert.AreEqual(corr.Stage4AllyRaiseCooldown, corr.EffectiveAllyCooldown(sim), 1e-3f);

            // Kill enemy1 and allyA; allyB remains alive
            sim.ApplyDamage(hero, enemy1, 5000f);
            sim.ApplyDamage(killer, allyA, 5000f);
            Assert.IsFalse(enemy1.IsAlive);
            Assert.IsFalse(allyA.IsAlive);
            Assert.IsTrue(allyB.IsAlive);

            // Raise enemy1 corpse at Stage 4 -> uses Stage4Cooldown (~30 s)
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemy1.Position).WithMaster()));
            Run(corr.CastTime + 0.05);
            var summon = corr.GetActiveSummon(sim);
            Assert.IsNotNull(summon);
            Assert.AreEqual(corr.Stage4Cooldown - corr.CastTime, corr.CooldownRemaining, 0.25f,
                "Stage 4 enemy raise must apply Stage4Cooldown (30 s)");
            Assert.IsTrue(CorruptedHeroModifier.Of(summon).AllowDeadAllyControl);

            // Alive allyB does NOT share control; dead allyA AND Sakura's player BOTH control the raised enemy!
            Assert.AreSame(summon, sim.GetControlledCompanion(hero), "Sakura's player must retain control of raised enemy");
            Assert.AreSame(summon, sim.GetControlledCompanion(allyA), "Dead ally must also be able to control raised enemy");
            Assert.IsNull(sim.GetControlledCompanion(allyB), "Alive ally must keep controlling their own hero");

            // Dead allyA can issue companion move orders to the raised enemy!
            Vector2 moveGoal = summon.Position + new Vector2(0f, 350f);
            Assert.IsTrue(sim.Apply(allyA, Order.Move(moveGoal).WithCompanion()),
                "Dead ally must be able to move the raised enemy via companion order");
            Run(0.25);
            Assert.Greater(summon.Position.Y, 30f, "Raised enemy must execute orders issued by dead ally");

            // Snapshot round-trip preserves AllowDeadAllyControl and dead-ally companion lookup!
            var mirror = SimTest.RoundTrip(sim);
            var mSummon = mirror.GetUnit(summon.Id);
            Assert.IsTrue(CorruptedHeroModifier.Of(mSummon).AllowDeadAllyControl);
            Assert.AreSame(mSummon, mirror.GetControlledCompanion(mirror.GetUnit(allyA.Id)));

            // Co-controlling a raised enemy must NOT prevent raising dead allyA's own corpse!
            Assert.IsTrue(corr.IsRaisableCorpse(sim, sakura, allyA),
                "Dead ally co-controlling an enemy summon must still have their own corpse raisable");

            // Raise dead allyA's own corpse at Stage 4 -> uses Stage4AllyRaiseCooldown (~75 s) and locks exclusive control to allyA
            corr.CooldownRemaining = 0f;
            sim.ApplyDamage(killer, allyB, 5000f); // Now allyB is also dead
            Assert.IsFalse(allyB.IsAlive);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, allyA.Position).WithMaster()));
            Run(corr.CastTime + 0.05);
            Assert.AreEqual(corr.Stage4AllyRaiseCooldown - corr.CastTime, corr.CooldownRemaining, 0.25f,
                "Stage 4 ally raise must apply Stage4AllyRaiseCooldown (75 s)");
            var raisedAllyA = corr.GetActiveSummon(sim);
            Assert.IsNotNull(raisedAllyA);
            Assert.AreSame(raisedAllyA, sim.GetControlledCompanion(allyA), "Raised ally must control their own raised body");
            Assert.IsNull(sim.GetControlledCompanion(allyB), "Another dead ally must NOT hijack a dedicated raised ally body");
        }

        [Test]
        public void DarkSakura_R_CorruptedTohno_DoesNotAutoEvolveIntoPureNanayaOnRound10Plus()
        {
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var enemyTohno = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.TohnoShiki);
            IkkiD.Of(hero).Radius = 0f;

            sim.Rounds.Enabled = true;
            sim.Rounds.Active = true;
            sim.Rounds.RoundNumber = TohnoShikiD.DefaultAutoEvolutionRound;
            sim.AddSakuraStageDamage(sim.Rounds.AngraMainyu.StageThreshold(3), sakura);

            sim.ApplyDamage(hero, enemyTohno, 5000f);
            Assert.IsFalse(enemyTohno.IsAlive);

            var corr = DarkSakuraCorruption.Of(sakura);
            int rIdx = Loadouts.Slots(Loadouts.DarkSakura)[5];
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemyTohno.Position).WithMaster()));
            Run(corr.CastTime + 0.5);

            var summon = corr.GetActiveSummon(sim);
            Assert.IsNotNull(summon);
            Assert.IsTrue(summon.IsCorruptedHero);
            var td = TohnoShikiD.Of(summon);
            Assert.IsNotNull(td);
            Assert.AreEqual(TohnoEvolution.None, td.Evolution,
                "Corrupted Tohno summoned on Round >= AutoEvolutionRound must NOT auto-evolve into Pure Nanaya");
            Assert.IsFalse(td.IsPureNanayaAwakening,
                "Corrupted Tohno must NOT enter the Pure Nanaya awakening cutscene");
            Assert.IsFalse(td.NanayaStance, "Corrupted Tohno must start in base Tohno stance");
            Assert.AreEqual(0, summon.TalentMask, "Corrupted Tohno must keep base TalentMask = 0");
            Assert.IsFalse(td.TryGetResourceBar(summon, out _), "Corrupted Tohno should not expose evolution resource bars");

            // Manual D stance toggle still works freely without triggering evolution
            int dIdx = Loadouts.Slots(Loadouts.TohnoShiki)[3];
            Assert.IsTrue(sim.Apply(hero, Order.Cast(dIdx, Vector2.Zero).WithCompanion()));
            Run(0.1);
            Assert.IsTrue(td.NanayaStance, "Corrupted Tohno must still be able to toggle Nanaya stance via D");
            Assert.AreEqual(TohnoEvolution.None, td.Evolution);
        }

        [Test]
        public void DarkSakura_Stage4_CrestWorm_PreventsLethalDamage_Enforces1HpInvuln800Ms_AndRespectsCooldownAndDeath()
        {
            var (hero, sakura) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var killer = sim.Spawn(1, new Vector2(360f, 0f), 2500f, 300f, Loadouts.MetalBat);
            IkkiD.Of(hero).Radius = 0f;

            var prov = DarkSakuraProvisionPassive.Of(sakura);
            Assert.IsNotNull(prov);
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.TeterivBeer));
            int beerSlot = hero.FindItemSlot(ItemId.TeterivBeer);
            int qIdx = Loadouts.Slots(Loadouts.Ikki)[0];

            // Before Stage 4 (at Stage 3): lethal damage kills hero normally without Crest Worm.
            sim.AddSakuraStageDamage(sim.Rounds.AngraMainyu.StageThreshold(3), sakura);
            Assert.AreEqual(3, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.IsFalse(sim.Rounds.AngraMainyu.IsCrestWormUnlocked);
            sim.ApplyDamage(killer, hero, hero.MaxHealth * 2f);
            Assert.IsFalse(hero.IsAlive, "Before Stage 4, lethal damage must kill Sakura's hero normally");
            Assert.IsNull(DarkSakuraCrestWormModifier.Of(hero));

            // Respawn hero and advance to Stage 4.
            hero.Health = hero.MaxHealth;
            sim.AddSakuraStageDamage(sim.Rounds.AngraMainyu.StageThreshold(4) - sim.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
            Assert.AreEqual(4, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsCrestWormUnlocked);

            // Apply stun + bleed before lethal hit to verify strong debuff dispel on Crest Worm morph.
            sim.ApplyModifier<StunModifier>(hero, killer, 2.0f);
            StatusEffects.ApplyBurn(sim, killer, hero, 3, new BurnParams(10, 50f, 3.0f));
            Assert.IsTrue(hero.IsStunned);

            float lethalHit = hero.MaxHealth + 500f;
            float dealt = sim.ApplyDamage(killer, hero, lethalHit);
            Assert.Greater(dealt, hero.MaxHealth - 2f, "Lethal save must still credit damage down to 1 HP");
            Assert.IsTrue(hero.IsAlive, "Stage 4 lethal damage must keep Sakura's hero alive");
            Assert.AreEqual(1f, hero.Health, 1e-3f, "Crest Worm must leave hero at exactly 1 HP");
            Assert.IsFalse(hero.IsStunned, "Crest Worm proc must strong-dispel lingering stuns");
            Assert.IsNull(BurnModifier.Of(hero), "Crest Worm proc must strong-dispel lingering DoTs");

            var worm = DarkSakuraCrestWormModifier.Of(hero);
            Assert.IsNotNull(worm, "Crest Worm modifier must be attached on lethal save");
            Assert.IsTrue(worm.IsInvulnerable);
            Assert.IsTrue(hero.IsProtected, "Hero must be invulnerable during the initial invuln window");
            Assert.AreEqual(prov.Cooldown, prov.CooldownRemaining, 1e-2f, "Passive must enter full worm cooldown");
            Assert.AreEqual(prov.WormMoveSpeed, hero.CurrentMoveSpeed, 1e-2f, "Worm must run at configured 800 move speed");

            // Skills, items, Master seals, and healing are all blocked while morphed; Move works at 800 MS.
            Assert.IsFalse(sim.Apply(hero, Order.Cast(qIdx, killer.Position)), "Hero abilities must be blocked in worm form");
            Assert.IsFalse(sim.Apply(hero, Order.UseItem(beerSlot)), "Items must be blocked in worm form");
            Assert.IsFalse(sim.Apply(hero, Order.Cast(0, hero.Position + new Vector2(200f, 0f)).WithMaster()), "Master seals must be blocked in worm form");
            Assert.AreEqual(0f, sim.Heal(hero, 500f), 1e-4f, "Healing must be blocked in worm form");
            Assert.AreEqual(1f, hero.Health, 1e-3f);

            // During 0.5 s invulnerability: immune to further damage & stun, and can move at 800 speed!
            Vector2 startPos = hero.Position;
            Assert.IsTrue(sim.Apply(hero, Order.Move(startPos + new Vector2(-2400f, 0f))), "Player must control worm movement");
            Run(prov.WormInvulnDuration * 0.5);
            Assert.IsTrue(DarkSakuraCrestWormModifier.Of(hero).IsInvulnerable);
            sim.ApplyDamage(killer, hero, 500f);
            sim.ApplyModifier<StunModifier>(hero, killer, 1.0f);
            Assert.IsTrue(hero.IsAlive, "Worm must survive hits during 0.5 s invulnerability");
            Assert.IsFalse(hero.IsStunned, "Worm must ignore stuns during 0.5 s invulnerability");
            Assert.Less(hero.Position.X, startPos.X - prov.WormMoveSpeed * prov.WormInvulnDuration * 0.35f,
                "Worm must move away rapidly under player control");

            // After 0.5 s invuln ends: no longer protected, stays at 1 HP until full 2.5 s expires.
            Run(prov.WormInvulnDuration * 0.5 + 0.10);
            Assert.IsNotNull(DarkSakuraCrestWormModifier.Of(hero));
            Assert.IsFalse(DarkSakuraCrestWormModifier.Of(hero).IsInvulnerable);
            Assert.IsFalse(hero.IsProtected, "Invulnerability must end after 0.5 s");
            Assert.AreEqual(1f, hero.Health, 1e-3f);

            // Surviving full 2.5 s returns to hero form at 1 HP with healing & casts restored.
            Run(prov.WormDuration - prov.WormInvulnDuration);
            Assert.IsNull(DarkSakuraCrestWormModifier.Of(hero), "Crest Worm must end after 2.5 s");
            Assert.IsTrue(hero.IsAlive);
            Assert.AreEqual(1f, hero.Health, 1e-3f, "Hero must reform with 1 HP");
            Assert.Greater(sim.Heal(hero, 300f), 0f, "Healing must work again once reformed");

            // Cooldown persists across round reset!
            float cdBeforeReset = prov.CooldownRemaining;
            Assert.Greater(cdBeforeReset, prov.Cooldown - 10f);
            sim.OnRoundStart();
            Assert.AreEqual(cdBeforeReset, prov.CooldownRemaining, 1e-2f, "360 s worm cooldown must persist across rounds");

            // While on cooldown, lethal damage kills hero normally.
            sim.ApplyDamage(killer, hero, hero.MaxHealth * 2f);
            Assert.IsFalse(hero.IsAlive, "Lethal damage while Crest Worm is on cooldown must kill hero");

            // Re-test killing the 1 HP worm AFTER 0.5 s invuln (even in WTF mode it must NOT re-proc infinitely!).
            hero.Health = hero.MaxHealth;
            prov.CooldownRemaining = 0f;
            sim.Wtf = true;
            sim.ApplyDamage(killer, hero, hero.MaxHealth * 2f);
            Assert.IsNotNull(DarkSakuraCrestWormModifier.Of(hero));
            Run(prov.WormInvulnDuration + 0.05);
            Assert.IsFalse(DarkSakuraCrestWormModifier.Of(hero).IsInvulnerable);
            sim.ApplyDamage(killer, hero, 10f);
            Assert.IsFalse(hero.IsAlive, "Damaging the 1 HP worm after 0.5 s invuln must kill the hero even in WTF mode");

            // Permanently dead Dark Sakura must not save her hero.
            sim.Wtf = false;
            hero.Health = hero.MaxHealth;
            prov.CooldownRemaining = 0f;
            MasterCore.KillMasterPermanently(sim, sakura);
            sim.ApplyDamage(killer, hero, hero.MaxHealth * 2f);
            Assert.IsFalse(hero.IsAlive, "Permanently dead Dark Sakura must not trigger Crest Worm");
        }

        [Test]
        public void DarkSakura_PolygonUniversalShop_StartsAndSwapsInstantlyAtStage4()
        {
            // Direct spawn in Polygon (UniversalShop = true) -> Stage 4 instantly with full Stage 4 Seals & unlocks.
            var sandboxSim = new Simulation();
            sandboxSim.Rounds.UniversalShop = true;
            var hero = sandboxSim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var sakura = sandboxSim.SpawnMaster(hero, Loadouts.DarkSakura);

            Assert.AreEqual(AngraMainyuEventState.SandboxInitialStage, sandboxSim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(sandboxSim.Rounds.AngraMainyu.StageThreshold(AngraMainyuEventState.SandboxInitialStage),
                sandboxSim.Rounds.AngraMainyu.SharedSakuraDamage, 1e-2f);
            Assert.IsTrue(sandboxSim.Rounds.AngraMainyu.IsCrestWormUnlocked);
            Assert.IsTrue(sandboxSim.Rounds.AngraMainyu.IsGrailCorruptionCooldownReduced);
            int expectedSeals = MasterCore.DefaultMaxMana(Loadouts.DarkSakura) + AngraMainyuEventState.SealBonusForStage(AngraMainyuEventState.SandboxInitialStage);
            Assert.AreEqual(expectedSeals, sakura.MasterMaxMana);
            Assert.AreEqual(expectedSeals, sakura.MasterMana);

            // Swapping into Dark Sakura in Polygon via SetMasterLoadout also jumps straight to Stage 4.
            var swapSim = new Simulation();
            swapSim.Rounds.UniversalShop = true;
            var h2 = swapSim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var m2 = swapSim.SpawnMaster(h2, Loadouts.Rin);
            Assert.AreEqual(AngraMainyuEventState.InitialStage, swapSim.Rounds.AngraMainyu.SakuraStage);
            swapSim.SetMasterLoadout(m2, Loadouts.DarkSakura);
            Assert.AreEqual(AngraMainyuEventState.SandboxInitialStage, swapSim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(expectedSeals, m2.MasterMaxMana);
            Assert.AreEqual(expectedSeals, m2.MasterMana);
        }

        [Test]
        public void DarkSakura_SharedFiveStages_Attribution_ModelUnlock_AndStage5AngraEventScheduling()
        {
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var (heroA, sakuraA) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: -1200f);
            var (heroB, sakuraB) = SpawnPair(Loadouts.Zenitsu, Loadouts.DarkSakura, team: 1, x: 1200f);
            var (nonSakuraHero, nonSakuraMaster) = SpawnPair(Loadouts.MetalBat, Loadouts.Rin, team: 0, x: -1000f);
            var dummy = sim.Spawn(1, new Vector2(600f, 0f), 500000f, 300f, Loadouts.Ricardo);
            IkkiD.Of(heroA).Radius = 0f;
            sim.StartMatch(s0, s1, Vector2.Zero);
            nonSakuraHero.BaseMaxHealth = 20000f;
            nonSakuraHero.Health = 20000f;

            // Verify Sakura count scaling invariants: 1 Sakura = StageThresholds (0/5k/15k/25k/65k), N Sakuras = baseline * N.
            for (int st = 1; st <= AngraMainyuEventState.MaxStage; st++)
            {
                float base1 = AngraMainyuEventState.StageThresholds[st - 1];
                Assert.AreEqual(base1, AngraMainyuEventState.StageThresholdFor(st, 1), 0.01f);
                Assert.AreEqual(base1 * 2f, AngraMainyuEventState.StageThresholdFor(st, 2), 0.01f);
                Assert.AreEqual(base1 * 3f, AngraMainyuEventState.StageThresholdFor(st, 3), 0.01f);
                Assert.AreEqual(base1 * 4f, AngraMainyuEventState.StageThresholdFor(st, 4), 0.01f);
            }
            Assert.AreEqual(2, sim.CountDarkSakurasInMatch());
            Assert.AreEqual(2, sim.Rounds.AngraMainyu.SakuraCount);
            // Swapping a master loadout dynamically updates SakuraCount and live thresholds.
            sim.SetMasterLoadout(nonSakuraMaster, Loadouts.DarkSakura);
            Assert.AreEqual(3, sim.Rounds.AngraMainyu.SakuraCount);
            Assert.AreEqual(AngraMainyuEventState.StageThresholdFor(2, 3), sim.Rounds.AngraMainyu.StageThreshold(2), 0.01f);
            sim.SetMasterLoadout(nonSakuraMaster, Loadouts.Rin);
            Assert.AreEqual(2, sim.Rounds.AngraMainyu.SakuraCount);
            Assert.AreEqual(AngraMainyuEventState.StageThresholdFor(2, 2), sim.Rounds.AngraMainyu.StageThreshold(2), 0.01f);
            float t1 = sim.Rounds.AngraMainyu.StageThreshold(1);
            float t2 = sim.Rounds.AngraMainyu.StageThreshold(2);
            float t3 = sim.Rounds.AngraMainyu.StageThreshold(3);
            float t4 = sim.Rounds.AngraMainyu.StageThreshold(4);
            float t5 = sim.Rounds.AngraMainyu.StageThreshold(5);
            Assert.AreEqual(0f, t1, 0.01f, "Stage 1 starts at 0 damage");

            // Non-Sakura player damage must NOT feed the shared Sakura evolution meter; match starts at Stage 1 (5 max seals)!
            sim.ApplyDamage(nonSakuraHero, dummy, 4000f);
            Assert.AreEqual(0f, sim.Rounds.AngraMainyu.SharedSakuraDamage, 0.01f);
            Assert.AreEqual(1, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(5, sakuraA.MasterMaxMana);
            Assert.AreEqual(5, sakuraB.MasterMaxMana);
            Assert.IsFalse(sim.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked, "Black Shadow form is active on Stage 1");

            // Stage 1 -> Shadow Giant F still locked & hidden
            Assert.IsFalse(sim.IsSlotVisible(sakuraA, 4), "Shadow Giant F must stay hidden at Stage 1");
            Assert.IsFalse(sim.Apply(heroA, Order.Cast(4, heroA.Position + new Vector2(300f, 0f)).WithMaster()),
                "Shadow Giant F must not be castable before Stage 2");

            // Damage dealt by BOTH Dark Sakura players sums into one shared meter across stages 1..5 (scaled for 2 Sakuras)!
            sim.ApplyDamage(heroA, dummy, t2 * 0.6f);
            Assert.AreEqual(1, sim.Rounds.AngraMainyu.SakuraStage, "Below 2-Sakura Stage 2 threshold (10,000) must remain Stage 1");
            Assert.AreEqual(5, sakuraA.MasterMaxMana);
            sim.ApplyDamage(heroB, nonSakuraHero, t2 * 0.5f); // enemy Sakura dealing damage adds to shared pool too
            Assert.AreEqual(2, sim.Rounds.AngraMainyu.SakuraStage, "Crossing 2-Sakura Stage 2 threshold (10,000) reaches Stage 2");
            Assert.AreEqual(6, sakuraA.MasterMaxMana);
            Assert.AreEqual(6, sakuraB.MasterMaxMana);
            Assert.IsFalse(sim.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked);
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsShadowGiantUnlocked, "Stage 2 must unlock Shadow Giant F");
            Assert.IsTrue(sim.IsSlotVisible(sakuraA, 4), "Shadow Giant F slot must become visible at Stage 2");
            Assert.IsTrue(sim.IsSlotVisible(sakuraB, 4), "All Dark Sakura masters share Stage 2 unlock");

            var giantF = DarkSakuraShadowGiant.Of(sakuraA);
            Assert.IsNotNull(giantF);
            var castPoint = heroA.Position + new Vector2(320f, 0f);
            Assert.IsTrue(sim.Apply(heroA, Order.Cast(4, castPoint).WithMaster()),
                "Black Shadow must be able to cast Shadow Giant F at Stage 2");
            Run(giantF.CastTime + 0.05);
            Assert.IsTrue(giantF.GiantActive, "Shadow Giant must manifest after cast");
            Run(giantF.SlamDelay + giantF.LingerAfterSlam + 0.05);
            Assert.IsFalse(giantF.GiantActive);

            // Stage 3 (2-Sakura threshold 30,000) -> +2 max mana (7), unlocks Dark Sakura model, swaps R to Grail Corruption!
            Assert.AreSame(DarkSakuraDevourCorpse.Of(sakuraA), sim.ActiveForm(sakuraA, 8));
            sim.ApplyDamage(heroA, dummy, t3 - sim.Rounds.AngraMainyu.SharedSakuraDamage);
            Assert.AreEqual(3, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(7, sakuraA.MasterMaxMana);
            Assert.AreEqual(7, sakuraB.MasterMaxMana);
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked, "Stage 3 must unlock Dark Sakura model");
            Assert.IsTrue(sim.Rounds.AngraMainyu.IsGrailCorruptionUnlocked, "Stage 3 must unlock Grail Corruption R");
            Assert.AreSame(DarkSakuraCorruption.Of(sakuraA), sim.ActiveForm(sakuraA, 8));
            Assert.AreSame(DarkSakuraCorruption.Of(sakuraB), sim.ActiveForm(sakuraB, 8));

            // Stage 4 (2-Sakura threshold 50,000) -> +3 max mana (8)
            sim.ApplyDamage(heroA, dummy, t4 - sim.Rounds.AngraMainyu.SharedSakuraDamage);
            Assert.AreEqual(4, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(8, sakuraA.MasterMaxMana);
            Assert.IsFalse(sim.Rounds.AngraMainyu.EventPending);

            // Stage 5 (2-Sakura threshold 130,000) -> +2 extra max mana (+5 total -> 10); auto-spawn in matches is disabled (manual F10 trigger only)
            sim.ApplyDamage(heroA, dummy, t5 - sim.Rounds.AngraMainyu.SharedSakuraDamage);
            Assert.AreEqual(5, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(10, sakuraA.MasterMaxMana);
            Assert.AreEqual(10, sakuraB.MasterMaxMana);
            Assert.IsFalse(sim.Rounds.AngraMainyu.EventPending, "Stage 5 must not queue Angra Mainyu auto-spawn while disabled");
            Assert.IsFalse(sim.Rounds.AngraMainyu.Active, "Event must not start mid-round");

            // Next round (Round 2) remains a normal round when AutoSpawnInMatchesEnabled is false
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsFalse(sim.Rounds.AngraMainyu.Active, "Normal rounds must not auto-spawn Angra Mainyu while disabled");
            Assert.AreEqual(5, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(10, sakuraA.MasterMaxMana);

            // Manual F10 Polygon launch still starts the Angra Mainyu Special Event (with briefing) cleanly!
            sim.StartAngraMainyuEventRound(showBriefing: true);
            Assert.IsTrue(sim.Rounds.AngraMainyu.Active, "F10 StartAngraMainyuEventRound must launch Angra Mainyu event");
            Assert.IsTrue(sim.Rounds.AngraMainyu.EventConsumed);
            Assert.IsFalse(sim.Rounds.AngraMainyu.EventPending);
            Assert.IsTrue(sim.Rounds.AngraMainyu.BossAlive);
            Assert.AreEqual(RoundEventId.AngraMainyu, sim.Rounds.EventBriefing.EventId);
            Assert.IsTrue(sim.IsEventBriefingPaused);

            // All round heroes vote to skip the Event Briefing -> unpauses cleanly!
            sim.VoteSkipEventBriefing(heroA);
            sim.VoteSkipEventBriefing(heroB);
            sim.VoteSkipEventBriefing(nonSakuraHero);
            sim.VoteSkipEventBriefing(dummy);
            Assert.IsFalse(sim.IsEventBriefingPaused, "Unanimous briefing skip must unpause Angra Mainyu round");

            // Next round after F10 event does NOT re-trigger Angra Mainyu and preserves +5 stage max mana!
            sim.EndRound(0);
            sim.Step();
            Assert.IsFalse(sim.Rounds.AngraMainyu.Active, "Angra Mainyu must not persist or re-trigger into next round");
            Assert.AreEqual(5, sim.Rounds.AngraMainyu.SakuraStage);
            Assert.AreEqual(10, sakuraA.MasterMaxMana);
        }

        [Test]
        public void AngraMainyuEvent_BossLifecycle_SakuraAbsorptionEmpowerment_DefensesAndGrailShardReward()
        {
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var (hero0Sakura, _) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: -1200f);
            var (hero0Ally, _) = SpawnPair(Loadouts.MetalBat, Loadouts.Rin, team: 0, x: -1100f);
            var (hero1, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: 1200f);
            var (hero1Ally, _) = SpawnPair(Loadouts.Ricardo, Loadouts.Kiritsugu, team: 1, x: 1100f);
            IkkiD.Of(hero0Sakura).Radius = 0f;
            sim.StartMatch(s0, s1, Vector2.Zero);
            sim.StartAngraMainyuEventRound(showBriefing: false);

            var ev = sim.Rounds.AngraMainyu;
            Assert.IsTrue(ev.Active);
            Assert.IsTrue(ev.BossAlive);
            var boss = sim.GetUnit(ev.BossUnitId);
            Assert.IsNotNull(boss);
            Assert.AreEqual(Loadouts.AngraGrail, boss.Loadout);
            Assert.AreEqual(UnitKind.Objective, boss.Kind);
            Assert.IsTrue(boss.IsAlive);
            float baseBossMaxHp = boss.MaxHealth;
            int baseOrbCount = ev.EffectiveOrbCount;

            // Advance past Buy Phase & 8 s Intro + AbsorbStartDelay -> Master Sakura player is latched and pulled toward the Grail!
            Run(sim.Rounds.BuyTimeRemaining + AngraMainyuEventState.IntroDuration + AngraMainyuEventState.AbsorbStartDelay + 0.15);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.AreEqual(0f, ev.IntroRemaining, 0.01f);
            Assert.IsFalse(ev.Phase2);

            var absorbMod = AngraGrailAbsorbModifier.Of(hero0Sakura);
            Assert.IsNotNull(absorbMod, "Hero paired with Master Dark Sakura must be pulled by the Grail");
            Assert.IsNull(AngraGrailAbsorbModifier.Of(hero0Ally), "Non-Sakura teammate must not be pulled");
            Assert.IsNull(AngraGrailAbsorbModifier.Of(hero1), "Non-Sakura enemy must not be pulled");
            float startDist = Vector2.Distance(absorbMod.StartPos, ev.ArenaCenter);

            // Step mid-pull and confirm hero physically moves closer to the Grail while hovering above ground!
            Run(0.75);
            Assert.IsTrue(hero0Sakura.IsAlive);
            Assert.Less(Vector2.Distance(hero0Sakura.Position, ev.ArenaCenter), startDist - 50f,
                "Pulled Sakura hero must move smoothly toward the Grail");
            Assert.Greater(sim.UnitHeight(hero0Sakura), 10f, "Pulled Sakura hero must lift above ground");

            // Finish absorption -> Sakura hero is consumed and the Grail is empowered!
            Run(absorbMod.PullDuration + 0.25);
            Assert.IsFalse(hero0Sakura.IsAlive, "Absorbed Dark Sakura hero must die upon reaching the Grail");
            Assert.IsTrue(hero0Sakura.CorpseDevoured, "Absorbed hero must vanish into the Grail with no corpse left");
            Assert.AreEqual(1, ev.AbsorbedSakuraCount, "Boss must record 1 absorbed Sakura");
            Assert.Greater(boss.MaxHealth, baseBossMaxHp, "Absorbing a Sakura must raise Grail max HP");
            Assert.Greater(ev.DamageMultiplier, 1f, "Absorbing a Sakura must raise Grail damage multiplier");
            Assert.Less(ev.CooldownMultiplier, 1f, "Absorbing a Sakura must speed up Grail attack cadence");
            Assert.Greater(ev.EffectiveOrbCount, baseOrbCount, "Absorbing a Sakura must add bonus Curse Orbs");

            // Verify both teams can damage the Greater Grail and dropping <=50% HP triggers Phase 2!
            float halfHp = boss.MaxHealth * 0.55f;
            sim.ApplyDamage(hero0Ally, boss, halfHp);
            Run(0.10);
            Assert.IsTrue(ev.Phase2, "Dropping Greater Grail below 50% HP must awaken Phase 2");

            // Clear earlier Mud/Giant hazards and knockbacks before isolated Shockwave defense test
            ev.ClearHazards();
            hero0Ally.Knockback = null;
            hero1.Knockback = null;

            // Place hero0Ally with LVL 2 defense right at Grail center and trigger empowered Phase 2 Shockwave -> LVL 2 defense BLOCKS it!
            hero0Ally.Position = ev.ArenaCenter + new Vector2(220f, 0f);
            hero0Ally.Health = hero0Ally.MaxHealth;
            hero0Ally.MagicResistance = 0f;
            sim.ApplyDefense(hero0Ally, hero0Ally, level: 2, duration: 5f, angle: 360f, parry: ParryKind.None);

            // Place hero1 with active Reaction Charm stun-guard right next to center -> takes EMPOWERED damage, no knockback!
            hero1.Position = ev.ArenaCenter + new Vector2(-220f, 0f);
            hero1.Health = hero1.MaxHealth;
            hero1.MagicResistance = 0f;
            var rc = sim.ApplyModifier<ReactionCharmModifier>(hero1, hero1, 5f);
            rc.StunGuardActive = true;

            ev.ShockwaveActive = true;
            ev.ShockwaveElapsed = AngraMainyuEventState.ShockwaveTelegraphDuration - 0.05f;
            Run(0.12);
            Assert.IsFalse(ev.ShockwaveActive, "Shockwave must execute and clear");
            Assert.AreEqual(hero0Ally.MaxHealth, hero0Ally.Health, 0.1f, "LVL 2 defense must block LVL 2 Angra Shockwave");
            Assert.IsNull(hero0Ally.Knockback);
            float dmgTaken = hero1.MaxHealth - hero1.Health;
            Assert.Greater(dmgTaken, AngraMainyuEventState.ShockwaveDamage + 10f,
                "Empowered Grail Shockwave must deal more damage than unempowered base");
            Assert.IsNull(hero1.Knockback, "Reaction Charm must prevent Angra Shockwave knockback");

            // Team 1 (hero1) deals the killing blow to Angra Mainyu -> every hero on Team 1 gets +1 Grail Shard (no premature Yellow Talent)!
            Assert.AreEqual(0, hero1.GrailShards);
            Assert.AreEqual(0, hero1Ally.GrailShards);
            Assert.AreEqual(0, hero0Ally.GrailShards);
            sim.ApplyDamage(hero1, boss, boss.MaxHealth * 2f);
            Run(0.10);
            Assert.IsFalse(ev.BossAlive);
            Assert.IsTrue(ev.BossDefeated);
            Assert.AreEqual(1, ev.KillerTeam, "Killing team must be recorded as Team 1");
            Assert.AreEqual(hero1.Id, ev.KillerUnitId);
            Assert.AreEqual(AngraMainyuEventState.KillRewardGrailShards, hero1.GrailShards,
                "Killing hero must receive Grail Shard reward");
            Assert.AreEqual(AngraMainyuEventState.KillRewardGrailShards, hero1Ally.GrailShards,
                "Teammates of the killing hero must also receive Grail Shard reward");
            Assert.AreEqual(0, hero0Ally.GrailShards, "Opposing team must not receive Grail Shard reward");
            Assert.IsFalse(hero1.GrailYellowTalentGranted, "Angra kill shard must not prematurely consume Round 6 Yellow Talent");
            Assert.IsTrue(sim.Rounds.Active, "Defeating the Grail must not force-end the teamfight round");
            for (int i = 0; i < AngraMainyuEventState.MaxMudPools; i++)
                Assert.IsFalse(ev.MudPools[i].Active);
            for (int i = 0; i < AngraMainyuEventState.MaxGiantStrikes; i++)
                Assert.IsFalse(ev.GiantStrikes[i].Active);
        }

        [Test]
        public void AngraMainyuEvent_BossDyingMidPull_ReleasesSakuraHeroSafely()
        {
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var (heroSakura, _) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: -1200f);
            var (heroKiller, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: 1200f);
            IkkiD.Of(heroSakura).Radius = 0f;
            sim.StartMatch(s0, s1, Vector2.Zero);
            sim.StartAngraMainyuEventRound(showBriefing: false);

            var boss = sim.GetUnit(sim.Rounds.AngraMainyu.BossUnitId);
            Run(sim.Rounds.BuyTimeRemaining + AngraMainyuEventState.IntroDuration + AngraMainyuEventState.AbsorbStartDelay + 0.35);
            Assert.IsNotNull(AngraGrailAbsorbModifier.Of(heroSakura), "Sakura hero must be mid-pull");

            // Kill boss while Sakura hero is mid-pull -> hero survives and is freed cleanly!
            sim.ApplyDamage(heroKiller, boss, boss.MaxHealth * 2f);
            Run(0.05);
            Assert.IsTrue(heroSakura.IsAlive, "Hero must survive if Grail is slain before absorption finishes");
            Assert.IsNull(AngraGrailAbsorbModifier.Of(heroSakura), "Absorb pull modifier must clear on boss death");
            Assert.AreEqual(0, sim.Rounds.AngraMainyu.AbsorbedSakuraCount);
        }

        [Test]
        public void KillTrainingUnit_KillsHeroBypassingInfiniteHp_DownsMaster_AndKillsObjective()
        {
            var (hero, master) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: 0f);
            var dummy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.Dummy.Enabled = true;
            sim.Dummy.InfiniteHp = true;
            sim.Dummy.ControlledUnitId = hero.Id;

            // Dummy with InfiniteHp still dies immediately to KillTrainingUnit, leaving a devourable corpse
            Assert.IsTrue(sim.KillTrainingUnit(dummy));
            Assert.IsFalse(dummy.IsAlive);
            Assert.IsFalse(sim.KillTrainingUnit(dummy), "Already dead unit returns false");

            // Master is downed cleanly instead of zeroing HP
            Assert.IsTrue(sim.KillTrainingUnit(master));
            Assert.AreEqual(MasterState.Downed, master.MasterState);
            Assert.IsFalse(sim.KillTrainingUnit(master), "Already downed master returns false");

            // Objective unit (Angra Grail) dies cleanly via KillTrainingUnit
            sim.StartAngraMainyuEventRound(showBriefing: false);
            var boss = sim.GetUnit(sim.Rounds.AngraMainyu.BossUnitId);
            Assert.IsNotNull(boss);
            Assert.IsTrue(boss.IsAlive);
            Assert.IsTrue(sim.KillTrainingUnit(boss));
            Assert.IsFalse(boss.IsAlive);
        }

        [Test]
        public void AngraMainyuEvent_Phase2MovesTowardEnemies_AndGrailVictoryGrantsAbsorbedShard()
        {
            var s0 = new Vector2(-1200f, 0f);
            var s1 = new Vector2(1200f, 0f);
            var (hero0Sakura, sakura0) = SpawnPair(Loadouts.Ikki, Loadouts.DarkSakura, team: 0, x: -1200f);
            var (hero1, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: 1200f);
            IkkiD.Of(hero0Sakura).Radius = 0f;
            sim.StartMatch(s0, s1, Vector2.Zero);
            // Launch with 0 devoured bodies: dropping below 50% HP stays in Phase 1 until 25 devoured bodies!
            sim.StartAngraMainyuEventRound(showBriefing: false, minDevouredBodies: 0);

            var ev = sim.Rounds.AngraMainyu;
            var boss = sim.GetUnit(ev.BossUnitId);
            Assert.IsNotNull(boss);

            // Advance past Buy + 8 s Intro + Sakura absorption -> Team 0 has 0 alive heroes while Grail lives!
            Run(sim.Rounds.BuyTimeRemaining + AngraMainyuEventState.IntroDuration + AngraMainyuEventState.AbsorbStartDelay + 3.5);
            Assert.IsFalse(hero0Sakura.IsAlive);
            Assert.IsTrue(ev.IsHeroAbsorbed(hero0Sakura.Id), "Absorbed Sakura hero must be recorded in AbsorbedHeroMask");
            Assert.AreEqual(1, ev.SharedDevouredCorpses, "Absorbing 1 Sakura hero counts as 1 devoured body");
            Assert.AreEqual(ev.ArenaCenter.X, boss.Position.X, 1f, "Phase 1 Grail must stay anchored at ArenaCenter");

            // Even past standard 7 s team-defeat timer, Team 1 must NOT auto-win while the Grail lives.
            Run(RoundState.DefeatConfirmDuration + 1.0);
            Assert.IsTrue(sim.Rounds.Active, "Single-team wipe must not end the round while the Grail is alive");
            Assert.IsTrue(ev.BossAlive);

            // Below 50% HP with <25 devoured bodies -> Phase 2 stays locked!
            hero1.Position = new Vector2(1200f, 0f);
            sim.ApplyDamage(hero1, boss, boss.MaxHealth * 0.55f);
            Run(0.05);
            Assert.IsFalse(ev.Phase2, "Phase 2 must require at least 25 devoured bodies");

            // Reach 25 devoured bodies -> Phase 2 unlocks & moves toward hero1; Phase 3 still locked until 50 bodies!
            sim.RecordSakuraDevouredBody(AngraMainyuEventState.Phase2RequiredDevouredBodies - ev.SharedDevouredCorpses);
            Run(0.05);
            Assert.IsTrue(ev.Phase2, "25 devoured bodies + <=50% HP must unlock Phase 2");
            ev.ShockwaveCooldown = 10f;
            float startDist = Vector2.Distance(boss.Position, hero1.Position);
            Run(1.2);
            Assert.Less(Vector2.Distance(boss.Position, hero1.Position), startDist - 150f, "Phase 2 Grail must advance across the map toward enemy heroes");

            sim.ApplyDamage(hero1, boss, boss.MaxHealth * 0.30f);
            Run(0.05);
            Assert.IsFalse(ev.Phase3, "Phase 3 must require at least 50 devoured bodies");

            // Reach 50 devoured bodies at <=25% HP -> Phase 3 awakens and advances Phase3Elapsed!
            sim.RecordSakuraDevouredBody(AngraMainyuEventState.Phase3RequiredDevouredBodies - ev.SharedDevouredCorpses);
            Run(0.30);
            Assert.IsTrue(ev.Phase3, "50 devoured bodies + <=25% HP must unlock Phase 3");
            Assert.Greater(ev.Phase3Elapsed, 0.15f);

            // Kill the last remaining living hero while Grail lives -> Grail wins, next round begins, and absorbed Sakura gets +1 Grail Shard!
            int roundBefore = sim.Rounds.RoundNumber;
            int shardsBefore = MasterCoreAbility.Of(sakura0).DevouredGrailShards;
            sim.ForceKill(hero1, preventRevive: true);
            Run(AngraMainyuEventState.GrailWinConfirmDuration + 0.25);
            Assert.AreEqual(roundBefore + 1, sim.Rounds.RoundNumber, "Grail victory must conclude the event round and advance to the next round");
            Assert.IsFalse(ev.Active, "Angra Mainyu event must clean up after Grail victory");
            Assert.AreEqual(RoundEndReason.AngraGrailWin, sim.Rounds.LastEndReason);
            Assert.AreEqual(-1, sim.Rounds.LastRoundWinner, "Grail victory awards no team PvP round point");
            Assert.AreEqual(shardsBefore + AngraMainyuEventState.KillRewardGrailShards,
                MasterCoreAbility.Of(sakura0).DevouredGrailShards,
                "Absorbed Dark Sakura player must receive +1 Grail Shard on Grail victory");
            Assert.IsFalse(hero0Sakura.GrailYellowTalentGranted, "Event shard must not consume Round 6 Yellow Talent");
        }
    }
}
