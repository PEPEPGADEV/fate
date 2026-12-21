using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HeiComboTests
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

        static MapNavGrid CreateArenaGrid(MapPropDef[] props = null, bool addBuilding = false)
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
                    bool wall = addBuilding && wx >= 320f && wx <= 576f && wy >= 192f && wy <= 448f;
                    flags[y * w + x] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                    zones[y * w + x] = MapNavGrid.ZoneArena;
                }
            }
            var grid = MapNavGrid.Create(w, h, cell, -2048f, -2048f, w, h, cell, flags, zones, heights);
            if (props != null) grid.SetProps(props);
            return grid;
        }

        [Test]
        public void Q_CableTether_Lasts3Seconds_BlocksRetreatDashAndTeleport_AllowsOrbitAndTightens()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 360f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            Assert.AreEqual(4400f, q.Speed, 1e-2f, "Q cable speed must be doubled (4400)");
            Assert.AreEqual(4800f, q.Recast.PullSpeed, 1e-2f, "Q2 unit pull speed must be doubled (4800)");
            Assert.AreEqual(3700f, q.Recast.PropPullSpeed, 1e-2f, "Q2 prop pull speed must be doubled (3700)");
            Assert.IsNotNull(q);
            Assert.AreEqual(3.0f, q.TetherDuration, 1e-3f);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, enemy.Position)));
            Run(sim, 0.55);

            var tether = HeiWireTetherModifier.Of(enemy, hei);
            Assert.IsNotNull(tether);
            Assert.IsTrue(q.HasActiveTether);
            Assert.IsFalse(enemy.IsTeleportLocked, "3s steel cable tether must NOT block teleports / Master W seal");
            float initialLeash = tether.LeashRadius;
            Assert.AreEqual(600f, initialLeash, 5f);

            // Wait out the 0.70 s shock micro-stun window while still well inside the 3.0 s tether.
            Run(sim, 0.80);
            Assert.IsTrue(q.HasActiveTether, "tether must still be active past 0.8s (3.0s duration)");

            // Enemy tries to walk straight away from Hei (+X) -> must stay within initialLeash.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(1500f, 0f))));
            Run(sim, 0.45);
            Assert.LessOrEqual(Vector2.Distance(hei.Position, enemy.Position), initialLeash + 3f,
                "tethered enemy must not be able to walk away from Hei");

            // Enemy tries to dash straight away from Hei (+X) -> dash must be interrupted at the leash limit.
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, new Vector2(1500f, 0f))));
            Run(sim, 0.30);
            Assert.IsNull(enemy.Dash, "outward dash past cable leash must be interrupted");
            Assert.LessOrEqual(Vector2.Distance(hei.Position, enemy.Position), initialLeash + 3f,
                "tethered enemy must not dash away from Hei");

            // Snapshot round-trip must preserve leash fields accurately.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mirrorTether = HeiWireTetherModifier.Of(mirror.GetUnit(enemy.Id), mirror.GetUnit(hei.Id));
            Assert.IsNotNull(mirrorTether);
            Assert.AreEqual(tether.LeashRadius, mirrorTether.LeashRadius, 1e-3f);

            // Enemy can move closer / orbit toward Hei, tightening the leash slack.
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(340f, 80f))));
            Run(sim, 0.50);
            float tighterDist = Vector2.Distance(hei.Position, enemy.Position);
            Assert.Less(tighterDist, initialLeash - 80f, "tethered enemy must be allowed to move closer to Hei");
            Assert.LessOrEqual(tether.LeashRadius, tighterDist + 5f, "leash must take up slack when distance shrinks");

            // Trying to back away again after closing in must be blocked at the tighter radius.
            float lockedRadius = tether.LeashRadius;
            Assert.IsTrue(sim.Apply(enemy, Order.Move(new Vector2(1500f, 0f))));
            Run(sim, 0.30);
            Assert.LessOrEqual(Vector2.Distance(hei.Position, enemy.Position), lockedRadius + 4f);

            // Tether expires after 3.0 s total, freeing teleport lock.
            Run(sim, 1.00);
            Assert.IsFalse(q.HasActiveTether);
            Assert.IsNull(HeiWireTetherModifier.Of(enemy, hei));
            Assert.IsFalse(enemy.IsTeleportLocked);
        }

        [Test]
        public void Q_Recast_And_WTow_CanPullEnemyOutOfHeiFWeb_WithoutSnappingBack()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-280f, 0f), 2000f, 330f, Loadouts.Hei);
            var victimPos = new Vector2(120f, 0f);
            var victim = sim.Spawn(1, victimPos, 3000f, 300f, Loadouts.Proto);

            var f = HeiF.Of(hei);
            var q = HeiQ.Of(hei);
            Assert.AreEqual(4400f, q.Speed, 1e-2f, "Q cable speed must be doubled (4400)");
            Assert.AreEqual(4800f, q.Recast.PullSpeed, 1e-2f, "Q2 unit pull speed must be doubled (4800)");
            Assert.AreEqual(3700f, q.Recast.PropPullSpeed, 1e-2f, "Q2 prop pull speed must be doubled (3700)");
            int fIndex = hei.Abilities.ToList().IndexOf(f);

            // 1) Trap victim in Hei F steel web.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIndex, victimPos)));
            Run(sim, 0.85);
            var trap = HeiWebTrapModifier.Of(victim);
            Assert.IsNotNull(trap, "victim must be locked in HeiWebTrapModifier");
            Assert.IsTrue(trap.IsLocked);

            // Step well back west (540 u from victim) so Q2 pull has clear travel distance.
            hei.Position = new Vector2(-420f, 0f);

            // 2) Hit webbed victim with Q cable, then trigger Q2 recast pull -> must rip out of F web.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, victim.Position)));
            Run(sim, 0.40);
            Assert.IsTrue(q.HasActiveTether);
            Assert.IsNotNull(HeiWebTrapModifier.Of(victim), "Q impact keeps victim webbed until pulled");

            int ripCues = 0;
            var throwTarget = new Vector2(-820f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, throwTarget)));
            bool sawSpin = false;
            for (int t = 0; t < TestTime.Ticks(1.30); t++)
            {
                sim.Step();
                if (HeiW.Of(hei).TowSpinActive) sawSpin = true;
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == HeiQ.CueWebRip)
                        ripCues++;
                }
            }

            Assert.AreEqual(1, ripCues, "Q2 pulling a web-trapped victim must emit CueWebRip");
            Assert.IsTrue(sawSpin, "ground Q2 must reel in and spin-throw the tethered victim");
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "Q2 pull must remove HeiWebTrapModifier");
            Assert.Greater(Vector2.Distance(victim.Position, victimPos), 400f, "victim must be ripped out of F web and thrown");
            Assert.Less(Vector2.Distance(victim.Position, throwTarget), 20f,
                "ground Q2 must throw victim straight onto the clicked ground target without snapping back");

            // 3) Re-trap with F (under WTF for clean second check), tether with Q, and verify HeiW tow also rips out of F.
            sim.Wtf = true;
            var webPos2 = new Vector2(-100f, 0f);
            victim.Position = webPos2;
            hei.Position = new Vector2(-360f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIndex, webPos2)));
            Run(sim, 0.80);
            Assert.IsNotNull(HeiWebTrapModifier.Of(victim));

            hei.Position = new Vector2(-360f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, webPos2)));
            Run(sim, 0.36);
            Assert.IsTrue(q.HasActiveTether);
            Assert.IsNotNull(HeiWebTrapModifier.Of(victim), "web must still be active before W tow starts");

            // Grapple W onto the building wall at (352, 256) (~760 u away) to start aerial tow and drag victim out of F.
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(352f, 256f), 260f)));
            Run(sim, 0.95);
            Assert.IsNull(HeiWebTrapModifier.Of(victim), "HeiW aerial tow must also pull victim cleanly out of Hei F web");
            Assert.Greater(Vector2.Distance(victim.Position, webPos2), 180f);
        }

        [Test]
        public void Combo_InRoundsMode_RequiresRelic_ActivatesImmediatelyInBuyPhase_RejectedInFight_AndEndsAfter()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-600f, 0f), new Vector2(600f, 0f), new Vector2(0f, 0f),
                startRoundImmediately: false, buyTime: 5f);

            var hei = sim.Spawn(0, new Vector2(-600f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Ikki);
            sim.StartRound();

            var combo = HeiCombo.Of(hei);
            Assert.IsNotNull(combo);
            int comboIdx = hei.Abilities.ToList().IndexOf(combo);
            Assert.AreEqual(8, comboIdx);
            Assert.AreEqual(8, Loadouts.Slots(Loadouts.Hei)[7], "G slot (index 7) must point to HeiCombo");

            // Locked without HeiRelic in Rounds mode.
            Assert.IsTrue(combo.IsLocked(sim, hei));
            Assert.IsFalse(sim.Apply(hei, Order.Cast(comboIdx, Vector2.Zero)));

            // Grant HeiRelic -> unlocks HeiCombo during Buy Phase and activates immediately for THIS round!
            Assert.AreEqual(ItemId.HeiRelic, ItemCatalog.RelicForHero(Loadouts.Hei));
            Assert.IsTrue(sim.GiveHeroRelic(hei));
            Assert.IsFalse(combo.IsLocked(sim, hei));
            Assert.IsTrue(sim.Rounds.InBuyPhase);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(comboIdx, Vector2.Zero)),
                "HeiCombo must be castable during Buy Phase to activate for the current round");
            Run(sim, 0.45);

            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.IsTrue(combo.Active, "HeiCombo must activate immediately in Buy Phase for the current round");
            Assert.AreEqual(0f, combo.CooldownRemaining, 1e-4f, "HeiCombo 500s cooldown must not start until the blackout round ends");
            Assert.IsTrue(sim.IsNightForced);
            Assert.IsTrue(sim.AreConductivePropsElectrified);
            Assert.IsFalse(sim.IsVisionIsolated(enemy), "HeiCombo must no longer isolate enemy team vision");
            Assert.IsFalse(sim.IsVisionIsolated(hei));

            var blackoutMod = HeiBlackoutModifier.Of(enemy);
            Assert.IsNotNull(blackoutMod);
            Assert.AreEqual(900f, blackoutMod.VisionCap, 1e-3f);

            // Snapshot round-trip preserves active combo state.
            var mirrorActive = new Simulation(isAuthority: false, nav: nav);
            var activeSnap = Snapshot(sim);
            Restore(mirrorActive, activeSnap);
            CollectionAssert.AreEqual(activeSnap, Snapshot(mirrorActive));
            Assert.IsTrue(HeiCombo.Of(mirrorActive.GetUnit(hei.Id)).Active);

            // Strong dispel must NOT remove HeiBlackoutModifier.
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: true);
            Assert.IsNotNull(HeiBlackoutModifier.Of(enemy), "round blackout debuff must be undispellable");

            // End Round 1 -> Start Round 2 -> Blackout deactivates cleanly, 500s cooldown starts NOW, and casting G outside Buy Phase is rejected!
            sim.EndRound(winner: 0);
            Assert.AreEqual(combo.Cooldown, combo.CooldownRemaining, 1f, "HeiCombo 500s cooldown must start when the blackout round ends");
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsFalse(combo.Active, "HeiCombo must end when the combo round ends");
            Assert.IsFalse(sim.IsNightForced);
            Assert.IsFalse(sim.AreConductivePropsElectrified);
            Assert.IsFalse(sim.IsVisionIsolated(enemy));
            Assert.IsNull(HeiBlackoutModifier.Of(enemy));

            // Wait out Buy Phase (5s) -> outside Buy Phase, G cannot be cast in Rounds mode.
            combo.CooldownRemaining = 0f;
            Run(sim, 5.2);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.IsFalse(sim.Apply(hei, Order.Cast(comboIdx, Vector2.Zero)),
                "HeiCombo must only be castable during Buy Phase in Rounds mode");
        }

        [Test]
        public void Combo_UnlimitedWCharges_And_ConductivePropsShockOnlyEnemiesOutsideBuyPhase()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.StreetLamp, new Vector2(400f, 0f), 0f, 0f, 48f, 48f, 48f, 390f),
                new MapPropDef(1, MapPropKind.VendingMachine, new Vector2(900f, 0f), 0f, 0f, 70f, 70f, 70f, 185f),
                new MapPropDef(2, MapPropKind.Tree, new Vector2(-400f, 0f), 0f, 0f, 74f, 74f, 74f, 520f),
                new MapPropDef(3, MapPropKind.Bench, new Vector2(-400f, 400f), 0f, 0f, 68f, 68f, 68f, 78f),
            };
            var nav = CreateArenaGrid(props, addBuilding: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-900f, 0f), new Vector2(900f, 0f), new Vector2(0f, 0f),
                startRoundImmediately: false, buyTime: 1.0f);

            var hei = sim.Spawn(0, new Vector2(360f, 0f), 2000f, 330f, Loadouts.Hei);
            var ally = sim.Spawn(0, new Vector2(420f, 40f), 2000f, 300f, Loadouts.Proto);
            var enemyNearLamp = sim.Spawn(1, new Vector2(460f, 0f), 2000f, 300f, Loadouts.Proto);
            var enemyNearTree = sim.Spawn(1, new Vector2(-380f, 0f), 2000f, 300f, Loadouts.Proto);
            sim.StartRound();
            sim.GiveHeroRelic(hei);

            var combo = HeiCombo.Of(hei);
            var w = HeiW.Of(hei);
            int comboIdx = hei.Abilities.ToList().IndexOf(combo);

            // Activate immediately during Round 1 Buy Phase!
            Assert.IsTrue(sim.Apply(hei, Order.Cast(comboIdx, Vector2.Zero)));
            Run(sim, 0.45);
            Assert.IsTrue(combo.Active);

            // Move test units beside props while still in Buy Phase.
            hei.Position = new Vector2(180f, 100f);
            ally.Position = new Vector2(420f, 40f);
            enemyNearLamp.Position = new Vector2(460f, 0f);
            enemyNearTree.Position = new Vector2(-380f, 0f);

            // 1) Active combo grants +1 max W charge (1 -> 2) and halves W charge restore time (15 -> 7.5 s), not unlimited charges.
            Assert.IsFalse(w.HasUnlimitedCharges(sim, hei));
            Assert.AreEqual(2, w.EffectiveMaxCharges(hei));
            Assert.AreEqual((2, 2), w.SlotCounter(hei));
            Assert.AreEqual(7.5f, w.EffectiveChargeRestoreTime(hei), 1e-3f, "HeiCombo must halve W charge restore time (15 -> 7.5 s)");
            Assert.IsTrue(w.CanUseInCurrentState(sim, hei), "W must stay usable during HeiCombo");

            // During Buy Phase, props must NOT shock enemies yet.
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Run(sim, 0.30);
            Assert.AreEqual(2000f, enemyNearLamp.Health, "conductive props must not shock during Buy Phase");

            // Exit Buy Phase -> StreetLamp immediately shocks enemyNearLamp, NOT ally, NOT enemyNearTree!
            int shockCues = 0;
            for (int t = 0; t < TestTime.Ticks(0.65); t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.AbilityCue
                        && ev.UnitId == hei.Id && ev.SecondaryId == HeiCombo.CuePropShockBase + enemyNearLamp.Id)
                        shockCues++;
                }
            }
            Assert.AreEqual(1, shockCues, "StreetLamp must emit CuePropShockBase + victimId and obey cooldown (no multi-zap spam)");
            Assert.Less(enemyNearLamp.Health, 2000f, "conductive StreetLamp must deal magical shock damage to nearby enemy");
            Assert.IsFalse(enemyNearLamp.IsStunned, "G blackout conductive props must NOT micro-stun enemies");
            Assert.IsNotNull(HeiComboPropSlowModifier.Of(enemyNearLamp), "G blackout conductive props must heavily slow enemies");
            Assert.AreEqual(2000f, enemyNearTree.Health, "non-conductive Tree must NOT shock enemies");
            Assert.AreEqual(2000f, ally.Health, "conductive props must NOT shock Hei's allies");
            Assert.AreEqual(2000f, hei.Health, "conductive props must NOT shock Hei");

            // Verify W spends charges normally during HeiCombo (+1 max charge = 2 total, halved 7.5 s restore CD).
            Assert.AreEqual(2, w.Charges, "HeiCombo must grant +1 W charge (1 -> 2)");
            hei.Position = new Vector2(180f, 100f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(352f, 256f), 260f)),
                "HeiW 1st cast must succeed with 2 charges during HeiCombo");
            Run(sim, 0.35);
            Assert.AreEqual(1, w.Charges, "HeiW must spend 1 charge while HeiCombo is active (2 -> 1)");
            Assert.Greater(w.ChargeRestoreRemaining, 6.5f, "HeiW restore must start from halved 7.5 s CD during HeiCombo");
            Assert.LessOrEqual(w.ChargeRestoreRemaining, 7.5f, "HeiW restore must not exceed halved 7.5 s CD during HeiCombo");
            Assert.AreEqual(7.5f, w.ChargeCooldown.total, 1e-3f, "HeiW ChargeCooldown total must report halved 7.5 s");
            sim.Apply(hei, Order.Stop());
            Run(sim, 0.35);
            hei.Position = new Vector2(180f, 100f);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(352f, 256f), 260f)),
                "HeiW 2nd cast must use the bonus +1 charge during HeiCombo");
            Run(sim, 0.35);
            Assert.AreEqual(0, w.Charges, "HeiW must reach 0 charges after 2 casts (no longer unlimited)");
            sim.Apply(hei, Order.Stop());
            Run(sim, 7.0); // finishes the 7.5 s charge restore
            Assert.AreEqual(1, w.Charges, "HeiW must restore 1 charge after halved 7.5 s CD during HeiCombo");

            // Snapshot round-trip with active prop/target cooldowns.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(HeiCombo.Of(mirror.GetUnit(hei.Id)).Active);
        }

        [Test]
        public void Combo_CapsEnemyHeroVisionTo900_WhilePreservingSharedTeamAndWardVision()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-900f, 0f), new Vector2(1100f, 0f), new Vector2(1100f, 0f),
                startRoundImmediately: false, buyTime: 1.0f);

            var hei = sim.Spawn(0, new Vector2(1100f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemyA = sim.Spawn(1, new Vector2(0f, 0f), 2000f, 300f, Loadouts.Billy);
            var enemyB = sim.Spawn(1, new Vector2(1250f, 0f), 2000f, 300f, Loadouts.Ikki);
            var closeHeiAlly = sim.Spawn(0, new Vector2(440f, 0f), 2000f, 300f, Loadouts.Proto);
            // Give Billy EagleEye (+300 vision) to prove 900 cap overrides flat vision bonuses too.
            Assert.IsTrue(sim.AddTalentCurrency(enemyA, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(enemyA, BillyTalents.EagleEye));

            // Baseline before Blackout: enemyA has 1800 + 300 = 2100 vision and shares enemyB + base vision.
            Assert.Greater(sim.GetUnitVision(enemyA).Radius, 1800f);
            Assert.IsTrue(sim.IsVisibleTo(hei, enemyA));
            Assert.IsTrue(sim.HasSightFor(enemyA, hei.Position));

            // Activate HeiCombo during Round 1 Buy Phase -> active immediately for Round 1!
            var combo = HeiCombo.Of(hei);
            Assert.IsTrue(sim.GiveHeroRelic(hei));
            int comboIdx = hei.Abilities.ToList().IndexOf(combo);
            sim.StartRound();
            Assert.IsTrue(sim.Apply(hei, Order.Cast(comboIdx, Vector2.Zero)));
            Run(sim, 1.10); // cast completes in Buy Phase and Buy Phase ends
            Assert.IsTrue(combo.Active);
            Assert.IsFalse(sim.Rounds.InBuyPhase);

            // Reposition after round start and have enemyB place an allied Observer Ward right beside Hei.
            hei.Position = new Vector2(1100f, 0f);
            enemyA.Position = new Vector2(0f, 0f);
            enemyB.Position = new Vector2(1250f, 0f);
            closeHeiAlly.Position = new Vector2(440f, 0f);
            Assert.IsTrue(sim.TryAddItem(enemyB, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemyB, Order.UseItem(enemyB.FindItemSlot(ItemId.WardObserver), new Vector2(1150f, 60f))));
            Run(sim, 0.25);

            // 1) Enemy hero vision radius is still strictly capped to 900 (even with Billy EagleEye +300).
            Assert.AreEqual(900f, sim.GetUnitVision(enemyA).Radius, 1e-3f);
            Assert.AreEqual(900f, sim.GetUnitVision(enemyB).Radius, 1e-3f);
            Assert.IsFalse(sim.IsVisionIsolated(enemyA), "HeiCombo must NOT strip shared team vision");

            // 2) enemyB is right next to Hei (150 u) -> enemyB personally sees Hei.
            Assert.IsTrue(sim.HasSightFor(enemyB, hei.Position));
            Assert.IsTrue(sim.IsVisibleTo(hei, enemyB));

            // 3) enemyA is 1100 u from Hei (> 900 u), yet STILL sees Hei via shared teammate/ward/base vision!
            Assert.IsTrue(sim.HasSightFor(enemyA, hei.Position),
                "enemy hero must retain shared sight from teammate, Observer Ward, and base spawn during Blackout");
            Assert.IsTrue(sim.IsVisibleTo(hei, enemyA),
                "enemy hero must see Hei when spotted by teammate or Observer Ward");

            // 4) Move enemyB far away and place Hei at (-1050, 0) (1050 u from enemyA, far from ward/base/zone/enemyB) -> enemyA cannot see Hei!
            enemyB.Position = new Vector2(1500f, 1500f);
            hei.Position = new Vector2(-1050f, 0f);
            Assert.IsFalse(sim.IsVisibleTo(hei, enemyA),
                "Hei at 1050 u from enemyA (with no teammate/ward/zone nearby) must remain hidden beyond the 900 vision cap");

            // 5) enemyA DOES see closeHeiAlly at 440 u (< 900 u).
            Assert.IsTrue(sim.HasSightFor(enemyA, closeHeiAlly.Position));
            Assert.IsTrue(sim.IsVisibleTo(closeHeiAlly, enemyA));

            // 6) Hei gains his passive night vision bonus (+200 u -> 2000 u) during forced night, while allies keep 1800 u shared vision.
            Assert.IsFalse(sim.IsVisionIsolated(hei));
            Assert.AreEqual(Simulation.HeroVisionRange + HeiTalents.NightPassiveVisionBonus, sim.GetUnitVision(hei).Radius, 1e-3f);
            Assert.AreEqual(Simulation.HeroVisionRange, sim.GetUnitVision(closeHeiAlly).Radius, 1e-3f);
            Assert.IsTrue(sim.IsVisibleTo(enemyA, hei), "Hei's team still shares vision via closeHeiAlly");
        }

        [Test]
        public void Q_LatchesElectrifiesAndPullsCarProp_SlamsEnemy_AndShocksAfterLanding()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(760f, 0f), 0f, 0f, 115f, 115f, 80f, 135f),
            };
            var nav = CreateArenaGrid(props);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemyInPath = sim.Spawn(1, new Vector2(420f, 0f), 2000f, 300f, Loadouts.Proto);
            var enemyFar = sim.Spawn(1, new Vector2(1200f, 400f), 2000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            Assert.AreEqual(4400f, q.Speed, 1e-2f, "Q cable speed must be doubled (4400)");
            Assert.AreEqual(4800f, q.Recast.PullSpeed, 1e-2f, "Q2 unit pull speed must be doubled (4800)");
            Assert.AreEqual(3700f, q.Recast.PropPullSpeed, 1e-2f, "Q2 prop pull speed must be doubled (3700)");

            // Enable prop targeting on Q (default is heroes + daggers only), then shoot east into Car at (760, 0).
            Assert.IsTrue(sim.ToggleAbilityMode(hei, 0));
            enemyInPath.Position = new Vector2(420f, 260f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(760f, 0f))));
            Run(sim, 0.65);

            Assert.AreEqual(0, q.TetheredPropId, "Q must latch onto pullable Car prop");
            Assert.IsTrue(q.HasActivePropTether);
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must be electrified immediately upon Q latch");

            // Snapshot round-trip preserves tethered prop & ElectrifiedProps!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(0, HeiQ.Of(mirror.GetUnit(hei.Id)).TetheredPropId);
            Assert.IsTrue(mirror.IsPropElectrified(0));

            // Move enemyInPath into the pull lane between Car (760, 0) and Hei (0, 0), then yank & spin-throw behind Hei!
            enemyInPath.Position = new Vector2(420f, 0f);
            var carThrowTarget = new Vector2(-460f, 0f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, carThrowTarget)), "Q2 must cast while tethered to Car");
            Run(sim, 1.45);

            Assert.Less(enemyInPath.Health, 2000f, "Pulled Car must slam and damage enemy in its path during reel-in");
            Assert.IsTrue(sim.TryGetMapPropInfo(0, out _, out var landedPos, out _, out _));
            Assert.Less(Vector2.Distance(landedPos, carThrowTarget), 20f, "Spun Car must land inside the clicked target circle");
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must remain electrified after landing");

            // Move enemyInPath away and move second enemy right beside landed electrified Car -> receives electric prop shock + PropShocked event!
            enemyInPath.Position = new Vector2(-1200f, -1200f);
            enemyFar.Position = landedPos + new Vector2(0f, 180f);
            int shockEvents = 0;
            for (int t = 0; t < TestTime.Ticks(2.25); t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                    if (sim.Events[e].Tick == sim.Tick && sim.Events[e].Kind == SimEventKind.PropShocked && sim.Events[e].SecondaryId == enemyFar.Id)
                        shockEvents++;
            }
            Assert.GreaterOrEqual(shockEvents, 1, "Electrified landed Car must emit PropShocked and zap nearby enemy");
            Assert.Less(enemyFar.Health, 2000f);
        }

        [Test]
        public void Red1_ContractorJudgment_NightPassiveVision_LightningBar_AndPostRMarkVisionCut()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-1100f, 0f), new Vector2(1100f, 0f), new Vector2(0f, 0f),
                startRoundImmediately: true, buyTime: 0f);

            var hei = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 3000f, 340f, Loadouts.Proto);
            var enemyAlly = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 340f, Loadouts.Proto);

            // Round 1 is sunset (not night): Hei base vision = 1800.
            Assert.IsFalse(sim.IsNight);
            Assert.AreEqual(Simulation.HeroVisionRange, sim.GetUnitVision(hei).Radius, 1e-2f);

            // Round 2 is natural night: Hei gains +200 passive night vision (1800 -> 2000).
            sim.Rounds.RoundNumber = 2;
            Assert.IsTrue(sim.IsNight);
            Assert.AreEqual(Simulation.HeroVisionRange + HeiTalents.NightPassiveVisionBonus, sim.GetUnitVision(hei).Radius, 1e-2f,
                "Hei must gain passive night vision bonus during night rounds");
            sim.Rounds.RoundNumber = 1;
            Assert.IsFalse(sim.IsNight);

            // Unlock Red 1 ContractorJudgment: overhead condition bar visible via ITargetConditionBarAbility.
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            // 0 conditions: full HP, ally nearby (100 u), enemy sees Hei, day/sunset, never targeted before -> 450 u range.
            Assert.IsTrue(r.TryGetTargetConditionBar(sim, hei, enemy, out var bar0));
            Assert.AreEqual(5, bar0.MaxCount);
            Assert.AreEqual(0, bar0.ActiveCount);
            Assert.AreEqual(450f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);
            Assert.IsFalse(bar0.EmpoweredTier);
            Assert.IsFalse(bar0.MaxTier);

            // Targeted R at 0 lightnings -> 20 s CD, finisher-only strike, applies 15 s reveal mark (0% sight cut) & unlocks Condition 5!
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.Vanished);
            Assert.AreEqual(0, r.StormLightningStacks);
            Assert.AreEqual(r.StrikeCount, r.StrikesFired, "0-lightning targeted R must skip preliminary 7 strikes");
            Assert.AreEqual(20.0f, r.CooldownRemaining, 0.15f, "0-lightning targeted R must start 20 s cooldown");
            // While vanished in R, neither the active target nor bystanders may gain a fake +1 CondUnseen bolt from IsHiddenFromMap!
            Assert.IsTrue(r.TryGetTargetConditionBar(sim, hei, enemy, out var barDuringStorm0));
            Assert.AreEqual(0, barDuringStorm0.ActiveCount, "Overhead bar must stay at locked 0 bolts during 0-bolt R storm");
            Assert.IsTrue(r.TryGetTargetConditionBar(sim, hei, enemyAlly, out var barBystander0));
            Assert.AreEqual(0, barBystander0.ActiveCount, "Bystander bar must NOT gain fake +1 unseen bolt while Hei is vanished in R");
            Run(sim, 0.30);
            Assert.IsFalse(r.Vanished);
            float expectedFinisher = sim.EstimateHitDamage(hei, enemy, r.RawFinisherDamage(hei), magical: true);
            Assert.AreEqual(expectedFinisher, hpBefore - enemy.Health, 1.5f, "0-lightning targeted R must deal finisher damage only");

            var mark0 = HeiRMarkModifier.Of(enemy, hei);
            Assert.IsNotNull(mark0, "Targeted R must apply 15 s HeiRMarkModifier after completing");
            Assert.AreEqual(HeiTalents.RedRMarkDuration, mark0.Remaining, 0.3f);
            Assert.AreEqual(0, mark0.Stacks);
            Assert.AreEqual(0f, mark0.VisionReductionPercent, 1e-3f);
            Assert.IsTrue(mark0.RevealsParentThroughFogToTeam(hei.Team));
            Assert.IsFalse(mark0.TryGetPersonalTargetVisionMultiplier(hei, out _), "0-stack mark must not restrict enemy sight on Hei");

            // Condition 5 is now permanently active on enemy (+50 range per bolt: 1->500, 2->550, 3->600, 4->global)!
            Assert.AreEqual(1, r.EvaluateLightningConditions(sim, hei, enemy, out byte mask1));
            Assert.AreNotEqual(0, mask1 & HeiR.CondPreviouslyTargeted);
            Assert.AreEqual(500f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);

            // Test 4-stack targeted R mark: -36% personal vision on Hei (9% * 4) + snapshot round-trip.
            r.CooldownRemaining = 0f;
            enemy.Health = enemy.MaxHealth * 0.40f; // Cond 1: < 50% HP -> 2 bolts (550 u)
            Assert.AreEqual(550f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);
            enemyAlly.Position = new Vector2(-1400f, -1400f); // Cond 2: isolated (> 800 u) -> 3 bolts (600 u)
            Assert.AreEqual(600f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);
            sim.Rounds.RoundNumber = 2; // Cond 4: night (plus Cond 5 already active = 4 stacks even while seen -> global!)
            Assert.AreEqual(4, r.EvaluateLightningConditions(sim, hei, enemy, out _));
            Assert.AreEqual(0f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive, "4-lightning targeted R must enter enemy shadow after 0.8 s cast");
            Assert.AreEqual(HeiTalents.RedR4ShadowMaxDuration, r.ShadowTotalDuration, 1e-3f);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-3f);
            // Sitting inside enemy's shadow (IsHiddenFromMap) must NOT falsely turn a 4-bolt infiltration into 5 gold bolts!
            Assert.IsTrue(r.TryGetTargetConditionBar(sim, hei, enemy, out var barShadow4));
            Assert.AreEqual(4, barShadow4.ActiveCount, "Shadow infiltration bar must show locked 4 bolts, not 5");
            Assert.IsFalse(barShadow4.MaxTier, "4-bolt shadow infiltration must NOT falsely display 5-bolt MaxTier");
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)), "Recasting R must unleash 4-lightning storm from shadow");
            Run(sim, 1.50);
            Assert.AreEqual(34.0f - 1.50f, r.CooldownRemaining, 0.35f, "4-lightning targeted R must have 20 + 14 = 34 s cooldown");
            var mark4 = HeiRMarkModifier.Of(enemy, hei);
            Assert.IsNotNull(mark4);
            Assert.AreEqual(4, mark4.Stacks);
            Assert.AreEqual(36.0f, mark4.VisionReductionPercent, 1e-3f);
            Assert.IsTrue(mark4.TryGetPersonalTargetVisionMultiplier(hei, out float mult4));
            Assert.AreEqual(0.64f, mult4, 1e-3f);

            // Enemy's reduced personal sight of Hei = 1800 * 0.64 = 1152 u: at 1400 u enemy cannot see Hei, while still seeing other units!
            var heiAlly = sim.Spawn(0, new Vector2(1520f, 0f), 2000f, 330f, Loadouts.Proto);
            enemy.Position = new Vector2(120f, 0f);
            hei.Position = new Vector2(1520f, 0f); // 1400 u from enemy (> 1152 u, < 1800 u)
            Assert.IsFalse(sim.IsVisibleTo(hei, enemy), "4-stack mark must cut enemy personal vision on Hei by 36% (1152 u)");
            Assert.IsTrue(sim.IsVisibleTo(heiAlly, enemy), "4-stack mark must NOT cut enemy vision of other opponents");

            // Snapshot round-trip preserves HeiRMarkModifier & targetedEnemyIds cleanly.
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsNotNull(HeiRMarkModifier.Of(mirror.GetUnit(enemy.Id)));
            Assert.IsTrue(HeiR.Of(mirror.GetUnit(hei.Id)).HasTargetedEnemyBefore(enemy.Id));
        }

        [Test]
        public void Red2_SkyReaper_PlusOneWCharge_AllyGrapple_AndAirborneGrab4SlashSSSlam()
        {
            var nav = CreateArenaGrid(addBuilding: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-300f, 0f), 2000f, 330f, Loadouts.Hei);
            var ally = sim.Spawn(0, new Vector2(450f, 0f), 2000f, 330f, Loadouts.Proto);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 3000f, 300f, Loadouts.Proto);
            var w = HeiW.Of(hei);

            // Base W has 1 charge; Red 2 adds +1 charge -> 2 max charges and +1 immediate charge.
            Assert.AreEqual(1, w.EffectiveMaxCharges(hei));
            Assert.AreEqual(1, w.Charges);
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.SkyReaper));
            Assert.AreEqual(2, w.EffectiveMaxCharges(hei));
            Assert.AreEqual(2, w.Charges);

            // 1) Ally grapple (moving enemy far aside first so we verify pure ally grapple).
            enemy.Position = new Vector2(-1200f, -1200f);
            Assert.IsTrue(w.CanGrappleUnits(hei));
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, ally.Id, ally.Position)));
            Run(sim, 0.30);
            Assert.AreEqual(ally.Id, w.AnchorUnitId, "W must latch onto allied hero with Red 2");
            Run(sim, 0.65);
            Assert.Greater(hei.Position.X, 150f, "Hei must pull himself toward teammate");
            Run(sim, 1.5); // land cleanly

            // 2) Direct ENEMY grapple is accepted (snatching the enemy directly); grappling an ALLY through an enemy ALSO snatches them mid-flight -> 4 slashes -> SS slam!
            w.RefillCharges(hei);
            hei.Position = new Vector2(-240f, -120f);
            enemy.Position = new Vector2(120f, -120f);
            ally.Position = new Vector2(-1200f, -1200f);
            Assert.IsTrue(w.ResolveUnitAnchor(sim, hei, enemy.Position, enemy.Id, out int directEnemyId, out _, out _),
                "Red 2 W must accept a visible enemy hero as a direct grapple target");
            Assert.AreEqual(enemy.Id, directEnemyId);

            ally.Position = new Vector2(520f, -120f);
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(1, ally.Id, ally.Position)),
                "Red 2 W must accept an allied hero as grapple target");
            int slashCues = 0, tossCues = 0, slamCues = 0, diveTicks = 0;
            bool sawAllyAnchor = false, sawAirCarry = false, sawAirToss = false, sawAirSlash = false, sawAirSlam = false;
            float maxEnemyHeight = 0f;
            bool snapshotChecked = false;

            for (int t = 0; t < TestTime.Ticks(3.0); t++)
            {
                sim.Step();
                if (w.AnchorUnitId == ally.Id) sawAllyAnchor = true;
                if (w.State == HeiGrappleState.AirCarry)
                {
                    sawAirCarry = true;
                    if (w.IsAirComboTossing) sawAirToss = true;
                }
                if (w.State == HeiGrappleState.AirSlash)
                {
                    sawAirSlash = true;
                    if (!snapshotChecked)
                    {
                        snapshotChecked = true;
                        var mirror = new Simulation(isAuthority: false, nav: nav);
                        var snap = Snapshot(sim);
                        Restore(mirror, snap);
                        CollectionAssert.AreEqual(snap, Snapshot(mirror));
                        Assert.AreEqual(HeiGrappleState.AirSlash, HeiW.Of(mirror.GetUnit(hei.Id)).State);
                    }
                }
                if (w.State == HeiGrappleState.AirSlamDive)
                {
                    sawAirSlam = true;
                    diveTicks++;
                }
                float eh = sim.UnitHeight(enemy);
                if (eh > maxEnemyHeight) maxEnemyHeight = eh;
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick != sim.Tick || ev.Kind != SimEventKind.AbilityCue || ev.UnitId != hei.Id) continue;
                    if (ev.SecondaryId == HeiW.CueAirToss) tossCues++;
                    if (ev.SecondaryId >= HeiW.CueAirSlashBase && ev.SecondaryId < HeiW.CueAirSlashBase + 4) slashCues++;
                    if (ev.SecondaryId == HeiW.CueSlamLand) slamCues++;
                }
            }

            Assert.IsTrue(sawAllyAnchor, "W cast on ally with Red 2 must latch AnchorUnitId onto ally");
            Assert.IsTrue(sawAirCarry, "W flight through enemy must trigger AirCarry skyward launch");
            Assert.IsTrue(sawAirToss, "AirCarry must enter upward toss-release sub-phase before AirSlash");
            Assert.AreEqual(1, tossCues, "AirCarry must emit CueAirToss once when tossing victim into open air");
            Assert.IsTrue(sawAirSlash, "AirCarry must transition into AirSlash");
            Assert.IsTrue(sawAirSlam, "4 aerial slashes must transition into joint AirSlamDive");
            Assert.Greater(maxEnemyHeight, 500f, "Caught enemy must be tossed high into open air (~530 u)");
            Assert.GreaterOrEqual(diveTicks, TestTime.Ticks(0.30), "Post-4th-slash dive must be visibly paced (~0.40 s)");
            Assert.AreEqual(4, slashCues, "Red 2 must deliver exactly 4 aerial slash attacks");
            Assert.AreEqual(1, slamCues, "Joint dive must finish with SS ground slam");
            Assert.IsNull(HeiAirComboModifier.Of(enemy), "Air combo lock must clear on touchdown");
            Assert.Less(enemy.Health, 2820f, "4 slashes + SS slam must deal substantial damage");
        }

        [Test]
        public void SoloMode_WithoutBuyPhase_AllowsHeiGCombo_AndRed1RGlobalRangeAt4Lightnings()
        {
            var nav = CreateArenaGrid(addBuilding: false);
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-400f, 0f), new Vector2(400f, 0f), Vector2.Zero, startRoundImmediately: true, buyTime: 0f);
            sim.Rounds.UniversalShop = true;
            sim.Rounds.NoTimeLimit = true;

            Assert.IsTrue(sim.Rounds.Enabled);
            Assert.IsFalse(sim.Rounds.InBuyPhase);
            Assert.IsTrue(sim.Rounds.HasNoBuyPhase, "Solo Polygon (buyTime=0 / NoTimeLimit) must expose HasNoBuyPhase");

            var hei = sim.Spawn(0, new Vector2(-500f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.Proto);
            Assert.IsTrue(sim.GiveHeroRelic(hei));
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));

            // 1) G Combo works immediately in solo mode without Buy Phase, forces night, and gives Hei +200 night vision!
            var combo = HeiCombo.Of(hei);
            Assert.AreEqual(500f, combo.Cooldown, 1e-3f);
            int gIdx = hei.Abilities.ToList().IndexOf(combo);
            Assert.IsFalse(combo.IsExhausted(sim, hei));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(gIdx, Vector2.Zero)));
            Run(sim, 0.50);
            Assert.IsTrue(combo.Active);
            Assert.IsTrue(sim.IsNight, "G Combo blackout must count as night for Hei night vision and Red R Condition 4");
            Assert.AreEqual(Simulation.HeroVisionRange + HeiTalents.NightPassiveVisionBonus, sim.GetUnitVision(hei).Radius, 1e-2f);
            Assert.AreEqual(0f, combo.SandboxRemaining, 1e-3f);
            Assert.Greater(combo.CooldownRemaining, 495f);

            // 2) With 4 lightning stacks (<50% HP + isolated + unseen outside 900 u enemy blackout sight + night), Red 1 R casts globally!
            hei.Position = new Vector2(-1100f, 0f);
            enemy.Position = new Vector2(600f, 0f);
            enemy.Health = enemy.MaxHealth * 0.40f;
            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);
            Assert.AreEqual(4, r.EvaluateLightningConditions(sim, hei, enemy, out _));
            Assert.AreEqual(0f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f, "4+ lightning stacks must remove targeted R cast range limit");

            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            Assert.AreSame(r, hei.Casting, "4-stack targeted R must begin casting immediately from 1700 u away without walking in");
            Run(sim, 0.85);
            Assert.IsTrue(r.ShadowActive, "4-stack targeted R must enter enemy shadow after 0.8 s cast");
            Assert.IsTrue(sim.Apply(hei, Order.Cast(rIdx, Vector2.Zero)));
            Run(sim, 1.50);
            Assert.IsFalse(r.Vanished);
            Assert.Less(enemy.Health, hpBefore);

            // 3) Solo blackout persists past 30 s until round reset.
            Run(sim, 31.0);
            Assert.IsTrue(combo.Active, "G Combo blackout must stay active until the end of the round even in solo mode");
            combo.OnRoundReset(sim, hei);
            Assert.IsFalse(combo.Active);
        }

        [Test]
        public void HeiQElectrifiedProp_DoesNotDoubleShockWithGCombo_AndFakeDeathCancelsActiveWeave()
        {
            var nav = CreateArenaGrid(addBuilding: false);
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(0f, 0f), 0f, 0f, 115f, 115f, 80f, 135f),
            });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.GiveHeroRelic(hei));
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.FakeDeath));

            // Activate G blackout (electrifies conductive Car #0) AND hit Car #0 with Q (adds per-prop electrification).
            var combo = HeiCombo.Of(hei);
            int gIdx = hei.Abilities.ToList().IndexOf(combo);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(gIdx, Vector2.Zero)));
            Run(sim, 0.45);
            Assert.IsTrue(combo.Active);

            // Reset enemy HP cleanly and electrify Car #0 directly via Q (after enabling prop mode); enemy standing in radius must only take ONE shock per ICD.
            Assert.IsTrue(sim.ToggleAbilityMode(hei, 0));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(0f, 0f))));
            Run(sim, 0.40);
            Assert.IsTrue(sim.IsPropElectrified(0), "Car must be per-prop electrified by Hei Q");

            enemy.Health = enemy.MaxHealth;
            Run(sim, 1.5); // wait out any prior shock ICD cleanly
            enemy.Health = enemy.MaxHealth;
            int shockCues = 0;
            bool checkedPropShockSnapshot = false;
            for (int t = 0; t < TestTime.Ticks(1.0); t++)
            {
                sim.Step();
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Tick == sim.Tick && ev.Kind == SimEventKind.PropShocked && ev.SecondaryId == enemy.Id)
                    {
                        shockCues++;
                        if (!checkedPropShockSnapshot)
                        {
                            checkedPropShockSnapshot = true;
                            var mirror = new Simulation(isAuthority: false, nav: nav);
                            var snap = Snapshot(sim);
                            Restore(mirror, snap);
                            CollectionAssert.AreEqual(snap, Snapshot(mirror));
                            Assert.IsTrue(mirror.Events.Any(me => me.Kind == SimEventKind.PropShocked && me.AbilityIndex == 0 && me.SecondaryId == enemy.Id),
                                "Snapshot round-trip must preserve SimEventKind.PropShocked without throwing Bad event");
                        }
                    }
                }
            }
            Assert.AreEqual(1, shockCues, "Q-electrified prop during G blackout must shock exactly once per ICD");
            Assert.IsTrue(checkedPropShockSnapshot, "Must verify PropShocked snapshot round-trip");

            // Fake Death intercepting enemy damage while Hei F weave is active must abort HeiF cleanly.
            var f = HeiF.Of(hei);
            int fIdx = hei.Abilities.ToList().IndexOf(f);
            var d = HeiD.Of(hei);
            int dIdx = hei.Abilities.ToList().IndexOf(d);
            hei.Position = new Vector2(-200f, 400f);
            enemy.Position = new Vector2(80f, 400f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(dIdx, Vector2.Zero)));
            Assert.IsTrue(d.IsArmed);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(fIdx, enemy.Position)));
            Run(sim, 0.35);
            Assert.IsTrue(f.Weaving, "Hei F should be mid-weave around the hit enemy");

            float dealt = sim.ApplyMagicalDamage(enemy, hei, 120f, isDirect: true);
            Assert.AreEqual(0f, dealt, "Armed Fake Death must absorb enemy hit");
            Assert.IsFalse(f.Weaving, "Fake Death escape must abort active Hei F weave so Hei is not yanked back");
        }

        [Test]
        public void Q_AutoTowInHeiW_AndMidAirQ_WhirlsAndThrowsBothEnemyAndProp()
        {
            var nav = CreateArenaGrid(props: new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(-460f, 0f), 0f, 0f, 115f, 115f, 80f, 135f),
            }, addBuilding: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(0f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(650f, -200f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);

            // 1) Tether enemy with Q, then fly with W -> enemy is automatically towed in air!
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, enemy.Position)));
            Run(sim, 0.45);
            Assert.IsTrue(q.HasActiveUnitTether, "Enemy must be tethered by Q");

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(360f, 240f), 240f)));
            Run(sim, 0.40);
            Assert.IsTrue(w.IsAirborne, "Hei must be airborne in HeiW");
            Assert.AreEqual(enemy.Id, w.TowTargetId, "Tethered enemy must automatically fly behind Hei in HeiW");
            Assert.IsTrue(q.Recast.AimOnHudClickFor(hei), "Q2 must aim toward clicked point when airborne in HeiW");
            Assert.AreEqual(HeiW.TowThrowImpactRadius, q.Recast.AreaHintFor(hei), 1e-2f, "Q2 in HeiW must expose landing AoE radius");

            // Cast Q mid-flight aimed at an exact ground target point across a low curb -> 0.54s full whirl, never cut short by landing!
            var throwTarget = hei.Position + new Vector2(-560f, -120f);
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, throwTarget)), "Mid-air Q cast must start spin-throw");
            Assert.IsTrue(w.TowSpinActive, "Mid-air Q must enter TowSpinActive whirl phase");
            Assert.IsTrue(w.IsAirborne, "Mid-air spin-throw must not cancel HeiW flight");
            Assert.AreEqual(HeiGrappleState.Gliding, w.State, "Starting spin-throw must cleanly release W wire into suspended mid-air Gliding");
            Assert.Less(Vector2.Distance(w.TowSpinAimPoint, throwTarget), 2f, "Throw target point must lock onto clicked ground coordinate");

            // Snapshot round-trip mid-spin preserves TowSpinActive cleanly!
            var mirror = new Simulation(isAuthority: false, nav: nav);
            var snap = Snapshot(sim);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(HeiW.Of(mirror.GetUnit(hei.Id)).TowSpinActive);

            // Spin must run the full 0.58s without early touchdown abort!
            Run(sim, 0.50);
            Assert.IsTrue(w.TowSpinActive, "0.58s whirl must not be cut short before full revolution completes");

            // Finish spin (0.58 s) -> release preserves full airborne height (ZERO instant drop to ground!) and round-trips through snapshots!
            Run(sim, 0.14);
            Assert.IsFalse(w.TowSpinActive, "Spin must finish and release throw");
            Assert.Less(enemy.Health, hpBefore, "Spin-throw must damage the flung enemy");
            Assert.AreEqual(enemy.Id, w.ThrownUnitId);
            Assert.Greater(sim.UnitHeight(enemy), 100f, "Released enemy must descend smoothly from airborne orbit height without snapping to 0m");
            var throwMirror = new Simulation(isAuthority: false, nav: nav);
            var throwSnap = Snapshot(sim);
            Restore(throwMirror, throwSnap);
            CollectionAssert.AreEqual(throwSnap, Snapshot(throwMirror));
            Assert.AreEqual(w.ThrownStartHeight, HeiW.Of(throwMirror.GetUnit(hei.Id)).ThrownStartHeight, 1e-4f);

            Run(sim, 0.65);
            Assert.Less(Vector2.Distance(enemy.Position, throwTarget), 35f,
                "Flung enemy must soar cleanly to the exact clicked ground target point without invisible snags");

            // 2) Tether Car #0 with Q, then fly with W -> Car is automatically lifted & towed in air, then spun & thrown onto enemy!
            Run(sim, 2.0);
            w.RefillCharges(hei);
            q.CooldownRemaining = 0f;
            hei.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(520f, -120f);
            enemy.Health = enemy.MaxHealth;

            Assert.IsTrue(sim.ToggleAbilityMode(hei, 0));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, new Vector2(-460f, 0f))));
            Run(sim, 0.40);
            Assert.IsTrue(q.HasActivePropTether, "Car #0 must be tethered by Q");
            Assert.AreEqual(0, q.TetheredPropId);

            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, new Vector2(360f, 240f), 240f)));
            Run(sim, 0.40);
            Assert.IsTrue(w.IsAirborne);
            Assert.AreEqual(0, w.TowPropId, "Tethered prop (Car #0) must automatically lift and fly behind Hei in HeiW");
            var carriedCar = sim.FindDynamicProp(0);
            Assert.IsNotNull(carriedCar);
            Assert.AreEqual(DynamicPropState.Airborne, carriedCar.State, "Towed prop must be Airborne while flying with Hei");
            Assert.Greater(carriedCar.CurrentHeight, 5f, "Towed prop must visibly lift above ground");

            // Cast Q mid-flight aimed at enemy -> 0.58s whirl -> flings Car #0 with VariantAirThrow straight onto clicked point!
            var carTarget = enemy.Position;
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, carTarget)), "Mid-air Q on towed prop must start spin-throw");
            Assert.IsTrue(w.TowSpinActive);
            Run(sim, 0.64);
            Assert.IsFalse(w.TowSpinActive);
            Assert.IsFalse(w.IsTowing);
            Assert.IsTrue(sim.Projectiles.Any(p => p.MapPropId == 0 && p.Variant == HeiQRecast.VariantAirThrow),
                "Released prop must launch as an air-throw projectile aimed straight at the clicked point");
            Run(sim, 0.55);
            Assert.Less(enemy.Health, enemy.MaxHealth, "Thrown electrified car must strike enemy at the clicked target");
            var landedCar = sim.FindDynamicProp(0);
            Assert.IsNotNull(landedCar);
            Assert.Less(Vector2.Distance(landedCar.Position, carTarget), 30f,
                "Air-thrown car must land cleanly right at the clicked target point instead of overshooting far away");
        }

        [Test]
        public void Q_MidAirSpinThrow_OnRealFuyukiNav_LandsExactlyOnCircleAcrossCanalAndBuildings()
        {
            var nav = TestData.FuyukiNav();
            var rng = new System.Random(123);
            int verified = 0;

            for (int attempt = 0; attempt < 1500 && verified < 25; attempt++)
            {
                float x = (float)(rng.NextDouble() * 4800 - 2400);
                float y = (float)(rng.NextDouble() * 4800 - 2400);
                var spot = new Vector2(x, y);
                if (!nav.IsWalkablePoint(x, y) || nav.ZoneId(x, y) != MapNavGrid.ZoneArena) continue;

                float angE = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                var ePos = spot + new Vector2((float)System.Math.Cos(angE), (float)System.Math.Sin(angE)) * 320f;
                if (!nav.IsWalkablePoint(ePos.X, ePos.Y) || !nav.TraceSegment(spot, ePos, out _)) continue;

                var sim = new Simulation(isAuthority: true, nav: nav);
                var hei = sim.Spawn(0, spot, 2000f, 330f, Loadouts.Hei);
                var enemy = sim.Spawn(1, ePos, 3000f, 300f, Loadouts.Proto);
                var q = HeiQ.Of(hei);
                var w = HeiW.Of(hei);

                if (!sim.Apply(hei, Order.Cast(0, enemy.Position))) continue;
                Run(sim, 0.45);
                if (!q.HasActiveUnitTether) continue;

                float angW = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                var wAnchor = spot + new Vector2((float)System.Math.Cos(angW), (float)System.Math.Sin(angW)) * 450f;
                if (!sim.Apply(hei, Order.CastVector(1, wAnchor, 420f))) continue;
                Run(sim, 0.40);
                if (!w.IsAirborne || w.TowTargetId != enemy.Id) continue;

                float angT = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                float distT = 120f + (float)(rng.NextDouble() * 980.0);
                var clickPt = hei.Position + new Vector2((float)System.Math.Cos(angT), (float)System.Math.Sin(angT)) * distT;

                Assert.IsTrue(sim.Apply(hei, Order.Cast(0, clickPt)));
                Assert.IsTrue(w.TowSpinActive);
                var spinCircle = w.TowSpinAimPoint;

                int spinTicks = 0;
                while (w.TowSpinActive && spinTicks < 60) { sim.Step(); spinTicks++; }
                Assert.GreaterOrEqual(spinTicks, 30, "Spin must always complete full 0.54s revolution on real Fuyuki nav");
                Assert.AreEqual(enemy.Id, w.ThrownUnitId);
                Assert.Greater(sim.UnitHeight(enemy), 50f, "Released enemy must stay airborne (no instant vertical drop)");
                Assert.Less(Vector2.Distance(spinCircle, w.ThrownExpectedEnd), 5f,
                    "Landing reticle during spin must match exact release destination");

                Run(sim, 0.85);
                // If Hei's own glide landed directly on spinCircle, unit-unit body collision separates them by 1 diameter (~49 u).
                float tol = Vector2.Distance(hei.Position, spinCircle) < 60f ? 55f : 15f;
                Assert.Less(Vector2.Distance(enemy.Position, spinCircle), tol,
                    $"Enemy must land dead-center inside the ground circle even across Fuyuki canal/buildings (attempt {attempt})");
                verified++;
            }

            Assert.AreEqual(25, verified, "Must verify 25 diverse throws across real Fuyuki streets, canal, and buildings");
        }

        [Test]
        public void Q_MidAirSpinThrow_Prop_PreservesReleaseHeightAcrossSnapshotAndLandsOnCircle()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(isAuthority: true, nav: nav);

            // Pick a real pullable street prop (Cone / TrashBin / Crate / Tire) on Fuyuki with walkable street beside it.
            MapPropDef chosen = default;
            Vector2 heiSpot = default;
            bool found = false;
            for (int i = 0; i < nav.PropCount; i++)
            {
                var p = nav.Props[i];
                if (p.Kind != MapPropKind.Cone && p.Kind != MapPropKind.TrashBin) continue;
                var cand = p.Position + new Vector2(220f, 0f);
                if (!nav.IsWalkablePoint(cand.X, cand.Y) || nav.ZoneId(cand.X, cand.Y) != MapNavGrid.ZoneArena) continue;
                if (!nav.TraceSegment(cand, p.Position, out _)) continue;
                chosen = p;
                heiSpot = cand;
                found = true;
                break;
            }
            Assert.IsTrue(found, "Fuyuki nav must have a reachable pullable Cone/TrashBin");

            var hei = sim.Spawn(0, heiSpot, 2000f, 330f, Loadouts.Hei);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);

            Assert.IsTrue(sim.ToggleAbilityMode(hei, 0));
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, chosen.Position)));
            Run(sim, 0.45);
            Assert.IsTrue(q.HasActivePropTether, "Q must tether the street prop");
            int propId = q.TetheredPropId;

            // Grapple high into the air so TowZ exceeds the old 380 u (3.8 m) cap!
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, heiSpot + new Vector2(460f, 180f), 620f)));
            Run(sim, 0.42);
            Assert.IsTrue(w.IsAirborne && w.TowPropId == propId, "W must lift and tow the tethered prop");

            var clickPt = hei.Position + new Vector2(-580f, 260f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, clickPt)));
            Assert.IsTrue(w.TowSpinActive);
            var spinCircle = w.TowSpinAimPoint;

            float lastCarriedHeight = 0f;
            int spinTicks = 0;
            while (w.TowSpinActive && spinTicks < 60)
            {
                var carried = sim.FindDynamicProp(propId);
                if (carried != null && carried.State == DynamicPropState.Airborne)
                    lastCarriedHeight = carried.CurrentHeight;
                sim.Step();
                spinTicks++;
            }

            Assert.GreaterOrEqual(spinTicks, 30, "Prop spin must complete full 0.54 s whirl");
            Assert.Greater(lastCarriedHeight, 380f, "Prop must climb high enough (> 3.8 m) to guard against old altitude clamp");

            var inFlight = sim.FindDynamicProp(propId);
            Assert.IsNotNull(inFlight);
            Assert.AreEqual(DynamicPropState.InFlight, inFlight.State);
            Assert.That(inFlight.PeakHeight, Is.EqualTo(lastCarriedHeight).Within(45f),
                "Launch PeakHeight must match final carried altitude with zero vertical teleport");

            // Snapshot round-trip MUST preserve InFlight PeakHeight so client/Host View never teleports to 2.10 m!
            byte[] snap = Snapshot(sim);
            var clientSim = new Simulation(isAuthority: false, nav: nav);
            Restore(clientSim, snap);
            var clientProp = clientSim.FindDynamicProp(propId);
            Assert.IsNotNull(clientProp);
            Assert.AreEqual(DynamicPropState.InFlight, clientProp.State);
            Assert.That(clientProp.PeakHeight, Is.EqualTo(inFlight.PeakHeight).Within(1e-3f),
                "InFlight PeakHeight must survive snapshot serialization identically");

            Run(sim, 0.90);
            var landed = sim.FindDynamicProp(propId);
            Assert.IsNotNull(landed);
            Assert.AreEqual(DynamicPropState.Resting, landed.State);
            Assert.Less(Vector2.Distance(landed.Position, spinCircle), 15f,
                "Thrown prop must land dead-center inside the ground circle");
        }

        [Test]
        public void W_LowPropAnchor_PullsHorizontallyWithoutTakeoff_WhileHighAnchorFlies()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(isAuthority: true, nav: nav);

            MapPropDef lowProp = default;
            Vector2 heiSpot = default;
            bool found = false;
            for (int i = 0; i < nav.PropCount; i++)
            {
                var p = nav.Props[i];
                if (p.Kind != MapPropKind.Hydrant && p.Kind != MapPropKind.Cone) continue;
                var cand = p.Position + new Vector2(520f, 0f);
                if (!nav.IsWalkablePoint(cand.X, cand.Y) || nav.ZoneId(cand.X, cand.Y) != MapNavGrid.ZoneArena) continue;
                if (!nav.TraceSegment(cand, p.Position, out _)) continue;
                lowProp = p;
                heiSpot = cand;
                found = true;
                break;
            }
            Assert.IsTrue(found, "Fuyuki nav must have a clear Hydrant/Cone line for low-anchor W test");

            var hei = sim.Spawn(0, heiSpot, 2000f, 330f, Loadouts.Hei);
            var w = HeiW.Of(hei);
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, lowProp.Position, lowProp.GroundZ + lowProp.Height)));

            float maxLowHeight = 0f;
            bool sawGroundPull = false;
            bool sawGlide = false;
            bool snapMatched = false;
            for (int t = 0; t < TestTime.Ticks(1.10); t++)
            {
                sim.Step();
                maxLowHeight = System.MathF.Max(maxLowHeight, sim.UnitHeight(hei));
                if (w.IsGroundPulling)
                {
                    sawGroundPull = true;
                    if (!snapMatched)
                    {
                        var mirror = new Simulation(isAuthority: false, nav: nav);
                        Restore(mirror, Snapshot(sim));
                        Assert.IsTrue(HeiW.Of(mirror.GetUnit(hei.Id)).IsGroundPulling);
                        snapMatched = true;
                    }
                }
                if (w.State == HeiGrappleState.Gliding) sawGlide = true;
            }

            Assert.IsTrue(sawGroundPull, "Grappling a low hydrant/cone must pull horizontally along the ground");
            Assert.IsFalse(sawGlide, "Low-anchor W pull must slide cleanly on ground and never vault into Gliding");
            Assert.LessOrEqual(maxLowHeight, 1f, "Hei must never lift off the ground when grappling a low object");
            Assert.Greater(Vector2.Distance(hei.Position, heiSpot), 220f, "Low-anchor W must still pull Hei forward quickly");

            // High anchor (rooftop / tall lamp >= 380 u) still lifts Hei into full 3D aerial flight.
            sim.Wtf = true;
            var startPos = hei.Position;
            Assert.IsTrue(sim.Apply(hei, Order.CastVector(1, startPos + new Vector2(460f, 180f), nav.GroundHeight(startPos.X, startPos.Y) + 620f)));
            float maxHighHeight = 0f;
            for (int t = 0; t < TestTime.Ticks(0.90); t++)
            {
                sim.Step();
                maxHighHeight = System.MathF.Max(maxHighHeight, sim.UnitHeight(hei));
            }
            Assert.Greater(maxHighHeight, 200f, "High anchor W must still launch Hei cleanly into aerial flight");
        }

        [Test]
        public void Q2_GroundPullAndSpinThrow_ReelsInSpinsAndThrowsEnemyToTargetPoint_WithSnapshot()
        {
            var nav = CreateArenaGrid(addBuilding: true);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var hei = sim.Spawn(0, new Vector2(-100f, 0f), 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 300f, Loadouts.Proto);
            var q = HeiQ.Of(hei);
            var w = HeiW.Of(hei);

            Assert.IsTrue(q.Recast.AimOnHudClick, "Q2 must be ground-targeted on ground just like in W");
            Assert.AreEqual(HeiW.TowThrowImpactRadius, q.Recast.AreaHintFor(hei), 1e-2f);

            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, enemy.Position)));
            Run(sim, 0.45);
            Assert.IsTrue(q.HasActiveUnitTether);

            var aimTarget = new Vector2(-780f, 240f);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(0, aimTarget)));
            bool sawReel = false, sawWhirl = false, snapChecked = false, sawStunDuringWhirl = false;
            float maxHeiHeight = 0f;
            for (int t = 0; t < TestTime.Ticks(1.35); t++)
            {
                sim.Step();
                maxHeiHeight = System.MathF.Max(maxHeiHeight, sim.UnitHeight(hei));
                if (w.IsGroundSpinning && w.TowSpinReelActive)
                {
                    sawReel = true;
                    Assert.IsTrue(enemy.IsStunned, "Victim must remain stunned during Q2 reel-in");
                }
                if (w.IsGroundSpinning && w.TowSpinActive && !w.TowSpinReelActive)
                {
                    sawWhirl = true;
                    if (enemy.IsStunned) sawStunDuringWhirl = true;
                    if (!snapChecked)
                    {
                        var mirror = new Simulation(isAuthority: false, nav: nav);
                        var bytes = Snapshot(sim);
                        Restore(mirror, bytes);
                        CollectionAssert.AreEqual(bytes, Snapshot(mirror));
                        var mw = HeiW.Of(mirror.GetUnit(hei.Id));
                        Assert.IsTrue(mw.IsGroundSpinning && mw.TowSpinActive && mw.TowSpinFromGround);
                        Assert.IsTrue(mirror.GetUnit(enemy.Id).IsStunned, "Spin stun must round-trip in snapshots");
                        snapChecked = true;
                    }
                }
            }

            Assert.IsTrue(sawReel, "Distant enemy on ground Q2 must go through visible reel-in phase");
            Assert.IsTrue(sawWhirl, "Ground Q2 must transition seamlessly into 360-deg spin-throw");
            Assert.IsTrue(sawStunDuringWhirl, "Victim must have real IsStunned throughout the Q2 whirl");
            Assert.LessOrEqual(maxHeiHeight, 1f, "Hei must stay grounded during ground Q2 pull+spin");
            Assert.Less(Vector2.Distance(enemy.Position, aimTarget), 15f,
                "Ground Q2 must fling the enemy dead-center into the clicked circle");
        }

        [Test]
        public void Combo_NotCancelledByEnemyCombosOrSupportTeleport_EndsOnRoundResetAndLoadoutSwap()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-900f, 0f), new Vector2(900f, 0f), new Vector2(0f, 0f),
                startRoundImmediately: false, buyTime: 1.0f);

            var hei = sim.Spawn(0, new Vector2(-100f, 0f), 8000f, 330f, Loadouts.Hei);
            var li = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 320f, Loadouts.LiShuwen);
            sim.StartRound();
            Assert.IsTrue(sim.GiveHeroRelic(hei));
            Assert.IsTrue(sim.GiveHeroRelic(li));

            var heiCombo = HeiCombo.Of(hei);
            int heiComboIdx = hei.Abilities.ToList().IndexOf(heiCombo);
            Assert.IsTrue(sim.Apply(hei, Order.Cast(heiComboIdx, Vector2.Zero)));
            Run(sim, 1.15); // activates in Buy Phase and exits Buy Phase
            Assert.IsTrue(heiCombo.Active);
            Assert.IsTrue(sim.IsNightForced);
            Assert.IsNotNull(HeiBlackoutModifier.Of(li));

            // 1. Direct ForceEndHeroCombos (used by enemy combos) must NOT end Hei's Blackout.
            sim.ForceEndHeroCombos(hei);
            Assert.IsTrue(heiCombo.Active, "HeiCombo Blackout must not be cancelled by ForceEndHeroCombos");
            Assert.IsTrue(sim.IsNightForced);
            Assert.IsNotNull(HeiBlackoutModifier.Of(li));

            // 2. Real enemy combo hold (Li Shuwen G grabbing Hei) must NOT extinguish Hei's Blackout.
            hei.Position = new Vector2(0f, 0f);
            li.Position = new Vector2(200f, 0f);
            var liCombo = li.FindAbility<LiShuwenCombo>();
            int liComboIdx = li.Abilities.ToList().IndexOf(liCombo);
            Assert.IsTrue(sim.Apply(li, Order.Cast(liComboIdx, hei.Position)));
            bool sawLiHold = false;
            for (int t = 0; t < TestTime.Ticks(1.50); t++)
            {
                sim.Step();
                if (liCombo.Active && liCombo.VictimId == hei.Id) sawLiHold = true;
            }
            Assert.IsTrue(sawLiHold, "Li Shuwen G combo should actually catch Hei in this test");
            Assert.IsTrue(heiCombo.Active, "Enemy G combo catching Hei must never cancel Hei's Blackout");
            Assert.IsTrue(sim.IsNightForced);
            Assert.IsNotNull(HeiBlackoutModifier.Of(li));

            // 3. Master support teleport (CancelHeroActiveState -> CancelActive) must NOT extinguish Hei's Blackout.
            sim.InterruptHeroForSupportTeleport(hei);
            Assert.IsTrue(heiCombo.Active, "Master support teleport must not extinguish Hei's Blackout");
            Assert.IsNotNull(HeiBlackoutModifier.Of(li));

            // 4. Round end still cleanly deactivates Hei's Blackout.
            sim.EndRound(winner: 0);
            sim.Step();
            Assert.IsFalse(heiCombo.Active, "HeiCombo Blackout must end on round reset");
            Assert.IsFalse(sim.IsNightForced);
            Assert.IsNull(HeiBlackoutModifier.Of(li));

            // 5. Loadout swap still cleanly removes Blackout effects and enemy modifier.
            var sandbox = new Simulation(isAuthority: true, nav: nav);
            var sbHei = sandbox.Spawn(0, Vector2.Zero, 3000f, 330f, Loadouts.Hei);
            var sbFoe = sandbox.Spawn(1, new Vector2(300f, 0f), 3000f, 300f, Loadouts.Proto);
            var sbCombo = HeiCombo.Of(sbHei);
            Assert.IsTrue(sandbox.Apply(sbHei, Order.Cast(sbHei.Abilities.ToList().IndexOf(sbCombo), Vector2.Zero)));
            Run(sandbox, sbCombo.CastTime + 0.05);
            Assert.IsTrue(sandbox.IsNightForced);
            Assert.IsNotNull(HeiBlackoutModifier.Of(sbFoe));
            sandbox.SetHeroLoadout(sbHei, Loadouts.Ikki);
            Assert.IsFalse(sandbox.IsNightForced);
            Assert.IsNull(HeiBlackoutModifier.Of(sbFoe));
        }

        [Test]
        public void Red1_TargetedR_BreaksCastWhenEnemyMovesOutOfLeash_AndGlobal4StacksNeverBreaks()
        {
            var nav = CreateArenaGrid();
            var sim = new Simulation(isAuthority: true, nav: nav);
            sim.StartMatch(new Vector2(-1100f, 0f), new Vector2(1100f, 0f), new Vector2(0f, 0f),
                startRoundImmediately: true, buyTime: 0f);
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);
            var enemy = sim.Spawn(1, new Vector2(420f, 0f), 2000f, 330f, Loadouts.Proto);
            var enemyAlly = sim.Spawn(1, new Vector2(520f, 0f), 2000f, 330f, Loadouts.Proto);
            enemy.Health = 900f; // 1 lightning (<50% HP; ally nearby, seen, day, never targeted) -> range 500, leash 850

            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            var r = HeiR.Of(hei);
            int rIdx = hei.Abilities.ToList().IndexOf(r);

            Assert.AreEqual(1, r.EvaluateLightningConditions(sim, hei, enemy, out _));
            Assert.AreEqual(500f, r.UnitCastRangeFor(sim, hei, enemy), 1e-3f);
            Assert.AreEqual(850f, r.CastLeashRangeForStacks(1), 1e-3f);

            // Start targeted R cast at 420 u.
            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            Run(sim, 0.20);
            Assert.AreSame(r, hei.Casting);

            // Enemy moves to 780 u (still <= 850 u leash): cast continues.
            enemy.Position = new Vector2(780f, 0f);
            Run(sim, 0.15);
            Assert.AreSame(r, hei.Casting, "Targeted R cast must continue while enemy stays within leash");

            // Enemy escapes to 920 u (> 850 u leash): cast must abort cleanly without starting cooldown.
            enemy.Position = new Vector2(920f, 0f);
            sim.Step();
            Assert.IsNull(hei.Casting, "Targeted R cast must break when enemy moves past leash range");
            Assert.IsFalse(r.Vanished);
            Assert.AreEqual(0f, r.CooldownRemaining, 1e-4f, "Broken R cast must not consume cooldown");

            // At 4 lightnings (global), moving far away during cast must NOT break the cast.
            hei.ClearPendingCast();
            hei.MoveTarget = null;
            hei.Position = Vector2.Zero;
            enemy.Position = new Vector2(1400f, 0f);
            enemyAlly.Position = new Vector2(-1400f, -1400f); // Cond 2: isolated
            sim.Rounds.RoundNumber = 2; // Cond 4: night (plus Cond 1 low HP + Cond 3 unseen via invis = 4 stacks)
            sim.ApplyModifier<InvisibleModifier>(hei, hei, 5.0f);
            Assert.GreaterOrEqual(r.EvaluateLightningConditions(sim, hei, enemy, out _), 4);
            Assert.AreEqual(0f, r.CastLeashRangeForStacks(4), 1e-3f);

            Assert.IsTrue(sim.Apply(hei, Order.CastOn(rIdx, enemy.Id, enemy.Position)));
            Run(sim, 0.25);
            Assert.AreSame(r, hei.Casting);
            enemy.Position = new Vector2(2200f, 0f);
            Run(sim, 0.65);
            Assert.IsTrue(r.ShadowActive, "4-lightning global R must complete even when enemy moves far away");
        }
    }
}
