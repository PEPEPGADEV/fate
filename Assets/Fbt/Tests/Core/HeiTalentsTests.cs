using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class HeiTalentsTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms);
            sim.ReadState(r);
        }

        [Test]
        public void Hei_Cooldowns_AndBaseFSlot_MatchDesignSpec()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);

            Assert.AreEqual(150.0f, HeiD.Of(hei).Cooldown, 1e-3f, "D cooldown must be 150 s");
            Assert.AreEqual(14.0f, HeiQ.Of(hei).Cooldown, 1e-3f, "Q cooldown must be 14 s");
            Assert.AreEqual(1, HeiQ.Of(hei).CombatLevel, "Q cable CombatLevel must be 1");
            Assert.AreEqual(0, HeiQRecast.Of(hei).CombatLevel, "Q2 cable recast must have no CombatLevel (0)");
            Assert.IsFalse(HeiQRecast.Of(hei).HasCombatLevel, "Q2 cable recast must report HasCombatLevel == false");
            Assert.AreEqual(0, HeiQRecast.Of(hei).EffectiveCombatLevel(hei), "Q2 cable recast EffectiveCombatLevel must stay 0");
            Assert.AreEqual(15.0f, HeiW.Of(hei).ChargeRestoreTime, 1e-3f, "W charge restore must be 15 s");
            Assert.AreEqual(15.0f, HeiE.Of(hei).Cooldown, 1e-3f, "E cooldown must be 15 s");
            Assert.AreEqual(36.0f, HeiR.Of(hei).Cooldown, 1e-3f, "R cooldown must be 36 s");
            Assert.AreEqual(30.0f, HeiF.Of(hei).Cooldown, 1e-3f, "F cooldown must be 30 s");
            Assert.AreEqual(30.0f, HeiT.Of(hei).Cooldown, 1e-3f, "T cooldown must be 30 s");
            Assert.AreEqual(500.0f, HeiCombo.Of(hei).Cooldown, 1e-3f, "G cooldown must be 500 s");

            int fIdx = hei.Abilities.ToList().IndexOf(HeiF.Of(hei));
            Assert.GreaterOrEqual(fIdx, 0);
            Assert.IsTrue(sim.IsSlotVisible(hei, fIdx), "F must be available by default in Hei's base skillset");
            Assert.IsNotNull(HeiDaggerNetwork.Of(hei), "Hei must have hidden passive HeiDaggerNetwork ability");
            int netIdx = hei.Abilities.ToList().IndexOf(HeiDaggerNetwork.Of(hei));
            Assert.IsFalse(sim.IsSlotVisible(hei, netIdx), "HeiDaggerNetwork must stay hidden from ability hotbar");
        }

        [Test]
        public void Red1_ContractorJudgment_Targeting_AndAllFiveLightningConditions()
        {
            var sim = new Simulation(isAuthority: true);
            sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var nearFoe = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 300f, Loadouts.Proto);
            var nearAlly = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);
            Assert.AreEqual(450f, r.RangeHintFor(hei), 1e-3f);
            Assert.IsTrue(r.RequiresUnitTargetFor(hei));
            Assert.IsTrue(r.AllowsSelfTarget(hei));
            Assert.IsFalse(r.AllowsOptionalUnitTarget(hei));
            Assert.AreEqual(0f, r.AreaHintFor(hei), 1e-3f);

            // 1) Empty ground click rejected; R targeted on self -> accelerated AoE R storm centered on Hei (0.8 s cast, LockedTargetId == -1, 23 s CD).
            Assert.IsFalse(sim.Apply(hei, Order.Cast(rIdx, new Vector2(50f, 0f))));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, hei.Id, hei.Position)));
            Assert.AreSame(r, hei.Casting);
            Assert.IsFalse(r.CastIsTargeted);
            Run(sim, 0.85);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(-1, r.LockedTargetId);
            Assert.AreEqual(23.0f, r.CooldownRemaining, 0.15f);
            Run(sim, 1.5);
            Assert.IsFalse(r.Vanished);
            r.CooldownRemaining = 0f;

            // 2) Verify each of the 5 conditions independently:
            // Baseline: 0 stacks (full HP, ally within 800 u, seen, sunset/day, never targeted).
            Assert.AreEqual(0, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m0));
            Assert.AreEqual(0, m0);

            // Cond 1: < 50% HP
            nearFoe.Health = nearFoe.MaxHealth * 0.49f;
            Assert.AreEqual(1, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m1));
            Assert.AreEqual(HeiR.CondLowHp, m1);

            // Cond 2: no allied hero within 800 u (700 u still counts as nearby, 840 u counts as isolated)
            nearAlly.Position = new Vector2(1060f, 0f);
            Assert.AreEqual(1, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m1b));
            Assert.AreEqual(HeiR.CondLowHp, m1b);
            nearAlly.Position = new Vector2(1200f, 0f);
            Assert.AreEqual(2, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m2));
            Assert.AreEqual(HeiR.CondLowHp | HeiR.CondIsolated, m2);

            // Cond 3: target doesn't see Hei
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 4.0f, isDirect: true);
            Assert.AreEqual(3, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m3));
            Assert.AreEqual(HeiR.CondLowHp | HeiR.CondIsolated | HeiR.CondUnseen, m3);
            Assert.AreEqual(600f, r.UnitCastRangeFor(sim, hei, nearFoe), 1e-3f, "3 stacks must use 450 + 3*50 = 600 u range");

            // Cond 4: night -> reaches 4 stacks -> global cast range (0f = unlimited)!
            sim.Rounds.RoundNumber = 2;
            Assert.AreEqual(4, r.EvaluateLightningConditions(sim, hei, nearFoe, out byte m4));
            Assert.AreEqual(HeiR.CondLowHp | HeiR.CondIsolated | HeiR.CondUnseen | HeiR.CondNight, m4);
            Assert.AreEqual(0f, r.UnitCastRangeFor(sim, hei, nearFoe), 1e-3f, "4 stacks must unlock unlimited map-wide cast range");

            // Cast at 4 stacks -> sinks into target's shadow (up to 5 s) and unlocks Cond 5 for the current round, clearing on OnRoundReset!
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, nearFoe.Id, nearFoe.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive, "4-stack targeted R must enter shadow infiltration after 0.8 s cast");
            Assert.AreEqual(HeiTalents.RedR4ShadowMaxDuration, r.ShadowTotalDuration, 1e-3f);
            Assert.IsTrue(r.HasTargetedEnemyBefore(nearFoe.Id));
            r.OnRoundReset(sim, hei);
            Assert.IsFalse(r.ShadowActive, "OnRoundReset must clear active shadow infiltration");
            Assert.IsFalse(r.HasTargetedEnemyBefore(nearFoe.Id), "Condition 5 must reset on round reset (current round only)");
            r.ResetSnapshotState();
            Assert.IsFalse(r.HasTargetedEnemyBefore(nearFoe.Id), "ResetSnapshotState (fresh match) must clear Condition 5 history");
        }

        [Test]
        public void Yellow4_DaggerNetwork_AutoAttackThrows_LinksWithin560_SlowsAndShocksWithoutStun_SnapshotRoundTrips()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(300f, 300f), 3000f, 340f, Loadouts.Proto);
            var net = HeiDaggerNetwork.Of(hei);
            Assert.IsNotNull(net);

            // Basekit 3 electric daggers available from spawn without Yellow 4; never hijacks RMB basic attacks (A-click only).
            Assert.IsFalse(net is IRangedBasicAttackAbility);
            Assert.IsTrue(net.HasGroundAttackReady(sim, hei), "Electric daggers must be basekit without Yellow 4");
            Assert.AreEqual(4, net.Charges, "Basekit Hei must start with 4 electric dagger charges");
            Assert.AreEqual(4, net.EffectiveMaxCharges(hei));
            Assert.AreEqual(9.0f, net.EffectiveChargeRestoreTime(hei), 1e-3f);
            Assert.AreEqual(760f, net.EffectiveRange(hei), 1e-2f);

            // Unlocking Yellow 4 upgrades dagger charges 4 -> 6, restore 9 -> 6 s, range/shock damage!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.DaggerNetwork));
            Assert.AreEqual(6, net.Charges, "Unlocking Yellow 4 must upgrade electric dagger charges to 6");
            Assert.AreEqual(6, net.EffectiveMaxCharges(hei));
            Assert.AreEqual(880f, net.EffectiveRange(hei), 1e-2f);
            Assert.AreEqual(6.0f, net.EffectiveChargeRestoreTime(hei), 1e-3f);
            Assert.IsTrue(net.HasGroundAttackReady(sim, hei));

            // 1) Throw Dagger #1 via ground Attack-Move to (260, -160).
            var p1 = new Vector2(260f, -160f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(p1)));
            Assert.IsTrue(net.PendingGroundThrow);
            Run(sim, 0.35);
            Assert.AreEqual(5, net.Charges);
            Assert.AreEqual(1, net.Daggers.Count);
            Assert.Less(Vector2.Distance(net.Daggers[0].Position, p1), 25f);

            // 2) Throw Dagger #2 via ground Attack-Move to (260, 240) — distance 400 u <= 560 u -> stretches electric wire!
            var p2 = new Vector2(260f, 240f);
            int linkCues = 0;
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(p2)));
            for (int t = 0; t < TestTime.Ticks(0.45); t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                    if (sim.Events[e].Tick == sim.Tick && sim.Events[e].Kind == SimEventKind.AbilityCue
                        && sim.Events[e].UnitId == hei.Id && sim.Events[e].SecondaryId == HeiDaggerNetwork.CueWireLink)
                        linkCues++;
            }
            Assert.AreEqual(4, net.Charges);
            Assert.AreEqual(2, net.Daggers.Count);
            Assert.IsTrue(net.CanLinkDaggers(sim, net.Daggers[0].Position, net.Daggers[1].Position), "400 u <= 560 u must connect");
            Assert.GreaterOrEqual(linkCues, 1, "Connecting two daggers within 560 u must emit CueWireLink");

            // 3) Throw Dagger #3 far away at (-520, 0) -> > 560 u from both daggers -> NO wire link!
            var p3 = new Vector2(-520f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(p3)));
            Run(sim, 0.55);
            Assert.AreEqual(3, net.Charges);
            Assert.AreEqual(3, net.Daggers.Count);
            Assert.IsFalse(net.CanLinkDaggers(sim, net.Daggers[0].Position, net.Daggers[2].Position), "Far dagger > 560 u must NOT link");
            Assert.IsFalse(net.CanLinkDaggers(sim, net.Daggers[1].Position, net.Daggers[2].Position));

            // 4) Walk enemy directly across the stretched electric wire between (260, -160) and (260, 240)!
            enemy.Position = new Vector2(180f, 40f);
            float hpBeforeWire = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(360f, 40f))));
            bool sawSlow = false;
            bool sawStun = false;
            bool checkedSnapshot = false;
            for (int t = 0; t < TestTime.Ticks(0.85); t++)
            {
                sim.Step();
                if (enemy.IsStunned) sawStun = true;
                var slow = HeiDaggerWireSlowModifier.Of(enemy);
                if (slow != null)
                {
                    sawSlow = true;
                    Assert.Less(enemy.CurrentMoveSpeed, 195f, "Stretched dagger wire must slow enemy (~45%)");
                    Assert.AreEqual(-45f, slow.DashSpeedPercent, 1e-3f, "HeiDaggerWireSlowModifier must set DashSpeedPercent == -45");
                    Assert.LessOrEqual(enemy.DashSpeedMultiplier, 0.56f, "Crossing dagger wire must slow enemy DashSpeedMultiplier to <= 0.56");
                    Assert.AreEqual(0.55f, enemy.DashSpeedMultiplier, 1e-3f);
                    if (!checkedSnapshot)
                    {
                        checkedSnapshot = true;
                        var mirror = new Simulation(isAuthority: false);
                        var snap = Snapshot(sim);
                        Restore(mirror, snap);
                        CollectionAssert.AreEqual(snap, Snapshot(mirror));
                        var mNet = HeiDaggerNetwork.Of(mirror.GetUnit(hei.Id));
                        Assert.AreEqual(net.Charges, mNet.Charges);
                        Assert.AreEqual(net.Daggers.Count, mNet.Daggers.Count);
                        var mSlow = HeiDaggerWireSlowModifier.Of(mirror.GetUnit(enemy.Id));
                        Assert.IsNotNull(mSlow);
                        Assert.AreEqual(-45f, mSlow.DashSpeedPercent, 1e-3f);
                    }
                }
            }
            Assert.IsTrue(sawSlow, "Crossing stretched dagger wire must apply heavy slow");
            Assert.IsFalse(sawStun, "Dagger wire slow/shock must NEVER micro-stun the enemy");
            Assert.IsTrue(checkedSnapshot);
            Assert.Less(enemy.Health, hpBeforeWire, "Crossing stretched dagger wire must deal periodic electric damage");

            // 4b) Verify an enemy dashing across the electric wire is visibly slowed vs an unslowed dasher.
            var wireDasher = sim.Spawn(1, new Vector2(260f, 120f), 3000f, 340f, Loadouts.Proto);
            var freeDasher = sim.Spawn(1, new Vector2(-1200f, -1200f), 3000f, 340f, Loadouts.Proto);
            sim.Step();
            Assert.IsNotNull(HeiDaggerWireSlowModifier.Of(wireDasher));
            Assert.LessOrEqual(wireDasher.DashSpeedMultiplier, 0.56f);
            Assert.AreEqual(1.0f, freeDasher.DashSpeedMultiplier, 1e-3f);
            Assert.IsTrue(sim.Apply(wireDasher, Order.Cast(0, wireDasher.Position + new Vector2(600f, 0f))));
            Assert.IsTrue(sim.Apply(freeDasher, Order.Cast(0, freeDasher.Position + new Vector2(600f, 0f))));
            Run(sim, 0.25);
            float wireDashDist = wireDasher.Position.X - 260f;
            float freeDashDist = freeDasher.Position.X - (-1200f);
            Assert.Greater(freeDashDist, 240f);
            Assert.Less(wireDashDist, freeDashDist * 0.70f, "Dagger wire DashSpeedPercent (-45%) must visibly slow enemy dashes");

            // 5) RMB on enemy (Order.AttackUnit) MUST NOT throw a dagger; only A-click Attack-Move (Order.AttackMove) throws daggers!
            enemy.Position = new Vector2(-400f, 220f);
            int chargesBeforeRmb = net.Charges;
            int daggersBeforeRmb = net.Daggers.Count;
            Assert.IsTrue(sim.Apply(hei, Order.AttackUnit(enemy.Id, enemy.Position)));
            Run(sim, 0.30);
            Assert.AreEqual(chargesBeforeRmb, net.Charges, "RMB AttackUnit on enemy must NOT spend a dagger charge");
            Assert.AreEqual(daggersBeforeRmb, net.Daggers.Count, "RMB AttackUnit on enemy must NOT throw/plant a dagger");

            // A + LMB (Order.AttackMove) aimed at the enemy throws a dagger, deals 0.5x AGI physical damage, and plants at impact!
            float hpBeforeAtk = enemy.Health;
            int chargesBeforeAtk = net.Charges;
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(enemy.Position)));
            float firstHitDelta = 0f;
            for (int t = 0; t < TestTime.Ticks(0.50); t++)
            {
                sim.Step();
                if (firstHitDelta <= 0f && enemy.Health < hpBeforeAtk)
                {
                    firstHitDelta = hpBeforeAtk - enemy.Health;
                    break;
                }
            }
            Assert.Less(net.Charges, chargesBeforeAtk, "A-click AttackMove must spend 1 dagger charge");
            float expectedDaggerHit = sim.EstimateHitDamage(hei, enemy, hei.Agility * 0.50f, magical: false);
            Assert.AreEqual(expectedDaggerHit, firstHitDelta, 1.0f,
                "Direct dagger throw hit must deal 0.5x AGI physical damage");
            Assert.IsTrue(net.Daggers.Any(d => Vector2.Distance(d.Position, enemy.Position) < 80f),
                "Dagger thrown via A-click AttackMove must plant an electrified dagger at impact");
        }

        static MapNavGrid CreateWallAndPropsGrid(bool addWall, MapPropDef[] props = null)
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
                    bool wall = addWall && wx >= 128f && wx <= 320f && wy >= -512f && wy <= 512f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var grid = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null) grid.SetProps(props);
            return grid;
        }

        [Test]
        public void Yellow2_FakeDeath_ChameleonBreaksOnTakingOrDealingDamage_SurvivesMovementAndNonDamagingActions()
        {
            // Subcase A: Chameleon survives movement, non-damaging E dash & W grapple, and 0 damage, then breaks on TAKING damage.
            var wallNavA = CreateWallAndPropsGrid(addWall: true);
            var simTake = new Simulation(isAuthority: true, nav: wallNavA);
            var heiA = simTake.Spawn(0, new Vector2(-400f, 0f), 2000f, 330f, Loadouts.Hei);
            var foeA = simTake.Spawn(1, new Vector2(-180f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simTake.AddTalentCurrency(heiA, TalentTier.Yellow, 1));
            Assert.IsTrue(simTake.UnlockTalent(heiA, HeiTalents.FakeDeath));

            Assert.IsTrue(simTake.Apply(heiA, Order.Cast(3, Vector2.Zero)));
            simTake.ApplyDamage(foeA, heiA, 200f, isDirect: true);
            Assert.IsTrue(heiA.IsCamouflaged && !heiA.IsInvisible);
            Assert.IsTrue(heiA.AppearsDeadToEnemies);
            Assert.IsTrue(HeiFakeDeathModifier.Of(heiA).FakesDeathToEnemies);

            Run(simTake, 0.35); // finish escape leap
            Assert.IsTrue(simTake.Apply(heiA, Order.Move(heiA.Position + new Vector2(0f, 160f))));
            Run(simTake, 0.20);
            Assert.IsTrue(heiA.IsCamouflaged && !heiA.IsInvisible, "movement must preserve chameleon");
            Assert.IsTrue(simTake.Apply(heiA, Order.Cast(2, heiA.Position + new Vector2(-300f, 0f)))); // non-damaging E dash
            Run(simTake, 0.35);
            Assert.IsTrue(heiA.IsCamouflaged && heiA.IsInvisible, "non-damaging E dash must preserve chameleon while granting E invisibility");
            Assert.IsTrue(simTake.Apply(heiA, Order.CastVector(1, new Vector2(128f, 0f), 420f))); // non-damaging W grapple
            Run(simTake, 0.35);
            Assert.IsTrue(heiA.IsCamouflaged && heiA.IsInvisible, "casting W must preserve both chameleon and E invisibility");

            Assert.AreEqual(0f, simTake.ApplyDamage(foeA, heiA, 0f, isDirect: true));
            Assert.IsTrue(heiA.IsCamouflaged, "0 incoming damage must not break chameleon");

            float taken = simTake.ApplyDamage(foeA, heiA, 90f, isDirect: true);
            Assert.Greater(taken, 0f);
            Assert.IsFalse(heiA.IsCamouflaged, "taking positive damage must break chameleon");
            Assert.IsFalse(heiA.AppearsDeadToEnemies);
            Assert.IsNull(HeiFakeDeathModifier.Of(heiA));

            // Subcase B: Chameleon survives 0 outgoing damage, then breaks on DEALING positive damage (dealt > 0).
            var simDeal = new Simulation(isAuthority: true);
            var heiB = simDeal.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var foeB = simDeal.Spawn(1, new Vector2(220f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simDeal.AddTalentCurrency(heiB, TalentTier.Yellow, 1));
            Assert.IsTrue(simDeal.UnlockTalent(heiB, HeiTalents.FakeDeath));

            Assert.IsTrue(simDeal.Apply(heiB, Order.Cast(3, Vector2.Zero)));
            simDeal.ApplyDamage(foeB, heiB, 200f, isDirect: true);
            Run(simDeal, 0.35);
            Assert.IsTrue(heiB.IsCamouflaged && !heiB.IsInvisible && heiB.AppearsDeadToEnemies);

            Assert.AreEqual(0f, simDeal.ApplyMagicalDamage(heiB, foeB, 0f, isDirect: true));
            Assert.IsTrue(heiB.IsCamouflaged, "0 outgoing damage must not break chameleon");

            float dealt = simDeal.ApplyMagicalDamage(heiB, foeB, 100f, isDirect: true);
            Assert.Greater(dealt, 0f);
            Assert.IsFalse(heiB.IsCamouflaged, "dealing positive damage must break chameleon");
            Assert.IsFalse(heiB.AppearsDeadToEnemies);
            Assert.IsNull(HeiFakeDeathModifier.Of(heiB));
        }

        [Test]
        public void Yellow1_ShadowDouble_SecondDashStopsAtWall_Starts15sCd_RoundTripsSnapshot_AndElectrifiesPassByProps()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var e = HeiE.Of(hei);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowDouble));

            // 1) 1st E dash passes through solid building wall [128..320], opens SecondDashRemaining > 0 with CooldownRemaining == 0.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(600f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.15) && hei.Dash == null; t++)
                sim.Step();

            Assert.IsNotNull(hei.Dash);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, hei.Dash.Params.TerrainMode,
                "1st E dash with ShadowDouble must still pass through buildings");
            Assert.IsTrue(e.HasSecondDash);
            Assert.Greater(e.SecondDashRemaining, 0f);
            Assert.AreEqual(0f, e.CooldownRemaining, 1e-4f,
                "1st E dash with ShadowDouble must leave CooldownRemaining == 0");

            Run(sim, 0.35);
            Assert.IsNull(hei.Dash);
            Assert.Greater(hei.Position.X, 420f, "1st E dash must land cleanly on the far side of the building wall");
            Assert.IsTrue(e.HasSecondDash);
            Assert.AreEqual(0f, e.CooldownRemaining, 1e-4f);
            var ambush = HeiAmbushModifier.Of(hei);
            Assert.IsNotNull(ambush);
            Assert.AreEqual(200f, ambush.BonusMoveSpeed, 1e-3f, "E ambush window must grant +200 MS");
            Assert.AreEqual(530f, hei.CurrentMoveSpeed, 1e-2f, "Hei move speed during E ambush must be 330 + 200 = 530");

            // Snapshot round-trip must preserve SecondDashRemaining and ambush +200 MS.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mirrorE = HeiE.Of(mirror.GetUnit(hei.Id));
            Assert.IsTrue(mirrorE.HasSecondDash);
            Assert.AreEqual(e.SecondDashRemaining, mirrorE.SecondDashRemaining, 1e-4f);
            Assert.AreEqual(200f, HeiAmbushModifier.Of(mirror.GetUnit(hei.Id)).BonusMoveSpeed, 1e-3f);

            // 2) 2nd E dash back west into the wall uses DashTerrainMode.Stop, stops at wall, consumes SecondDashRemaining, starts 15 s CD.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(2, new Vector2(-100f, 0f))));
            for (int t = 0; t < TestTime.Ticks(0.15) && hei.Dash == null; t++)
                sim.Step();

            Assert.IsNotNull(hei.Dash);
            Assert.AreEqual(DashTerrainMode.Stop, hei.Dash.Params.TerrainMode,
                "2nd E dash must use DashTerrainMode.Stop");
            Assert.IsFalse(e.HasSecondDash, "2nd E dash must consume SecondDashRemaining");
            Assert.AreEqual(0f, e.SecondDashRemaining, 1e-4f);
            Assert.AreEqual(15.0f, e.CooldownRemaining, 0.10f, "2nd E dash must start full 15 s cooldown");

            Run(sim, 0.35);
            Assert.IsNull(hei.Dash);
            Assert.GreaterOrEqual(hei.Position.X, 315f, "2nd E dash must stop at the building wall instead of passing through");
            Assert.IsTrue(nav.IsWalkablePoint(hei.Position.X, hei.Position.Y));

            // 3) Passing conductive props while E (dash or running under ambush) is active electrifies them; Tree stays unaffected.
            var propNav = CreateWallAndPropsGrid(addWall: false, props: new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(220f, 0f), 0f, 0f, 115f, 115f, 80f, 135f),
                new MapPropDef(1, MapPropKind.StreetLamp, new Vector2(960f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
                new MapPropDef(2, MapPropKind.Tree, new Vector2(220f, 160f), 0f, 0f, 74f, 74f, 74f, 520f),
            });
            var propSim = new Simulation(isAuthority: true, nav: propNav);
            var propHei = propSim.Spawn(0, new Vector2(-100f, 140f), 2000f, 330f, Loadouts.Hei);

            // Before unlocking ShadowDouble, walking past Car #0 does not electrify it.
            Assert.IsTrue(propSim.Apply(propHei, Order.Move(new Vector2(220f, 140f))));
            Run(propSim, 1.10);
            Assert.IsFalse(propSim.IsPropElectrified(0), "Car must not electrify without Yellow 1 ShadowDouble");

            // Unlock ShadowDouble: normal walking WITHOUT active E must NOT electrify Car #0.
            Assert.IsTrue(propSim.AddTalentCurrency(propHei, TalentTier.Yellow, 1));
            Assert.IsTrue(propSim.UnlockTalent(propHei, HeiTalents.ShadowDouble));
            Assert.IsTrue(propSim.Apply(propHei, Order.Move(new Vector2(380f, 140f))));
            Run(propSim, 0.50);
            Assert.IsFalse(propSim.IsPropElectrified(0), "normal walking past Car without E must NOT electrify it");
            Assert.IsFalse(propSim.IsPropElectrified(2), "non-conductive Tree must not be electrified");

            // 1st E dash past Car #0 electrifies Car #0, then RUNNING under active E ambush (without a 2nd dash) electrifies StreetLamp #1!
            propHei.Position = new Vector2(120f, 60f);
            Assert.IsTrue(propSim.Apply(propHei, Order.Cast(2, new Vector2(640f, 0f))));
            Run(propSim, 0.40);
            Assert.IsNull(propHei.Dash, "1st E dash must be finished before testing running electrification");
            Assert.IsNotNull(HeiAmbushModifier.Of(propHei), "Hei must still be under active E ambush window");
            Assert.IsTrue(propSim.IsPropElectrified(0), "dashing in E past Car with ShadowDouble must electrify it");
            Assert.IsFalse(propSim.IsPropElectrified(1), "far StreetLamp #1 must not be electrified before running near it");
            Assert.IsFalse(propSim.IsPropElectrified(2), "non-conductive Tree must not be electrified even in E");

            // Run (Order.Move, no 2nd dash!) past StreetLamp #1 while E ambush is active -> must electrify StreetLamp #1!
            Assert.IsTrue(propSim.Apply(propHei, Order.Move(new Vector2(960f, 60f))));
            Run(propSim, 0.75);
            Assert.IsTrue(propSim.IsPropElectrified(1), "running under active E past StreetLamp with ShadowDouble must electrify it");
        }

        [Test]
        public void Q2_WallAndObstacleSlam_DealsBonusDamageAnd075sStun()
        {
            static (float damageDealt, float maxStunRem) RunQ2Throw(bool intoWall)
            {
                var nav = CreateWallAndPropsGrid(addWall: intoWall);
                var sim = new Simulation(isAuthority: true, nav: nav);
                var hei = sim.Spawn(0, new Vector2(-180f, 0f), 2000f, 330f, Loadouts.Hei);
                var foe = sim.Spawn(1, new Vector2(-40f, 0f), 4000f, 300f, Loadouts.Proto);
                var q = HeiQ.Of(hei);
                int qIdx = hei.Abilities.ToList().IndexOf(q);

                Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, foe.Position)));
                Run(sim, 0.40);
                Assert.IsTrue(q.HasActiveUnitTether);

                float hpBeforeQ2 = foe.Health;
                // Throw straight east across wall [128..320] (when intoWall=true) or open space (when intoWall=false).
                Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(460f, 0f))));
                float maxStunAfterThrow = 0f;
                for (int t = 0; t < TestTime.Ticks(1.50); t++)
                {
                    sim.Step();
                    if (HeiW.Of(hei)?.TowSpinActive != true)
                    {
                        for (int m = 0; m < foe.Modifiers.Count; m++)
                            if (foe.Modifiers[m] is StunModifier st && st.Remaining > maxStunAfterThrow)
                                maxStunAfterThrow = st.Remaining;
                    }
                }
                return (hpBeforeQ2 - foe.Health, maxStunAfterThrow);
            }

            var (openDmg, openStun) = RunQ2Throw(intoWall: false);
            var (wallDmg, wallStun) = RunQ2Throw(intoWall: true);

            Assert.Greater(wallDmg, openDmg + 15f, "Q2 wall/obstacle slam must deal bonus wall-slam damage (+0.65 x AGI)");
            Assert.GreaterOrEqual(wallStun, 0.70f, "Q2 wall/obstacle slam must apply 0.75 s stun");
            Assert.Less(openStun, 0.35f, "Open-ground Q2 throw must only apply 0.25 s land stun");
        }

        [Test]
        public void Yellow3_AirVolley_MovedFromYellow4_UnlocksMidAirFWithoutYellow4()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);
            var f = HeiF.Of(hei);
            int wIdx = hei.Abilities.ToList().IndexOf(w);
            int fIdx = hei.Abilities.ToList().IndexOf(f);

            // Unlock ONLY Yellow 4 (DaggerNetwork): must NOT unlock airborne W + F anymore!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.DaggerNetwork));
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.6); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 35f) break;
            }
            Assert.IsTrue(w.IsAirborne);
            Assert.AreSame(f, sim.ActiveForm(hei, fIdx), "Yellow 4 alone must NO LONGER swap airborne F to HeiFAirVolley");
            Assert.IsFalse(f.CanUseInCurrentState(sim, hei), "Airborne F must be unavailable with only Yellow 4");

            // Unlock Yellow 3 (AirVolley): immediately swaps airborne F to HeiFAirVolley!
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.AirVolley));
            Assert.AreSame(HeiFAirVolley.Of(hei), sim.ActiveForm(hei, fIdx), "Yellow 3 must swap airborne F to HeiFAirVolley");
            Assert.IsTrue(f.CanUseInCurrentState(sim, hei));
        }

        [Test]
        public void Red2_SkyReaper_AcceptsDirectEnemyAndAllyTargets_BlocksHiddenEnemy_AndGrabsMidFlight()
        {
            var nav = CreateWallAndPropsGrid(addWall: true); // solid building wall at x in [128..320], y in [-512..512]
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var ally = sim.Spawn(0, new Vector2(-420f, 420f), 2000f, 330f, Loadouts.Proto);
            var enemy = sim.Spawn(1, new Vector2(-900f, 0f), 3000f, 300f, Loadouts.Proto);
            var w = HeiW.Of(hei);

            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));

            // 1) Invisible enemy must be rejected as a direct grapple target.
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 2.0f, isDirect: true);
            Assert.IsFalse(w.ResolveUnitAnchor(sim, hei, enemy.Position, enemy.Id, out _, out _, out _),
                "ResolveUnitAnchor must reject invisible enemies");
            Assert.IsFalse(sim.Apply(hei, Order.CastOn(1, enemy.Id, enemy.Position)),
                "Red 2 W must reject CastOn targeting an invisible enemy");
            Assert.IsFalse(sim.Apply(hei, Order.Cast(1, enemy.Position)),
                "Red 2 W must reject open-ground click on an invisible enemy");
            Assert.AreEqual(HeiGrappleState.Idle, w.State);
            Assert.AreEqual(-1, w.AnchorUnitId);
            Assert.AreEqual(2, w.Charges);
            enemy.modifiers.Clear();

            // 2) Visible enemy IS accepted as a direct grapple target, pulls Hei into grab range, and completes full 4-slash + SS combo!
            Assert.IsTrue(w.ResolveUnitAnchor(sim, hei, enemy.Position, enemy.Id, out int enemyAnchorId, out _, out _));
            Assert.AreEqual(enemy.Id, enemyAnchorId);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, enemy.Id, enemy.Position)),
                "Red 2 W must accept a visible enemy hero as a direct grapple target");

            bool sawEnemyAnchor = false, directAirCarry = false, directAirSlash = false, directAirSlam = false;
            int directSlashCues = 0, directSlamCues = 0;
            for (int t = 0; t < TestTime.Ticks(2.8); t++)
            {
                sim.Step();
                if (w.AnchorUnitId == enemy.Id) sawEnemyAnchor = true;
                if (w.State == HeiGrappleState.AirCarry) directAirCarry = true;
                if (w.State == HeiGrappleState.AirSlash) directAirSlash = true;
                if (w.State == HeiGrappleState.AirSlamDive) directAirSlam = true;
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick != sim.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id) continue;
                    if (ev.SecondaryId >= HeiW.CueAirSlashBase && ev.SecondaryId < HeiW.CueAirSlashBase + 4) directSlashCues++;
                    if (ev.SecondaryId == HeiW.CueSlamLand) directSlamCues++;
                }
            }
            Assert.IsTrue(sawEnemyAnchor, "Direct enemy W must latch AnchorUnitId onto enemy");
            Assert.IsTrue(directAirCarry, "Direct enemy W must pull inside SkyReaperGrabRadius and trigger AirCarry");
            Assert.IsTrue(directAirSlash);
            Assert.IsTrue(directAirSlam);
            Assert.AreEqual(4, directSlashCues);
            Assert.AreEqual(1, directSlamCues);
            Assert.IsTrue(w.IsAirComboTargetOnCooldown(enemy.Id), "Enemy must enter 3 s per-target air combo cooldown");

            // 3) While enemy is on 3 s grab cooldown, direct enemy W still pulls Hei in as a gap-closer without re-grabbing or self-towing Q!
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            enemy.Position = new Vector2(-900f, 0f);
            var q = HeiQ.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, enemy.Position)));
            Run(sim, 0.45);
            Assert.IsTrue(q.HasActiveUnitTether, "Q tether must be active on enemy before W gap-close");
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, enemy.Id, enemy.Position)));
            bool sawGapCloseAnchor = false, regrabbedOnCd = false, selfTowedAnchor = false;
            float minDistToEnemy = float.PositiveInfinity;
            for (int t = 0; t < TestTime.Ticks(1.0); t++)
            {
                sim.Step();
                if (w.AnchorUnitId == enemy.Id) sawGapCloseAnchor = true;
                if (w.IsAirComboActive) regrabbedOnCd = true;
                if (w.TowTargetId == enemy.Id && w.AnchorUnitId == enemy.Id) selfTowedAnchor = true;
                float d = Vector2.Distance(hei.Position, enemy.Position);
                if (d < minDistToEnemy) minDistToEnemy = d;
            }
            Assert.IsTrue(sawGapCloseAnchor, "Direct enemy W must still pull toward an enemy on air-combo cooldown");
            Assert.IsFalse(regrabbedOnCd, "Direct enemy W must respect 3 s per-target air-combo cooldown");
            Assert.IsFalse(selfTowedAnchor, "W anchored to the Q-tethered enemy must not tow that same enemy simultaneously");
            Assert.Less(minDistToEnemy, 120f, "Hei must pull right into melee range of the enemy");

            // 4) W STILL accepts an allied hero as a direct grapple target.
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            Assert.IsTrue(w.ResolveUnitAnchor(sim, hei, ally.Position, ally.Id, out int allyAnchorId, out _, out _));
            Assert.AreEqual(ally.Id, allyAnchorId);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, ally.Id, ally.Position)),
                "Red 2 W must accept an allied hero as a direct grapple target");
            Run(sim, 0.30);
            Assert.AreEqual(ally.Id, w.AnchorUnitId);
            Run(sim, 2.80); // finish grapple + expire 3 s air-combo target cooldown

            // 5) W STILL grabs an enemy mid-flight during a wall grapple!
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            enemy.Position = new Vector2(-120f, 0f); // directly between Hei (-420, 0) and wall [128..320]
            enemy.Health = enemy.MaxHealth;
            ally.Position = new Vector2(-1200f, -1200f);
            Assert.IsFalse(w.IsAirComboTargetOnCooldown(enemy.Id));

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(192f, 0f), 280f)),
                "wall grapple across enemy path must succeed");
            bool sawAirCarry = false, sawAirSlash = false, sawAirSlam = false;
            int slashCues = 0, slamCues = 0;
            for (int t = 0; t < TestTime.Ticks(2.8); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.AirCarry) sawAirCarry = true;
                if (w.State == HeiGrappleState.AirSlash) sawAirSlash = true;
                if (w.State == HeiGrappleState.AirSlamDive) sawAirSlam = true;
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick != sim.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id) continue;
                    if (ev.SecondaryId >= HeiW.CueAirSlashBase && ev.SecondaryId < HeiW.CueAirSlashBase + 4) slashCues++;
                    if (ev.SecondaryId == HeiW.CueSlamLand) slamCues++;
                }
            }

            Assert.IsTrue(sawAirCarry, "wall grapple flying through an enemy must still grab them mid-flight");
            Assert.IsTrue(sawAirSlash);
            Assert.IsTrue(sawAirSlam);
            Assert.AreEqual(4, slashCues);
            Assert.AreEqual(1, slamCues);
            Assert.Less(enemy.Health, 2820f);
        }

        [Test]
        public void Q_CastMidAirDuringWFlight_FiresWireWithoutCancellingFlight_AndStartsTow()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(-120f, 260f), 2500f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            int wIdx = hei.Abilities.ToList().IndexOf(w);

            // Launch W toward the east wall (x >= 128) and climb cleanly into mid-air flight.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 280f)));
            for (int t = 0; t < TestTime.Ticks(0.6); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 25f)
                    break;
            }
            Assert.IsTrue(w.IsAirborne, "Hei must be airborne in W before throwing mid-air Q");
            Assert.Greater(sim.UnitHeight(hei), 25f);
            Assert.IsTrue(q.CanUseInCurrentState(sim, hei), "HeiQ must report usable mid-air during W flight");

            // Cast Q1 directly while airborne in W: must fire wire without cancelling W, go on CD, and emit CastExecute.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, enemy.Position)),
                "casting Q1 mid-air during W flight must succeed");
            Assert.IsTrue(w.IsAirborne, "throwing Q1 mid-air must NOT cancel W flight");
            Assert.GreaterOrEqual(q.ActiveProjectileId, 0, "mid-air Q1 must launch the cable projectile immediately");
            Assert.Greater(q.CooldownRemaining, 8f, "mid-air Q1 must apply its normal cooldown");
            bool sawQExec = sim.Events.Any(ev => ev.Tick == sim.Tick && ev.Kind == SimEventKind.CastExecute
                && ev.UnitId == hei.Id && ev.AbilityIndex == qIdx);
            Assert.IsTrue(sawQExec, "mid-air Q1 must emit CastExecute so View plays the throw sound");

            // Step until the wire hits the enemy and W picks up the airborne tow.
            bool startedTow = false;
            for (int t = 0; t < TestTime.Ticks(0.5); t++)
            {
                sim.Step();
                if (w.IsTowing && w.TowTargetId == enemy.Id)
                {
                    startedTow = true;
                    break;
                }
            }
            Assert.IsTrue(q.HasActiveUnitTether, "mid-air Q1 must tether the struck enemy");
            Assert.IsTrue(startedTow, "mid-air Q1 hit during W flight must automatically start towing the enemy");
        }

        [Test]
        public void E_GrantsInvisibility_PreservedWhenCastingW_AndBrokenByQ()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(-100f, 300f), 2500f, 300f, Loadouts.Proto);
            var e = HeiE.Of(hei);
            var w = HeiW.Of(hei);
            var q = HeiQ.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);
            int wIdx = hei.Abilities.ToList().IndexOf(w);
            int eIdx = hei.Abilities.ToList().IndexOf(e);

            // Casting E grants invisibility immediately on dash and preserves it across the ambush window.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(eIdx, new Vector2(-200f, 0f))));
            Run(sim, 0.40);
            Assert.IsTrue(hei.IsInvisible, "HeiE must grant invisibility");
            Assert.IsNotNull(HeiAmbushModifier.Of(hei));
            Assert.IsFalse(sim.IsVisibleToAnyEnemy(hei), "invisible Hei must be unseen by enemies without True Sight");

            // Casting W (ground grapple + airborne flight) must NOT break E invisibility!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 280f)));
            Run(sim, 0.35);
            Assert.IsTrue(w.IsAirborne, "W grapple must launch cleanly from stealth");
            Assert.IsTrue(hei.IsInvisible, "casting and flying on W must NOT break E invisibility");

            // Casting Q mid-air breaks invisibility as expected.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, enemy.Position)));
            Assert.IsFalse(hei.IsInvisible, "casting Q must break E invisibility");
        }

        [Test]
        public void Red2_SkyReaper_EnforcesThreeSecondPerTargetCooldown_WithSnapshotRoundTrip()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemyA = sim.Spawn(1, new Vector2(-120f, 0f), 4000f, 300f, Loadouts.Proto);
            var enemyB = sim.Spawn(1, new Vector2(-120f, 300f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));
            var w = HeiW.Of(hei);
            int wIdx = hei.Abilities.ToList().IndexOf(w);

            // 1) First grapple through enemyA triggers SkyReaper air combo.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 280f)));
            Run(sim, 2.20);
            Assert.IsFalse(w.IsAirComboActive, "first air combo must finish within 2.2 s");
            Assert.IsTrue(w.IsAirComboTargetOnCooldown(enemyA.Id), "enemyA must enter 3 s SkyReaper cooldown");
            Assert.IsFalse(w.IsAirComboTargetOnCooldown(enemyB.Id), "enemyB must NOT share enemyA's cooldown");

            // Snapshot round-trip while Idle preserves per-target cooldown cleanly!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(HeiW.Of(mirror.GetUnit(hei.Id)).IsAirComboTargetOnCooldown(enemyA.Id));

            // 2) Immediately flying through enemyA again within 3 s must NOT re-grab enemyA!
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            enemyA.Position = new Vector2(-120f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 280f)));
            bool grabbedAgainEarly = false;
            for (int t = 0; t < TestTime.Ticks(0.90); t++)
            {
                sim.Step();
                if (w.IsAirComboActive) { grabbedAgainEarly = true; break; }
            }
            Assert.IsFalse(grabbedAgainEarly, "SkyReaper must NOT grab the same enemy within 3 seconds");

            // 3) After 3.0 s elapse, enemyA can be grabbed again!
            Run(sim, 2.30);
            Assert.IsFalse(w.IsAirComboTargetOnCooldown(enemyA.Id), "3 s per-target SkyReaper cooldown must expire");
            w.RefillCharges(hei);
            hei.Position = new Vector2(-420f, 0f);
            enemyA.Position = new Vector2(-120f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 280f)));
            bool grabbedAfterCd = false;
            for (int t = 0; t < TestTime.Ticks(0.90); t++)
            {
                sim.Step();
                if (w.IsAirComboActive) { grabbedAfterCd = true; break; }
            }
            Assert.IsTrue(grabbedAfterCd, "SkyReaper must grab enemyA again once the 3 s cooldown expires");
        }

        [Test]
        public void ElectrifiedProps_ShockHeiFor600MsSpeedBuff_ZeroDamage_AndWhite6ExtendsDuration()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(200f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
            };
            var nav = CreateWallAndPropsGrid(addWall: false, props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);

            // Enable prop targeting on Q, then shoot Q from outside shock range (400 u > 203 u) at the street lamp to electrify it for 6 s.
            Assert.IsTrue(sim.ToggleAbilityMode(hei, qIdx));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(200f, 0f))));
            Run(sim, 0.35);
            Assert.IsTrue(sim.IsPropElectrified(0), "Q must electrify the StreetLamp");
            Assert.IsNull(HeiShadowExitHasteModifier.Of(hei), "Hei outside shock range must not surge yet");

            // Move Hei next to the electrified lamp -> lamp zaps Hei with PropShocked, 0 dmg, 600 MS for 1.0 s!
            hei.Position = new Vector2(140f, 0f);
            int selfPropShockEvents = 0;
            for (int t = 0; t < TestTime.Ticks(0.20); t++)
            {
                sim.Step();
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.PropShocked
                        && ev.AbilityIndex == 0 && ev.SecondaryId == hei.Id)
                        selfPropShockEvents++;
                }
            }
            Assert.AreEqual(1, selfPropShockEvents, "electrified prop must emit PropShocked targeting Hei");
            Assert.AreEqual(2000f, hei.Health, 1e-3f, "electrified prop surge must deal zero damage to Hei");
            Assert.IsFalse(hei.IsStunned, "electrified prop surge must NOT stun Hei");
            Assert.AreEqual(600f, hei.CurrentMoveSpeed, 1e-2f, "electrified prop surge must buff Hei to 600 MS");
            var surge = HeiShadowExitHasteModifier.Of(hei);
            Assert.IsNotNull(surge);
            Assert.AreEqual(HeiShadowExitHasteModifier.SourceElectricSurge, surge.SourceKind);

            // Snapshot round-trip preserves SourceElectricSurge cleanly!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(HeiShadowExitHasteModifier.SourceElectricSurge,
                HeiShadowExitHasteModifier.Of(mirror.GetUnit(hei.Id)).SourceKind);

            // Walk away and verify buff lasts ~1.0 s and expires cleanly.
            hei.Position = new Vector2(-600f, 0f);
            Run(sim, 1.05);
            Assert.IsNull(HeiShadowExitHasteModifier.Of(hei), "base electric prop speed surge must expire after 1.0 s");

            // Unlock White 6 (ConductiveOverload) -> surge lasts 1.5 s!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ConductiveOverload));
            Run(sim, 0.25); // clear 1.15 s target ICD
            hei.Position = new Vector2(140f, 0f);
            Run(sim, 0.05);
            var longSurge = HeiShadowExitHasteModifier.Of(hei);
            Assert.IsNotNull(longSurge);
            Assert.Greater(longSurge.Remaining, 1.35f, "White 6 ConductiveOverload must extend prop surge to 1.5 s");
        }

        [Test]
        public void WhiteTalents_All8Nodes_UnlockAndApplyExpectedStatsChargesAndSkillUpgrades()
        {
            var sim = new Simulation(isAuthority: true);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);
            var e = HeiE.Of(hei);
            var f = HeiF.Of(hei);
            var r = HeiR.Of(hei);
            var t = HeiT.Of(hei);

            float baseAgi = hei.Agility;
            float baseHp = hei.MaxHealth;
            float baseMs = hei.CurrentMoveSpeed;
            float baseVision = sim.GetUnitVision(hei).MaxRadius;
            float baseRStrike = r.RawStrikeDamage(hei);
            float baseFLock = f.RawLockDamage(hei);

            Assert.AreEqual(1, w.EffectiveMaxCharges(hei));
            Assert.AreEqual(1, w.Charges);
            Assert.AreEqual(1150f, q.EffectiveRange(hei), 1e-2f);
            Assert.AreEqual(35f, q.EffectiveShockSlowPercent(hei), 1e-2f);
            Assert.AreEqual(1.65f, HeiW.EffectiveTowWallSlamBonusAgiMult(hei), 1e-4f);
            Assert.AreEqual(520f, e.EffectiveDashDistance(hei), 1e-2f);
            Assert.AreEqual(450f, e.EffectiveAmbushRadius(hei), 1e-2f);
            Assert.AreEqual(2.5f, e.EffectiveAmbushWindow(hei), 1e-3f);
            Assert.AreEqual(0.55f, t.EffectiveConductiveBonusAgiMult(hei), 1e-4f);

            // Unlock all 8 White Talents!
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.White, 8));
            for (int node = 0; node < 8; node++)
                Assert.IsTrue(sim.UnlockTalent(hei, node), $"Hei White talent node {node} must unlock cleanly");

            // White 1: +1 W charge (1 -> 2, and immediately granted).
            Assert.AreEqual(2, w.EffectiveMaxCharges(hei));
            Assert.AreEqual(2, w.Charges);
            // White 2: +10 AGI.
            Assert.AreEqual(baseAgi + HeiTalents.ContractorAgilityBonus, hei.Agility, 1e-3f);
            // White 3: +200 HP & +25 MS.
            Assert.AreEqual(baseHp + HeiTalents.BulletproofCoatMaxHealthBonus, hei.MaxHealth, 1e-3f);
            Assert.AreEqual(baseMs + HeiTalents.BulletproofCoatMoveSpeedBonus, hei.CurrentMoveSpeed, 1e-2f);
            // White 4: Q +200 range, +15% slow; Q2 wall slam +0.30x AGI (1.65 -> 1.95).
            Assert.AreEqual(1350f, q.EffectiveRange(hei), 1e-2f);
            Assert.AreEqual(50f, q.EffectiveShockSlowPercent(hei), 1e-2f);
            Assert.AreEqual(1.95f, HeiW.EffectiveTowWallSlamBonusAgiMult(hei), 1e-4f);
            // White 5: E +130 dash, +100 ambush radius, +1.0 s window.
            Assert.AreEqual(650f, e.EffectiveDashDistance(hei), 1e-2f);
            Assert.AreEqual(550f, e.EffectiveAmbushRadius(hei), 1e-2f);
            Assert.AreEqual(3.5f, e.EffectiveAmbushWindow(hei), 1e-3f);
            // White 6: T +0.42x conductive bonus (0.55 -> 0.97).
            Assert.AreEqual(0.97f, t.EffectiveConductiveBonusAgiMult(hei), 1e-4f);
            // White 7: F +0.55x lock damage + LVL 1 360° shield while weaving.
            Assert.Greater(f.RawLockDamage(hei), baseFLock + 40f);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)));
            bool sawWeaveShield = false;
            for (int tick = 0; tick < TestTime.Ticks(0.9); tick++)
            {
                sim.Step();
                if (f.Weaving && hei.Modifiers.OfType<DefenseModifier>().Any(d => d.Level >= 1 && d.Angle >= 359f))
                {
                    sawWeaveShield = true;
                    break;
                }
            }
            Assert.IsTrue(sawWeaveShield, "White 7 SteelThreadMastery must grant a LVL 1 360° shield while weaving F");
            // White 8: +250 vision & +15% R damage.
            Assert.AreEqual(baseVision + HeiTalents.NightEyesVisionBonus, sim.GetUnitVision(hei).MaxRadius, 1e-2f);
            Assert.AreEqual((baseAgi + 10f) * r.StrikeAgiMult * HeiTalents.NightEyesRDamageMultiplier, r.RawStrikeDamage(hei), 1e-2f);
            Assert.Greater(r.RawStrikeDamage(hei), baseRStrike * 1.15f);
        }

        [Test]
        public void Q_RightClickToggle_SwitchesBetweenPropsAndHeroesOnly_WithSnapshotRoundTrip()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(260f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
            };
            var nav = CreateWallAndPropsGrid(addWall: false, props: props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(540f, 0f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            int qIdx = hei.Abilities.ToList().IndexOf(q);

            // Default: alternative mode ON (TargetsProps == false, IsToggleOn == true) -> bypasses StreetLamp and tethers enemy!
            Assert.IsFalse(q.TargetsProps);
            Assert.IsTrue(q.IsToggleOn(hei));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, enemy.Position)));
            Run(sim, 0.45);
            Assert.IsFalse(sim.IsPropElectrified(0), "default Q must bypass the StreetLamp");
            Assert.IsTrue(q.HasActiveUnitTether, "default Q must bypass the StreetLamp and tether the enemy behind it");
            Assert.Less(enemy.Health, 2000f);

            // RMB toggle on Q -> enables prop targeting (TargetsProps == true, IsToggleOn == false) & snapshot round-trips!
            q.ClearTether(sim, hei);
            q.CooldownRemaining = 0f;
            enemy.Health = 2000f;
            Assert.IsTrue(sim.ToggleAbilityMode(hei, qIdx));
            Assert.IsTrue(q.TargetsProps);
            Assert.IsFalse(q.IsToggleOn(hei));

            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(HeiQ.Of(mirror.GetUnit(hei.Id)).TargetsProps);

            // With prop targeting enabled, Q stops on the StreetLamp at x=260, never reaching enemy at x=540.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, enemy.Position)));
            Run(sim, 0.40);
            Assert.IsTrue(sim.IsPropElectrified(0), "toggled Q must hit and electrify the StreetLamp");
            Assert.AreEqual(2000f, enemy.Health, 1e-2f, "toggled Q stopped by lamp must not hit enemy behind it");
        }

        [Test]
        public void W_AerialPropThrow_DealsMoreDamageAndLongerStunThanGroundQ2PropThrow()
        {
            static (float dmg, float maxStun) MeasurePropThrow(bool fromAir)
            {
                var props = new[]
                {
                    new MapPropDef(0, MapPropKind.Car, new Vector2(-120f, 0f), 0f, 0f, 70f, 70f, 70f, 140f),
                };
                var nav = CreateWallAndPropsGrid(addWall: true, props: props);
                var sim = new Simulation(isAuthority: true, nav: nav);
                var hei = sim.Spawn(0, new Vector2(-340f, 0f), 2000f, 330f, Loadouts.Hei);
                var victim = sim.Spawn(1, new Vector2(-260f, 460f), 3000f, 300f, Loadouts.Proto);
                var q = HeiQ.Of(hei);
                var w = HeiW.Of(hei);
                int qIdx = hei.Abilities.ToList().IndexOf(q);
                int wIdx = hei.Abilities.ToList().IndexOf(w);

                // Enable prop targeting on Q, then tether the car with Q1.
                Assert.IsTrue(sim.ToggleAbilityMode(hei, qIdx));
                Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, new Vector2(-120f, 0f))));
                Run(sim, 0.35);
                Assert.IsTrue(q.HasActivePropTether, "Q1 must tether the Car");

                if (fromAir)
                {
                    // Launch W onto the east wall so Hei climbs airborne while towing the car!
                    Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 320f)));
                    for (int t = 0; t < TestTime.Ticks(0.6); t++)
                    {
                        sim.Step();
                        if (w.IsAirborne && w.IsTowing && sim.UnitHeight(hei) > 25f)
                            break;
                    }
                    Assert.IsTrue(w.IsAirborne && w.IsTowing, "Hei must be airborne towing the car before aerial Q2 throw");
                    victim.Position = hei.Position + new Vector2(-260f, 360f);
                }

                float hpBefore = victim.Health;
                Assert.IsTrue(sim.Apply(hei, Order.Cast(qIdx, victim.Position)));
                float impactDmg = 0f;
                float impactStun = 0f;
                for (int t = 0; t < TestTime.Ticks(1.8); t++)
                {
                    sim.Step();
                    if (victim.Health < hpBefore)
                    {
                        impactDmg = hpBefore - victim.Health;
                        for (int m = 0; m < victim.Modifiers.Count; m++)
                            if (victim.Modifiers[m] is StunModifier st && st.Remaining > impactStun)
                                impactStun = st.Remaining;
                        break;
                    }
                }
                return (impactDmg, impactStun);
            }

            var (groundDmg, groundStun) = MeasurePropThrow(fromAir: false);
            var (airDmg, airStun) = MeasurePropThrow(fromAir: true);

            Assert.Greater(groundDmg, 40f, "ground prop throw must deal damage");
            Assert.Greater(airDmg, groundDmg * 1.30f, "aerial W prop throw must deal ~1.40x damage compared to ground Q2");
            Assert.Greater(airStun, groundStun + 0.25f, "aerial W prop throw must apply +0.35 s longer stun than ground Q2");
        }

        [Test]
        public void Yellow3_MidAirW_DaggerVolleyTeleportElectricSS_DropsAllDaggersTeleportsAndDealsEmpoweredSlam()
        {
            var nav = CreateWallAndPropsGrid(addWall: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(-120f, 260f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.AirVolley));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.DaggerNetwork));

            var w = HeiW.Of(hei);
            var f = HeiF.Of(hei);
            var net = HeiDaggerNetwork.Of(hei);
            int wIdx = hei.Abilities.ToList().IndexOf(w);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            int netIdx = hei.Abilities.ToList().IndexOf(net);
            Assert.AreEqual(6, net.Charges);

            // Launch W onto the east wall and climb airborne.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(192f, 0f), 320f)));
            for (int t = 0; t < TestTime.Ticks(0.6); t++)
            {
                sim.Step();
                if (w.State == HeiGrappleState.Pulling && sim.UnitHeight(hei) > 35f)
                    break;
            }
            Assert.IsTrue(w.IsAirborne, "Hei must be airborne on W");

            // 1) Mid-air A + LMB (Order.AttackMove) throws ONE single dagger without triggering volley or ending W flight!
            Assert.IsTrue(sim.Apply(hei, Order.AttackMove(new Vector2(-200f, -240f))));
            Assert.AreEqual(5, net.Charges, "mid-air A+LMB must spend only 1 dagger charge");
            Assert.IsFalse(w.DaggerDiveActive, "mid-air A+LMB must NOT start full volley + Electric SS dive");
            Assert.IsTrue(w.IsAirborne, "mid-air A+LMB must preserve ongoing W flight");

            // Refill to 6 charges & verify mid-air F switches to HeiFAirVolley with its own independent 15 s cooldown!
            net.RefillCharges(hei);
            var airVolley = HeiFAirVolley.Of(hei);
            Assert.IsNotNull(airVolley, "Hei must have separate HeiFAirVolley ability for W+F");
            Assert.AreSame(airVolley, sim.ActiveForm(hei, fIdx), "Airborne W with Yellow 4 must swap slot F to HeiFAirVolley");
            f.CooldownRemaining = 12.0f;
            Assert.IsTrue(airVolley.IsReady, "Airborne HeiFAirVolley cooldown must be independent of ground HeiF cooldown");
            Assert.IsTrue(f.CanBypassCooldown(hei), "airborne Yellow 4 F must bypass F web cooldown while HeiFAirVolley is ready");
            Assert.IsTrue(f.CanUseInCurrentState(sim, hei));

            Vector2 targetSpot = enemy.Position;
            float hpBefore = enemy.Health;
            uint lastEvId = sim.Events.Count > 0 ? sim.Events[sim.Events.Count - 1].Id : 0u;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, targetSpot)));
            Assert.AreEqual(12.0f, f.CooldownRemaining, 1e-3f, "airborne F volley must not reset or alter ground F web cooldown");
            Assert.AreEqual(HeiTalents.DaggerVolleyCooldown, airVolley.CooldownRemaining, 0.05f,
                "airborne W+F must start its own separate 30 s cooldown on HeiFAirVolley");
            Assert.AreEqual(5, net.Charges, "dagger #0 must fire immediately on airborne F with zero input lag");
            Assert.IsTrue(w.DaggerDiveActive);
            Assert.IsTrue(w.DaggerVolleyThrowing);
            Assert.AreEqual(6, w.DaggerDiveCount);
            Assert.AreEqual(1, w.DaggerVolleyThrown);
            Assert.Greater(w.DaggerVolleyNextIn, 0f);
            Assert.Greater(w.DaggerDiveWaitRemaining, 0f);

            var throwCueTicks = new System.Collections.Generic.List<long>(6);
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Id <= lastEvId) continue;
                if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == hei.Id
                    && ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerThrow)
                    throwCueTicks.Add(ev.Tick);
            }
            Assert.AreEqual(1, throwCueTicks.Count, "initial A+LMB must immediately emit CueDaggerThrow for dagger #0");

            // Snapshot round-trip mid-barrage preserves all staggered dagger volley state!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mw = HeiW.Of(mirror.GetUnit(hei.Id));
            Assert.AreEqual(6, mw.DaggerDiveCount);
            Assert.AreEqual(1, mw.DaggerVolleyThrown);
            Assert.AreEqual(w.DaggerVolleyNextIn, mw.DaggerVolleyNextIn, 1e-4f);
            Assert.AreEqual(w.DaggerVolleyBaseAngle, mw.DaggerVolleyBaseAngle, 1e-4f);
            Assert.AreEqual(w.DaggerDiveWaitRemaining, mw.DaggerDiveWaitRemaining, 1e-4f);
            Assert.AreEqual(w.DaggerDiveCenter.X, mw.DaggerDiveCenter.X, 1e-4f);
            Assert.AreEqual(w.DaggerDiveCenter.Y, mw.DaggerDiveCenter.Y, 1e-4f);

            int blinkCues = 0, electricSlamCues = 0, throwingTicks = 0;
            bool sawElevatedAboveTarget = false;
            float minThrowingHeight = float.PositiveInfinity;
            for (int t = 0; t < TestTime.Ticks(1.8); t++)
            {
                sim.Step();
                if (w.DaggerVolleyThrowing)
                {
                    throwingTicks++;
                    float h = sim.UnitHeight(hei);
                    if (h < minThrowingHeight) minThrowingHeight = h;
                }
                if (w.State == HeiGrappleState.Diving && Vector2.Distance(hei.Position, targetSpot) < 12f && sim.UnitHeight(hei) > 250f)
                    sawElevatedAboveTarget = true;
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Tick != sim.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id)
                        continue;
                    if (ev.AbilityIndex == netIdx && ev.SecondaryId == HeiDaggerNetwork.CueDaggerThrow)
                        throwCueTicks.Add(ev.Tick);
                    if (ev.AbilityIndex == wIdx && ev.SecondaryId == HeiW.CueDaggerBlink)
                        blinkCues++;
                    if (ev.AbilityIndex == wIdx && ev.SecondaryId == HeiW.CueElectricSlamLand)
                        electricSlamCues++;
                }
            }

            Assert.AreEqual(6, throwCueTicks.Count, "all 6 daggers must emit individual CueDaggerThrow cues");
            for (int i = 1; i < throwCueTicks.Count; i++)
                Assert.Greater(throwCueTicks[i], throwCueTicks[i - 1], "staggered daggers must fire sequentially across distinct ticks");
            float volleySpan = (throwCueTicks[throwCueTicks.Count - 1] - throwCueTicks[0]) * Simulation.TickDt;
            Assert.GreaterOrEqual(volleySpan, 0.28f, "6-dagger mid-air barrage must span >= 0.28 s");
            Assert.Greater(throwingTicks, 0);
            Assert.GreaterOrEqual(minThrowingHeight, 140f, "Hei must stay suspended in slow-fall (>= 140 u) throughout mid-air dagger barrage");
            Assert.AreEqual(0, net.Charges, "all 6 dagger charges must be spent by end of barrage");
            Assert.AreEqual(1, blinkCues, "dagger volley dive must emit CueDaggerBlink before teleporting above target");
            Assert.IsTrue(sawElevatedAboveTarget, "Hei must teleport high above the dagger landing center before diving");
            Assert.AreEqual(1, electricSlamCues, "touchdown must emit CueElectricSlamLand");
            Assert.IsFalse(w.DaggerDiveActive);
            Assert.AreEqual(6, net.Daggers.Count, "all 6 thrown daggers must plant around the target center");
            float expectedBaseSlam = sim.EstimateHitDamage(hei, enemy, w.RawSlamDamage(hei), magical: true);
            float expectedElectricSlam = sim.EstimateHitDamage(hei, enemy,
                hei.Agility * (HeiTalents.DaggerVolleySlamBaseAgiMult + 6 * HeiTalents.DaggerVolleySlamBonusAgiMultPerDagger), magical: true);
            Assert.GreaterOrEqual(hpBefore - enemy.Health, expectedElectricSlam - 1.5f,
                "6-dagger electric SS slam must include base + full 6-dagger bonus damage");
            Assert.Greater(hpBefore - enemy.Health, expectedBaseSlam * 1.15f,
                "6-dagger electric SS slam must still deal more damage than a normal SS slam");

            // After landing, ground HeiF is unaffected by HeiFAirVolley's cooldown, while re-entering air still enforces HeiFAirVolley CD!
            f.CooldownRemaining = 0f;
            Assert.AreSame(f, sim.ActiveForm(hei, fIdx), "On ground, slot F must show ground HeiF");
            Assert.IsTrue(f.CanUseInCurrentState(sim, hei), "Ground HeiF must stay usable while HeiFAirVolley is on cooldown");
            Assert.Greater(airVolley.CooldownRemaining, 10f, "HeiFAirVolley must still be on its own cooldown");

            net.RefillCharges(hei);
            w.RefillCharges(hei);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(wIdx, new Vector2(320f, 0f), 260f)));
            Run(sim, 0.35);
            Assert.IsTrue(w.IsAirborne);
            Assert.AreSame(airVolley, sim.ActiveForm(hei, fIdx));
            Assert.IsFalse(airVolley.CanUseInCurrentState(sim, hei), "Second airborne W+F must be blocked while HeiFAirVolley is on CD");
            Assert.IsFalse(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)), "Casting W+F while HeiFAirVolley is on CD must fail");
        }
    }
}
