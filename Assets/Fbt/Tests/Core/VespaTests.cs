using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class VespaTests
    {
        const string VespaDataDir = "Assets/Data/Resources/npc/heroes/vespa/";

        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        void RunCeil(double seconds)
        {
            int ticks = (int)Math.Ceiling(seconds * Simulation.TickRate - 1e-4);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        Unit SpawnVespa(int team = 0, float x = 0f, float y = 0f)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        Unit Dummy(int team = 1, float x = 0f, float y = 0f, float mr = 0f)
        {
            var u = sim.Spawn(team, new Vector2(x, y), 2000f, 300f);
            u.MagicResistance = mr;
            return u;
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            s.ReadState(r);
        }

        [Test]
        public void StatsAndSlots_MatchSpecAndKv()
        {
            var v = SpawnVespa();
            Assert.AreEqual(50f, v.Strength, 1e-4f);
            Assert.AreEqual(70f, v.Agility, 1e-4f);
            Assert.AreEqual(50f, v.Intelligence, 1e-4f);
            Assert.AreEqual(2000f, v.MaxHealth, 1e-4f);
            Assert.AreEqual(320f, v.MoveSpeed, 1e-4f);
            Assert.AreEqual(0.25f, v.MagicResistance, 1e-4f);

            var slots = Loadouts.Slots(Loadouts.Vespa);
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 5, 8, 6, 10, 9 }, slots.ToArray());
            Assert.IsInstanceOf<VespaQ>(v.Abilities[0]);
            Assert.IsInstanceOf<VespaQRecast>(v.Abilities[1]);
            Assert.IsInstanceOf<VespaW>(v.Abilities[2]);
            Assert.IsInstanceOf<VespaE>(v.Abilities[3]);
            Assert.IsInstanceOf<VespaEStinger>(v.Abilities[4]);
            Assert.IsInstanceOf<VespaD>(v.Abilities[5]);
            Assert.IsInstanceOf<VespaT>(v.Abilities[6]);
            Assert.IsInstanceOf<VespaTReturn>(v.Abilities[7]);
            Assert.IsInstanceOf<VespaF>(v.Abilities[8]);
            Assert.IsInstanceOf<VespaCombo>(v.Abilities[9]);
            Assert.IsInstanceOf<VespaGuard>(v.Abilities[10]);
            Assert.IsInstanceOf<VespaGuardRecast>(v.Abilities[11]);
            Assert.IsFalse(sim.IsSlotVisible(v, 10), "T slot (VespaGuard) stays hidden until Cautious Movement talent is learned.");
        }

        [Test]
        public void Q_ChaincleaveAndRecast_PierceLineApplyTremorAndDashOpposite()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e1 = Dummy(1, 200f, 0f);
            var e2 = Dummy(1, 700f, 0f);
            var q = (VespaQ)v.Abilities[0];

            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            Run(0.05);
            Assert.IsNull(v.Dash, "0.1s castpoint before Q1 dash launches");
            RunCeil(0.06);

            Assert.IsNotNull(v.Dash, "Q1 dash should launch after 0.1s castpoint");
            Assert.AreEqual(10f, q.CooldownRemaining, 0.1f, "Q1 cooldown starts on Q1 execute");
            Assert.IsTrue(q.RecastOpen);
            Assert.AreSame(v.Abilities[1], sim.ActiveForm(v, 0));

            Run(0.35);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(800f, v.Position.X, 1f);
            float expectedQ1 = 70f * q.DamageMultiplier;
            Assert.AreEqual(2000f - expectedQ1, e1.Health, 1e-2f);
            Assert.AreEqual(2000f - expectedQ1, e2.Health, 1e-2f);
            Assert.AreEqual(1, TremorModifier.Of(e1)?.Stacks);
            Assert.AreEqual(1, TremorModifier.Of(e2)?.Stacks);

            // Q2 ignores cursor direction and dashes opposite to Q1 (-X).
            var eBack = Dummy(1, 350f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(1200f, 500f))));
            Assert.IsNotNull(v.Dash, "Q2 recast is instant");
            Run(0.35);
            Assert.AreEqual(0f, v.Position.X, 2f);
            Assert.IsFalse(q.RecastOpen);
            Assert.AreSame(q, sim.ActiveForm(v, 0));
            Assert.AreEqual(2000f - expectedQ1 * 2f, e1.Health, 1e-2f);
            Assert.AreEqual(2000f - expectedQ1, eBack.Health, 1e-2f);
            Assert.AreEqual(2, TremorModifier.Of(e1)?.Stacks);
            Assert.AreEqual(1, TremorModifier.Of(eBack)?.Stacks);
        }

        [Test]
        public void Q_StopsAtWalls_AndRecastExpiresAfterThreeSeconds()
        {
            var flags = new byte[12 * 4];
            var zones = new byte[12 * 4];
            var heights = new float[24 * 8];
            for (int i = 0; i < flags.Length; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            for (int r = 0; r < 4; r++) flags[r * 12 + 6] = 0; // Wall at x = 384..448
            sim.Nav = MapNavGrid.Create(12, 4, 64f, 0f, 0f, 24, 8, 32f, flags, zones, heights);

            var v = SpawnVespa(0, 128f, 128f);
            var q = (VespaQ)v.Abilities[0];
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 128f))));
            RunCeil(0.5);
            Assert.Less(v.Position.X, 386f, "Q1 must stop at wall, not pass through");
            Assert.IsTrue(q.RecastOpen);

            Run(3.1);
            Assert.IsFalse(q.RecastOpen);
            Assert.AreSame(q, sim.ActiveForm(v, 0));
        }

        [Test]
        public void W_HasChargesShieldAndDelayedPoke_WithoutRootOrLock()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = Dummy(1, 450f, 0f);
            var w = (VespaW)v.Abilities[2];
            Assert.AreEqual((3, 3), w.SlotCounter(v));

            // Cast W toward x=500 -> clamps to 375 over 0.3s, LVL 1 shield active during dash.
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(500f, 0f))));
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual((2, 3), w.SlotCounter(v));
            Assert.AreEqual(0.5f, w.CooldownRemaining, 1e-3f);
            var shield = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault();
            Assert.IsNotNull(shield);
            Assert.AreEqual(1, shield.Level);
            Assert.AreEqual(ParryKind.None, shield.Parry);
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(v, 1, Vector2.UnitX, v.Position, false, out _));

            // Dash finishes at 0.3s -> shield removed, closest enemy within 300 acquired for 0.1s poke.
            RunCeil(0.3);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(375f, v.Position.X, 1f);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(), "W shield ends when dash finishes");
            Assert.AreEqual(0f, v.LockRemaining, 1e-5f, "W must not apply control lock");
            Assert.AreEqual(enemy.Id, w.PendingStrikeTargetId);
            Assert.AreEqual(2000f, enemy.Health, 1e-4f, "damage lands after 0.1s delay");

            RunCeil(0.11);
            float expectedW = 70f * w.DamageMultiplier;
            Assert.AreEqual(2000f - expectedW, enemy.Health, 1e-2f);
            Assert.AreEqual(1, TremorModifier.Of(enemy)?.Stacks);
            Assert.IsFalse(enemy.IsStunned, "W does not stun/root");
            Assert.AreEqual(0f, v.LockRemaining, 1e-5f);

            // Drain remaining 2 charges respecting 0.5s cast cooldown and verify charge restore over 7.5s.
            for (int c = 0; c < 2; c++)
            {
                Run(0.55);
                Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(100f, 0f))));
            }
            Assert.AreEqual(0, w.Charges);
            var (rem, total) = w.ChargeCooldown;
            Assert.Greater(rem, 0f, "exhausted W should report remaining charge restore time");
            Assert.AreEqual(w.ChargeRestoreTime, total, 1e-4f);
            Run(0.6);
            Assert.IsFalse(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(100f, 0f))), "cannot cast W at 0 charges");

            Run(7.6);
            Assert.GreaterOrEqual(w.Charges, 1, "at least 1 charge restored after 7.5s");
        }

        [Test]
        public void W_StunCancelsPendingPoke()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = Dummy(1, 450f, 0f);
            var w = (VespaW)v.Abilities[2];

            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(500f, 0f))));
            RunCeil(0.3);
            Assert.AreEqual(enemy.Id, w.PendingStrikeTargetId);

            sim.ApplyModifier<StunModifier>(v, enemy, 0.5f);
            sim.Step();
            Assert.AreEqual(-1, w.PendingStrikeTargetId);

            Run(0.2);
            Assert.AreEqual(2000f, enemy.Health, 1e-4f, "stunned Vespa must not land delayed W poke");
        }

        [Test]
        public void W_RapidRecast_AlwaysLandsPendingPokeUnlessStunned()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = Dummy(1, 350f, 0f);
            var w = (VespaW)v.Abilities[2];
            sim.Wtf = true;

            // Cast W #1 and immediately buffer W #2 during the dash; W #2 launches 1 tick after W #1 finishes
            // and must NOT wipe W #1's pending 0.1s poke while Vespa is unstunned.
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(150f, 0f))));
            Run(0.15);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(200f, 0f))));
            RunCeil(0.16); // W #1 finishes, schedules poke #1
            Assert.AreEqual(enemy.Id, w.PendingStrikeTargetId);
            sim.Step(); // buffered W #2 starts its dash
            Assert.IsNotNull(v.Dash, "W #2 dash should start immediately in WTF");
            Assert.AreEqual(enemy.Id, w.PendingStrikeTargetId, "recasting W must preserve pending poke #1");

            RunCeil(0.12); // poke #1 lands mid-W#2 dash
            float expectedOne = 70f * w.DamageMultiplier;
            Assert.AreEqual(2000f - expectedOne, enemy.Health, 1e-2f, "first W poke must land despite rapid W recast");

            RunCeil(0.35); // W #2 finishes and lands poke #2
            Assert.AreEqual(2000f - expectedOne * 2f, enemy.Health, 1e-2f, "second W poke must also land");
            Assert.AreEqual(2, TremorModifier.Of(enemy)?.Stacks);
        }

        [Test]
        public void W_RaisedSearchRadius_HitsWithin450AndSkipsBeyond()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var w = (VespaW)v.Abilities[2];
            Assert.AreEqual(450f, w.StrikeSearchRadius, 1e-3f);

            // Dash lands at x=375; enemy at x=790 is 415u away (within 450u) -> acquired & struck.
            var midRange = Dummy(1, 790f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(500f, 0f))));
            RunCeil(0.3);
            Assert.AreEqual(midRange.Id, w.PendingStrikeTargetId);
            RunCeil(0.11);
            Assert.Less(midRange.Health, 2000f);

            // Second dash from x=375 back to x=0; enemy at x=790 is now 790u away (>450u) -> not acquired.
            Run(0.5);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(-500f, 0f))));
            RunCeil(0.3);
            Assert.AreEqual(-1, w.PendingStrikeTargetId);
        }

        [Test]
        public void E_ArcHitsFrontOnly_ResetsOnOtherBasics_AndSwapsToStingerAtThreeStacks()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var front = Dummy(1, 330f, 0f);
            var side = Dummy(1, -40f, 260f);
            var behind = Dummy(1, -150f, 0f);
            var e = (VespaE)v.Abilities[3];
            var stinger = (VespaEStinger)v.Abilities[4];

            // Cast 1: 0.1s castpoint -> strikes wide 220 deg / 360u arc in +X (including wide flank), nudges forward ~90u, skips behind.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(200f, 0f))));
            Assert.AreSame(e, v.Casting, "E now has 0.1s castpoint");
            Assert.AreEqual(2000f, front.Health, 1e-2f, "damage lands after 0.1s castpoint");
            RunCeil(0.11);
            float expectedE = 70f * e.DamageMultiplier;
            Assert.AreEqual(2000f - expectedE, front.Health, 1e-2f);
            Assert.AreEqual(2000f - expectedE, side.Health, 1e-2f);
            Assert.AreEqual(2000f, behind.Health, 1e-2f);
            Assert.Greater(e.CooldownRemaining, 6.8f);
            Assert.AreEqual(1, e.HarpoonStacks);
            Assert.AreEqual(1, YellowHarpoonModifier.Of(v)?.Stacks);
            Assert.AreEqual(1, TremorModifier.Of(front)?.Stacks);
            RunCeil(0.10);
            Assert.AreEqual(90f, v.Position.X, 4f, "E nudges Vespa slightly forward");

            // Pressing W resets E cooldown -> immediate E cast 2 refreshes stack duration to 3s.
            Run(1.9);
            Assert.AreEqual(1, e.HarpoonStacks);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(10f, 0f)))); // W resets E CD
            Assert.AreEqual(0f, e.CooldownRemaining, 1e-5f);
            RunCeil(0.32);

            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(300f, 0f))));
            RunCeil(0.11);
            Assert.AreEqual(2, e.HarpoonStacks);
            Assert.AreEqual(3f, e.HarpoonStacksRemaining, 0.08f);

            // Casting Q1 resets E CD too -> E cast 3 reaches 3 stacks and transforms E to Yellow Apic Stinger.
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(200f, 0f))));
            RunCeil(0.15);
            Assert.AreEqual(0f, e.CooldownRemaining, 1e-5f);
            Run(0.35);

            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(400f, 0f))));
            RunCeil(0.11);
            Assert.AreEqual(3, e.HarpoonStacks);
            Assert.AreSame(stinger, sim.ActiveForm(v, 3));

            // Wait 3.1s without casting E2 -> stacks expire and revert back to Flashburst Blade.
            Run(3.1);
            Assert.AreEqual(0, e.HarpoonStacks);
            Assert.IsNull(YellowHarpoonModifier.Of(v));
            Assert.AreSame(e, sim.ActiveForm(v, 3));
        }

        [Test]
        public void E2_YellowApicStinger_HasLvl1ShieldInPrepAndLvl1DashWithBurst()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e = (VespaE)v.Abilities[3];
            var stinger = (VespaEStinger)v.Abilities[4];

            // Build 3 E stacks via W resets before spawning the E2 test target.
            for (int s = 0; s < 3; s++)
            {
                if (s > 0)
                {
                    Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(5f, 0f))));
                    RunCeil(0.52);
                }
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.11);
            }
            RunCeil(0.10);
            Assert.AreSame(stinger, sim.ActiveForm(v, 3));

            var target = Dummy(1, v.Position.X + 350f, 0f);

            // Put 2 Tremor stacks manually before E2, so E2's +5 yields 7 stacks -> 1.4s stun.
            VespaD.ApplyTremor(sim, v, target, 2);

            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(600f, 0f))));
            Assert.AreSame(stinger, v.Casting);
            Assert.AreEqual(3, e.HarpoonStacks, "Yellow Harpoon stacks stay intact during E2 prep until dash launch");
            Assert.IsNotNull(YellowHarpoonModifier.Of(v));
            var prepShield = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault();
            Assert.IsNotNull(prepShield);
            Assert.AreEqual(1, prepShield.Level, "E2 prep grants LVL 1 shield");

            Run(0.45);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(3, e.HarpoonStacks, "stacks must not be consumed before dash starts");
            RunCeil(0.06);
            Assert.IsNotNull(v.Dash, "E2 dash starts at 0.5s");
            Assert.AreEqual(0, e.HarpoonStacks, "Yellow Harpoon stacks are consumed when E2 dash launches");
            Assert.IsNull(YellowHarpoonModifier.Of(v));
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(), "prep shield cleared on dash launch");
            Assert.AreEqual(1, v.Dash.Params.Level);

            for (int tick = 0; tick < 20 && TremorModifier.Of(target) != null; tick++) sim.Step();
            Assert.IsNull(TremorModifier.Of(target), "immediate Tremor Burst consumes all Tremor stacks");
            Assert.IsTrue(target.IsStunned);
            Assert.AreEqual(1.4f, target.MaxStunRemaining, 0.05f, "7 stacks * 0.2s = 1.4s stun");
            Run(0.2);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(2000f - 70f * stinger.DamageMultiplier, target.Health, 1e-2f);

            // Also verify stun interrupts prep and removes LVL 1 shield.
            Run(7.6);
            for (int s = 0; s < 3; s++)
            {
                Run(0.55);
                if (s > 0)
                {
                    Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(5f, 0f))));
                    RunCeil(0.32);
                }
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.11);
            }
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(300f, 0f))));
            Assert.IsNotNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault());
            sim.ApplyModifier<StunModifier>(v, target, 0.2f);
            sim.Step();
            Assert.IsNull(v.Casting);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault());
        }

        [Test]
        public void E2_LenCancelDuringPrep_PreservesYellowHarpoonStacks()
        {
            var v = SpawnVespa(0, 0f, 0f);
            sim.SpawnMaster(v, Loadouts.Len);
            var e = (VespaE)v.Abilities[3];
            var stinger = (VespaEStinger)v.Abilities[4];

            for (int s = 0; s < 3; s++)
            {
                if (s > 0)
                {
                    Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(5f, 0f))));
                    RunCeil(0.52);
                }
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.11);
            }
            RunCeil(0.10);
            Assert.AreEqual(3, e.HarpoonStacks);
            Assert.AreSame(stinger, sim.ActiveForm(v, 3));

            // Start E2 prep, then cancel via Move (Len order cancel) before dash launches.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(600f, 0f))));
            Assert.AreSame(stinger, v.Casting);
            Run(0.2);
            Assert.IsTrue(sim.Apply(v, Order.Move(v.Position + new Vector2(0f, 300f))));
            Assert.IsNull(v.Casting, "Len must cancel E2 prep on Move");
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(), "cancelled prep removes LVL 1 shield");
            Assert.AreEqual(3, e.HarpoonStacks, "Len cancelling E2 prep must preserve all 3 Yellow Harpoon stacks");
            Assert.IsNotNull(YellowHarpoonModifier.Of(v));
            Assert.AreSame(stinger, sim.ActiveForm(v, 3), "slot must stay Yellow Apic Stinger after Len cancel");

            // Re-casting E2 immediately succeeds and consumes stacks only on dash launch.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(600f, 0f))));
            RunCeil(0.52);
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual(0, e.HarpoonStacks);
        }

        [Test]
        public void D_Tremor_CapsAtTen_RefreshesDuration_DispelsAndCapsBurstStunAtTwoSeconds()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var target = Dummy(1, 200f, 0f);

            VespaD.ApplyTremor(sim, v, target, 6);
            Assert.AreEqual(6, TremorModifier.Of(target).Stacks);
            Run(5.0);
            Assert.AreEqual(4f, TremorModifier.Of(target).Remaining, 0.1f);

            VespaD.ApplyTremor(sim, v, target, 8);
            Assert.AreEqual(10, TremorModifier.Of(target).Stacks, "capped at 10 stacks");
            Assert.AreEqual(9f, TremorModifier.Of(target).Remaining, 0.1f, "duration refreshed to 9s");

            float stun = VespaD.TriggerTremorBurst(sim, v, target);
            Assert.AreEqual(2.0f, stun, 1e-4f);
            Assert.IsNull(TremorModifier.Of(target));
            Assert.AreEqual(2.0f, target.MaxStunRemaining, 0.05f);

            // Dispel removes Tremor; unbursted Tremor expires after 9s.
            VespaD.ApplyTremor(sim, v, target, 3);
            sim.Dispel(target, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(TremorModifier.Of(target));

            VespaD.ApplyTremor(sim, v, target, 3);
            Run(9.1);
            Assert.IsNull(TremorModifier.Of(target));
        }

        [Test]
        public void T_HarpoonImpalement_MissVanishes_HitImpalesAndRipReturnDamagesLineAndBursts()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var t = (VespaT)v.Abilities[6];
            var tRet = (VespaTReturn)v.Abilities[7];
            Assert.AreEqual(1500f, t.ProjectileRange, 1e-3f);
            Assert.AreEqual(4200f, t.ProjectileSpeed, 1e-3f);
            Assert.AreEqual(6000f, t.ReturnSpeed, 1e-3f);

            // 1. Miss -> projectile reaches 1500 at 4200 speed (~0.36s) and vanishes back to InHand.
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(0.31);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, t.State);
            Assert.AreEqual(26f, t.CooldownRemaining, 0.2f);
            Run(0.5);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);

            // Reset CD with WTF toggle for hit/return test.
            sim.Wtf = true;
            sim.Wtf = false;

            // 2. Hit impaled victim at 1300u (beyond old 1000 range) + intermediate enemy on return line.
            var impaled = Dummy(1, 1300f, 0f);
            var midEnemy = Dummy(1, 650f, 400f);
            VespaD.ApplyTremor(sim, v, impaled, 4);

            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1300f, 0f))));
            RunCeil(0.31);
            for (int tick = 0; tick < 25 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State);
            Assert.AreEqual(impaled.Id, t.ImpaledTargetId);
            Assert.AreSame(tRet, sim.ActiveForm(v, 6));
            Assert.IsTrue(t.HasTargetMark(v, impaled.Id, out _));
            // Throw hit: 4 pre-existing + 1 applied = 5 stacks -> 1.0s stun consumed!
            float expectedThrowDmg = 70f * t.ThrowDamageMultiplier;
            Assert.AreEqual(2000f - expectedThrowDmg, impaled.Health, 1e-2f);
            Assert.IsNull(TremorModifier.Of(impaled));
            Assert.IsTrue(impaled.IsStunned);
            Assert.AreEqual(1.0f, impaled.MaxStunRemaining, 0.05f);

            // Wait out initial stun, stack 3 more Tremor on impaled, verify recast rejected > 2000.
            Run(1.1);
            Assert.IsFalse(impaled.IsStunned);
            VespaD.ApplyTremor(sim, v, impaled, 3);
            v.Position = new Vector2(-900f, 0f); // distance = 2200 > 2000
            Assert.IsFalse(sim.Apply(v, Order.Cast(6, Vector2.Zero)), "T2 rejected beyond 2000 range");
            v.Position = new Vector2(0f, 0f);

            // Move Vespa sideways slightly to verify fast 6000u/s return homes dynamically onto Vespa while hitting midEnemy.
            midEnemy.Position = new Vector2(650f, 30f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Assert.AreEqual(VespaHarpoonState.ReturningWithDamage, t.State);
            // Impaled victim got return damage + 1 Tremor + Tremor Burst (3 + 1 = 4 stacks -> 0.8s stun).
            float expectedRetDmg = 70f * t.ReturnDamageMultiplier;
            Assert.AreEqual(2000f - expectedThrowDmg - expectedRetDmg, impaled.Health, 1e-2f);
            Assert.IsTrue(impaled.IsStunned);
            Assert.AreEqual(0.8f, impaled.MaxStunRemaining, 0.05f);

            // At 6000 u/s, 1300u returns in ~0.22s (well under 0.25s).
            Run(0.25);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.AreEqual(2000f - expectedRetDmg, midEnemy.Health, 1e-2f, "midEnemy on return line takes damage");
            Assert.AreEqual(1, TremorModifier.Of(midEnemy)?.Stacks);
        }

        [Test]
        public void T_ExpiryAfterFiveSeconds_ReturnsHarmlessly()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var impaled = Dummy(1, 600f, 0f);
            var mid = Dummy(1, 300f, 400f);
            var t = (VespaT)v.Abilities[6];

            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(600f, 0f))));
            RunCeil(0.31);
            RunCeil(0.25);
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State);
            Assert.AreEqual(impaled.Id, t.ImpaledTargetId);
            float hpAfterHit = impaled.Health;

            // Let 5s impalement expire without recasting; place mid on the harmless return path.
            mid.Position = new Vector2(300f, 0f);
            Run(5.05);
            Assert.IsTrue(t.State == VespaHarpoonState.ReturningHarmless || t.State == VespaHarpoonState.InHand);
            Run(0.4);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.AreEqual(hpAfterHit, impaled.Health, 1e-3f, "no return damage on expiry");
            Assert.AreEqual(2000f, mid.Health, 1e-3f, "no return line damage on expiry");
        }

        [Test]
        public void Snapshot_RoundTripsAllVespaState()
        {
            var server = new Simulation();
            var v = server.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Vespa);
            var enemy = server.Spawn(1, new Vector2(650f, 0f), 2000f, 300f);

            // Trigger Q recast window, W charge spend, E stack, Tremor on enemy, and T impalement.
            Assert.IsTrue(server.Apply(v, Order.Cast(0, new Vector2(300f, 0f))));
            for (int i = 0; i < Ticks(0.4); i++) server.Step();

            Assert.IsTrue(server.Apply(v, Order.Cast(3, new Vector2(600f, 0f))));
            for (int i = 0; i < Ticks(0.11); i++) server.Step();
            Assert.IsTrue(server.Apply(v, Order.Cast(2, new Vector2(300f, 0f))));
            for (int i = 0; i < Ticks(0.32); i++) server.Step();

            Assert.IsTrue(server.Apply(v, Order.Cast(6, enemy.Position)));
            for (int i = 0; i < Ticks(0.6); i++) server.Step();

            VespaD.ApplyTremor(server, v, enemy, 4);

            var bytes = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mv = mirror.GetUnit(0);
            var me = mirror.GetUnit(1);
            Assert.IsTrue(((VespaQ)mv.Abilities[0]).RecastOpen);
            Assert.AreEqual(2, VespaW.Of(mv).Charges);
            Assert.AreEqual(1, VespaE.Of(mv).HarpoonStacks);
            Assert.AreEqual(1, YellowHarpoonModifier.Of(mv)?.Stacks);
            Assert.AreEqual(4, TremorModifier.Of(me)?.Stacks);
            Assert.AreEqual(VespaHarpoonState.Impaled, VespaT.Of(mv).State);
            Assert.AreEqual(me.Id, VespaT.Of(mv).ImpaledTargetId);

            // Also round-trip ReturningWithDamage active projectile state.
            Assert.IsTrue(server.Apply(v, Order.Cast(6, Vector2.Zero)));
            server.Step();
            var bytesRet = Snapshot(server);
            Restore(mirror, bytesRet);
            CollectionAssert.AreEqual(bytesRet, Snapshot(mirror));
            Assert.AreEqual(VespaHarpoonState.ReturningWithDamage, VespaT.Of(mirror.GetUnit(0)).State);
        }

        [Test]
        public void F_LightningFast_FixesSpeed_BuildsStacks_ReTriggersMoveBurst_AndExecutesLvl1Flurry()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var f = VespaF.Of(v);
            Assert.IsNotNull(f);

            // 1.0s castpoint, 32s cooldown.
            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            Assert.AreSame(f, v.Casting);
            Run(0.5);
            Assert.IsFalse(f.BuffActive, "buff starts only after 1.0s castpoint");
            RunCeil(0.52);

            Assert.IsTrue(f.BuffActive);
            Assert.AreEqual(32f, f.CooldownRemaining, 0.1f);
            Assert.AreEqual(1500f, v.CurrentMoveSpeed, 1e-3f);

            // Non-dispellable and immune to slows.
            sim.ApplyModifier<HeavySlashSlowModifier>(v, v, 2f);
            Assert.AreEqual(1500f, v.CurrentMoveSpeed, 1e-3f, "Lightning Fast move speed must not be reduced by slows");
            sim.Dispel(v, strong: true, buffs: true, debuffs: false);
            Assert.IsNotNull(LightningFastModifier.Of(v), "Lightning Fast must not be dispelled");

            // First movement triggers movement burst.
            Assert.AreEqual(-1, f.LastMoveBurstTick);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(600f, 0f))));
            Run(0.15);
            long firstBurst = f.LastMoveBurstTick;
            Assert.Greater(firstBurst, 0);

            // Finish moving to x=600 (1 stack = 400u at 1500 speed takes 0.4s total), stand still >= 0.5s, then move again -> burst re-triggers.
            Run(0.35);
            Assert.AreEqual(1, f.Stacks);
            Run(0.55); // standing still >= 0.5s
            Assert.AreEqual(firstBurst, f.LastMoveBurstTick);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(1800f, 0f))));
            Run(0.15);
            Assert.Greater(f.LastMoveBurstTick, firstBurst, "moving after standing >= 0.5s must re-trigger start-dash burst");

            // Keep running to reach 3 stacks (total >= 1200u traveled; 750u more at 1500 speed = 0.5s).
            Run(0.45);
            Assert.GreaterOrEqual(f.Stacks, 3);
            Assert.Less(f.Stacks, 5);
            int expectedPasses = f.Stacks;

            // Spawn enemy within 100u + second enemy behind them on the line.
            var target = Dummy(1, v.Position.X + 70f, 0f);
            var lineAlly = Dummy(1, v.Position.X + 200f, 0f);

            // Next tick triggers flurry: consumes all stacks, ends speed buff, launches LVL 1 dash passes.
            sim.Step();
            Assert.IsFalse(f.BuffActive, "triggering flurry ends the speed buff");
            Assert.IsNull(LightningFastModifier.Of(v));
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual(1, v.Dash.Params.Level);

            // Let all passes complete (including 0.1s pauses between passes; 3-4 stacks must NOT trigger the 5-hit finisher).
            Run(1.2);
            Assert.IsNull(v.Dash);
            Assert.IsFalse(f.FlurryActive);
            Assert.Less(expectedPasses, 5);
            Assert.AreEqual(-1, f.LastFinisherTick, "finisher requires all 5 passes");
            float expectedTotalDmg = expectedPasses * 70f * f.DamageMultiplier;
            Assert.AreEqual(2000f - expectedTotalDmg, target.Health, 1e-2f, $"target should take {expectedPasses} passes of damage");
            Assert.AreEqual(expectedPasses, TremorModifier.Of(target)?.Stacks);
            Assert.Less(lineAlly.Health, 2000f, "other enemies on the narrow line must also be hit");
        }

        [Test]
        public void F_LightningFast_FiveStacks_CarvesOrbitalPasses_PausesToTurn_AndTriggersFinisherWithTremorBurst()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var f = VespaF.Of(v);
            Assert.IsNotNull(f);
            Assert.AreEqual(8400f, f.DashSpeed, 1e-3f);
            Assert.AreEqual(0.1f, f.PassPauseDuration, 1e-4f);

            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.02);
            Assert.IsTrue(f.BuffActive);

            // Run 2100u at 1500 speed (~1.4s < 3.0s buff) to cap at 5 stacks.
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(2200f, 0f))));
            Run(1.45);
            Assert.IsTrue(f.BuffActive);
            Assert.AreEqual(5, f.Stacks);

            var target = Dummy(1, v.Position.X + 70f, 0f);
            var passDirs = new System.Collections.Generic.List<Vector2>();
            long seenPass = -1;
            int pauseTicks = 0;
            bool checkedPauseSnapshot = false;
            for (int tick = 0; tick < 120; tick++)
            {
                sim.Step();
                if (f.LastPassTick != seenPass && f.LastPassTick >= 0)
                {
                    seenPass = f.LastPassTick;
                    passDirs.Add(f.LastPassDir);
                }
                if (f.PassPauseRemaining > 1e-4f)
                {
                    pauseTicks++;
                    Assert.IsNull(v.Dash, "Vespa must stand still during the 0.1s inter-pass pause");
                    Assert.IsTrue(f.FlurryActive);
                    Assert.IsFalse(sim.Apply(v, Order.Move(new Vector2(9000f, 9000f))), "orders blocked during inter-pass turn pause");
                    if (!checkedPauseSnapshot)
                    {
                        checkedPauseSnapshot = true;
                        var bytes = Snapshot(sim);
                        var mirror = new Simulation(isAuthority: false);
                        Restore(mirror, bytes);
                        CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                        Assert.AreEqual(f.PassPauseRemaining, VespaF.Of(mirror.GetUnit(0)).PassPauseRemaining, 1e-5f);
                    }
                }
                if (f.LastFinisherTick >= 0) break;
            }

            Assert.IsNull(v.Dash);
            Assert.IsFalse(f.FlurryActive);
            Assert.AreEqual(5, passDirs.Count, "must execute all 5 passes");
            Assert.GreaterOrEqual(pauseTicks, 20, "4 inter-pass pauses of 0.1s should span ~24 ticks");
            Assert.IsTrue(checkedPauseSnapshot);

            // Orbital progression: later passes rotate noticeably away from the initial pass axis.
            float minAbsDot = 1f;
            for (int i = 1; i < passDirs.Count; i++)
                minAbsDot = Math.Min(minAbsDot, Math.Abs(Vector2.Dot(passDirs[0], passDirs[i])));
            Assert.Less(minAbsDot, 0.70f, "orbital passes should sweep wide angles around the target");

            // 5 passes (5 * 1.5 * 70 = 525) + 5-hit finisher (2.5 * 70 = 175) = 700 total damage + Tremor Burst (5 stacks -> 1.0s stun).
            float expectedDmg = 5 * 70f * f.DamageMultiplier + 70f * f.FinisherDamageMultiplier;
            Assert.AreEqual(2000f - expectedDmg, target.Health, 1e-2f);
            Assert.Greater(f.LastFinisherTick, 0);
            Assert.AreEqual(target.Id, f.LastFinisherTargetId);
            Assert.IsNull(TremorModifier.Of(target), "Tremor Burst must consume all Tremor stacks");
            Assert.IsTrue(target.IsStunned, "5-hit finisher Tremor Burst must stun the target");
            Assert.AreEqual(1.0f, target.MaxStunRemaining, 0.05f);
        }

        [Test]
        public void F_LightningFast_FiveStacks_TargetDiesMidFlurry_StillStrikesLightningAtLastTargetPosition()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var f = VespaF.Of(v);

            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.02);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(2200f, 0f))));
            Run(1.45);
            Assert.AreEqual(5, f.Stacks);

            // Low-HP target dies on pass 3 (each pass deals 66.5 dmg), well before pass 5 completes.
            var deathPos = new Vector2(v.Position.X + 70f, 0f);
            var target = sim.Spawn(1, deathPos, 150f, 300f);

            int passes = 0;
            long seenPass = -1;
            bool verifiedDeadSnapshot = false;
            for (int tick = 0; tick < 120; tick++)
            {
                sim.Step();
                if (f.LastPassTick != seenPass && f.LastPassTick >= 0)
                {
                    seenPass = f.LastPassTick;
                    passes++;
                }
                if (!target.IsAlive && f.PassPauseRemaining > 1e-4f && !verifiedDeadSnapshot)
                {
                    verifiedDeadSnapshot = true;
                    // Move dead target away to prove finisher uses cached death spot, not post-death relocation.
                    target.Position = new Vector2(9999f, 9999f);
                    var bytes = Snapshot(sim);
                    var mirror = new Simulation(isAuthority: false);
                    Restore(mirror, bytes);
                    CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                }
                if (f.LastFinisherTick >= 0) break;
            }

            Assert.IsFalse(target.IsAlive);
            Assert.AreEqual(5, passes, "Vespa must still complete all 5 passes after target dies");
            Assert.IsTrue(verifiedDeadSnapshot);
            Assert.Greater(f.LastFinisherTick, 0, "5-stack finisher lightning must still strike when target died mid-flurry");
            Assert.AreEqual(-1, f.LastFinisherTargetId);
            Assert.AreEqual(deathPos.X, f.LastFinisherPos.X, 1e-2f);
            Assert.AreEqual(deathPos.Y, f.LastFinisherPos.Y, 1e-2f);
        }

        [Test]
        public void F_LightningFast_FlurryDashesPassThroughWallsAndSettle()
        {
            var flags = new byte[20 * 6];
            var zones = new byte[20 * 6];
            var heights = new float[40 * 12];
            for (int i = 0; i < flags.Length; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            // Wall barrier at x = 640..704 (col 10, rows 0..4) right behind the target (row 5 keeps arena connected).
            for (int r = 0; r < 5; r++) flags[r * 20 + 10] = 0;
            sim.Nav = MapNavGrid.Create(20, 6, 64f, 0f, 0f, 40, 12, 32f, flags, zones, heights);

            var v = SpawnVespa(0, 128f, 192f);
            var f = VespaF.Of(v);
            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.02);
            Assert.IsTrue(f.BuffActive);

            // Build 3 stacks running back and forth on the left side of the wall, ending near x=560.
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(560f, 192f))));
            Run(0.35);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(128f, 192f))));
            Run(0.35);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(560f, 192f))));
            Run(0.35);
            Assert.GreaterOrEqual(f.Stacks, 3);

            // Enemy just in front of the wall (x=600) so pass #1 must cross through the wall (x=640..704) to ~960.
            var target = Dummy(1, 600f, 192f);
            sim.Step();
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, v.Dash.Params.TerrainMode);

            // Step until pass #1 finishes (pause begins) and confirm Vespa crossed the wall to the far side.
            for (int tick = 0; tick < 20 && v.Dash != null; tick++) sim.Step();
            Assert.Greater(v.Position.X, 720f, "F flurry dash must pass through walls instead of stopping");
            Assert.IsTrue(sim.Nav.IsTraversable(v.Position.X, v.Position.Y), "Vespa must settle on walkable terrain");
            Assert.Less(target.Health, 2000f);
        }

        [Test]
        public void F_LightningFast_TriggersImmediatelyAfterQDashWithinRaisedRadius()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var f = VespaF.Of(v);
            Assert.AreEqual(175f, f.TriggerRadius, 1e-3f);

            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.02);
            Assert.IsTrue(f.BuffActive);

            // Travel 600u by walking (1 stack, +200u accum); Q dash (800u) will add +2 stacks -> 3 stacks total!
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(600f, 0f))));
            Run(0.42);
            Assert.AreEqual(1, f.Stacks);

            // Enemy sits 150u past Q's landing point (x = 600 + 800 + 150 = 1550: beyond old 100u, inside new 175u).
            var enemy = Dummy(1, 1550f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(1550f, 0f))));
            RunCeil(0.11); // Q castpoint finishes -> Q dash launches
            Assert.IsNotNull(v.Dash);
            Assert.IsInstanceOf<VespaQ>(v.Abilities[v.Dash.AbilityIndex]);
            // Buffer a Move away during Q dash: F must still trigger immediately on the exact tick Q ends!
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(0f, 0f))));

            bool triggeredRightAfterQ = false;
            for (int tick = 0; tick < 30; tick++)
            {
                sim.Step();
                if (v.Dash != null && v.Abilities[v.Dash.AbilityIndex] is VespaF)
                {
                    triggeredRightAfterQ = true;
                    break;
                }
            }
            Assert.IsTrue(triggeredRightAfterQ, "F flurry must trigger immediately on the tick Q finishes near an enemy");
            Assert.IsFalse(f.BuffActive);
            Assert.AreEqual(3, f.TotalPasses);

            Run(0.8);
            Assert.IsFalse(f.FlurryActive);
            float expectedF = 3 * 70f * f.DamageMultiplier;
            Assert.LessOrEqual(enemy.Health, 2000f - expectedF + 1e-2f);
        }

        [Test]
        public void D_ShinAndMang_FullCycle_ChargeShinDrainDualMangOutOfCombatAndSnapshot()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = Dummy(1, 300f, 0f);
            var d = VespaD.Of(v);
            var w = VespaW.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];
            Assert.IsNotNull(d);
            float baseAgi = v.Agility;
            float baseSpeed = v.CurrentMoveSpeed;
            Assert.AreEqual(70f, baseAgi, 1e-3f);
            Assert.AreEqual(320f, baseSpeed, 1e-3f);

            // Base state: Charging, 0/1500 bar, no Shin/Mang, base LVLs (Q/Q2/W/E=0, E2/T/T2/F=1, G=2).
            Assert.IsTrue(sim.TryGetResourceBar(v, out var bar));
            Assert.AreEqual(ResourceBarStyle.Shin, bar.Style);
            Assert.AreEqual(0f, bar.Value, 1e-3f);
            Assert.AreEqual(1500f, bar.Max, 1e-3f);
            Assert.AreEqual(VespaShinPhase.Charging, d.ShinPhase);
            Assert.IsNull(ShinModifier.Of(v));
            Assert.IsNull(MangModifier.Of(v));
            Assert.AreEqual(0, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[1].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[2].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[3].EffectiveCombatLevel(v));
            Assert.AreEqual(1, v.Abilities[4].EffectiveCombatLevel(v));
            Assert.AreEqual(1, v.Abilities[6].EffectiveCombatLevel(v));
            Assert.AreEqual(1, v.Abilities[8].EffectiveCombatLevel(v));
            Assert.AreEqual(2, v.Abilities[9].EffectiveCombatLevel(v));
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v));

            // Bar fills 1:1 from both damage dealt and damage received.
            sim.ApplyDamage(v, enemy, 400f);
            Assert.AreEqual(400f, d.ShinCharge, 1e-2f);
            sim.ApplyDamage(enemy, v, 350f);
            Assert.AreEqual(750f, d.ShinCharge, 1e-2f);
            Assert.AreEqual(VespaShinPhase.Charging, d.ShinPhase);
            Assert.IsNull(ShinModifier.Of(v));

            // Reaching 1500 activates Shin (+10% DR, +50 MS; no baseline shield LVL bonus without Hwando) + 1st Mang (+1 all skill LVLs; 0 baseline AGI without Mang mastery).
            sim.ApplyDamage(v, enemy, 800f); // clamps at 1500 -> ShinActive
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(1500f, d.ShinCharge, 1e-2f);
            Assert.IsTrue(sim.TryGetResourceBar(v, out bar));
            Assert.AreEqual(ResourceBarStyle.ShinActive, bar.Style);
            Assert.IsNotNull(ShinModifier.Of(v));
            Assert.AreEqual(1, MangModifier.Of(v)?.Stacks);
            Assert.AreEqual(baseAgi, v.Agility, 1e-3f);
            Assert.AreEqual(baseSpeed + 50f, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.10f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(1, v.Abilities[0].EffectiveCombatLevel(v)); // Q -> LVL 1
            Assert.AreEqual(1, v.Abilities[2].EffectiveCombatLevel(v)); // W -> LVL 1
            Assert.AreEqual(1, v.Abilities[3].EffectiveCombatLevel(v)); // E -> LVL 1
            Assert.AreEqual(2, v.Abilities[4].EffectiveCombatLevel(v)); // E2 -> LVL 2 (base 1 + Mang 1)
            Assert.AreEqual(2, v.Abilities[6].EffectiveCombatLevel(v)); // T -> LVL 2
            Assert.AreEqual(2, v.Abilities[8].EffectiveCombatLevel(v)); // F -> LVL 2
            Assert.AreEqual(3, v.Abilities[9].EffectiveCombatLevel(v)); // G -> LVL 3 (base 2 + Mang 1)
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v), "Baseline Shin without Hwando does not boost W shield LVL");
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v), "Baseline Shin without Hwando does not boost E2 shield LVL");

            // Non-dispellable even under strong dispel.
            sim.Dispel(v, strong: true, buffs: true, debuffs: false);
            Assert.IsNotNull(ShinModifier.Of(v));
            Assert.AreEqual(1, MangModifier.Of(v)?.Stacks);

            // Casting W under baseline Shin grants a LVL 1 DefenseModifier shield.
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(100f, 0f))));
            var wShield = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault();
            Assert.IsNotNull(wShield);
            Assert.AreEqual(1, wShield.Level);
            Run(0.35);

            // While Shin is active: bar does NOT fill; each hit dealt drains -50, incoming damage drains 1:1 (after 10% DR).
            sim.Heal(enemy, 2000f);
            sim.Heal(v, 2000f);
            float chargeBefore = d.ShinCharge;
            sim.ApplyDamage(v, enemy, 250f); // 1 hit -> -50 regardless of hit size
            Assert.AreEqual(chargeBefore - 50f, d.ShinCharge, 1e-2f);

            float hpBefore = v.Health;
            float taken = sim.ApplyDamage(enemy, v, 500f); // 10% DR -> 450 taken -> -450 Shin
            Assert.AreEqual(450f, taken, 1e-2f);
            Assert.AreEqual(hpBefore - 450f, v.Health, 1e-2f);
            Assert.AreEqual(chargeBefore - 500f, d.ShinCharge, 1e-2f);

            // Snapshot / restore during ShinActive preserves ShinModifier, MangModifier, and ShinCharge.
            var bytesShin = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytesShin);
            CollectionAssert.AreEqual(bytesShin, Snapshot(mirror));
            Assert.IsNotNull(ShinModifier.Of(mirror.GetUnit(0)));
            Assert.AreEqual(d.ShinCharge, VespaD.Of(mirror.GetUnit(0)).ShinCharge, 1e-3f);

            // Draining Shin bar to 0 removes Shin and grants 2nd Mang (+2 all LVLs, 0 baseline AGI, base speed restored).
            sim.ApplyDamage(enemy, v, 1200f); // 1080 taken >= remaining 1000 -> reaches 0
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            Assert.AreEqual(0f, d.ShinCharge, 1e-3f);
            Assert.IsNull(ShinModifier.Of(v));
            Assert.AreEqual(2, MangModifier.Of(v)?.Stacks);
            Assert.AreEqual(baseAgi, v.Agility, 1e-3f);
            Assert.AreEqual(baseSpeed, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(2, v.Abilities[0].EffectiveCombatLevel(v)); // Q -> LVL 2
            Assert.AreEqual(2, v.Abilities[2].EffectiveCombatLevel(v)); // W -> LVL 2
            Assert.AreEqual(2, v.Abilities[3].EffectiveCombatLevel(v)); // E -> LVL 2
            Assert.AreEqual(3, v.Abilities[4].EffectiveCombatLevel(v)); // E2 -> LVL 3 (base 1 + Mang 2)
            Assert.AreEqual(3, v.Abilities[6].EffectiveCombatLevel(v)); // T -> LVL 3
            Assert.AreEqual(3, v.Abilities[8].EffectiveCombatLevel(v)); // F -> LVL 3
            Assert.AreEqual(4, v.Abilities[9].EffectiveCombatLevel(v)); // G -> LVL 4 (base 2 + Mang 2)
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v), "DualMang without Shin keeps base W shield LVL 1");
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v), "DualMang without Shin keeps base E2 shield LVL 1");

            // Combat activity resets the 8s out-of-combat timer; after 5s + a hit, still in DualMang.
            Run(5.0);
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            Assert.AreEqual(2, MangModifier.Of(v)?.Stacks);
            sim.ApplyDamage(v, enemy, 50f);
            Assert.AreEqual(0f, d.OutOfCombatTime, 1e-3f);
            Assert.AreEqual(0f, d.ShinCharge, 1e-3f, "bar does not refill while in DualMang");

            // Snapshot round-trip in DualMang preserves Mang x2 and OutOfCombatTime.
            Run(3.0);
            var bytesDual = Snapshot(sim);
            Restore(mirror, bytesDual);
            CollectionAssert.AreEqual(bytesDual, Snapshot(mirror));
            Assert.AreEqual(2, MangModifier.Of(mirror.GetUnit(0))?.Stacks);
            Assert.AreEqual(VespaShinPhase.DualMang, VespaD.Of(mirror.GetUnit(0)).ShinPhase);

            // Reaching 8s out of combat drops 2nd Mang (back to 1 Mang) and immediately restores full 1500 Shin + ShinModifier.
            Run(5.1);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(1500f, d.ShinCharge, 1e-2f);
            Assert.IsNotNull(ShinModifier.Of(v), "Shin must activate immediately when 2nd Mang drops out of combat");
            Assert.AreEqual(1, MangModifier.Of(v)?.Stacks);
            Assert.AreEqual(baseAgi, v.Agility, 1e-3f);
            Assert.AreEqual(baseSpeed + 50f, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0.10f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v));

            // Restored Shin drains normally on hit (-50).
            sim.ApplyDamage(v, enemy, 200f);
            Assert.AreEqual(1450f, d.ShinCharge, 1e-2f);
        }

        [Test]
        public void D_ShinCharge_ScalesWithIlyasvielBlessingResourceGain_WithoutAffectingShinDrain()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var ilya = sim.SpawnMaster(v, Loadouts.Ilyasviel);
            var enemy = Dummy(1, 300f, 0f);
            var d = VespaD.Of(v);

            // Base Ilyasviel F (+15% damage, +25% resource gain).
            Assert.IsTrue(sim.Apply(v, Order.Cast(4, Vector2.Zero).WithMaster()));
            RunCeil(IlyasvielBlessing.Of(ilya).CastTime + 0.02);
            Assert.AreEqual(1.15f, v.OutgoingDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.25f, v.ResourceGainMultiplier, 1e-4f);

            // Damage dealt: 200 * 1.15 = 230 dealt -> 230 * 1.25 = 287.5 Shin charge.
            float dealt = sim.ApplyDamage(v, enemy, 200f);
            Assert.AreEqual(230f, dealt, 1e-2f);
            Assert.AreEqual(230f * 1.25f, d.ShinCharge, 1e-2f);

            // Damage taken: 200 taken -> 200 * 1.25 = 250 Shin charge.
            float taken = sim.ApplyDamage(enemy, v, 200f);
            Assert.AreEqual(200f, taken, 1e-2f);
            Assert.AreEqual(230f * 1.25f + 200f * 1.25f, d.ShinCharge, 1e-2f);

            // Upgraded Ilyasviel F (+35% damage, +50% resource gain).
            ilya.MasterUpgraded = true;
            IlyasvielBlessing.Of(ilya).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(4, Vector2.Zero).WithMaster()));
            RunCeil(IlyasvielBlessing.Of(ilya).CastTime + 0.02);
            Assert.AreEqual(1.50f, v.ResourceGainMultiplier, 1e-4f);

            float beforeUpgraded = d.ShinCharge;
            float takenUpgraded = sim.ApplyDamage(enemy, v, 200f);
            Assert.AreEqual(200f, takenUpgraded, 1e-2f);
            Assert.AreEqual(beforeUpgraded + 200f * 1.50f, d.ShinCharge, 1e-2f);
            Assert.AreEqual(VespaShinPhase.Charging, d.ShinPhase);

            // Reaching ShinMax enters ShinActive; draining while ShinActive must NOT scale with ResourceGainMultiplier.
            sim.ApplyDamage(enemy, v, 500f);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(d.ShinMax, d.ShinCharge, 1e-2f);

            sim.Heal(v, 2000f);
            sim.Heal(enemy, 2000f);
            sim.ApplyDamage(v, enemy, 200f); // 1 hit -> -50 flat drain
            Assert.AreEqual(d.ShinMax - 50f, d.ShinCharge, 1e-2f, "Shin hit drain must stay 50 under Ilyasviel blessing");

            float takenInShin = sim.ApplyDamage(enemy, v, 500f); // 10% Shin DR -> 450 taken -> -450 drain
            Assert.AreEqual(450f, takenInShin, 1e-2f);
            Assert.AreEqual(d.ShinMax - 500f, d.ShinCharge, 1e-2f, "Shin damage drain must stay 1:1 under Ilyasviel blessing");
        }

        [Test]
        public void WeakLevelZero_QWE_BlockedByLvl1Shield_LosesToLvl1Clash_ClashesWithLvl0_ScalesWithMang_AndRoundTripsSnapshot()
        {
            // 1. Base Q/Q2/W/E report HasCombatLevel == true and EffectiveCombatLevel == 0, and are blocked by LVL 1 shield.
            var v = SpawnVespa(0, 0f, 0f);
            var shielded = Dummy(1, 300f, 0f);
            sim.ApplyDefense(shielded, shielded, 1, 10f, 360f, ParryKind.None);

            Assert.IsTrue(v.Abilities[0].HasCombatLevel);
            Assert.IsTrue(v.Abilities[1].HasCombatLevel);
            Assert.IsTrue(v.Abilities[2].HasCombatLevel);
            Assert.IsTrue(v.Abilities[3].HasCombatLevel);
            Assert.AreEqual(0, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[1].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[2].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[3].EffectiveCombatLevel(v));

            // Q dash starts at LVL 0 with ClashesAtZeroLevel == true; snapshot round-trips ClashesAtZeroLevel cleanly.
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            for (int tick = 0; tick < 15 && v.Dash == null; tick++) sim.Step();
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual(0, v.Dash.Params.Level);
            Assert.IsTrue(v.Dash.Params.ClashesAtZeroLevel);

            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mirrorDash = mirror.GetUnit(v.Id).Dash;
            Assert.IsNotNull(mirrorDash);
            Assert.AreEqual(0, mirrorDash.Params.Level);
            Assert.IsTrue(mirrorDash.Params.ClashesAtZeroLevel, "Snapshot must round-trip DashParams.ClashesAtZeroLevel");

            Run(0.35);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(DashEnd.Blocked, v.LastDashEnd, "LVL 0 Q dash must be blocked by LVL 1 shield");
            Assert.AreEqual(shielded.MaxHealth, shielded.Health, 1e-3f);

            // LVL 0 E is blocked by LVL 1 shield.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, shielded.Position)));
            RunCeil(0.15);
            Assert.AreEqual(shielded.MaxHealth, shielded.Health, 1e-3f, "LVL 0 E must be blocked by LVL 1 shield");

            // LVL 0 W poke is blocked by LVL 1 shield.
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(50f, 0f))));
            RunCeil(0.45);
            Assert.AreEqual(shielded.MaxHealth, shielded.Health, 1e-3f, "LVL 0 W poke must be blocked by LVL 1 shield");

            // 2. LVL 0 Q loses clash against a LVL 1 dash.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            var rival = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Proto);
            var rivalDash = (LinearDash)rival.Abilities[0];
            rivalDash.Damage = 150f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            for (int tick = 0; tick < 15 && v.Dash == null; tick++) sim.Step();
            Assert.IsNotNull(v.Dash);
            var dp1 = DashParams.Default(80f);
            dp1.Level = 1;
            dp1.CollisionRadius = 80f;
            dp1.StopOnHit = false;
            sim.StartDash(rival, rivalDash, new Vector2(-200f, 0f), 3200f, dp1);
            Run(0.35);
            Assert.AreEqual(DashEnd.Collide, v.LastDashEnd, "LVL 0 Q must lose clash to LVL 1 dash");
            Assert.AreEqual(rival.MaxHealth, rival.Health, 1e-3f, "Losing LVL 0 Q must not damage LVL 1 winner");
            Assert.Less(v.Health, v.MaxHealth, "Winning LVL 1 dash must continue through and hit Vespa");

            // 3. Equal LVL 0 vs LVL 0 Q dashes clash and cancel both sides.
            sim = new Simulation();
            var v1 = SpawnVespa(0, 0f, 0f);
            var v2 = SpawnVespa(1, 600f, 0f);
            Assert.IsTrue(sim.Apply(v1, Order.Cast(0, new Vector2(800f, 0f))));
            Assert.IsTrue(sim.Apply(v2, Order.Cast(0, new Vector2(-200f, 0f))));
            bool sawAttackClash = false;
            for (int tick = 0; tick < Ticks(0.4); tick++)
            {
                sim.Step();
                if (sim.Events.Any(ev => ev.Kind == SimEventKind.AttackClash))
                    sawAttackClash = true;
            }
            Assert.IsTrue(sawAttackClash, "LVL 0 vs LVL 0 clash must emit AttackClash");
            Assert.AreEqual(DashEnd.Collide, v1.LastDashEnd);
            Assert.AreEqual(DashEnd.Collide, v2.LastDashEnd);
            Assert.AreEqual(v1.MaxHealth, v1.Health, 1e-3f);
            Assert.AreEqual(v2.MaxHealth, v2.Health, 1e-3f);

            // 4. Scales 0 -> 1 -> 2 with Mang, piercing LVL 1 shield at 2 Mang.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            var target = Dummy(1, 300f, 0f);
            Assert.AreEqual(0, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[2].EffectiveCombatLevel(v));
            Assert.AreEqual(0, v.Abilities[3].EffectiveCombatLevel(v));

            sim.ApplyDamage(v, target, 1500f); // 1 Mang (ShinActive)
            Assert.AreEqual(1, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(1, v.Abilities[2].EffectiveCombatLevel(v));
            Assert.AreEqual(1, v.Abilities[3].EffectiveCombatLevel(v));

            sim.ApplyDamage(target, v, 1700f); // 2 Mang (DualMang)
            Assert.AreEqual(2, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(2, v.Abilities[2].EffectiveCombatLevel(v));
            Assert.AreEqual(2, v.Abilities[3].EffectiveCombatLevel(v));

            target.Health = target.MaxHealth;
            sim.ApplyDefense(target, target, 1, 5f, 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            Run(0.4);
            Assert.Less(target.Health, target.MaxHealth, "2 Mang Q (LVL 2) must pierce LVL 1 shield");
        }

        [Test]
        public void E_FlashburstBlade_ExposesFrontalConeHint()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e = VespaE.Of(v);
            Assert.AreEqual(e.HitRadius, e.AreaHintFor(v), 1e-3f);
            Assert.AreEqual(e.HitAngle, e.ConeAngleHintFor(v), 1e-3f, "Vespa E must aim as a frontal cone from Vespa, not a cursor circle.");
            Assert.AreEqual(e.HitRadius, e.RangeHintFor(v), 1e-3f);

            sim.AddTalentCurrency(v, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.Hwando));
            Assert.AreEqual(e.HwandoWaveRange, e.RangeHintFor(v), 1e-3f, "Hwando E must expose wave range as outer range hint.");
            Assert.AreEqual(e.HitAngle, e.ConeAngleHintFor(v), 1e-3f, "Hwando E must still aim melee cleave as a frontal cone.");
        }

        [Test]
        public void F_LightningFast_FlurryAbortsCleanly_WhenTargetUsesWSeal()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var f = VespaF.Of(v);

            Assert.IsTrue(sim.Apply(v, Order.Cast(8, Vector2.Zero)));
            RunCeil(1.02);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(2200f, 0f))));
            Run(1.45);
            Assert.AreEqual(5, f.Stacks);

            var target = sim.Spawn(1, new Vector2(v.Position.X + 70f, 0f), 4000f, 300f, Loadouts.Ikki);
            var targetMaster = sim.SpawnMaster(target, Loadouts.Kiritsugu);
            targetMaster.MasterMana = 5;

            // Trigger flurry and wait until pass 1 finishes into the inter-pass pause.
            for (int tick = 0; tick < 30 && f.PassPauseRemaining <= 1e-4f; tick++) sim.Step();
            Assert.IsTrue(f.FlurryActive);
            Assert.AreEqual(1, f.CompletedPasses);

            // Snapshot round-trip preserves flurry teleport/blink tracking cleanly.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));

            // Target presses W Seal (even a short 250u teleport!) -> flurry aborts immediately, no further passes or finisher!
            float hpAfterPass1 = target.Health;
            Assert.IsTrue(sim.Apply(target, Order.Cast(1, target.Position + new Vector2(250f, 0f)).WithMaster(true)));
            Assert.IsFalse(f.FlurryActive, "Vespa F flurry must abort immediately when target uses W Seal");
            Assert.IsNull(v.Dash);
            Assert.AreEqual(-1, f.FlurryTargetId);

            Run(0.9);
            Assert.IsFalse(f.FlurryActive);
            Assert.AreEqual(-1, f.LastFinisherTick, "Aborted flurry must not trigger 5-hit finisher");
            Assert.AreEqual(hpAfterPass1, target.Health, 1e-3f, "No additional flurry damage may land after target used W Seal");
        }

        [Test]
        public void Mang_BoostsOnlyAbilities_NotItems()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var target = Dummy(1, 350f, 0f);

            // Reach 2 Mang stacks (DualMang): +2 combat LVL on Vespa's abilities, 0 on items and defenses.
            sim.ApplyDamage(v, target, 1500f); // 1 Mang
            sim.ApplyDamage(target, v, 1700f); // 2 Mang
            Assert.AreEqual(2, MangModifier.Of(v)?.Stacks);
            Assert.AreEqual(2, v.CombatLevelBonus, "2 Mang must grant +2 combat LVL to Vespa's abilities.");
            Assert.AreEqual(0, v.DefenseLevelBonus, "Mang must not grant defense LVL.");
            Assert.AreEqual(0, v.ItemCombatLevelBonus, "Mang must not boost item combat LVL.");
            Assert.AreEqual(0, v.ItemDefenseLevelBonus, "Mang must not boost item defense LVL.");
            Assert.AreEqual(2, v.Abilities[0].EffectiveCombatLevel(v), "Vespa Q must still scale to LVL 2 under 2 Mang.");

            Assert.IsTrue(sim.TryAddItem(v, ItemId.PigBrick));
            Assert.IsTrue(sim.TryAddItem(v, ItemId.PigBrickPoint));
            Assert.IsTrue(sim.TryAddItem(v, ItemId.GuardCharm));

            // Unit-target PigBrick stays LVL 1 and is blocked by a LVL 1 shield.
            target.Health = target.MaxHealth;
            sim.ApplyDefense(target, target, level: 1, duration: 5f, angle: 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(v, Order.UseItem(0, target.Position, target.Id)));
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level, "Unit-target PigBrick must remain LVL 1 under 2 Mang.");
            Run(0.6);
            Assert.AreEqual(target.MaxHealth, target.Health, 1e-3f, "LVL 1 shield must block Vespa's PigBrick even under 2 Mang.");
            Assert.IsFalse(target.IsStunned);

            // Point-target PigBrick also stays LVL 1.
            v.inventory[1].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(v, Order.UseItem(1, target.Position)));
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level, "Point-target PigBrick must remain LVL 1 under 2 Mang.");

            // Guard Charm stays LVL 1.
            Assert.IsTrue(sim.Apply(v, Order.UseItem(2, Vector2.Zero)));
            var guard = v.FindModifier<DefenseModifier>();
            Assert.IsNotNull(guard);
            Assert.AreEqual(1, guard.Level, "Guard Charm must remain LVL 1 under 2 Mang.");
        }

        [Test]
        public void GungnirRush_RequiresAnchoredHarpoon_SkipsBurstAndRTalents_AndRoundTripsSnapshot()
        {
            var v = SpawnVespa(0, 0f, 0f);
            v.WhiteTalentCurrency = 4;
            v.RedTalentCurrency = 1;
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.GungnirMastery));
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.HarpoonOfReverberation));
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.Relic));

            var target = Dummy(1, 600f, 0f, mr: 0f);
            var t = VespaT.Of(v);
            var td = VespaTDash.Of(v);
            Assert.IsNotNull(t);
            Assert.IsNotNull(td);
            Assert.Less(td.DamageMultiplier, t.ReturnDamageMultiplier, "Gungnir Rush must deal less damage than Harpoon Return.");

            // Throw R past target so it plants at 1500.
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(t.CastTime + 0.05);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, t.State);
            Assert.IsFalse(v.Abilities[5].ActiveForm(sim, v) is VespaTDash, "D must not offer Gungnir Rush while harpoon is still flying out.");
            Assert.IsFalse(sim.Apply(v, Order.Cast(5, Vector2.Zero)), "Gungnir Rush must be rejected while harpoon is flying out.");

            // Wait until harpoon finishes traveling and plants in the ground.
            Run(0.5);
            Assert.AreEqual(VespaHarpoonState.Planted, t.State);
            Assert.AreSame(td, v.Abilities[5].ActiveForm(sim, v), "D must switch to Gungnir Rush once harpoon is planted.");

            // Clear any stun from the throw hit and pre-apply 3 Tremor stacks to verify D does NOT burst or scale with Relic/Reverberation.
            target.modifiers.Clear();
            target.Health = target.MaxHealth;
            VespaD.ApplyTremor(sim, v, target, 3);
            float cdBeforeDash = t.CooldownRemaining;
            float hpBeforeDash = target.Health;

            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)), "Gungnir Rush must cast toward planted harpoon.");
            Assert.AreEqual(VespaHarpoonState.DashingTo, t.State);

            // Round-trip snapshot mid-dash.
            var snap = Snapshot(sim);
            var mirror = new Simulation();
            Restore(mirror, snap);
            Assert.AreEqual(VespaHarpoonState.DashingTo, VespaT.Of(mirror.GetUnit(v.Id)).State);

            Run(0.5);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State, "Harpoon must return to hand after Gungnir Rush completes.");
            float expectedDmg = v.Agility * td.DamageMultiplier;
            Assert.AreEqual(expectedDmg, hpBeforeDash - target.Health, 1e-2f, "Gungnir Rush must deal only its own multiplier with no Relic bonus.");
            Assert.IsFalse(target.IsStunned, "Gungnir Rush must not trigger Tremor Burst stun.");
            Assert.AreEqual(3 + td.TremorStacks, TremorModifier.Of(target)?.Stacks, "Gungnir Rush must add only base Tremor stacks without Reverberation or Burst.");
            Assert.Less(t.CooldownRemaining, cdBeforeDash - 0.5f, "Gungnir Rush hit must still reduce R cooldown.");
        }
    }
}
