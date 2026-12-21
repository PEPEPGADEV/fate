using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanTalentsTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnRohan(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 1950f, 325f, Loadouts.Rohan);

        static void Unlock(Simulation sim, Unit hero, int nodeIndex)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(hero, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(hero, nodeIndex));
        }

        static int AbilityIndexOf(Unit u, Ability a)
        {
            for (int i = 0; i < u.Abilities.Count; i++)
                if (u.Abilities[i] == a) return i;
            return -1;
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds) + 1;
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void WhiteTalents_Stats_RangeRW_GoldVision_And_BookDuration()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);

            float baseHp = rohan.MaxHealth;
            float baseMs = rohan.CurrentMoveSpeed;
            float baseInt = rohan.Intelligence;
            var w = RohanW.Of(rohan);
            var r = RohanR.Of(rohan);
            var standCtrl = RohanStandController.Of(rohan);

            Assert.IsFalse(rohan.CanSeeEnemyGold);
            Assert.AreEqual(450f, w.UnitCastRangeFor(rohan), 1e-3f);
            Assert.AreEqual(440f, r.EffectiveDashDistance(rohan), 1e-3f);
            Assert.AreEqual(10f, standCtrl.GetPowerDuration((byte)RohanBookPower.Ink, rohan), 1e-3f);

            Unlock(sim, rohan, RohanTalents.VitalityAndSpeed);
            Assert.AreEqual(baseHp + 100f, rohan.MaxHealth, 1e-3f);
            Assert.AreEqual(baseMs + 30f, rohan.CurrentMoveSpeed, 1e-3f);

            Unlock(sim, rohan, RohanTalents.Intelligence);
            Assert.AreEqual(baseInt + 10f, rohan.Intelligence, 1e-3f);

            Unlock(sim, rohan, RohanTalents.RangeRW);
            Assert.AreEqual(550f, w.UnitCastRangeFor(rohan), 1e-3f);
            Assert.AreEqual(540f, r.EffectiveDashDistance(rohan), 1e-3f);
            Assert.AreEqual(600f, standCtrl.EffectiveLeashRange(rohan), 1e-3f);

            Unlock(sim, rohan, RohanTalents.DamageER);
            Assert.AreEqual(RohanTalents.DamageEIntBonus, RohanE.Of(rohan).EffectiveEBonusIntMultiplier(rohan), 1e-4f);
            Assert.AreEqual(RohanQ.Of(rohan).DamageMultiplier + RohanTalents.DamagePaperStackIntBonus,
                RohanPaperStack.Of(rohan).EffectiveSheetDamageMultiplier(rohan), 1e-4f);
            Assert.AreEqual(RohanTalents.ManuscriptDamageMultiplier + RohanTalents.DamageManuscriptIntBonus,
                RohanPaperStack.Of(rohan).EffectiveDetonationDamageMultiplier(rohan), 1e-4f);
            Assert.AreEqual(r.DamageMultiplier + RohanTalents.DamageRIntBonus, r.EffectiveDamageMultiplier(rohan), 1e-3f);
            Assert.AreEqual(10f, standCtrl.GetPowerDuration((byte)RohanBookPower.Ink, rohan), 1e-3f);

            Unlock(sim, rohan, RohanTalents.SeeEnemyGold);
            Assert.IsTrue(rohan.CanSeeEnemyGold);
        }

        [Test]
        public void WhiteTalents_RippedPage_Duration_And_PerPageSlow()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 400f, Loadouts.Ikki);

            Unlock(sim, rohan, RohanTalents.RippedPageDuration);
            Unlock(sim, rohan, RohanTalents.RippedPageSlow);

            var e = RohanE.Of(rohan);
            float expectedDur = e.DisableDuration + RohanTalents.RippedPageDurationBonus;
            Assert.AreEqual(expectedDur, e.EffectiveDisableDuration(rohan), 1e-3f);

            // Rip 1 page -> base + 2 s duration and -5% MS slow
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 1, out _));
            var rip = RohanRippedPageModifier.Of(enemy, rohan);
            Assert.IsNotNull(rip);
            Assert.AreEqual(1, rip.Count);
            Assert.AreEqual(expectedDur, rip.Remaining, 0.05f);
            Assert.AreEqual(380f, enemy.CurrentMoveSpeed, 1e-2f, "1 ripped page must slow by 5%");

            // Rip a 2nd page -> -10% MS slow
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 2, out _));
            Assert.AreEqual(2, rip.Count);
            Assert.AreEqual(360f, enemy.CurrentMoveSpeed, 1e-2f, "2 ripped pages must slow by 10%");
        }

        [Test]
        public void WhiteTalent_MeleeQ_AppliesPointTwoStun_AndRespectsStunGuards()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 320f, Loadouts.Ikki);

            Unlock(sim, rohan, RohanTalents.MeleeQStun);

            var q = RohanQ.Of(rohan);
            int qIdx = AbilityIndexOf(rohan, q);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qIdx, enemy.Position)));
            StepSeconds(sim, q.Melee.CastTime + Simulation.TickDt);

            Assert.IsTrue(Simulation.IsEffectivelyStunned(enemy), "First slash of melee Q must stun enemy for 0.2 s");
            float stunRem = 0f;
            for (int i = 0; i < enemy.Modifiers.Count; i++)
                if (enemy.Modifiers[i] is StunModifier sm) stunRem = MathF.Max(stunRem, sm.Remaining);
            Assert.That(stunRem, Is.InRange(0.14f, 0.21f));
        }

        [Test]
        public void YellowZeal_HealsSixTimesInt_SelfHasNoRecast_AllyUnlocksOneTimeLvl2Dash()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(300f, 0f), 2000f, 320f, Loadouts.Proto);
            var enemy = sim.Spawn(1, new Vector2(0f, 400f), 2000f, 320f, Loadouts.Proto);
            Unlock(sim, rohan, RohanTalents.Zeal);

            var f = RohanF.Of(rohan);
            int fIdx = AbilityIndexOf(rohan, f);

            // 1. Cast F on self: heals ZealHealIntMultiplier * INT, NO recast unlocked
            rohan.Health = 1000f;
            float expectedHeal = rohan.Intelligence * RohanTalents.ZealHealIntMultiplier;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(fIdx, rohan.Id, rohan.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);
            Assert.AreEqual(1000f + expectedHeal, rohan.Health, 1f, "Zeal F on self must heal ZealHealIntMultiplier * INT");
            Assert.IsFalse(f.ZealRecastReady, "Casting F on self must NOT unlock Zeal dash recast");
            Assert.AreSame(f, sim.ActiveForm(rohan, fIdx));

            // Reset CD and cast F on ally
            f.CooldownRemaining = 0f;
            ally.Health = 1000f;
            float allyExpectedHeal = rohan.Intelligence * RohanTalents.ZealHealIntMultiplier;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(fIdx, ally.Id, ally.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);
            Assert.AreEqual(1000f + allyExpectedHeal, ally.Health, 1f, "Zeal F on ally must heal ZealHealIntMultiplier * INT");
            Assert.IsTrue(f.ZealRecastReady, "Zeal F on ally must unlock one-time recast");
            Assert.AreSame(f.ZealDash, sim.ActiveForm(rohan, fIdx));

            // Move ally to 2100 u (> 2000) -> recast must be rejected without spending it
            ally.Position = new Vector2(2100f, 0f);
            Assert.IsFalse(sim.Apply(rohan, Order.Cast(fIdx, ally.Position)), "Recast beyond 2000 range must fail");
            Assert.IsTrue(f.ZealRecastReady, "Out-of-range attempt must not consume recast");

            // Move ally to 1800 u (<= 2000) -> recast succeeds as LVL 2 defense dash without resetting F CD
            ally.Position = new Vector2(1800f, 0f);
            float fCdBefore = f.CooldownRemaining;
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(fIdx, Vector2.Zero)));
            StepSeconds(sim, f.ZealDash.CastTime + 0.04f);

            Assert.IsNotNull(rohan.Dash, "Zeal recast must start dash toward ally");
            Assert.IsFalse(f.ZealRecastReady, "Zeal recast can only be used once");
            Assert.LessOrEqual(f.CooldownRemaining, fCdBefore + 0.01f, "Zeal recast must not restart F cooldown");

            // Verify LVL 2 defense is active mid-dash (blocks LVL 2 attack, loses to LVL 3)
            var def2 = sim.ResolveDefense(rohan, 2, -Vector2.UnitX, enemy.Position, canParry: false, out _);
            Assert.AreEqual(DefenseResult.Blocked, def2, "Zeal dash must grant LVL 2 defense");

            // Complete dash -> arrives next to ally and defense cleans up
            StepSeconds(sim, 0.90f);
            Assert.IsNull(rohan.Dash, $"Dash still active: pos={rohan.Position}, dest={rohan.Dash?.Destination}, elapsed={rohan.Dash?.Elapsed}, dur={rohan.Dash?.Params.Duration}, arrived={rohan.Dash?.Arrived}, moved={rohan.Dash?.Moved}, ts={rohan.TimeScale}, stunned={Simulation.IsEffectivelyStunned(rohan)}");
            Assert.Less(Vector2.Distance(rohan.Position, ally.Position), 120f, "Rohan must arrive beside inspired ally");
            Assert.AreEqual(DefenseResult.NoDefense, sim.ResolveDefense(rohan, 1, -Vector2.UnitX, enemy.Position, canParry: false, out _),
                "LVL 2 defense must end when Zeal dash finishes");
        }

        [Test]
        public void YellowWriteStory_InkWallsBlockMovementAndExpireIn6s_EraserAllowsWallPassThrough()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 350f, Loadouts.Ikki);
            var story = RohanStoryAbility.Of(rohan);
            Assert.IsNotNull(story);

            // No resource bar before unlocking Write Story
            Assert.IsFalse(sim.TryGetResourceBar(rohan, out _));

            Unlock(sim, rohan, RohanTalents.WriteStory);
            Assert.IsTrue(sim.TryGetResourceBar(rohan, out var bar));
            Assert.AreEqual(ResourceBarStyle.Ink, bar.Style);
            Assert.AreEqual(RohanTalents.StoryMaxInk, bar.Value, 1e-3f);

            // Draw vertical LMB ink wall at x = 320 from y = -200 to y = +200
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, -200f), RohanStoryAbility.OpWallStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 200f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 200f), RohanStoryAbility.OpLift)));
            Assert.Less(story.Ink, RohanTalents.StoryMaxInk, "Drawing ink wall must spend ink");
            Assert.Greater(story.Segments.Count, 0);

            // Enemy tries to walk straight through x = 320 -> blocked on the left side of the wall!
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(520f, 0f))));
            StepSeconds(sim, 1.0f);
            Assert.Less(enemy.Position.X, 320f - 10f, "Impassable ink wall must block walking straight across");

            // Ink slowly regenerates after pause (150 max, 3.75/s regen)
            Assert.AreEqual(150f, RohanTalents.StoryMaxInk, 1e-3f);
            float inkAfterPause = story.Ink;
            StepSeconds(sim, 1.5f);
            Assert.AreEqual(inkAfterPause + RohanTalents.StoryInkRegenPerSec * 1.5f, story.Ink, 0.15f, "Ink must slowly regenerate at StoryInkRegenPerSec");

            // Rohan uses RMB eraser across the wall -> erases overlapping wall segments and opens passage
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(260f, 0f), RohanStoryAbility.OpEraseStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(380f, 0f), RohanStoryAbility.OpEraseMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(380f, 0f), RohanStoryAbility.OpLift)));

            // Rohan walks directly across x = 320 via his eraser path
            rohan.Position = new Vector2(260f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.Move(new Vector2(380f, 0f))));
            StepSeconds(sim, 0.8f);
            Assert.Greater(rohan.Position.X, 340f, "Rohan must pass freely along his eraser path");

            // After 6+ seconds total from last stroke, all drawn segments expire
            StepSeconds(sim, 6.2f);
            Assert.AreEqual(0, story.Segments.Count, "Drawn ink walls and eraser paths must expire after 6 s");
        }

        [Test]
        public void YellowWriteStory_AlliesPassWallsFreely_EnemyWallsActAsBreakableLvl1Shield()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var ally = SpawnRohan(sim, 0, new Vector2(120f, 0f));
            var enemy = SpawnRohan(sim, 1, new Vector2(520f, 0f));
            Unlock(sim, rohan, RohanTalents.WriteStory);

            var story = RohanStoryAbility.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, -200f), RohanStoryAbility.OpWallStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 200f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 200f), RohanStoryAbility.OpLift)));
            int wallCountInitial = story.Segments.Count;
            Assert.Greater(wallCountInitial, 0);

            // 1. Ally walks straight through Rohan's ink wall without being blocked
            Assert.IsTrue(sim.Apply(ally, Order.Move(new Vector2(440f, 0f))));
            StepSeconds(sim, 1.0f);
            Assert.Greater(ally.Position.X, 410f, "Allies must pass freely through Rohan's ink walls");

            // Move ally back behind the wall for projectile tests
            ally.Position = new Vector2(120f, 0f);
            ally.MoveTarget = null;

            // 2. Allied LVL 1 projectile flies straight through the ink wall and hits enemy behind it
            float enemyHpBefore = enemy.Health;
            var allyQ = RohanQ.Of(ally);
            var allyProj = sim.LaunchProjectile(ally, allyQ, Vector2.UnitX, 1400f, 700f, 1f,
                ProjectileParams.Linear(40f, level: 1));
            Assert.IsNotNull(allyProj);
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(wallCountInitial, story.Segments.Count, "Allied projectiles must not damage Rohan's wall");
            Assert.Less(enemy.Health, enemyHpBefore, "Allied projectiles must pass through Rohan's wall to hit enemies");

            // 3. Enemy LVL 1 projectile is blocked by the ink wall like a LVL 1 shield (wall remains intact)
            float allyHpBefore = ally.Health;
            var enemyQ = RohanQ.Of(enemy);
            var enemyLvl1 = sim.LaunchProjectile(enemy, enemyQ, -Vector2.UnitX, 1400f, 700f, 1f,
                ProjectileParams.Linear(40f, level: 1));
            Assert.IsNotNull(enemyLvl1);
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-3f, "Ink wall must block enemy LVL 1 projectiles");
            Assert.AreEqual(wallCountInitial, story.Segments.Count, "LVL 1 projectile must not break LVL 1 shield wall");

            // 4. Enemy LVL 1 dash stops at the ink wall without breaking it
            var lvl1Dash = DashParams.Default(40f);
            lvl1Dash.Level = 1;
            lvl1Dash.Duration = 0.5f;
            sim.StartDash(enemy, enemyQ, new Vector2(120f, 0f), 1200f, lvl1Dash);
            StepSeconds(sim, 0.45f);
            Assert.Greater(enemy.Position.X, 320f + 10f, "Enemy LVL 1 dash must be blocked by the ink wall");
            Assert.AreEqual(wallCountInitial, story.Segments.Count, "Enemy LVL 1 dash must not break the ink wall");

            // 5. Enemy LVL 2 projectile shatters the ink wall section and continues through to hit ally behind it
            enemy.Position = new Vector2(520f, 0f);
            var enemyLvl2 = sim.LaunchProjectile(enemy, enemyQ, -Vector2.UnitX, 1400f, 700f, 1f,
                ProjectileParams.Linear(40f, level: 2));
            Assert.IsNotNull(enemyLvl2);
            StepSeconds(sim, 0.45f);
            Assert.Less(story.Segments.Count, wallCountInitial, "Enemy LVL 2 projectile must break the hit section of the ink wall");
            Assert.Less(ally.Health, allyHpBefore, "Enemy LVL 2 projectile must continue through the broken wall");

            // 6. Redraw wall and verify enemy LVL 2 dash shatters the wall and dashes straight through
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, -150f), RohanStoryAbility.OpWallStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 150f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 150f), RohanStoryAbility.OpLift)));
            int redrawnCount = story.Segments.Count;

            var lvl2Dash = DashParams.Default(40f);
            lvl2Dash.Level = 2;
            lvl2Dash.Duration = 0.5f;
            lvl2Dash.NoUnitHits = true;
            sim.StartDash(enemy, enemyQ, new Vector2(120f, 0f), 1200f, lvl2Dash);
            StepSeconds(sim, 0.45f);
            Assert.Less(enemy.Position.X, 200f, "Enemy LVL 2 dash must break through Rohan's ink wall");
            Assert.Less(story.Segments.Count, redrawnCount, "Enemy LVL 2 dash must shatter the crossed wall segments");
        }

        [Test]
        public void YellowWriteStory_BlocksLeiHengCloseQAndWStrikesAndAngledSlideDash_ShinLvl2Breaches()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, new Vector2(180f, 0f));
            var leiHeng = sim.Spawn(1, new Vector2(390f, 0f), 2400f, 340f, Loadouts.LeiHeng);
            Unlock(sim, rohan, RohanTalents.WriteStory);

            var story = RohanStoryAbility.Of(rohan);
            Assert.IsNotNull(story);
            // Draw L-shaped vertical + top-cap ink wall at x = 320 between Rohan (180,0) and Lei Heng (390,0)
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, -200f), RohanStoryAbility.OpWallStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 200f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(460f, 200f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(460f, 200f), RohanStoryAbility.OpLift)));
            int wallCount = story.Segments.Count;
            Assert.Greater(wallCount, 0);

            // 1. Lei Heng close-range Q flurry (LVL 1, 2x 125 u melee step) must NOT pass through the ink wall
            var q = LeiHengQ.Of(leiHeng);
            int qIdx = AbilityIndexOf(leiHeng, q);
            Assert.IsTrue(sim.Apply(leiHeng, Order.Cast(qIdx, rohan.Position)));
            StepSeconds(sim, 0.70f);
            Assert.Greater(leiHeng.Position.X, 320f + 15f, "Lei Heng LVL 1 close Q strikes must not pass through Rohan's ink wall");
            Assert.AreEqual(wallCount, story.Segments.Count, "LVL 1 close Q strikes must not break the ink wall");

            // 2. Lei Heng close-range W flurry (LVL 1, 3x 125 u melee step) must NOT pass through the ink wall
            leiHeng.Position = new Vector2(390f, 0f);
            var w = LeiHengW.Of(leiHeng);
            int wIdx = AbilityIndexOf(leiHeng, w);
            Assert.IsTrue(sim.Apply(leiHeng, Order.Cast(wIdx, rohan.Position)));
            StepSeconds(sim, 0.95f);
            Assert.Greater(leiHeng.Position.X, 320f + 15f, "Lei Heng LVL 1 close W strikes must not pass through Rohan's ink wall");
            Assert.AreEqual(wallCount, story.Segments.Count, "LVL 1 close W strikes must not break the ink wall");

            // 3. Lei Heng angled Q dash (DashTerrainMode.Slide, LVL 1) into the L-corner must NOT slip through
            leiHeng.Position = new Vector2(390f, 120f);
            q.CooldownRemaining = 0f;
            rohan.Position = new Vector2(0f, 0f); // outside CloseRange so Q enters ChargeDash
            Assert.IsTrue(sim.Apply(leiHeng, Order.Cast(qIdx, new Vector2(200f, 260f))));
            StepSeconds(sim, q.CastTime + 0.45f);
            Assert.IsTrue(leiHeng.Position.X > 320f + 10f || leiHeng.Position.Y < 200f - 10f,
                "Angled Slide dash into an L-shaped ink wall must not clip through the corner");
            Assert.Less(leiHeng.Position.Y, 200f - 10f, "Slide dash must stay on the inside of the horizontal wall cap");
            Assert.Greater(leiHeng.Position.X, 320f + 10f, "Slide dash must stay on the right side of the vertical wall");

            // 4. Mang-boosted Lei Heng (LVL 2 close Q strike) shatters the LVL 1 ink wall and steps through
            rohan.Position = new Vector2(180f, 0f);
            leiHeng.Position = new Vector2(390f, 0f);
            q.CooldownRemaining = 0f;
            q.RecastRemaining = 0f;
            leiHeng.modifiers.Add(new MangModifier { Parent = leiHeng, Caster = leiHeng, Remaining = 6f, Stacks = 1 });
            Assert.IsTrue(sim.Apply(leiHeng, Order.Cast(qIdx, rohan.Position)));
            StepSeconds(sim, 0.70f);
            Assert.Less(story.Segments.Count, wallCount, "Mang-boosted LVL 2 close Q strike must shatter Rohan's LVL 1 ink wall");
            Assert.Less(leiHeng.Position.X, 320f, "Mang-boosted LVL 2 close Q strike must step through the breached ink wall");
        }

        [Test]
        public void Snapshot_RoundTrips_RohanZealAndStorySegments()
        {
            var src = new Simulation();
            var rohan = SpawnRohan(src, 0, Vector2.Zero);
            var ally = src.Spawn(0, new Vector2(350f, 0f), 2000f, 320f, Loadouts.Ikki);

            Unlock(src, rohan, RohanTalents.Zeal);
            Unlock(src, rohan, RohanTalents.WriteStory);

            var f = RohanF.Of(rohan);
            Assert.IsTrue(src.Apply(rohan, Order.CastOn(AbilityIndexOf(rohan, f), ally.Id, ally.Position)));
            StepSeconds(src, f.CastTime + 0.04f);

            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(200f, -120f), RohanStoryAbility.OpWallStart)));
            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(200f, 120f), RohanStoryAbility.OpWallMove)));
            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(200f, 120f), RohanStoryAbility.OpLift)));
            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(80f, 0f), RohanStoryAbility.OpEraseStart)));
            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(180f, 0f), RohanStoryAbility.OpEraseMove)));
            Assert.IsTrue(src.Apply(rohan, Order.DrawStroke(new Vector2(180f, 0f), RohanStoryAbility.OpLift)));

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w);

            var dst = new Simulation();
            ms.Position = 0;
            using (var r = new BinaryReader(ms))
                dst.ReadState(r);

            var dstRohan = dst.GetUnit(rohan.Id);
            var dstF = RohanF.Of(dstRohan);
            var dstStory = RohanStoryAbility.Of(dstRohan);
            var srcStory = RohanStoryAbility.Of(rohan);

            Assert.AreEqual(f.ZealRecastReady, dstF.ZealRecastReady);
            Assert.AreEqual(f.ZealTargetId, dstF.ZealTargetId);
            Assert.AreEqual(srcStory.Ink, dstStory.Ink, 1e-4f);
            Assert.AreEqual(srcStory.InsideObstacleElapsed, dstStory.InsideObstacleElapsed, 1e-4f);
            Assert.AreEqual(srcStory.Segments.Count, dstStory.Segments.Count);
            for (int i = 0; i < srcStory.Segments.Count; i++)
            {
                Assert.AreEqual(srcStory.Segments[i].Kind, dstStory.Segments[i].Kind);
                Assert.AreEqual(srcStory.Segments[i].StrokeId, dstStory.Segments[i].StrokeId);
                Assert.AreEqual(srcStory.Segments[i].Remaining, dstStory.Segments[i].Remaining, 1e-4f);
            }
        }

        [Test]
        public void YellowWriteStory_EjectsRohanFromBuildingAfter4Seconds_AndPausesInkRegenOnEraserLine()
        {
            const int w = 32, h = 32;
            const float cell = 64f, origin = -1024f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cx = origin + (x + 0.5f) * cell;
                    float cy = origin + (y + 0.5f) * cell;
                    bool building = cx >= 192f && cx <= 512f && cy >= -256f && cy <= 256f;
                    flags[y * w + x] = building ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, origin, origin, w, h, cell, flags, zones, heights);
            var sim = new Simulation(nav: nav);
            var rohan = SpawnRohan(sim, 0, new Vector2(64f, 0f));
            var story = RohanStoryAbility.Of(rohan);
            Assert.IsNotNull(story);
            Unlock(sim, rohan, RohanTalents.WriteStory);

            // Draw an RMB eraser corridor from walkable ground (64, 0) into the center of the building (352, 0)
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(64f, 0f), RohanStoryAbility.OpEraseStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(352f, 0f), RohanStoryAbility.OpEraseMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(352f, 0f), RohanStoryAbility.OpLift)));
            Assert.Less(story.Ink, RohanTalents.StoryMaxInk);

            // 1. Standing on the RMB eraser line (even on walkable ground) must pause ink regeneration
            Assert.IsTrue(nav.IsWalkablePoint(rohan.Position.X, rohan.Position.Y));
            float inkOnEraser = story.Ink;
            StepSeconds(sim, RohanTalents.StoryInkRegenDelay + 1.5f);
            Assert.AreEqual(inkOnEraser, story.Ink, 1e-4f,
                "Ink must NOT regenerate while Rohan stands on an RMB eraser line");

            // 2. Stepping off the RMB eraser line immediately resumes ink regeneration
            rohan.Position = new Vector2(-300f, 0f);
            StepSeconds(sim, 1.0f);
            Assert.Greater(story.Ink, inkOnEraser + RohanTalents.StoryInkRegenPerSec * 0.85f,
                "Ink must regenerate once Rohan leaves the RMB eraser line");

            // 3. Draw fresh RMB eraser inside the building and place Rohan inside the building
            rohan.Position = new Vector2(64f, 0f);
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(64f, 0f), RohanStoryAbility.OpEraseStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(352f, 0f), RohanStoryAbility.OpEraseMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(352f, 0f), RohanStoryAbility.OpLift)));

            rohan.Position = new Vector2(352f, 0f);
            Assert.IsFalse(nav.IsWalkablePoint(rohan.Position.X, rohan.Position.Y), "Test position must lie inside building");

            StepSeconds(sim, 2.5f);
            Assert.IsFalse(nav.IsWalkablePoint(rohan.Position.X, rohan.Position.Y), "Rohan may stay inside building up to 4 s");
            Assert.AreEqual(2.5f, story.InsideObstacleElapsed, 0.05f);

            // Snapshot must preserve InsideObstacleElapsed accurately
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                var mirror = new Simulation(isAuthority: false, nav: nav);
                ms.Position = 0;
                using (var br = new BinaryReader(ms))
                    mirror.ReadState(br);
                var mirrorStory = RohanStoryAbility.Of(mirror.GetUnit(rohan.Id));
                Assert.AreEqual(story.InsideObstacleElapsed, mirrorStory.InsideObstacleElapsed, 1e-4f);
            }

            // Redrawing another RMB eraser inside the building must NOT reset the 4 s timer or allow ink regen
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(320f, 0f), RohanStoryAbility.OpEraseStart)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(384f, 0f), RohanStoryAbility.OpEraseMove)));
            Assert.IsTrue(sim.Apply(rohan, Order.DrawStroke(new Vector2(384f, 0f), RohanStoryAbility.OpLift)));
            float inkAfterRedraw = story.Ink;

            StepSeconds(sim, 1.3f); // 3.8 s total inside building
            Assert.IsFalse(nav.IsWalkablePoint(rohan.Position.X, rohan.Position.Y), "Must not eject before 4 s");
            Assert.AreEqual(inkAfterRedraw, story.Ink, 1e-4f, "Ink must stay paused while standing on eraser inside building");

            // Stepping past 4.0 s must push Rohan out onto walkable ground and emit CueObstacleEject
            bool sawEjectCue = false;
            int ticks = TestTime.Ticks(0.35f);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == rohan.Id && ev.SecondaryId == RohanStoryAbility.CueObstacleEject)
                        sawEjectCue = true;
            }

            Assert.IsTrue(nav.IsWalkablePoint(rohan.Position.X, rohan.Position.Y),
                "Rohan must be pushed out of the building after 4 seconds");
            Assert.AreEqual(0f, story.InsideObstacleElapsed, 1e-4f, "Inside-obstacle timer must reset after ejection");
            Assert.IsTrue(sawEjectCue, "Ejection must emit CueObstacleEject");
        }

        [Test]
        public void YellowTalent_ImmortalArt_RangeSlowDashSlowPageRip_AndSnapshot()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var farLooking = sim.Spawn(1, new Vector2(840f, 0f), 2000f, 400f, Loadouts.Ikki);
            var facingAway = sim.Spawn(1, new Vector2(550f, 0f), 2000f, 400f, Loadouts.Ikki);
            var behindOutOfCone = sim.Spawn(1, new Vector2(-500f, 0f), 2000f, 400f, Loadouts.Ikki);

            Simulation.Face(farLooking, -Vector2.UnitX, instant: true);
            Simulation.Face(facingAway, Vector2.UnitX, instant: true);
            Simulation.Face(behindOutOfCone, Vector2.UnitX, instant: true);

            var t = RohanT.Of(rohan);
            Assert.AreEqual(700f, t.EffectiveConeRange(rohan), 1e-3f);
            Assert.AreEqual(0f, t.InnerRangeHintFor(rohan), 1e-3f);

            Unlock(sim, rohan, RohanTalents.ImmortalArt);
            Unlock(sim, rohan, RohanTalents.RippedPageDuration);

            Assert.AreEqual(900f, t.EffectiveConeRange(rohan), 1e-3f);
            Assert.AreEqual(900f, t.RangeHintFor(rohan), 1e-3f);
            Assert.AreEqual(900f, t.AreaHintFor(rohan), 1e-3f);
            Assert.AreEqual(300f, t.InnerRangeHintFor(rohan), 1e-3f);

            int tIdx = AbilityIndexOf(rohan, t);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(tIdx, new Vector2(900f, 0f))));
            StepSeconds(sim, t.CastTime + 0.05f);
            Assert.IsTrue(t.IsShowingArt);

            // Both farLooking (840 u) and facingAway (550 u, facing away) must get 35% MS & dash slow.
            float slowFactor = 1f - RohanTalents.ImmortalArtSlowPercent * 0.01f;
            Assert.IsNotNull(RohanArtSlowModifier.Of(farLooking, rohan));
            Assert.IsNotNull(RohanArtSlowModifier.Of(facingAway, rohan));
            Assert.IsNull(RohanArtSlowModifier.Of(behindOutOfCone, rohan));
            Assert.AreEqual(400f * slowFactor, farLooking.CurrentMoveSpeed, 1e-2f, "Enemy at 840 u in cone must be slowed by 35%");
            Assert.AreEqual(400f * slowFactor, facingAway.CurrentMoveSpeed, 1e-2f, "Back-turned enemy in cone must still be slowed by 35%");
            Assert.AreEqual(slowFactor, facingAway.DashSpeedMultiplier, 1e-3f, "Back-turned enemy dash speed must be slowed by 35%");
            Assert.AreEqual(400f, behindOutOfCone.CurrentMoveSpeed, 1e-2f);

            // Actual dash inside cone travels at slowed speed (1000 u/s * 0.65 * 0.2 s = ~130 u instead of ~200 u).
            float dashStartY = facingAway.Position.Y;
            var dp = DashParams.Default(40f);
            dp.Duration = 0.25f;
            dp.NoUnitHits = true;
            sim.StartDash(facingAway, facingAway.Abilities[0], new Vector2(550f, 400f), 1000f, dp);
            StepSeconds(sim, 0.20f);
            float dashed = facingAway.Position.Y - dashStartY;
            Assert.That(dashed, Is.InRange(115f, 155f), $"Dash inside Immortal Art cone must move at ~65% speed (moved {dashed:0.0} u)");

            // Snapshot mid-channel preserves RohanT state and RohanArtSlowModifier.
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);
            var dst = new Simulation();
            ms.Position = 0;
            using (var r = new BinaryReader(ms))
                dst.ReadState(r);
            Assert.IsTrue(RohanT.Of(dst.GetUnit(rohan.Id)).IsShowingArt);
            var dstSlow = RohanArtSlowModifier.Of(dst.GetUnit(farLooking.Id), dst.GetUnit(rohan.Id));
            Assert.IsNotNull(dstSlow);
            Assert.AreEqual(RohanTalents.ImmortalArtSlowPercent, dstSlow.SlowPercent, 1e-3f);

            // Complete gaze (1.0 s total): farLooking at 840 u gets book-face silence/mute AND a ripped page (10 s with white talent).
            StepSeconds(sim, 0.85f);
            Assert.IsNotNull(RohanArtBookModifier.Of(farLooking, rohan), "Enemy at 840 u looking at art must be booked");
            var ripped = RohanRippedPageModifier.Of(farLooking, rohan);
            Assert.IsNotNull(ripped, "Immortal Art trigger must rip a random QWER page");
            Assert.AreEqual(1, ripped.Count);
            float expectedRipDur = RohanE.Of(rohan).EffectiveDisableDuration(rohan);
            Assert.Greater(ripped.Remaining, expectedRipDur - 1.0f, "Ripped page from T must benefit from white +2 s duration talent");
            Assert.IsNull(RohanArtBookModifier.Of(facingAway, rohan), "Back-turned enemy must not be booked");
            Assert.IsNull(RohanRippedPageModifier.Of(facingAway, rohan), "Back-turned enemy must not lose a page");

            // Cancelling T immediately clears the cone slow.
            Assert.IsTrue(sim.Apply(rohan, Order.Stop()));
            Assert.IsFalse(t.IsShowingArt);
            Assert.IsNull(RohanArtSlowModifier.Of(farLooking, rohan));
            Assert.IsNull(RohanArtSlowModifier.Of(facingAway, rohan));
        }

        [Test]
        public void YellowTalent_ImmortalArt_RepelsWithin300AroundRohan_AndRespectsInterruptSafety()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var closeFront = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var closeBehind = sim.Spawn(1, new Vector2(-180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var charmEnemy = sim.Spawn(1, new Vector2(0f, -180f), 2000f, 320f, Loadouts.Ikki);

            Unlock(sim, rohan, RohanTalents.ImmortalArt);

            var charm = sim.ApplyModifier<ReactionCharmModifier>(charmEnemy, charmEnemy, 2f);
            charm.StunGuardActive = true;

            var t = RohanT.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), new Vector2(500f, 0f))));
            StepSeconds(sim, t.CastTime + 0.45f);

            Assert.Greater(closeFront.Position.X, 290f, "Front enemy within 300 u must be pushed outward");
            Assert.Less(closeBehind.Position.X, -290f, "Rear enemy within 300 u must also be pushed outward");
            Assert.AreEqual(-180f, charmEnemy.Position.Y, 1e-2f, "Reaction Charm stun-guarded enemy must not be pushed");

            // Separate simulation so IkkiCombo's own 500 u push does not displace Rohan away from other targets.
            var sim2 = new Simulation();
            var rohan2 = SpawnRohan(sim2, 0, Vector2.Zero);
            var comboIkki = sim2.Spawn(1, new Vector2(0f, 180f), 2000f, 320f, Loadouts.Ikki);
            Unlock(sim2, rohan2, RohanTalents.ImmortalArt);

            Assert.IsTrue(sim2.Apply(comboIkki, Order.Cast(4, Vector2.Zero)));
            StepSeconds(sim2, IkkiF.StanceTime + 0.05f);
            var ikkiCombo = IkkiCombo.Of(comboIkki);
            Assert.IsTrue(sim2.Apply(comboIkki, Order.Cast(AbilityIndexOf(comboIkki, ikkiCombo), Vector2.Zero)));

            var t2 = RohanT.Of(rohan2);
            Assert.IsTrue(sim2.Apply(rohan2, Order.Cast(AbilityIndexOf(rohan2, t2), new Vector2(0f, 500f))));
            StepSeconds(sim2, t2.CastTime + 0.30f);

            Assert.AreEqual(180f, comboIkki.Position.Y, 1e-2f, "Combo-casting enemy must never be pushed by Rohan T");
            Assert.AreEqual(ikkiCombo, comboIkki.Casting, "Rohan T must never interrupt enemy combo cast");
        }

        [Test]
        public void WhiteTalent_DamageER_BoostsE_PaperStack_And_R_IntScaling()
        {
            var simBase = new Simulation();
            var rBase = SpawnRohan(simBase, 0, Vector2.Zero);
            var eBase = simBase.Spawn(1, new Vector2(120f, 0f), 2000f, 320f, Loadouts.Ikki);
            eBase.MagicResistance = 0f;

            var simBuff = new Simulation();
            var rBuff = SpawnRohan(simBuff, 0, Vector2.Zero);
            var eBuff = simBuff.Spawn(1, new Vector2(120f, 0f), 2000f, 320f, Loadouts.Ikki);
            eBuff.MagicResistance = 0f;
            Unlock(simBuff, rBuff, RohanTalents.DamageER);

            // Unit-targeted E damage: 10% max HP -> 10% max HP + 0.6 x INT
            var eb1 = RohanE.Of(rBase);
            var eb2 = RohanE.Of(rBuff);
            Assert.IsTrue(simBase.Apply(rBase, Order.CastOn(AbilityIndexOf(rBase, eb1), eBase.Id, eBase.Position)));
            Assert.IsTrue(simBuff.Apply(rBuff, Order.CastOn(AbilityIndexOf(rBuff, eb2), eBuff.Id, eBuff.Position)));
            StepSeconds(simBase, eb1.CastTime + eb1.StunDuration + 0.10f);
            StepSeconds(simBuff, eb2.CastTime + eb2.StunDuration + 0.10f);
            float dmgEBase = 2000f - eBase.Health;
            float dmgEBuff = 2000f - eBuff.Health;
            Assert.AreEqual(200f, dmgEBase, 1f);
            Assert.AreEqual(200f + rBuff.Intelligence * RohanTalents.DamageEIntBonus, dmgEBuff, 1f);

            // Extra INT (+10 from Intelligence talent) scales E bonus further
            Unlock(simBuff, rBuff, RohanTalents.Intelligence);
            eb2.CooldownRemaining = 0f;
            eBuff.Health = 2000f;
            eBuff.Position = new Vector2(120f, 0f);
            Assert.IsTrue(simBuff.Apply(rBuff, Order.CastOn(AbilityIndexOf(rBuff, eb2), eBuff.Id, eBuff.Position)));
            StepSeconds(simBuff, eb2.CastTime + eb2.StunDuration + 0.10f);
            Assert.AreEqual(200f + rBuff.Intelligence * RohanTalents.DamageEIntBonus, 2000f - eBuff.Health, 1f);

            // Paper Stack contact damage: 1.0 x INT -> 1.2 x INT
            var stackBase = RohanPaperStack.Of(rBase);
            var stackBuff = RohanPaperStack.Of(rBuff);
            eBase.Health = 2000f;
            eBuff.Health = 2000f;
            eBase.Position = new Vector2(300f, 0f);
            eBuff.Position = new Vector2(300f, 0f);
            Assert.IsTrue(simBase.Apply(rBase, Order.Cast(AbilityIndexOf(rBase, eb1), eBase.Position)));
            Assert.IsTrue(simBuff.Apply(rBuff, Order.Cast(AbilityIndexOf(rBuff, eb2), eBuff.Position)));
            StepSeconds(simBase, stackBase.CastTime + 0.08f);
            StepSeconds(simBuff, stackBuff.CastTime + 0.08f);
            Assert.AreEqual(rBase.Intelligence * RohanQ.Of(rBase).DamageMultiplier, 2000f - eBase.Health, 1f);
            Assert.AreEqual(rBuff.Intelligence * (RohanQ.Of(rBuff).DamageMultiplier + RohanTalents.DamagePaperStackIntBonus),
                2000f - eBuff.Health, 1f);

            // R damage: 2.00 x INT -> 2.40 x INT
            eBase.Health = 2000f;
            eBuff.Health = 2000f;
            eBase.Position = new Vector2(200f, 0f);
            eBuff.Position = new Vector2(200f, 0f);
            var rb1 = RohanR.Of(rBase);
            var rb2 = RohanR.Of(rBuff);
            Assert.IsTrue(simBase.Apply(rBase, Order.Cast(AbilityIndexOf(rBase, rb1), eBase.Position)));
            Assert.IsTrue(simBuff.Apply(rBuff, Order.Cast(AbilityIndexOf(rBuff, rb2), eBuff.Position)));
            StepSeconds(simBase, rb1.CastTime + 0.90f);
            StepSeconds(simBuff, rb2.CastTime + 0.90f);
            float dmgRBase = 2000f - eBase.Health;
            float dmgRBuff = 2000f - eBuff.Health;
            Assert.AreEqual(rBase.Intelligence * rb1.DamageMultiplier, dmgRBase, 1f);
            Assert.AreEqual(rBuff.Intelligence * (rb2.DamageMultiplier + RohanTalents.DamageRIntBonus), dmgRBuff, 1f);
        }

        [Test]
        public void RedTalent_HarmfulArt_ExtendsBookDuration_BoostsPageDamage_AndAppliesCumulativeThresholds3To8()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 350f, Loadouts.Ikki);
            enemy.MagicResistance = 0.25f;

            var standCtrl = RohanStandController.Of(rohan);
            var e = RohanE.Of(rohan);

            // Before Red talent: D duration is 10 s, page rip is 10% max HP, ripping does not stack HarmfulArt.
            Assert.AreEqual(10f, standCtrl.GetPowerDuration((byte)RohanBookPower.Ink, rohan), 1e-3f);
            Assert.AreEqual(10f, e.EffectivePageMaxHealthPercent(rohan), 1e-3f);
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 1, out _, e));
            Assert.IsNull(RohanHarmfulArtModifier.Of(enemy, rohan));
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);

            // Unlock Red talent «Искусство во вред» (Rooster, node 13)
            Unlock(sim, rohan, RohanTalents.HarmfulArt);
            Assert.AreEqual(15f, standCtrl.GetPowerDuration((byte)RohanBookPower.Ink, rohan), 1e-3f);
            Assert.AreEqual(RohanTalents.HarmfulArtPageMaxHealthPercent, e.EffectivePageMaxHealthPercent(rohan), 1e-3f);

            // Trigger D written rule -> deals 13% max HP damage, applies 15 s perception debuff, AND adds 1 HarmfulArt stack.
            standCtrl.SetBookHandForTest(
                RohanBookCondition.FleeFromRohan, RohanBookCondition.WatchRohan, RohanBookCondition.UsePig,
                RohanBookEffect.Doubles, RohanBookEffect.Health, RohanBookEffect.Sounds,
                RohanBookPower.Ink, RohanBookPower.Draft, RohanBookPower.Sketch);
            Assert.IsTrue(standCtrl.TryPrepareBookCommand(sim, rohan, 0, 0, 0, 0));
            int dIdx = AbilityIndexOf(rohan, standCtrl);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, standCtrl.CastTime + 0.05f);
            StepSeconds(sim, RohanBookData.ArmGraceSeconds + 0.05f);
            float hpBeforeRule = enemy.Health;
            enemy.Position = new Vector2(900f, 0f); // violate FleeFromRohan (> 800 u)
            StepSeconds(sim, 0.05f);
            var cmdDebuff = enemy.FindModifier<RohanCommandDebuffModifier>();
            Assert.IsNotNull(cmdDebuff);
            Assert.AreEqual(15f, cmdDebuff.TotalDuration, 1e-3f, "Harmful Art must extend D debuff duration to 15 s");
            // 13% of 4000 = 520 raw, * (1 - 0.25 MR) = 390
            float expectedRipDmg = enemy.MaxHealth * (RohanTalents.HarmfulArtPageMaxHealthPercent * 0.01f) * (1f - enemy.MagicResistance);
            Assert.AreEqual(expectedRipDmg, hpBeforeRule - enemy.Health, 1.5f, "Harmful Art D rule rip must deal 13% max HP raw damage");
            var harmful = RohanHarmfulArtModifier.Of(enemy, rohan);
            Assert.IsNotNull(harmful);
            Assert.AreEqual(1, harmful.Stacks);

            // Undispellable by strong dispel
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: true);
            Assert.AreSame(harmful, RohanHarmfulArtModifier.Of(enemy, rohan));

            float baseVision = sim.GetUnitVision(enemy).Radius;
            var enemyQ = enemy.Abilities[0]; // Ikki Q (LVL 1, base CD > 0)
            float baseCd = enemyQ.EffectiveCooldown(enemy);
            float baseCastScale = enemy.TimeScaleFor(TimeChannel.Cast);
            int baseLvl1 = enemyQ.EffectiveCombatLevel(enemy); // 1
            Ability enemyLvl2 = null;
            for (int i = 0; i < enemy.Abilities.Count; i++)
                if (enemy.Abilities[i].BaseCombatLevel >= 2 && enemy.Abilities[i].BaseCombatLevel <= 5) { enemyLvl2 = enemy.Abilities[i]; break; }
            Assert.IsNotNull(enemyLvl2);
            int baseLvl2 = enemyLvl2.EffectiveCombatLevel(enemy);
            Assert.GreaterOrEqual(baseLvl2, 2);

            // Stack 2: still no threshold penalties yet
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 2, out _, e));
            Assert.AreEqual(2, harmful.Stacks);
            Assert.AreEqual(baseVision, sim.GetUnitVision(enemy).Radius, 1e-2f);

            // Stack 3: -200 vision
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 3, out _, e));
            Assert.AreEqual(3, harmful.Stacks);
            Assert.AreEqual(baseVision - 200f, sim.GetUnitVision(enemy).Radius, 1e-2f, "3 stacks must reduce vision by 200");
            Assert.AreEqual(1f, enemy.CooldownMultiplier, 1e-4f);
            Assert.AreEqual(1f, enemy.OutgoingDamageMultiplier, 1e-4f);

            // Stack 4: +20% cooldowns, -20% all outgoing damage
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 4, out _, e));
            Assert.AreEqual(4, harmful.Stacks);
            Assert.AreEqual(1.20f, enemy.CooldownMultiplier, 1e-4f, "4 stacks must increase cooldowns by 20%");
            Assert.AreEqual(baseCd * 1.20f, enemyQ.EffectiveCooldown(enemy), 1e-3f);
            Assert.AreEqual(0.80f, enemy.OutgoingDamageMultiplier, 1e-4f, "4 stacks must reduce all outgoing damage by 20%");
            float rohanHpBefore = rohan.Health;
            float dealt = sim.ApplyDamage(enemy, rohan, 100f, preResistanceAmount: 100f);
            Assert.AreEqual(80f, dealt, 1e-2f, "4 stacks must reduce pure/all damage dealt by 20%");
            rohan.Health = rohanHpBefore;

            // Stack 5: healing disabled, -20% magic resist
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 5, out _, e));
            Assert.AreEqual(5, harmful.Stacks);
            Assert.IsTrue(enemy.HealingDisabled, "5 stacks must disable HP recovery");
            float hpBeforeHeal = enemy.Health;
            Assert.AreEqual(0f, sim.Heal(enemy, 500f), 1e-3f);
            Assert.AreEqual(hpBeforeHeal, enemy.Health, 1e-3f);
            Assert.AreEqual(0.05f, enemy.MagicResistance, 1e-4f, "5 stacks must reduce magic resistance by 20% (0.25 -> 0.05)");

            // Stack 6: castpoints slowed by 30%, all levels lowered by 1 (LVL 2 -> 1, LVL 1 -> 0, shields & clashes degraded)
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 6, out _, e));
            Assert.AreEqual(6, harmful.Stacks);
            Assert.AreEqual(baseCastScale * 0.70f, enemy.TimeScaleFor(TimeChannel.Cast), 1e-4f, "6 stacks must slow castpoints by 30%");
            Assert.AreEqual(baseLvl2 - 1, enemyLvl2.EffectiveCombatLevel(enemy), "6 stacks must lower LVL 2 skill to LVL 1");
            Assert.AreEqual(baseLvl1 - 1, enemyQ.EffectiveCombatLevel(enemy), "6 stacks must lower LVL 1 skill to LVL 0");
            Assert.AreEqual(0, Simulation.BoostDefenseLevel(enemy, 1), "6 stacks must lower LVL 1 defense to LVL 0");
            Assert.AreEqual(1, Simulation.BoostDefenseLevel(enemy, 2), "6 stacks must lower LVL 2 defense to LVL 1");
            // Degraded LVL 0 shield on enemy must be pierced by Rohan's LVL 1 attack
            var degradedShield = sim.ApplyDefense(enemy, enemy, Simulation.BoostDefenseLevel(enemy, 1), 2f, 360f, ParryKind.None);
            Assert.IsNotNull(degradedShield);
            Assert.AreEqual(0, degradedShield.Level);
            var pierceRes = sim.ResolveDefense(enemy, 1, Vector2.UnitX, rohan.Position, canParry: false, out _, attacker: rohan);
            Assert.AreEqual(DefenseResult.Pierced, pierceRes, "LVL 1 attack must pierce enemy's degraded LVL 0 shield");
            // Degraded LVL 0 attack from enemy must be blocked by Rohan's LVL 1 shield
            sim.ApplyDefense(rohan, rohan, 1, 2f, 360f, ParryKind.None);
            var blockRes = sim.ResolveDefense(rohan, enemyQ.EffectiveCombatLevel(enemy), -Vector2.UnitX, enemy.Position,
                canParry: false, out _, attackerAbility: enemyQ, attacker: enemy);
            Assert.AreEqual(DefenseResult.Blocked, blockRes, "LVL 1 shield must block enemy's degraded LVL 0 attack");
            sim.Dispel(rohan, strong: true, buffs: true, debuffs: false);

            // Stack 7: move speed locked at 100 with no possibility to raise (even with haste, absolute MS, and slow immunity)
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 7, out _, e));
            Assert.AreEqual(7, harmful.Stacks);
            Assert.AreEqual(100f, enemy.CurrentMoveSpeed, 1e-2f, "7 stacks must lock move speed to 100");
            var insp = sim.ApplyModifier<RohanInspirationModifier>(enemy, enemy, 5f);
            insp.MoveSpeedBonusValue = 300f;
            sim.ApplyModifier<RoundStartHasteModifier>(enemy, enemy, 5f);
            var haste = sim.ApplyModifier<HeiShadowExitHasteModifier>(enemy, enemy, 5f);
            haste.SpeedAbsolute = 600f;
            Assert.AreEqual(100f, enemy.CurrentMoveSpeed, 1e-2f, "Buffs, absolute MS, and slow immunity must not raise MS above 100");
            // Root (without competing absolute-speed haste) must still immobilize to 0 (never speed up to 100)
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: false);
            sim.ApplyModifier<RootModifier>(enemy, rohan, 1f);
            Assert.AreEqual(0f, enemy.CurrentMoveSpeed, 1e-2f, "Root must still hold speed at 0");
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: true);

            // Snapshot round-trip preserves HarmfulArt stacks and penalties
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var mirror = new Simulation();
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            var mirrorMod = RohanHarmfulArtModifier.Of(mirror.GetUnit(enemy.Id), mirror.GetUnit(rohan.Id));
            Assert.IsNotNull(mirrorMod);
            Assert.AreEqual(7, mirrorMod.Stacks);
            Assert.AreEqual(100f, mirror.GetUnit(enemy.Id).CurrentMoveSpeed, 1e-2f);

            // Stack 8: enemy is guaranteed to die — even through Protection (invulnerability) and Dante's Clock revive!
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, 5f);
            var clock = sim.ApplyModifier<DanteClockModifier>(enemy, enemy, 10f);
            Assert.IsNotNull(clock);
            // Trigger 8th rip via D rule (or direct RecordRippedPage via TryRipRandomSkill on non-protected target)
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: false); // remove Protection for TryRipRandomSkill contact, then re-apply to test ExecuteGuaranteedKill directly too
            sim.ApplyModifier<MetalBatUndyingModifier>(enemy, enemy, 5f); // PreventsLethalDamage
            Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohan, enemy, e.EffectiveDisableDuration(rohan), 8, out _, e));
            Assert.IsFalse(enemy.IsAlive, "8 stacks must guaranteed-kill the enemy even through lethal damage prevention");
            Assert.IsFalse(enemy.RoundRevivePending, "8 stacks must prevent revives like Dante's Clock");
            Assert.IsNull(DanteClockModifier.Of(enemy));
            var afterKillMod = RohanHarmfulArtModifier.Of(enemy, rohan);
            Assert.IsNotNull(afterKillMod, "HarmfulArt modifier survives death until round reset");
            Assert.IsFalse(afterKillMod.SurvivesRoundReset, "HarmfulArt modifier must be cleared on round reset");

            // Training/round restore clears HarmfulArt stacks cleanly
            sim.RestoreTrainingUnits();
            Assert.IsNull(RohanHarmfulArtModifier.Of(enemy, rohan), "Round/training restore must clear HarmfulArt stacks");
        }

        [Test]
        public void HarmfulArt_ClearsOnRealRoundTransition_AndDegradesStoryWallToLevel0()
        {
            var sim = new Simulation();
            var rohanA = SpawnRohan(sim, 0, Vector2.Zero);
            var rohanB = SpawnRohan(sim, 1, new Vector2(200f, 0f));
            Unlock(sim, rohanA, RohanTalents.HarmfulArt);
            Unlock(sim, rohanB, RohanTalents.WriteStory);

            var eA = RohanE.Of(rohanA);
            for (int i = 0; i < 6; i++)
                Assert.IsTrue(RohanE.TryRipRandomSkill(sim, rohanA, rohanB, eA.EffectiveDisableDuration(rohanA), i + 1, out _, eA));
            Assert.AreEqual(6, RohanHarmfulArtModifier.Of(rohanB, rohanA)?.Stacks);
            Assert.AreEqual(0, RohanStoryAbility.EffectiveWallShieldLevel(rohanB),
                "6+ HarmfulArt stacks must degrade enemy Rohan's Ink Wall shield to LVL 0.");

            // Real round transition (Round 1 -> Round 2) must clear SurvivesRoundReset=false modifiers even when SurvivesDeath=true.
            sim.Rounds.Enabled = true;
            sim.StartRound();
            // Re-apply 6 stacks during Round 1 (after round 1 starts) and verify Round 2 start clears them.
            Assert.AreEqual(6, RohanHarmfulArtModifier.Of(rohanB, rohanA)?.Stacks);
            sim.StartRound();
            Assert.IsNull(RohanHarmfulArtModifier.Of(rohanB, rohanA),
                "StartRound(Round 2) must clear HarmfulArt stacks from enemy heroes between rounds.");
        }

        [Test]
        public void ImmortalArt_RepelRespectsShieldsAndCombatDashes()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var shielded = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var dasher = sim.Spawn(1, new Vector2(0f, 180f), 2000f, 320f, Loadouts.Ikki);
            Unlock(sim, rohan, RohanTalents.ImmortalArt);

            sim.ApplyDefense(shielded, shielded, level: 1, duration: 2f, angle: 360f, parry: ParryKind.None);
            sim.StartDash(dasher, null, new Vector2(0f, -400f), 100f,
                new DashParams { Level = 1, Duration = 2f, HitRadius = 1f });

            var t = RohanT.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), new Vector2(500f, 0f))));
            StepSeconds(sim, t.CastTime + 0.30f);

            Assert.AreEqual(180f, shielded.Position.X, 1e-2f, "Immortal Art repel must not push through a LVL 1+ shield.");
            Assert.IsNotNull(dasher.Dash, "Immortal Art repel must not interrupt a LVL 1+ combat dash.");
        }

        static MapNavGrid CreateOpenNavGrid()
        {
            const int w = 96, h = 32;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            return MapNavGrid.Create(w, h, cell, -1024f, -1024f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void BaseD_TopBarGlobalCast_WorksFirst15sWithoutTalent_AndSwitchesToInRangeAfter()
        {
            var sim = new Simulation { Nav = CreateOpenNavGrid() };
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(3600f, 0f), 2000f, 320f, Loadouts.Ikki);
            sim.StartMatch(Vector2.Zero, new Vector2(3600f, 0f), buyTime: 1.0f);

            var d = RohanStandController.Of(rohan);
            int dIdx = AbilityIndexOf(rohan, d);
            Assert.AreEqual(150f, d.CursorSnapRadius, 1e-4f, "Rohan D must expose 150 u forgiving cursor radius.");
            d.SetBookHandForTest(
                RohanBookCondition.UsePig, RohanBookCondition.ShowBack, RohanBookCondition.WatchRohan,
                RohanBookEffect.Cursors, RohanBookEffect.Health, RohanBookEffect.Cooldowns,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 0, 0, 0, 0));
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 1, 1, 1, 1));

            // During buy phase top-bar casting is closed.
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsFalse(d.CanCastViaTopBar(sim, rohan));
            Assert.IsFalse(d.CanCastGloballyViaTopBar(sim, rohan));

            // Finish buy phase -> round combat starts; base Rohan (no HarmfulArt) gets 15 s global top-bar window.
            StepSeconds(sim, 1.1f);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.IsFalse(RohanTalents.HasHarmfulArt(rohan));
            rohan.Position = Vector2.Zero;
            enemy.Position = new Vector2(3600f, 0f);
            Assert.IsFalse(sim.IsVisibleTo(enemy, rohan), "Enemy at 3600 u must be in fog of war.");

            Assert.IsTrue(d.CanCastViaTopBar(sim, rohan));
            Assert.IsTrue(d.CanCastGloballyViaTopBar(sim, rohan));
            Assert.IsTrue(d.CanCastViaTopBarOn(sim, rohan, enemy));
            Assert.AreEqual(0f, d.UnitCastRangeFor(sim, rohan, enemy), 1e-4f, "Global top-bar D window must ignore range.");
            Simulation.Face(rohan, Vector2.UnitY, instant: true);
            Vector2 startPos = rohan.Position;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + 0.05f);

            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Base top-bar D must inscribe rule globally through fog in first 15 s.");
            Assert.AreEqual(startPos, rohan.Position, "Global top-bar cast must not make Rohan walk toward the fogged enemy.");
            Assert.Greater(rohan.Facing.Y, 0.9f, "Casting on a fogged enemy via top bar must not leak direction by snapping facing.");

            // Round-trip snapshot preserves roundCombatElapsed so top-bar window stays synchronized.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            var mRohan = mirror.GetUnit(rohan.Id);
            Assert.AreEqual(d.TopBarWindowRemaining(sim, rohan), RohanStandController.Of(mRohan).TopBarWindowRemaining(mirror, mRohan), 0.05f);

            // Advance past 15 s -> global window closes, top-bar remains available only for visible enemies in range.
            StepSeconds(sim, 15.2f);
            d.ClearTargetCooldowns();
            Assert.IsTrue(d.CanCastViaTopBar(sim, rohan), "Base top-bar D remains available after 15 s for in-range targets.");
            Assert.IsFalse(d.CanCastGloballyViaTopBar(sim, rohan), "Global top-bar window must close after 15 s of round combat.");
            Assert.AreEqual(d.EffectiveCastRange(rohan), d.UnitCastRangeFor(sim, rohan, enemy), 1e-4f);
            Assert.IsFalse(d.CanCastViaTopBarOn(sim, rohan, enemy), "Fogged distant enemy must not be top-bar targetable after 15 s.");
            Assert.IsFalse(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));

            // Visible enemy beyond CastRange (1000 u) is still blocked from top-bar cast.
            enemy.Position = new Vector2(1250f, 0f);
            Assert.IsTrue(sim.IsVisibleTo(enemy, rohan), "Enemy at 1250 u should be within hero vision.");
            Assert.IsFalse(d.IsTopBarTargetInRange(sim, rohan, enemy));
            Assert.IsFalse(d.CanCastViaTopBarOn(sim, rohan, enemy), "Enemy outside cast range must not be top-bar targetable after 15 s.");

            // Visible enemy inside CastRange (1000 u) IS top-bar targetable after 15 s.
            enemy.Position = new Vector2(850f, 0f);
            Assert.IsTrue(d.IsTopBarTargetInRange(sim, rohan, enemy));
            Assert.IsTrue(d.CanCastViaTopBarOn(sim, rohan, enemy), "Visible enemy inside cast range must be top-bar targetable after 15 s.");
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + 0.05f);
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
        }

        [Test]
        public void BeneficialArt_TopBarCast_WorksAnytimeForInRangeAlliesOnly()
        {
            var sim = new Simulation { Nav = CreateOpenNavGrid() };
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(1400f, 0f), 2000f, 320f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 320f, Loadouts.Ikki);
            sim.StartMatch(Vector2.Zero, new Vector2(600f, 0f), buyTime: 1.0f);

            Unlock(sim, rohan, RohanTalents.BeneficialArt);
            var d = RohanStandController.Of(rohan);
            int dIdx = AbilityIndexOf(rohan, d);
            d.SetAllyBookHandForTest(
                RohanAllyCondition.UnderFire, RohanAllyCondition.OnTheBrink, RohanAllyCondition.DiveIn,
                RohanAllyEffect.PlotArmor, RohanAllyEffect.Protagonist, RohanAllyEffect.Montage);
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 0, 0, 0, 0));
            Assert.IsTrue(d.TryPrepareBookCommand(sim, rohan, 1, 1, 1, 1));

            StepSeconds(sim, 1.1f);
            rohan.Position = Vector2.Zero;
            ally.Position = new Vector2(1400f, 0f);
            enemy.Position = new Vector2(600f, 0f);

            // Even in the first 15 s, BeneficialArt is never global: out-of-range ally is rejected, enemies are rejected.
            Assert.IsTrue(d.CanCastViaTopBar(sim, rohan));
            Assert.IsFalse(d.CanCastGloballyViaTopBar(sim, rohan));
            Assert.IsFalse(d.CanCastViaTopBarOn(sim, rohan, ally), "Out-of-range ally must not be top-bar targetable.");
            Assert.IsFalse(d.CanCastViaTopBarOn(sim, rohan, enemy), "Enemy must not be top-bar targetable in BeneficialArt mode.");
            Assert.IsTrue(d.CanCastViaTopBarOn(sim, rohan, rohan), "Rohan himself is in range and self-targetable in BeneficialArt mode.");

            // Advance well past 15 s -> in-range ally is still top-bar targetable anytime.
            StepSeconds(sim, 20.0f);
            ally.Position = new Vector2(800f, 0f);
            Assert.IsTrue(d.CanCastViaTopBar(sim, rohan));
            Assert.IsTrue(d.CanCastViaTopBarOn(sim, rohan, ally), "In-range ally must be top-bar targetable even after 15 s.");
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, ally.Id, ally.Position)));
            StepSeconds(sim, d.CastTime + 0.05f);
            Assert.IsNotNull(RohanAllyRuleModifier.Of(ally, rohan), "BeneficialArt top-bar D must inscribe blessing on in-range ally.");
        }
    }
}
