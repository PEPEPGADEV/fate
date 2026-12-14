using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HeiFTests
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

        static MapNavGrid CreateStreetWithWallGrid()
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
                    // Building wall along east side x >= 224.
                    bool wall = wx >= 224f && wx <= 544f && wy >= -512f && wy <= 512f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void F_DaggerHit_WeavesFiveBlinksAroundVictim_AnchorsWallsAndGround_AndLocksWeb_WithSnapshotRoundTrip()
        {
            var nav = CreateStreetWithWallGrid();
            var server = new Simulation(isAuthority: true, nav: nav);
            var hei = server.Spawn(0, new Vector2(-360f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimPos = new Vector2(32f, 0f); // 192 u west of east wall -> eastern stakes anchor into wall
            var victim = server.Spawn(1, victimPos, 2000f, 320f, Loadouts.Ikki);

            var f = HeiF.Of(hei);
            Assert.IsNotNull(f);
            Assert.AreEqual(1.25f, f.RootDuration, 1e-4f, "base Hei F root duration must be 1.25 s");
            Assert.AreEqual(1.25f, f.EffectiveRootDuration(hei), 1e-4f);
            Assert.IsFalse(f.RequiresUnitTarget, "Hei F must be a skillshot dagger throw");
            int fIndex = hei.Abilities.ToList().IndexOf(f);
            Assert.AreEqual(6, fIndex, "Hei F must occupy ability index 6");
            Assert.AreEqual(6, Loadouts.Slots(Loadouts.Hei)[4], "F slot (index 4) must point to HeiF");

            Assert.IsTrue(server.Apply(hei, Order.Cast(fIndex, victimPos)));
            Assert.AreSame(f, hei.Casting);

            int hitCues = 0;
            int stakeCues = 0;
            int lockCues = 0;
            bool checkedProjSnap = false;
            bool checkedWeaveSnap = false;

            for (int t = 0; t < TestTime.Ticks(2.5); t++)
            {
                server.Step();
                for (int e = 0; e < server.Events.Count; e++)
                {
                    var ev = server.Events[e];
                    if (ev.Tick != server.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id || ev.AbilityIndex != fIndex)
                        continue;
                    if (ev.SecondaryId == HeiF.CueHitUnit) hitCues++;
                    else if (ev.SecondaryId >= HeiF.CueBlinkStakeBase && ev.SecondaryId < HeiF.CueBlinkStakeBase + HeiF.StakeCount) stakeCues++;
                    else if (ev.SecondaryId == HeiF.CueWebLock) lockCues++;
                }

                if (!checkedProjSnap && f.ActiveProjectileId >= 0)
                {
                    checkedProjSnap = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var snap = Snapshot(server);
                    Restore(mirror, snap);
                    CollectionAssert.AreEqual(snap, Snapshot(mirror));
                    Assert.AreEqual(f.ActiveProjectileId, HeiF.Of(mirror.GetUnit(hei.Id)).ActiveProjectileId);
                }

                if (f.Weaving)
                {
                    Assert.IsFalse(hei.IsComboProtected, "Hei must NOT be invulnerable while weaving F");
                    Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y), "every Hei F blink spot must stay on walkable nav");
                }

                if (!checkedWeaveSnap && f.Weaving && f.BlinksDone >= 2 && f.BlinksDone < HeiF.StakeCount)
                {
                    checkedWeaveSnap = true;
                    var mirror = new Simulation(isAuthority: false, nav: nav);
                    var snap = Snapshot(server);
                    Restore(mirror, snap);
                    CollectionAssert.AreEqual(snap, Snapshot(mirror));
                    var mf = HeiF.Of(mirror.GetUnit(hei.Id));
                    Assert.IsTrue(mf.Weaving);
                    Assert.AreEqual(f.BlinksDone, mf.BlinksDone);
                    Assert.AreEqual(f.TargetId, mf.TargetId);
                }

                if (lockCues > 0) break;
            }

            Assert.IsTrue(checkedProjSnap, "in-flight dagger projectile snapshot round-trip must execute");
            Assert.IsTrue(checkedWeaveSnap, "mid-weave snapshot round-trip must execute");
            Assert.AreEqual(1, hitCues, "dagger must hit the enemy to trigger weave");
            Assert.AreEqual(HeiF.StakeCount, stakeCues, "all 5 stake-blink cues must emit");
            Assert.AreEqual(1, lockCues, "CueWebLock must emit when the 3D web snaps taut");
            Assert.IsFalse(f.Weaving);

            var trap = HeiWebTrapModifier.Of(victim);
            Assert.IsNotNull(trap, "victim must be immobilized by HeiWebTrapModifier");
            Assert.IsTrue(trap.IsLocked);
            Assert.AreEqual(1.25f, trap.TotalDuration, 1e-4f, "base locked web trap must last 1.25 s");
            Assert.AreEqual(1.25f, trap.Remaining, 0.05f);
            Assert.AreEqual(HeiF.StakeCount, trap.ActiveStakes);
            Assert.AreEqual(0f, victim.CurrentMoveSpeed, 1e-3f);
            Assert.IsFalse(victim.IsTeleportLocked, "Hei F web must NOT block teleports / Master W seal");

            bool hasWallAnchor = false;
            bool hasGroundAnchor = false;
            for (int i = 0; i < HeiWebTrapModifier.MaxAnchors; i++)
            {
                if (trap.AnchorIsWall[i])
                {
                    hasWallAnchor = true;
                    Assert.Greater(trap.AnchorZ[i], 140f, "wall anchors must elevate into 3D wall height");
                }
                else
                {
                    hasGroundAnchor = true;
                }
            }
            Assert.IsTrue(hasWallAnchor, "eastern stakes near building must anchor onto the 3D wall");
            Assert.IsTrue(hasGroundAnchor, "open-street stakes must anchor into the ground");

            // Locked snapshot preserves all 5 3D anchors.
            var mirrorLocked = new Simulation(isAuthority: false, nav: nav);
            var lockedSnap = Snapshot(server);
            Restore(mirrorLocked, lockedSnap);
            CollectionAssert.AreEqual(lockedSnap, Snapshot(mirrorLocked));
            var mirrorTrap = HeiWebTrapModifier.Of(mirrorLocked.GetUnit(victim.Id));
            Assert.IsNotNull(mirrorTrap);
            Assert.IsTrue(mirrorTrap.IsLocked);
            for (int i = 0; i < HeiWebTrapModifier.MaxAnchors; i++)
            {
                Assert.AreEqual(trap.AnchorXY[i], mirrorTrap.AnchorXY[i]);
                Assert.AreEqual(trap.AnchorZ[i], mirrorTrap.AnchorZ[i], 1e-4f);
                Assert.AreEqual(trap.AnchorIsWall[i], mirrorTrap.AnchorIsWall[i]);
            }

            // Victim stays pinned when trying to move.
            Assert.IsTrue(server.Apply(victim, Order.Move(new Vector2(-600f, 0f))));
            Run(server, 0.35);
            Assert.Less(Vector2.Distance(victim.Position, victimPos), 1f);

            // Total damage matches dagger hit + 5 stakes + lock burst.
            float expected = server.EstimateHitDamage(hei, victim, f.RawHitDamage(hei), magical: true)
                + server.EstimateHitDamage(hei, victim, f.RawStakeDamage(hei), magical: true) * HeiF.StakeCount
                + server.EstimateHitDamage(hei, victim, f.RawLockDamage(hei), magical: true);
            Assert.AreEqual(expected, 2000f - victim.Health, 1.5f);

            // Web must not block stuns, and debuff dispel frees the victim.
            Assert.IsNotNull(server.ApplyModifier<StunModifier>(victim, hei, 0.25f, isDirect: true));
            server.Dispel(victim, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(HeiWebTrapModifier.Of(victim));
        }

        [Test]
        public void F_DaggerMiss_DoesNotWeaveOrTrap()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(360f, 260f), 2000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            int fIndex = hei.Abilities.ToList().IndexOf(f);

            // Aim straight east, completely missing the enemy standing at y = +260.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIndex, new Vector2(500f, 0f))));
            Run(sim, 0.90);

            Assert.AreEqual(-1, f.ActiveProjectileId);
            Assert.IsFalse(f.Weaving, "missed dagger must not start weave");
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "missed dagger must not trap enemy");
            Assert.AreEqual(2000f, victim.Health);
        }

        [Test]
        public void F_NoInvulnerability_DamageAndStunDuringWeave_AbortsWeaveAndReleasesVictim()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 300f, Loadouts.Proto);
            var allyOfVictim = sim.Spawn(1, new Vector2(220f, 200f), 2000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            int fIndex = hei.Abilities.ToList().IndexOf(f);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIndex, victim.Position)));
            // Run until the dagger hits and Hei enters mid-weave (cast 0.20s + travel ~0.16s -> ~0.42s).
            for (int t = 0; t < TestTime.Ticks(0.8) && !f.Weaving; t++)
                sim.Step();
            Assert.IsTrue(f.Weaving, "dagger hit should start weave");
            Assert.IsFalse(hei.IsComboProtected, "Hei must NOT be invulnerable while weaving F");

            float hpBefore = hei.Health;
            sim.ApplyMagicalDamage(allyOfVictim, hei, 300f, isDirect: true);
            Assert.Less(hei.Health, hpBefore, "damage must land on Hei during weave");

            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(hei, allyOfVictim, 0.50f, isDirect: true),
                "stun must land on Hei during weave");
            Assert.IsFalse(f.Weaving, "stunning Hei mid-weave must abort the weave");
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "aborting weave before lock must release the victim from unfinished web");
        }

        [Test]
        public void F_BlockedByLevel2Defense_DoesNotWeaveOrTrap()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            int fIndex = hei.Abilities.ToList().IndexOf(f);

            sim.ApplyDefense(victim, victim, level: 2, duration: 2.0f, angle: 360f, parry: ParryKind.None);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIndex, victim.Position)));
            Run(sim, 0.80);

            Assert.IsFalse(f.Weaving, "LVL 2 defense blocking the dagger must prevent Hei F weave");
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "blocked Hei F dagger must not immobilize target");
            Assert.AreEqual(2000f, victim.Health);
        }

        [Test]
        public void F_BaseDuration125s_Yellow4DaggerNetwork_BuffsSpeed125xAndLockedWebDuration20s()
        {
            // 1) Base Hei F without Yellow 4: speed = 1950, locked web lasts 1.25 s and expires cleanly.
            var simBase = new Simulation(isAuthority: true);
            var heiBase = simBase.Spawn(0, new Vector2(-360f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimBase = simBase.Spawn(1, Vector2.Zero, 3000f, 300f, Loadouts.Proto);
            var fBase = HeiF.Of(heiBase);
            int fIdx = heiBase.Abilities.ToList().IndexOf(fBase);

            Assert.AreEqual(760f, fBase.Range, 1e-2f);
            Assert.AreEqual(760f, fBase.EffectiveRange(heiBase), 1e-2f);
            Assert.AreEqual(760f, fBase.RangeHintFor(heiBase), 1e-2f);
            Assert.AreEqual(1950f, fBase.Speed, 1e-2f);
            Assert.AreEqual(1950f, fBase.EffectiveSpeed(heiBase), 1e-2f);
            Assert.AreEqual(1.25f, fBase.RootDuration, 1e-4f);
            Assert.AreEqual(1.25f, fBase.EffectiveRootDuration(heiBase), 1e-4f);

            Assert.IsTrue(simBase.Apply(heiBase, Order.Cast(fIdx, victimBase.Position)));
            HeiWebTrapModifier baseTrap = null;
            for (int t = 0; t < TestTime.Ticks(1.5); t++)
            {
                simBase.Step();
                var cur = HeiWebTrapModifier.Of(victimBase);
                if (cur != null && cur.IsLocked) { baseTrap = cur; break; }
            }
            Assert.IsNotNull(baseTrap, "base Hei F must lock HeiWebTrapModifier");
            Assert.AreEqual(1.25f, baseTrap.TotalDuration, 1e-4f);
            Assert.AreEqual(1.25f, baseTrap.Remaining, 0.05f);

            Run(simBase, 1.00);
            Assert.IsNotNull(HeiWebTrapModifier.Of(victimBase), "base web must still hold at 1.00 s");
            Run(simBase, 0.35);
            Assert.IsNull(HeiWebTrapModifier.Of(victimBase), "base web must expire after 1.25 s");

            // 2) Yellow 4 (DaggerNetwork): EffectiveRange = 1000 (+240), EffectiveSpeed = 1.25x (2437.5), EffectiveRootDuration = 2.0 s.
            var simBuff = new Simulation(isAuthority: true);
            var heiBuff = simBuff.Spawn(0, new Vector2(-900f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimBuff = simBuff.Spawn(1, Vector2.Zero, 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simBuff.AddTalentCurrency(heiBuff, TalentTier.Yellow, 1));
            Assert.IsTrue(simBuff.UnlockTalent(heiBuff, HeiTalents.DaggerNetwork));
            var fBuff = HeiF.Of(heiBuff);

            Assert.AreEqual(1000f, fBuff.EffectiveRange(heiBuff), 1e-2f,
                "Yellow 4 DaggerNetwork must expand HeiF.EffectiveRange by +240 (760 -> 1000)");
            Assert.AreEqual(1000f, fBuff.RangeHintFor(heiBuff), 1e-2f);
            Assert.AreEqual(2437.5f, fBuff.EffectiveSpeed(heiBuff), 1e-2f,
                "Yellow 4 DaggerNetwork must buff HeiF.EffectiveSpeed by 1.25x (2437.5)");
            Assert.AreEqual(2.0f, fBuff.EffectiveRootDuration(heiBuff), 1e-4f,
                "Yellow 4 DaggerNetwork must buff HeiF.EffectiveRootDuration to 2.0 s");

            Assert.IsTrue(simBuff.Apply(heiBuff, Order.Cast(fIdx, victimBuff.Position)));
            float observedProjSpeed = 0f;
            HeiWebTrapModifier buffTrap = null;
            for (int t = 0; t < TestTime.Ticks(1.5); t++)
            {
                simBuff.Step();
                if (observedProjSpeed <= 0f && fBuff.ActiveProjectileId >= 0)
                {
                    var proj = simBuff.Projectiles.FirstOrDefault(p => p.Id == fBuff.ActiveProjectileId);
                    if (proj != null) observedProjSpeed = proj.Speed;
                }
                var cur = HeiWebTrapModifier.Of(victimBuff);
                if (cur != null && cur.IsLocked) { buffTrap = cur; break; }
            }
            Assert.AreEqual(2437.5f, observedProjSpeed, 1e-2f,
                "launched HeiF dagger projectile must travel at 1.25x speed (2437.5)");
            Assert.IsNotNull(buffTrap, "buffed Hei F must lock HeiWebTrapModifier");
            Assert.AreEqual(2.0f, buffTrap.TotalDuration, 1e-4f);
            Assert.AreEqual(2.0f, buffTrap.Remaining, 0.05f);

            Run(simBuff, 1.60);
            Assert.IsNotNull(HeiWebTrapModifier.Of(victimBuff), "Yellow 4 web must still hold well past base 1.25 s (at 1.60 s)");
            Run(simBuff, 0.50);
            Assert.IsNull(HeiWebTrapModifier.Of(victimBuff), "Yellow 4 web must expire cleanly after 2.0 s");
        }

        [Test]
        public void F_Weaving_BuffersCastAndWOrders_AndReplaysImmediatelyOnFinish()
        {
            var nav = CreateStreetWithWallGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-240f, 0f), 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(0f, 0f), 3000f, 300f, Loadouts.Proto);
            var f = HeiF.Of(hei);
            var t = HeiT.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            int tIdx = hei.Abilities.ToList().IndexOf(t);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, victim.Position)));
            for (int tick = 0; tick < TestTime.Ticks(1.0) && (!f.Weaving || f.BlinksDone < 2); tick++)
                sim.Step();
            Assert.IsTrue(f.Weaving, "Hei must be mid-weave before buffering T");

            // Pressing T while weaving F must buffer instead of being dropped.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(tIdx, victim.Position)),
                "casting T during HeiF weave must buffer cleanly");
            Assert.AreEqual(1, hei.BufferedOrderCount, "buffered T order must stay queued while weaving");

            bool startedT = false;
            bool enteredTHold = false;
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                sim.Step();
                if (hei.Casting == t) startedT = true;
                if (t.Holding) { enteredTHold = true; break; }
            }
            Assert.IsTrue(startedT || enteredTHold, "buffered T must execute automatically as soon as F finishes");
            Assert.IsTrue(enteredTHold, "replayed T after F must grab the webbed victim");

            // Also verify W grapple buffers during HeiF weave (previously blocked by BypassesOrderBuffer).
            var simW = new Simulation(isAuthority: true, nav: nav);
            var heiW = simW.Spawn(0, new Vector2(-240f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimW = simW.Spawn(1, new Vector2(0f, 0f), 3000f, 300f, Loadouts.Proto);
            var fW = HeiF.Of(heiW);
            var w = HeiW.Of(heiW);
            int wIdx = heiW.Abilities.ToList().IndexOf(w);

            Assert.IsTrue(simW.Apply(heiW, Order.Cast(fIdx, victimW.Position)));
            for (int tick = 0; tick < TestTime.Ticks(1.0) && !fW.Weaving; tick++)
                simW.Step();
            Assert.IsTrue(fW.Weaving);

            Assert.IsTrue(simW.Apply(heiW, Order.CastVector(wIdx, new Vector2(240f, 0f), 260f)),
                "casting W during HeiF weave must buffer cleanly");
            Assert.AreEqual(1, heiW.BufferedOrderCount);

            bool launchedW = false;
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                simW.Step();
                if (heiW.Casting == w || w.State != HeiGrappleState.Idle) { launchedW = true; break; }
            }
            Assert.IsTrue(launchedW, "buffered W must replay automatically once F finishes");
        }
    }
}
