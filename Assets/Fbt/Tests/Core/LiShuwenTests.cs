using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
        }

        static float ExpectedShreddedDamage(Unit li, float startMr, params float[] multipliers) =>
            ExpectedShreddedDamageFrom(li, li.BaseAgility, startMr, 0f, 0f, multipliers);

        static float ExpectedShreddedStrDamage(Unit li, float startMr, params float[] multipliers) =>
            ExpectedShreddedDamageFrom(li, li.BaseStrength, startMr, 0f, 0f, multipliers);

        static float ExpectedShreddedDamageFrom(Unit li, float startStat, float startMr, float startDestruction, float startHarmony,
            params float[] multipliers)
        {
            var d = LiShuwenD.Of(li);
            float mrStep = d?.ShredMagicResistPerTick ?? 0f;
            bool hasDest = d != null && d.HasDestructionBar(li);
            bool hasHarm = d != null && d.HasHarmonyBar(li);
            float dest = startDestruction;
            float harm = startHarmony;
            float total = 0f;
            for (int i = 0; i < multipliers.Length; i++)
            {
                float stat = startStat
                    + (hasDest ? (dest - startDestruction) * d.DestructionStatsPerPoint : 0f)
                    + (hasHarm ? (harm - startHarmony) * d.HarmonyStatsPerPoint : 0f);
                float hit = stat * multipliers[i] * (1f - (startMr - i * mrStep));
                total += hit;
                if (hasHarm)
                    harm = Math.Max(0f, harm - (hit / 100f) * d.HarmonyLossPer100Damage);
                if (hasDest)
                    dest = Math.Min(d.DestructionMax, dest + (hit / 100f) * d.DestructionGainPer100Damage);
            }
            return total;
        }

        [Test]
        public void Q_ChargesUpTo2s_EarlyReleaseScalesDistanceAndDamage_FullChargeIsLvl2AndBlastsEnemy()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 5000f, 300f, Loadouts.Proto);

            var q = (LiShuwenQ)li.Abilities[0];
            Assert.AreEqual(2.0f, q.CastTime, 1e-4f);
            Assert.AreEqual(2, q.CombatLevel);
            Assert.AreEqual(LiShuwenCombo.AbilitySlotIndex, Loadouts.Slots(Loadouts.LiShuwen)[7], "Slot G must map to LiShuwenCombo");

            // 1. Early release (0.4s charge): launches immediately on second Q press at LVL 2 with scaled distance/damage.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.AreSame(q, li.Casting);
            Assert.AreEqual(2, q.EffectiveCombatLevel(li), "Q must always be LVL 2 even on partial charge");
            for (int i = 0; i < TestTime.Ticks(0.4f); i++) sim.Step();
            Assert.AreSame(q, li.Casting);
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))), "Second Q press must release charge early");
            Assert.IsNull(li.Casting);
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(2, li.Dash.Params.Level, "Early-released Q dash must still be LVL 2");

            float hpBeforeEarly = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(0.8f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            float earlyDmg = hpBeforeEarly - enemy.Health;
            Assert.Greater(earlyDmg, 0f);
            Assert.IsFalse(enemy.IsStunned, "Base Q without GhostLunge must knock back without stunning");
            Assert.IsNotNull(enemy.Knockback);
            Assert.IsTrue(q.RecastOpen, "Early-released Q hit must still open Q2 recast");
            Assert.Greater(q.CooldownRemaining, 0f);

            // 2. Full 2.0s charge on miss travels full MaxDashDistance (1650u) at LVL 2.
            var missSim = new Simulation();
            var mLi = SpawnLiShuwen(missSim, 0, 0f, 0f);
            var mQ = LiShuwenQ.Of(mLi);
            Assert.IsTrue(missSim.Apply(mLi, Order.Cast(0, new Vector2(2000f, 0f))));
            int beforeTicks = TestTime.Ticks(mQ.CastTime) - 1;
            for (int i = 0; i < beforeTicks; i++) missSim.Step();
            Assert.AreSame(mQ, mLi.Casting);
            missSim.Step();
            Assert.IsNull(mLi.Casting);
            Assert.IsNotNull(mLi.Dash);
            Assert.AreEqual(2, mLi.Dash.Params.Level, "Full 2.0s Q charge must launch at LVL 2");
            for (int i = 0; i < TestTime.Ticks(0.6f) && mLi.Dash != null; i++) missSim.Step();
            Assert.IsNull(mLi.Dash);
            Assert.AreEqual(mQ.MaxDashDistance, mLi.Position.X, 20f);
        }

        [Test]
        public void Q_DashStopsAtWall()
        {
            // 16x16 grid (64u cells = 1024u): walkable everywhere except column x >= 7 (x >= 448u).
            int w = 16, h = 16;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                flags[idx] = x < 7 ? MapNavGrid.NavWalkable : (byte)0;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w, h, 64f, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 128f, 512f);
            var q = LiShuwenQ.Of(li);

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(960f, 512f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.6f); i++) sim.Step();

            Assert.IsNull(li.Dash);
            Assert.Less(li.Position.X, 448f, "Q dash must stop before the wall");
            Assert.Greater(li.Position.X, 300f, "Q dash should advance up to the wall");
            Assert.IsTrue(nav.IsTraversable(li.Position.X, li.Position.Y));
        }

        [Test]
        public void Snapshot_RoundTripsLiShuwenCastAndDash()
        {
            var server = new Simulation();
            var li = SpawnLiShuwen(server, 0, 0f, 0f);
            Assert.IsTrue(server.Apply(li, Order.Cast(0, new Vector2(1200f, 0f))));

            // Mid-cast snapshot.
            for (int i = 0; i < TestTime.Ticks(0.5f); i++) server.Step();
            var mirror = new Simulation();
            RoundTrip(server, mirror);
            var mLi = mirror.GetUnit(li.Id);
            Assert.AreEqual(Loadouts.LiShuwen, mLi.Loadout);
            Assert.IsInstanceOf<LiShuwenQ>(mLi.Casting);
            Assert.AreEqual(li.CastRemaining, mLi.CastRemaining, 1e-4f);

            // Release charge early -> mid-dash snapshot.
            Assert.IsTrue(server.Apply(li, Order.Cast(0, new Vector2(1200f, 0f))));
            server.Step();
            Assert.IsNotNull(li.Dash);
            RoundTrip(server, mirror);
            mLi = mirror.GetUnit(li.Id);
            Assert.IsNotNull(mLi.Dash);
            Assert.AreEqual(li.Position.X, mLi.Position.X, 1e-3f);
        }

        [Test]
        public void W_TargetedShoulderStrike_01sCast_DamagesAndStunsTarget()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var w = (LiShuwenW)li.Abilities[1];
            float nearX = System.MathF.Min(150f, w.CastRange - 15f);
            var farEnemy = sim.Spawn(1, new Vector2(w.CastRange + 80f, 0f), 2000f, 300f, Loadouts.Proto);
            var nearEnemy = sim.Spawn(1, new Vector2(nearX, 0f), 2000f, 300f, Loadouts.Proto);

            Assert.IsTrue(w.RequiresUnitTarget);
            Assert.AreEqual(1, w.CombatLevel);
            Assert.AreEqual(1, w.EffectiveCombatLevel(li));
            Assert.AreEqual(0.2f, w.CastTime, 1e-4f);

            // Out-of-range target queues chase-to-cast instead of rejecting immediately.
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, farEnemy.Id, farEnemy.Position)));
            Assert.IsNull(li.Casting);
            Assert.IsTrue(li.HasPendingCast);
            Assert.AreEqual(1, li.PendingCastAbilityIndex);
            Assert.AreEqual(farEnemy.Id, li.PendingCastTargetId);
            Assert.IsNotNull(li.MoveTarget);

            // In-range target starts 0.1s cast immediately and clears pending chase.
            float startHp = nearEnemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, nearEnemy.Id, nearEnemy.Position)));
            Assert.IsFalse(li.HasPendingCast);
            Assert.AreSame(w, li.Casting);

            int beforeTicks = TestTime.Ticks(w.CastTime) - 1;
            for (int i = 0; i < beforeTicks; i++) sim.Step();
            Assert.AreSame(w, li.Casting, "W should still be casting just before 0.1s");
            Assert.AreEqual(startHp, nearEnemy.Health, 1e-3f);
            Assert.IsFalse(nearEnemy.IsStunned);

            // Next tick crosses 0.2s castpoint -> deals magical damage (Strength) + stun + 350u knockback + HitSeq.
            float startMr = nearEnemy.MagicResistance;
            float startStr = li.Strength;
            sim.Step();
            Assert.IsNull(li.Casting);
            float expectedDamage = startStr * w.DamageMultiplier * (1f - startMr);
            Assert.AreEqual(startHp - expectedDamage, nearEnemy.Health, 1e-2f);
            Assert.AreEqual(1, w.HitSeq);
            Assert.AreEqual(nearEnemy.Id, w.HitTargetId);
            Assert.IsTrue(nearEnemy.IsStunned);
            Assert.IsNotNull(nearEnemy.Knockback);
            Assert.AreEqual(230f, w.KnockbackDistance, 1e-3f);
            Assert.Greater(w.CooldownRemaining, 0f);

            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mW = LiShuwenW.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(1, mW.HitSeq);
            Assert.AreEqual(nearEnemy.Id, mW.HitTargetId);

            for (int i = 0; i < TestTime.Ticks(1f) && nearEnemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(nearEnemy.Knockback);
            float expectedKb = w.KnockbackDistance * LiShuwenTalents.KnockbackDistanceMultiplier(li, nearEnemy);
            Assert.AreEqual(nearX + expectedKb, nearEnemy.Position.X, 5f);
        }

        [Test]
        public void E_02sCast_DashesAndKnocksBack350Units_WithoutWallNoBonusStun()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(250f, 0f), 2000f, 300f, Loadouts.Proto);

            var e = (LiShuwenE)li.Abilities[2];
            Assert.AreEqual(0.2f, e.CastTime, 1e-4f);

            float startHp = enemy.Health;
            float startStr = li.Strength;
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreSame(e, li.Casting);

            int beforeTicks = TestTime.Ticks(e.CastTime) - 1;
            for (int i = 0; i < beforeTicks; i++) sim.Step();
            Assert.AreSame(e, li.Casting, "E should still be casting just before 0.2s");
            Assert.IsNull(li.Dash);

            sim.Step();
            Assert.IsNull(li.Casting);
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(2, li.Dash.AbilityIndex);

            // Step until dash hits and stops.
            for (int i = 0; i < TestTime.Ticks(1f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.Less(li.Position.X, 400f, "E dash must stop on hit rather than traveling full 550u");
            Assert.IsNotNull(enemy.Knockback);
            Assert.AreEqual(2, enemy.Knockback.SourceAbilityIndex);

            float expectedDamage = startStr * e.DamageMultiplier * (1f - enemy.BaseMagicResistance);
            Assert.AreEqual(startHp - expectedDamage, enemy.Health, 1e-2f);

            // Step until knockback finishes in open space.
            for (int i = 0; i < TestTime.Ticks(1f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback);
            float expectedKb = e.KnockbackDistance * LiShuwenTalents.KnockbackDistanceMultiplier(li, enemy);
            Assert.AreEqual(250f + expectedKb, enemy.Position.X, 5f);
            Assert.IsFalse(enemy.IsStunned, "Open-space knockback must not apply wall stun");
            Assert.AreEqual(startHp - expectedDamage, enemy.Health, 1e-2f);
        }

        [Test]
        public void E_KnockbackWallSlam_StunsAndDealsBonusDamage()
        {
            // 16x16 grid (64u cells = 1024u): walkable for x < 8 (x < 512u), wall at x >= 512u.
            int w = 16, h = 16;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                flags[idx] = x < 8 ? MapNavGrid.NavWalkable : (byte)0;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w, h, 64f, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 128f, 512f);
            var enemy = sim.Spawn(1, new Vector2(320f, 512f), 2000f, 300f, Loadouts.Proto);
            var e = (LiShuwenE)li.Abilities[2];

            float startHp = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 512f))));

            // Step until dash hits and starts knockback.
            for (int i = 0; i < TestTime.Ticks(1f) && enemy.Knockback == null; i++) sim.Step();
            Assert.IsNotNull(enemy.Knockback);
            Assert.AreEqual(2, enemy.Knockback.SourceAbilityIndex);

            // Snapshot round-trip during active knockback (initial + reuse path).
            var mirror = new Simulation(isAuthority: false, nav: nav);
            RoundTrip(sim, mirror);
            var mEnemy = mirror.GetUnit(enemy.Id);
            var mLiE = LiShuwenE.Of(mirror.GetUnit(li.Id));
            Assert.IsNotNull(mLiE);
            Assert.AreEqual(1, e.HitSeq);
            Assert.AreEqual(enemy.Id, e.HitTargetId);
            Assert.AreEqual(e.HitSeq, mLiE.HitSeq);
            Assert.AreEqual(e.HitTargetId, mLiE.HitTargetId);
            Assert.IsNotNull(mEnemy.Knockback);
            Assert.AreEqual(2, mEnemy.Knockback.SourceAbilityIndex);
            Assert.AreEqual(li.Id, mEnemy.Knockback.ClockOwnerId);
            Assert.AreEqual(enemy.Knockback.Duration, mEnemy.Knockback.Duration, 1e-4f);

            sim.Step();
            Assert.IsNotNull(enemy.Knockback, "Enemy should still be in knockback 1 tick before hitting the wall");
            RoundTrip(sim, mirror);
            Assert.IsNotNull(mEnemy.Knockback);
            Assert.AreEqual(2, mEnemy.Knockback.SourceAbilityIndex);
            Assert.AreEqual(enemy.Knockback.Elapsed, mEnemy.Knockback.Elapsed, 1e-4f);

            // Step predicted mirror into the wall -> WallHitSeq predicts on exact contact tick without mutating authority HP/stun.
            float mirrorHpBeforeWall = mEnemy.Health;
            for (int i = 0; i < TestTime.Ticks(1f) && mEnemy.Knockback != null; i++) mirror.Step();
            Assert.IsNull(mEnemy.Knockback);
            Assert.AreEqual(1, mLiE.WallHitSeq, "Predicted mirror must signal WallHitSeq on exact wall-contact tick");
            Assert.AreEqual(enemy.Id, mLiE.WallHitTargetId);
            Assert.AreEqual(mirrorHpBeforeWall, mEnemy.Health, 1e-3f, "Non-authority mirror must not apply wall damage");
            Assert.IsFalse(mEnemy.IsStunned, "Non-authority mirror must not apply wall stun");

            // Step until wall collision ends knockback on authority.
            for (int i = 0; i < TestTime.Ticks(1f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback);
            Assert.Less(enemy.Position.X, 512f, "Knockback must stop before the wall");
            Assert.IsTrue(nav.IsTraversable(enemy.Position.X, enemy.Position.Y));

            Assert.IsTrue(enemy.IsStunned, "Wall slam must apply StunModifier");
            Assert.AreEqual(1, e.WallHitSeq);
            Assert.AreEqual(enemy.Id, e.WallHitTargetId);
            RoundTrip(sim, mirror);
            Assert.AreEqual(e.WallHitSeq, mLiE.WallHitSeq);
            Assert.AreEqual(e.WallHitTargetId, mLiE.WallHitTargetId);
            StunModifier stun = null;
            foreach (var mod in enemy.Modifiers)
                if (mod is StunModifier sm) stun = sm;
            Assert.IsNotNull(stun);
            Assert.AreEqual(e.WallStunDuration, stun.Remaining, 1e-3f);

            float expectedTotal = ExpectedShreddedStrDamage(li, enemy.BaseMagicResistance, e.DamageMultiplier, e.WallDamageMultiplier);
            Assert.AreEqual(startHp - expectedTotal, enemy.Health, 1e-2f);
        }

        [Test]
        public void R_05sCast_TeleportsBehind_3Strikes_ThenFront_3Strikes_With45uKnockbackAndNoConsecutiveRepeatAnims()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            float startEnemyX = System.MathF.Min(150f, r.CastRange - 15f);
            var enemy = sim.Spawn(1, new Vector2(startEnemyX, 0f), 5000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);

            Assert.IsNotNull(r);
            Assert.AreSame(li.Abilities[3], r);
            Assert.AreEqual(3, Loadouts.Slots(Loadouts.LiShuwen)[5]);
            Assert.IsTrue(r.RequiresUnitTarget);
            Assert.AreEqual(0.42f, r.CastTime, 1e-4f);
            Assert.AreEqual(2, r.CombatLevel);
            Assert.AreEqual(2, r.EffectiveCombatLevel(li));
            Assert.AreEqual(1, r.GlassesCombatLevel);
            Assert.AreEqual(1, r.EffectiveGlassesCombatLevel(li));

            float startHp = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.AreSame(r, li.Casting);

            int beforeTicks = (int)System.MathF.Ceiling(r.CastTime * Simulation.TickRate) - 1;
            for (int i = 0; i < beforeTicks; i++) sim.Step();
            Assert.AreSame(r, li.Casting, "R should still be casting just before cast completion");
            Assert.IsFalse(r.Active);
            Assert.AreEqual(0, r.StrikeSeq);
            Assert.AreEqual(0f, li.Position.X, 1e-3f);

            // Crossing 0.5s castpoint teleports in front of enemy (-castDir) and starts strike 0 windup.
            sim.Step();
            Assert.IsNull(li.Casting);
            Assert.IsTrue(r.Active);
            Assert.AreEqual(0, r.StrikeIndex);
            Assert.IsTrue(r.WaitingHit);
            Assert.AreEqual(1, r.StrikeSeq);
            Assert.Less(li.Position.X, enemy.Position.X, "Phase 1 must start in front of enemy");
            Assert.AreEqual(startEnemyX - r.TeleportOffset, li.Position.X, 1e-2f);
            Assert.Greater(li.Facing.X, 0.99f);
            Assert.AreEqual(sim.Tick, li.LastTeleportTick);

            var anims = new List<int> { r.CurrentAnimIndex };
            var strikeStartTicks = new List<long> { sim.Tick };
            var hitTicks = new List<long>();
            int lastSeq = r.StrikeSeq;
            float prevHp = enemy.Health;
            float enemyXBeforePhase2Teleport = 0f;
            bool checkedPhase2Teleport = false;

            for (int i = 0; i < TestTime.Ticks(3f) && r.Active; i++)
            {
                sim.Step();

                if (enemy.Health < prevHp - 1e-3f)
                {
                    hitTicks.Add(sim.Tick);
                    prevHp = enemy.Health;
                    Assert.IsFalse(enemy.IsStunned, "R strikes must no longer stun the victim");
                }

                if (r.StrikeSeq != lastSeq)
                {
                    Assert.AreEqual(lastSeq + 1, r.StrikeSeq);
                    lastSeq = r.StrikeSeq;
                    anims.Add(r.CurrentAnimIndex);
                    strikeStartTicks.Add(sim.Tick);

                    if (r.StrikeIndex < r.StrikesPerPhase)
                    {
                        Assert.Less(li.Position.X, enemy.Position.X, $"Strike {r.StrikeIndex} must be from front side of enemy");
                    }
                    else
                    {
                        if (r.StrikeIndex == r.StrikesPerPhase)
                        {
                            enemyXBeforePhase2Teleport = enemy.Position.X;
                            checkedPhase2Teleport = true;
                            Assert.AreEqual(sim.Tick, li.LastTeleportTick, "Phase 2 transition must teleport");
                            Assert.AreEqual(enemy.Position.X + r.TeleportOffset, li.Position.X, 1e-2f);
                            Assert.Less(li.Facing.X, -0.99f);
                        }
                        Assert.Greater(li.Position.X, enemy.Position.X, $"Strike {r.StrikeIndex} must be from behind enemy");
                    }
                }
            }

            Assert.IsFalse(r.Active, "R combo should finish within 3s");
            Assert.IsTrue(checkedPhase2Teleport, "Phase 2 opposite-side teleport must occur");
            Assert.AreEqual(6, anims.Count, "Expected exactly 6 strikes");
            Assert.AreEqual(6, hitTicks.Count, "Expected exactly 6 damaging hits");

            // Verify windup and interval timings match KV values.
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual((int)System.MathF.Ceiling(r.StrikeWindup / Simulation.TickDt - 1e-4f), hitTicks[i] - strikeStartTicks[i],
                    $"Strike {i} windup should match KV");
                if (i > 0)
                    Assert.AreEqual((int)System.MathF.Ceiling(r.StrikeInterval / Simulation.TickDt - 1e-4f), strikeStartTicks[i] - hitTicks[i - 1],
                        $"Interval before strike {i} should match KV");
            }

            // Phase 1 pushes enemy along +X with passive-stack-scaled knockback (stacks 1, 2, 3);
            // Phase 2 pushes enemy back along -X (stacks 4, 5, 6 -> slightly further than Phase 1).
            var d = LiShuwenD.Of(li);
            float p1Mult = (d.KnockbackBaseMultiplier + 1f * d.KnockbackDistancePerStack)
                         + (d.KnockbackBaseMultiplier + 2f * d.KnockbackDistancePerStack)
                         + (d.KnockbackBaseMultiplier + 3f * d.KnockbackDistancePerStack);
            float p2Mult = (d.KnockbackBaseMultiplier + 4f * d.KnockbackDistancePerStack)
                         + (d.KnockbackBaseMultiplier + 5f * d.KnockbackDistancePerStack)
                         + (d.KnockbackBaseMultiplier + 6f * d.KnockbackDistancePerStack);
            Assert.AreEqual(startEnemyX + p1Mult * r.StrikeKnockbackDistance, enemyXBeforePhase2Teleport, 6f,
                "Phase 1 should knock enemy back along +X by 3 x stack-scaled strike knockback");

            for (int i = 0; i < TestTime.Ticks(0.3f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback);
            Assert.AreEqual(startEnemyX - (p2Mult - p1Mult) * r.StrikeKnockbackDistance, enemy.Position.X, 6f,
                "Phase 2 should knock enemy back along -X with higher stack-scaled knockback");

            float expectedTotal = ExpectedShreddedDamage(li, enemy.BaseMagicResistance,
                r.StrikeDamageMultiplier, r.StrikeDamageMultiplier, r.StrikeDamageMultiplier,
                r.StrikeDamageMultiplier, r.StrikeDamageMultiplier, r.StrikeDamageMultiplier);
            Assert.AreEqual(startHp - expectedTotal, enemy.Health, 1e-1f);
            Assert.Greater(r.CooldownRemaining, 0f);

            CollectionAssert.AreEqual(new[] { 0, 4, 2, 0, 3, 1 }, anims, "R kata must play fixed 6-hit animation order");
            for (int i = 0; i < anims.Count; i++)
            {
                Assert.GreaterOrEqual(anims[i], 0);
                Assert.Less(anims[i], LiShuwenR.AnimCount);
                if (i > 0)
                    Assert.AreNotEqual(anims[i - 1], anims[i], $"Consecutive strikes {i - 1} and {i} must not repeat animation");
            }

            // Verify across multiple casts that consecutive repeats never occur and all 5 anims appear.
            var multiSim = new Simulation { Wtf = true };
            var mLi = SpawnLiShuwen(multiSim, 0, 0f, 0f);
            var mEnemy = multiSim.Spawn(1, new Vector2(startEnemyX, 0f), 100000f, 300f, Loadouts.Proto);
            var mR = LiShuwenR.Of(mLi);
            var seenAnims = new HashSet<int>();
            int prevGlobalAnim = -1;

            for (int c = 0; c < 4; c++)
            {
                for (int pad = 0; pad <= c; pad++) multiSim.Step();
                mEnemy.Knockback = null;
                mEnemy.Position = new Vector2(startEnemyX, 0f);
                mLi.Position = Vector2.Zero;
                Simulation.Face(mEnemy, Vector2.UnitX, instant: true);
                Assert.IsTrue(multiSim.Apply(mLi, Order.CastOn(3, mEnemy.Id, mEnemy.Position)));

                var castAnims = new List<int>();
                int seq = mR.StrikeSeq;
                for (int t = 0; t < TestTime.Ticks(3f); t++)
                {
                    multiSim.Step();
                    if (mR.StrikeSeq != seq)
                    {
                        seq = mR.StrikeSeq;
                        int a = mR.CurrentAnimIndex;
                        Assert.GreaterOrEqual(a, 0);
                        Assert.Less(a, LiShuwenR.AnimCount);
                        if (prevGlobalAnim >= 0)
                            Assert.AreNotEqual(prevGlobalAnim, a, "No consecutive strikes may share CurrentAnimIndex");
                        prevGlobalAnim = a;
                        seenAnims.Add(a);
                        castAnims.Add(a);
                    }
                    if (!mR.Active && mLi.Casting == null && castAnims.Count > 0) break;
                }
                Assert.AreEqual(6, castAnims.Count);
            }

            Assert.AreEqual(LiShuwenR.AnimCount, seenAnims.Count, "All 5 strike animations should be selected across casts");
        }

        [Test]
        public void R_SnapshotRoundTripsMidCombo_AndStunAbortsSequence()
        {
            var server = new Simulation();
            var li = SpawnLiShuwen(server, 0, 0f, 0f);
            var enemy = server.Spawn(1, new Vector2(180f, 0f), 5000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);

            var r = LiShuwenR.Of(li);
            Assert.IsTrue(server.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));

            // Step into strike 0 windup (WaitingHit == true).
            for (int i = 0; i < TestTime.Ticks(r.CastTime) + 5 && !r.Active; i++) server.Step();
            Assert.IsTrue(r.Active);
            Assert.IsTrue(r.WaitingHit);
            Assert.AreEqual(0, r.StrikeIndex);
            Assert.AreEqual(1, r.StrikeSeq);

            var mirror = new Simulation(isAuthority: false);
            RoundTrip(server, mirror);
            var mLi = mirror.GetUnit(li.Id);
            var mR = LiShuwenR.Of(mLi);
            Assert.AreEqual(r.Active, mR.Active);
            Assert.AreEqual(r.TargetId, mR.TargetId);
            Assert.AreEqual(r.StrikeIndex, mR.StrikeIndex);
            Assert.AreEqual(r.WaitingHit, mR.WaitingHit);
            Assert.AreEqual(r.Timer, mR.Timer, 1e-4f);
            Assert.AreEqual(r.StrikeSeq, mR.StrikeSeq);
            Assert.AreEqual(r.CurrentAnimIndex, mR.CurrentAnimIndex);
            Assert.AreEqual(r.SavedTargetFacing.X, mR.SavedTargetFacing.X, 1e-4f);
            Assert.AreEqual(r.SavedTargetFacing.Y, mR.SavedTargetFacing.Y, 1e-4f);

            // Step into interval after strike 0 hit (WaitingHit == false) and round-trip again.
            for (int i = 0; i < (int)System.MathF.Ceiling(r.StrikeWindup * Simulation.TickRate); i++) server.Step();
            Assert.IsTrue(r.Active);
            Assert.IsFalse(r.WaitingHit);
            RoundTrip(server, mirror);
            Assert.AreEqual(r.Active, mR.Active);
            Assert.AreEqual(r.TargetId, mR.TargetId);
            Assert.AreEqual(r.StrikeIndex, mR.StrikeIndex);
            Assert.AreEqual(r.WaitingHit, mR.WaitingHit);
            Assert.AreEqual(r.Timer, mR.Timer, 1e-4f);
            Assert.AreEqual(r.StrikeSeq, mR.StrikeSeq);
            Assert.AreEqual(r.CurrentAnimIndex, mR.CurrentAnimIndex);
            Assert.AreEqual(r.SavedTargetFacing.X, mR.SavedTargetFacing.X, 1e-4f);
            Assert.AreEqual(r.SavedTargetFacing.Y, mR.SavedTargetFacing.Y, 1e-4f);

            // Ordinary stun mid-combo now aborts R cleanly while preserving StrikeSeq & CurrentAnimIndex.
            int seqBeforeStun = r.StrikeSeq;
            server.ApplyModifier<StunModifier>(li, enemy, 0.5f);
            server.Step();

            Assert.IsFalse(r.Active, "Ordinary stun must abort active R combo");
            Assert.AreEqual(-1, r.TargetId);
            Assert.AreEqual(0f, r.Timer, 1e-4f);
            Assert.GreaterOrEqual(r.StrikeSeq, seqBeforeStun);

            RoundTrip(server, mirror);
            Assert.IsFalse(mR.Active);
            Assert.AreEqual(r.StrikeSeq, mR.StrikeSeq);
            Assert.AreEqual(r.CurrentAnimIndex, mR.CurrentAnimIndex);
        }

        [Test]
        public void WFlurry_RRework_AndTNoStun_Invariants()
        {
            // 1) FlurryOfStrikes (W clone): LVL 1 and deals damage/knockback with NO stun on clone strikes or finisher.
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                var enemy = sim.Spawn(1, new Vector2(140f, 0f), 5000f, 300f, Loadouts.Proto);
                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
                var w = LiShuwenW.Of(li);
                Assert.AreEqual(1, w.EffectiveCombatLevel(li));

                Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
                Assert.IsTrue(w.Active);
                int seenHits = 0;
                for (int i = 0; i < TestTime.Ticks(2f) && w.Active; i++)
                {
                    sim.Step();
                    if (w.HitSeq > seenHits)
                    {
                        seenHits = w.HitSeq;
                        Assert.IsFalse(enemy.IsStunned, $"W clone flurry hit #{seenHits} must not stun");
                    }
                }
                Assert.AreEqual(w.FlurryStrikes + 1, seenHits, "All clone strikes + finisher should land");
                Assert.IsFalse(enemy.IsStunned, "W clone finisher must not stun in open space");
            }

            // 2) R: ordinary stun interrupts cast; W Seal dodges both cast and active strikes; PhantomAssault adds per-hit stun.
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                var enemy = sim.Spawn(1, new Vector2(140f, 0f), 5000f, 300f, Loadouts.Proto);
                var r = LiShuwenR.Of(li);

                // Ordinary stun interrupts R cast.
                Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
                Assert.AreSame(r, li.Casting);
                sim.ApplyModifier<StunModifier>(li, enemy, 0.25f);
                sim.Step();
                Assert.IsNull(li.Casting, "Ordinary stun must interrupt R cast");
                Assert.IsFalse(r.Active);
                SimTest.StepSeconds(sim, 0.35f);
                r.CooldownRemaining = 0f;

                // W Seal teleport during R cast disjoints R even within leash range.
                Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
                Assert.AreSame(r, li.Casting);
                sim.Step();
                Assert.IsTrue(MasterCore.TryTeleportHero(sim, enemy, new Vector2(280f, 0f)));
                sim.Step();
                Assert.IsNull(li.Casting, "W Seal teleport during R cast must disjoint R");
                Assert.IsFalse(r.Active);

                // PhantomAssault talent stuns on hit; W Seal mid-sequence dispels/teleports and cancels R without Shuwen following.
                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));
                Assert.Greater(r.EffectiveStrikeStunDuration(li), 0f);

                enemy.Position = new Vector2(140f, 0f);
                li.Position = Vector2.Zero;
                Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
                SimTest.StepSeconds(sim, r.CastTime + r.StrikeWindup + 0.04f);
                Assert.IsTrue(r.Active);
                Assert.GreaterOrEqual(r.HitSeq, 1);
                Assert.IsTrue(enemy.IsStunned, "PhantomAssault R strike must stun target");

                var liPosBeforeSeal = li.Position;
                var sealDest = new Vector2(950f, 0f);
                sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
                Assert.IsTrue(MasterCore.TryTeleportHero(sim, enemy, sealDest));
                Assert.IsFalse(r.Active, "W Seal teleport must immediately cancel active R");

                int hitsAfterSeal = r.HitSeq;
                SimTest.StepSeconds(sim, 0.6f);
                Assert.AreEqual(hitsAfterSeal, r.HitSeq, "No further R strikes may land after W Seal dodge");
                Assert.Less(Vector2.Distance(li.Position, liPosBeforeSeal), 5f, "Shuwen must not follow target after W Seal");
            }

            // 3) T: deals damage and final knockback without applying any stun on jab, ticks, or finale.
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                var enemy = sim.Spawn(1, new Vector2(95f, 0f), 5000f, 300f, Loadouts.Proto);
                var t = LiShuwenT.Of(li);
                int tIdx = SimTest.AbilityIndex<LiShuwenT>(li);
                float startHp = enemy.Health;

                Assert.IsTrue(sim.Apply(li, Order.CastOn(tIdx, enemy.Id, enemy.Position)));
                Assert.IsTrue(t.Active);
                for (int i = 0; i < TestTime.Ticks(t.ChargeDuration + t.BurstTicks * t.BurstTickInterval + t.RecoveryDuration + 0.2f); i++)
                {
                    sim.Step();
                    Assert.IsFalse(enemy.IsStunned, "Li Shuwen T must never stun target");
                }
                Assert.IsFalse(t.Active);
                Assert.Less(enemy.Health, startHp, "T must still deal full burst damage");
                Assert.Greater(enemy.Position.X, 150f, "T final hit must still knock enemy back");
            }
        }

        [Test]
        public void TargetedSpells_OutOfRange_ChaseIntoRange_RoundTripSnapshot_AndCancelCleanly()
        {
            // 1. Out-of-range W chases moving target, preserves invisibility until range, then casts and hits.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(550f, 0f), 2000f, 150f, Loadouts.Proto);
            var w = (LiShuwenW)li.Abilities[1];
            sim.ApplyModifier<InvisibleModifier>(li, li, 5f);
            sim.Apply(enemy, Order.Move(new Vector2(550f, 200f)));

            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(li.HasPendingCast);
            Assert.IsNull(li.Casting);
            Assert.IsTrue(li.IsInvisible, "Chasing before cast start must not break invisibility");

            // Step until W cast starts (should reach within CastRange and break invisibility).
            for (int i = 0; i < TestTime.Ticks(3f) && li.Casting == null; i++) sim.Step();
            Assert.AreSame(w, li.Casting, "Li Shuwen should automatically start W once in CastRange");
            Assert.IsFalse(li.HasPendingCast);
            Assert.IsFalse(li.IsInvisible);
            Assert.LessOrEqual(Vector2.Distance(li.Position, enemy.Position), w.CastRange + 1f);

            for (int i = 0; i < TestTime.Ticks(0.2f) && li.Casting != null; i++) sim.Step();
            Assert.Less(enemy.Health, 2000f);
            Assert.IsTrue(enemy.IsStunned);

            // 2. Snapshot round-trip preserves pending targeted R chase identically across server and mirror.
            var server = new Simulation();
            var mirror = new Simulation(isAuthority: false);
            var sLi = SpawnLiShuwen(server, 0, 0f, 0f);
            var sEnemy = server.Spawn(1, new Vector2(700f, 0f), 4000f, 250f, Loadouts.Proto);
            var sR = LiShuwenR.Of(sLi);

            Assert.IsTrue(server.Apply(sLi, Order.CastOn(3, sEnemy.Id, sEnemy.Position)));
            Assert.IsTrue(sLi.HasPendingCast);
            for (int i = 0; i < TestTime.Ticks(0.25f); i++) server.Step();
            Assert.IsTrue(sLi.HasPendingCast);
            Assert.IsNull(sLi.Casting);

            RoundTrip(server, mirror);
            var mLi = mirror.GetUnit(sLi.Id);
            Assert.IsTrue(mLi.HasPendingCast);
            Assert.AreEqual(sLi.PendingCastAbilityIndex, mLi.PendingCastAbilityIndex);
            Assert.AreEqual(sLi.PendingCastTargetId, mLi.PendingCastTargetId);

            for (int i = 0; i < TestTime.Ticks(2f) && sLi.Casting == null; i++)
            {
                server.Step();
                mirror.Step();
            }
            Assert.AreSame(sR, sLi.Casting);
            Assert.AreSame(LiShuwenR.Of(mLi), mLi.Casting);
            Assert.AreEqual(sLi.Position.X, mLi.Position.X, 1e-3f);

            // 3. Cancellation cases: Move, Stun, target invisibility/death, and Ikki Book close.
            var cSim = new Simulation();
            var cLi = SpawnLiShuwen(cSim, 0, 0f, 0f);
            var cEnemy = cSim.Spawn(1, new Vector2(700f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(cSim.Apply(cLi, Order.CastOn(1, cEnemy.Id, cEnemy.Position)));
            Assert.IsTrue(cSim.Apply(cLi, Order.Move(new Vector2(0f, 300f))));
            Assert.IsFalse(cLi.HasPendingCast);

            Assert.IsTrue(cSim.Apply(cLi, Order.CastOn(1, cEnemy.Id, cEnemy.Position)));
            cSim.ApplyModifier<StunModifier>(cLi, cEnemy, 0.2f);
            cSim.Step();
            Assert.IsFalse(cLi.HasPendingCast);
            Assert.IsNull(cLi.MoveTarget);
            for (int i = 0; i < TestTime.Ticks(0.3f); i++) cSim.Step();

            Assert.IsTrue(cSim.Apply(cLi, Order.CastOn(1, cEnemy.Id, cEnemy.Position)));
            cSim.ApplyModifier<InvisibleModifier>(cEnemy, cEnemy, 1f);
            cSim.Step();
            Assert.IsFalse(cLi.HasPendingCast);
            Assert.IsNull(cLi.MoveTarget);
            Assert.AreEqual(0f, cLi.Abilities[1].CooldownRemaining);

            // 4. Ikki Book E chases into 800u and casts; closing book mid-chase cancels without firing regular E.
            var iSim = new Simulation();
            var ikki = iSim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var iEnemy = iSim.Spawn(1, new Vector2(1000f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(iSim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(iSim.Apply(ikki, Order.CastOn(2, iEnemy.Id, iEnemy.Position)));
            Assert.IsTrue(ikki.HasPendingCast);
            Assert.IsTrue(iSim.Apply(ikki, Order.Cast(5, Vector2.Zero))); // close book mid-chase
            iSim.Step();
            Assert.IsFalse(ikki.HasPendingCast);
            Assert.IsNull(ikki.MoveTarget);
            Assert.IsNull(ikki.Casting);

            Assert.IsTrue(iSim.Apply(ikki, Order.Cast(5, Vector2.Zero))); // reopen book and chase to cast
            Assert.IsTrue(iSim.Apply(ikki, Order.CastOn(2, iEnemy.Id, iEnemy.Position)));
            for (int i = 0; i < TestTime.Ticks(2f) && ikki.Dash == null; i++) iSim.Step();
            Assert.IsNotNull(ikki.Dash, "Ikki Book E should automatically cast once within 800u");
            Assert.IsFalse(IkkiR.Of(ikki).Open);
            Assert.IsFalse(ikki.HasPendingCast);
        }

        [Test]
        public void D_Meditation_Heals50PerSecondWhileStandingStill_AndBreaksOnActionOrBreak()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 2000f, 300f, Loadouts.Proto);

            var slots = Loadouts.Slots(Loadouts.LiShuwen);
            var d = LiShuwenD.Of(li);
            Assert.IsNotNull(d);
            Assert.AreSame(d, li.Abilities[slots[3]], "D slot must hold LiShuwenD passive");
            Assert.IsTrue(d.IsPassive);
            Assert.AreEqual(0.5f, d.StandDelay, 1e-4f);
            Assert.AreEqual(67.5f, d.HealPerSecond, 1e-4f);

            // Damage Li Shuwen so healing is observable.
            li.Health = 1000f;

            // Before StandDelay (0.5s): not meditating yet, no heal.
            for (int i = 0; i < TestTime.Ticks(0.4f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating);
            Assert.AreEqual(1000f, li.Health, 1e-3f);

            // Cross 0.5s standstill -> enters Meditation and heals 67.5 HP/s.
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating, "Should enter Meditation after standing still for 0.5s");

            float hpAtStart = li.Health;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.Greater(d.Harmony, 12.0f, "1.0s of meditation must build ~12.5 Harmony");
            Assert.Greater(li.Health, hpAtStart + 67.5f, "Meditation + Harmony heal efficiency must restore >67.5 HP/s");
            Assert.Less(li.Health, hpAtStart + 77f);

            // Snapshot round-trip preserves Meditation & Harmony state.
            var mirror = new Simulation();
            RoundTrip(sim, mirror);
            var mD = LiShuwenD.Of(mirror.GetUnit(li.Id));
            Assert.IsTrue(mD.IsMeditating);
            Assert.AreEqual(d.StillTime, mD.StillTime, 1e-4f);
            Assert.AreEqual(d.Harmony, mD.Harmony, 1e-3f);

            // Issuing Move breaks Meditation immediately and stops healing.
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(200f, 0f))));
            sim.Step();
            Assert.IsFalse(d.IsMeditating, "Moving must immediately cancel Meditation");
            float hpWhileMoving = li.Health;
            for (int i = 0; i < TestTime.Ticks(0.3f); i++) sim.Step();
            Assert.AreEqual(hpWhileMoving, li.Health, 1e-3f);

            // Stop and stand still again -> re-enters Meditation.
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);

            // Stun cancels Meditation immediately and prevents healing/Harmony/re-entry while stunned.
            li.Health = 1000f;
            float harmBeforeStun = d.Harmony;
            sim.ApplyModifier<StunModifier>(li, enemy, 1.0f);
            Assert.IsFalse(d.IsMeditating, "Stun must immediately cancel Meditation");
            for (int i = 0; i < TestTime.Ticks(0.95f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating, "Meditation must never activate while stunned");
            Assert.AreEqual(1000f, li.Health, 1e-3f, "Meditation must not heal while stunned");
            Assert.AreEqual(harmBeforeStun, d.Harmony, 1e-3f, "Meditation must not build Harmony while stunned");
            for (int i = 0; i < TestTime.Ticks(0.75f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating, "Meditation resumes after stun ends and standstill delay elapses");

            // Passive break (Kiritsugu Origin Bullet) disables Meditation immediately.
            sim.ApplyModifier<KiritsuguBulletModifier>(li, enemy, 1.0f);
            sim.Step();
            Assert.IsFalse(d.IsMeditating, "Passive break must cancel Meditation");
            float hpWhileBroken = li.Health;
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating);
            Assert.AreEqual(hpWhileBroken, li.Health, 1e-3f);

            // Clamps at MaxHealth when meditating near full HP.
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            li.Health = li.MaxHealth - 10f;
            for (int i = 0; i < TestTime.Ticks(1.5f); i++) sim.Step();
            Assert.AreEqual(li.MaxHealth, li.Health, 1e-3f);
        }

        [Test]
        public void Q_HitOpens3sRecast_Backdashes300KeepingFacing_ThenTeleportsToEnemy()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = LiShuwenQ.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            Assert.IsNotNull(q);
            Assert.IsNotNull(q2);
            Assert.AreSame(q2, q.Recast);
            Assert.AreEqual(1.0f, q.RecastWindow, 1e-4f);
            Assert.AreEqual(300f, q2.BackdashDistance, 1e-3f);

            // Cast Q through enemy along +X.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.6f) && (li.Casting != null || li.Dash != null); i++) sim.Step();

            Assert.IsTrue(q.RecastOpen, "Q hit must open 1s recast window");
            Assert.AreEqual(enemy.Id, q.RecastTargetId);
            Assert.AreSame(q2, sim.ActiveForm(li, 0), "Q slot must swap to LiShuwenQRecast while window is open");
            Assert.Greater(q2.ActiveWindowFraction(sim, li, out float rem), 0.7f);
            Assert.Greater(rem, 0.7f);

            // Snapshot round-trip preserves recast window & target.
            var mirror = new Simulation();
            RoundTrip(sim, mirror);
            var mQ = LiShuwenQ.Of(mirror.GetUnit(li.Id));
            Assert.IsTrue(mQ.RecastOpen);
            Assert.AreEqual(enemy.Id, mQ.RecastTargetId);

            // Move enemy away facing North (+Y), then cast Q2 -> 300u backdash keeping facing (+X), then teleport past enemy along Q dash (+X) facing back (-X).
            enemy.Position = new Vector2(200f, 600f);
            Simulation.Face(enemy, Vector2.UnitY, instant: true);
            float startX = li.Position.X;
            Assert.Greater(li.Facing.X, 0.99f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, Vector2.Zero)));
            Assert.IsFalse(q.RecastOpen, "Using Q2 must consume recast window");
            Assert.IsNotNull(li.Dash);
            Assert.AreSame(q2, li.Abilities[li.Dash.AbilityIndex]);

            // Mid-backdash: moving backwards (-X) while keeping facing (+X).
            sim.Step();
            sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.Less(li.Position.X, startX - 50f, "Backdash must move backwards opposite to facing");
            Assert.Greater(li.Facing.X, 0.99f, "Backdash must keep Li Shuwen's facing");
            Assert.AreEqual(0, q2.TeleportSeq);

            // Snapshot round-trip mid-backdash preserves PendingTargetId.
            RoundTrip(sim, mirror);
            Assert.AreEqual(enemy.Id, LiShuwenQRecast.Of(mirror.GetUnit(li.Id)).PendingTargetId);

            // Finish backdash (~0.10s) -> teleports right in front of enemy (~100u) facing them and strikes with stun.
            float hpBeforeQ2 = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(0.25f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.AreEqual(1, q2.TeleportSeq);
            Assert.AreEqual(1, q2.HitSeq, "Q2 arrival must land strike");
            Assert.AreEqual(enemy.Id, q2.LastHitTargetId);
            Assert.Less(enemy.Health, hpBeforeQ2, "Q2 arrival strike must deal magical damage");
            Assert.IsTrue(enemy.IsStunned, "Q2 arrival strike must stun the target");
            Assert.AreEqual(100f, Vector2.Distance(li.Position, enemy.Position), 15f, "Should teleport ~100u past marked enemy along Q dash");
            Assert.Greater(li.Position.X, enemy.Position.X + 80f, "Q2 must land on far side of enemy (+X, opposite Q dash direction)");
            var toEnemy = Vector2.Normalize(enemy.Position - li.Position);
            Assert.Less(li.Facing.X, -0.95f, "Must face opposite the Q dash direction (-X) upon teleport arrival");
            Assert.Greater(Vector2.Dot(li.Facing, toEnemy), 0.95f, "Must face the enemy upon teleport arrival");
            Assert.AreSame(q, sim.ActiveForm(li, 0));

            RoundTrip(sim, mirror);
            var mQ2 = LiShuwenQRecast.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(1, mQ2.TeleportSeq);
            Assert.AreEqual(1, mQ2.HitSeq);
            Assert.AreEqual(enemy.Id, mQ2.LastHitTargetId);

            // Stun during backdash cancels the teleport.
            var sim2 = new Simulation();
            var li2 = SpawnLiShuwen(sim2, 0, 0f, 0f);
            var en2 = sim2.Spawn(1, new Vector2(350f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.6f) && (li2.Casting != null || li2.Dash != null); i++) sim2.Step();
            en2.Position = new Vector2(0f, 900f);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, Vector2.Zero)));
            sim2.Step();
            sim2.ApplyModifier<StunModifier>(li2, en2, 0.5f);
            for (int i = 0; i < TestTime.Ticks(0.3f); i++) sim2.Step();
            Assert.AreEqual(0, LiShuwenQRecast.Of(li2).TeleportSeq, "Stun during backdash must cancel teleport");
            Assert.Greater(Vector2.Distance(li2.Position, en2.Position), 500f);

            // Miss Q does not open recast; hitting Q and waiting > 3s expires recast.
            var sim3 = new Simulation();
            var li3 = SpawnLiShuwen(sim3, 0, 0f, 0f);
            var en3 = sim3.Spawn(1, new Vector2(0f, 900f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim3.Apply(li3, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.6f); i++) sim3.Step();
            Assert.IsFalse(LiShuwenQ.Of(li3).RecastOpen, "Missing Q must not open recast");

            en3.Position = new Vector2(li3.Position.X + 300f, 0f);
            for (int i = 0; i < TestTime.Ticks(q.Cooldown + 0.5f); i++) sim3.Step();
            Assert.IsTrue(sim3.Apply(li3, Order.Cast(0, en3.Position)));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.6f) && (li3.Casting != null || li3.Dash != null); i++) sim3.Step();
            Assert.IsTrue(LiShuwenQ.Of(li3).RecastOpen);
            for (int i = 0; i < TestTime.Ticks(1.1f); i++) sim3.Step();
            Assert.IsFalse(LiShuwenQ.Of(li3).RecastOpen, "Q recast must expire after 1s");
        }

        static void RoundTrip(Simulation src, Simulation dst)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w, includeHistory: false);
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            dst.ReadState(r);
        }
    }
}
