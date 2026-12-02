using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class VespaComboTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        Unit SpawnVespa(int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        Unit SpawnTarget(int team, float x, float y, float hp = 2000f, float mr = 0.25f)
        {
            var u = sim.Spawn(team, new Vector2(x, y), hp, 320f, Loadouts.Proto);
            u.MagicResistance = mr;
            return u;
        }

        static void StepSeconds(Simulation s, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) s.Step();
        }

        [Test]
        public void SlotG_WiredOnLoadout_AndLockedWithoutRelicInRounds()
        {
            var slots = Loadouts.Slots(Loadouts.Vespa);
            Assert.AreEqual(8, slots.Count);
            Assert.AreEqual(9, slots[7], "Slot G should map to VespaCombo at ability index 9");

            var v = SpawnVespa(0, 0f, 0f);
            var combo = VespaCombo.Of(v);
            Assert.IsNotNull(combo);
            Assert.IsTrue(combo.IsCombo);
            Assert.IsFalse(combo.IsLocked(sim, v), "Unlocked outside rounds");

            sim.Rounds.Enabled = true;
            Assert.IsTrue(combo.IsLocked(sim, v), "Locked without VespaRelic in rounds");
            sim.Apply(v, Order.Cast(9, new Vector2(500f, 0f)));
            sim.Step();
            Assert.AreEqual(VespaComboStage.None, combo.Stage);

            v.Position = sim.Rounds.SpawnOf(0);
            v.Gold = ItemCatalog.RelicCost;
            Assert.IsTrue(sim.BuyHeroRelic(v));
            Assert.IsFalse(combo.IsLocked(sim, v), "Unlocked with VespaRelic in rounds");
            sim.Apply(v, Order.Cast(9, v.Position + new Vector2(500f, 0f)));
            sim.Step();
            Assert.AreEqual(VespaComboStage.Windup, combo.Stage);
        }

        [Test]
        public void Windup_RevealsVespaToEnemies_AndRecallsImpaledRHarpoon()
        {
            sim.Nav = TestData.FuyukiNav();
            var pVespa = sim.Nav.NearestFree(new Vector2(-1200f, 0f), MapNavGrid.ZoneArena);
            var pEnemy = sim.Nav.NearestFree(new Vector2(1400f, 0f), MapNavGrid.ZoneArena);
            var v = SpawnVespa(0, pVespa.X, pVespa.Y);
            var enemy = SpawnTarget(1, pEnemy.X, pEnemy.Y);
            var combo = VespaCombo.Of(v);
            var r = VespaT.Of(v);

            // Far enemy normally cannot see Vespa outside 1100 vision range on Fuyuki nav grid.
            Assert.IsFalse(sim.IsVisibleToTeam(v, enemy.Team));

            // Throw R harpoon first so it is not in hand.
            sim.Apply(v, Order.Cast(6, pVespa + new Vector2(500f, 0f)));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, r.State);

            // Cast G combo -> immediately recalls R harpoon, anchors Vespa, and reveals Vespa across the map!
            sim.Apply(v, Order.Cast(9, pEnemy));
            sim.Step();
            Assert.AreEqual(VespaComboStage.Windup, combo.Stage);
            Assert.AreEqual(VespaHarpoonState.InHand, r.State, "G combo must reclaim R harpoon");
            Assert.IsTrue(v.IsComboAnchored, "Vespa must be anchored during G windup");
            Assert.IsTrue(v.RevealsOwnerToEnemies, "Vespa must reveal herself on map during G windup");
            Assert.IsTrue(sim.IsVisibleToTeam(v, enemy.Team), "Enemy team must see Vespa through fog when throwing G");
        }

        [Test]
        public void Harpoon_MissesAt3000Range_EndsComboCleanly()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, new Vector2(3000f, 0f)));
            StepSeconds(sim, combo.CastTime + 0.05f);
            Assert.AreEqual(VespaComboStage.HarpoonFlight, combo.Stage);
            Assert.IsTrue(combo.HarpoonDetached);
            Assert.Greater(combo.LastThrowTick, 0);

            // Wait for projectile to reach 3000 units at 7500 u/s (~0.40s) + margin.
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(VespaComboStage.None, combo.Stage);
            Assert.IsFalse(combo.Active);
            Assert.IsFalse(v.RevealsOwnerToEnemies);
            Assert.Greater(combo.CooldownRemaining, 100f);
        }

        [Test]
        public void Harpoon_ParriedByLvl3Parry_CancelsCombo()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnTarget(1, 900f, 0f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 3, duration: 2f, angle: 360f, ParryKind.Reflect);

            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, combo.CastTime + 0.25f);

            Assert.AreEqual(VespaComboStage.None, combo.Stage, "LVL 3 parry must cancel combo harpoon before pursuit");
            Assert.IsNull(VespaComboHoldModifier.Of(enemy));
        }

        [Test]
        public void FullCombo_LongRangeHit_ExecutesAllStagesAndDecapitatesOnKill()
        {
            var v = SpawnVespa(0, 0f, 0f);
            // Enemy at 1800 units with 900 HP: setup hits would kill if lethal, so verify non-lethal floor keeps enemy alive for Rend Space!
            var enemy = SpawnTarget(1, 1800f, 0f, hp: 900f, mr: 0.25f);
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, combo.CastTime + 0.02f);
            Assert.AreEqual(VespaComboStage.HarpoonFlight, combo.Stage);

            bool sawPursuit = false, sawCatch = false, sawSlash = false, sawFinisherWindup = false, sawRendFreeze = false, sawRendHold = false;
            bool victimStayedAtLeast1BeforeRend = true;
            bool victimStayedFrozenAliveDuringRendFreeze = true;
            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.Pursuit)
                {
                    sawPursuit = true;
                    Assert.IsTrue(v.IsComboProtected, "Vespa must be combo-protected during Pursuit");
                    Assert.IsNotNull(VespaComboHoldModifier.Of(enemy), "Victim must be held by VespaComboHoldModifier");
                }
                if (combo.Stage == VespaComboStage.CatchPause)
                {
                    sawCatch = true;
                    Assert.Greater(v.Position.X, enemy.Position.X + 300f, "Vespa must intercept harpoon far behind the victim's back");
                }
                if (combo.Stage == VespaComboStage.SlashDash) sawSlash = true;
                if (combo.Stage == VespaComboStage.FinisherWindup)
                {
                    sawFinisherWindup = true;
                    if (!enemy.IsAlive || enemy.Health < 0.99f) victimStayedAtLeast1BeforeRend = false;
                }
                if (combo.Stage == VespaComboStage.RendSpaceFreeze)
                {
                    sawRendFreeze = true;
                    if (!enemy.IsAlive || VespaComboHoldModifier.Of(enemy) == null)
                        victimStayedFrozenAliveDuringRendFreeze = false;
                }
                if (combo.Stage == VespaComboStage.RendSpaceHold)
                {
                    sawRendHold = true;
                    break;
                }
            }

            Assert.IsTrue(sawPursuit, "Should enter Pursuit");
            Assert.IsTrue(sawCatch, "Should enter CatchPause behind victim");
            Assert.IsTrue(sawSlash, "Should execute back-and-forth slashes");
            Assert.IsTrue(sawFinisherWindup, "Should pause in Rend Space windup crouch");
            Assert.IsTrue(victimStayedAtLeast1BeforeRend, "Setup slashes must leave at least 1 HP so Rend Space lands the decapitation");
            Assert.IsTrue(sawRendFreeze, "Should enter RendSpaceFreeze for half a second while space splits");
            Assert.IsTrue(victimStayedFrozenAliveDuringRendFreeze, "Victim must stay frozen alive during RendSpaceFreeze before decapitation");
            Assert.IsTrue(sawRendHold, "Should enter RendSpaceHold after RendSpaceFreeze");
            Assert.IsFalse(enemy.IsAlive, "Rend Space finisher must kill the victim after RendSpaceFreeze");
            Assert.IsTrue(combo.LastRendSpaceLethal, "LastRendSpaceLethal must be true on kill for 3D decapitation");
            Assert.AreEqual(enemy.Id, combo.LastRendSpaceVictimId);

            // Finish RendSpaceHold -> combo ends cleanly.
            StepSeconds(sim, combo.RendHoldDuration + 0.05f);
            Assert.AreEqual(VespaComboStage.None, combo.Stage);
            Assert.IsFalse(v.IsComboProtected);
            Assert.IsNull(VespaComboHoldModifier.Of(enemy));
        }

        [Test]
        public void NonLethalCombo_LeavesHighHpTargetAliveWithTremorBurstStun()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnTarget(1, 800f, 0f, hp: 5000f, mr: 0.25f);
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, 5.2f);

            Assert.AreEqual(VespaComboStage.None, combo.Stage);
            Assert.IsTrue(enemy.IsAlive);
            Assert.IsFalse(combo.LastRendSpaceLethal);
            Assert.IsNull(VespaComboHoldModifier.Of(enemy), "Combo hold must be removed when combo ends");
            // Expected raw = (2.5 + 4 * 2.25 + 10.5) * 70 = 22 * 70 = 1540; after 25% MR = 1155 (plus Shin/Mang AGI if triggered).
            Assert.GreaterOrEqual(5000f - enemy.Health, 1150f, "Full combo should deal at least 22x base AGI magical damage");
            Assert.Greater(VespaD.Of(v).LastBurstTick, 0, "Rend Space finisher should detonate Tremor Burst on surviving target");
        }

        [Test]
        public void TrainingDummy_InfiniteHpOrSurviving_DoesNotDecapitateLivingTarget()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var dummy = SpawnTarget(1, 800f, 0f, hp: 900f, mr: 0.25f);
            sim.Dummy.Enabled = true;
            sim.Dummy.ControlledUnitId = v.Id;
            sim.Dummy.InfiniteHp = true;
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, dummy.Position));
            StepSeconds(sim, 5.2f);

            Assert.IsTrue(dummy.IsAlive, "InfiniteHp dummy must survive Rend Space");
            Assert.IsFalse(combo.LastRendSpaceLethal, "Living InfiniteHp dummy must not be decapitated");

            // Turning InfiniteHp off lets a lethal combo kill and decapitate normally.
            sim.Dummy.InfiniteHp = false;
            combo.CooldownRemaining = 0f;
            dummy.Health = 900f;
            sim.Apply(v, Order.Cast(9, dummy.Position));
            StepSeconds(sim, 5.2f);

            Assert.IsFalse(dummy.IsAlive, "Killable dummy should die to lethal Rend Space");
            Assert.IsTrue(combo.LastRendSpaceLethal, "Lethal kill on dummy should trigger decapitation");
        }

        [Test]
        public void MasterTarget_StaysAliveThroughSetupSlashes_AndDecapitatesWhenDownedByRendSpace()
        {
            var v = SpawnVespa(0, 0f, 0f);
            v.BaseAgility = 120f; // Setup hits alone exceed Master's 1000 HP if unclamped.
            var enemyHero = SpawnTarget(1, 2200f, 0f, hp: 3000f);
            var master = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(800f, 0f)));
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, master.Position));
            bool sawFinisherWindup = false;
            bool masterStayedActiveBeforeRend = true;
            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.FinisherWindup || combo.Stage == VespaComboStage.RendSpaceFreeze)
                {
                    if (combo.Stage == VespaComboStage.FinisherWindup) sawFinisherWindup = true;
                    if (master.MasterState != MasterState.Active || master.Health <= 1.0001f)
                        masterStayedActiveBeforeRend = false;
                }
                if (combo.Stage == VespaComboStage.RendSpaceHold) break;
            }

            Assert.IsTrue(sawFinisherWindup, "Combo on Master must reach FinisherWindup");
            Assert.IsTrue(masterStayedActiveBeforeRend, "Setup slashes must keep Master Active (>1 HP) until Rend Space");
            Assert.AreEqual(MasterState.Downed, master.MasterState, "Rend Space finisher must down the Master");
            Assert.IsTrue(combo.LastRendSpaceLethal, "Downing a Master with Rend Space must trigger decapitation");
            Assert.AreEqual(master.Id, combo.LastRendSpaceVictimId);

            // Active Len enters LenLastStand instead of Downed -> must NOT decapitate while standing in Last Dream.
            StepSeconds(sim, combo.RendHoldDuration + 0.05f);
            combo.CooldownRemaining = 0f;
            sim.SetMasterLoadout(master, Loadouts.Len);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, v.Position + new Vector2(600f, 0f)));
            sim.Apply(v, Order.Cast(9, master.Position));
            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.RendSpaceHold) break;
            }
            Assert.AreEqual(VespaComboStage.RendSpaceHold, combo.Stage, "Combo on Len must reach RendSpaceHold");
            Assert.AreEqual(MasterState.LenLastStand, master.MasterState, "Active Len should survive first lethal hit in Last Dream");
            Assert.IsFalse(combo.LastRendSpaceLethal, "Standing Len in Last Dream must not be decapitated");
        }

        [Test]
        public void Snapshot_RoundTripsVespaComboAndHoldModifierMidSequence()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnTarget(1, 900f, 0f, hp: 4000f);
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, enemy.Position));
            bool reachedSlash = false;
            for (int i = 0; i < TestTime.Ticks(2.0f); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.SlashDash || combo.Stage == VespaComboStage.FinisherWindup)
                {
                    reachedSlash = true;
                    break;
                }
            }
            Assert.IsTrue(reachedSlash);

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                bytes = ms.ToArray();
            }

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var mv = mirror.GetUnit(v.Id);
            var mCombo = VespaCombo.Of(mv);
            var mEnemy = mirror.GetUnit(enemy.Id);

            Assert.AreEqual(combo.Stage, mCombo.Stage);
            Assert.AreEqual(combo.VictimId, mCombo.VictimId);
            Assert.AreEqual(combo.SlashIndex, mCombo.SlashIndex);
            Assert.AreEqual(combo.HarpoonEndPos, mCombo.HarpoonEndPos);
            Assert.IsNotNull(VespaComboHoldModifier.Of(mEnemy, v.Id));
        }

        [Test]
        public void Slashes_StayStrictlyCollinearThroughVictim_EvenNearFuyukiBuildings()
        {
            sim.Nav = TestData.FuyukiNav();
            var pVespa = sim.Nav.NearestFree(new Vector2(-400f, 0f), MapNavGrid.ZoneArena);
            var pEnemy = sim.Nav.NearestFree(new Vector2(200f, 0f), MapNavGrid.ZoneArena);
            var v = SpawnVespa(0, pVespa.X, pVespa.Y);
            var enemy = SpawnTarget(1, pEnemy.X, pEnemy.Y, hp: 5000f);
            var combo = VespaCombo.Of(v);

            sim.Apply(v, Order.Cast(9, pEnemy));
            int checkedPasses = 0;
            VespaComboStage prevStage = VespaComboStage.None;
            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if ((combo.Stage == VespaComboStage.SlashDash || combo.Stage == VespaComboStage.FinisherDash)
                    && combo.Stage != prevStage)
                {
                    checkedPasses++;
                    var seg = combo.StageEndPos - combo.StageStartPos;
                    float len = seg.Length();
                    Assert.Greater(len, 10f);
                    var dir = seg / len;
                    var toVictim = combo.VictimAnchor - combo.StageStartPos;
                    float perpDist = System.MathF.Abs(toVictim.X * dir.Y - toVictim.Y * dir.X);
                    Assert.Less(perpDist, 2.0f, $"Pass {checkedPasses} ({combo.Stage}) drifted {perpDist:0.0}u sideways off victim line");
                }
                prevStage = combo.Stage;
            }
            Assert.GreaterOrEqual(checkedPasses, 5, "Should verify all 4 slash passes + finisher dash");
        }
    }
}
