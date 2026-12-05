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
            Assert.AreEqual(2, combo.EffectiveCombatLevel(v));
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
            Assert.AreEqual(240f, combo.Cooldown, 1e-4f);
            Assert.Greater(combo.CooldownRemaining, 235f);
        }

        [Test]
        public void Harpoon_DeflectedByLvl3Parry_FliesOffAlongDeflectedVectorUntilMaxDistance()
        {
            var v = SpawnVespa(0, 0f, 0f);
            // Slight -Y offset on defender so DeflectNormal deterministically deflects +90 deg toward +Y.
            var ikki = sim.Spawn(1, new Vector2(800f, -5f), 2200f, 320f, Loadouts.Ikki);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(ikki, ikki, level: 3, duration: 2f, angle: 180f, ParryKind.Deflect);

            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, new Vector2(800f, 0f)));
            StepSeconds(sim, combo.CastTime + 0.05f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            var proj = sim.Projectiles[0];
            for (int i = 0; i < TestTime.Ticks(0.8f) && sim.Projectiles.Count > 0 && !proj.Parried; i++)
                sim.Step();

            Assert.AreEqual(1, sim.Projectiles.Count, "Parried combo harpoon must keep flying instead of vanishing");
            Assert.IsTrue(proj.Parried);
            Assert.AreEqual(ikki.Team, proj.Team);
            Assert.AreEqual(ikki.Id, proj.SenderId);
            Assert.That(Vector2.Dot(proj.Direction, Vector2.UnitY), Is.GreaterThan(0.95f), "Harpoon should deflect ~90 deg toward +Y");
            Assert.AreEqual(VespaComboStage.HarpoonFlight, combo.Stage, "Vespa stays in HarpoonFlight while deflected harpoon flies");
            Assert.IsNull(VespaComboHoldModifier.Of(ikki));
            Assert.AreEqual(2200f, ikki.Health, 1e-3f);

            // Let deflected harpoon spend the rest of its 3000u range into empty space -> ends combo cleanly.
            StepSeconds(sim, 0.80f);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.AreEqual(VespaComboStage.None, combo.Stage);
        }

        [Test]
        public void Harpoon_ReflectedStraightBackIntoVespa_DealsThrowDamageToSelfAndEndsWithoutSelfCombo()
        {
            var v = SpawnVespa(0, 0f, 0f);
            float startHp = v.Health;
            var enemy = SpawnTarget(1, 900f, 0f);
            Simulation.Face(enemy, new Vector2(-1f, 0f), instant: true);
            sim.ApplyDefense(enemy, enemy, level: 3, duration: 2f, angle: 360f, ParryKind.Reflect);

            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, combo.CastTime + 0.25f);

            Assert.AreEqual(VespaComboStage.None, combo.Stage, "Reflected harpoon hitting Vespa herself must end combo without Pursuit");
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.IsNull(VespaComboHoldModifier.Of(enemy));
            Assert.IsNull(VespaComboHoldModifier.Of(v), "Vespa must never combo-hold herself");
            float expectedSelfHit = v.Agility * combo.ThrowDamageMultiplier * (1f - v.MagicResistance);
            Assert.AreEqual(startHp - expectedSelfHit, v.Health, 1.5f, "Reflected harpoon should deal throw damage back to Vespa");
            Assert.AreEqual(combo.ThrowTremorStacks, TremorModifier.Of(v)?.Stacks ?? 0);
        }

        [Test]
        public void Harpoon_DeflectedIntoAlliedHero_ExecutesFullRendSpaceComboOnTeammate()
        {
            var v = SpawnVespa(0, 0f, 0f);
            // Unlock Maximize Speed & Beesting to verify friendly combo applies Tremor/Bleed to ally without farming Vespa's F CDR or Shin.
            v.TalentMask = (ushort)((1 << VespaTalents.MaximizeSpeed) | (1 << VespaTalents.Beesting));
            var f = VespaF.Of(v);
            f.CooldownRemaining = 10f;

            var ally = SpawnTarget(0, 750f, 650f, hp: 400f, mr: 0.25f);
            var ikki = sim.Spawn(1, new Vector2(800f, -5f), 2200f, 320f, Loadouts.Ikki);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(ikki, ikki, level: 3, duration: 2f, angle: 180f, ParryKind.Deflect);

            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, new Vector2(800f, 0f)));

            bool sawAllyPursuit = false, sawAllySlashes = false, sawAllyRendHold = false;
            bool allyStayedAliveBeforeRend = true;
            int steppedTicks = 0;
            for (int i = 0; i < TestTime.Ticks(5.5f); i++)
            {
                sim.Step();
                steppedTicks++;
                if (combo.Stage == VespaComboStage.Pursuit)
                {
                    sawAllyPursuit = true;
                    Assert.AreEqual(ally.Id, combo.VictimId, "Parried harpoon hitting teammate must lock VespaCombo onto the teammate");
                    Assert.IsNotNull(VespaComboHoldModifier.Of(ally, v.Id), "Teammate must be pinned by VespaComboHoldModifier");
                }
                if (combo.Stage == VespaComboStage.SlashDash) sawAllySlashes = true;
                if (combo.Stage == VespaComboStage.FinisherWindup || combo.Stage == VespaComboStage.RendSpaceFreeze)
                {
                    if (!ally.IsAlive || ally.Health < 0.99f)
                        allyStayedAliveBeforeRend = false;
                }
                if (combo.Stage == VespaComboStage.RendSpaceHold)
                {
                    sawAllyRendHold = true;
                    break;
                }
            }

            Assert.IsTrue(sawAllyPursuit, "Vespa must pursue her teammate after parried harpoon connects");
            Assert.IsTrue(sawAllySlashes, "Vespa must slash back and forth through her teammate");
            Assert.IsTrue(allyStayedAliveBeforeRend, "Non-lethal setup slashes must hold teammate at >= 1 HP until Rend Space");
            Assert.IsTrue(sawAllyRendHold, "Combo on teammate must reach RendSpaceHold");
            Assert.IsFalse(ally.IsAlive, "Lethal Rend Space must kill the hit teammate");
            Assert.IsTrue(combo.LastRendSpaceLethal, "Killing teammate with Rend Space must flag LastRendSpaceLethal for decapitation");
            Assert.AreEqual(ally.Id, combo.LastRendSpaceVictimId);
            Assert.AreEqual(0f, VespaD.Of(v).ShinCharge, 1e-3f, "Friendly-fire combo must not farm Shin charge");
            float expectedPassiveFRemaining = System.Math.Max(0f, 10f - steppedTicks * Simulation.TickDt);
            Assert.AreEqual(expectedPassiveFRemaining, f.CooldownRemaining, 0.05f, "Friendly-fire combo must not proc Maximize Speed -1s F CDR");

            // Now verify a high-HP teammate survives with full 16x AGI damage, Tremor Burst stun, and Beesting bleed!
            StepSeconds(sim, combo.RendHoldDuration + 0.05f);
            v.Position = Vector2.Zero;
            combo.CooldownRemaining = 0f;
            var tankyAlly = SpawnTarget(0, 750f, 650f, hp: 5000f, mr: 0.25f);
            sim.ApplyDefense(ikki, ikki, level: 3, duration: 2f, angle: 180f, ParryKind.Deflect);
            sim.Apply(v, Order.Cast(9, new Vector2(800f, 0f)));
            StepSeconds(sim, 5.5f);

            Assert.AreEqual(VespaComboStage.None, combo.Stage);
            Assert.IsTrue(tankyAlly.IsAlive);
            Assert.IsFalse(combo.LastRendSpaceLethal);
            Assert.AreEqual(840f, 5000f - tankyAlly.Health, 2f, "Surviving teammate takes full 16x AGI magical combo damage");
            Assert.AreEqual(tankyAlly.Id, VespaD.Of(v).LastBurstTargetId, "Surviving teammate must take Tremor Burst detonation");
            Assert.IsNotNull(VespaBleedModifier.Of(tankyAlly), "Beesting should apply bleed stacks on surviving teammate");
        }

        [Test]
        public void Harpoon_ReflectedByAngledEnemyGuardIntoVespasOwnMaster_DownsAndDecapitatesOwnMaster()
        {
            var v = SpawnVespa(0, 0f, 0f);
            v.BaseAgility = 120f;
            var ownMaster = sim.SpawnMaster(v, Loadouts.Rin);
            Assert.IsTrue(MasterCore.Activate(sim, ownMaster, 10f, new Vector2(750f, 650f)));

            var enemyVespa = SpawnVespa(1, 800f, 0f);
            // 45-deg mirror normal (-1, +1)/sqrt(2) reflects +X projectile straight along +Y into Vespa's own active Master!
            Simulation.Face(enemyVespa, Vector2.Normalize(new Vector2(-1f, 1f)), instant: true);
            sim.ApplyDefense(enemyVespa, enemyVespa, level: 3, duration: 2f, angle: 180f, ParryKind.ReflectProjectiles);

            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, enemyVespa.Position));

            for (int i = 0; i < TestTime.Ticks(5.0f); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.RendSpaceHold) break;
            }

            Assert.AreEqual(VespaComboStage.RendSpaceHold, combo.Stage);
            Assert.AreEqual(ownMaster.Id, combo.LastRendSpaceVictimId, "Reflected harpoon should make Vespa combo her own active Master");
            Assert.AreEqual(MasterState.Downed, ownMaster.MasterState, "Rend Space finisher must down Vespa's own Master");
            Assert.IsTrue(combo.LastRendSpaceLethal, "Downing own Master with Rend Space must trigger decapitation");
        }

        [Test]
        public void Harpoon_PingPongParriedBackByAlly_ExecutesComboOnEnemy_AndRespectsAllyProtectionSeal()
        {
            // Part 1: Enemy deflects (+Y) -> Ally angled Guard reflects (+X) -> hits second Enemy!
            var v = SpawnVespa(0, 0f, 0f);
            var allyParrier = SpawnTarget(0, 750f, 500f, hp: 3000f);
            Simulation.Face(allyParrier, Vector2.Normalize(new Vector2(1f, -1f)), instant: true);
            sim.ApplyDefense(allyParrier, allyParrier, level: 3, duration: 3f, angle: 180f, ParryKind.ReflectProjectiles);

            var enemyDeflector = SpawnTarget(1, 800f, -5f, hp: 3000f);
            Simulation.Face(enemyDeflector, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(enemyDeflector, enemyDeflector, level: 3, duration: 3f, angle: 180f, ParryKind.Deflect);

            var enemyVictim = SpawnTarget(1, 1350f, 500f, hp: 750f);
            var combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, new Vector2(800f, 0f)));
            StepSeconds(sim, 5.2f);

            Assert.IsFalse(enemyVictim.IsAlive, "Double-parried harpoon hitting enemy must execute full lethal Rend Space on that enemy");
            Assert.AreEqual(enemyVictim.Id, combo.LastRendSpaceVictimId);
            Assert.IsTrue(combo.LastRendSpaceLethal);

            // Part 2: Parried harpoon hits ally, then ally receives ProtectionModifier before Rend Space -> survives!
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            var savedAlly = SpawnTarget(0, 750f, 650f, hp: 750f);
            var enemy = SpawnTarget(1, 800f, -5f, hp: 3000f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(enemy, enemy, level: 3, duration: 3f, angle: 180f, ParryKind.Deflect);

            combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, new Vector2(800f, 0f)));
            bool grantedProtection = false;
            for (int i = 0; i < TestTime.Ticks(5.2f); i++)
            {
                sim.Step();
                if (!grantedProtection && combo.Stage == VespaComboStage.FinisherWindup)
                {
                    sim.ApplyModifier<ProtectionModifier>(savedAlly, savedAlly, 2.0f);
                    grantedProtection = true;
                }
            }
            Assert.IsTrue(grantedProtection);
            Assert.IsTrue(savedAlly.IsAlive, "ProtectionModifier on ally mid-combo must block lethal Rend Space finisher");
            Assert.IsFalse(combo.LastRendSpaceLethal);
        }

        [Test]
        public void ClientPrediction_ParriedHarpoonIntoTeammate_StaysInSyncAcrossSnapshots()
        {
            TestData.EnsureNpcLoaded();
            Unit serverAlly = null;
            var link = new SyncTests.Link(3, (srv, enemy) =>
            {
                serverAlly = srv.Spawn(0, new Vector2(750f, 650f), 750f, 320f, Loadouts.Proto);
                serverAlly.MagicResistance = 0.25f;
                Simulation.Face(enemy, -Vector2.UnitX, instant: true);
                srv.ApplyDefense(enemy, enemy, level: 3, duration: 4f, angle: 180f, ParryKind.Deflect);
            }, loadout: Loadouts.Vespa, remoteAt: new Vector2(800f, -5f));

            // Warm up link beyond 2 * delay ticks, then cast G combo on client.
            for (int i = 0; i < 8; i++) link.Tick(Order.None);
            link.Tick(Order.Cast(9, new Vector2(800f, 0f)));
            for (int i = 0; i < TestTime.Ticks(5.4f); i++) link.Tick(Order.None);

            var srvCombo = VespaCombo.Of(link.ServerUnit);
            var cliCombo = VespaCombo.Of(link.Client.OwnUnit);
            var cliAlly = link.Client.World.GetUnit(serverAlly.Id);

            Assert.AreEqual(VespaComboStage.None, srvCombo.Stage);
            Assert.AreEqual(VespaComboStage.None, cliCombo.Stage);
            Assert.IsFalse(serverAlly.IsAlive, "Server ally should die to friendly-fire Rend Space");
            Assert.IsFalse(cliAlly.IsAlive, "Client ally should match server death state");
            Assert.AreEqual(serverAlly.Id, cliCombo.LastRendSpaceVictimId);
            Assert.AreEqual(srvCombo.LastRendSpaceLethal, cliCombo.LastRendSpaceLethal);
            Assert.Less(link.MaxCorrection, 5f, "Client prediction of Vespa's friendly-fire combo path must match server without snap");
        }

        [Test]
        public void FullCombo_LongRangeHit_ExecutesAllStagesAndDecapitatesOnKill()
        {
            var v = SpawnVespa(0, 0f, 0f);
            // Enemy at 1800 units with 400 HP: setup hits (420 net) would kill if lethal, so verify non-lethal floor keeps enemy alive for Rend Space!
            var enemy = SpawnTarget(1, 1800f, 0f, hp: 400f, mr: 0.25f);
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
            // Expected raw = (2.0 + 4 * 1.5 + 8.0) * 70 = 16 * 70 = 1120; after 25% MR = 840.
            Assert.AreEqual(840f, 5000f - enemy.Health, 2f, "Full combo should deal 16x base AGI magical damage");
            Assert.Greater(VespaD.Of(v).LastBurstTick, 0, "Rend Space finisher should detonate Tremor Burst on surviving target");
        }

        [Test]
        public void TrainingDummy_InfiniteHpOrSurviving_DoesNotDecapitateLivingTarget()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var dummy = SpawnTarget(1, 800f, 0f, hp: 750f, mr: 0.25f);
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
            dummy.Health = 750f;
            sim.Apply(v, Order.Cast(9, dummy.Position));
            StepSeconds(sim, 5.2f);

            Assert.IsFalse(dummy.IsAlive, "Killable dummy should die to lethal Rend Space");
            Assert.IsTrue(combo.LastRendSpaceLethal, "Lethal kill on dummy should trigger decapitation");
        }

        [Test]
        public void MasterTarget_StaysAliveThroughSetupSlashes_AndDecapitatesWhenDownedByRendSpace()
        {
            var v = SpawnVespa(0, 0f, 0f);
            v.BaseAgility = 180f; // Setup hits alone exceed Master's 1000 HP if unclamped.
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
            v.Position = Vector2.Zero;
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

        [Test]
        public void SoloCombo_DealsNerfed16xAgiDamage_DoesNotOneShot2000HpEnemy_EvenWithWaspstingAndMang()
        {
            // 1. Base Vespa (70 AGI, 0 Mang) vs 2000 HP / 25% MR enemy -> ~840 net damage, enemy survives.
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnTarget(1, 800f, 0f, hp: 2000f, mr: 0.25f);
            var combo = VespaCombo.Of(v);
            Assert.AreEqual(2.0f, combo.ThrowDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.5f, combo.SlashDamageMultiplier, 1e-4f);
            Assert.AreEqual(8.0f, combo.FinisherDamageMultiplier, 1e-4f);

            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, 5.2f);
            float baseDamage = 2000f - enemy.Health;
            Assert.IsTrue(enemy.IsAlive, "Base solo G must NOT one-shot a 2000 HP enemy");
            Assert.IsFalse(combo.LastRendSpaceLethal);
            Assert.AreEqual(840f, baseDamage, 2f, "Base 70 AGI solo G deals 16 * 70 * 0.75 = 840 net damage");

            // 2. Empowered Vespa (Waspsting + MangMastery + 1 Mang = 80 AGI) vs 2000 HP / 25% MR enemy -> ~1092 net, still survives!
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            enemy = SpawnTarget(1, 800f, 0f, hp: 2000f, mr: 0.25f);
            var dummyCharger = SpawnTarget(1, -2000f, 0f, hp: 5000f, mr: 0f);
            v.TalentMask = (ushort)((1 << VespaTalents.Waspsting) | (1 << VespaTalents.MangMastery));
            sim.ApplyDamage(v, dummyCharger, 1000f); // Activate Shin + 1 Mang (+10 AGI -> 80 AGI)
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.AreEqual(80f, v.Agility, 1e-3f);

            combo = VespaCombo.Of(v);
            sim.Apply(v, Order.Cast(9, enemy.Position));
            StepSeconds(sim, 5.2f);
            float empoweredDamage = 2000f - enemy.Health;
            Assert.IsTrue(enemy.IsAlive, "Empowered solo G (1 Mang + Waspsting) must still NOT one-shot a 2000 HP enemy");
            Assert.IsFalse(combo.LastRendSpaceLethal);
            Assert.AreEqual(1092f, empoweredDamage, 3f, "80 AGI + Waspsting solo G deals ~1092 net damage");
        }
    }
}
