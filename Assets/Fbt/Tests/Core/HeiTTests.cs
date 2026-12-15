using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HeiTTests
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

        static MapNavGrid CreateWallGridForGrapple()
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
                    bool wall = wx >= 384f && wx <= 704f && wy >= -512f && wy <= 512f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
        }

        [Test]
        public void T_LungeGrab_ShattersBarriers_ScalesWithMissingHp_AndRoundTripsSnapshot()
        {
            // Full-HP baseline vs wounded victim with an active barrier.
            var simFull = new Simulation(isAuthority: true);
            var heiFull = simFull.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimFull = simFull.Spawn(1, new Vector2(210f, 0f), 2000f, 320f, Loadouts.Ikki);
            var tFull = HeiT.Of(heiFull);
            Assert.IsNotNull(tFull);
            int tIdx = heiFull.Abilities.ToList().IndexOf(tFull);
            Assert.AreEqual(7, tIdx, "Hei T must occupy ability index 7");
            Assert.AreEqual(7, Loadouts.Slots(Loadouts.Hei)[6], "T slot (index 6) must point to HeiT");

            Assert.IsTrue(simFull.Apply(heiFull, Order.Cast(tIdx, victimFull.Position)));
            Run(simFull, 1.0);
            float fullHpLoss = 2000f - victimFull.Health;
            Assert.Greater(fullHpLoss, 100f, "full-HP target must take contact + base detonation damage");
            Assert.Greater(victimFull.Position.X, 260f, "detonation must knock surviving target back");

            // Wounded victim (25% HP -> 75% missing HP cap) + 400 HP barrier that must be shattered before damage.
            var simLow = new Simulation(isAuthority: true);
            var heiLow = simLow.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimLow = simLow.Spawn(1, new Vector2(210f, 0f), 2000f, 320f, Loadouts.Ikki);
            victimLow.Health = 500f;
            var barrier = simLow.ApplyModifier<MetalBatBarrierModifier>(victimLow, victimLow, 5.0f, isDirect: true);
            barrier.CurrentAmount = 400f;
            barrier.MaxAmount = 400f;

            var tLow = HeiT.Of(heiLow);
            Assert.IsTrue(simLow.Apply(heiLow, Order.Cast(tIdx, victimLow.Position)));

            bool checkedHoldSnap = false;
            bool sawBarrierBreak = false;
            bool sawDetonate = false;
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                simLow.Step();
                for (int i = 0; i < simLow.Events.Count; i++)
                {
                    var ev = simLow.Events[i];
                    if (ev.Tick != simLow.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != heiLow.Id || ev.AbilityIndex != tIdx)
                        continue;
                    if (ev.SecondaryId == HeiT.CueBarrierBreak) sawBarrierBreak = true;
                    if (ev.SecondaryId == HeiT.CueDetonate || ev.SecondaryId == HeiT.CueDetonateExecute) sawDetonate = true;
                }

                if (!checkedHoldSnap && tLow.Holding)
                {
                    checkedHoldSnap = true;
                    Assert.IsFalse(heiLow.IsComboProtected, "Hei must remain vulnerable while holding T");
                    Assert.GreaterOrEqual(Vector2.Distance(heiLow.Position, victimLow.Position), 100f,
                        "Hei must hold at clean bare-palm arm's length without overlapping the victim");
                    var mirror = new Simulation(isAuthority: false);
                    var bytes = Snapshot(simLow);
                    Restore(mirror, bytes);
                    CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                    var mt = HeiT.Of(mirror.GetUnit(heiLow.Id));
                    Assert.IsTrue(mt.Holding);
                    Assert.AreEqual(tLow.TargetId, mt.TargetId);
                    Assert.AreEqual(tLow.HoldRemaining, mt.HoldRemaining, 1e-4f);
                }
            }

            Assert.IsTrue(checkedHoldSnap, "mid-hold snapshot round-trip must execute");
            Assert.IsTrue(sawBarrierBreak, "detonation must shatter active enemy barrier and emit CueBarrierBreak");
            Assert.IsTrue(sawDetonate, "detonation cue must emit");
            Assert.AreEqual(0f, victimLow.Barrier, 1e-3f, "barrier must be completely broken before detonation damage");

            float lowHpLoss = 500f - victimLow.Health;
            Assert.Greater(lowHpLoss, fullHpLoss * 1.55f,
                "low-HP target must take sharply higher missing-HP execution damage straight into HP");
        }

        [Test]
        public void T_ConductiveTarget_PiercesLvl2Shield_RestoresOneWCharge_AndMidAirWCancelPlunges()
        {
            // Non-conductive target with LVL 2 shield blocks normal LVL 2 Hei T lunge.
            var simBlocked = new Simulation(isAuthority: true);
            var heiB = simBlocked.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimB = simBlocked.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            victimB.Facing = new Vector2(-1f, 0f);
            victimB.FacingGoal = victimB.Facing;
            simBlocked.ApplyDefense(victimB, victimB, level: 2, duration: 2.0f, angle: 360f, parry: ParryKind.None);

            var tB = HeiT.Of(heiB);
            int tIdx = heiB.Abilities.ToList().IndexOf(tB);
            Assert.IsTrue(simBlocked.Apply(heiB, Order.Cast(tIdx, victimB.Position)));
            Run(simBlocked, 0.8);
            Assert.AreEqual(2000f, victimB.Health, 1e-3f, "LVL 2 defense must block non-conductive LVL 2 HeiT");

            // Conductive target (Q wire tether) upgrades HeiT to LVL 3 -> pierces LVL 2 defense!
            var simQCond = new Simulation(isAuthority: true);
            var heiQ = simQCond.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimQ = simQCond.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            simQCond.ApplyDefense(victimQ, victimQ, level: 2, duration: 2.0f, angle: 360f, parry: ParryKind.None);
            var tether = simQCond.ApplyModifier<HeiWireTetherModifier>(victimQ, heiQ, 3.0f, isDirect: true);
            tether.ShockTicksRemaining = 0;

            Assert.IsTrue(simQCond.Apply(heiQ, Order.Cast(tIdx, victimQ.Position)));
            Run(simQCond, 0.9);
            Assert.Less(victimQ.Health, 1875f, "Q-tethered conductive HeiT must upgrade to LVL 3 and pierce LVL 2 shield");

            // Mid-air HeiW: HeiT must NOT be usable while airborne on W; after landing, F-webbed conductive T pierces LVL 2 & restores +1 W charge!
            var nav = CreateWallGridForGrapple();
            var simW = new Simulation(isAuthority: true, nav: nav);
            var heiW = simW.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimW = simW.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var w = HeiW.Of(heiW);
            var t = HeiT.Of(heiW);
            int wIdx = heiW.Abilities.ToList().IndexOf(w);

            // Spend 1 W charge on the east wall and verify HeiT cannot be cast mid-air during W flight.
            Assert.IsTrue(simW.Apply(heiW, Order.Cast(wIdx, new Vector2(400f, 0f))));
            for (int tick = 0; tick < TestTime.Ticks(0.6); tick++)
            {
                simW.Step();
                if (w.State == HeiGrappleState.Pulling && simW.UnitHeight(heiW) > 25f)
                    break;
            }
            Assert.IsTrue(w.IsAirborne, "Hei must be airborne on W");
            Assert.Greater(simW.UnitHeight(heiW), 25f);
            Assert.AreEqual(w.MaxCharges - 1, w.Charges);
            Assert.IsFalse(t.CanUseInCurrentState(simW, heiW), "HeiT must NOT be usable mid-air during HeiW flight");

            // Release W and settle on the ground, then cast conductive T onto F-webbed victim with LVL 2 shield.
            simW.Apply(heiW, Order.Stop());
            Run(simW, 1.2);
            Assert.IsFalse(w.IsAirborne, "Hei must land cleanly before ground HeiT");

            victimW.Position = heiW.Position + new Vector2(160f, 0f);
            var web = simW.ApplyModifier<HeiWebTrapModifier>(victimW, heiW, 3.0f, isDirect: true);
            web.Center = victimW.Position;
            web.IsLocked = true;
            simW.ApplyDefense(victimW, victimW, level: 2, duration: 2.0f, angle: 360f, parry: ParryKind.None);

            Assert.IsTrue(simW.Apply(heiW, Order.Cast(tIdx, victimW.Position)));
            Run(simW, 0.9);
            Assert.Less(victimW.Health, 1850f, "F-webbed conductive HeiT must upgrade to LVL 3 and pierce LVL 2 shield");
            Assert.AreEqual(w.MaxCharges, w.Charges, "conductive detonation must immediately restore +1 HeiW charge");
        }

        [Test]
        public void T_StunDuringHold_InterruptsBeforeDetonation()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victim = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var t = HeiT.Of(hei);
            int tIdx = hei.Abilities.ToList().IndexOf(t);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(tIdx, victim.Position)));
            for (int tick = 0; tick < TestTime.Ticks(0.5); tick++)
            {
                sim.Step();
                if (t.Holding) break;
            }
            Assert.IsTrue(t.Holding, "Hei must enter palm hold on contact");
            float hpAfterContact = victim.Health;

            // External stun interrupts Hei mid-hold.
            sim.ApplyModifier<StunModifier>(hei, victim, 1.0f, isDirect: true);
            Run(sim, 0.8);

            Assert.IsFalse(t.Holding, "stun must abort HeiT palm hold");
            Assert.AreEqual(hpAfterContact, victim.Health, 1e-3f,
                "interrupted hold must deal zero detonation damage");
        }

        [Test]
        public void T_WebRipInteraction_RipsWebTrap_Deals50PctMoreDetonationDamage_AndKnocksBack440u()
        {
            var startVictimPos = new Vector2(180f, 0f);

            // Baseline: conductive NON-web target (Q wire tether with 0 shocks left).
            var simCond = new Simulation(isAuthority: true);
            var heiCond = simCond.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimCond = simCond.Spawn(1, startVictimPos, 2000f, 320f, Loadouts.Ikki);
            var tether = simCond.ApplyModifier<HeiWireTetherModifier>(victimCond, heiCond, 3.0f, isDirect: true);
            tether.ShockTicksRemaining = 0;
            var tCond = HeiT.Of(heiCond);
            int tIdx = heiCond.Abilities.ToList().IndexOf(tCond);

            Assert.IsTrue(simCond.Apply(heiCond, Order.Cast(tIdx, victimCond.Position)));
            float hpAfterContactCond = 0f;
            int nonWebRipCues = 0;
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                simCond.Step();
                if (hpAfterContactCond <= 0f && tCond.Holding)
                    hpAfterContactCond = victimCond.Health;
                for (int i = 0; i < simCond.Events.Count; i++)
                {
                    var ev = simCond.Events[i];
                    if (ev.Tick == simCond.Tick && ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == heiCond.Id && ev.AbilityIndex == tIdx && ev.SecondaryId == HeiT.CueWebRip)
                        nonWebRipCues++;
                }
            }
            Assert.Greater(hpAfterContactCond, 0f, "baseline conductive HeiT must enter palm hold");
            Assert.AreEqual(0, nonWebRipCues, "non-web conductive HeiT must not emit CueWebRip");
            float detDmgCond = hpAfterContactCond - victimCond.Health;
            float kbDistCond = victimCond.Position.X - startVictimPos.X;

            // Webbed target: trapped in HeiWebTrapModifier.
            var simWeb = new Simulation(isAuthority: true);
            var heiWeb = simWeb.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimWeb = simWeb.Spawn(1, startVictimPos, 2000f, 320f, Loadouts.Ikki);
            var web = simWeb.ApplyModifier<HeiWebTrapModifier>(victimWeb, heiWeb, 2.0f, isDirect: true);
            web.Center = startVictimPos;
            web.IsLocked = true;
            var tWeb = HeiT.Of(heiWeb);

            Assert.IsTrue(simWeb.Apply(heiWeb, Order.Cast(tIdx, victimWeb.Position)));
            float hpAfterContactWeb = 0f;
            int webRipCues = 0;
            for (int tick = 0; tick < TestTime.Ticks(1.2); tick++)
            {
                simWeb.Step();
                if (hpAfterContactWeb <= 0f && tWeb.Holding)
                    hpAfterContactWeb = victimWeb.Health;
                for (int i = 0; i < simWeb.Events.Count; i++)
                {
                    var ev = simWeb.Events[i];
                    if (ev.Tick == simWeb.Tick && ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == heiWeb.Id && ev.AbilityIndex == tIdx && ev.SecondaryId == HeiT.CueWebRip)
                        webRipCues++;
                }
            }

            Assert.Greater(hpAfterContactWeb, 0f, "webbed HeiT must enter palm hold");
            Assert.AreEqual(hpAfterContactCond, hpAfterContactWeb, 1e-3f,
                "contact damage must be identical so detonation ratio comparison is exact");
            Assert.IsNull(HeiWebTrapModifier.Of(victimWeb),
                "discharging HeiT onto a webbed enemy must rip HeiWebTrapModifier off the victim");
            Assert.AreEqual(1, webRipCues, "web-rip discharge must emit HeiT.CueWebRip");

            float detDmgWeb = hpAfterContactWeb - victimWeb.Health;
            float kbDistWeb = victimWeb.Position.X - startVictimPos.X;
            Assert.AreEqual(detDmgCond * HeiT.WebRipDamageMultiplier, detDmgWeb, 1.0f,
                "web-rip detonation must deal +50% (1.50x) damage compared to conductive non-web target");
            Assert.AreEqual(tCond.KnockbackDistance, kbDistCond, 10f,
                "conductive non-web detonation must knock back ~240 u");
            Assert.AreEqual(HeiT.WebRipKnockbackDistance, kbDistWeb, 10f,
                "web-rip detonation must knock back ~440 u");
            Assert.Greater(kbDistWeb, kbDistCond + 170f,
                "web-rip knockback (440 u) must launch victim substantially further than normal (240 u)");
        }

        [Test]
        public void T_CloseRangeEnemy_SkipsLungeDashAndEntersHoldImmediately_WhileFarEnemyStillLunges()
        {
            // 1) Close-range enemy (150 u ahead): skip lunge dash & CueLunge, go straight into palm windup/hold.
            var simClose = new Simulation(isAuthority: true);
            var heiClose = simClose.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimClose = simClose.Spawn(1, new Vector2(150f, 0f), 2000f, 320f, Loadouts.Proto);
            var tClose = HeiT.Of(heiClose);
            int tIdx = heiClose.Abilities.ToList().IndexOf(tClose);

            Assert.IsTrue(simClose.Apply(heiClose, Order.Cast(tIdx, victimClose.Position)));
            Assert.IsTrue(tClose.CastIsCloseRange, "close-range T must flag CastIsCloseRange during castpoint");
            Assert.IsTrue(tClose.SuppressesDefaultCastClip(heiClose), "close-range T must suppress default spell_4 crouch clip");
            int lungeCuesClose = 0;
            bool sawDashClose = false;
            bool enteredHoldClose = false;
            for (int tick = 0; tick < TestTime.Ticks(0.25); tick++)
            {
                simClose.Step();
                if (heiClose.Dash != null) sawDashClose = true;
                for (int i = 0; i < simClose.Events.Count; i++)
                {
                    var ev = simClose.Events[i];
                    if (ev.Tick == simClose.Tick && ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == heiClose.Id && ev.AbilityIndex == tIdx && ev.SecondaryId == HeiT.CueLunge)
                        lungeCuesClose++;
                }
                if (tClose.Holding) { enteredHoldClose = true; break; }
            }
            Assert.IsTrue(enteredHoldClose, "close-range T must immediately enter palm hold on Execute");
            Assert.IsFalse(sawDashClose, "close-range T must skip the lunge dash completely");
            Assert.AreEqual(0, lungeCuesClose, "close-range T must not emit CueLunge");

            // 2) Sideways enemy at 185 u perpendicular while aiming east: must NOT hijack, lunges east instead.
            var simSide = new Simulation(isAuthority: true);
            var heiSide = simSide.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            simSide.Spawn(1, new Vector2(0f, 185f), 2000f, 320f, Loadouts.Proto);
            var tSide = HeiT.Of(heiSide);
            Assert.IsTrue(simSide.Apply(heiSide, Order.Cast(tIdx, new Vector2(400f, 0f))));
            bool sawDashSide = false;
            for (int tick = 0; tick < TestTime.Ticks(0.20); tick++)
            {
                simSide.Step();
                if (heiSide.Dash != null) { sawDashSide = true; break; }
            }
            Assert.IsTrue(sawDashSide, "casting T away from a 185 u perpendicular enemy must still lunge in the aimed direction");
            Assert.IsFalse(tSide.Holding);

            // 3) Far enemy (320 u ahead): still performs the normal lunge dash before grabbing.
            var simFar = new Simulation(isAuthority: true);
            var heiFar = simFar.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var victimFar = simFar.Spawn(1, new Vector2(320f, 0f), 2000f, 320f, Loadouts.Proto);
            var tFar = HeiT.Of(heiFar);

            Assert.IsTrue(simFar.Apply(heiFar, Order.Cast(tIdx, victimFar.Position)));
            Assert.IsFalse(tFar.CastIsCloseRange, "far-range T (320 u) must NOT flag CastIsCloseRange");
            Assert.IsFalse(tFar.SuppressesDefaultCastClip(heiFar), "far-range T must keep normal spell_4 lunge windup");
            int lungeCuesFar = 0;
            bool sawDashFar = false;
            bool enteredHoldFar = false;
            for (int tick = 0; tick < TestTime.Ticks(0.5); tick++)
            {
                simFar.Step();
                if (heiFar.Dash != null) sawDashFar = true;
                for (int i = 0; i < simFar.Events.Count; i++)
                {
                    var ev = simFar.Events[i];
                    if (ev.Tick == simFar.Tick && ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == heiFar.Id && ev.AbilityIndex == tIdx && ev.SecondaryId == HeiT.CueLunge)
                        lungeCuesFar++;
                }
                if (tFar.Holding) { enteredHoldFar = true; break; }
            }
            Assert.IsTrue(sawDashFar, "far-range T (320 u) must perform the lunge dash");
            Assert.AreEqual(1, lungeCuesFar, "far-range T must emit CueLunge");
            Assert.IsTrue(enteredHoldFar, "far-range T lunge must reach and grab the enemy at 320 u");
        }
    }
}
