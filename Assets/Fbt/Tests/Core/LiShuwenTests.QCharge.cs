using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class LiShuwenTests
    {
        static float ExpectedShreddedDamage(Unit li, float startMr, params float[] multipliers) =>
            ExpectedShreddedDamageFrom(li, li.BaseAgility, startMr, 0f, 0f, scalesWithAgi: true, multipliers);

        static float ExpectedShreddedStrDamage(Unit li, float startMr, params float[] multipliers) =>
            ExpectedShreddedDamageFrom(li, li.BaseStrength, startMr, 0f, 0f, scalesWithAgi: false, multipliers);

        static float ExpectedShreddedMixedDamageFrom(Unit li, float startMr, float startDestruction, float startHarmony,
            params (float startStat, float mult, bool isAgi)[] hits)
        {
            var d = LiShuwenD.Of(li);
            float mrStep = d?.ShredMagicResistPerTick ?? 0f;
            bool hasDest = d != null && d.HasDestructionBar(li);
            bool hasHarm = d != null && d.HasHarmonyBar(li);
            float dest = startDestruction;
            float harm = startHarmony;
            float total = 0f;
            for (int i = 0; i < hits.Length; i++)
            {
                float stat = hits[i].startStat
                    + (hasDest && hits[i].isAgi ? (dest - startDestruction) * d.DestructionStatsPerPoint : 0f)
                    + (hasHarm ? (harm - startHarmony) * d.HarmonyStatsPerPoint : 0f);
                float hit = stat * hits[i].mult * (1f - (startMr - i * mrStep));
                total += hit;
                if (hasHarm)
                    harm = Math.Max(0f, harm - (hit / 100f) * d.HarmonyLossPer100Damage);
                if (hasDest)
                    dest = Math.Min(d.DestructionMax, dest + (hit / 100f) * d.DestructionGainPer100Damage);
            }
            return total;
        }

        static float ExpectedShreddedDamageFrom(Unit li, float startStat, float startMr, float startDestruction, float startHarmony,
            bool scalesWithAgi, params float[] multipliers)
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
                    + (hasDest && scalesWithAgi ? (dest - startDestruction) * d.DestructionStatsPerPoint : 0f)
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
        public void Q_ChargeSteering_TurnsDashDirection_AndRoundTripsOrderKindAim()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemyNorth = sim.Spawn(1, new Vector2(0f, 350f), 2000f, 300f, Loadouts.Proto);
            var q = LiShuwenQ.Of(li);

            // Start Q aimed East (+X), then steer North (+Y) mid-charge via wire-encoded OrderKind.Aim.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.Greater(li.Facing.X, 0.99f);

            var wire = InputPacket.Write(new[] { new InputFrame(1u, Order.Aim(new Vector2(0f, 1000f)), 0.0) });
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(wire, decoded));
            Assert.AreEqual(1, decoded.Count);
            Assert.AreEqual(OrderKind.Aim, decoded[0].Order.Kind);

            for (int i = 0; i < TestTime.Ticks(0.25f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(li, decoded[0].Order));

            // Finish 2.0s charge and dash: Li Shuwen turns to +Y, dashes into the northern enemy, stops on contact, and blasts them north.
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.5f); i++) sim.Step();
            Assert.IsNull(li.Casting);
            Assert.IsNull(li.Dash);
            Assert.Greater(li.Facing.Y, 0.95f);
            Assert.Less(enemyNorth.Health, 2000f, "Steered Q dash must hit enemy along new direction");
            Assert.Greater(enemyNorth.Position.Y, 600f, "Steered Q hit must knock enemy north");
            Assert.IsTrue(q.RecastOpen);
            Assert.AreEqual(0f, li.Position.X, 25f);

            // ClientOrderQueue keeps discrete orders ahead of continuous Aim orders.
            var queue = new ClientOrderQueue();
            queue.Enqueue(Order.Stop());
            queue.Enqueue(Order.Aim(new Vector2(100f, 200f)), continuous: true);
            Assert.AreEqual(OrderKind.Stop, queue.DequeueTick().Kind);
            Assert.AreEqual(OrderKind.None, queue.DequeueTick().Kind);
            queue.Enqueue(Order.Aim(new Vector2(300f, 400f)), continuous: true);
            Assert.AreEqual(OrderKind.Aim, queue.DequeueTick().Kind);
        }

        [Test]
        public void Q_ChargeVision_CutsSurroundingAndExtendsForwardCone_MatchingSightMask()
        {
            // Open flat 140x140 grid (64u cells = 8960u) centered at (0, 0) so vision up to 3600u fits inside the grid.
            int w = 140, h = 140;
            float cell = 64f;
            float origin = -w * cell * 0.5f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < flags.Length; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            // Place a sight-blocking building wall across x in [500..650] to verify unobstructed charge vision.
            for (int row = 0; row < h; row++)
            for (int col = 0; col < w; col++)
            {
                float cx = origin + (col + 0.5f) * cell;
                if (cx >= 500f && cx <= 650f)
                    flags[row * w + col] = MapNavGrid.NavSightBlocked;
            }
            var nav = MapNavGrid.Create(w, h, cell, origin, origin, w, h, cell, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);

            var behindMid = new Vector2(-1000f, 0f);
            var sideMid = new Vector2(0f, 1000f);
            var nearBehind = new Vector2(-300f, 0f);
            var behindBuilding = new Vector2(900f, 0f);
            var farAhead = new Vector2(3100f, 0f);

            // Before casting: normal 1800u circle sees behind/side at 1000u, blocked by building at x=500..650, cannot see 3100u ahead.
            Assert.IsTrue(sim.HasTeamSight(behindMid, 0));
            Assert.IsTrue(sim.HasTeamSight(sideMid, 0));
            Assert.IsFalse(sim.HasTeamSight(behindBuilding, 0), "Normal vision must be blocked by buildings");
            Assert.IsFalse(sim.HasTeamSight(farAhead, 0));

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));

            // Step to ~90% of 2.0s charge: surrounding vision shrinks below 1000u while unobstructed forward cone pierces building out to 3100u+.
            for (int i = 0; i < TestTime.Ticks(1.80f); i++) sim.Step();
            Assert.IsInstanceOf<LiShuwenQ>(li.Casting);

            var profile = sim.GetUnitVision(li);
            Assert.IsTrue(profile.IsDirectional);
            Assert.IsTrue(profile.Unobstructed, "Q charge vision must see through buildings/obstacles");
            Assert.Less(profile.Radius, 700f, "Surrounding vision must shrink sharply near full charge");
            Assert.Greater(profile.ForwardRadius, 3200f, "Forward vision must strongly increase near full charge");

            Assert.IsTrue(sim.HasTeamSight(nearBehind, 0), "Close surrounding vision remains active");
            Assert.IsFalse(sim.HasTeamSight(behindMid, 0), "Behind vision at 1000u must be cut during charge");
            Assert.IsFalse(sim.HasTeamSight(sideMid, 0), "Side vision at 1000u must be cut during charge");
            Assert.IsTrue(sim.HasTeamSight(behindBuilding, 0), "Q charge must see through buildings");
            Assert.IsTrue(sim.HasTeamSight(farAhead, 0), "Forward vision at 3100u must be revealed through buildings during charge");

            // MapNavGrid.StampSightMask agrees with Simulation.HasTeamSight across all probe points including behind the building.
            var mask = new byte[w * h];
            nav.StampSightMask(li.Position, in profile, mask, featherUnits: 96f);
            Assert.Greater(SampleMask(nav, mask, nearBehind), 200);
            Assert.AreEqual(0, SampleMask(nav, mask, behindMid));
            Assert.AreEqual(0, SampleMask(nav, mask, sideMid));
            Assert.Greater(SampleMask(nav, mask, behindBuilding), 200);
            Assert.Greater(SampleMask(nav, mask, farAhead), 200);

            // Steering North rotates the extended forward cone North.
            Assert.IsTrue(sim.Apply(li, Order.Aim(new Vector2(0f, 2000f))));
            for (int i = 0; i < 4; i++) sim.Step();
            if (li.Casting is LiShuwenQ)
            {
                var turned = sim.GetUnitVision(li);
                Assert.Greater(turned.ForwardDir.Y, 0.5f, "Steering must rotate the forward vision cone");
            }

            // Once cast completes (dash starts), vision restores to normal obstructed 1800u circle.
            for (int i = 0; i < TestTime.Ticks(0.35f) && li.Casting != null; i++) sim.Step();
            Assert.IsNull(li.Casting);
            var normal = sim.GetUnitVision(li);
            Assert.IsFalse(normal.IsDirectional);
            Assert.IsFalse(normal.Unobstructed);
            Assert.AreEqual(Simulation.HeroVisionRange, normal.Radius, 1e-3f);
        }

        [Test]
        public void TargetedCast_LeashBreakDuringCast_CancelsWithoutCooldownAndResumesChase_WhileLostTargetStopsAndStunSpendsCooldown()
        {
            // 1. W leash break during castpoint: target pushed past W.LeashRange while still visible ->
            //    W aborts without spending cooldown, resumes chasing into CastRange, and lands once back in range.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var w = LiShuwenW.Of(li);
            var enemy = sim.Spawn(1, new Vector2(w.CastRange - 25f, 0f), 2000f, 300f, Loadouts.Proto);

            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.AreSame(w, li.Casting);
            sim.Step();
            enemy.Position = new Vector2(w.LeashRange + 50f, 0f);
            sim.Step();

            Assert.IsNull(li.Casting, "W should cancel immediately once target leaves LeashRange");
            Assert.AreEqual(0f, w.CooldownRemaining, 1e-4f, "W cancelled by LeashRange break must not spend cooldown");
            Assert.IsTrue(li.HasPendingCast, "W cancelled by LeashRange break should automatically resume chasing target");
            Assert.AreEqual(1, li.PendingCastAbilityIndex);
            Assert.AreEqual(enemy.Id, li.PendingCastTargetId);
            Assert.IsNotNull(li.MoveTarget, "Hero should chase target back into CastRange");
            Assert.AreEqual(0, w.HitSeq);

            // Continue stepping: Li Shuwen closes into CastRange, recasts W, and lands the hit.
            float hpBeforeRecast = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(2.5f) && w.HitSeq == 0; i++) sim.Step();
            Assert.AreEqual(1, w.HitSeq, "Resumed chase should reach CastRange and land W");
            Assert.Less(enemy.Health, hpBeforeRecast);
            Assert.Greater(w.CooldownRemaining, 0f);

            // 2. R leash break resumes chasing without spending cooldown; losing target (invisibility) cancels without chasing or cooldown.
            var simR = new Simulation();
            var liR = SpawnLiShuwen(simR, 0, 0f, 0f);
            var r = LiShuwenR.Of(liR);
            var enemyR = simR.Spawn(1, new Vector2(r.CastRange - 25f, 0f), 5000f, 300f, Loadouts.Proto);

            Assert.IsTrue(simR.Apply(liR, Order.CastOn(3, enemyR.Id, enemyR.Position)));
            Assert.AreSame(r, liR.Casting);
            simR.Step();
            enemyR.Position = new Vector2(r.LeashRange + 50f, 0f);
            simR.Step();
            Assert.IsNull(liR.Casting, "R should cancel immediately once target leaves LeashRange");
            Assert.IsFalse(r.Active);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-4f, "R cancelled by LeashRange break must not spend cooldown");
            Assert.IsTrue(liR.HasPendingCast, "R cancelled by LeashRange break on visible target should resume chase");
            Assert.AreEqual(3, liR.PendingCastAbilityIndex);
            Assert.AreEqual(enemyR.Id, liR.PendingCastTargetId);

            // Target turning invisible during R cast cancels cleanly with 0 CD and does NOT chase.
            Assert.IsTrue(simR.Apply(liR, Order.Stop()));
            enemyR.Position = new Vector2(r.CastRange - 25f, 0f);
            Assert.IsTrue(simR.Apply(liR, Order.CastOn(3, enemyR.Id, enemyR.Position)));
            Assert.AreSame(r, liR.Casting);
            simR.ApplyModifier<InvisibleModifier>(enemyR, enemyR, 1f);
            simR.Step();
            Assert.IsNull(liR.Casting);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-4f);
            Assert.IsFalse(liR.HasPendingCast, "Lost/invisible target must drop the order instead of chasing");
            Assert.IsNull(liR.MoveTarget);

            // 3. Stun interrupting W cast still spends cooldown (unchanged rule).
            var simStun = new Simulation();
            var liStun = SpawnLiShuwen(simStun, 0, 0f, 0f);
            var wStun = LiShuwenW.Of(liStun);
            var enemyStun = simStun.Spawn(1, new Vector2(wStun.CastRange - 25f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simStun.Apply(liStun, Order.CastOn(1, enemyStun.Id, enemyStun.Position)));
            simStun.ApplyModifier<StunModifier>(liStun, enemyStun, 0.5f);
            simStun.Step();
            Assert.IsNull(liStun.Casting);
            Assert.IsFalse(liStun.HasPendingCast);
            Assert.Greater(wStun.CooldownRemaining, 0f, "Stun-interrupted cast must still pay cooldown");
        }

        [Test]
        public void RAndF_AllowOrderBufferingDuringActiveSequences_AndReplayImmediatelyOnFinish()
        {
            // 1. Buffering W during R (Phase 1) survives Phase 2 teleport and executes right after Strike 6 finishes.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            var w = LiShuwenW.Of(li);
            var enemy = sim.Spawn(1, new Vector2(r.CastRange - 25f, 0f), 10000f, 300f, Loadouts.Proto);

            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(0.6f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active);

            // Buffer W during Phase 1 and Move right after; neither fires while R is active.
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(-400f, 0f))));
            Assert.AreEqual(2, li.BufferedOrderCount);
            Assert.AreEqual(1, sim.QueuedCountForSlot(li, 1));

            for (int i = 0; i < TestTime.Ticks(3f) && r.Active; i++) sim.Step();
            Assert.IsFalse(r.Active, "R must complete its 6-hit sequence");
            Assert.AreEqual(2, li.BufferedOrderCount, "Buffered orders must survive Phase 2 teleport until R finishes");

            // Next tick replays buffered W immediately (either casting or chasing into CastRange).
            sim.Step();
            Assert.IsTrue(li.Casting == w || li.HasPendingCast, "Buffered W must fire on the first tick after R ends");
            Assert.AreEqual(1, li.BufferedOrderCount, "Second buffered Move order stays queued until W completes");

            // 2. Buffering Move during F Stance executes right after Stance expires (requires Red #2 GrandmasterFlow).
            var simF = new Simulation();
            var liF = SpawnLiShuwen(simF, 0, 0f, 0f);
            Assert.IsTrue(simF.AddTalentCurrency(liF, TalentTier.Red, 1));
            Assert.IsTrue(simF.UnlockTalent(liF, LiShuwenTalents.GrandmasterFlow));
            var f = LiShuwenF.Of(liF);
            Assert.IsTrue(simF.Apply(liF, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);

            var moveGoal = new Vector2(300f, 0f);
            Assert.IsTrue(simF.Apply(liF, Order.Move(moveGoal)));
            Assert.AreEqual(1, liF.BufferedOrderCount);
            Assert.IsNull(liF.MoveTarget);

            for (int i = 0; i < TestTime.Ticks(1.5f) && f.Active; i++) simF.Step();
            Assert.IsFalse(f.Active);
            simF.Step();
            Assert.IsNotNull(liF.MoveTarget, "Buffered Move must replay immediately after F Stance finishes");
            Assert.AreEqual(0, liF.BufferedOrderCount);

            // 3. Modifier action blockers (e.g. VespaComboHoldModifier on a held victim) still disallow order buffering.
            var simHold = new Simulation();
            var held = SpawnLiShuwen(simHold, 0, 0f, 0f);
            var attacker = simHold.Spawn(1, new Vector2(100f, 0f), 2000f, 300f, Loadouts.Vespa);
            simHold.ApplyModifier<VespaComboHoldModifier>(held, attacker, 1f);
            Assert.IsFalse(simHold.Apply(held, Order.Move(new Vector2(500f, 0f))));
            Assert.IsFalse(simHold.Apply(held, Order.Cast(0, new Vector2(500f, 0f))));
            Assert.AreEqual(0, held.BufferedOrderCount);
        }

        static byte SampleMask(MapNavGrid nav, byte[] mask, Vector2 p)
        {
            nav.CellOf(p.X, p.Y, out int c, out int r);
            return mask[r * nav.Width + c];
        }

        [Test]
        public void ChargedQ_WithGhostLunge_DashesThroughBuilding_StunsAndWallSlamsIntoSecondBuilding_AndRoundTripsSnapshot()
        {
            // 64x16 grid (64u cells = 4096x1024u) with:
            //   - outer border (col == 0 or col == 63 or row == 0 or row == 15) = ZoneOutside (exterior)
            //   - building wall #1 at col 7..9 (x = 448..640u, interior obstacle)
            //   - building wall #2 at col 18..21 (x = 1152..1408u, interior obstacle)
            int w = 64, h = 16;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool border = c == 0 || c == w - 1 || r == 0 || r == h - 1;
                if (border)
                {
                    flags[idx] = 0;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
                else
                {
                    bool wall1 = c >= 7 && c <= 9 && r >= 2 && r <= h - 3;
                    bool wall2 = c >= 18 && c <= 21 && r >= 2 && r <= h - 3;
                    flags[idx] = (wall1 || wall2) ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[idx] = MapNavGrid.ZoneArena;
                }
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 256f, 512f);
            var enemy = sim.Spawn(1, new Vector2(832f, 512f), 5000f, 300f, Loadouts.Proto);

            var slots = Loadouts.Slots(Loadouts.LiShuwen);
            var q = LiShuwenQ.Of(li);
            Assert.IsNotNull(q);
            Assert.AreEqual(LiShuwenCombo.AbilitySlotIndex, slots[7], "Slot G must map to LiShuwenCombo");
            Assert.IsNotNull(LiShuwenCombo.Of(li), "LiShuwenCombo must be wired on Li Shuwen slot G");
            Assert.IsFalse(q.IsCombo);
            Assert.AreEqual(2.0f, q.CastTime, 1e-4f);

            // Unlock GhostLunge so charged Q dashes through buildings and stuns on hit (knockback still wall-slams like W/E).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GhostLunge));

            // Start charge aimed south-east, steer east (+X), and let full 2.0s charge launch LVL 2 dash through wall #1.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 300f))));
            Assert.AreSame(q, li.Casting);
            Assert.IsFalse(li.IsComboAnchored, "Charged Q is a regular skill, not combo-anchored");

            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Aim(new Vector2(2000f, 512f))));

            for (int i = 0; i < TestTime.Ticks(1.1f) && li.Casting != null; i++) sim.Step();
            Assert.IsNull(li.Casting);
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(0, li.Dash.AbilityIndex);
            Assert.AreEqual(2, li.Dash.Params.Level);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, li.Dash.Params.TerrainMode);

            // Step until dash hits enemy on the far side of wall #1.
            float startHp = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.Greater(li.Position.X, 640f, "Talented Q dash must pass through building wall #1 to reach enemy");
            Assert.IsTrue(nav.IsTraversable(li.Position.X, li.Position.Y));
            Assert.Less(enemy.Health, startHp);
            Assert.IsTrue(enemy.IsStunned, "GhostLunge Q hit must stun the target");
            Assert.IsTrue(q.RecastOpen);
            Assert.IsNotNull(enemy.Knockback);
            Assert.IsFalse(enemy.Knockback.PassThroughTerrain, "Q knockback must stop at buildings like W/E instead of passing through");

            // Snapshot round-trip preserves Q recast and active knockback state.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            RoundTrip(sim, mirror);
            var mQ = LiShuwenQ.Of(mirror.GetUnit(li.Id));
            var mEnemy = mirror.GetUnit(enemy.Id);
            Assert.IsTrue(mQ.RecastOpen);
            Assert.AreEqual(enemy.Id, mQ.RecastTargetId);
            Assert.IsNotNull(mEnemy.Knockback);
            Assert.IsFalse(mEnemy.Knockback.PassThroughTerrain);

            // Step until knockback slams into building wall #2 (x=1152): stops before wall and deals bonus wall-slam damage & stun.
            float hpBeforeWall = enemy.Health;
            bool wallCueSeen = false;
            for (int i = 0; i < TestTime.Ticks(1.0f) && enemy.Knockback != null; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                    if (ev.Kind == SimEventKind.AbilityCue && ev.AbilityIndex == 0
                        && LiShuwenQ.TryDecodeWallHitCue(ev.SecondaryId, out int wid) && wid == enemy.Id)
                        wallCueSeen = true;
            }
            Assert.IsNull(enemy.Knockback);
            Assert.Less(enemy.Position.X, 1152f, "Q knockback must stop before building wall #2");
            Assert.IsTrue(nav.IsTraversable(enemy.Position.X, enemy.Position.Y));
            Assert.IsTrue(wallCueSeen, "Q wall-slam must emit wall-hit AbilityCue");
            Assert.Less(enemy.Health, hpBeforeWall, "Q wall-slam must deal bonus wall damage");
            Assert.IsTrue(enemy.IsStunned);

            // Generic PassThroughTerrain knockback aimed into outer arena boundary still stops cleanly inside the arena.
            enemy.Position = new Vector2(3600f, 512f);
            sim.ApplyKnockback(enemy, li, Vector2.UnitX, 1400f, 0.45f, passThroughTerrain: true);
            for (int i = 0; i < TestTime.Ticks(1.0f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback);
            Assert.IsTrue(nav.IsTraversable(enemy.Position.X, enemy.Position.Y));
            Assert.Less(enemy.Position.X, (w - 1) * cell);
        }

        [Test]
        public void YellowTalent_FlurryOfStrikes_TransformsWIntoThreeRapidStrikesPlusKtpFinisher_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var w = LiShuwenW.Of(li);
            var enemy = sim.Spawn(1, new Vector2(w.CastRange - 25f, 0f), 10000f, 300f, Loadouts.Proto);

            // Base W without talent: 0.2s castpoint, single strike.
            Assert.IsFalse(LiShuwenTalents.HasFlurryOfStrikes(li));
            Assert.AreEqual(w.CastTime, w.CastTimeFor(li), 1e-4f);

            // Unlock Yellow talent FlurryOfStrikes (index 8).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            Assert.IsTrue(LiShuwenTalents.HasFlurryOfStrikes(li));
            Assert.AreEqual(0f, w.CastTimeFor(li), 1e-4f);

            // Cast W: spawns an independent clone for the 3+1 flurry immediately while Li Shuwen stays free to move/act.
            float startHp = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(w.Active);
            Assert.IsFalse(li.HasActionBlocker, "Talented W clone must not lock Li Shuwen's own actions");
            Assert.AreEqual(0, w.StrikeIndex);
            Assert.AreEqual(0, w.CurrentAnimIndex);
            Assert.IsTrue(w.WaitingHit);
            Assert.AreEqual(1, w.StrikeSeq);

            // Command Li Shuwen himself to walk away in -X while the clone finishes the flurry on the enemy!
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(-400f, 0f))));

            // Snapshot round-trip mid-flurry preserves active strike and clone position state.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mW = LiShuwenW.Of(mirror.GetUnit(li.Id));
            Assert.IsTrue(mW.Active);
            Assert.AreEqual(w.TargetId, mW.TargetId);
            Assert.AreEqual(w.StrikeIndex, mW.StrikeIndex);
            Assert.AreEqual(w.CurrentAnimIndex, mW.CurrentAnimIndex);
            Assert.AreEqual(w.StrikeSeq, mW.StrikeSeq);
            Assert.AreEqual(w.WaitingHit, mW.WaitingHit);
            Assert.AreEqual(w.ClonePos.X, mW.ClonePos.X, 1e-3f);
            Assert.AreEqual(w.ClonePos.Y, mW.ClonePos.Y, 1e-3f);

            // Track each strike animation and hit until sequence completes.
            var strikeAnims = new List<int> { w.CurrentAnimIndex };
            var hitFlags = new List<(int strikeIdx, bool flurry, bool finisher)>();
            int seenStrike = w.StrikeSeq;
            int seenHit = w.HitSeq;
            float kbStartX = enemy.Position.X;
            for (int i = 0; i < TestTime.Ticks(2.5f) && w.Active; i++)
            {
                kbStartX = enemy.Position.X;
                sim.Step();
                if (w.StrikeSeq > seenStrike)
                {
                    seenStrike = w.StrikeSeq;
                    strikeAnims.Add(w.CurrentAnimIndex);
                }
                if (w.HitSeq > seenHit)
                {
                    seenHit = w.HitSeq;
                    hitFlags.Add((w.LastHitStrikeIndex, w.LastHitWasFlurry, w.LastHitWasFinisher));
                }
            }

            Assert.IsFalse(w.Active, "Flurry sequence must finish after ktp finisher");
            Assert.Less(li.Position.X, -80f, "Real Li Shuwen must walk away freely while his W clone executes the flurry");
            Assert.Greater(w.HitPos.X, kbStartX, "Finisher clone must reposition to the far side of the enemy opposite real Li Shuwen");
            CollectionAssert.AreEqual(new[] { 0, 4, 2, LiShuwenW.FinisherAnimIndex }, strikeAnims,
                "Expected R Phase 1 animation cadence (attack_1, zp2, attack_3) followed by ktp finisher");
            Assert.AreEqual(4, hitFlags.Count, "Expected 3 rapid hits + 1 finisher hit");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, hitFlags[i].strikeIdx);
                Assert.IsTrue(hitFlags[i].flurry);
                Assert.IsFalse(hitFlags[i].finisher);
            }
            Assert.AreEqual(3, hitFlags[3].strikeIdx);
            Assert.IsTrue(hitFlags[3].flurry);
            Assert.IsTrue(hitFlags[3].finisher);

            // Total damage matches 3 * 0.465 * AGI + 1.21 * STR with LiShuwenD -0.25% MR shred per hit.
            float expectedDamage = ExpectedShreddedMixedDamageFrom(li, enemy.BaseMagicResistance, 0f, 0f,
                (li.BaseAgility, w.FlurryStrikeDamageMultiplier, true),
                (li.BaseAgility, w.FlurryStrikeDamageMultiplier, true),
                (li.BaseAgility, w.FlurryStrikeDamageMultiplier, true),
                (li.BaseStrength, w.FlurryFinisherDamageMultiplier, false));
            Assert.AreEqual(expectedDamage, startHp - enemy.Health, 0.5f);
            Assert.IsTrue(enemy.IsStunned);
            Assert.IsNotNull(enemy.Knockback);
            for (int i = 0; i < TestTime.Ticks(0.6f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback);
            float expectedFinisherKb = w.FlurryFinisherKnockbackDistance * LiShuwenTalents.KnockbackDistanceMultiplier(li, enemy);
            Assert.AreEqual(expectedFinisherKb, kbStartX - enemy.Position.X, 25f, "Finisher must knock enemy back toward real Li Shuwen (-X)");

            // ResetTalents cancels an in-progress flurry cleanly and restores base W castpoint.
            for (int i = 0; i < TestTime.Ticks(w.Cooldown + 0.1f); i++) sim.Step();
            enemy.Position = new Vector2(li.Position.X + 140f, li.Position.Y);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(w.Active);
            Assert.IsTrue(sim.ResetTalents(li));
            Assert.IsFalse(w.Active);
            Assert.IsFalse(LiShuwenTalents.HasFlurryOfStrikes(li));
            Assert.AreEqual(w.CastTime, w.CastTimeFor(li), 1e-4f);
        }

        [Test]
        public void W_WallSlam_TriggersBonusDamageAndStun_OnBaseWAndTalentedFinisher()
        {
            // Grid with solid vertical wall at col 8..9 (x = 512..640u).
            int w = 24, h = 12;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool wall = c == 8 || c == 9;
                flags[idx] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);

            // 1. Base W pushes enemy into wall at x = 512 -> triggers wall-slam bonus damage & stun.
            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 260f, 384f);
            var wAb = LiShuwenW.Of(li);
            var enemy = sim.Spawn(1, new Vector2(400f, 384f), 10000f, 300f, Loadouts.Proto);

            float hpBeforeBase = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(0.8f); i++) sim.Step();

            Assert.AreEqual(1, wAb.HitSeq);
            Assert.AreEqual(1, wAb.WallHitSeq, "Base W knockback into a wall must trigger wall-slam");
            Assert.AreEqual(enemy.Id, wAb.WallHitTargetId);
            float expectedBaseTotal = ExpectedShreddedStrDamage(li, enemy.BaseMagicResistance, wAb.DamageMultiplier, wAb.WallDamageMultiplier);
            Assert.AreEqual(expectedBaseTotal, hpBeforeBase - enemy.Health, 1.5f);
            Assert.IsTrue(enemy.IsStunned);

            // Snapshot round-trips WallHitSeq/WallHitTargetId.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            RoundTrip(sim, mirror);
            var mW = LiShuwenW.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(1, mW.WallHitSeq);
            Assert.AreEqual(enemy.Id, mW.WallHitTargetId);

            // 2. Talented W finisher (550u knockback toward real Li Shuwen) slams enemy into wall -> wall-slam triggers once on finisher (not on 60u pokes).
            for (int i = 0; i < TestTime.Ticks(wAb.Cooldown + 0.5f); i++) sim.Step();
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            // Place Li between wall (x = 640) and enemy (x = 860) so the clone leaps behind the enemy and slams them -X into the wall!
            li.Position = new Vector2(740f, 384f);
            enemy.Position = new Vector2(860f, 384f);
            float mrBeforeFlurry = enemy.MagicResistance;
            float agiBeforeFlurry = li.Agility;
            float strBeforeFlurry = li.Strength;
            float destBeforeFlurry = LiShuwenD.Of(li).Destruction;
            float harmBeforeFlurry = LiShuwenD.Of(li).Harmony;
            float hpBeforeFlurry = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(660f, 140f))));
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim.Step();

            Assert.AreEqual(2, wAb.WallHitSeq, "Talented W finisher knockback into wall must trigger wall-slam once");
            float expectedFlurryTotal = ExpectedShreddedMixedDamageFrom(li, mrBeforeFlurry, destBeforeFlurry, harmBeforeFlurry,
                (agiBeforeFlurry, wAb.FlurryStrikeDamageMultiplier, true),
                (agiBeforeFlurry, wAb.FlurryStrikeDamageMultiplier, true),
                (agiBeforeFlurry, wAb.FlurryStrikeDamageMultiplier, true),
                (strBeforeFlurry, wAb.FlurryFinisherDamageMultiplier, false),
                (strBeforeFlurry, wAb.WallDamageMultiplier, false));
            Assert.AreEqual(expectedFlurryTotal, hpBeforeFlurry - enemy.Health, 1.0f);
        }

        [Test]
        public void YellowTalent_TwinBarge_SpawnsOppositeClone_SandwichesAsWallSlam_BothHitOrders_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var eAb = LiShuwenE.Of(li);
            var enemy = sim.Spawn(1, new Vector2(160f, 0f), 10000f, 300f, Loadouts.Proto);

            // Both Yellow #1 (FlurryOfStrikes) and Yellow #2 (TwinBarge) can be unlocked together on Li Shuwen.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(LiShuwenTalents.HasFlurryOfStrikes(li));
            Assert.IsTrue(LiShuwenTalents.HasTwinBarge(li));

            // 1. Cast E -> with close enemy at x=160, clone mirrors at 2*160=320 (not far at 550); stunning cancels windup clone.
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(LiShuwenECloneStage.Windup, eAb.CloneStage);
            Assert.AreEqual(320f, eAb.CloneStart.X, 1e-2f, "Clone must mirror across close enemy (2 * 160 = 320)");
            Assert.Less(eAb.CloneDir.X, -0.99f);
            sim.ApplyModifier<StunModifier>(li, enemy, 0.2f);
            sim.Step();
            Assert.AreEqual(LiShuwenECloneStage.None, eAb.CloneStage, "Interrupted E cast must cancel windup clone");
            for (int i = 0; i < TestTime.Ticks(eAb.Cooldown + 0.5f); i++) sim.Step();

            // 1b. With invisible enemy in corridor (or no enemy), clone keeps full DashDistance (no invisibility radar leak).
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(eAb.DashDistance, eAb.CloneStart.X, 1e-2f, "Invisible enemy must NOT reveal itself by shortening clone spawn");
            sim.ApplyModifier<StunModifier>(li, enemy, 0.2f);
            sim.Step();
            enemy.modifiers.Clear();
            for (int i = 0; i < TestTime.Ticks(eAb.Cooldown + 0.5f); i++) sim.Step();

            // 2. Close enemy at x=160 -> clone spawns at x=320 so BOTH real Li and clone collide on the EXACT SAME TICK!
            float strBeforeRealFirst = li.Strength;
            float destBeforeRealFirst = LiShuwenD.Of(li).Destruction;
            float harmBeforeRealFirst = LiShuwenD.Of(li).Harmony;
            float hpBeforeRealFirst = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(320f, eAb.CloneStart.X, 1e-2f);
            long realHitTick = -1, wallHitTick = -1;
            for (int i = 0; i < TestTime.Ticks(eAb.CastTime + 0.4f); i++)
            {
                sim.Step();
                if (realHitTick < 0 && eAb.HitSeq > 0) realHitTick = sim.Tick;
                if (wallHitTick < 0 && eAb.WallHitSeq > 0) wallHitTick = sim.Tick;
                if (wallHitTick >= 0) break;
            }
            Assert.Greater(realHitTick, 0);
            Assert.AreEqual(realHitTick, wallHitTick, "Real Li Shuwen and mirrored clone must collide on the close enemy on the exact same tick");
            Assert.AreEqual(LiShuwenECloneStage.None, eAb.CloneStage);
            Assert.AreEqual(1, eAb.HitSeq, "Initial real E hit plays hit VFX once");
            Assert.AreEqual(0, eAb.CloneHitSeq, "Sandwich clone collision must NOT replay regular E hit VFX");
            Assert.AreEqual(1, eAb.WallHitSeq, "Sandwich collision must count as obstacle wall-slam once");
            Assert.AreEqual(enemy.Id, eAb.WallHitTargetId);
            Assert.IsNull(enemy.Knockback, "Sandwich must stop victim knockback on collision");
            Assert.IsTrue(enemy.IsStunned);
            float expectedSandwichDmg = ExpectedShreddedDamageFrom(li, strBeforeRealFirst, enemy.BaseMagicResistance, destBeforeRealFirst, harmBeforeRealFirst, scalesWithAgi: false, eAb.DamageMultiplier, eAb.WallDamageMultiplier);
            Assert.AreEqual(expectedSandwichDmg, hpBeforeRealFirst - enemy.Health, 1.0f);

            // 2b. Snapshot round-trip mid-clone-dash (empty corridor -> clone dashes full 550u).
            for (int i = 0; i < TestTime.Ticks(eAb.Cooldown + 0.5f); i++) sim.Step();
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(0f, 1200f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(eAb.DashDistance, eAb.CloneStart.X, 1e-2f);
            for (int i = 0; i < TestTime.Ticks(eAb.CastTime + 0.05f) && eAb.CloneStage != LiShuwenECloneStage.Dashing; i++) sim.Step();
            Assert.AreEqual(LiShuwenECloneStage.Dashing, eAb.CloneStage);

            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mE = LiShuwenE.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(LiShuwenECloneStage.Dashing, mE.CloneStage);
            Assert.AreEqual(eAb.ClonePos.X, mE.ClonePos.X, 1e-3f);
            Assert.AreEqual(eAb.CloneDir.X, mE.CloneDir.X, 1e-3f);
            Assert.AreEqual(eAb.CloneLaunchSeq, mE.CloneLaunchSeq);
            for (int i = 0; i < TestTime.Ticks(0.5f); i++) sim.Step();
            Assert.AreEqual(LiShuwenECloneStage.None, eAb.CloneStage);

            // 3. Far enemy at x=440 -> clone mirrors symmetrically to x=880 (NOT capped to 550) so BOTH hit on the EXACT SAME TICK!
            for (int i = 0; i < TestTime.Ticks(eAb.Cooldown + 1.5f); i++) sim.Step();
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(440f, 0f);
            float mrBeforeFar = enemy.MagicResistance;
            float strBeforeFar = li.Strength;
            float destBeforeFar = LiShuwenD.Of(li).Destruction;
            float harmBeforeFar = LiShuwenD.Of(li).Harmony;
            float hpBeforeFar = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(880f, eAb.CloneStart.X, 1e-2f, "Clone must mirror to 2 * 440 = 880 instead of spawning right behind the enemy");
            long farRealTick = -1, farWallTick = -1;
            int prevHitSeq = eAb.HitSeq, prevWallSeq = eAb.WallHitSeq;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (farRealTick < 0 && eAb.HitSeq > prevHitSeq) farRealTick = sim.Tick;
                if (farWallTick < 0 && eAb.WallHitSeq > prevWallSeq) farWallTick = sim.Tick;
            }
            Assert.Greater(farRealTick, 0);
            Assert.AreEqual(farRealTick, farWallTick, "Real Li Shuwen and mirrored clone must collide on a far (440u) enemy on the exact same tick");
            Assert.AreEqual(prevHitSeq + 1, eAb.HitSeq);
            Assert.AreEqual(0, eAb.CloneHitSeq);
            Assert.AreEqual(prevWallSeq + 1, eAb.WallHitSeq);
            Assert.IsNull(enemy.Knockback);
            Assert.IsTrue(enemy.IsStunned);
            Assert.AreEqual(ExpectedShreddedDamageFrom(li, strBeforeFar, mrBeforeFar, destBeforeFar, harmBeforeFar, scalesWithAgi: false, eAb.DamageMultiplier, eAb.WallDamageMultiplier), hpBeforeFar - enemy.Health, 1.0f);

            // 3b. Simultaneous TwinBarge sandwich with Red 1 (LethalShadow) counts BOTH hits as backstab regardless of victim facing!
            var bsSim = new Simulation();
            var bsLi = SpawnLiShuwen(bsSim, 0, 0f, 0f);
            var bsEnemy = bsSim.Spawn(1, new Vector2(440f, 0f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(bsEnemy, -Vector2.UnitX, instant: true); // Facing directly toward Li Shuwen!
            Assert.IsTrue(bsSim.AddTalentCurrency(bsLi, TalentTier.Yellow, 2));
            Assert.IsTrue(bsSim.AddTalentCurrency(bsLi, TalentTier.Red, 1));
            Assert.IsTrue(bsSim.UnlockTalent(bsLi, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(bsSim.UnlockTalent(bsLi, LiShuwenTalents.LethalShadow));
            var bsE = LiShuwenE.Of(bsLi);
            float bsHpBefore = bsEnemy.Health;
            float bsStr = bsLi.Strength;
            Assert.IsTrue(bsSim.Apply(bsLi, Order.Cast(2, new Vector2(600f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) bsSim.Step();
            Assert.AreEqual(1, bsE.WallHitSeq);
            // Both initial E hit (1.21x * 2) and sandwich wall-slam (1.1x * 2) deal pure backstab damage (with shred amp on 2nd hit).
            float hit1Backstab = bsStr * bsE.DamageMultiplier * 2f;
            float minTotalBackstab = hit1Backstab + bsStr * bsE.WallDamageMultiplier * 2f;
            Assert.GreaterOrEqual(bsHpBefore - bsEnemy.Health, minTotalBackstab - 0.5f,
                "Simultaneous TwinBarge sandwich must count as backstab (2x) even when victim faces Li Shuwen");

            // 4. Wall right behind enemy does NOT stop clone: clone spawns symmetrically through the wall (128 + 2*288 = 704),
            //    dashes straight through the wall with zero delay, collides on the same tick, and never double-procs wall-slam.
            int gw = 24, gh = 12;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 0; r < gh; r++)
            for (int c = 0; c < gw; c++)
            {
                int idx = r * gw + c;
                flags[idx] = (c == 8 || c == 9) ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var wallNav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);
            var wallSim = new Simulation { Nav = wallNav };
            var liW = SpawnLiShuwen(wallSim, 0, 128f, 384f);
            var enemyW = wallSim.Spawn(1, new Vector2(416f, 384f), 10000f, 300f, Loadouts.Proto);
            var eW = LiShuwenE.Of(liW);
            Assert.IsTrue(wallSim.AddTalentCurrency(liW, TalentTier.Yellow, 1));
            Assert.IsTrue(wallSim.UnlockTalent(liW, LiShuwenTalents.TwinBarge));
            float hpBeforeWall = enemyW.Health;
            Assert.IsTrue(wallSim.Apply(liW, Order.Cast(2, new Vector2(600f, 384f))));
            Assert.AreEqual(704f, eW.CloneStart.X, 1e-2f, "Clone must spawn symmetrically behind/through walls instead of clipping against them");
            long wallRealTick = -1, wallSlamTick = -1;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                wallSim.Step();
                if (wallRealTick < 0 && eW.HitSeq > 0) wallRealTick = wallSim.Tick;
                if (wallSlamTick < 0 && eW.WallHitSeq > 0) wallSlamTick = wallSim.Tick;
            }

            Assert.Greater(wallRealTick, 0);
            Assert.AreEqual(wallRealTick, wallSlamTick, "Clone passing through wall must collide with real Li Shuwen on the exact same tick");
            Assert.AreEqual(0f, eW.CloneDelay, 1e-4f, "Symmetrically spawned pass-through clone must not wait behind walls");
            Assert.AreEqual(1, eW.WallHitSeq, "Wall + clone must never double-trigger wall-slam on one E cast");
            Assert.AreEqual(ExpectedShreddedStrDamage(liW, enemyW.BaseMagicResistance, eW.DamageMultiplier, eW.WallDamageMultiplier), hpBeforeWall - enemyW.Health, 1.5f);

            // 5. Enemy standing past DashDistance (620u, still inside 550 + 144 = 694u hit reach):
            //    clone mirrors to 2 * 620 = 1240u (NEVER spawning next to the enemy!) and collides on the exact same tick!
            var clearSim = new Simulation();
            var liC = SpawnLiShuwen(clearSim, 0, 0f, 0f);
            var eC = LiShuwenE.Of(liC);
            var enemyAtTip = clearSim.Spawn(1, new Vector2(620f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(clearSim.AddTalentCurrency(liC, TalentTier.Yellow, 1));
            Assert.IsTrue(clearSim.UnlockTalent(liC, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(clearSim.Apply(liC, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(LiShuwenECloneStage.Windup, eC.CloneStage);
            Assert.AreEqual(1240f, eC.CloneStart.X, 1e-2f,
                "Clone must mirror across a tip-of-range enemy (620u -> 1240u), never spawn right behind them");
            long tipRealTick = -1, tipWallTick = -1;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                clearSim.Step();
                if (tipRealTick < 0 && eC.HitSeq > 0) tipRealTick = clearSim.Tick;
                if (tipWallTick < 0 && eC.WallHitSeq > 0) tipWallTick = clearSim.Tick;
            }
            Assert.Greater(tipRealTick, 0);
            Assert.AreEqual(tipRealTick, tipWallTick, "Real Li Shuwen and clone must collide on a 620u tip-of-range enemy on the exact same tick");
        }

        [Test]
        public void YellowTalent_PhantomAssault_GrantsDirectOnlyDuringRStrikes_RotatesEnemyCameraPerHit_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            var victim = SpawnLiShuwen(sim, 1, 120f, 0f);
            victim.MaxHealth = victim.Health = 20000f;
            var third = SpawnLiShuwen(sim, 1, 0f, 250f);

            // 1. Without talent: R does NOT grant IsDirectOnly and does NOT apply camera disorientation.
            Assert.IsFalse(LiShuwenTalents.HasPhantomAssault(li));
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, victim.Id, victim.Position)));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.05f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active);
            Assert.IsFalse(li.IsDirectOnly, "Untalented R must not grant direct-only protection");
            Assert.Greater(sim.ApplyMagicalDamage(third, li, 50f, isDirect: false), 0f,
                "Non-targeted AoE damage must hit untalented Li Shuwen during R");
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim.Step();
            Assert.IsFalse(r.Active);
            Assert.IsNull(LiShuwenDisorientModifier.Of(victim), "Untalented R must not disorient victim");

            // 2. Unlock Yellow #3 (PhantomAssault) — can coexist with Yellow #1 & #2.
            for (int i = 0; i < TestTime.Ticks(r.Cooldown + 0.5f); i++) sim.Step();
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 3));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));
            Assert.IsTrue(LiShuwenTalents.HasPhantomAssault(li));

            // During R castpoint (before strikes start), Li Shuwen is NOT direct-only yet.
            li.Position = new Vector2(0f, 0f);
            victim.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, victim.Id, victim.Position)));
            sim.Step();
            Assert.AreSame(r, li.Casting);
            Assert.IsFalse(r.Active);
            Assert.IsFalse(li.IsDirectOnly, "Castpoint before R strikes must not grant direct-only protection");

            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.05f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active);
            Assert.IsTrue(li.IsDirectOnly, "Talented R must grant IsDirectOnly during active strikes");

            // Non-targeted AoE, non-targeted dash, and non-targeted projectile all miss Li Shuwen during R strikes.
            float liHp = li.Health;
            Assert.AreEqual(0f, sim.ApplyMagicalDamage(third, li, 100f, isDirect: false),
                "AoE / non-targeted damage must not hit Li Shuwen during talented R strikes");
            Assert.IsNull(sim.ApplyModifier<StunModifier>(li, third, 0.5f, isDirect: false),
                "Non-targeted stun must not affect Li Shuwen during talented R strikes");

            // Non-targeted linear projectile passes right through Li Shuwen without colliding.
            third.Position = li.Position + new Vector2(0f, 180f);
            var nonTargetedProj = sim.LaunchProjectile(third, null, Vector2.Normalize(li.Position - third.Position),
                speed: 2400f, distance: 400f, duration: 1.0f,
                p: ProjectileParams.Linear(radius: 100f, level: 3, destroyOnHit: true));

            // Non-targeted dash (Li Shuwen E from third) passes through without hitting Li Shuwen.
            var thirdE = LiShuwenE.Of(third);
            Assert.IsTrue(sim.Apply(third, Order.Cast(2, li.Position)));

            // Track every landed R strike: each adds a -30% personal vision stack (down to 0 at 4+ hits), with NO camera disorient!
            int seenHits = 0;
            bool checkedSnapshot = false;
            int totalStrikes = r.StrikesPerPhase * 2;
            float baseVictimVision = sim.GetUnitVision(victim).Radius;
            for (int i = 0; i < TestTime.Ticks(2.5f) && (r.Active || seenHits < totalStrikes); i++)
            {
                sim.Step();
                Assert.IsNull(LiShuwenDisorientModifier.Of(victim), "Talented R must NOT apply camera/keybind disorient");
                var vis = LiShuwenRVisionModifier.Of(victim);
                if (vis != null && vis.Stacks > seenHits)
                {
                    seenHits = vis.Stacks;
                    Assert.AreEqual(r.VisionReductionDuration, vis.Remaining, 0.05f);
                    float expectedVision = MathF.Max(0f, baseVictimVision * (1f - 0.30f * seenHits));
                    Assert.AreEqual(expectedVision, sim.GetUnitVision(victim).Radius, 1e-1f,
                        $"Strike {seenHits} must reduce victim personal vision by {30 * seenHits}%");

                    if (seenHits == 2 && r.Active && !checkedSnapshot)
                    {
                        checkedSnapshot = true;
                        var mirror = new Simulation(isAuthority: false);
                        RoundTrip(sim, mirror);
                        var mLi = mirror.GetUnit(li.Id);
                        var mVictim = mirror.GetUnit(victim.Id);
                        Assert.IsTrue(mLi.IsDirectOnly, "Mirror must preserve IsDirectOnly during talented R");
                        var mVis = LiShuwenRVisionModifier.Of(mVictim);
                        Assert.IsNotNull(mVis);
                        Assert.AreEqual(vis.Stacks, mVis.Stacks);
                        Assert.AreEqual(vis.VisionReductionPercentPerStack, mVis.VisionReductionPercentPerStack, 1e-3f);
                        Assert.AreEqual(vis.TotalDuration, mVis.TotalDuration, 1e-3f);
                        Assert.AreEqual(sim.GetUnitVision(victim).Radius, mirror.GetUnitVision(mVictim).Radius, 1e-1f);
                    }
                }
            }

            Assert.AreEqual(totalStrikes, seenHits, "All 6 R strikes must stack personal vision reduction");
            Assert.AreEqual(0f, sim.GetUnitVision(victim).Radius, 1e-3f, "6 R strikes must reduce personal vision to 0");
            Assert.IsTrue(checkedSnapshot);
            Assert.IsFalse(r.Active);
            Assert.IsFalse(li.IsDirectOnly, "IsDirectOnly must turn off as soon as R strikes finish");
            Assert.AreEqual(liHp, li.Health, 1e-3f, "Non-targeted AoE, projectile, and dash must all have dealt 0 damage to Li Shuwen");
            Assert.AreEqual(0, thirdE.HitSeq, "Non-targeted dash must not hit direct-only Li Shuwen");
            Assert.AreEqual(ProjectileEnd.Distance, nonTargetedProj.PendingEnd ?? ProjectileEnd.Distance,
                "Non-targeted linear projectile must pass through direct-only Li Shuwen without hitting");

            // Vision blind debuff lingers after R finishes, and can be dispelled cleanly.
            var postVis = LiShuwenRVisionModifier.Of(victim);
            Assert.IsNotNull(postVis, "Vision blind debuff must remain active after R finishes");
            Assert.Greater(postVis.Remaining, r.VisionReductionDuration - 0.25f);
            sim.Dispel(victim, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(LiShuwenRVisionModifier.Of(victim), "Vision blind debuff must be dispellable");
            Assert.AreEqual(baseVictimVision, sim.GetUnitVision(victim).Radius, 1e-1f);

            // 3. No-LVL R strikes bypass LVL 1 defense (dealing damage & blinding); direct unit-targeted damage hits,
            //    ordinary stun does NOT interrupt R, while undispellable combo hold DOES interrupt R.
            for (int i = 0; i < TestTime.Ticks(r.Cooldown + 0.5f); i++) sim.Step();
            li.Position = new Vector2(0f, 0f);
            victim.Position = new Vector2(120f, 0f);
            float victimHpBeforeDef = victim.Health;
            sim.ApplyDefense(victim, victim, level: 1, duration: 2.0f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, victim.Id, victim.Position)));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + r.StrikeWindup + 0.05f); i++) sim.Step();
            Assert.IsTrue(r.Active);
            Assert.IsTrue(li.IsDirectOnly);
            Assert.Less(victim.Health, victimHpBeforeDef, "No-LVL R strike must bypass LVL 1 defense");
            Assert.IsNotNull(LiShuwenRVisionModifier.Of(victim), "No-LVL R strike bypassing LVL 1 defense must still blind victim");

            // Direct unit-targeted damage hits; ordinary stun does NOT interrupt R; undispellable hold DOES interrupt R!
            float hpBeforeDirect = li.Health;
            Assert.Greater(sim.ApplyMagicalDamage(third, li, 100f, isDirect: true), 0f,
                "Direct unit-targeted spell damage must hit Li Shuwen during talented R");
            Assert.Less(li.Health, hpBeforeDirect);
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(li, third, 0.3f, isDirect: true));
            sim.Step();
            Assert.IsTrue(r.Active, "Ordinary stun must NOT cancel R");
            Assert.IsTrue(li.IsDirectOnly);

            li.modifiers.Add(new LiShuwenComboHoldModifier { Parent = li, Caster = third, SourceUnitId = third.Id, Remaining = 0.5f });
            sim.Step();
            Assert.IsFalse(r.Active, "Undispellable hold must cancel R");
            Assert.IsFalse(li.IsDirectOnly, "Interrupted R must drop IsDirectOnly");
        }

        [Test]
        public void YellowTalent_GhostLunge_QPassesThroughBuildings_Q2Undispellable_AndGrantsTargetVision()
        {
            // Grid with a solid building across columns 6..7, rows 2..9 (x in [384..512], y in [128..640]),
            // leaving walkable streets around it so both sides belong to the same arena component (like Fuyuki buildings).
            int gw = 24, gh = 12;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 0; r < gh; r++)
            for (int c = 0; c < gw; c++)
            {
                int idx = r * gw + c;
                bool isBuilding = (c == 6 || c == 7) && r >= 2 && r <= gh - 3;
                flags[idx] = isBuilding ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 224f, 384f);
            var q = LiShuwenQ.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            var enemy = sim.Spawn(1, new Vector2(640f, 384f), 10000f, 300f, Loadouts.Proto);

            // 1. Without talent: Q stops at the building wall and cannot hit the enemy behind it.
            Assert.IsFalse(LiShuwenTalents.HasGhostLunge(li));
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.05f) && li.Dash == null; i++) sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(DashTerrainMode.Stop, li.Dash.Params.TerrainMode);
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.Less(li.Position.X, 390f, "Untalented Q must stop before the building wall");
            Assert.AreEqual(10000f, enemy.Health, 1e-3f);
            Assert.IsFalse(q.RecastOpen);

            // Without talent: Q hit opens Q2 mark, does NOT grant reveal through buildings/invis, and basic dispel removes Q2.
            for (int i = 0; i < TestTime.Ticks(q.Cooldown + 0.5f); i++) sim.Step();
            li.Position = new Vector2(160f, 384f);
            enemy.Position = new Vector2(300f, 384f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.5f); i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            Assert.IsTrue(q.HasTargetMark(li, enemy.Id, out _));
            Assert.IsFalse(sim.HasTeamTargetReveal(enemy, li.Team), "Untalented Q2 must not grant team target reveal");
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsFalse(q.RecastOpen, "Untalented Q2 must be removed by debuff dispel");

            // 2. Unlock Yellow #4 (GhostLunge): Q passes straight through the building wall to hit the enemy behind it!
            for (int i = 0; i < TestTime.Ticks(q.Cooldown + 0.5f); i++) sim.Step();
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GhostLunge));
            Assert.IsTrue(LiShuwenTalents.HasGhostLunge(li));

            li.Position = new Vector2(224f, 384f);
            enemy.Position = new Vector2(640f, 384f);
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.05f) && li.Dash == null; i++) sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, li.Dash.Params.TerrainMode,
                "Talented Q must dash with PassThroughAndSettle through buildings");
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();

            Assert.Greater(li.Position.X, 512f, "Talented Q must pass through the building wall");
            Assert.Less(enemy.Health, hpBefore, "Talented Q must hit enemy behind the building");
            Assert.IsTrue(q.RecastOpen);
            Assert.AreEqual(enemy.Id, q.RecastTargetId);

            // Move enemy back behind the building wall and make them invisible: talented Q2 STILL reveals them!
            li.Position = new Vector2(224f, 384f);
            enemy.Position = new Vector2(700f, 384f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 3.0f);
            Assert.IsTrue(sim.HasTeamTargetReveal(enemy, li.Team), "Talented Q2 must grant target reveal");
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, li.Team), "Talented Q2 must reveal marked enemy behind walls and through invisibility");

            // Neither basic dispel nor strong dispel removes talented Q2!
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsTrue(q.RecastOpen, "Basic dispel must NOT remove talented Q2");
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsTrue(q.RecastOpen, "Strong dispel must NOT remove talented Q2");

            // Casting Q2 keeps vision during backdash, then teleports to the enemy and hits them.
            float hpBeforeQ2 = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
            Assert.AreEqual(enemy.Id, q2.PendingTargetId);
            Assert.IsTrue(sim.HasTeamTargetReveal(enemy, li.Team), "Vision must stay active during Q2 backdash");
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            Assert.AreEqual(1, q2.HitSeq);
            Assert.Less(enemy.Health, hpBeforeQ2);
            Assert.IsFalse(sim.HasTeamTargetReveal(enemy, li.Team), "Vision ends once Q2 completes");
        }

        [Test]
        public void PassiveD_DamageTicks_ShredEnemyStatsBy1AndMagicResistByHalfPercent_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 20000f, 300f, Loadouts.Proto);
            enemy.BaseStrength = 55f;
            enemy.BaseAgility = 70f;
            enemy.BaseIntelligence = 50f;
            enemy.BaseMagicResistance = 0.35f;
            float baseStr = enemy.Strength;
            float baseAgi = enemy.Agility;
            float baseInt = enemy.Intelligence;
            float baseMr = enemy.MagicResistance;

            // Cast R (6 strikes = 6 damage ticks): each tick shreds -1 STR/AGI/INT and -0.25% MR.
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(2.5f) && (li.Casting != null || r.Active); i++) sim.Step();

            var shred = LiShuwenShredModifier.Of(enemy);
            Assert.IsNotNull(shred);
            Assert.AreEqual(6, shred.Stacks, "6 R strikes must apply 6 shred stacks");
            Assert.AreEqual(baseStr - 6f, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi - 6f, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt - 6f, enemy.Intelligence, 1e-3f);
            Assert.AreEqual(baseMr - 0.015f, enemy.MagicResistance, 1e-4f);

            // Snapshot round-trip preserves exact BaseMagicResistance and shred stacks without double-applying MR loss.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mEnemy = mirror.GetUnit(enemy.Id);
            var mShred = LiShuwenShredModifier.Of(mEnemy);
            Assert.IsNotNull(mShred);
            Assert.AreEqual(6, mShred.Stacks);
            Assert.AreEqual(enemy.BaseMagicResistance, mEnemy.BaseMagicResistance, 1e-4f);
            Assert.AreEqual(enemy.MagicResistance, mEnemy.MagicResistance, 1e-4f);
            Assert.AreEqual(enemy.Agility, mEnemy.Agility, 1e-3f);

            // Dispel clears shred and restores full stats & MR.
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(LiShuwenShredModifier.Of(enemy));
            Assert.AreEqual(baseStr, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt, enemy.Intelligence, 1e-3f);
            Assert.AreEqual(baseMr, enemy.MagicResistance, 1e-4f);
        }

        [Test]
        public void RedTalent_LethalShadow_ReplacesMeditationWithDestructionCostAttackMoveDash_SetsLvl1_PureAndBackstabX2()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var q = LiShuwenQ.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            var w = LiShuwenW.Of(li);
            var e = LiShuwenE.Of(li);
            var r = LiShuwenR.Of(li);
            var f = LiShuwenF.Of(li);
            var t = LiShuwenT.Of(li);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 20000f, 300f, Loadouts.Proto);
            enemy.MagicResistance = 0.40f; // 40% MR to verify Pure damage ignores MR cleanly.
            enemy.BaseStrength = 30f;
            enemy.BaseAgility = 30f;
            enemy.BaseIntelligence = 30f;

            // Before Red #1: standing still enters Meditation and heals HP; Q(full)/F are LVL 2, while W/R(strikes)/T have no LVL (0) and R glasses are LVL 1.
            li.Health = li.MaxHealth - 300f;
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.3f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            Assert.Greater(li.Health, li.MaxHealth - 300f);
            Assert.AreEqual(2, q.EffectiveCombatLevel(li));
            Assert.AreEqual(2, f.EffectiveCombatLevel(li));
            Assert.AreEqual(0, w.EffectiveCombatLevel(li));
            Assert.AreEqual(0, r.EffectiveCombatLevel(li));
            Assert.AreEqual(1, r.EffectiveGlassesCombatLevel(li));
            Assert.AreEqual(0, t.EffectiveCombatLevel(li));
            Assert.AreEqual(DamageKind.Magical, w.DamageKindFor(li));

            // Unlock Red #1 (LethalShadow, index 12).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            Assert.IsTrue(LiShuwenTalents.HasLethalShadow(li));

            // 1. Meditation HP regen is replaced immediately and never re-enters when standing still.
            Assert.IsFalse(d.IsMeditating);
            float hpAfterUnlock = li.Health;
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.5f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating, "Red #1 must disable Meditation HP regen");
            Assert.AreEqual(hpAfterUnlock, li.Health, 1e-3f);

            // 2. Skills with LVL become LVL 1 (no-LVL Q2/W/R strikes/T stay 0; R glasses stay LVL 1) and all skills deal Pure damage.
            foreach (var ab in new Ability[] { q, e, f })
            {
                Assert.AreEqual(1, ab.EffectiveCombatLevel(li), $"{ab.GetType().Name} must be LVL 1 with Red #1");
                Assert.AreEqual(DamageKind.Pure, ab.DamageKindFor(li), $"{ab.GetType().Name} must be Pure with Red #1");
            }
            foreach (var ab in new Ability[] { q2, w, r, t })
            {
                Assert.AreEqual(0, ab.EffectiveCombatLevel(li), $"{ab.GetType().Name} must stay LVL 0 with Red #1");
                Assert.AreEqual(DamageKind.Pure, ab.DamageKindFor(li), $"{ab.GetType().Name} must be Pure with Red #1");
            }
            Assert.AreEqual(1, r.EffectiveGlassesCombatLevel(li), "R glasses projectile must stay LVL 1 with Red #1");

            // 3. Attack-Move dash is charged once per non-combo skill cast (does NOT cost Destruction).
            Assert.AreEqual((0, 0), d.SlotCounter(li), "Red #1 must not expose a charge counter on slot D");
            Assert.AreEqual(0f, d.Destruction, 1e-3f);
            Assert.IsFalse(d.HasBlinkReady(li), "Red #1 dash starts unready until a skill is cast");
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(2000f, 0f);

            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(600f, 0f))));
            Assert.IsNull(li.Dash, "Attack-Move must not dash before casting a skill");

            // Missing a non-F skill (E into empty air) must NOT arm RedBlinkReady.
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(0f, 500f))));
            for (int i = 0; i < TestTime.Ticks(e.CastTime + 0.5f) && (li.Casting != null || li.Dash != null); i++) sim.Step();
            Assert.IsFalse(d.HasBlinkReady(li), "Missing a normal skill must NOT arm RedBlinkReady");

            // Shadow F arms RedBlinkReady even without hitting an enemy.
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(0f, -500f))));
            Assert.IsTrue(d.HasBlinkReady(li), "Casting Shadow F must arm RedBlinkReady even without hitting");
            // Consume that F-armed dash first, then test hit-armed dash with 75 Destruction.
            li.Position = new Vector2(0f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(-600f, 0f))));
            Assert.IsFalse(d.HasBlinkReady(li));
            for (int i = 0; i < TestTime.Ticks(0.45f) && li.Dash != null; i++) sim.Step();

            // Landing skill damage builds 75 Destruction (2000 dmg at 3.75/100) AND arms RedBlinkReady, and stacks must NOT boost knockback!
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 2000f);
            Assert.AreEqual(75f, d.Destruction, 1e-2f);
            Assert.IsTrue(d.HasBlinkReady(li), "Landing skill damage must arm RedBlinkReady");
            Assert.AreEqual(d.KnockbackBaseMultiplier, LiShuwenTalents.KnockbackDistanceMultiplier(li, enemy), 1e-4f,
                "Destruction stacks must not amplify knockback distance");
            Assert.AreEqual(d.KnockbackBaseMultiplier, LiShuwenTalents.KnockbackSpeedMultiplier(li, enemy), 1e-4f,
                "Destruction stacks must not amplify knockback speed");

            // Snapshot round-trip preserves RedBlinkReady before consuming.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            Assert.IsTrue(LiShuwenD.Of(mirror.GetUnit(li.Id)).RedBlinkReady);

            li.Position = new Vector2(0f, 0f);
            float expectedSpeed1 = d.RedBlinkSpeed * d.DestructionSpeedMultiplier(li);
            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(600f, 0f))));
            Assert.AreEqual(sim.Tick, li.LastBlinkTick);
            Assert.IsNotNull(li.Dash, "Red #1 Attack-Move must start a fast dash rather than an instant teleport");
            Assert.AreEqual(expectedSpeed1, li.Dash.Speed, 1e-1f, "Red #1 fast dash must use RedBlinkSpeed scaled by Destruction");
            Assert.AreEqual(75f, d.Destruction, 1e-2f, "Red #1 Attack-Move dash must NOT spend Destruction");
            Assert.IsFalse(d.HasBlinkReady(li), "Attack-Move dash must consume RedBlinkReady");

            // Snapshot round-trip preserves Destruction and active fast dash.
            RoundTrip(sim, mirror);
            Assert.AreEqual(75f, LiShuwenD.Of(mirror.GetUnit(li.Id)).Destruction, 1e-2f);
            Assert.IsFalse(LiShuwenD.Of(mirror.GetUnit(li.Id)).RedBlinkReady);
            Assert.IsNotNull(mirror.GetUnit(li.Id).Dash);

            for (int i = 0; i < TestTime.Ticks(0.45f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.AreEqual(d.RedBlinkRange, li.Position.X, 1e-2f);

            long prevBlinkTick = li.LastBlinkTick;
            sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(1200f, 0f))));
            Assert.AreEqual(prevBlinkTick, li.LastBlinkTick, "Attack-Move must not dash a second time before casting another skill");
            Assert.IsNull(li.Dash);

            // 4. Frontal W hit: Pure damage (ignores 40% MR), 1x (not backstab), builds Destruction from damage dealt,
            //    Red #1 forces Li Shuwen's own MR to 0, and passive applies % MaxHP stacks (+1% dmg amp, MS/turn slow) INSTEAD of shredding stats/MR!
            Assert.AreEqual(0f, li.MagicResistance, 1e-4f, "Red #1 must force Li Shuwen's own magic resistance to 0");
            enemy.modifiers.Clear();
            enemy.MaxHealth = enemy.Health = 2000f;
            li.MoveTarget = null;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(120f, 0f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true); // enemy facing Li Shuwen (frontal)
            float enemyBaseAgi = enemy.Agility;
            float enemyBaseMr = enemy.MagicResistance;
            float enemyBaseMs = enemy.CurrentMoveSpeed;
            float enemyBaseTurn = enemy.CurrentTurnRate;
            float strBeforeFrontW = li.Strength;
            float hpBeforeFrontW = enemy.Health;
            float destBeforeFrontW = d.Destruction;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.05f); i++) sim.Step();

            float expectedFrontW = strBeforeFrontW * w.DamageMultiplier; // PURE 1x: no (1 - 0.40) reduction!
            Assert.AreEqual(expectedFrontW, hpBeforeFrontW - enemy.Health, 0.5f, "Frontal skill hit must deal 1x Pure damage");
            Assert.AreEqual(destBeforeFrontW + (expectedFrontW / 100f) * d.DestructionGainPer100Damage, d.Destruction, 0.1f,
                "Skill hit must build Destruction proportionally to damage dealt");
            Assert.IsTrue(d.HasBlinkReady(li), "Casting W must arm RedBlinkReady");
            var shredAfterFront = LiShuwenShredModifier.Of(enemy);
            Assert.IsNotNull(shredAfterFront, "D passive slow/amp stack must apply with Red #1");
            int expectedStacks = (int)MathF.Floor((expectedFrontW / enemy.MaxHealth) * 100f + 1e-4f);
            Assert.AreEqual(expectedStacks, shredAfterFront.Stacks, "Red #1 stacks must equal % of enemy Max HP dealt");
            Assert.AreEqual(expectedStacks, shredAfterFront.TotalDamageAmpPercent, 1e-3f, "Red #1 stacks must grant +1% incoming damage amp per stack");
            Assert.AreEqual(0f, shredAfterFront.TotalStatReduction, 1e-4f, "Red #1 must NOT shred enemy stats");
            Assert.AreEqual(0f, shredAfterFront.TotalMagicResistReduction, 1e-4f, "Red #1 must NOT shred enemy magic resistance");
            Assert.AreEqual(enemyBaseAgi, enemy.Agility, 1e-3f);
            Assert.AreEqual(enemyBaseMr, enemy.MagicResistance, 1e-4f);
            Assert.Greater(shredAfterFront.TotalMoveSpeedSlowPercent, 0f, "Red #1 passive must slow move speed");
            Assert.Greater(shredAfterFront.TotalTurnRateSlowPercent, 0f, "Red #1 passive must slow turn rate");
            Assert.Less(enemy.CurrentMoveSpeed, enemyBaseMs);
            Assert.Less(enemy.CurrentTurnRate, enemyBaseTurn);

            // 5. Backstab W hit: exact 2x Pure damage (amplified by existing stacks!) and builds proportionally more Destruction!
            for (int i = 0; i < TestTime.Ticks(w.Cooldown + 0.5f); i++) sim.Step();
            enemy.modifiers.Clear();
            enemy.Health = enemy.MaxHealth;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(120f, 0f);
            Simulation.Face(enemy, new Vector2(1f, 0f), instant: true); // enemy facing away from Li Shuwen (backstab!)
            float strBeforeBackW = li.Strength;
            float hpBeforeBackW = enemy.Health;
            float destBeforeBackW = d.Destruction;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.05f); i++) sim.Step();

            float expectedBackW = 2f * strBeforeBackW * w.DamageMultiplier; // PURE 2x backstab!
            Assert.AreEqual(expectedBackW, hpBeforeBackW - enemy.Health, 0.5f, "Backstab skill hit must deal exact 2x Pure damage");
            Assert.Greater(d.Destruction, destBeforeBackW + (expectedFrontW / 100f) * d.DestructionGainPer100Damage,
                "Backstab 2x damage must build proportionally more Destruction");
        }

        [Test]
        public void RedTalent_GrandmasterFlow_UnlocksF_EmpowersMeditationCdAndShred_AndSplitsBaseWEQQ2IntoThreeTicks()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var q = LiShuwenQ.Of(li);
            var w = LiShuwenW.Of(li);
            var e = LiShuwenE.Of(li);
            var r = LiShuwenR.Of(li);
            var f = LiShuwenF.Of(li);
            var t = LiShuwenT.Of(li);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 20000f, 300f, Loadouts.Proto);
            enemy.BaseStrength = 40f;
            enemy.BaseAgility = 40f;
            enemy.BaseIntelligence = 40f;
            enemy.MagicResistance = 0.25f;

            // 1. Without Red #2: F is hidden and cannot be cast.
            Assert.IsFalse(LiShuwenTalents.HasGrandmasterFlow(li));
            Assert.IsFalse(sim.IsSlotVisible(li, 4), "F slot must be hidden until Red #2 is learned");
            Assert.IsFalse(sim.Apply(li, Order.Cast(4, Vector2.Zero)), "F must not be castable without Red #2");

            // Unlock Red #2 (GrandmasterFlow, index 13); mutually exclusive with Red #1 (LethalShadow).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 2));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            Assert.IsTrue(LiShuwenTalents.HasGrandmasterFlow(li));
            Assert.IsFalse(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow), "Red #1 and Red #2 must be mutually exclusive");
            Assert.IsTrue(sim.IsSlotVisible(li, 4), "Red #2 must unlock and reveal F slot");

            // F is now castable and enters Stance.
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);
            for (int i = 0; i < TestTime.Ticks(f.StanceDuration + 0.1f); i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.None, f.Stage);

            // 2. Empowered Meditation restores +0.5s cooldown per second to all non-combo skills (while unseen by enemies).
            enemy.Position = new Vector2(2200f, 0f);
            q.CooldownRemaining = 5f;
            w.CooldownRemaining = 5f;
            e.CooldownRemaining = 5f;
            r.CooldownRemaining = 20f;
            f.CooldownRemaining = 15f;
            t.CooldownRemaining = 20f;
            for (int i = 0; i < TestTime.Ticks(d.StandDelay) + 2 && !d.IsMeditating; i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);

            float qBefore = q.CooldownRemaining;
            float rBefore = r.CooldownRemaining;
            float fBefore = f.CooldownRemaining;
            float tBefore = t.CooldownRemaining;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();

            Assert.AreEqual(qBefore - 1.5f, q.CooldownRemaining, 0.05f, "Meditation must recover 1.0 + 0.5s CD/s on Q");
            Assert.AreEqual(rBefore - 1.5f, r.CooldownRemaining, 0.05f, "Meditation must recover 1.0 + 0.5s CD/s on R");
            Assert.AreEqual(fBefore - 1.5f, f.CooldownRemaining, 0.05f, "Meditation must recover 1.0 + 0.5s CD/s on F");
            Assert.AreEqual(tBefore - 1.5f, t.CooldownRemaining, 0.05f, "Meditation must recover 1.0 + 0.5s CD/s on T");

            // 3. Base W splits into 3 damage ticks (same raw total) -> 3 stacks of enhanced shred (-1.5 stats, -0.5% MR per tick = -4.5 stats, -1.5% MR)!
            q.CooldownRemaining = w.CooldownRemaining = e.CooldownRemaining = 0f;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(120f, 0f);
            float hpBeforeW = enemy.Health;
            float mrBeforeW = enemy.MagicResistance;
            float strBeforeW = li.Strength;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.05f); i++) sim.Step();

            var shred = LiShuwenShredModifier.Of(enemy);
            Assert.IsNotNull(shred);
            Assert.AreEqual(3, shred.Stacks, "Base W with Red #2 must deal 3 damage ticks (3 shred stacks)");
            Assert.AreEqual(40f - 4.5f, enemy.Strength, 1e-3f);
            Assert.AreEqual(40f - 4.5f, enemy.Agility, 1e-3f);
            Assert.AreEqual(40f - 4.5f, enemy.Intelligence, 1e-3f);
            Assert.AreEqual(mrBeforeW - 0.015f, enemy.MagicResistance, 1e-4f);
            float tickW = strBeforeW * w.DamageMultiplier / 3f;
            float expectedW = tickW * (1f - mrBeforeW) + tickW * (1f - (mrBeforeW - 0.005f)) + tickW * (1f - (mrBeforeW - 0.010f));
            Assert.AreEqual(expectedW, hpBeforeW - enemy.Health, 1.5f);

            // 4. E splits into 3 ticks (adds +3 shred stacks -> 6 total).
            for (int i = 0; i < TestTime.Ticks(0.4f); i++) sim.Step();
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(160f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.AreEqual(6, LiShuwenShredModifier.Of(enemy).Stacks, "E with Red #2 must deal 3 damage ticks (+3 shred stacks)");

            // 5. Q splits into 3 ticks (+3 -> 9 total), and Q2 splits into 3 ticks (+3 -> 12 total).
            for (int i = 0; i < TestTime.Ticks(0.5f); i++) sim.Step();
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(200f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(600f, 0f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.5f); i++) sim.Step();
            Assert.AreEqual(9, LiShuwenShredModifier.Of(enemy).Stacks, "Q with Red #2 must deal 3 damage ticks (+3 shred stacks)");
            Assert.IsTrue(q.RecastOpen);

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            Assert.AreEqual(12, LiShuwenShredModifier.Of(enemy).Stacks, "Q2 with Red #2 must deal 3 damage ticks (+3 shred stacks)");

            // Snapshot round-trip preserves enhanced 1.5 stat / 0.5% MR shred cleanly.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mEnemy = mirror.GetUnit(enemy.Id);
            Assert.AreEqual(12, LiShuwenShredModifier.Of(mEnemy).Stacks);
            Assert.AreEqual(enemy.Agility, mEnemy.Agility, 1e-3f);
            Assert.AreEqual(enemy.MagicResistance, mEnemy.MagicResistance, 1e-4f);

            // Resetting talents hides and cancels active F.
            f.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);
            Assert.IsTrue(sim.ResetTalents(li));
            Assert.AreEqual(LiShuwenFStage.None, f.Stage);
            Assert.IsFalse(sim.IsSlotVisible(li, 4));
        }

        [Test]
        public void YellowTalent_PhantomAssault_PointCastThrowsSunglasses_HitStartsRSequence_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            var enemy = sim.Spawn(1, new Vector2(650f, 0f), 20000f, 300f, Loadouts.Zenitsu);

            // 1. Without PhantomAssault: non-targeted R cast is rejected; RangeHint stays CastRange.
            Assert.IsFalse(r.AllowsPointTarget(li));
            Assert.AreEqual(r.CastRange, r.RangeHintFor(li), 1e-3f);
            Assert.IsFalse(sim.Apply(li, Order.Cast(3, new Vector2(800f, 0f))),
                "Without PhantomAssault, R must reject non-targeted point casts");

            // 2. Unlock PhantomAssault: point cast starts immediately in place (no chase) and launches sunglasses projectile.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));
            Assert.IsTrue(r.AllowsPointTarget(li));
            Assert.AreEqual(r.GlassesRange, r.RangeHintFor(li), 1e-3f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(3, new Vector2(800f, 0f))));
            Assert.IsFalse(li.HasPendingCast, "Point-cast R must not chase into melee CastRange");
            Assert.AreSame(r, li.Casting);
            Assert.IsTrue(r.IsCastingGlassesThrow(li));

            // Step through castpoint until projectile launches.
            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.05f) && r.ActiveProjectileId < 0; i++) sim.Step();
            Assert.GreaterOrEqual(r.ActiveProjectileId, 0, "Point-cast R must launch sunglasses projectile");
            Assert.AreEqual(1, r.GlassesThrowSeq);
            Assert.Greater(r.CooldownRemaining, 0f);
            Assert.IsFalse(r.Active, "R strike sequence must not begin until sunglasses hit an enemy");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(r.ActiveProjectileId, sim.Projectiles[0].Id);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level, "PhantomAssault sunglasses projectile must launch at LVL 1");

            // Snapshot round-trip mid-flight preserves ActiveProjectileId, GlassesThrowSeq, and live projectile.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mLi = mirror.GetUnit(li.Id);
            var mR = LiShuwenR.Of(mLi);
            Assert.AreEqual(r.ActiveProjectileId, mR.ActiveProjectileId);
            Assert.AreEqual(r.GlassesThrowSeq, mR.GlassesThrowSeq);
            Assert.AreEqual(1, mirror.Projectiles.Count);
            Assert.AreEqual(r.ActiveProjectileId, mirror.Projectiles[0].Id);

            // 3. Projectile hits enemy at (650, 0) -> teleports behind enemy and runs all 6 R strikes with disorient & IsDirectOnly.
            float hpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(0.6f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active, "Sunglasses hit must start R strike sequence");
            Assert.AreEqual(-1, r.ActiveProjectileId, "ActiveProjectileId must clear on hit");
            Assert.AreEqual(enemy.Id, r.TargetId);
            Assert.IsTrue(li.IsDirectOnly, "Talented R started via sunglasses hit must still grant IsDirectOnly");
            Assert.Greater(li.Position.X, enemy.Position.X, "Phase 1 must teleport behind the hit enemy along flight direction");

            int hitsBeforeFinish = r.HitSeq;
            for (int i = 0; i < TestTime.Ticks(2.2f) && r.Active; i++) sim.Step();
            Assert.IsFalse(r.Active);
            Assert.AreEqual(r.StrikesPerPhase * 2, r.HitSeq - hitsBeforeFinish + 0, "All 6 R strikes must land after sunglasses hit");
            Assert.Less(enemy.Health, hpBefore);
            var vis = LiShuwenRVisionModifier.Of(enemy);
            Assert.IsNotNull(vis, "R strikes triggered by sunglasses hit must apply stacking personal vision blind");
            Assert.AreEqual(r.StrikesPerPhase * 2, vis.Stacks);
            Assert.AreEqual(0f, sim.GetUnitVision(enemy).Radius, 1e-3f);
            Assert.IsNull(LiShuwenDisorientModifier.Of(enemy), "R strikes must NOT apply camera disorientation");

            // 4. Missing with sunglasses spends cooldown and ends cleanly without entering Active.
            r.CooldownRemaining = 0f;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(650f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(3, new Vector2(0f, 900f))));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + r.GlassesRange / r.GlassesSpeed + 0.25f); i++) sim.Step();
            Assert.IsFalse(r.Active, "Missed sunglasses must not start R sequence");
            Assert.AreEqual(-1, r.ActiveProjectileId);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.Greater(r.CooldownRemaining, 0f);

            // 5. LVL 1 defenses block and parry the LVL 1 sunglasses projectile cleanly without starting R or reflecting onto Li Shuwen.
            r.CooldownRemaining = 0f;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(400f, 0f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 2.0f, angle: 180f, ParryKind.None);
            Assert.IsTrue(sim.Apply(li, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.6f); i++) sim.Step();
            Assert.IsFalse(r.Active, "LVL 1 defense must block LVL 1 sunglasses projectile without triggering R");
            Assert.AreEqual(-1, r.ActiveProjectileId);
            Assert.AreEqual(0, sim.Projectiles.Count);

            r.CooldownRemaining = 0f;
            enemy.modifiers.RemoveAll(m => m is DefenseModifier);
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 2.0f, angle: 180f, ParryKind.ReflectProjectiles);
            Assert.IsTrue(sim.Apply(li, Order.Cast(3, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.6f); i++) sim.Step();
            Assert.IsFalse(r.Active, "Parried LVL 1 sunglasses must be destroyed without triggering R");
            Assert.AreEqual(-1, r.ActiveProjectileId);
            Assert.AreEqual(0, sim.Projectiles.Count);

            // 6. Unit-targeted Order.CastOn still works normally (chases when out of range, direct cast when in range).
            r.CooldownRemaining = 0f;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.IsTrue(li.HasPendingCast, "Unit-targeted R out of melee CastRange must still chase");
            Assert.IsNull(li.Casting);

            li.ClearPendingCast();
            li.MoveTarget = null;
            enemy.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.AreSame(r, li.Casting);
            Assert.IsFalse(r.IsCastingGlassesThrow(li), "Unit-targeted R cast must not be flagged as glasses throw");
        }
    }
}
