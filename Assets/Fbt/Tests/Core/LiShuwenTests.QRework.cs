using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class LiShuwenTests
    {
        [Test]
        public void Q_WithoutGhostLunge_DoesNotStun_WallSlamsLikeWE_AndQ2AlwaysStuns()
        {
            // 24x12 grid with vertical building wall at col 10..11 (x = 640..768u).
            int gw = 24, gh = 12;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 0; r < gh; r++)
            for (int c = 0; c < gw; c++)
            {
                int idx = r * gw + c;
                flags[idx] = (c == 10 || c == 11) ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);

            // 1. Open space without GhostLunge: Q knocks back without stunning, while Q2 still stuns.
            var openSim = new Simulation();
            var liOpen = SpawnLiShuwen(openSim, 0, 0f, 0f);
            var qOpen = LiShuwenQ.Of(liOpen);
            var enOpen = openSim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);

            Assert.IsFalse(LiShuwenTalents.HasGhostLunge(liOpen));
            Assert.IsTrue(openSim.Apply(liOpen, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(qOpen.CastTime + 0.5f) && (liOpen.Casting != null || liOpen.Dash != null); i++)
                openSim.Step();

            Assert.IsTrue(qOpen.RecastOpen);
            Assert.IsNotNull(enOpen.Knockback);
            Assert.IsFalse(enOpen.IsStunned, "Base Q without GhostLunge must not stun on hit");

            // Q2 without GhostLunge still stuns unconditionally.
            Assert.IsTrue(openSim.Apply(liOpen, Order.Cast(0, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) openSim.Step();
            Assert.IsTrue(enOpen.IsStunned, "Q2 must always stun even without GhostLunge");

            // 2. Wall slam without GhostLunge: Q knockback stops at wall, emits wall cue, stuns, and deals bonus damage.
            var sim = new Simulation { Nav = nav };
            var li = SpawnLiShuwen(sim, 0, 200f, 384f);
            var q = LiShuwenQ.Of(li);
            var enemy = sim.Spawn(1, new Vector2(460f, 384f), 10000f, 300f, Loadouts.Proto);
            float startHp = enemy.Health;

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(600f, 384f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 0.4f) && (li.Casting != null || li.Dash != null); i++)
                sim.Step();

            Assert.IsFalse(enemy.IsStunned, "Before reaching wall, untalented Q hit must not stun");
            Assert.IsNotNull(enemy.Knockback);

            bool wallCue = false;
            for (int i = 0; i < TestTime.Ticks(0.8f) && enemy.Knockback != null; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                    if (ev.Kind == SimEventKind.AbilityCue && ev.AbilityIndex == 0
                        && LiShuwenQ.TryDecodeWallHitCue(ev.SecondaryId, out int wid) && wid == enemy.Id)
                        wallCue = true;
            }
            Assert.IsNull(enemy.Knockback);
            Assert.Less(enemy.Position.X, 640f, "Q knockback must stop at the wall");
            Assert.IsTrue(wallCue, "Q wall-slam must emit wall-hit cue");
            Assert.IsTrue(enemy.IsStunned, "Q wall-slam must stun target");
            float expectedTotal = ExpectedShreddedStrDamage(li, enemy.BaseMagicResistance, q.MaxDamageMultiplier, q.WallDamageMultiplier);
            Assert.AreEqual(expectedTotal, startHp - enemy.Health, 1.5f);
        }

        [Test]
        public void Q_WithHarmony_GrantsDirectOnlyAoEProtectionDuringChargeAndDash()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var q = LiShuwenQ.Of(li);
            var enemy = SpawnLiShuwen(sim, 1, 0f, 300f);

            // Without Harmony: Q does NOT grant IsDirectOnly.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            sim.Step();
            Assert.IsFalse(li.IsDirectOnly, "Base Q without Harmony must not grant AoE protection");
            sim.CancelCast(li, startCooldown: false);
            q.CooldownRemaining = 0f;

            // Unlock Red #2 (GrandmasterFlow / Harmony).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            sim.Step();
            Assert.AreSame(q, li.Casting);
            Assert.IsTrue(li.IsDirectOnly, "Harmony Q must grant IsDirectOnly AoE protection during charge");

            // Non-targeted AoE damage & linear projectile pass off Harmony Q; direct unit-targeted damage still lands.
            float hp = li.Health;
            Assert.AreEqual(0f, sim.ApplyMagicalDamage(enemy, li, 120f, isDirect: false), 1e-4f);
            Assert.AreEqual(hp, li.Health, 1e-4f);
            var linear = sim.LaunchProjectile(enemy, null, new Vector2(0f, -1f), 2000f, 700f, 0.5f, ProjectileParams.Linear(radius: 100f, level: 1));
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            Assert.AreEqual(hp, li.Health, 1e-4f, "Non-targeted linear projectile must not hit Harmony Q during charge");
            Assert.AreEqual(ProjectileEnd.Distance, linear.PendingEnd ?? ProjectileEnd.Distance);

            // Snapshot round-trip preserves IsDirectOnly during charge.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            Assert.IsTrue(mirror.GetUnit(li.Id).IsDirectOnly);

            // Release early into dash -> IsDirectOnly stays active during Q dash and clears when dash ends.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.IsNotNull(li.Dash);
            Assert.IsTrue(li.IsDirectOnly, "Harmony Q must keep IsDirectOnly during Q dash");
            Assert.AreEqual(0f, sim.ApplyMagicalDamage(enemy, li, 120f, isDirect: false), 1e-4f);
            Assert.Greater(sim.ApplyMagicalDamage(enemy, li, 100f, isDirect: true), 0f, "Direct unit-targeted spell must still hit Harmony Q");

            for (int i = 0; i < TestTime.Ticks(0.6f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.IsFalse(li.IsDirectOnly, "IsDirectOnly must end once Harmony Q dash finishes");
        }

        [Test]
        public void Q2_WithDestruction_TeleportsBehindEnemyBackForBackstab_AndInstantlyCancelsQweKnockback()
        {
            // 1. Red #1 (LethalShadow / Destruction): Q2 teleports behind enemy's facing (-Facing), not +qDir, dealing 2x Pure backstab.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var q = LiShuwenQ.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            enemy.BaseMagicResistance = 0.40f;

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));

            // Dash Q East (+X) into enemy, opening Q2.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.2f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            Assert.IsNotNull(enemy.Knockback, "Q hit must start knockback on enemy");

            // Cast Q2 immediately while enemy is still mid-knockback from Q -> Q2 cancels enemy knockback ON THAT EXACT TICK!
            Vector2 enemyPosAtQ2 = enemy.Position;
            Simulation.Face(enemy, Vector2.UnitY, instant: true); // enemy faces North (+Y), so their back is South (-Y)
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, Vector2.Zero)));
            Assert.IsNull(enemy.Knockback, "Q2 must immediately cancel active Q knockback on cast");

            // Step through Q2 backdash -> enemy stays frozen at enemyPosAtQ2, then Li teleports South (-Y, behind enemy's back) & backstabs for 2x Pure!
            float hpBeforeQ2 = enemy.Health;
            float strBeforeQ2 = li.Strength;
            float ampBeforeQ2 = enemy.IncomingDamageMultiplier;
            for (int i = 0; i < TestTime.Ticks(0.25f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.AreEqual(enemyPosAtQ2.X, enemy.Position.X, 1e-2f, "Cancelled Q knockback must not move enemy further");
            Assert.Less(li.Position.Y, enemy.Position.Y - 70f, "Destruction Q2 must teleport behind enemy's back (-Y), not +qDir (+X)");
            Assert.AreEqual(enemy.Position.X, li.Position.X, 25f);
            Assert.Greater(li.Facing.Y, 0.95f, "Li Shuwen must face North (+Y) into the enemy's back");
            Assert.AreEqual(2f * strBeforeQ2 * q2.DamageMultiplier * ampBeforeQ2, hpBeforeQ2 - enemy.Health, 1.0f,
                "Destruction Q2 arrival behind enemy's back must deal exact 2x Pure backstab damage (with Destruction shred amp) from Strength");
            Assert.IsTrue(enemy.IsStunned);

            // 2. Q2 also immediately cancels active W and E knockbacks, while leaving non-QWE knockbacks untouched.
            var sim2 = new Simulation();
            var li2 = SpawnLiShuwen(sim2, 0, 0f, 0f);
            var qA = LiShuwenQ.Of(li2);
            var wA = LiShuwenW.Of(li2);
            var eA = LiShuwenE.Of(li2);
            var en2 = sim2.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);

            // Open Q2, then apply W knockback and verify Q2 immediately cancels it.
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim2.Step();
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li2.Dash != null; i++) sim2.Step();
            Assert.IsTrue(qA.RecastOpen);
            en2.Knockback = null;
            sim2.ApplyKnockback(en2, li2, Vector2.UnitX, 350f, 0.30f, source: wA);
            Assert.IsNotNull(en2.Knockback);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, Vector2.Zero)));
            Assert.IsNull(en2.Knockback, "Q2 must immediately cancel active W knockback");

            // Reset cooldown, open Q2 again, apply E knockback and verify Q2 immediately cancels it.
            for (int i = 0; i < TestTime.Ticks(qA.Cooldown + 0.5f); i++) sim2.Step();
            li2.Position = Vector2.Zero;
            en2.Position = new Vector2(300f, 0f);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim2.Step();
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li2.Dash != null; i++) sim2.Step();
            Assert.IsTrue(qA.RecastOpen);
            en2.Knockback = null;
            sim2.ApplyKnockback(en2, li2, Vector2.UnitX, 350f, 0.30f, source: eA);
            Assert.IsNotNull(en2.Knockback);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, Vector2.Zero)));
            Assert.IsNull(en2.Knockback, "Q2 must immediately cancel active E knockback");

            // Non-QWE knockback (e.g. external knockback) is NOT cancelled by Q2.
            for (int i = 0; i < TestTime.Ticks(qA.Cooldown + 0.5f); i++) sim2.Step();
            li2.Position = Vector2.Zero;
            en2.Position = new Vector2(300f, 0f);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim2.Step();
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li2.Dash != null; i++) sim2.Step();
            Assert.IsTrue(qA.RecastOpen);
            en2.Knockback = null;
            sim2.ApplyKnockback(en2, li2, Vector2.UnitX, 350f, 0.30f, source: LiShuwenT.Of(li2));
            Assert.IsNotNull(en2.Knockback);
            Assert.IsTrue(sim2.Apply(li2, Order.Cast(0, Vector2.Zero)));
            Assert.IsNotNull(en2.Knockback, "Q2 must not cancel non-Q/W/E knockback");
        }

        [Test]
        public void HarmonyShadowWalk_StartsFromMeditation_PacesTargetBehindBack_RegensAndPreservesSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var q = LiShuwenQ.Of(li);
            var enemy = SpawnLiShuwen(sim, 1, 2200f, 0f);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.PigBrick));
            int brickSlot = enemy.FindItemSlot(ItemId.PigBrick);
            Assert.GreaterOrEqual(brickSlot, 0);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            // Stand still unseen to enter Meditation -> ambient 450u range hint becomes active; build ~60 Harmony beforehand so 100-Harmony stealth activates within the 5s Shadow-Walk cap.
            Assert.AreEqual(450f, d.ShadowStartRange, 1e-3f);
            Assert.AreEqual(5.0f, d.ShadowMaxDuration, 1e-3f);
            Assert.AreEqual(450f, d.RangeHintFor(li), 1e-3f);
            Assert.AreEqual(0f, d.AmbientRangeHintFor(li), 1e-3f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 6.0f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            Assert.AreEqual(450f, d.AmbientRangeHintFor(li), 1e-3f, "Meditating with GrandmasterFlow must expose 450u ambient range ring");

            // Auto-attack click on enemy hero within 450u (at 420u) while meditating IMMEDIATELY teleports behind enemy's back.
            li.Health = li.MaxHealth - 600f;
            q.CooldownRemaining = 6f;
            enemy.Position = new Vector2(420f, 0f);
            float hpBefore = li.Health;
            float harmonyBefore = d.Harmony;
            float qCdBefore = q.CooldownRemaining;
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(d.IsShadowWalking);
            Assert.AreEqual(0f, d.AmbientRangeHintFor(li), 1e-3f, "Ambient range ring clears once Shadow-Walk begins");
            Assert.AreEqual(enemy.Id, d.ShadowTargetId);
            Assert.AreEqual(0f, li.AttackSwingRemaining, 1e-4f);
            Assert.AreEqual(sim.Tick, li.LastTeleportTick, "Entering Shadow-Walk must snap-teleport behind enemy immediately");
            Assert.AreEqual(enemy.Position.X - 108f, li.Position.X, 2f, "Must immediately teleport 108u behind enemy's +X facing");
            Assert.AreEqual(enemy.Position.Y, li.Position.Y, 2f);
            Assert.Greater(li.Facing.X, 0.99f, "Must immediately match enemy's forward facing on arrival");

            sim.Step();
            Assert.IsFalse(li.IsInvisible, "Shadow-Walk uses camouflage, not invisibility");
            Assert.IsTrue(li.IsCamouflaged, "Shadow-Walk must enable Chameleon camouflage");
            Assert.IsTrue(sim.IsVisibleToTeam(li, enemy.Team), "Camouflaged Li Shuwen stays physically visible to enemies");
            Assert.IsFalse(li.HasUnitCollision, "Shadow-Walk must disable unit-to-unit body blocking");
            Assert.IsFalse(d.IsMeditating, "Meditation aura pauses while Shadow-Walking");

            // Remain calmly behind stationary enemy while Meditation regen ticks.
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.IsTrue(d.IsShadowWalking);
            Assert.Less(li.Position.X, enemy.Position.X - 80f, "Must position behind enemy back (-X)");
            Assert.Greater(li.Position.X, enemy.Position.X - 140f, "Must settle close behind enemy back");
            Assert.AreEqual(enemy.Position.Y, li.Position.Y, 25f);
            Assert.Greater(li.Facing.X, 0.90f, "Must match stationary enemy's forward facing");

            // Meditation HP regen, Harmony gain, and Red #2 CD acceleration continue while Shadow-Walking.
            Assert.Greater(li.Health, hpBefore + 40f);
            Assert.Greater(d.Harmony, harmonyBefore + 8f);
            Assert.Less(q.CooldownRemaining, qCdBefore - 1.3f, "Red #2 meditation CD reduction must keep ticking during Shadow-Walk");

            // Snapshot round-trip preserves shadow-walk and camouflage state without invisibility.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mLi = mirror.GetUnit(li.Id);
            var mD = LiShuwenD.Of(mLi);
            Assert.IsTrue(mD.IsShadowWalking);
            Assert.AreEqual(enemy.Id, mD.ShadowTargetId);
            Assert.IsTrue(mLi.IsCamouflaged);
            Assert.IsFalse(mLi.IsInvisible);
            Assert.IsTrue(mirror.IsVisibleToTeam(mLi, enemy.Team));
            Assert.IsFalse(mLi.HasUnitCollision);

            // Walk enemy East and verify Li Shuwen paces right behind them at matching speed.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(1400f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.5f); i++) sim.Step();
            Assert.IsTrue(d.IsShadowWalking);
            Assert.Greater(enemy.Position.X, 650f);
            float behindDelta = enemy.Position.X - li.Position.X;
            Assert.Greater(behindDelta, 75f, "Must stay behind walking enemy's back");
            Assert.Less(behindDelta, 165f, "Must keep pace with walking enemy");
            Assert.AreEqual(enemy.Position.Y, li.Position.Y, 30f);

            // When enemy stops, Li Shuwen settles behind them and stops moving too.
            Assert.IsTrue(sim.Apply(enemy, Order.Stop()));
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            var settledPos = li.Position;
            for (int i = 0; i < TestTime.Ticks(0.3f); i++) sim.Step();
            Assert.Less(Vector2.Distance(settledPos, li.Position), 2f, "Must stop calmly when target stops");
            Assert.Greater(li.Facing.X, 0.95f);

            // Enemies cannot click/target camouflaged Li Shuwen (AttackUnit, AttackMove, CastOn, PigBrick).
            sim.Apply(enemy, Order.AttackUnit(li.Id, li.Position));
            Assert.AreEqual(0f, enemy.AttackSwingRemaining, 1e-4f, "AttackUnit must not swing at camouflaged Li Shuwen");
            Assert.Less(enemy.AttackWardId, 0, "AttackUnit must not lock onto camouflaged Li Shuwen");
            sim.Step();
            Assert.AreEqual(0f, enemy.AttackSwingRemaining, 1e-4f);
            Assert.Less(enemy.AttackWardId, 0);
            Assert.IsTrue(sim.Apply(enemy, Order.Stop()));

            sim.Apply(enemy, Order.AttackMove(li.Position));
            Assert.AreEqual(0f, enemy.AttackSwingRemaining, 1e-4f, "AttackMove must not swing at camouflaged Li Shuwen");
            Assert.Less(enemy.AttackWardId, 0, "AttackMove must not acquire camouflaged Li Shuwen");
            sim.Step();
            Assert.AreEqual(0f, enemy.AttackSwingRemaining, 1e-4f);
            Assert.Less(enemy.AttackWardId, 0);
            Assert.IsTrue(sim.Apply(enemy, Order.Stop()));

            Assert.IsFalse(sim.Apply(enemy, Order.CastOn(3, li.Id, li.Position)),
                "Unit-targeted abilities (LiShuwenR) must reject camouflaged Li Shuwen");
            Assert.IsFalse(sim.UseItem(enemy, brickSlot, li.Position, li.Id),
                "Unit-targeted items (PigBrick) must reject camouflaged Li Shuwen");

            // Without True Sight, camouflaged Li Shuwen is protected from non-targeted AoE and linear skillshots.
            Assert.IsTrue(sim.IsCamouflagedFrom(li, enemy.Team));
            Assert.IsTrue(sim.IsDirectOnlyFrom(li, enemy.Team));
            float hpBeforeAoe = li.Health;
            float aoeDealt = sim.ApplyMagicalDamage(enemy, li, 80f, isDirect: false);
            Assert.AreEqual(0f, aoeDealt, 1e-4f, "Without True Sight, Shadow-Walk must protect Li Shuwen from non-targeted AoE");
            Assert.AreEqual(hpBeforeAoe, li.Health, 1e-3f);
            Assert.IsTrue(d.IsShadowWalking, "Avoided AoE must not cancel Shadow-Walk");

            var linear = sim.LaunchProjectile(enemy, null, new Vector2(0f, -1f), 2000f, 500f, 0.5f,
                ProjectileParams.Linear(radius: 100f, level: 1, destroyOnHit: true),
                origin: li.Position + new Vector2(0f, 220f));
            for (int i = 0; i < TestTime.Ticks(0.3f) && linear.PendingEnd == null; i++) sim.Step();
            Assert.AreEqual(ProjectileEnd.Distance, linear.PendingEnd ?? ProjectileEnd.Distance,
                "Without True Sight, linear skillshot must pass through camouflaged Li Shuwen");
            Assert.IsFalse(linear.hitTimes.ContainsKey(li.Id));

            // Staying in Shadow-Walk fills Harmony to 100 and activates HarmonyStealthActive within the 5s cap,
            // while keeping Li Shuwen camouflaged (physically visible, NOT invisible) until Shadow-Walk auto-detaches at 5s.
            for (int i = 0; i < TestTime.Ticks(1.2f) && !d.HarmonyStealthActive; i++) sim.Step();
            Assert.IsTrue(d.HarmonyStealthActive, "Shadow-Walk Harmony gain must still activate 100-Harmony stealth");
            Assert.IsTrue(d.IsShadowWalking);
            Assert.Greater(d.ShadowDurationRemaining, 0.1f);
            Assert.IsTrue(li.IsCamouflaged);
            Assert.IsFalse(li.IsInvisible, "Even with HarmonyStealthActive, Shadow-Walk must stay non-invisible");
            Assert.IsTrue(sim.IsVisibleToTeam(li, enemy.Team), "100-Harmony Shadow-Walk stays physically visible to enemies");

            var mirrorFull = new Simulation(isAuthority: false);
            RoundTrip(sim, mirrorFull);
            var mLiFull = mirrorFull.GetUnit(li.Id);
            var mDFull = LiShuwenD.Of(mLiFull);
            Assert.IsTrue(mDFull.HarmonyStealthActive);
            Assert.AreEqual(d.ShadowDurationRemaining, mDFull.ShadowDurationRemaining, 1e-4f);
            Assert.IsTrue(mLiFull.IsCamouflaged);
            Assert.IsFalse(mLiFull.IsInvisible);
            Assert.IsFalse(mLiFull.HasUnitCollision);

            // Letting the 5s Shadow-Walk timer expire auto-detaches cleanly, drops camouflage, and restores true 100-Harmony invisibility.
            for (int i = 0; i < TestTime.Ticks(1.6f) && d.IsShadowWalking; i++) sim.Step();
            Assert.IsFalse(d.IsShadowWalking, "Shadow-Walk must auto-detach after 5.0s");
            Assert.AreEqual(0f, d.ShadowDurationRemaining, 1e-4f);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);
            Assert.IsTrue(d.HarmonyStealthActive);
            Assert.IsTrue(li.IsInvisible, "Auto-detaching Shadow-Walk with HarmonyStealthActive must restore IsInvisible");
            Assert.IsFalse(sim.IsVisibleToTeam(li, enemy.Team), "Restored 100-Harmony invisibility hides Li Shuwen from enemies");
        }

        [Test]
        public void HarmonyShadowWalk_GatingAndCleanCancellation()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var enemy = sim.Spawn(1, new Vector2(240f, 0f), 5000f, 320f, Loadouts.Proto);

            // 1. Without GrandmasterFlow, attacking enemy from Meditation does NOT start Shadow-Walk.
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            enemy.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // Unlock GrandmasterFlow (Red #2).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            // 2. While NOT meditating, attacking enemy does NOT start Shadow-Walk.
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(-20f, 0f))));
            sim.Step();
            Assert.IsFalse(d.IsMeditating);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // 3. Clicking an enemy ward from Meditation does NOT start Shadow-Walk.
            var ward = sim.Spawn(enemy.Team, new Vector2(2200f, 0f), 2f, 0f, Loadouts.WardObserver);
            ward.Kind = UnitKind.Ward;
            ward.OwnerUnitId = enemy.Id;
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            ward.Position = new Vector2(120f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(ward.Id, ward.Position)));
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // 3b. Clicking an enemy hero OUTSIDE 450u range from Meditation does NOT start Shadow-Walk.
            ward.Position = new Vector2(2200f, 0f);
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            enemy.Position = new Vector2(520f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsFalse(d.IsShadowWalking, "Shadow-Walk must require target within 450u");
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // Helper to re-enter Shadow-Walk cleanly.
            void EnterShadow()
            {
                d.ShadowCooldownRemaining = 0f;
                li.Position = Vector2.Zero;
                enemy.Position = new Vector2(2200f, 0f);
                ward.Position = new Vector2(2200f, 0f);
                sim.Apply(li, Order.Stop());
                sim.Apply(enemy, Order.Stop());
                for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
                Assert.IsTrue(d.IsMeditating);
                enemy.Position = new Vector2(240f, 0f);
                Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
                sim.Step();
                Assert.IsTrue(d.IsShadowWalking);
                Assert.AreEqual(d.ShadowCooldown, d.ShadowCooldownRemaining, 0.1f, "Starting Shadow-Walk must trigger 15 s cooldown");
                Assert.IsTrue(li.IsCamouflaged);
                Assert.IsFalse(li.IsInvisible);
                Assert.IsFalse(li.HasUnitCollision);
                Assert.IsTrue(sim.IsVisibleToTeam(li, enemy.Team));
            }

            // 4. Move cancels Shadow-Walk.
            EnterShadow();
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(-200f, 0f))));
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);

            // 5. Stop cancels Shadow-Walk and restores targetability when HarmonyStealthActive is false.
            EnterShadow();
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsFalse(li.IsInvisible);
            Assert.IsTrue(li.HasUnitCollision);
            Assert.IsTrue(sim.Apply(enemy, Order.AttackUnit(li.Id, li.Position)));
            Assert.AreEqual(li.Id, enemy.AttackWardId, "Once camouflage ends without Harmony stealth, enemy can target Li Shuwen again");
            Assert.IsTrue(sim.Apply(enemy, Order.Stop()));

            // 6. Casting any ability cancels Shadow-Walk.
            EnterShadow();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(500f, 0f))));
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);
            sim.CancelCast(li, startCooldown: false);
            LiShuwenQ.Of(li).CooldownRemaining = 0f;

            // 7. Stun cancels Shadow-Walk.
            EnterShadow();
            sim.ApplyModifier<StunModifier>(li, enemy, 0.5f);
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();

            // 8. Target escaping beyond break range cancels Shadow-Walk.
            EnterShadow();
            enemy.Position = new Vector2(2200f, 0f);
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);
        }

        [Test]
        public void HarmonyShadowWalk_AoEProtection_TrueSightReveal_AndDamageBreak()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var ikki = sim.Spawn(1, new Vector2(240f, 0f), 5000f, 320f, Loadouts.Ikki);
            Simulation.Face(ikki, Vector2.UnitX, instant: true);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardSentry));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            int sentrySlot = ikki.FindItemSlot(ItemId.WardSentry);
            int brickSlot = ikki.FindItemSlot(ItemId.PigBrick);

            ikki.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            ikki.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(ikki.Id, ikki.Position)));
            sim.Step();
            Assert.IsTrue(d.IsShadowWalking);
            Assert.IsTrue(li.IsCamouflaged);

            // 1. Without True Sight: third enemy's Ikki Q (AoE wave) and non-targeted E dash both miss camouflaged Li Shuwen.
            Assert.IsTrue(sim.IsCamouflagedFrom(li, ikki.Team));
            Assert.IsTrue(sim.IsDirectOnlyFrom(li, ikki.Team));
            float hpBefore = li.Health;
            Assert.AreEqual(0f, sim.ApplyMagicalDamage(ikki, li, 100f, isDirect: false), 1e-4f);

            var thirdIkki = sim.Spawn(1, li.Position + new Vector2(0f, 180f), 5000f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(thirdIkki, Order.Cast(0, li.Position)));
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.AreEqual(hpBefore, li.Health, 1e-2f, "Ikki Q AoE wave must not damage camouflaged Li Shuwen without True Sight");

            var thirdLi = SpawnLiShuwen(sim, 1, li.Position.X, li.Position.Y + 220f);
            var thirdE = LiShuwenE.Of(thirdLi);
            Assert.IsTrue(sim.Apply(thirdLi, Order.Cast(2, li.Position)));
            for (int i = 0; i < TestTime.Ticks(0.55f); i++) sim.Step();
            Assert.AreEqual(0, thirdE.HitSeq, "Non-targeted dash must pass through camouflaged Li Shuwen without True Sight");
            Assert.IsTrue(d.IsShadowWalking);
            Assert.IsTrue(li.IsCamouflaged);

            // 2. Enemy places WardSentry -> True Sight exposes Li Shuwen: clickable/targetable AND AoE-vulnerable!
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.UseItem(ikki, sentrySlot, ikki.Position + Vector2.UnitX * 60f));
            sim.Step();
            Assert.IsTrue(sim.HasTrueSight(li, ikki.Team), "Enemy Sentry Ward must grant True Sight on camouflaged Li Shuwen");
            Assert.IsFalse(sim.IsCamouflagedFrom(li, ikki.Team), "True Sight must clear IsCamouflagedFrom for enemies");
            Assert.IsFalse(sim.IsDirectOnlyFrom(li, ikki.Team), "True Sight must remove Shadow-Walk AoE protection");

            Assert.IsTrue(sim.Apply(ikki, Order.AttackUnit(li.Id, li.Position)));
            Assert.AreEqual(li.Id, ikki.AttackWardId, "Enemy under True Sight must be able to target camouflaged Li Shuwen");
            Assert.IsTrue(sim.Apply(ikki, Order.Stop()));

            // Under True Sight, non-targeted AoE hits Li Shuwen and immediately breaks Shadow-Walk!
            float hpBeforeTrueSightAoe = li.Health;
            float trueSightAoe = sim.ApplyMagicalDamage(ikki, li, 80f, isDirect: false);
            Assert.Greater(trueSightAoe, 0f, "True Sight must allow enemy AoE to hit camouflaged Li Shuwen");
            Assert.Less(li.Health, hpBeforeTrueSightAoe);
            Assert.IsFalse(d.IsShadowWalking, "Taking damage must immediately break Shadow-Walk");
            Assert.IsFalse(li.IsCamouflaged, "Breaking Shadow-Walk on damage must drop camouflage immediately");
            Assert.IsTrue(li.HasUnitCollision);

            // 3. Re-enter Shadow-Walk away from the Sentry Ward -> unit-targeted PigBrick under True Sight hits and breaks Shadow-Walk!
            d.ShadowCooldownRemaining = 0f;
            li.Position = new Vector2(-2400f, 0f);
            ikki.Position = new Vector2(0f, 0f);
            Simulation.Face(ikki, Vector2.UnitX, instant: true);
            Assert.IsFalse(sim.HasTrueSight(li, ikki.Team));
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            ikki.Position = new Vector2(-2160f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(ikki.Id, ikki.Position)));
            sim.Step();
            Assert.IsTrue(d.IsShadowWalking);
            Assert.IsTrue(li.IsCamouflaged);

            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardSentry));
            int sentrySlot2 = ikki.FindItemSlot(ItemId.WardSentry);
            Assert.IsTrue(sim.UseItem(ikki, sentrySlot2, ikki.Position + Vector2.UnitX * 60f));
            sim.Step();
            Assert.IsTrue(sim.HasTrueSight(li, ikki.Team));
            float hpBeforeBrick = li.Health;
            Assert.IsTrue(sim.UseItem(ikki, brickSlot, li.Position, li.Id),
                "Unit-targeted item (PigBrick) must accept camouflaged Li Shuwen under True Sight");
            for (int i = 0; i < TestTime.Ticks(1.0f) && d.IsShadowWalking; i++) sim.Step();
            Assert.Less(li.Health, hpBeforeBrick, "PigBrick must land and deal damage under True Sight");
            Assert.IsFalse(d.IsShadowWalking, "Landing damage from PigBrick must break Shadow-Walk");
            Assert.IsFalse(li.IsCamouflaged);
        }

        [Test]
        public void PhantomAssault_RStrikes_Stack30PercentPersonalVisionBlindDownToZero_WithNoCameraDisorient()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var r = LiShuwenR.Of(li);
            var victim = SpawnLiShuwen(sim, 1, 120f, 0f);
            victim.MaxHealth = victim.Health = 20000f;
            float baseVision = sim.GetUnitVision(victim).Radius;
            Assert.Greater(baseVision, 1000f);
            Assert.AreEqual(30f, r.VisionReductionPercentPerHit, 1e-4f);
            Assert.AreEqual(2.0f, r.VisionReductionDuration, 1e-4f);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));

            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, victim.Id, victim.Position)));
            var observedRadii = new List<float>();
            int seenStacks = 0;
            for (int i = 0; i < TestTime.Ticks(2.5f) && (li.Casting != null || r.Active || seenStacks < 6); i++)
            {
                sim.Step();
                Assert.IsNull(LiShuwenDisorientModifier.Of(victim), "Talented R must NOT apply camera flip / disorient");
                var visMod = LiShuwenRVisionModifier.Of(victim);
                if (visMod != null && visMod.Stacks > seenStacks)
                {
                    seenStacks = visMod.Stacks;
                    observedRadii.Add(sim.GetUnitVision(victim).Radius);
                }
            }
            Assert.AreEqual(6, seenStacks);
            Assert.AreEqual(baseVision * 0.70f, observedRadii[0], 1e-1f, "Hit 1 must cut personal vision by 30%");
            Assert.AreEqual(baseVision * 0.40f, observedRadii[1], 1e-1f, "Hit 2 must cut personal vision by 60%");
            Assert.AreEqual(baseVision * 0.10f, observedRadii[2], 1e-1f, "Hit 3 must cut personal vision by 90%");
            Assert.AreEqual(0f, observedRadii[3], 1e-3f, "Hit 4 must reduce personal vision all the way to 0");
            Assert.AreEqual(0f, observedRadii[5], 1e-3f, "Hit 6 must keep personal vision at 0");
        }

        [Test]
        public void PassiveD_TriggersOnlyFromLiShuwenSkills_NotAutoAttacksItemsOrMaster()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var master = sim.SpawnMaster(li, Loadouts.Shiro);
            var barrage = ShiroSwordBarrage.Of(master);
            int fSlot = -1;
            for (int i = 0; i < master.Abilities.Count; i++)
                if (master.Abilities[i] == barrage) fSlot = i;
            Assert.GreaterOrEqual(fSlot, 0);

            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.TryAddItem(li, ItemId.PigBrick));
            int brickSlot = li.FindItemSlot(ItemId.PigBrick);

            // Build some Harmony via Meditation while unseen, then bring enemy into melee range.
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 2.0f); i++) sim.Step();
            Assert.Greater(d.Harmony, 15f);
            Assert.AreEqual(0f, d.Destruction, 1e-4f);
            enemy.Position = new Vector2(140f, 0f);

            // 1. Hero auto-attack must NOT grant Destruction, drain Harmony, or apply LiShuwenShredModifier.
            float harmBefore = d.Harmony;
            float hpBeforeAuto = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.0f) && enemy.Health >= hpBeforeAuto - 0.1f; i++) sim.Step();
            Assert.Less(enemy.Health, hpBeforeAuto, "Li Shuwen auto-attack must deal damage to enemy");
            Assert.IsNull(LiShuwenShredModifier.Of(enemy), "Auto-attack must NOT apply LiShuwenShredModifier");
            Assert.AreEqual(0f, d.Destruction, 1e-4f, "Auto-attack must NOT grant Destruction");
            Assert.AreEqual(harmBefore, d.Harmony, 1e-4f, "Auto-attack must NOT drain Harmony");

            // 2. ItemId.PigBrick damage must NOT trigger LiShuwenD passive.
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            float hpBeforeBrick = enemy.Health;
            Assert.IsTrue(sim.UseItem(li, brickSlot, enemy.Position, enemy.Id));
            for (int i = 0; i < TestTime.Ticks(0.6f) && enemy.Health >= hpBeforeBrick - 0.1f; i++) sim.Step();
            Assert.Less(enemy.Health, hpBeforeBrick, "PigBrick must deal damage to enemy");
            Assert.IsNull(LiShuwenShredModifier.Of(enemy), "PigBrick must NOT apply LiShuwenShredModifier");
            Assert.AreEqual(0f, d.Destruction, 1e-4f, "PigBrick must NOT grant Destruction");
            Assert.AreEqual(harmBefore, d.Harmony, 1e-4f, "PigBrick must NOT drain Harmony");

            // 3. Master ability (ShiroSwordBarrage) damage must NOT trigger LiShuwenD passive.
            // Keep Li Shuwen walking along +Y during Shiro's 1.0s cast so Meditation doesn't alter Harmony.
            float hpBeforeShiro = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(0f, 600f))));
            Assert.IsTrue(sim.Apply(li, Order.Cast(fSlot, enemy.Position).WithMaster(true)));
            for (int i = 0; i < TestTime.Ticks(1.6f) && enemy.Health >= hpBeforeShiro - 0.1f; i++) sim.Step();
            Assert.Less(enemy.Health, hpBeforeShiro, "Master ShiroSwordBarrage must deal damage to enemy");
            Assert.IsNull(LiShuwenShredModifier.Of(enemy), "Master damage must NOT apply LiShuwenShredModifier");
            Assert.AreEqual(0f, d.Destruction, 1e-4f, "Master damage must NOT grant Destruction");
            Assert.AreEqual(harmBefore, d.Harmony, 1e-4f, "Master damage must NOT drain Harmony");

            // 4. Li Shuwen's own skill (W) DOES apply shred, grant Destruction, and drain Harmony!
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(120f, 0f);
            float hpBeforeW = enemy.Health;
            var w = LiShuwenW.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.1f); i++) sim.Step();
            Assert.Less(enemy.Health, hpBeforeW, "Li Shuwen W must deal skill damage");
            Assert.AreEqual(1, LiShuwenShredModifier.Of(enemy)?.Stacks, "Li Shuwen skill damage must apply LiShuwenShredModifier");
            Assert.Greater(d.Destruction, 0f, "Li Shuwen skill damage must build Destruction");
            Assert.Less(d.Harmony, harmBefore, "Li Shuwen skill damage must drain Harmony");
        }

        [Test]
        public void HarmonyShadowWalk_TracksFastSprinterAndHighSpeedDash_BreaksOnLongBlink()
        {
            void RunFastFollowCheck(bool enemySpawnedFirst)
            {
                var sim = new Simulation();
                Unit enemy, li;
                if (enemySpawnedFirst)
                {
                    enemy = sim.Spawn(1, new Vector2(220f, 0f), 5000f, 750f, Loadouts.Vespa);
                    li = SpawnLiShuwen(sim, 0, 0f, 0f);
                }
                else
                {
                    li = SpawnLiShuwen(sim, 0, 0f, 0f);
                    enemy = sim.Spawn(1, new Vector2(220f, 0f), 5000f, 750f, Loadouts.Vespa);
                }
                Simulation.Face(enemy, Vector2.UnitX, instant: true);
                var d = LiShuwenD.Of(li);
                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

                enemy.Position = new Vector2(2200f, 0f);
                for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
                Assert.IsTrue(d.IsMeditating);
                enemy.Position = new Vector2(220f, 0f);
                Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
                sim.Step();
                Assert.IsTrue(d.IsShadowWalking);

                // 1. Fast sprint at 750 MoveSpeed (Shura / Vespa F pace): stays tightly behind enemy without falling off.
                Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(1600f, 0f))));
                for (int i = 0; i < TestTime.Ticks(1.5f); i++)
                {
                    sim.Step();
                    Assert.IsTrue(d.IsShadowWalking, $"Tick {i}: Shadow-Walk must hold during 750 MS sprint (enemyFirst={enemySpawnedFirst})");
                }
                Assert.Greater(enemy.Position.X, 1200f);
                float sprintLag = enemy.Position.X - li.Position.X;
                Assert.Greater(sprintLag, 70f, "Must stay behind fast sprinter's back");
                Assert.Less(sprintLag, 160f, "Must strictly match 750 MS sprint speed without lagging behind");

                // 2. High-speed dash at 3000 u/s across 1200 u (> 1000 u): FollowAfterDashes tracks on the exact same tick!
                Assert.IsTrue(sim.Apply(enemy, Order.Stop()));
                float dashStartX = enemy.Position.X;
                var dp = new DashParams { Duration = 0.50f, NoUnitHits = true };
                sim.StartDash(enemy, null, new Vector2(dashStartX + 1200f, 0f), 3000f, dp);
                for (int i = 0; i < TestTime.Ticks(0.6f) && enemy.Dash != null; i++)
                {
                    sim.Step();
                    Assert.IsTrue(d.IsShadowWalking, $"Tick {i}: Shadow-Walk must hold during 3000 u/s dash (enemyFirst={enemySpawnedFirst})");
                    Assert.Less(Vector2.Distance(li.Position, enemy.Position), 200f,
                        "Li Shuwen must keep up every tick during 3000 u/s dash");
                }
                Assert.IsNull(enemy.Dash);
                Assert.Greater(enemy.Position.X - dashStartX, 1150f, "Target must complete > 1000 u dash");
                Assert.IsTrue(d.IsShadowWalking);
                float dashLag = enemy.Position.X - li.Position.X;
                Assert.Greater(dashLag, 70f, "Must stay behind dashed target's back");
                Assert.Less(dashLag, 165f, "Must finish tightly glued behind target after 3000 u/s dash");

                // 3. Single-tick teleport/blink past 750 u still breaks Shadow-Walk cleanly.
                enemy.Position += new Vector2(900f, 0f);
                sim.Step();
                Assert.IsFalse(d.IsShadowWalking, "Single-tick blink > 750 u must break Shadow-Walk");
                Assert.IsFalse(li.IsCamouflaged);
            }

            RunFastFollowCheck(enemySpawnedFirst: false);
            RunFastFollowCheck(enemySpawnedFirst: true);
        }

        [Test]
        public void PhantomAssault_VisionBlindDurationIs3Seconds()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 5000f, 320f, Loadouts.Proto);
            var r = LiShuwenR.Of(li);
            Assert.AreEqual(2.0f, r.VisionReductionDuration, 1e-4f, "Li Shuwen R vision blind duration must be 2.0 s");

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));

            LiShuwenRVisionModifier vis = null;
            for (int i = 0; i < TestTime.Ticks(1.0f) && vis == null; i++)
            {
                sim.Step();
                vis = LiShuwenRVisionModifier.Of(enemy);
            }
            Assert.IsNotNull(vis, "Talented R strike must apply LiShuwenRVisionModifier");
            Assert.IsNull(LiShuwenDisorientModifier.Of(enemy), "Talented R strike must NOT apply LiShuwenDisorientModifier");
            Assert.AreEqual(2.0f, vis.TotalDuration, 1e-3f);
            Assert.AreEqual(2.0f, vis.Remaining, 0.05f);
        }

        [Test]
        public void HarmonyShadowWalk_UnseenOutOfMeditation_15sCooldownAndSnapshotRoundTrip()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var d = LiShuwenD.Of(li);
            var enemy = sim.Spawn(1, new Vector2(240f, 0f), 5000f, 320f, Loadouts.Proto);

            Assert.AreEqual(15f, d.ShadowCooldown, 1e-4f);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            // 1. Not meditating AND visible to enemy -> AttackUnit must NOT trigger Shadow-Walk.
            Assert.IsTrue(sim.Apply(li, Order.Move(new Vector2(-20f, 0f))));
            sim.Step();
            Assert.IsFalse(d.IsMeditating);
            Assert.IsTrue(sim.IsVisibleToTeam(li, enemy.Team));
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsFalse(d.IsShadowWalking);
            Assert.AreEqual(0f, d.ShadowCooldownRemaining, 1e-4f);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // 2. Not meditating AND unseen by enemy (invisible without enemy True Sight) -> AttackUnit DOES trigger Shadow-Walk and starts 15 s CD!
            sim.ApplyModifier<InvisibleModifier>(li, li, 5f);
            Assert.IsFalse(d.IsMeditating);
            Assert.IsFalse(sim.IsVisibleToTeam(li, enemy.Team));
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(d.IsShadowWalking, "Shadow-Walk must trigger outside Meditation when enemy cannot see Li Shuwen");
            Assert.AreEqual(15f, d.ShadowCooldownRemaining, 1e-3f);
            Assert.AreEqual(15f, d.ChargeCooldown.total, 1e-3f);
            Assert.AreEqual(15f, d.ChargeCooldown.remaining, 1e-3f);

            // Snapshot round-trip preserves ShadowCooldownRemaining exactly.
            sim.Step();
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms)) sim.WriteState(w);
                using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())))
                    mirror.ReadState(r);
            }
            var mD = LiShuwenD.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(d.ShadowCooldownRemaining, mD.ShadowCooldownRemaining, 1e-4f);

            // 3. Cancel Shadow-Walk -> cannot re-enter from Meditation OR unseen while 15 s CD is active.
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            sim.Step();
            Assert.IsFalse(d.IsShadowWalking);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            Assert.Greater(d.ShadowCooldownRemaining, 10f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsFalse(d.IsShadowWalking, "15 s Shadow-Walk cooldown must block re-entering from Meditation");
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            // 4. After 15 s elapses while unseen, Shadow-Walk is ready again; WTF bypasses cooldown.
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(15.0f); i++) sim.Step();
            Assert.AreEqual(0f, d.ShadowCooldownRemaining, 1e-4f);
            Assert.IsTrue(d.IsMeditating);
            enemy.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(d.IsShadowWalking);
            Assert.Greater(d.ShadowCooldownRemaining, 14.5f);

            sim.Wtf = true;
            Assert.IsTrue(sim.Apply(li, Order.Stop()));
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.AreEqual(0f, d.ShadowCooldownRemaining, 1e-4f);
            enemy.Position = new Vector2(240f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(d.IsShadowWalking);
            Assert.AreEqual(0f, d.ShadowCooldownRemaining, 1e-4f, "WTF mode must keep Shadow-Walk cooldown at 0");
        }

        [Test]
        public void HarmonyShadowWalk_UnderTrueSight_FollowsSlowerAndTurnsSlower()
        {
            (float lag, float turnDot, float backDist, float inPlaceDot) RunCase(bool placeSentry)
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                var d = LiShuwenD.Of(li);
                var enemy = sim.Spawn(1, new Vector2(220f, 0f), 5000f, 420f, Loadouts.Vespa);
                Simulation.Face(enemy, Vector2.UnitX, instant: true);

                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

                if (placeSentry)
                {
                    Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardSentry));
                    int slot = enemy.FindItemSlot(ItemId.WardSentry);
                    Assert.IsTrue(sim.UseItem(enemy, slot, enemy.Position));
                    sim.Step();
                }

                enemy.Position = new Vector2(2200f, 0f);
                for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
                enemy.Position = new Vector2(220f, 0f);
                Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
                sim.Step();
                Assert.IsTrue(d.IsShadowWalking);
                Assert.AreEqual(placeSentry, sim.HasTrueSight(li, enemy.Team));

                // 1. In-place facing copy when already at back spot: enemy turns 90° and Li Shuwen sits at new back spot -> True Sight rotates much slower.
                Simulation.Face(enemy, Vector2.UnitY, instant: true);
                li.Position = enemy.Position - Vector2.UnitY * 108f;
                Simulation.Face(li, Vector2.UnitX, instant: true);
                for (int i = 0; i < TestTime.Ticks(0.10f); i++) sim.Step();
                float inPlaceDot = Vector2.Dot(Simulation.SafeForward(li), Vector2.UnitY);

                // 2. Full 90° turn-orbit behind stationary enemy: after 0.35 s, hidden has already slipped behind and copied facing; spotted lags behind.
                Simulation.Face(enemy, Vector2.UnitX, instant: true);
                li.Position = enemy.Position - Vector2.UnitX * 108f;
                Simulation.Face(li, Vector2.UnitX, instant: true);
                sim.Step();
                Simulation.Face(enemy, Vector2.UnitY, instant: true);
                for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
                float turnDot = Vector2.Dot(Simulation.SafeForward(li), Vector2.UnitY);
                float backDist = Vector2.Distance(li.Position, enemy.Position - Vector2.UnitY * 108f);

                // 3. Running straight east at 420 u/s for 0.8 s: hidden stays glued, spotted lags far behind.
                Simulation.Face(enemy, Vector2.UnitX, instant: true);
                li.Position = enemy.Position - Vector2.UnitX * 108f;
                Simulation.Face(li, Vector2.UnitX, instant: true);
                sim.Step();
                Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(enemy.Position.X + 600f, enemy.Position.Y))));
                for (int i = 0; i < TestTime.Ticks(0.8f); i++) sim.Step();
                Assert.IsTrue(d.IsShadowWalking);
                float lag = Vector2.Distance(enemy.Position, li.Position);
                return (lag, turnDot, backDist, inPlaceDot);
            }

            var hidden = RunCase(placeSentry: false);
            var spotted = RunCase(placeSentry: true);

            Assert.Greater(hidden.inPlaceDot, 0.95f, "Hidden Shadow-Walk must copy facing at full turn rate");
            Assert.Less(spotted.inPlaceDot, 0.55f,
                $"True-Sight-exposed Shadow-Walk must rotate noticeably slower in place (hidden={hidden.inPlaceDot:0.00}, spotted={spotted.inPlaceDot:0.00})");
            Assert.Less(hidden.backDist, 30f, "Hidden Shadow-Walk must orbit cleanly behind a turning enemy");
            Assert.Greater(spotted.backDist, hidden.backDist + 55f,
                $"True-Sight-exposed Shadow-Walk must orbit noticeably slower around a turning enemy (hidden={hidden.backDist:0.0}, spotted={spotted.backDist:0.0})");
            Assert.Greater(hidden.turnDot, 0.90f, "Hidden Shadow-Walk must match enemy facing after orbiting");
            Assert.Less(spotted.turnDot, hidden.turnDot - 0.50f,
                $"True-Sight-exposed Shadow-Walk must copy enemy turn noticeably slower (hidden={hidden.turnDot:0.00}, spotted={spotted.turnDot:0.00})");
            Assert.Less(hidden.lag, 150f, "Hidden Shadow-Walk must stay glued behind running enemy");
            Assert.Greater(spotted.lag, hidden.lag + 100f,
                $"True-Sight-exposed Shadow-Walk must trail noticeably slower (hidden={hidden.lag:0.0}, spotted={spotted.lag:0.0})");
        }
    }
}
