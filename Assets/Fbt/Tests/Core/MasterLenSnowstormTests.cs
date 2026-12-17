using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class MasterLenSnowstormTests
    {
        MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public void LoadData()
        {
            MasterSealsTests.LoadAllMasterAndHeroData();
            fuyukiNav = TestData.FuyukiNav();
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static (Unit hero, Unit master) SpawnPair(Simulation sim, string heroLoadout, string masterLoadout, int team, Vector2 pos)
        {
            var hero = sim.Spawn(team, pos, 2000f, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        static int LenRIndex(Unit len)
        {
            var slots = Loadouts.Slots(Loadouts.Len);
            return slots[5];
        }

        [Test]
        public void SleepOrb_RequiresUpgrade_WorksWithoutCatAndInCatForm_AndStarts70sCd()
        {
            var sim = new Simulation();
            var (hero, len) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, new Vector2(0f, 0f));
            int rIdx = LenRIndex(len);
            var orb = LenSleepOrb.Of(len);
            Assert.IsNotNull(orb);
            Assert.AreSame(orb, len.Abilities[rIdx]);
            Assert.AreEqual("Zzz", orb.TargetMarkLabel);
            Assert.AreEqual("world-mark-sleep", orb.TargetMarkStyleClass);

            // Hidden before Master Upgrade.
            Assert.IsFalse(sim.IsSlotVisible(len, rIdx));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(rIdx, new Vector2(800f, 0f)).WithMaster()));

            // Visible after upgrade and immediately usable while Parked (without summoning cat).
            len.MasterUpgraded = true;
            Assert.IsTrue(sim.IsSlotVisible(len, rIdx));
            int manaBefore = len.MasterMana;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, new Vector2(800f, 0f)).WithMaster()),
                "R must be castable even when Len is Parked (not in cat form).");
            Assert.AreEqual(MasterState.Active, len.MasterState, "Len must manifest beside her hero when casting R while Parked.");
            Assert.IsFalse(len.MasterIsLenCat, "Manifested Len casts R in human form.");
            Assert.AreSame(orb, len.Casting);
            Assert.AreEqual(manaBefore, len.MasterMana, "R must cost 0 Command Seals.");
            Assert.AreEqual(70f, orb.CooldownRemaining, 0.2f, "R cooldown must be 70 s.");
            Assert.AreEqual(LenSleepOrb.ManifestOffset, Vector2.Distance(hero.Position, len.Position), 5f);

            // Still casting at 0.62 s (cast time is 0.7 s), orb launches by 0.72 s.
            Run(sim, 0.62);
            Assert.AreEqual(0, sim.Projectiles.Count, "Orb must not launch before 0.7 s cast finishes.");
            Run(sim, 0.12);
            Assert.AreEqual(1, sim.Projectiles.Count);
            var p = sim.Projectiles[0];
            Assert.AreEqual(0, p.Params.Level);
            Assert.IsFalse(p.Params.CollideWithAttacks);
            Assert.IsFalse(p.Params.StopOnTerrain);
            Assert.IsFalse(p.Params.DestroyOnHit);
            Assert.AreEqual(-1f, p.Params.RehitDelay);
            Assert.AreEqual(1950f, p.Speed, 0.1f);
            Assert.AreEqual(1700f, p.Distance, 0.1f);
            Assert.Greater(p.Position.X, LenSleepOrb.ManifestOffset + 40f, "Orb launches forward from manifested Len.");

            // Wait for linger + 70 s CD to finish, then verify casting R from cat form still exits cat at cat's position.
            Run(sim, 71.0);
            Assert.AreEqual(MasterState.Parked, len.MasterState);
            Assert.AreEqual(0f, orb.CooldownRemaining, 1e-4f);

            // Summon cat via F (slot 4) -> cat spawns 200 u ahead at (200, 0).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);
            Assert.IsTrue(len.IsInvisible);

            // Cast R from cat's position -> exits cat form, loses invisibility, starts 70 s CD.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, new Vector2(1200f, 0f)).WithMaster()));
            Assert.IsFalse(len.MasterIsLenCat, "Len must exit cat form when casting R.");
            Assert.IsFalse(len.IsInvisible, "Cat invisibility must end when exiting cat form.");
            Assert.AreSame(orb, len.Casting);
            Assert.AreEqual(70f, orb.CooldownRemaining, 0.2f);
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()),
                "LenSwap must not be usable after exiting cat form to cast R.");
            Run(sim, 0.74);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.Greater(sim.Projectiles[0].Position.X, 240f, "Orb launches from cat's position (200 + 50 offset), not hero's.");
        }

        [Test]
        public void SleepOrb_Unclashable_Unblockable_Unreflectable_PiercesWallsAndMultipleEnemies()
        {
            // Build a 16x8 nav grid with a solid wall column at x = 448..512 between cat and two enemies.
            const int w = 16, h = 8;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    int idx = r * w + c;
                    bool wall = c == 7; // x in [448, 512)
                    flags[idx] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[idx] = wall ? MapNavGrid.ZoneOutside : MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, heights);
            var sim = new Simulation(isAuthority: true, nav: nav);

            var (hero, len) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, new Vector2(120f, 256f));
            len.MasterUpgraded = true;
            var (enemy1, _) = SpawnPair(sim, Loadouts.MetalBat, Loadouts.Rin, team: 1, new Vector2(620f, 256f));
            var (enemy2, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Kiritsugu, team: 1, new Vector2(860f, 256f));

            // Give enemy1 a LVL 5 parry shield + MetalBatF spin and enemy2 invisibility.
            sim.ApplyDefense(enemy1, enemy1, level: 5, duration: 5f, angle: 360f, parry: ParryKind.Reflect, persistent: true);
            Assert.IsTrue(sim.Apply(enemy1, Order.Cast(4, enemy1.Position))); // MetalBatF spin
            sim.ApplyModifier<InvisibleModifier>(enemy2, enemy2, 10f);

            // Summon cat and fire R right through the wall at both enemies.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            int rIdx = LenRIndex(len);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, new Vector2(960f, 256f)).WithMaster()));
            Run(sim, 0.72);

            // Also fire an opposing LVL 5 projectile head-on to verify zero clash interaction.
            sim.LaunchProjectile(enemy2, enemy2.Abilities[0], -Vector2.UnitX, 1200f, 800f, 1f,
                ProjectileParams.Linear(64f, level: 5, destroyOnHit: true), origin: enemy2.Position);

            Run(sim, 0.6);

            var mark1 = LenSleepMarkModifier.Of(enemy1, len);
            var mark2 = LenSleepMarkModifier.Of(enemy2, len);
            Assert.IsNotNull(mark1, "Orb must pierce wall, ignore LVL 5 parry & MetalBatF spin, and mark enemy1.");
            Assert.IsNotNull(mark2, "Orb must pierce enemy1 and also mark enemy2.");
            Assert.Greater(mark1.Remaining, 2.0f);
            Assert.LessOrEqual(mark1.Remaining, 3.05f);
            Assert.AreEqual(LenSleepOrb.DefaultHeroVisionReductionDuration, mark1.TotalDuration, 1e-3f);
            Assert.IsTrue(sim.IsVisibleToTeam(enemy2, hero.Team), "Sleep mark must reveal enemy through fog and invisibility.");
        }

        [Test]
        public void SnowstormRecast_PullsChosenTargetIntoZoneSnow_SlowsAndIsolatesOnlyEnemyVision_AndReturnsAfter20s()
        {
            Assert.IsTrue(fuyukiNav.TryGetZoneWalkBounds(MapNavGrid.ZoneSnow, out var snowMin, out var snowMax),
                "Fuyuki nav must provide ZoneSnow walk bounds.");
            Assert.Greater(snowMax.X - snowMin.X, 2800f, "Expanded ZoneSnow walk diameter must exceed 2800 u (1536 u radius).");

            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var heroStart = fuyukiNav.NearestFree(new Vector2(-1000f, 1200f), MapNavGrid.ZoneArena);
            var enemy1Start = fuyukiNav.NearestFree(heroStart + new Vector2(480f, 0f), MapNavGrid.ZoneArena);
            var enemy2Start = fuyukiNav.NearestFree(heroStart + new Vector2(760f, 0f), MapNavGrid.ZoneArena);

            var (hero, len) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Len, team: 0, heroStart);
            var (enemy1, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Rin, team: 1, enemy1Start);
            var (enemy2, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Kiritsugu, team: 1, enemy2Start);
            len.MasterUpgraded = true;
            int rIdx = LenRIndex(len);
            var orb = LenSleepOrb.Of(len);
            var storm = LenSnowstorm.Of(len);

            // Summon cat and launch orb marking both enemy1 and enemy2.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            var aimDir = MasterCore.SafeDirection(len.Position, enemy1Start, Vector2.UnitX);
            enemy2.Position = fuyukiNav.NearestFree(len.Position + aimDir * 600f, MapNavGrid.ZoneArena);
            enemy2Start = enemy2.Position;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemy2Start).WithMaster()));
            Run(sim, 1.5); // Orb hits both AND Master Len finishes linger and returns to Parked.

            Assert.AreEqual(MasterState.Parked, len.MasterState, "Master Len returns to Parked after R1 linger.");
            Assert.IsNotNull(LenSleepMarkModifier.Of(enemy1, len));
            Assert.IsNotNull(LenSleepMarkModifier.Of(enemy2, len));
            Assert.AreSame(storm, sim.ActiveForm(len, rIdx), "R must swap to LenSnowstorm while any enemy has the sleep mark.");

            // Out-of-range (> 1000 u from hero) recast R2 must be rejected without moving parked Master Len.
            var farPos = fuyukiNav.NearestFree(new Vector2(3600f, 2400f), MapNavGrid.ZoneArena);
            hero.Position = farPos;
            Assert.IsFalse(sim.Apply(hero, Order.CastOn(rIdx, enemy2.Id, enemy2.Position).WithMaster()),
                "R2 Snowstorm must enforce its 1000 u cast range measured from Len's Hero.");
            Assert.IsFalse(storm.StormActive);

            // Move hero within 1000 u of enemy2 while Master Len is still Parked -> recast R2 succeeds.
            var inRangePos = fuyukiNav.NearestFree(enemy2Start - new Vector2(720f, 0f), MapNavGrid.ZoneArena);
            hero.Position = inRangePos;
            Assert.LessOrEqual(Vector2.Distance(hero.Position, enemy2Start), storm.CastRange);

            var dream = LenDream.Of(len);
            var swap = LenSwap.Of(len);
            Assert.Greater(dream.CooldownRemaining, 1f, "Len F should still be on cooldown before entering Snowstorm.");
            if (swap != null) swap.CooldownRemaining = 4f;

            // Cast R2 targeting enemy2 specifically -> starts independent 360 s Snowstorm CD and enters 1.25 s Intro.
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(rIdx, enemy2.Id, enemy2.Position).WithMaster()));
            Assert.AreEqual(360f, storm.CooldownRemaining, 0.2f, "Snowstorm recast must have its own 360 s cooldown.");
            Assert.Less(orb.CooldownRemaining, 70f, "Sleep Orb keeps its own 70 s cooldown.");
            Assert.IsTrue(storm.StormActive);
            Assert.AreEqual(LenSnowstormStage.Intro, storm.Stage);
            Assert.IsTrue(hero.IsComboProtected && hero.HasActionBlocker, "Hero must be protected in Intro transition.");
            Assert.IsTrue(enemy2.IsComboProtected && enemy2.HasActionBlocker, "Target must be protected in Intro transition.");
            Assert.AreEqual(MasterState.Active, len.MasterState, "Master Len materializes for the mirror-shatter intro.");
            Assert.IsTrue(sim.IsVisibleToTeam(len, enemy2.Team), "Master Len must be revealed to enemy team during Intro camera push-in.");
            Assert.IsNull(LenSleepMarkModifier.Of(enemy1, len), "All sleep marks must be consumed on storm entry.");
            Assert.IsNull(LenSleepMarkModifier.Of(enemy2, len));
            Assert.AreSame(orb, sim.ActiveForm(len, rIdx), "R must switch back to LenSleepOrb once storm starts.");

            // Advance past 1.25 s Intro -> enters Active in ZoneSnow for a full 20 s duel and resets Len F cooldown.
            Run(sim, storm.IntroDuration + 0.05);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);
            Assert.AreEqual(20f, storm.StormRemaining, 0.15f);
            Assert.AreEqual(0f, dream.CooldownRemaining, 1e-4f, "Entering Snowstorm arena must reset Len F (LenDream) cooldown.");
            if (swap != null) Assert.AreEqual(0f, swap.CooldownRemaining, 1e-4f, "Entering Snowstorm arena must reset LenSwap cooldown.");
            Assert.IsFalse(hero.IsComboProtected, "Hero must be immediately controllable on arrival in ZoneSnow.");
            Assert.IsFalse(enemy2.IsComboProtected);
            Assert.AreEqual(MasterState.Parked, len.MasterState, "Master Len returns to Parked once duelists enter ZoneSnow.");

            // Verify both hero and enemy2 are inside ZoneSnow, while enemy1 stayed in ZoneArena.
            Assert.AreEqual(MapNavGrid.ZoneSnow, fuyukiNav.ZoneId(hero.Position.X, hero.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneSnow, fuyukiNav.ZoneId(enemy2.Position.X, enemy2.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(enemy1.Position.X, enemy1.Position.Y));

            // Verify enemy2 slow (-35%) and isolated personal-only vision (400 u); enemy1 & hero unaffected.
            var debuff = LenSnowstormDebuffModifier.Of(enemy2, len);
            Assert.IsNotNull(debuff);
            Assert.AreEqual(35f, debuff.MoveSlowPercent, 0.01f);
            Assert.AreEqual(300f * 0.65f, enemy2.CurrentMoveSpeed, 1f);
            Assert.IsTrue(sim.IsVisionIsolated(enemy2), "Trapped enemy must have isolated personal-only vision.");
            Assert.AreEqual(400f, sim.GetUnitVision(enemy2).Radius, 0.5f);
            Assert.IsFalse(sim.IsVisionIsolated(enemy1), "Enemy teammate outside snowstorm must NOT be vision-isolated.");
            Assert.IsFalse(sim.IsVisionIsolated(hero), "Len's hero must NOT be vision-isolated.");
            Assert.Greater(sim.GetUnitVision(hero).Radius, 800f);

            // Advance 20.1 s -> storm ends, debuff removed, both duelists return to original Fuyuki positions.
            Run(sim, 20.1);
            Assert.IsFalse(storm.StormActive);
            Assert.IsNull(LenSnowstormDebuffModifier.Of(enemy2, len));
            Assert.IsFalse(sim.IsVisionIsolated(enemy2));
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(hero.Position.X, hero.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(enemy2.Position.X, enemy2.Position.Y));
            Assert.Less(Vector2.Distance(hero.Position, inRangePos), 120f);
            Assert.Less(Vector2.Distance(enemy2.Position, enemy2Start), 120f);

            // Advance 55 s (total ~78 s since R1): R1 (70 s CD) is ready again while R2 (360 s CD) still has >280 s left.
            Run(sim, 55.0);
            Assert.AreEqual(0f, orb.CooldownRemaining, 1e-4f, "Sleep Orb 70 s CD must finish before Snowstorm 360 s CD.");
            Assert.Greater(storm.CooldownRemaining, 270f, "Snowstorm 360 s CD must remain ticking independently.");

            // Recasting R1 applies sleep mark & vision debuff, while slot R stays on LenSleepOrb because Snowstorm is on CD.
            enemy1.Position = fuyukiNav.NearestFree(hero.Position + new Vector2(460f, 0f), MapNavGrid.ZoneArena);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemy1.Position).WithMaster()));
            Run(sim, 1.2);
            Assert.IsNotNull(LenSleepMarkModifier.Of(enemy1, len));
            Assert.AreSame(orb, sim.ActiveForm(len, rIdx), "Slot R must not swap to LenSnowstorm while Snowstorm is on 360 s CD.");
            Assert.IsFalse(sim.Apply(hero, Order.CastOn(rIdx, enemy1.Id, enemy1.Position).WithMaster()));
        }

        [Test]
        public void Snowstorm_EndsEarlyOnDeath_ReturnsSurvivor_AndRoundTripsSnapshots()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var heroStart = fuyukiNav.NearestFree(new Vector2(-1000f, 1200f), MapNavGrid.ZoneArena);
            var enemyStart = fuyukiNav.NearestFree(new Vector2(-400f, 1200f), MapNavGrid.ZoneArena);

            var (hero, len) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, heroStart);
            var (enemy, _) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Rin, team: 1, enemyStart);
            len.MasterUpgraded = true;
            int rIdx = LenRIndex(len);
            var storm = LenSnowstorm.Of(len);

            // Apply mark directly and trigger R2.
            var mark = sim.ApplyModifier<LenSleepMarkModifier>(enemy, len, LenSleepOrb.DefaultMarkDuration);
            mark.ViewerTeam = (sbyte)len.Team;
            mark.TotalDuration = LenSleepOrb.DefaultMarkDuration;

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(rIdx, enemy.Id, enemy.Position).WithMaster()));
            Run(sim, 0.5);
            Assert.IsTrue(storm.StormActive);
            Assert.AreEqual(LenSnowstormStage.Intro, storm.Stage);

            // Snapshot round-trip during Intro transition.
            byte[] introSnap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                introSnap = ms.ToArray();
            }
            var introMirror = new Simulation(isAuthority: false, nav: fuyukiNav);
            using (var ms = new MemoryStream(introSnap))
            using (var br = new BinaryReader(ms))
                introMirror.ReadState(br);
            var introMirrorStorm = LenSnowstorm.Of(introMirror.GetUnit(len.Id));
            Assert.AreEqual(LenSnowstormStage.Intro, introMirrorStorm.Stage);
            Assert.AreEqual(storm.IntroElapsed, introMirrorStorm.IntroElapsed, 1e-4f);
            Assert.IsTrue(introMirror.GetUnit(hero.Id).IsComboProtected);
            Assert.AreEqual((sbyte)enemy.Team, LenSnowstormIntroModifier.Of(introMirror.GetUnit(len.Id))?.RevealToTeam);

            // Finish Intro transition -> enter Active Snowstorm.
            Run(sim, storm.IntroDuration);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);

            // Snapshot round-trip during active Snowstorm.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false, nav: fuyukiNav);
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);

            var mirrorLen = mirror.GetUnit(len.Id);
            var mirrorEnemy = mirror.GetUnit(enemy.Id);
            var mirrorStorm = LenSnowstorm.Of(mirrorLen);
            Assert.IsTrue(mirrorStorm.StormActive);
            Assert.AreEqual(storm.StormRemaining, mirrorStorm.StormRemaining, 1e-4f);
            Assert.AreEqual(hero.Id, mirrorStorm.HeroId);
            Assert.AreEqual(enemy.Id, mirrorStorm.EnemyId);
            Assert.IsNotNull(LenSnowstormDebuffModifier.Of(mirrorEnemy, mirrorLen));
            Assert.IsTrue(mirror.IsVisionIsolated(mirrorEnemy));

            // Kill enemy inside Snowstorm -> storm ends immediately and hero returns to Fuyuki.
            sim.ApplyDamage(hero, enemy, enemy.Health + 100f);
            Run(sim, 0.05);
            Assert.IsFalse(storm.StormActive);
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(hero.Position.X, hero.Position.Y));
            Assert.Less(Vector2.Distance(hero.Position, heroStart), 120f);
        }

        [Test]
        public void Snowstorm_ContainmentAndSetMasterLoadoutCleanup()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var heroStart = fuyukiNav.NearestFree(new Vector2(-1000f, 1200f), MapNavGrid.ZoneArena);
            var enemyStart = fuyukiNav.NearestFree(new Vector2(-400f, 1200f), MapNavGrid.ZoneArena);

            var (hero, len) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, heroStart);
            var (enemy, _) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Rin, team: 1, enemyStart);
            len.MasterUpgraded = true;
            int rIdx = LenRIndex(len);
            var storm = LenSnowstorm.Of(len);

            var mark = sim.ApplyModifier<LenSleepMarkModifier>(enemy, len, LenSleepOrb.DefaultMarkDuration);
            mark.ViewerTeam = (sbyte)len.Team;
            mark.TotalDuration = LenSleepOrb.DefaultMarkDuration;

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(rIdx, enemy.Id, enemy.Position).WithMaster()));
            Assert.IsTrue(storm.StormActive);
            Run(sim, storm.IntroDuration + 0.05);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);

            // Attempt to force enemy out to Fuyuki -> FollowAfterDashes pulls them back into ZoneSnow.
            enemy.Position = enemyStart;
            Run(sim, 0.05);
            Assert.AreEqual(MapNavGrid.ZoneSnow, fuyukiNav.ZoneId(enemy.Position.X, enemy.Position.Y),
                "Containment guard must keep trapped duelists inside ZoneSnow.");

            // Changing Master loadout cleanly cancels storm and returns both duelists to Fuyuki.
            sim.SetMasterLoadout(len, Loadouts.Rin);
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(hero.Position.X, hero.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(enemy.Position.X, enemy.Position.Y));
            Assert.IsNull(LenSnowstormDebuffModifier.Of(enemy));
        }

        [Test]
        public void SleepOrbHit_ReducesVisionOfLenHeroBy75PercentFor3s_EvenWithAllySight()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var heroStart = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);
            var allyTeam0Pos = fuyukiNav.NearestFree(heroStart + new Vector2(180f, 0f), MapNavGrid.ZoneArena);
            var enemyHitPos = fuyukiNav.NearestFree(heroStart + new Vector2(560f, 0f), MapNavGrid.ZoneArena);
            var enemyAllyPos = fuyukiNav.NearestFree(heroStart + new Vector2(110f, 0f), MapNavGrid.ZoneArena);

            var (hero, len) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Len, team: 0, heroStart);
            var (allyTeam0, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Rin, team: 0, allyTeam0Pos);
            var (enemyHit, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Rin, team: 1, enemyHitPos);
            var (enemyAlly, _) = SpawnPair(sim, Loadouts.Zenitsu, Loadouts.Kiritsugu, team: 1, enemyAllyPos);
            len.MasterUpgraded = true;
            int rIdx = LenRIndex(len);

            // Summon cat and fire R1 aimed at enemyHit (avoid hitting enemyAlly by positioning enemyAlly slightly north).
            enemyAlly.Position = fuyukiNav.NearestFree(heroStart + new Vector2(0f, -180f), MapNavGrid.ZoneArena);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, enemyHit.Position).WithMaster()));
            Run(sim, 1.0);

            var sight = LenSleepSightModifier.Of(enemyHit, len);
            Assert.IsNotNull(sight, "Sleep orb hit must apply 3 s LenSleepSightModifier.");
            Assert.AreEqual(hero.Id, sight.HiddenHeroId);
            Assert.AreEqual(75f, sight.VisionReductionPercent, 0.01f);
            Assert.Greater(sight.Remaining, 2.0f);
            Assert.IsFalse(sim.IsVisionIsolated(enemyHit), "General map/ally vision must remain intact.");

            // Place enemyAlly right next to Len's hero (110 u): enemyAlly sees hero clearly,
            // yet enemyHit at ~560 u (> 25% of 1200 u = 300 u) MUST NOT see Len's hero despite ally sight!
            enemyAlly.Position = fuyukiNav.NearestFree(heroStart + new Vector2(110f, 0f), MapNavGrid.ZoneArena);
            Assert.IsTrue(sim.IsVisibleTo(hero, enemyAlly), "Unaffected ally of victim sees Len's hero normally.");
            Assert.IsFalse(sim.IsVisibleTo(hero, enemyHit),
                "Victim must NOT see Len's hero beyond 25% personal sight (300 u) even when an ally spots them.");
            Assert.IsTrue(sim.IsVisibleTo(allyTeam0, enemyHit),
                "Victim still sees other enemies normally (only Len's hero is obscured).");
            Assert.IsTrue(sim.HasSightFor(enemyHit, hero.Position),
                "Normal ground fog-of-war sight remains intact.");

            // Snapshot round-trip preserves LenSleepSightModifier and visibility behavior.
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);
            ms.Position = 0;
            var mirror = new Simulation(isAuthority: false, nav: fuyukiNav);
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);
            var mHero = mirror.GetUnit(hero.Id);
            var mEnemyHit = mirror.GetUnit(enemyHit.Id);
            Assert.IsNotNull(LenSleepSightModifier.Of(mEnemyHit));
            Assert.IsFalse(mirror.IsVisibleTo(mHero, mEnemyHit));

            // Moving within 25% personal sight (<= 300 u) lets victim spot Len's hero.
            enemyHit.Position = fuyukiNav.NearestFree(heroStart + new Vector2(220f, 0f), MapNavGrid.ZoneArena);
            Assert.IsTrue(sim.IsVisibleTo(hero, enemyHit), "Victim sees Len's hero once within 25% vision range.");

            // Move back to 560 u and wait out remaining 3 s -> vision of Len's hero returns.
            enemyHit.Position = enemyHitPos;
            Assert.IsFalse(sim.IsVisibleTo(hero, enemyHit));
            Run(sim, 3.2);
            Assert.IsNull(LenSleepSightModifier.Of(enemyHit));
            Assert.IsNull(LenSleepMarkModifier.Of(enemyHit), "Sleep mark must expire alongside the 3 s vision debuff.");
            Assert.IsTrue(sim.IsVisibleTo(hero, enemyHit), "After 3 s debuff expires, victim sees Len's hero again.");
        }

        [Test]
        public void SnowstormEnd_CancelsMidCastMasterInsteadOfSoftlocking()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var heroStart = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);
            var enemyStart = fuyukiNav.NearestFree(heroStart + new Vector2(400f, 0f), MapNavGrid.ZoneArena);
            var (hero, len) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, heroStart);
            var (enemy, enemyRin) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Rin, team: 1, enemyStart);
            len.MasterUpgraded = true;
            int rIdx = LenRIndex(len);
            var storm = LenSnowstorm.Of(len);

            var mark = sim.ApplyModifier<LenSleepMarkModifier>(enemy, len, LenSleepOrb.DefaultMarkDuration);
            mark.ViewerTeam = (sbyte)len.Team;
            mark.TotalDuration = LenSleepOrb.DefaultMarkDuration;

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(rIdx, enemy.Id, enemy.Position).WithMaster()));
            Run(sim, storm.IntroDuration + 0.05);
            Assert.AreEqual(LenSnowstormStage.Active, storm.Stage);

            // Start enemy Rin F cast inside ZoneSnow, then end Snowstorm mid-cast via timer expiry.
            Run(sim, storm.StormDuration - 0.15);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(4, hero.Position).WithMaster()));
            Assert.IsNotNull(enemyRin.Casting, "Enemy Rin should be mid-cast inside ZoneSnow");

            Run(sim, 0.25);
            Assert.AreEqual(LenSnowstormStage.None, storm.Stage);
            Assert.AreEqual(MasterState.Parked, enemyRin.MasterState);
            Assert.IsNull(enemyRin.Casting, "ReturnActiveMasterFromSnow must cancel active cast instead of softlocking");
            Assert.AreEqual(0f, enemyRin.Abilities[4].CooldownRemaining, 1e-4f, "Interrupted cast on storm exit refunds CD");
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(4, hero.Position).WithMaster()),
                "Master must remain able to cast F after returning from Snowstorm");
        }

        [Test]
        public void ParallelSnowstorms_AllocateDistinctSlots_IsolateNavigationAndVision_AndReuseFreedSlots()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var basePos = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);

            var (h0, l0) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, basePos);
            var (h1, l1) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, fuyukiNav.NearestFree(basePos + new Vector2(0f, 300f), MapNavGrid.ZoneArena));
            var (h2, l2) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, fuyukiNav.NearestFree(basePos + new Vector2(0f, -300f), MapNavGrid.ZoneArena));
            var (h3, l3) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, fuyukiNav.NearestFree(basePos + new Vector2(-300f, 0f), MapNavGrid.ZoneArena));

            var e0 = sim.Spawn(1, fuyukiNav.NearestFree(h0.Position + new Vector2(400f, 0f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);
            var e1 = sim.Spawn(1, fuyukiNav.NearestFree(h1.Position + new Vector2(400f, 0f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);
            var e2 = sim.Spawn(1, fuyukiNav.NearestFree(h2.Position + new Vector2(400f, 0f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);
            var e3 = sim.Spawn(1, fuyukiNav.NearestFree(h3.Position + new Vector2(400f, 0f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);

            l0.MasterUpgraded = l1.MasterUpgraded = l2.MasterUpgraded = l3.MasterUpgraded = true;
            int rIdx = LenRIndex(l0);
            var s0 = LenSnowstorm.Of(l0);
            var s1 = LenSnowstorm.Of(l1);
            var s2 = LenSnowstorm.Of(l2);
            var s3 = LenSnowstorm.Of(l3);

            void Mark(Unit target, Unit caster)
            {
                var mark = sim.ApplyModifier<LenSleepMarkModifier>(target, caster, LenSleepOrb.DefaultMarkDuration);
                mark.ViewerTeam = (sbyte)caster.Team;
                mark.TotalDuration = LenSleepOrb.DefaultMarkDuration;
            }

            Mark(e0, l0);
            Mark(e1, l1);
            Mark(e2, l2);

            Assert.IsTrue(sim.Apply(h0, Order.CastOn(rIdx, e0.Id, e0.Position).WithMaster()));
            Assert.IsTrue(sim.Apply(h1, Order.CastOn(rIdx, e1.Id, e1.Position).WithMaster()));
            Assert.IsTrue(sim.Apply(h2, Order.CastOn(rIdx, e2.Id, e2.Position).WithMaster()));

            Assert.AreEqual(0, s0.ArenaSlot);
            Assert.AreEqual(1, s1.ArenaSlot);
            Assert.AreEqual(2, s2.ArenaSlot);

            Run(sim, s0.IntroDuration + 0.05);
            Assert.AreEqual(LenSnowstormStage.Active, s0.Stage);
            Assert.AreEqual(LenSnowstormStage.Active, s1.Stage);
            Assert.AreEqual(LenSnowstormStage.Active, s2.Stage);

            // Each pair sits inside its own distinct snow arena slot.
            Assert.AreEqual(0, MapNavGrid.SnowArenaSlotOf(h0.Position.X, h0.Position.Y));
            Assert.AreEqual(0, MapNavGrid.SnowArenaSlotOf(e0.Position.X, e0.Position.Y));
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(h1.Position.X, h1.Position.Y));
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(e1.Position.X, e1.Position.Y));
            Assert.AreEqual(2, MapNavGrid.SnowArenaSlotOf(h2.Position.X, h2.Position.Y));
            Assert.AreEqual(2, MapNavGrid.SnowArenaSlotOf(e2.Position.X, e2.Position.Y));

            Assert.AreEqual(MapNavGrid.ZoneSnow, fuyukiNav.ZoneId(h1.Position.X, h1.Position.Y));
            Assert.AreEqual(MapNavGrid.ZoneSnow, fuyukiNav.ZoneId(h2.Position.X, h2.Position.Y));
            Assert.AreEqual(MapNavGrid.SnowArenaGroundHeight, fuyukiNav.GroundHeight(h1.Position.X, h1.Position.Y), 1e-2f);
            Assert.AreEqual(MapNavGrid.SnowArenaGroundHeight, fuyukiNav.GroundHeight(h2.Position.X, h2.Position.Y), 1e-2f);

            // Navigation, blinking, and line of sight work natively inside shifted slot 1 and never leak across slots.
            Assert.IsTrue(fuyukiNav.HasLineOfSight(h1.Position, e1.Position));
            Assert.IsFalse(fuyukiNav.HasLineOfSight(h1.Position, h0.Position));
            Assert.IsFalse(fuyukiNav.HasLineOfSight(h1.Position, h2.Position));
            var slot1Center = MapNavGrid.SnowArenaCenterOf(1);
            var clampedBlink = fuyukiNav.ClampBlink(h1.Position, slot1Center + new Vector2(4000f, 0f));
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(clampedBlink.X, clampedBlink.Y),
                "ClampBlink in shifted snow slot must stay in slot 1, not jump to slot 0.");
            Assert.IsTrue(fuyukiNav.IsTraversableInZone(clampedBlink.X, clampedBlink.Y, MapNavGrid.ZoneSnow));

            var beforeMove = h1.Position;
            Assert.IsTrue(sim.Apply(h1, Order.Move(slot1Center + new Vector2(0f, 900f))));
            Run(sim, 0.5);
            Assert.Greater(h1.Position.Y, beforeMove.Y + 50f, "Hero inside shifted snow slot 1 must pathfind and move freely.");
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(h1.Position.X, h1.Position.Y));

            // Snapshot round-trip preserves every storm's ArenaSlot accurately.
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var client = new Simulation(isAuthority: false, nav: fuyukiNav);
                using (var br = new BinaryReader(ms))
                    client.ReadState(br);

                Assert.AreEqual(0, LenSnowstorm.Of(client.GetUnit(l0.Id)).ArenaSlot);
                Assert.AreEqual(1, LenSnowstorm.Of(client.GetUnit(l1.Id)).ArenaSlot);
                Assert.AreEqual(2, LenSnowstorm.Of(client.GetUnit(l2.Id)).ArenaSlot);
            }

            // Ending storm 0 frees slot 0 without touching storms 1 and 2; storm 3 then reuses slot 0.
            sim.ApplyDamage(h0, e0, 9999f);
            Run(sim, 0.1);
            Assert.AreEqual(LenSnowstormStage.None, s0.Stage);
            Assert.AreEqual(-1, s0.ArenaSlot);
            Assert.AreEqual(MapNavGrid.ZoneArena, fuyukiNav.ZoneId(h0.Position.X, h0.Position.Y));
            Assert.AreEqual(LenSnowstormStage.Active, s1.Stage);
            Assert.AreEqual(LenSnowstormStage.Active, s2.Stage);

            Mark(e3, l3);
            Assert.IsTrue(sim.Apply(h3, Order.CastOn(rIdx, e3.Id, e3.Position).WithMaster()));
            Assert.AreEqual(0, s3.ArenaSlot, "Freed slot 0 must be reused by the next snowstorm.");
        }

        [Test]
        public void ParallelSnowstorms_BlockPullingAlreadyStormedHeroOrEnemy()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var basePos = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);
            var (h0, l0) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, basePos);
            var (h1, l1) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, fuyukiNav.NearestFree(basePos + new Vector2(0f, 250f), MapNavGrid.ZoneArena));
            var (e0, enemyLen0) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 1, fuyukiNav.NearestFree(basePos + new Vector2(350f, 0f), MapNavGrid.ZoneArena));
            var e1 = sim.Spawn(1, fuyukiNav.NearestFree(basePos + new Vector2(350f, 250f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);

            l0.MasterUpgraded = l1.MasterUpgraded = enemyLen0.MasterUpgraded = true;
            int rIdx = LenRIndex(l0);

            void Mark(Unit target, Unit caster)
            {
                var mark = sim.ApplyModifier<LenSleepMarkModifier>(target, caster, LenSleepOrb.DefaultMarkDuration);
                mark.ViewerTeam = (sbyte)caster.Team;
                mark.TotalDuration = LenSleepOrb.DefaultMarkDuration;
            }

            Mark(e0, l0);
            Mark(e0, l1);
            Mark(e1, l1);
            Mark(h0, enemyLen0);
            Mark(h1, enemyLen0);

            // l0 starts Intro on e0 -> e0 and h0 are now locked into storm 0.
            Assert.IsTrue(sim.Apply(h0, Order.CastOn(rIdx, e0.Id, e0.Position).WithMaster()));
            Assert.AreEqual(LenSnowstormStage.Intro, LenSnowstorm.Of(l0).Stage);

            // l1 cannot steal e0, and enemyLen0 cannot pull anyone because her own hero e0 is already in storm 0.
            Assert.IsFalse(sim.Apply(h1, Order.CastOn(rIdx, e0.Id, e0.Position).WithMaster()),
                "Second Len must not pull an enemy already in another Len's storm intro.");
            Assert.IsFalse(sim.Apply(e0, Order.CastOn(rIdx, h1.Id, h1.Position).WithMaster()),
                "Enemy Len must not cast R-R while her own hero is already in another storm.");

            // l1 CAN still pull a separate marked enemy e1 into slot 1 simultaneously.
            Assert.IsTrue(sim.Apply(h1, Order.CastOn(rIdx, e1.Id, e1.Position).WithMaster()));
            Assert.AreEqual(1, LenSnowstorm.Of(l1).ArenaSlot);
        }

        [Test]
        public void ParallelSnowstorms_EndingSlot0DoesNotReturnAlliedMasterActiveInSlot1()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var basePos = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);
            var (h0, l0) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, basePos);
            var (h1, l1) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, fuyukiNav.NearestFree(basePos + new Vector2(0f, 300f), MapNavGrid.ZoneArena));
            var e0 = sim.Spawn(1, fuyukiNav.NearestFree(basePos + new Vector2(350f, 0f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);
            var e1 = sim.Spawn(1, fuyukiNav.NearestFree(basePos + new Vector2(350f, 300f), MapNavGrid.ZoneArena), 2000f, 300f, Loadouts.Ikki);

            l0.MasterUpgraded = l1.MasterUpgraded = true;
            int rIdx = LenRIndex(l0);
            var s0 = LenSnowstorm.Of(l0);
            var s1 = LenSnowstorm.Of(l1);

            var m0 = sim.ApplyModifier<LenSleepMarkModifier>(e0, l0, LenSleepOrb.DefaultMarkDuration);
            m0.ViewerTeam = 0; m0.TotalDuration = LenSleepOrb.DefaultMarkDuration;
            var m1 = sim.ApplyModifier<LenSleepMarkModifier>(e1, l1, LenSleepOrb.DefaultMarkDuration);
            m1.ViewerTeam = 0; m1.TotalDuration = LenSleepOrb.DefaultMarkDuration;

            Assert.IsTrue(sim.Apply(h0, Order.CastOn(rIdx, e0.Id, e0.Position).WithMaster()));
            Assert.IsTrue(sim.Apply(h1, Order.CastOn(rIdx, e1.Id, e1.Position).WithMaster()));
            Run(sim, s0.IntroDuration + 0.05);

            // Summon l1 cat inside slot 1 (same team 0 as h0 in slot 0).
            Assert.IsTrue(sim.Apply(h1, Order.Cast(4, h1.Position).WithMaster()));
            Assert.AreEqual(MasterState.Active, l1.MasterState);
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(l1.Position.X, l1.Position.Y));

            // Kill e0 to end slot 0 storm; allied master l1 in slot 1 MUST remain active in slot 1!
            sim.ApplyDamage(h0, e0, 9999f);
            Run(sim, 0.1);
            Assert.AreEqual(LenSnowstormStage.None, s0.Stage);
            Assert.AreEqual(LenSnowstormStage.Active, s1.Stage);
            Assert.AreEqual(MasterState.Active, l1.MasterState,
                "Ending slot 0 storm must not return an allied Master operating in slot 1.");
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(l1.Position.X, l1.Position.Y));
        }

        [Test]
        public void Snowstorm_SpawnsInteractiveSnowPropsOnlyWhenLenHeroIsMetalBatOrHei_SupportsHeiWAndMetalBatAndCleansUp()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var basePos = fuyukiNav.NearestFree(new Vector2(-1200f, 1200f), MapNavGrid.ZoneArena);

            // Pair 0: Ikki + Len vs Hei enemy -> Len's hero is Ikki, so NO snow arena props should spawn.
            var (ikki, lenIkki) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Len, team: 0, basePos);
            var (enemyHei, _) = SpawnPair(sim, Loadouts.Hei, Loadouts.Rin, team: 1,
                fuyukiNav.NearestFree(basePos + new Vector2(360f, 0f), MapNavGrid.ZoneArena));
            // Pair 1: Hei + Len vs Ikki enemy -> Len's hero is Hei, MUST spawn upright snow pillars/trees/props!
            var (hei, lenHei) = SpawnPair(sim, Loadouts.Hei, Loadouts.Len, team: 0,
                fuyukiNav.NearestFree(basePos + new Vector2(0f, 320f), MapNavGrid.ZoneArena));
            var (enemy1, _) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Rin, team: 1,
                fuyukiNav.NearestFree(basePos + new Vector2(360f, 320f), MapNavGrid.ZoneArena));
            // Pair 2: Metal Bat + Len vs Ikki enemy -> Len's hero is Metal Bat, MUST spawn upright snow pillars/trees/props!
            var (bat, lenBat) = SpawnPair(sim, Loadouts.MetalBat, Loadouts.Len, team: 0,
                fuyukiNav.NearestFree(basePos + new Vector2(0f, -320f), MapNavGrid.ZoneArena));
            var (enemy2, _) = SpawnPair(sim, Loadouts.Ikki, Loadouts.Rin, team: 1,
                fuyukiNav.NearestFree(basePos + new Vector2(360f, -320f), MapNavGrid.ZoneArena));

            lenIkki.MasterUpgraded = lenHei.MasterUpgraded = lenBat.MasterUpgraded = true;
            int rIdx = LenRIndex(lenIkki);

            void Mark(Unit target, Unit caster)
            {
                var m = sim.ApplyModifier<LenSleepMarkModifier>(target, caster, LenSleepOrb.DefaultMarkDuration);
                m.ViewerTeam = (sbyte)caster.Team;
                m.TotalDuration = LenSleepOrb.DefaultMarkDuration;
            }

            Mark(enemyHei, lenIkki);
            Mark(enemy1, lenHei);
            Mark(enemy2, lenBat);

            Assert.IsTrue(sim.Apply(ikki, Order.CastOn(rIdx, enemyHei.Id, enemyHei.Position).WithMaster()));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy1.Id, enemy1.Position).WithMaster()));
            Assert.IsTrue(sim.Apply(bat, Order.CastOn(rIdx, enemy2.Id, enemy2.Position).WithMaster()));

            var sIkki = LenSnowstorm.Of(lenIkki);
            var sHei = LenSnowstorm.Of(lenHei);
            var sBat = LenSnowstorm.Of(lenBat);
            Assert.AreEqual(0, sIkki.ArenaSlot);
            Assert.AreEqual(1, sHei.ArenaSlot);
            Assert.AreEqual(2, sBat.ArenaSlot);

            Run(sim, sIkki.IntroDuration + 0.05);

            int slot0Count = 0, slot1Count = 0, slot2Count = 0;
            int slot1Trees = 0, slot1Lamps = 0;
            DynamicMapProp heiTree = null;
            DynamicMapProp batProp = null;
            for (int i = 0; i < sim.DynamicProps.Count; i++)
            {
                var dp = sim.DynamicProps[i];
                int slot = MapNavGrid.SnowArenaSlotOf(dp.Position.X, dp.Position.Y);
                if (slot == 0) slot0Count++;
                else if (slot == 1)
                {
                    slot1Count++;
                    Assert.IsTrue(dp.IsUpright && dp.IsSnowThemed, "Snow arena props must start upright and snow-themed.");
                    if (dp.Kind == MapPropKind.Tree) { slot1Trees++; heiTree ??= dp; }
                    if (dp.Kind == MapPropKind.StreetLamp) slot1Lamps++;
                }
                else if (slot == 2)
                {
                    slot2Count++;
                    Assert.IsTrue(dp.IsUpright && dp.IsSnowThemed);
                    if (batProp == null && dp.Kind == MapPropKind.Crate) batProp = dp;
                }
            }

            Assert.AreEqual(0, slot0Count, "Ikki + Len must NOT spawn extra snow arena props even against an enemy Hei.");
            Assert.GreaterOrEqual(slot1Count, 12, "Hei + Len must spawn snow arena objects.");
            Assert.GreaterOrEqual(slot1Trees, 4, "Hei + Len must spawn tall snow pines for W grapple.");
            Assert.GreaterOrEqual(slot1Lamps, 4, "Hei + Len must spawn tall conductive snow lamp pillars.");
            Assert.AreEqual(slot1Count, slot2Count, "Metal Bat + Len must spawn the same snow arena objects.");

            // Snapshot round-trip preserves Upright + SnowThemed flags on dynamic props.
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                var client = new Simulation(isAuthority: false, nav: fuyukiNav);
                using (var br = new BinaryReader(ms))
                    client.ReadState(br);
                var mirroredTree = client.FindDynamicProp(heiTree.Id);
                Assert.IsNotNull(mirroredTree);
                Assert.IsTrue(mirroredTree.IsUpright);
                Assert.IsTrue(mirroredTree.IsSnowThemed);
            }

            // Hei in shifted slot 1 can grapple onto a tall snow pine with W and fly inside slot 1!
            var heiW = HeiW.Of(hei);
            Assert.IsNotNull(heiW);
            Assert.IsTrue(heiW.ResolveFallbackAnchor(sim, hei, heiTree.Position, out var anchorXY, out float anchorZ),
                "Hei W must resolve snow pine as a valid grapple anchor.");
            Assert.GreaterOrEqual(anchorZ, MapNavGrid.SnowArenaGroundHeight + 480f,
                "Snow pine grapple anchor must sit at full 520 u tree height above snow ground.");
            int heiWIdx = hei.abilities.IndexOf(heiW);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(heiWIdx, anchorXY, anchorZ)),
                "Hei must be able to cast W onto the snow pine inside ZoneSnow.");
            Run(sim, 0.60);
            Assert.AreEqual(1, MapNavGrid.SnowArenaSlotOf(hei.Position.X, hei.Position.Y),
                "Hei flying on W inside shifted snow slot 1 must stay in slot 1 (not clamp to slot 0).");
            Assert.Greater(sim.UnitHeight(hei), 60f, "Hei must lift into the air when grappling a snow pine.");

            // Metal Bat in slot 2 can bat a snow prop; when it lands on miss, Upright clears while SnowThemed stays!
            Assert.IsNotNull(batProp);
            var batD = MetalBatD.Of(bat);
            var proj = batD.LaunchPropById(sim, bat, batProp.Id, Vector2.UnitX);
            Assert.IsNotNull(proj, "Metal Bat must be able to bat snow arena props.");
            sim.LandMapProp(batProp.Id, batProp.Position + new Vector2(120f, 0f), 0.5f);
            Assert.IsFalse(batProp.IsUpright, "Landed batted snow prop must tip over (Upright cleared).");
            Assert.IsTrue(batProp.IsSnowThemed, "Landed batted snow prop must keep SnowThemed appearance.");

            // Ending slot 1 storm cleans up slot 1 props without removing slot 2 props.
            sim.ApplyDamage(hei, enemy1, 9999f);
            Run(sim, 0.1);
            Assert.AreEqual(LenSnowstormStage.None, sHei.Stage);
            int remainingSlot1 = 0, remainingSlot2 = 0;
            for (int i = 0; i < sim.DynamicProps.Count; i++)
            {
                int slot = MapNavGrid.SnowArenaSlotOf(sim.DynamicProps[i].Position.X, sim.DynamicProps[i].Position.Y);
                if (slot == 1) remainingSlot1++;
                else if (slot == 2) remainingSlot2++;
            }
            Assert.AreEqual(0, remainingSlot1, "Ending snowstorm must remove all snow arena props in that slot.");
            Assert.AreEqual(slot2Count, remainingSlot2, "Ending slot 1 must not touch slot 2's snow arena props.");
        }
    }
}
