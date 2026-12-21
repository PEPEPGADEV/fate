using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class TohnoSchizophreniaTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnTohno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 340f, Loadouts.TohnoShiki);

        static void StepSeconds(Simulation sim, float seconds) => SimTest.StepSeconds(sim, seconds);

        static void SetNanayaStacks(Unit shiki, int stacks)
        {
            var d = TohnoShikiD.Of(shiki);
            d.TohnoStacks = stacks;
            d.NanayaBaseStacks = stacks;
        }

        [Test]
        public void Below50Stacks_NeverTriggersSchizophrenia()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 49);

            StepSeconds(sim, 25f);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Schizophrenia must stay dormant below 50 Nanaya stacks.");
        }

        [Test]
        public void At50Stacks_NeverAutoProcsWhenDisabled_AndTriggersWhenEnabledOrSandbox()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            // Default live gameplay: Schizophrenia route is disabled and must NEVER auto-proc.
            Assert.IsFalse(d.Schizophrenia.AutoTriggersEnabled);
            StepSeconds(sim, 25f);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Schizophrenia must never auto-proc while AutoTriggersEnabled is false.");

            // When explicitly enabled, it triggers naturally and turns off permanently on evolution.
            d.Schizophrenia.AutoTriggersEnabled = true;
            bool triggered = false;
            for (int i = 0; i < 40 && !triggered; i++)
            {
                StepSeconds(sim, 0.25f);
                if (d.Schizophrenia.IsActive) triggered = true;
            }
            Assert.IsTrue(triggered, "Schizophrenia should trigger when AutoTriggersEnabled is true and >= 50 Nanaya stacks.");

            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Evolution must immediately disable active Schizophrenia.");

            StepSeconds(sim, 25f);
            Assert.IsFalse(d.Schizophrenia.IsActive, "Schizophrenia must stay permanently disabled after evolution.");
        }

        [Test]
        public void Chairs_ProximityAdds1StackPerSecAndEndsAfter10Stacks()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            // Spawn a temporary prop right next to Tohno so proximity triggers even without fuyuki.nav loaded.
            sim.SpawnAirborneProp(shiki, MapPropKind.Bench, new Vector2(80f, 0f), 0f, 0.05f, 0f, 0);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 55);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Chairs, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.IsTrue(st.ReplacePropsWithChairs);

            StepSeconds(sim, 3.2f);
            Assert.AreEqual(58, d.NanayaStacks(shiki), "Standing next to a chair-prop should grant +1 Nanaya stack per second.");
            Assert.AreEqual(TohnoSchizoKind.Chairs, d.Schizophrenia.ActiveKind);

            StepSeconds(sim, 7.5f);
            Assert.AreEqual(65, d.NanayaStacks(shiki), "Chairs vision should grant exactly 10 stacks total.");
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "Objects must revert back after 10 stacks.");
        }

        [Test]
        public void Chairs_ProximityToBuildingChairAddsStacksEvenWithoutProps()
        {
            var nav = TestData.FuyukiNav();
            Assert.Greater(nav.Buildings.Length, 0, "Fuyuki nav must contain buildings.");
            // Pick a walkable exit point right next to a Fuyuki building wall that is far from all street props.
            Vector2 nearBuildingOnly = default;
            bool found = false;
            for (int bi = 0; bi < nav.Buildings.Length && !found; bi++)
            {
                var b = nav.Buildings[bi];
                if (b.Zone != MapNavGrid.ZoneArena || b.ExitPoints == null) continue;
                for (int ei = 0; ei < b.ExitPoints.Length; ei++)
                {
                    var pt = b.ExitPoints[ei];
                    if (b.DistanceToEdgeSq(pt, nav.Cell * 0.5f, out _) > 180f * 180f) continue;
                    bool nearProp = false;
                    for (int pi = 0; pi < nav.PropCount; pi++)
                    {
                        var pr = nav.Props[pi];
                        if (Vector2.DistanceSquared(pt, pr.Position) <= 450f * 450f) { nearProp = true; break; }
                    }
                    if (!nearProp) { nearBuildingOnly = pt; found = true; break; }
                }
            }
            Assert.IsTrue(found, "Expected a walkable Fuyuki building wall spot isolated from street props.");

            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, nearBuildingOnly);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 55);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Chairs, forceSandbox: true));
            StepSeconds(sim, 2.2f);
            Assert.AreEqual(57, d.NanayaStacks(shiki), "Standing next to a building-sized chair should add +1 Nanaya stack/sec.");
        }

        [Test]
        public void PhantomNanaya_QteSuccessSubtracts3_WrongKeyAndTimeoutDealDamageAndStun()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            // Success path: even while recently damaged in combat!
            shiki.LastDamagedTick = sim.Tick;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);

            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var qteSt));
            Assert.IsTrue(qteSt.CameraFocusActive, "Phantom Nanaya ambush must engage dramatic camera focus.");
            Assert.IsTrue(qteSt.FieldQteBlocksSkillKeys, "Phantom Nanaya QTE must intercept combat keys.");
            Assert.Greater(qteSt.DeathLinesIntensity01, 0.5f);

            var expected = d.Schizophrenia.QteExpectedKey;
            Assert.IsTrue(expected == QteKey.Q || expected == QteKey.W || expected == QteKey.E
                || expected == QteKey.D || expected == QteKey.F || expected == QteKey.R || expected == QteKey.T,
                $"Expected combat key from Q/W/E/D/F/R/T, got {expected}.");

            float hpBeforeSuccess = shiki.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(expected)));
            Assert.AreEqual(57, d.NanayaStacks(shiki), "Passing Phantom Nanaya QTE should remove 3 Nanaya stacks.");
            Assert.AreEqual(hpBeforeSuccess, shiki.Health, 1e-3f, "Parrying Phantom Nanaya must deal zero damage.");
            Assert.IsFalse(shiki.IsStunned, "Parrying Phantom Nanaya must not stun Tohno.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            // Wrong combat key path: immediately fails, adds +3 stacks, deals PhantomFailDamage and stuns!
            StepSeconds(sim, 0.85f);
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + 0.15f);
            Assert.AreEqual(TohnoSchizoSubPhase.FieldQte, d.Schizophrenia.SubPhase);

            var wrongKey = d.Schizophrenia.QteExpectedKey == QteKey.Q ? QteKey.W : QteKey.Q;
            float hpBeforeWrong = shiki.Health;
            Assert.IsTrue(sim.Apply(shiki, Order.QteInput(wrongKey)));
            Assert.AreEqual(63, d.NanayaStacks(shiki), "Wrong combat key must fail Phantom Nanaya QTE and add 3 stacks.");
            Assert.AreEqual(hpBeforeWrong - d.Schizophrenia.PhantomFailDamage, shiki.Health, 1e-2f, "Wrong key must trigger Nanaya slash damage.");
            Assert.IsTrue(shiki.IsStunned, "Wrong key must apply Nanaya slash stun.");
            Assert.AreEqual(TohnoSchizoSubPhase.Aftermath, d.Schizophrenia.SubPhase);

            // Timeout path: also fails, adds +3 stacks, deals damage and stuns.
            StepSeconds(sim, 1.0f);
            Assert.IsFalse(shiki.IsStunned);
            SetNanayaStacks(shiki, 60);
            float hpBeforeTimeout = shiki.Health;
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.PhantomNanaya, ignoreAloneCheck: true));
            StepSeconds(sim, d.Schizophrenia.PhantomTelegraphDuration + d.Schizophrenia.PhantomQteWindow + 0.1f);
            Assert.AreEqual(63, d.NanayaStacks(shiki), "Timing out Phantom Nanaya QTE must add 3 Nanaya stacks.");
            Assert.AreEqual(hpBeforeTimeout - d.Schizophrenia.PhantomFailDamage, shiki.Health, 1e-2f, "Timeout must deal Nanaya slash damage.");
            Assert.IsTrue(shiki.IsStunned, "Timeout must apply Nanaya slash stun.");
            Assert.IsNotNull(enemy);
        }

        [Test]
        public void Heartbeat_StandingStillAloneCalmsAndRemovesStacks_CrowdedDoesNot()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.Heartbeat, forceSandbox: true));
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(0f, d.Schizophrenia.Accumulator, 1e-3f, "Standing near an ally must not calm Heartbeat.");
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.Greater(st.AudioMuffle01, 0.8f, "Audio should be heavily muffled while Heartbeat is active.");

            // Move ally far away so Tohno is isolated and standing still.
            ally.Position = new Vector2(1500f, 0f);
            StepSeconds(sim, d.Schizophrenia.HeartbeatCalmDuration + 0.25f);
            Assert.AreEqual(56, d.NanayaStacks(shiki), "Calming Heartbeat while isolated and still should remove 4 Nanaya stacks.");
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
        }

        [Test]
        public void FakeGank_IgnoreRewardsMinus3_CastingSkillBaitsForPlus4()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            sim.Spawn(1, new Vector2(1600f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            // Ignore path -> -3 stacks.
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.IsTrue(st.HasPhantomMinimap, "Fake Gank must publish a phantom enemy blip on minimap.");
            Assert.IsTrue(st.HasPhantomUnit, "Fake Gank must publish a phantom enemy overhead HP bar target.");
            Assert.GreaterOrEqual(st.PhantomMimicUnitId, 0, "Fake Gank must mimic a live enemy unit for its HP bar.");

            StepSeconds(sim, 4.5f);
            Assert.AreEqual(57, d.NanayaStacks(shiki), "Ignoring Fake Gank until dissolve should remove 3 stacks.");

            // Bait path -> cast Tohno Q while approaching -> +4 bait stacks - 1 Tohno cast penalty = 63.
            StepSeconds(sim, 1.0f);
            SetNanayaStacks(shiki, 60);
            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            StepSeconds(sim, 0.3f);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(0, new Vector2(300f, 0f))));
            Assert.IsTrue(d.Schizophrenia.FakeGankBaited, "Casting a skill during Fake Gank must register as baited.");
            Assert.AreEqual(63, d.NanayaStacks(shiki), "Getting baited by Fake Gank (+4) with a Tohno cast (-1) must net +3 Nanaya stacks.");

            // On Fuyuki nav: Fake Gank spawns on a walkable point (never inside buildings) and navigates without clipping into walls.
            var nav = TestData.FuyukiNav();
            var navSim = new Simulation(nav: nav);
            var streetPos = nav.NearestFree(new Vector2(-1450f, -150f), MapNavGrid.ZoneArena);
            var shikiNav = SpawnTohno(navSim, 0, streetPos);
            navSim.Spawn(1, nav.NearestFree(new Vector2(1800f, 0f), MapNavGrid.ZoneArena), 2000f, 340f, Loadouts.Ikki);
            var dNav = TohnoShikiD.Of(shikiNav);
            SetNanayaStacks(shikiNav, 60);
            Assert.IsTrue(dNav.Schizophrenia.TryStartVision(navSim, shikiNav, dNav, TohnoSchizoKind.FakeGank, forceSandbox: true));
            Assert.IsTrue(nav.IsWalkablePoint(dNav.Schizophrenia.AnchorPos.X, dNav.Schizophrenia.AnchorPos.Y),
                "Fake Gank spawn on Fuyuki must be walkable.");
            bool enteredTelegraph = false;
            for (int t = 0; t < 360 && dNav.Schizophrenia.ActiveKind == TohnoSchizoKind.FakeGank; t++)
            {
                navSim.Step();
                if (dNav.Schizophrenia.SubPhase == TohnoSchizoSubPhase.Active)
                    Assert.IsTrue(nav.IsWalkablePoint(dNav.Schizophrenia.AnchorPos.X, dNav.Schizophrenia.AnchorPos.Y),
                        "Fake Gank approach must stay on walkable nav terrain and never phase through buildings.");
                if (dNav.Schizophrenia.SubPhase == TohnoSchizoSubPhase.Telegraph)
                    enteredTelegraph = true;
            }
            Assert.IsTrue(enteredTelegraph, "Fake Gank on Fuyuki nav must reach clear line-of-sight engage telegraph.");
        }

        [Test]
        public void AllyParanoia_DisguisesAllyHostileAndRewardsSteppingAway()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(250f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.AllyParanoia, forceSandbox: true));
            Assert.IsTrue(((ILocalIllusionAbility)d).TryGetLocalIllusionState(shiki, out var st));
            Assert.AreEqual(ally.Id, st.HostileDisguiseUnitId);
            Assert.IsTrue(st.CursorPullActive, "Ally Paranoia must pull Tohno's cursor toward the disguised ally.");
            Assert.Greater(st.DeathLinesIntensity01, 0.5f, "Ally Paranoia must intensify screen Lines of Death.");
            Assert.IsTrue(st.HasDeathLinesTarget, "Ally Paranoia must anchor Lines of Death onto the disguised ally.");

            StepSeconds(sim, d.Schizophrenia.AllyParanoiaTickInterval + 0.1f);
            Assert.AreEqual(61, d.NanayaStacks(shiki), "Staying close to disguised ally should add +1 stack.");

            // Move away past safe radius and hold for calm duration.
            ally.Position = new Vector2(900f, 0f);
            StepSeconds(sim, d.Schizophrenia.AllyParanoiaCalmNeed + 0.2f);
            Assert.AreEqual(58, d.NanayaStacks(shiki), "Breaking distance from ally should dispel paranoia and remove 3 stacks.");
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind);
        }

        [Test]
        public void SnapshotRoundTrip_PreservesSchizophreniaStateExactly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, new Vector2(120f, -80f));
            sim.Spawn(1, new Vector2(1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 72);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeGank, forceSandbox: true));
            StepSeconds(sim, 0.35f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));

            Assert.AreEqual(d.Schizophrenia.ActiveKind, cd.Schizophrenia.ActiveKind);
            Assert.AreEqual(d.Schizophrenia.SubPhase, cd.Schizophrenia.SubPhase);
            Assert.AreEqual(d.Schizophrenia.TargetUnitId, cd.Schizophrenia.TargetUnitId);
            Assert.AreEqual(d.Schizophrenia.FakeGankInSight, cd.Schizophrenia.FakeGankInSight);
            Assert.AreEqual(d.Schizophrenia.FakeGankFacing.X, cd.Schizophrenia.FakeGankFacing.X, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.FakeGankFacing.Y, cd.Schizophrenia.FakeGankFacing.Y, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.Elapsed, cd.Schizophrenia.Elapsed, 1e-4f);
            Assert.AreEqual(d.Schizophrenia.Duration, cd.Schizophrenia.Duration, 1e-4f);
        }

        [Test]
        public void FakeSquashes_PrivateVisibility_RealDamageAndStunOnlyToTohno_AndSnapshotRoundTrip()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(-1800f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            // Silent Fog-of-War planting: does NOT hijack ActiveKind or flash crimson illusion state!
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "FoW fake squashes must plant silently without locking ActiveKind.");
            Assert.IsTrue(d.Schizophrenia.HasActiveFakeSquashes);

            var squashes = new System.Collections.Generic.List<Unit>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.PrivateTargetUnitId == shiki.Id && !SquashAbility.Of(u).IsBigBob)
                    squashes.Add(u);
            }
            Assert.AreEqual(d.Schizophrenia.FakeSquashCount, squashes.Count, "Expected FakeSquashCount private squashes.");

            // Strictly private & Mystic-Eyes-only visibility: hidden while glasses are ON, revealed ONLY to Tohno when Mystic Eyes open!
            var sq0 = squashes[0];
            Assert.IsFalse(sim.IsVisibleTo(sq0, shiki), "Fake squashes must stay hidden while Tohno wears glasses.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(sim.IsVisibleTo(sq0, shiki), "Tohno must see his own hallucination squashes when Mystic Eyes are open and in sight.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, ally), "Allies must never see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, enemy), "Enemies must never see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleTo(sq0, null), "Spectators must not see Tohno's hallucination squashes.");
            Assert.IsFalse(sim.IsVisibleToTeam(sq0, shiki.Team), "Hallucination squash must not be team-visible.");
            Assert.IsFalse(sim.IsVisibleToTeam(sq0, enemy.Team), "Hallucination squash must not be enemy-team-visible.");
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(sim.IsVisibleTo(sq0, shiki), "Putting glasses back on must immediately hide fake squashes again.");

            // Snapshot round-trip preserves HasActiveFakeSquashes & SquashAbility.PrivateTargetUnitId.
            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            var cSq0 = clone.GetUnit(sq0.Id);
            Assert.IsTrue(cd.Schizophrenia.HasActiveFakeSquashes);
            Assert.IsTrue(SquashAbility.Of(cSq0)?.IsPrivateHallucination == true);
            Assert.IsFalse(SquashAbility.Of(cSq0).IsInvisibleStalker);
            Assert.AreEqual(shiki.Id, SquashAbility.Of(cSq0).PrivateTargetUnitId);

            // Allies and enemies standing directly on the hallucination squash NEVER trigger it.
            ally.Position = sq0.Position;
            enemy.Position = sq0.Position;
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(SquashStage.Armed, SquashAbility.Of(sq0).Stage, "Non-Tohno heroes must not trigger fake squashes.");

            // Tohno walks onto sq0 with glasses ON (while ally and enemy are right beside him):
            // ONLY Tohno takes real Squash direct damage + pancake flatten stun, with zero sound/VFX events emitted!
            uint seenSqEv = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            shiki.Position = sq0.Position + new Vector2(25f, 0f);
            float shikiHpBefore = shiki.Health;
            float allyHpBefore = ally.Health;
            float enemyHpBefore = enemy.Health;
            int stacksBeforeHit = d.NanayaStacks(shiki);
            float squashCycle = ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration
                + ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.35f;
            int cycleTicks = (int)System.MathF.Ceiling(squashCycle * Simulation.TickRate);
            for (int t = 0; t < cycleTicks; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenSqEv && ev.UnitId == sq0.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Fake squash must emit zero sound/VFX events while glasses are ON (got secondaryId={ev.SecondaryId}).");
                }
            }

            float expectedDmg = ItemCatalog.SquashDirectDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(shikiHpBefore - expectedDmg, shiki.Health, 1.0f, "Fake squash direct hit must deal real Squash damage to Tohno.");
            Assert.IsNotNull(SquashFlattenedModifier.Of(shiki), "Direct hit must apply real SquashFlattenedModifier pancake stun to Tohno.");
            Assert.IsTrue(shiki.IsStunned, "Tohno must be stunned by the fake squash.");
            Assert.AreEqual(stacksBeforeHit + d.Schizophrenia.FakeSquashHitPenaltyStacks, d.NanayaStacks(shiki), "Getting hit by a fake squash adds penalty Nanaya stacks.");
            Assert.AreEqual(allyHpBefore, ally.Health, 1e-3f, "Allies must take zero damage from Tohno's fake squash.");
            Assert.IsFalse(ally.IsStunned, "Allies must not be stunned by Tohno's fake squash.");
            Assert.AreEqual(enemyHpBefore, enemy.Health, 1e-3f, "Enemies must take zero damage from Tohno's fake squash.");
            Assert.IsFalse(enemy.IsStunned, "Enemies must not be stunned by Tohno's fake squash.");

            // Wait out stun, heal Tohno, open Mystic Eyes, bait sq1 -> emits revealed sound/VFX events, dodge out of impact range -> 0 dmg, 0 stun, -dodge reward stacks.
            StepSeconds(sim, ItemCatalog.SquashDirectStunDuration + 0.25f);
            Assert.IsFalse(shiki.IsStunned);
            shiki.Health = shiki.MaxHealth;
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            var sq1 = squashes[1];
            uint seenBeforeSq1 = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            shiki.Position = sq1.Position + new Vector2(40f, 0f);
            bool sawRevealedSq1Event = false;
            for (int t = 0; t < 20; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBeforeSq1 && ev.UnitId == sq1.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                    {
                        SquashAbility.UnpackEventSecondary(ev.SecondaryId, out _, out int evPriv, out bool evBob, out bool evRev);
                        Assert.AreEqual(shiki.Id, evPriv);
                        Assert.IsFalse(evBob);
                        Assert.IsTrue(evRev, "Fake squash events while Mystic Eyes are open must carry stalkerRevealed=true.");
                        sawRevealedSq1Event = true;
                    }
                }
            }
            Assert.IsTrue(sawRevealedSq1Event, "Fake squash must emit sound/VFX events when triggered with Mystic Eyes open.");
            Assert.AreEqual(SquashStage.Looking, SquashAbility.Of(sq1).Stage, "Fake squash must lock onto Tohno.");
            shiki.Position = sq1.Position + new Vector2(ItemCatalog.SquashMaxJumpRange + ItemCatalog.SquashImpactRadius + 250f, 0f);
            int stacksBeforeDodge = d.NanayaStacks(shiki);
            StepSeconds(sim, squashCycle);
            Assert.AreEqual(shiki.MaxHealth, shiki.Health, 1e-3f, "Dodged fake squash must deal zero damage.");
            Assert.IsFalse(shiki.IsStunned, "Dodged fake squash must not stun.");
            Assert.AreEqual(stacksBeforeDodge - d.Schizophrenia.FakeSquashDodgeRewardStacks, d.NanayaStacks(shiki), "Dodging a triggered fake squash removes Nanaya stacks.");

            // Evolution immediately cleans up all remaining hallucination squashes.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id), "Evolving must clear all active hallucination squashes.");
        }

        [Test]
        public void FakeSquashes_OnFuyukiNav_SpawnsStrictlyInsideFogOfWar()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var startPos = nav.NearestFree(Vector2.Zero, MapNavGrid.ZoneArena);
            var shiki = SpawnTohno(sim, 0, startPos);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            int count = 0;
            Unit firstSq = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq == null || sq.PrivateTargetUnitId != shiki.Id || sq.IsBigBob) continue;
                count++;
                if (firstSq == null) firstSq = u;
                Assert.IsTrue(nav.IsWalkablePoint(u.Position.X, u.Position.Y), "FoW fake squash must spawn on walkable tile.");
                Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(u.Position.X, u.Position.Y), "FoW fake squash must spawn in Tohno's zone.");
                Assert.IsFalse(sim.HasSightFor(shiki, u.Position), "Fake squashes must NEVER pop into existence inside Tohno's current sight.");
                Assert.IsFalse(sim.IsVisibleTo(u, shiki), "Fake squashes must start hidden in Fog of War until Tohno stumbles upon them.");
            }
            Assert.GreaterOrEqual(count, 1, "Expected at least one FoW fake squash spawned on Fuyuki.");

            // Walking up to the hidden squash keeps it invisible while glasses are ON, and reveals it once Mystic Eyes open!
            Vector2 viewPos = firstSq.Position;
            for (int dir = 0; dir < 16; dir++)
            {
                float ang = dir * (System.MathF.PI * 2f / 16f);
                var cand = firstSq.Position + new Vector2(System.MathF.Cos(ang), System.MathF.Sin(ang)) * 180f;
                if (nav.IsWalkablePoint(cand.X, cand.Y) && nav.HasLineOfSight(cand, firstSq.Position))
                {
                    viewPos = cand;
                    break;
                }
            }
            shiki.Position = viewPos;
            Assert.IsFalse(sim.IsVisibleTo(firstSq, shiki), "FoW fake squash must remain hidden while glasses are ON.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(sim.IsVisibleTo(firstSq, shiki), "Opening Mystic Eyes near the FoW fake squash must reveal it to Tohno.");
        }

        [Test]
        public void InvisibleBigBob_TriggersEveryRoundAt75Stacks_StalksAndHitsOnlyTohno_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(-120f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);

            // With Schizophrenia disabled by default, Big Bob must never auto-spawn even at 75+ stacks.
            {
                var simOff = new Simulation();
                var shikiOff = SpawnTohno(simOff, 0, Vector2.Zero);
                var dOff = TohnoShikiD.Of(shikiOff);
                SetNanayaStacks(shikiOff, dOff.Schizophrenia.BigBobMinNanayaStacks);
                StepSeconds(simOff, dOff.Schizophrenia.BigBobSpawnDelay + 2.0f);
                Assert.IsFalse(simOff.HasActiveHallucinationSquash(shikiOff.Id, bigBobOnly: true), "Invisible Big Bob must stay dormant while AutoTriggersEnabled is false.");
            }

            // Below 75 stacks -> never spawns Invisible Big Bob even when enabled.
            // Keep unrelated random visions suppressed so this test exercises only Big Bob deterministically.
            d.Schizophrenia.AutoTriggersEnabled = true;
            d.Schizophrenia.NextTriggerCooldown = 200f;
            d.Schizophrenia.CombatPhantomCooldown = 200f;
            SetNanayaStacks(shiki, d.Schizophrenia.BigBobMinNanayaStacks - 1);
            StepSeconds(sim, d.Schizophrenia.BigBobSpawnDelay + 2.0f);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Invisible Big Bob must stay dormant below 75 stacks.");

            // Reach 75 stacks -> spawns once for this round after delay!
            SetNanayaStacks(shiki, d.Schizophrenia.BigBobMinNanayaStacks);
            StepSeconds(sim, d.Schizophrenia.BigBobSpawnDelay + 0.35f);
            Assert.IsTrue(d.Schizophrenia.BigBobSpawnedThisRound);
            Assert.IsTrue(d.Schizophrenia.HasActiveBigBob);
            Assert.AreEqual(1, sim.CountActiveHallucinationSquashes(shiki.Id, bigBobOnly: true), "Exactly one Invisible Big Bob should spawn per round.");

            Unit bob = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.IsInvisibleStalker == true)
                { bob = u; break; }
            }
            Assert.IsNotNull(bob);
            var bobAb = SquashAbility.Of(bob);
            Assert.AreEqual(shiki.Id, bobAb.PrivateTargetUnitId);
            Assert.IsTrue(bobAb.IsBigBob && bobAb.IsPrivateHallucination && bobAb.IsInvisibleStalker);
            // Glasses ON -> invisible (not even visible right beside Tohno) and emits zero sound/VFX ItemEffect events.
            var origBobPos = bob.Position;
            bob.Position = shiki.Position + new Vector2(180f, 0f);
            Assert.IsFalse(Simulation.RevealsInvisibleStalkers(shiki), "Invisible Big Bob must stay hidden while glasses are ON.");
            Assert.IsFalse(sim.IsVisibleTo(bob, shiki), "Invisible Big Bob must not be visible in Core/minimap/View while glasses are ON.");
            int fIndex = Loadouts.Slots(Loadouts.TohnoShiki)[4];
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(Simulation.RevealsInvisibleStalkers(shiki), "Opening Mystic Eyes must reveal Invisible Big Bob to Tohno.");
            Assert.IsTrue(sim.IsVisibleTo(bob, shiki), "Opening Mystic Eyes must make nearby Invisible Big Bob visible to Tohno.");
            Assert.IsFalse(sim.IsVisibleTo(bob, ally), "Allies must never see Tohno's Invisible Big Bob even with Mystic Eyes open.");
            Assert.IsFalse(sim.IsVisibleTo(bob, enemy), "Enemies must never see Tohno's Invisible Big Bob even with Mystic Eyes open.");
            // Verify packed event flags (privateTargetUnitId + isBigBob + stalkerRevealed) survive Int16 snapshot wire round-trip.
            int packedEv = SquashAbility.PackEventSecondary(3, shiki.Id, isBigBob: true, stalkerRevealed: true);
            SquashAbility.UnpackEventSecondary((short)packedEv, out int uKind, out int uPriv, out bool uBob, out bool uRev);
            Assert.AreEqual(3, uKind);
            Assert.AreEqual(shiki.Id, uPriv);
            Assert.IsTrue(uBob);
            Assert.IsTrue(uRev);
            TohnoShikiCombo.Of(shiki).PutGlassesOn(sim, shiki, startCooldown: false);
            Assert.IsFalse(Simulation.RevealsInvisibleStalkers(shiki), "Putting glasses back on must hide Invisible Big Bob again.");
            Assert.IsFalse(sim.IsVisibleTo(bob, shiki), "Putting glasses back on must immediately hide Invisible Big Bob again.");
            bob.Position = origBobPos;

            // Snapshot round-trip preserves BigBobSpawnedThisRound, HasActiveBigBob, and IsInvisibleStalker.
            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));
            Assert.IsTrue(cd.Schizophrenia.BigBobSpawnedThisRound);
            Assert.IsTrue(cd.Schizophrenia.HasActiveBigBob);
            Assert.IsTrue(SquashAbility.Of(clone.GetUnit(bob.Id))?.IsInvisibleStalker == true);

            // Big Bob hops toward Tohno silently while glasses are ON (zero ItemId.Squash audio/VFX events on any tick) and crushes ONLY Tohno!
            uint seenBobEv = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            float distBefore = Vector2.Distance(bob.Position, shiki.Position);
            int hopTicks = (int)System.MathF.Ceiling((DuelState.BigBobIntroFallDuration + DuelState.BigBobSlamHoldDuration
                + DuelState.BigBobHopRestDuration + DuelState.BigBobPreLaunchDuration
                + DuelState.BigBobRiseDuration + DuelState.BigBobFallDuration + 0.25f) * Simulation.TickRate);
            for (int t = 0; t < hopTicks; t++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBobEv && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Invisible Big Bob must emit zero sound/VFX events while glasses are ON (got secondaryId={ev.SecondaryId}).");
                }
            }
            float distAfter = Vector2.Distance(bob.Position, shiki.Position);
            Assert.Less(distAfter, distBefore, "Invisible Big Bob must hop closer toward Tohno.");

            // Place Tohno, ally, and enemy right next to Big Bob for its next slam (glasses still ON -> real damage & stun, still zero sound/VFX events).
            shiki.Position = bob.Position + new Vector2(40f, 0f);
            ally.Position = shiki.Position;
            enemy.Position = shiki.Position;
            float shikiHp = shiki.Health;
            float allyHp = ally.Health;
            float enemyHp = enemy.Health;
            for (int step = 0; step < 300 && shiki.Health >= shikiHp - 1f; step++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenBobEv && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                        Assert.Fail($"Non-lethal Big Bob slam with glasses ON must not emit Big Bob sound/VFX events (got secondaryId={ev.SecondaryId}).");
                }
            }

            float expectedBobDmg = DuelState.BigBobDirectDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(shikiHp - expectedBobDmg, shiki.Health, 1.0f, "Invisible Big Bob direct slam must deal real Big Bob damage to Tohno.");
            Assert.IsNotNull(SquashFlattenedModifier.Of(shiki), "Invisible Big Bob direct slam must flatten & stun Tohno.");
            Assert.AreEqual(allyHp, ally.Health, 1e-3f, "Allies must take zero damage from Tohno's Invisible Big Bob.");
            Assert.IsFalse(ally.IsStunned);
            Assert.AreEqual(enemyHp, enemy.Health, 1e-3f, "Enemies must take zero damage from Tohno's Invisible Big Bob.");
            Assert.IsFalse(enemy.IsStunned);

            // Now open Mystic Eyes and confirm Big Bob DOES emit revealed ItemId.Squash audio/VFX events that survive Int16 snapshot round-trip.
            shiki.Health = shiki.MaxHealth;
            shiki.modifiers.RemoveAll(m => m is SquashFlattenedModifier || m is StunModifier);
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(fIndex, Vector2.Zero)));
            StepSeconds(sim, TohnoShikiCombo.Of(shiki).CastTime + 0.10f);
            Assert.IsTrue(Simulation.RevealsInvisibleStalkers(shiki), "Mystic Eyes must be active before checking revealed Big Bob events.");
            uint seenEvBeforeEyesOpen = sim.Events.Count > 0 ? sim.Events[^1].Id : 0u;
            bool sawRevealedBobEvent = false;
            for (int step = 0; step < 300 && !sawRevealedBobEvent; step++)
            {
                sim.Step();
                for (int ei = 0; ei < sim.Events.Count; ei++)
                {
                    var ev = sim.Events[ei];
                    if (ev.Id > seenEvBeforeEyesOpen && ev.UnitId == bob.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.Squash)
                    {
                        var cloneWithEvents = SimTest.RoundTrip(sim);
                        bool matchedInClone = false;
                        for (int ci = 0; ci < cloneWithEvents.Events.Count; ci++)
                        {
                            var cev = cloneWithEvents.Events[ci];
                            if (cev.Id != ev.Id) continue;
                            SquashAbility.UnpackEventSecondary(cev.SecondaryId, out _, out int evPriv, out bool evBob, out bool evRev);
                            Assert.AreEqual(shiki.Id, evPriv);
                            Assert.IsTrue(evBob);
                            Assert.IsTrue(evRev, "Events emitted while Mystic Eyes are open must carry stalkerRevealed=true through snapshot round-trip.");
                            matchedInClone = true;
                        }
                        Assert.IsTrue(matchedInClone, "Revealed Big Bob event must survive snapshot round-trip.");
                        sawRevealedBobEvent = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(sawRevealedBobEvent, "Invisible Big Bob must emit sound/VFX events while Mystic Eyes are open.");

            // Next round (OnRoundReset): clears old Big Bob and spawns a fresh one again at 75+ stacks!
            shiki.Health = shiki.MaxHealth;
            d.OnRoundReset(sim, shiki);
            d.Schizophrenia.NextTriggerCooldown = 200f;
            d.Schizophrenia.CombatPhantomCooldown = 200f;
            Assert.IsFalse(d.Schizophrenia.BigBobSpawnedThisRound, "New round must reset BigBobSpawnedThisRound.");
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Round reset must clear previous round's Big Bob.");
            StepSeconds(sim, d.Schizophrenia.BigBobSpawnDelay + 0.35f);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "New round at 75+ stacks must spawn a fresh Invisible Big Bob.");

            // Evolution permanently stops Big Bob.
            d.CompleteEvolution(sim, shiki, TohnoEvolution.PureNanaya);
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Evolution must despawn Invisible Big Bob.");
        }

        [Test]
        public void FakeSquashes_OuterSplashStuns_AndRespectsReactionCharmAndComboProtection()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var d = TohnoShikiD.Of(shiki);
            SetNanayaStacks(shiki, 60);

            Assert.IsTrue(d.Schizophrenia.TryStartVision(sim, shiki, d, TohnoSchizoKind.FakeSquashes, forceSandbox: true));
            Unit sq0 = null, sq1 = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.Squash && SquashAbility.Of(u)?.PrivateTargetUnitId == shiki.Id && !SquashAbility.Of(u).IsBigBob)
                {
                    if (sq0 == null) sq0 = u;
                    else if (sq1 == null) { sq1 = u; break; }
                }
            }
            Assert.IsNotNull(sq0);
            Assert.IsNotNull(sq1);

            // Outer-ring splash: let sq0 lock & jump, then move Tohno into the outer splash ring (between DirectRadius and ImpactRadius).
            shiki.Position = sq0.Position + new Vector2(30f, 0f);
            StepSeconds(sim, ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration + 0.15f);
            Assert.AreEqual(SquashStage.Rising, SquashAbility.Of(sq0).Stage);
            float outerDist = (ItemCatalog.SquashDirectRadius + ItemCatalog.SquashImpactRadius) * 0.5f;
            shiki.Position = SquashAbility.Of(sq0).LandPosition + new Vector2(outerDist, 0f);
            float hpBeforeSplash = shiki.Health;
            StepSeconds(sim, ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.20f);

            float expectedSplash = ItemCatalog.SquashDamage * (1f - shiki.MagicResistance);
            Assert.AreEqual(hpBeforeSplash - expectedSplash, shiki.Health, 1.0f, "Outer splash must deal regular Squash splash damage.");
            Assert.IsTrue(shiki.IsStunned, "Outer splash must apply StunModifier to Tohno.");
            Assert.IsNull(SquashFlattenedModifier.Of(shiki), "Outer splash must apply normal stun, not pancake flatten.");

            // Wait out stun, then test interrupt-safety: Reaction Charm guards stun on fake squash slam.
            StepSeconds(sim, ItemCatalog.SquashStunDuration + 0.25f);
            Assert.IsFalse(shiki.IsStunned);
            shiki.Health = shiki.MaxHealth;
            shiki.Position = sq1.Position + new Vector2(20f, 0f);
            StepSeconds(sim, ItemCatalog.SquashLookDuration + ItemCatalog.SquashPreLaunchDuration + 0.10f);
            Assert.AreEqual(SquashStage.Rising, SquashAbility.Of(sq1).Stage);
            // Pop Kawarimi reaction charm before impact: ReactionCharmModifier.IsStunGuarded must block the squash stun!
            var charm = sim.ApplyModifier<ReactionCharmModifier>(shiki, shiki, ItemCatalog.ReactionCharmDuration);
            Assert.IsNotNull(charm);
            charm.CharmId = ItemId.Kawarimi;
            charm.DamageThreshold = ItemCatalog.ReactionCharmThreshold;
            StepSeconds(sim, ItemCatalog.SquashRiseDuration + ItemCatalog.SquashFallDuration + 0.20f);
            Assert.IsFalse(shiki.IsStunned, "Fake squash must respect ReactionCharmModifier stun guard.");
            Assert.IsNull(SquashFlattenedModifier.Of(shiki), "Reaction charm must prevent pancake flatten lock.");
        }

        [Test]
        public void SandboxExtraPresets_TriggersAllVisionsAndBigBobAndStopsCleanly()
        {
            var sim = new Simulation();
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            sim.Spawn(1, new Vector2(300f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var preset = (ISandboxPresetAbility)d;

            var buf = new SandboxPresetInfo[12];
            int count = preset.GetSandboxExtraPresets(shiki, buf);
            Assert.AreEqual(9, count, "Should expose 5 active visions, FoW Squashes, Invisible Big Bob, Stop, and Round 8 Void Trial.");

            for (int i = 0; i < 5; i++)
            {
                preset.ApplySandboxExtraPreset(sim, shiki, i);
                Assert.AreEqual((TohnoSchizoKind)(i + 1), d.Schizophrenia.ActiveKind, $"Extra preset {i} should start {(TohnoSchizoKind)(i + 1)}.");
            }

            preset.ApplySandboxExtraPreset(sim, shiki, 5);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, regularOnly: true), "Preset 5 must spawn private FoW squashes.");

            preset.ApplySandboxExtraPreset(sim, shiki, 6);
            Assert.IsTrue(sim.HasActiveHallucinationSquash(shiki.Id, bigBobOnly: true), "Preset 6 must spawn Invisible Big Bob.");
            Assert.GreaterOrEqual(d.NanayaStacks(shiki), d.Schizophrenia.BigBobMinNanayaStacks);

            preset.ApplySandboxExtraPreset(sim, shiki, 7);
            Assert.AreEqual(TohnoSchizoKind.None, d.Schizophrenia.ActiveKind, "Stop button must end Schizophrenia cleanly.");
            Assert.IsFalse(sim.HasActiveHallucinationSquash(shiki.Id), "Stop button must clear all fake squashes and Invisible Big Bob.");

            preset.ApplySandboxExtraPreset(sim, shiki, 8);
            Assert.IsTrue(d.VoidTrial.IsActive, "Extra preset 8 should enter Round 8 Void Trial.");
            preset.ApplySandboxExtraPreset(sim, shiki, 8);
            Assert.IsFalse(d.VoidTrial.IsActive, "Clicking preset 8 again should exit Void Trial cleanly.");
        }

        [Test]
        public void Round8VoidTrial_TriggersOnRound8_RequiresMysticEyesForTrail_AndEscapesToDuelLobby()
        {
            var nav = TestData.FuyukiNav();
            Assert.AreEqual(MapNavGrid.ZoneVoid, nav.ZoneId(MapNavGrid.VoidArenaCenter.X, MapNavGrid.VoidArenaCenter.Y),
                "Fuyuki nav must stamp procedural ZoneVoid.");

            var sim = new Simulation(nav: nav);
            sim.Rounds.Enabled = true;
            var shiki = SpawnTohno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 340f, Loadouts.Ikki);
            var d = TohnoShikiD.Of(shiki);
            var combo = TohnoShikiCombo.Of(shiki);
            var vt = (IVoidTrialAbility)d;

            sim.StartDuelEventRound(showBriefing: false);

            Assert.IsFalse(d.VoidTrial.IsActive, "Round 8 Void Trial must stay disabled in live matches until Satsujinki.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, nav.ZoneId(shiki.Position.X, shiki.Position.Y), "Tohno must enter Duel Lobby 0 directly on Round 8.");

            // Sandbox preset / manual trigger still exercises the full Void Trial loop and returns cleanly to Duel Lobby 0.
            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true), "Sandbox trigger must enter the Void Trial.");
            Assert.IsTrue(d.VoidTrial.IsActive);
            Assert.AreEqual(MapNavGrid.ZoneVoid, nav.ZoneId(shiki.Position.X, shiki.Position.Y), "Tohno must be transported into ZoneVoid.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby1, nav.ZoneId(enemy.Position.X, enemy.Position.Y), "Enemy hero should still be in Duel Lobby 1.");
            Assert.IsTrue(shiki.IsHiddenFromMap, "Tohno must be isolated/hidden from outside units during Void Trial.");

            // Trail is hidden before Mystic Eyes are turned on.
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var stOff));
            Assert.IsFalse(stOff.RevealTrail, "Footprints must stay hidden while glasses are ON.");

            // Combat Q must be blocked inside Void, while Mystic Eyes (D in TrueTohno after Round 6 auto-evolution, F if unevolved) must work even during Duel pre-fight!
            int eyesIndex = Loadouts.Slots(Loadouts.TohnoShiki)[stOff.ToggleSlotIndex];
            Assert.IsFalse(sim.Apply(shiki, Order.Cast(0, shiki.Position + new Vector2(200f, 0f))), "Combat Q must be blocked in Void Trial.");
            Assert.IsTrue(sim.Apply(shiki, Order.Cast(eyesIndex, Vector2.Zero)), "Mystic Eyes toggle must work inside Round 8 Void Trial.");
            StepSeconds(sim, combo.CastTime + 0.1f);
            Assert.IsTrue(TohnoShikiCombo.IsActive(shiki), "Mystic Eyes must activate after cast.");
            Assert.IsTrue(vt.TryGetVoidTrialState(shiki, out var stOn));
            Assert.IsTrue(stOn.RevealTrail, "Footprints and Exit must become visible once Mystic Eyes are active.");

            // Permanent vision radius must NOT erode while searching the Round 8 Void.
            float permBefore = combo.PermanentVisionRadius;
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(permBefore, combo.PermanentVisionRadius, 1e-3f, "Mystic Eyes must not erode permanent vision inside Round 8 Void.");

            // Walk to the Exit -> triggers Escaped transition and returns cleanly to Duel Lobby 0.
            shiki.Position = d.VoidTrial.ExitPosition;
            StepSeconds(sim, 0.1f);
            Assert.AreEqual(TohnoVoidTrialPhase.Escaped, d.VoidTrial.Phase);

            StepSeconds(sim, TohnoVoidTrial.FinishFadeDuration + 0.1f);
            Assert.IsFalse(d.VoidTrial.IsActive, "Void Trial must end cleanly after escape transition.");
            Assert.AreEqual(MapNavGrid.ZoneDuelLobby0, nav.ZoneId(shiki.Position.X, shiki.Position.Y),
                "Escaping Round 8 Void while Duel is active should return Tohno to Duel Lobby 0.");
            Assert.IsFalse(TohnoShikiCombo.IsActive(shiki), "Glasses should be back on without penalty upon exiting Void.");
            Assert.AreEqual(0f, combo.CooldownRemaining, 1e-4f, "Exiting Void must not impose a 60 s cooldown on Mystic Eyes.");
        }

        [Test]
        public void Round8VoidTrial_SnapshotRoundTripsFullTrailState()
        {
            var nav = TestData.FuyukiNav();
            var sim = new Simulation(nav: nav);
            var shiki = SpawnTohno(sim, 0, new Vector2(100f, 100f));
            var d = TohnoShikiD.Of(shiki);

            Assert.IsTrue(d.VoidTrial.TryEnter(sim, shiki, d, forceSandbox: true));
            StepSeconds(sim, 0.5f);

            var clone = SimTest.RoundTrip(sim);
            var cd = TohnoShikiD.Of(clone.GetUnit(shiki.Id));

            Assert.AreEqual(d.VoidTrial.Phase, cd.VoidTrial.Phase);
            Assert.AreEqual(d.VoidTrial.Elapsed, cd.VoidTrial.Elapsed, 1e-4f);
            Assert.AreEqual(d.VoidTrial.Duration, cd.VoidTrial.Duration, 1e-4f);
            Assert.AreEqual(d.VoidTrial.WaypointCount, cd.VoidTrial.WaypointCount);
            Assert.AreEqual(d.VoidTrial.ExitPosition, cd.VoidTrial.ExitPosition);
            for (int i = 0; i < d.VoidTrial.WaypointCount; i++)
                Assert.AreEqual(d.VoidTrial.GetWaypoint(i), cd.VoidTrial.GetWaypoint(i));
        }
    }
}
