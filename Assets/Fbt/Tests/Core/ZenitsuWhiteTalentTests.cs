using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuWhiteTalentTests
    {
        static readonly Vector2 East = new Vector2(3000f, 0f);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void Unlock(Simulation sim, Unit hero, params int[] nodes)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodes[i], out var def));
                sim.AddTalentCurrency(hero, def.Tier, def.Cost);
                Assert.IsTrue(sim.UnlockTalent(hero, nodes[i]), $"Failed to unlock talent {nodes[i]}");
            }
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static Simulation Restore(byte[] bytes, bool authority = false)
        {
            var copy = new Simulation(authority);
            using (var r = new BinaryReader(new MemoryStream(bytes))) copy.ReadState(r);
            return copy;
        }

        static MapNavGrid BuildGrid(int width, int height, Action<byte[]> configure = null)
        {
            const float cell = 64f;
            int count = width * height;
            int hw = width * 2, hh = height * 2;
            var flags = new byte[count];
            var zones = new byte[count];
            var heights = new float[hw * hh];
            for (int i = 0; i < count; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            configure?.Invoke(flags);
            for (int i = 0; i < count; i++)
                if (flags[i] == 0) zones[i] = MapNavGrid.ZoneOutside;
            return MapNavGrid.Create(width, height, cell, 0f, 0f, hw, hh, cell * 0.5f, flags, zones, heights);
        }

        [Test]
        public void White123_StatsApplyWithoutMagicResistance_PersistThroughBreak_AndResetCleanly()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 350f, Loadouts.Ikki);

            Assert.AreEqual(62f, zen.Agility, 1e-4f);
            Assert.AreEqual(2000f, zen.MaxHealth, 1e-4f);
            Assert.AreEqual(350f, zen.CurrentMoveSpeed, 1e-4f);
            Assert.AreEqual(0.25f, zen.MagicResistance, 1e-4f);

            Unlock(sim, zen,
                ZenitsuTalents.LightningAgility,
                ZenitsuTalents.StormFortitude,
                ZenitsuTalents.GaleStep);

            Assert.IsTrue(ZenitsuTalents.HasLightningAgility(zen));
            Assert.IsTrue(ZenitsuTalents.HasStormFortitude(zen));
            Assert.IsTrue(ZenitsuTalents.HasGaleStep(zen));
            Assert.AreEqual(66f, zen.Agility, 1e-4f, "White 1 must grant +4 Agility (62 -> 66).");
            Assert.AreEqual(2300f, zen.MaxHealth, 1e-4f, "White 2 must grant +300 MaxHealth (2000 -> 2300).");
            Assert.AreEqual(2300f, zen.Health, 1e-4f, "Unlocking StormFortitude must raise live Health by +300.");
            Assert.AreEqual(385f, zen.CurrentMoveSpeed, 1e-4f, "White 3 must grant +35 MoveSpeed (350 -> 385).");
            Assert.AreEqual(0.25f, zen.MagicResistance, 1e-4f, "White talents must NEVER grant magic resistance.");

            // White stat bonuses must NOT be disabled by Break (ArePassivesDisabled).
            sim.ApplyModifier<KiritsuguBulletModifier>(zen, enemy, 3f);
            Assert.IsTrue(zen.ArePassivesDisabled);
            Assert.AreEqual(66f, zen.Agility, 1e-4f, "White 1 Agility must survive Break.");
            Assert.AreEqual(2300f, zen.MaxHealth, 1e-4f, "White 2 MaxHealth must survive Break.");
            Assert.AreEqual(3.85f, zen.CurrentMoveSpeed, 1e-3f, "White 3 flat MoveSpeed (+35) must survive Break under -99% slow.");

            // Resetting talents reverts stats and clamps live Health to 2000.
            Assert.IsTrue(sim.ResetTalents(zen));
            Assert.AreEqual(62f, zen.Agility, 1e-4f);
            Assert.AreEqual(2000f, zen.MaxHealth, 1e-4f);
            Assert.AreEqual(2000f, zen.Health, 1e-4f);
        }

        [Test]
        public void White3_GaleStep_AcceleratesManualChargeBy15PercentOnChargedDashAndF()
        {
            var sim = new Simulation();
            var zenBase = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var zenGale = sim.Spawn(0, new Vector2(0f, 300f), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(sim, zenGale, ZenitsuTalents.GaleStep, ZenitsuTalents.RicochetFlash);
            Unlock(sim, zenBase, ZenitsuTalents.RicochetFlash);

            // Q full manual charge: 3.0 / 1.15 = 2.6087 s; at 2.65 s GaleStep has already launched full Q while baseline still charges.
            Assert.IsTrue(sim.Apply(zenBase, Order.Cast(0, East)));
            Assert.IsTrue(sim.Apply(zenGale, Order.Cast(0, new Vector2(3000f, 300f))));
            Run(sim, 2.65);

            var qGale = (ZenitsuQ)zenGale.Abilities[0];
            Assert.IsNotNull(zenBase.Casting, "Baseline Q must still be charging at 2.65 s.");
            Assert.IsNull(zenGale.Casting, "GaleStep Q must finish 3.0 s manual charge by ~2.61 s.");
            Assert.IsNotNull(zenGale.Dash);
            Assert.AreEqual(qGale.MaxSpeed, zenGale.Dash.Speed, 0.01f);

            // F manual charge: after 2.0 s, GaleStep gathers 2.30 charge vs 2.00 baseline.
            var simF = new Simulation();
            var fBase = simF.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var fGale = simF.Spawn(0, new Vector2(0f, 300f), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(simF, fBase, ZenitsuTalents.RicochetFlash);
            Unlock(simF, fGale, ZenitsuTalents.RicochetFlash, ZenitsuTalents.GaleStep);

            Assert.IsTrue(simF.Apply(fBase, Order.Cast(4, Vector2.Zero)));
            Assert.IsTrue(simF.Apply(fGale, Order.Cast(4, Vector2.Zero)));
            Run(simF, 2.0);
            Assert.AreEqual(2.0f, ZenitsuF.Of(fBase).GatheredCharge(fBase), 0.03f);
            Assert.AreEqual(2.3f, ZenitsuF.Of(fGale).GatheredCharge(fGale), 0.03f);
        }

        [Test]
        public void White4_ThunderclapFinisher_BoostsMarkBurstDamageAndStun()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 350f);
            var d = ZenitsuD.Of(zen);
            Unlock(sim, zen, ZenitsuTalents.ThunderclapFinisher);

            Assert.AreEqual(0.4f, ZenitsuD.FinisherDelay, 1e-4f);
            Assert.AreEqual(1.5625f, d.EffectiveDamageMultiplier(zen), 1e-4f);
            Assert.AreEqual(0f, d.EffectiveStunDuration(zen), 1e-4f);

            // Charge Q to 1.2 s so it marks the target for D burst.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, East)));
            Run(sim, 1.2);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, East)));
            for (int i = Ticks(1.5); i > 0 && zen.Dash != null; i--) sim.Step();
            Assert.IsTrue(d.Finishing);
            float hpBeforeBurst = enemy.Health;

            // Step until the exact tick the mark bursts (0.4 s finisher delay).
            int burstTicks = 0;
            for (int i = Ticks(1.0); i > 0 && d.LastBurstTick < 0; i--) { sim.Step(); burstTicks++; }
            Assert.AreEqual(sim.Tick, d.LastBurstTick);
            Assert.LessOrEqual(burstTicks, Ticks(0.45), "D mark burst must trigger at 0.4 s.");
            Assert.AreEqual(hpBeforeBurst - zen.Agility * 1.5625f, enemy.Health, 0.05f,
                "White 4 mark burst must deal 1.5625 x AGI magical damage (0 MR dummy).");
            Assert.IsFalse(enemy.IsStunned, "White 4 mark burst must not stun.");
            var slow = ZenitsuMarkSlowModifier.Of(enemy);
            Assert.IsNotNull(slow, "D mark burst must apply 50% move speed slow for 1 s.");
            Assert.AreEqual(50f, slow.SlowPercent, 1e-4f);
            Assert.AreEqual(1.0f, slow.Remaining, 0.03f);
            Assert.AreEqual(350f * 0.5f, enemy.CurrentMoveSpeed, 0.5f);
            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(ZenitsuMarkSlowModifier.Of(enemy), "D mark slow must be basic-dispellable.");
            var w = (ZenitsuW)zen.Abilities[2];
            Assert.AreEqual(1000f, w.MinSpeed, 0.01f, "Zenitsu W min speed is 1000.");
            Assert.AreEqual(3000f, w.MaxSpeed, 0.01f, "Zenitsu W max speed is 3000.");
        }

        [Test]
        public void White5_ThunderCapacity_RaisesCapTo12_DTo4_SynergizesWithYellow3AndReds_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var d = ZenitsuD.Of(zen);

            Unlock(sim, zen, ZenitsuTalents.ThunderCapacity, ZenitsuTalents.RicochetFlash);
            Assert.AreEqual(12f, d.EffectiveMaxCharge(zen), 1e-4f);
            Assert.AreEqual(4f, d.EffectiveChargeGain(zen), 1e-4f);

            // Base D grants +4 charge (+ passive regen over cast) and resource bar reports Max = 12.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, d.CastTime + 0.05);
            Assert.AreEqual(4f + ZenitsuD.BasePassiveChargePerSecond * (d.CastTime + 0.05f), d.StoredCharge, 0.02f);
            Assert.IsTrue(d.TryGetResourceBar(zen, out var bar));
            Assert.AreEqual(12f, bar.Max, 1e-4f);

            // Yellow 3 + White 5: fills up to 12 charge, and canceling F refunds all 10 back to 12 (not clipped at 10).
            Unlock(sim, zen, ZenitsuTalents.ThunderBreathing);
            d.StoredCharge = 9f;
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, d.CastTime + 0.05);
            Assert.AreEqual(12f, d.StoredCharge, 0.01f, "D with White 5 must fill up to 12 charge.");

            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(2f, d.StoredCharge, 0.01f, "F still spends its 10-charge requirement, leaving 2 in reserve.");
            Assert.IsTrue(sim.Apply(zen, Order.Move(East)));
            Assert.AreEqual(12f, d.StoredCharge, 0.01f, "Canceling F must refund gathered 10 back to 12 cap.");

            // Snapshot round-trip with StoredCharge = 12 must NOT throw InvalidDataException.
            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            Assert.AreEqual(12f, ZenitsuD.Of(mirror.GetUnit(zen.Id)).StoredCharge, 1e-4f);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            // Dante's Clock resource rewind must preserve 12 charge.
            float saved = ((IRewindableResourceAbility)d).CaptureClockResource();
            d.StoredCharge = 2f;
            ((IRewindableResourceAbility)d).RestoreClockResource(saved);
            Assert.AreEqual(12f, d.StoredCharge, 1e-4f);

            // Yellow 3 heal cap stays 1000 HP (10.0 s cast), even with White 5.
            d.StoredCharge = 0f;
            zen.Health = 500f;
            Assert.AreEqual(1000f, d.BreathMissingHp(zen), 0.01f);
            Assert.AreEqual(10.0f, d.CastTimeFor(zen), 0.01f);

            // Full HP Yellow 3 + White 5 grants default 4 charge (not 3).
            zen.Health = zen.MaxHealth;
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, d.CastTime + 0.05);
            Assert.AreEqual(4f + ZenitsuD.BasePassiveChargePerSecond * (d.CastTime + 0.05f), d.StoredCharge, 0.02f, "Yellow 3 + White 5 must grant default 4 charge + passive regen at full HP.");

            // Missing 500 HP with Yellow 3 + White 5 heals 500 HP and grants 5 heal + 4 base = 9 charge.
            d.StoredCharge = 0f;
            d.CooldownRemaining = 0f;
            zen.Health = zen.MaxHealth - 500f;
            Assert.AreEqual(5.0f, d.CastTimeFor(zen), 0.01f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, 5.1);
            Assert.AreEqual(zen.MaxHealth, zen.Health, 0.05f, "Yellow 3 + White 5 must heal full 500 missing HP.");
            Assert.AreEqual(9f + ZenitsuD.BasePassiveChargePerSecond * 5.1f, d.StoredCharge, 0.05f, "Yellow 3 + White 5 must grant 5 heal + 4 base + passive regen.");

            // Red 2 + White 5 in match mode: unlocking White 5 in buy phase fills to 12, and next round starts at 12.
            var simMatch = new Simulation();
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var zenM = simMatch.Spawn(0, s0, 2000f, 350f, Loadouts.Zenitsu);
            simMatch.Spawn(1, s1, 2000f, 350f, Loadouts.Ikki);
            simMatch.StartMatch(s0, s1, Vector2.Zero, buyTime: 10f);
            var dM = ZenitsuD.Of(zenM);
            Unlock(simMatch, zenM, ZenitsuTalents.EndlessThunder);
            Assert.AreEqual(10f, dM.StoredCharge, 0.01f);
            Unlock(simMatch, zenM, ZenitsuTalents.ThunderCapacity);
            Assert.AreEqual(12f, dM.StoredCharge, 0.01f, "Unlocking White 5 while holding Red 2 in buy phase fills to 12.");

            dM.StoredCharge = 1f;
            simMatch.EndRound(0);
            simMatch.Step();
            Assert.AreEqual(12f, dM.StoredCharge, 0.01f, "Round start with Red 2 + White 5 must grant 12 charge.");

            // Resetting talents clamps StoredCharge from 12 down to 10.
            Assert.IsTrue(simMatch.ResetTalents(zenM));
            Assert.AreEqual(10f, dM.StoredCharge, 0.01f);

            // Red 1 + White 5: retaliation triggers at 12 charge (1200 damage), NOT at 10 (1000 damage).
            var simRet = new Simulation();
            var zenRet = simRet.Spawn(0, Vector2.Zero, 4000f, 350f, Loadouts.Zenitsu);
            var attacker = simRet.Spawn(1, new Vector2(200f, 0f), 4000f, 350f, Loadouts.Ikki);
            var dRet = ZenitsuD.Of(zenRet);
            Unlock(simRet, zenRet, ZenitsuTalents.ThunderCapacity, ZenitsuTalents.ThunderRetaliation);

            simRet.ApplyDamage(attacker, zenRet, 1000f);
            Assert.AreEqual(10f, dRet.StoredCharge, 0.01f);
            Assert.AreEqual(0f, dRet.RetaliationCooldownRemaining, "Retaliation must not proc at 10 when max is 12.");
            Assert.AreEqual(4000f, attacker.Health);

            simRet.ApplyDamage(attacker, zenRet, 200f);
            Assert.AreEqual(12f, dRet.StoredCharge, 0.01f);
            Assert.AreEqual(ZenitsuTalents.RetaliationCooldown, dRet.RetaliationCooldownRemaining, 1e-4f);
            Assert.Less(attacker.Health, 4000f);
        }

        [Test]
        public void White6_FirstFormFlash_ReducesQECooldown_AndExtendsDashAndVectorRangeTo1400()
        {
            // 48x44 grid: vertical wall at cols 26..28 (x = 1664..1856). Caster at col 5, row 18 -> wall is ~1312u away with ample room north!
            var nav = BuildGrid(48, 44, flags =>
            {
                for (int r = 2; r < 42; r++)
                    for (int c = 26; c <= 28; c++)
                        flags[r * 48 + c] = 0;
            });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var start = nav.CellCenter(5, 18);
            var zen = sim.Spawn(0, start, 2000f, 350f, Loadouts.Zenitsu);
            var q = (ZenitsuQ)zen.Abilities[0];
            var e = ZenitsuE.Of(zen);
            var wallAim = new Vector2(nav.CellCenter(27, 18).X, start.Y);

            Unlock(sim, zen, ZenitsuTalents.RicochetFlash);
            Assert.AreEqual(20f, q.EffectiveCooldown(zen), 1e-4f);
            Assert.AreEqual(20f, e.EffectiveCooldown(zen), 1e-4f);
            Assert.AreEqual(1200f, q.RangeHintFor(zen), 1e-4f);
            Assert.AreEqual(1200f, e.RangeHintFor(zen), 1e-4f);
            Assert.IsFalse(q.ComputeVectorRoute(sim, zen, wallAim, MathF.PI, out _, out _, out _),
                "Wall at ~1312u is out of reach before White 6.");

            Unlock(sim, zen, ZenitsuTalents.FirstFormFlash);
            Assert.AreEqual(17.5f, q.EffectiveCooldown(zen), 1e-4f);
            Assert.AreEqual(17.5f, e.EffectiveCooldown(zen), 1e-4f);
            Assert.AreEqual(1400f, q.EffectiveDistance(zen), 1e-4f);
            Assert.AreEqual(1400f, q.RangeHintFor(zen), 1e-4f);
            Assert.AreEqual(1400f, e.EffectiveDistance(zen), 1e-4f);
            Assert.AreEqual(1400f, e.RangeHintFor(zen), 1e-4f);

            // Vector route now reaches the wall at ~1312u and bounces back another 1400u!
            Assert.IsTrue(q.ComputeVectorRoute(sim, zen, wallAim, MathF.PI * 0.75f, out var hit1, out _, out var end2));
            Assert.Greater(Vector2.Distance(hit1, end2), 1300f, "Vector leg 2 must extend to 1400u.");

            // Open-field Q and E dashes travel 1400u and start 12.5 s cooldown.
            var simOpen = new Simulation();
            var zenQ = simOpen.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var zenE = simOpen.Spawn(0, new Vector2(0f, 500f), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(simOpen, zenQ, ZenitsuTalents.FirstFormFlash);
            Unlock(simOpen, zenE, ZenitsuTalents.FirstFormFlash);
            ZenitsuD.Of(zenQ).StoredCharge = 3f;
            ZenitsuD.Of(zenE).StoredCharge = 3.9f;

            Assert.IsTrue(simOpen.Apply(zenQ, Order.Cast(0, East)));
            Assert.AreEqual(17.5f, ((ZenitsuQ)zenQ.Abilities[0]).CooldownRemaining, 1e-4f);
            Assert.IsTrue(simOpen.Apply(zenE, Order.Cast(3, new Vector2(3000f, 500f))));
            Assert.AreEqual(17.5f, ZenitsuE.Of(zenE).CooldownRemaining, 1e-4f);
            Run(simOpen, 0.8);
            Assert.AreEqual(1400f, zenQ.Position.X, 0.5f, "Full Q with White 6 must travel 1400u.");
            Assert.AreEqual(1400f, zenE.Position.X, 0.5f, "Full E with White 6 must travel 1400u.");
        }

        [Test]
        public void White7_ZigzagSurge_ReducesWCd_ExtendsRangeTo2250_AndAddsDamagePerJump()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var w = (ZenitsuW)zen.Abilities[2];

            Unlock(sim, zen, ZenitsuTalents.ZigzagSurge);
            Assert.AreEqual(17.5f, w.EffectiveCooldown(zen), 1e-4f);
            Assert.AreEqual(2250f, w.EffectiveDistance(zen), 1e-4f);
            Assert.AreEqual(2250f, w.RangeHintFor(zen), 1e-4f);
            Assert.AreEqual(0.25f, w.EffectiveDamagePerJump(zen), 1e-4f);

            var route = new List<Vector2>();
            w.BuildRoute(sim, zen, Vector2.Zero, East, Vector2.UnitX, 1f, route);
            Assert.AreEqual(w.MaxJumps, route.Count);
            Assert.AreEqual(2250f, route[route.Count - 1].X, 0.1f, "W final waypoint must reach 2250u.");

            // Place victim on final leg (index 5) and verify +0.30 x AGI per jump (base 1.65 + 5 * 0.30 = 3.15 x AGI).
            int lastSeg = route.Count - 1;
            var victim = sim.Spawn(1, Vector2.Lerp(route[lastSeg - 1], route[lastSeg], 0.5f), 5000f, 0f);
            ZenitsuD.Of(zen).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(2, East)));
            Assert.AreEqual(17.5f, w.CooldownRemaining, 1e-4f);
            for (int i = Ticks(2.5); i > 0 && zen.Dash != null; i--) sim.Step();
            float expectedMult = w.MaxDamageMultiplier + 0.25f * lastSeg;
            Assert.AreEqual(5000f - zen.Agility * expectedMult, victim.Health, 0.1f,
                "White 7 W must add +0.25 x AGI per jump.");

            // Yellow 4 no longer alters W jump damage (stays 0.20 + 0.05 = 0.25 per jump).
            Unlock(sim, zen, ZenitsuTalents.RicochetFlash);
            Assert.AreEqual(0.25f, w.EffectiveDamagePerJump(zen), 1e-4f);
        }

        [Test]
        public void White8_TempestWrath_ReducesRTFCooldowns_AndBoostsFinalDashDamageOfRAndT()
        {
            // 1. R: 25 s CD, approach unchanged (2.25), final dash boosted (+0.5625 -> 2.8125).
            var simR = new Simulation();
            var zenR = simR.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var targetR = simR.Spawn(1, new Vector2(350f, 0f), 5000f, 0f);
            var r = ZenitsuR.Of(zenR);
            var f = ZenitsuF.Of(zenR);
            Unlock(simR, zenR, ZenitsuTalents.TempestWrath, ZenitsuTalents.RicochetFlash);

            Assert.AreEqual(25f, r.EffectiveCooldown(zenR), 1e-4f);
            Assert.AreEqual(65f, f.EffectiveCooldown(zenR), 1e-4f);
            Assert.AreEqual(25f, ZenitsuT.Of(zenR).EffectiveCooldown(zenR), 1e-4f);
            Assert.AreEqual(3000f, ZenitsuT.Of(zenR).RangeHintFor(zenR), 1e-4f, "T RangeHintFor must remain CastRange (3000).");

            ZenitsuD.Of(zenR).StoredCharge = 6f;
            Assert.IsTrue(simR.Apply(zenR, Order.Cast(7, East)));
            Assert.AreEqual(25f, r.CooldownRemaining, 1e-4f);
            for (int i = Ticks(1.5); i > 0 && r.Stage == ThunderLaunchStage.Approach; i--) simR.Step();
            Assert.AreEqual(5000f - zenR.Agility * 2.25f, targetR.Health, 0.1f, "R approach dash must stay 2.25 x AGI.");
            Assert.IsFalse(targetR.IsStunned, "R must not stun while airborne.");

            float hpBeforeRFinal = targetR.Health;
            for (int i = Ticks(3.0); i > 0 && r.Stage != ThunderLaunchStage.Final; i--) simR.Step();
            Assert.AreEqual(ThunderLaunchStage.Final, r.Stage);
            Assert.AreEqual(zenR.Agility * 2.50f, r.EstimateDashHitDamage(simR, zenR, zenR.Dash, targetR), 0.05f);
            for (int i = Ticks(1.5); i > 0 && r.Stage == ThunderLaunchStage.Final; i--) simR.Step();
            Assert.AreEqual(hpBeforeRFinal - zenR.Agility * 2.50f, targetR.Health, 0.1f, "R final dash must deal 2.50 x AGI.");
            Assert.IsTrue(targetR.IsStunned, "R final dash must apply short 0.35s stun.");

            // 2. T Close finisher: 25 s CD, final dash boosted (1.6 -> 2.1625 x AGI).
            var simTC = new Simulation();
            var zenTC = simTC.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var targetTC = simTC.Spawn(1, new Vector2(250f, 0f), 10000f, 0f);
            var tC = ZenitsuT.Of(zenTC);
            Unlock(simTC, zenTC, ZenitsuTalents.TempestWrath);
            ZenitsuD.Of(zenTC).StoredCharge = 6f;

            Assert.IsTrue(simTC.Apply(zenTC, Order.CastOn(8, targetTC.Id, targetTC.Position)));
            Assert.AreEqual(25f, tC.CooldownRemaining, 1e-4f);
            for (int i = Ticks(3.0); i > 0 && tC.Stage != ThunderDanceStage.CloseWindup; i--) simTC.Step();
            float hpBeforeCloseFinal = targetTC.Health;
            for (int i = Ticks(2.0); i > 0 && tC.Stage != ThunderDanceStage.Final; i--) simTC.Step();
            Assert.AreEqual(zenTC.Agility * 1.85f, tC.EstimateDashHitDamage(simTC, zenTC, zenTC.Dash, targetTC), 0.05f);
            for (int i = Ticks(1.0); i > 0 && tC.Stage == ThunderDanceStage.Final; i--) simTC.Step();
            Assert.AreEqual(hpBeforeCloseFinal - zenTC.Agility * 1.85f, targetTC.Health, 0.1f,
                "T close final dash must deal 1.85 x AGI.");

            // 3. T Distant final dash: boosted (4.5 -> 5.0625 x AGI at full charge).
            var simTD = new Simulation();
            var zenTD = simTD.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var targetTD = simTD.Spawn(1, new Vector2(1600f, 0f), 10000f, 0f);
            var tD = ZenitsuT.Of(zenTD);
            Unlock(simTD, zenTD, ZenitsuTalents.TempestWrath);
            ZenitsuD.Of(zenTD).StoredCharge = 6f;

            Assert.IsTrue(simTD.Apply(zenTD, Order.CastOn(8, targetTD.Id, targetTD.Position)));
            for (int i = Ticks(3.0); i > 0 && tD.Stage != ThunderDanceStage.Final; i--) simTD.Step();
            Assert.AreEqual(10000f, targetTD.Health, 0.01f);
            Assert.AreEqual(zenTD.Agility * 4.75f, tD.EstimateDashHitDamage(simTD, zenTD, zenTD.Dash, targetTD), 0.05f);
            for (int i = Ticks(1.0); i > 0 && tD.Stage == ThunderDanceStage.Final; i--) simTD.Step();
            Assert.AreEqual(10000f - zenTD.Agility * 4.75f, targetTD.Health, 0.1f,
                "T distant final dash must deal 4.75 x AGI.");

            // 4. F cooldown: 75 -> 65 s.
            var simF = new Simulation();
            var zenF = simF.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            Unlock(simF, zenF, ZenitsuTalents.RicochetFlash, ZenitsuTalents.TempestWrath);
            Assert.IsTrue(simF.Apply(zenF, Order.Cast(4, Vector2.Zero)));
            Assert.IsTrue(simF.Apply(zenF, Order.Cast(2, Vector2.Zero)));
            Assert.AreEqual(65f, ZenitsuF.Of(zenF).CooldownRemaining, 1e-4f);
        }
    }
}
