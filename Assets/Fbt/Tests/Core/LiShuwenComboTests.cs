using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenComboTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
        }

        static void RoundTrip(Simulation src, Simulation dst)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w);
            ms.Position = 0;
            using (var r = new BinaryReader(ms))
                dst.ReadState(r);
        }

        [Test]
        public void Stance_AnchoredRevealedSteerable_MissEndsCleanlyWithoutLockIn()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(0f, 900f), 4000f, 300f, Loadouts.Proto);

            var slots = Loadouts.Slots(Loadouts.LiShuwen);
            Assert.AreEqual(LiShuwenCombo.AbilitySlotIndex, slots[7]);
            var combo = LiShuwenCombo.Of(li);
            Assert.IsNotNull(combo);
            Assert.IsTrue(combo.IsCombo);
            Assert.AreEqual(3, combo.CombatLevel);

            // Start Stance aimed East (+X): anchored, globally revealed, cooldown starts immediately.
            Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(1000f, 0f))));
            Assert.AreEqual(LiShuwenComboStage.Stance, combo.Stage);
            Assert.AreSame(combo, li.Casting);
            Assert.IsTrue(li.IsComboAnchored);
            Assert.IsTrue(li.RevealsOwnerToEnemies);
            Assert.IsFalse(li.IsComboProtected);
            Assert.Greater(combo.CooldownRemaining, 100f);

            // Stun & Stop cannot cancel anchored Stance.
            sim.ApplyModifier<StunModifier>(li, enemy, 0.4f);
            sim.Apply(li, Order.Stop());
            sim.Step();
            Assert.AreEqual(LiShuwenComboStage.Stance, combo.Stage);
            Assert.AreSame(combo, li.Casting);

            // Steering works before final AimLockBeforeLaunch (0.20s), then locks.
            Assert.IsTrue(sim.Apply(li, Order.Aim(new Vector2(800f, 250f))));
            for (int i = 0; i < TestTime.Ticks(combo.CastTime - combo.AimLockBeforeLaunch + 0.05f); i++) sim.Step();
            Assert.AreEqual(LiShuwenComboStage.Stance, combo.Stage);
            Assert.IsFalse(sim.Apply(li, Order.Aim(new Vector2(0f, 1000f))), "Aim must lock during final AimLockBeforeLaunch window");

            // Step into Dash and let it travel its full distance on a miss.
            for (int i = 0; i < TestTime.Ticks(0.35f) && combo.Stage == LiShuwenComboStage.Stance; i++) sim.Step();
            Assert.AreEqual(LiShuwenComboStage.Dash, combo.Stage);
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(3, li.Dash.Params.Level);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, li.Dash.Params.TerrainMode);

            for (int i = 0; i < TestTime.Ticks(0.8f) && combo.Active; i++) sim.Step();
            Assert.AreEqual(LiShuwenComboStage.None, combo.Stage);
            Assert.IsNull(li.Dash);
            Assert.IsFalse(li.IsComboProtected);
            Assert.Greater(li.Position.Length(), 900f);
        }

        [Test]
        public void Hit_RunsAllSixStages_NonLethalFloorUntilSumiEDetonation_AndSurvivorBlast()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var survivor = sim.Spawn(1, new Vector2(420f, 0f), 10000f, 300f, Loadouts.Proto);
            var combo = LiShuwenCombo.Of(li);

            var cues = new List<short>();
            uint seenEventId = 0;
            void CollectCues()
            {
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Id <= seenEventId) continue;
                    seenEventId = ev.Id;
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == li.Id && ev.AbilityIndex == LiShuwenCombo.AbilitySlotIndex)
                    {
                        LiShuwenCombo.DecodeCue(ev.SecondaryId, out short cue, out _, out _);
                        cues.Add(cue);
                    }
                }
            }

            Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(900f, 0f))));
            CollectCues();

            var visited = new List<LiShuwenComboStage> { combo.Stage };
            LiShuwenComboStage lastStage = combo.Stage;
            bool checkedHold = false;
            bool checkedProtected = false;
            bool checkedDetonation = false;
            float hpBeforeStrike = survivor.Health;
            int damageHits = 0;
            float prevHp = survivor.Health;
            float victimXBeforeDrift = 0f;
            float victimXEndSumiE = 0f;

            for (int i = 0; i < TestTime.Ticks(11.0f) && combo.Active; i++)
            {
                sim.Step();
                CollectCues();
                if (survivor.Health < prevHp - 1e-3f)
                {
                    damageHits++;
                    prevHp = survivor.Health;
                }

                if (combo.Stage != lastStage)
                {
                    lastStage = combo.Stage;
                    visited.Add(lastStage);
                }

                if (combo.Stage == LiShuwenComboStage.Chamber && !checkedHold)
                {
                    checkedHold = true;
                    Assert.IsTrue(li.IsComboProtected);
                    checkedProtected = true;
                    var hold = LiShuwenComboHoldModifier.Of(survivor, li.Id);
                    Assert.IsNotNull(hold, "Victim must receive unpurgable LiShuwenComboHoldModifier");
                    Assert.IsTrue(survivor.IsAnchored);
                    Assert.IsTrue(survivor.IsStunned);
                    Assert.AreEqual(hpBeforeStrike, survivor.Health, 1e-3f, "Lock-in must deal zero chip damage before the single punch");
                    // Strong dispel cannot break combo hold.
                    sim.Dispel(survivor, strong: true, buffs: false, debuffs: true);
                    Assert.IsNotNull(LiShuwenComboHoldModifier.Of(survivor, li.Id), "Strong dispel must not remove LiShuwenComboHoldModifier");
                }

                if (combo.Stage == LiShuwenComboStage.StrikeImpact && combo.FinisherDetonated && !checkedDetonation)
                {
                    checkedDetonation = true;
                    Assert.Less(survivor.Health, hpBeforeStrike, "Single strike must deal full damage on StrikeImpact detonation");
                    Assert.IsFalse(combo.FinisherWasLethal);
                }
                if (combo.Stage == LiShuwenComboStage.SumiEFreeze)
                {
                    if (victimXBeforeDrift <= 0f) victimXBeforeDrift = survivor.Position.X;
                    victimXEndSumiE = survivor.Position.X;
                }
            }

            Assert.IsTrue(checkedHold);
            Assert.IsTrue(checkedProtected);
            Assert.IsTrue(checkedDetonation);
            Assert.AreEqual(1, damageHits, "No Second Strike must deal all damage in exactly ONE single hit");
            Assert.Greater(victimXEndSumiE - victimXBeforeDrift, 80f, "Victim must visibly recoil/drift back during SumiEFreeze after kanji shatter");
            Assert.AreEqual(LiShuwenComboStage.None, combo.Stage);
            Assert.IsNull(LiShuwenComboHoldModifier.Of(survivor));
            Assert.IsTrue(survivor.IsStunned, "Surviving victim must be stunned on combo exit");
            Assert.IsNotNull(survivor.Knockback, "Surviving victim must be blasted back on combo exit");

            CollectionAssert.AreEqual(new[]
            {
                LiShuwenComboStage.Stance,
                LiShuwenComboStage.Dash,
                LiShuwenComboStage.Chamber,
                LiShuwenComboStage.StrikeImpact,
                LiShuwenComboStage.CrimsonPierce,
                LiShuwenComboStage.SumiEFreeze,
                LiShuwenComboStage.None,
            }, visited);

            CollectionAssert.Contains(cues, LiShuwenCombo.CueStanceStart);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueDashLaunch);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueLockHit);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueStrikePunch);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueStrikeTick);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueCrimsonPierce);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueSumiEStart);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueSumiEFinisher);
            CollectionAssert.Contains(cues, LiShuwenCombo.CueSurvivorBlast);

            // Low-HP victim dies cleanly on the single StrikeImpact detonation, and combo still completes CrimsonPierce & SumiEFreeze.
            var lethalSim = new Simulation();
            var lLi = SpawnLiShuwen(lethalSim, 0, 0f, 0f);
            var fragile = lethalSim.Spawn(1, new Vector2(360f, 0f), 400f, 300f, Loadouts.Proto);
            var lCombo = LiShuwenCombo.Of(lLi);
            Assert.IsTrue(lethalSim.Apply(lLi, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));

            bool sawFullHpInChamber = false;
            bool sawLethalStrike = false;
            bool sawSumiEAfterKill = false;
            for (int i = 0; i < TestTime.Ticks(11.0f) && lCombo.Active; i++)
            {
                lethalSim.Step();
                if (lCombo.Stage == LiShuwenComboStage.Chamber)
                {
                    Assert.AreEqual(400f, fragile.Health, 1e-3f);
                    sawFullHpInChamber = true;
                }
                if (lCombo.Stage == LiShuwenComboStage.StrikeImpact && lCombo.FinisherDetonated && !sawLethalStrike)
                {
                    sawLethalStrike = true;
                    Assert.IsFalse(fragile.IsAlive, "Fragile victim must die on the single StrikeImpact blow");
                    Assert.IsTrue(lCombo.FinisherWasLethal);
                }
                if (lCombo.Stage == LiShuwenComboStage.SumiEFreeze)
                    sawSumiEAfterKill = true;
            }
            Assert.IsTrue(sawFullHpInChamber);
            Assert.IsTrue(sawLethalStrike);
            Assert.IsTrue(sawSumiEAfterKill, "SumiEFreeze calligraphy climax must still finish after a lethal single strike");
            Assert.AreEqual(LiShuwenComboStage.None, lCombo.Stage);
        }

        [Test]
        public void Counterplay_Lvl3DefenseBlocksDash_AndLiShuwenFCountersWithoutLockIn()
        {
            // 1. LVL 3 frontal defense blocks the LVL 3 approach dash cleanly without lock-in.
            var blockSim = new Simulation();
            var li = SpawnLiShuwen(blockSim, 0, 0f, 0f);
            var blocker = blockSim.Spawn(1, new Vector2(360f, 0f), 3000f, 300f, Loadouts.Proto);
            Simulation.Face(blocker, -Vector2.UnitX, instant: true);
            blockSim.ApplyDefense(blocker, blocker, level: 3, duration: 2.0f, angle: 180f, parry: ParryKind.None);

            var combo = LiShuwenCombo.Of(li);
            Assert.IsTrue(blockSim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(2.0f) && combo.Active; i++) blockSim.Step();

            Assert.AreEqual(LiShuwenComboStage.None, combo.Stage);
            Assert.IsNull(LiShuwenComboHoldModifier.Of(blocker));
            Assert.AreEqual(3000f, blocker.Health, 1e-3f);

            // 2. Opposing Li Shuwen F counter stance negates the dash hit and does not lock into Chamber.
            var counterSim = new Simulation();
            var attacker = SpawnLiShuwen(counterSim, 0, 0f, 0f);
            var defender = SpawnLiShuwen(counterSim, 1, 380f, 0f);
            Assert.IsTrue(counterSim.AddTalentCurrency(defender, TalentTier.Red, 1));
            Assert.IsTrue(counterSim.UnlockTalent(defender, LiShuwenTalents.GrandmasterFlow));

            var aCombo = LiShuwenCombo.Of(attacker);
            var dF = LiShuwenF.Of(defender);
            Assert.IsTrue(counterSim.Apply(attacker, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(aCombo.CastTime - 0.10f); i++) counterSim.Step();
            Assert.IsTrue(counterSim.Apply(defender, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(LiShuwenFStage.Stance, dF.Stage);

            for (int i = 0; i < TestTime.Ticks(0.8f); i++) counterSim.Step();
            Assert.AreEqual(LiShuwenComboStage.None, aCombo.Stage, "Countered G dash must not enter Chamber");
            Assert.IsNull(LiShuwenComboHoldModifier.Of(defender));
            Assert.GreaterOrEqual(dF.ProcSeq, 1, "Defender LiShuwenF must proc counter");
        }

        [Test]
        public void Snapshot_RoundTripsEveryStageAndHoldModifier()
        {
            var server = new Simulation();
            var li = SpawnLiShuwen(server, 0, 0f, 0f);
            var enemy = server.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            var combo = LiShuwenCombo.Of(li);

            Assert.IsTrue(server.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(900f, 0f))));
            var checkedStages = new HashSet<LiShuwenComboStage>();
            var mirror = new Simulation(isAuthority: false);

            for (int i = 0; i < TestTime.Ticks(11.0f) && combo.Active; i++)
            {
                if (checkedStages.Add(combo.Stage))
                {
                    RoundTrip(server, mirror);
                    var mLi = mirror.GetUnit(li.Id);
                    var mCombo = LiShuwenCombo.Of(mLi);
                    Assert.AreEqual(combo.Stage, mCombo.Stage);
                    Assert.AreEqual(combo.StageRemaining, mCombo.StageRemaining, 1e-4f);
                    Assert.AreEqual(combo.VictimId, mCombo.VictimId);
                    Assert.AreEqual(combo.StrikeTicksDone, mCombo.StrikeTicksDone);
                    Assert.AreEqual(combo.FinisherDetonated, mCombo.FinisherDetonated);
                    if (combo.Protected)
                        Assert.IsNotNull(LiShuwenComboHoldModifier.Of(mirror.GetUnit(enemy.Id), li.Id));
                }
                server.Step();
            }

            Assert.AreEqual(6, checkedStages.Count, "Snapshot test must round-trip all 6 active combo stages");
        }

        [Test]
        public void G_BonusDamageScalesPlusOnePercentPerPassiveStack()
        {
            var sim0 = new Simulation();
            var li0 = SpawnLiShuwen(sim0, 0, 0f, 0f);
            var target0 = sim0.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            target0.BaseMagicResistance = 0f;
            var combo0 = LiShuwenCombo.Of(li0);
            Assert.AreEqual(0.01f, combo0.BonusDamagePercentPerStack, 1e-4f);

            Assert.IsTrue(sim0.Apply(li0, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(11.0f) && combo0.Active; i++) sim0.Step();
            float baseDealt = 10000f - target0.Health;

            // Same setup with Red #1 (pure damage, zero MR/stat shred) and 20 passive stacks (20% MaxHP dealt):
            // 20 Destruction stacks already grant +20% incoming damage amp, so G must NOT double-scale (1.20x total, not 1.44x).
            var sim20 = new Simulation();
            var li20 = SpawnLiShuwen(sim20, 0, 0f, 0f);
            Assert.IsTrue(sim20.AddTalentCurrency(li20, TalentTier.Red, 1));
            Assert.IsTrue(sim20.UnlockTalent(li20, LiShuwenTalents.LethalShadow));
            var target20 = sim20.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(target20, -Vector2.UnitX, instant: true); // frontal so no x2 backstab
            LiShuwenTalents.DealSkillDamage(sim20, li20, target20, 4000f, out _); // 40% of 10000 MaxHP * 0.5 -> 20 stacks
            Assert.AreEqual(20, LiShuwenShredModifier.Of(target20).Stacks);
            float hpBeforeG = target20.Health;

            float agiBeforeG = li20.Agility;
            var combo20 = LiShuwenCombo.Of(li20);
            Assert.IsTrue(sim20.Apply(li20, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(11.0f) && combo20.Active; i++) sim20.Step();
            float stackedDealt = hpBeforeG - target20.Health;

            Assert.AreEqual(agiBeforeG * combo20.TotalDamageMultiplier * 1.20f, stackedDealt, 1.5f,
                "20 Destruction stacks must grant single +20% damage scaling on G (no double-scaling)");
            Assert.Greater(stackedDealt, baseDealt * 1.18f);
        }

        [Test]
        public void G_HitBreaksHarmonyStealthImmediately()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var target = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            var d = LiShuwenD.Of(li);
            // Meditate unseen until 100 Harmony activates persistent Harmony stealth.
            for (int i = 0; i < TestTime.Ticks(12.0f) && !d.HarmonyStealthActive; i++) sim.Step();
            Assert.IsTrue(d.HarmonyStealthActive, "GrandmasterFlow meditation must activate Harmony stealth at 100 Harmony");
            Assert.IsTrue(li.IsInvisible);
            target.Position = new Vector2(360f, 0f);

            var combo = LiShuwenCombo.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));

            // During Stance & Dash before hitting, Harmony stealth stays active.
            for (int i = 0; i < TestTime.Ticks(combo.CastTime * 0.5f); i++) sim.Step();
            Assert.IsTrue(d.HarmonyStealthActive, "Harmony stealth must persist through G stance before impact");
            Assert.IsTrue(li.IsInvisible);

            // Step until Dash lands and locks into Chamber: Harmony stealth must drop immediately on hit even while Harmony > 50.
            bool enteredChamber = false;
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (combo.Stage == LiShuwenComboStage.Chamber)
                {
                    enteredChamber = true;
                    Assert.IsFalse(d.HarmonyStealthActive, "Landing G combo must break Harmony stealth immediately on hit");
                    Assert.IsFalse(li.IsInvisible, "Li Shuwen must become visible immediately when G combo lands");
                    Assert.Greater(d.Harmony, d.HarmonyStealthDropThreshold, "Stealth broke from G hit, not from Harmony threshold");
                    break;
                }
            }
            Assert.IsTrue(enteredChamber, "G combo dash must land on target and enter Chamber");
        }

        [Test]
        public void ComboG_WithLethalShadow_DoesNotReceiveBackstabDoubleDamage()
        {
            static (float estimate, float dealt) RunCombo(Vector2 enemyFacing, bool expectBackstabGeometry)
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
                var enemy = sim.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
                enemy.BaseMagicResistance = 0.40f;
                Simulation.Face(enemy, enemyFacing, instant: true);
                Assert.AreEqual(expectBackstabGeometry, LiShuwenTalents.IsBackstab(li, enemy));

                var combo = LiShuwenCombo.Of(li);
                float est = combo.EstimateDashHitDamage(sim, li, null, enemy);
                float hpBefore = enemy.Health;
                Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
                for (int i = 0; i < TestTime.Ticks(11.0f) && combo.Active; i++) sim.Step();
                return (est, hpBefore - enemy.Health);
            }

            static float RunW(Vector2 enemyFacing, bool expectBackstabGeometry)
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
                var enemy = sim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
                enemy.BaseMagicResistance = 0.40f;
                Simulation.Face(enemy, enemyFacing, instant: true);
                Assert.AreEqual(expectBackstabGeometry, LiShuwenTalents.IsBackstab(li, enemy));

                var w = LiShuwenW.Of(li);
                float hpBefore = enemy.Health;
                Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.05f); i++) sim.Step();
                return hpBefore - enemy.Health;
            }

            var (frontEst, frontCombo) = RunCombo(-Vector2.UnitX, expectBackstabGeometry: false);
            var (backEst, backCombo) = RunCombo(Vector2.UnitX, expectBackstabGeometry: true);

            float expectedPureG = 70f * 7.15f; // 70 * 7.15 = 500.5 Pure (-35% base G nerf, ignores 40% MR), never x2
            Assert.AreEqual(500.5f, expectedPureG, 1e-2f);
            Assert.AreEqual(expectedPureG, frontEst, 0.5f);
            Assert.AreEqual(frontEst, backEst, 1e-3f, "G combo EstimateDashHitDamage must not double from behind under LethalShadow");
            Assert.AreEqual(expectedPureG, frontCombo, 0.5f, "Frontal G combo under LethalShadow must deal 1x Pure damage");
            Assert.AreEqual(frontCombo, backCombo, 1e-3f, "Backstab G combo under LethalShadow must deal the exact same 1x Pure damage as frontal");

            // Sanity contrast: regular skills (e.g. W) deal 1x Pure frontally and still double from behind under LethalShadow.
            float frontW = RunW(-Vector2.UnitX, expectBackstabGeometry: false);
            float backW = RunW(Vector2.UnitX, expectBackstabGeometry: true);
            Assert.AreEqual(55f * 1.54f, frontW, 0.5f);
            Assert.AreEqual(frontW * 2f, backW, 0.5f, "Regular skills like W must still double from behind under LethalShadow");
        }

        [Test]
        public void G_HarmonyTalent_ReducesGCooldownFromShredStacksOnHit_IncludingLethalFinish()
        {
            // 1. With Harmony talent (GrandmasterFlow), landing G on a target with 30 shred stacks
            //    cuts G's cooldown by 30% of max CD (72s out of 240s), even when G kills the target.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var target = sim.Spawn(1, new Vector2(360f, 0f), 400f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            for (int i = 0; i < 30; i++)
            {
                target.Health = 400f;
                LiShuwenTalents.DealSkillDamage(sim, li, target, 1f);
            }
            Assert.AreEqual(30, LiShuwenShredModifier.Of(target).Stacks);

            var combo = LiShuwenCombo.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(2.0f) && combo.Stage != LiShuwenComboStage.Chamber; i++) sim.Step();
            Assert.AreEqual(LiShuwenComboStage.Chamber, combo.Stage);

            float expectedCdAtLock = combo.EffectiveCooldown(li) * 0.70f - combo.CastTime;
            Assert.AreEqual(expectedCdAtLock, combo.CooldownRemaining, 1.0f,
                "30 shred stacks must cut G's max cooldown by 30% on hit under Harmony talent");

            // Complete lethal finish: CD must NOT double-trigger when StrikeImpact deals damage.
            float cdAtLock = combo.CooldownRemaining;
            for (int i = 0; i < TestTime.Ticks(10.0f) && combo.Active; i++) sim.Step();
            Assert.IsFalse(target.IsAlive);
            Assert.Greater(combo.CooldownRemaining, cdAtLock - 8.5f,
                "Harmony CDR on G must apply once per cast, not double-trigger on StrikeImpact");

            // 2. Without Harmony talent, shred stacks do NOT reduce G's cooldown.
            var baseSim = new Simulation();
            var baseLi = SpawnLiShuwen(baseSim, 0, 0f, 0f);
            var baseTarget = baseSim.Spawn(1, new Vector2(360f, 0f), 10000f, 300f, Loadouts.Proto);
            for (int i = 0; i < 30; i++)
                LiShuwenTalents.DealSkillDamage(baseSim, baseLi, baseTarget, 1f);
            var baseCombo = LiShuwenCombo.Of(baseLi);
            Assert.IsTrue(baseSim.Apply(baseLi, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(800f, 0f))));
            for (int i = 0; i < TestTime.Ticks(2.0f) && baseCombo.Stage != LiShuwenComboStage.Chamber; i++) baseSim.Step();
            Assert.AreEqual(LiShuwenComboStage.Chamber, baseCombo.Stage);
            Assert.Greater(baseCombo.CooldownRemaining, baseCombo.Cooldown - 3.0f,
                "Base Li Shuwen without Harmony talent must not receive G stack CDR");
        }
    }
}
