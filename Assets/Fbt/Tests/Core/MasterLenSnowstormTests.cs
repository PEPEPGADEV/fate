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
        public void SleepOrb_RequiresUpgradeAndCatForm_ExitsCatAtCatPosition_AndStarts120sCd()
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

            // Visible after upgrade, but unavailable while Parked.
            len.MasterUpgraded = true;
            Assert.IsTrue(sim.IsSlotVisible(len, rIdx));
            Assert.IsFalse(sim.Apply(hero, Order.Cast(rIdx, new Vector2(800f, 0f)).WithMaster()),
                "R must require Len to be in cat form.");

            // Summon cat via F (slot 4) -> cat spawns 200 u ahead at (200, 0).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()));
            Assert.AreEqual(MasterState.Active, len.MasterState);
            Assert.IsTrue(len.MasterIsLenCat);
            Assert.IsTrue(len.IsInvisible);
            int manaBefore = len.MasterMana;

            // Cast R from cat's position -> immediately exits cat form, loses invisibility, starts 120 s CD, costs 0 seals.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(rIdx, new Vector2(1200f, 0f)).WithMaster()));
            Assert.IsFalse(len.MasterIsLenCat, "Len must exit cat form when casting R.");
            Assert.IsFalse(len.IsInvisible, "Cat invisibility must end when exiting cat form.");
            Assert.AreSame(orb, len.Casting);
            Assert.AreEqual(manaBefore, len.MasterMana, "R must cost 0 Command Seals.");
            Assert.AreEqual(120f, orb.CooldownRemaining, 0.2f);
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, Vector2.Zero).WithMaster()),
                "LenSwap must not be usable after exiting cat form to cast R.");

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
            Assert.Greater(p.Position.X, 240f, "Orb launches from cat's position (200 + 50 offset), not hero's.");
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
            Assert.Less(orb.CooldownRemaining, 120f, "Sleep Orb keeps its own 120 s cooldown.");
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

            // Advance 105 s (total ~128 s since R1): R1 (120 s CD) is ready again while R2 (360 s CD) still has >230 s left.
            Run(sim, 105.0);
            Assert.AreEqual(0f, orb.CooldownRemaining, 1e-4f, "Sleep Orb 120 s CD must finish before Snowstorm 360 s CD.");
            Assert.Greater(storm.CooldownRemaining, 220f, "Snowstorm 360 s CD must remain ticking independently.");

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
    }
}
