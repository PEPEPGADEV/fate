using System;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class BillyTests
    {
        static void UnlockRed2(Simulation sim, Unit billy)
        {
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.Quickdraw));
        }

        [Test]
        public void Red2_Quickdraw_RemovesQAndWCastPoints_AppliesWBalanceNerf_AndKeepsVectorRicochetOutsideStance()
        {
            // 1. Instant Q (0 s cast point) applies QuickdrawQDamageMult (0.85x) and keeps vector ricochet outside E stance.
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var sideTarget = sim.Spawn(1, new Vector2(400f, 250f), 2000f, 300f, Loadouts.Proto);
            UnlockRed2(sim, billy);

            var q = BillyQ.Of(billy);
            var w = BillyW.Of(billy);
            Assert.AreEqual(0f, q.CastTimeFor(billy), 1e-4f, "Red 2 must remove Q cast point completely.");
            Assert.AreEqual(0f, w.CastTimeFor(billy), 1e-4f, "Red 2 must remove W cast point completely.");
            Assert.IsTrue(q.CanVectorCast(billy), "Outside E stance, Red 2 Q must keep vector ricochet.");
            Assert.IsTrue(w.CanVectorCast(billy), "Red 2 W must keep vector shatter.");

            // Vector Q completes on the exact same tick (no Casting windup) and bounces +Y onto sideTarget with QuickdrawQDamageMult (0.85x).
            float expectedRicochetDmg = billy.Agility * q.RicochetAgiMult * BillyTalents.QuickdrawQDamageMult * (1f - sideTarget.MagicResistance);
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(400f, 0f), MathF.PI * 0.5f)));
            Assert.IsNull(billy.Casting, "Zero cast point Q must execute immediately with no cast windup.");
            Assert.IsNotNull(sim.ProjectileOf(billy, q), "Zero cast point Q must spawn its bullet immediately.");
            Assert.AreEqual(3.0f, q.CooldownRemaining, 1e-3f, "Outside stance, Q keeps its normal 3.0 s cooldown.");
            Run(sim, 0.5);
            Assert.AreEqual(expectedRicochetDmg, 2000f - sideTarget.Health, 1.5f,
                "Outside stance, instant Red 2 Q ricochet must apply QuickdrawQDamageMult (0.85x).");

            // 2. Instant W (0 s cast point) deals 70% damage and reduces D-pellet stun from 0.30 s to 0.15 s per pellet.
            var simBase = new Simulation();
            var bBase = simBase.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eBase = simBase.Spawn(1, new Vector2(445f, 0f), 4000f, 300f, Loadouts.Proto);
            Assert.IsTrue(simBase.Apply(bBase, Order.Cast(3, Vector2.Zero))); // arm D
            Assert.IsTrue(simBase.Apply(bBase, Order.CastVector(1, new Vector2(400f, 0f), 0f)));
            Run(simBase, 0.65);
            float baseWDmg = 4000f - eBase.Health;

            var simQd = new Simulation();
            var bQd = simQd.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var eQd = simQd.Spawn(1, new Vector2(445f, 0f), 4000f, 300f, Loadouts.Proto);
            UnlockRed2(simQd, bQd);
            Assert.IsTrue(simQd.Apply(bQd, Order.Cast(3, Vector2.Zero))); // arm D
            Assert.IsTrue(simQd.Apply(bQd, Order.CastVector(1, new Vector2(400f, 0f), 0f)));
            Assert.IsNull(bQd.Casting, "Zero cast point W must execute immediately with no cast windup.");
            var qdWProj = simQd.ProjectileOf(bQd, BillyW.Of(bQd));
            Assert.IsNotNull(qdWProj, "Zero cast point W must spawn primary shell immediately.");
            Assert.AreEqual(BillyW.Of(bQd).Speed * BillyTalents.QuickdrawWSpeedMult, qdWProj.Speed, 1e-2f,
                "Red 2 W primary bullet must travel faster (QuickdrawWSpeedMult).");
            Run(simQd, 0.30);
            float qdWDmg = 4000f - eQd.Health;
            Assert.AreEqual(baseWDmg * BillyTalents.QuickdrawWDamageMult, qdWDmg, 2.0f,
                "Red 2 W must apply QuickdrawWDamageMult (0.70x) for balance.");

            var slow = BillyTripleShotSlowModifier.Of(eQd);
            Assert.IsNotNull(slow);
            Assert.GreaterOrEqual(slow.Stacks, 2);
            StunModifier stun = null;
            for (int i = 0; i < eQd.Modifiers.Count; i++)
                if (eQd.Modifiers[i] is StunModifier sm) { stun = sm; break; }
            Assert.IsNotNull(stun, "D-empowered Red 2 W pellets must still stun.");
            Assert.LessOrEqual(stun.Remaining, BillyTalents.QuickdrawWDStunPerPellet * slow.Stacks + 0.05f,
                "Red 2 W+D pellet stun must cap at 0.15 s per pellet (max 0.45 s).");
        }

        [Test]
        public void Red2_Quickdraw_ETargetEntersStanceWithFastReducedNonRicochetQ_ExitsOnMoveAndPreventsQCooldownReset()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 300f, Loadouts.Proto);
            var sideDummy = sim.Spawn(1, new Vector2(400f, 220f), 4000f, 300f, Loadouts.Proto);
            UnlockRed2(sim, billy);

            var q = BillyQ.Of(billy);
            var e = BillyE.Of(billy);
            var d = BillyD.Of(billy);

            Assert.IsTrue(e.AllowsOptionalUnitTarget(billy));
            Assert.AreEqual(BillyTalents.QuickdrawETargetRange, e.RangeHintFor(billy), 1e-3f);
            Assert.AreEqual(BillyTalents.QuickdrawETargetRange, e.AmbientRangeHintFor(billy), 1e-3f);
            Assert.AreEqual(e.DashDistance, e.InnerRangeHintFor(billy), 1e-3f);

            // Ground E must NOT enter stance.
            Assert.IsTrue(sim.Apply(billy, Order.Cast(2, new Vector2(400f, 0f))));
            Run(sim, 0.5);
            Assert.IsFalse(e.InStance, "Ground-targeted E must not enter Quickdraw stance.");
            Assert.IsFalse(e.StancePending);
            e.CooldownRemaining = 0f;
            billy.Position = Vector2.Zero;

            // Ward target must be rejected by CanTarget.
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, new Vector2(200f, 0f))));
            Run(sim, 0.35);
            var ward = sim.Units.First(u => u.Kind == UnitKind.Ward && u.Team == 1);
            Assert.IsFalse(e.IsValidTarget(sim, billy, CastTarget.On(ward)), "Targeted E must reject wards.");

            // Measure normal primary Q damage first (with E buff inactive, then compare with E buff active).
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero))); // arm D (6 bullets)
            Assert.IsTrue(d.Armed);
            // Put Q on cooldown first to verify stance lets Billy shoot immediately without resetting normal Q CD on early exit!
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(-400f, 0f), 0f)));
            Assert.AreEqual(3.0f, q.CooldownRemaining, 1e-3f);
            Assert.AreEqual(5, d.Bullets, "Normal Q under D spends 1 bullet.");

            // Targeted E on enemy at (400, 0): jumps back along -X (spending 1 bullet for E fan -> 4 bullets) and enters stance on landing.
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.15);
            Assert.IsTrue(e.StancePending, "Mid-dash targeted E must flag StancePending.");
            Assert.Less(billy.Position.X, -50f, "Targeted E must backdash away from the target.");

            Run(sim, 0.35);
            Assert.IsFalse(e.StancePending);
            Assert.IsTrue(e.InStance, "Landing from targeted E must enter Quickdraw stance.");
            Assert.Greater(e.StanceRemaining, BillyTalents.QuickdrawStanceMaxDuration - 0.3f);
            Assert.Greater(e.SavedNormalQCooldown, 2.0f, "Pre-stance normal Q cooldown must be preserved for early exit.");
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-3f, "Entering stance must make stance Q immediately usable.");
            Assert.IsFalse(q.CanVectorCast(billy), "Stance Q must disable vector drag for instant rapid fire.");
            Assert.AreEqual(BillyTalents.QuickdrawStanceQCooldown, q.EffectiveCooldown(billy), 1e-4f);
            Assert.AreEqual(0, q.EffectiveCombatLevel(billy), "Stance Q must have weak combat LVL 0.");
            Assert.IsTrue(q.HasCombatLevelFor(billy), "Stance Q must still show its LVL 0 combat badge.");
            int bulletsInStance = d.Bullets;

            // Fire stance Q at enemy (passing vector angle +90 deg toward sideDummy to verify NO ricochet occurs).
            // Immediately move AFTER firing so the bullet hits AFTER Billy exits stance: damage must STILL be 55% stance damage!
            float hpBeforeStanceQ = enemy.Health;
            float expectedStanceDmg = billy.Agility * q.EffectivePrimaryAgiMult(billy) * BillyTalents.QuickdrawStanceQDamageMult
                * (1f - enemy.MagicResistance);
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, enemy.Position, MathF.PI * 0.5f)));
            Assert.AreEqual(BillyTalents.QuickdrawStanceQCooldown, q.CooldownRemaining, 1e-3f, "Stance Q must apply 0.1 s cooldown between shots.");
            Assert.IsFalse(sim.Apply(billy, Order.Cast(0, enemy.Position)), "Stance Q must not fire twice on the same tick during its 0.1 s cooldown.");
            Assert.AreEqual(bulletsInStance, d.Bullets, "Stance Q must not spend D bullets since it does not ricochet.");
            var stanceProj = sim.ProjectileOf(billy, q);
            Assert.IsNotNull(stanceProj);
            Assert.AreEqual(BillyQ.VariantStance, stanceProj.Variant);
            Assert.AreEqual(0, stanceProj.Params.Level, "Stance Q projectile must be LVL 0.");
            Assert.IsTrue(stanceProj.Params.CollideWithAttacks, "Stance Q LVL 0 projectile must participate in clashes/blocks.");

            // Casting D or F or W while in stance keeps stance; moving immediately exits stance and moves Billy!
            Assert.IsTrue(sim.Apply(billy, Order.Cast(4, Vector2.Zero))); // Reload F
            Assert.IsTrue(e.InStance, "Reload F must not break Quickdraw stance.");
            Assert.IsTrue(sim.Apply(billy, Order.Move(billy.Position + new Vector2(0f, 300f))));
            Assert.IsFalse(e.InStance, "Move order must immediately exit Quickdraw stance.");
            Assert.IsTrue(billy.MoveTarget.HasValue, "Move order that exits stance must still execute movement.");
            Assert.AreEqual(3.0f, q.CooldownRemaining, 1e-2f, "Exiting stance after firing puts Q on normal 3.0 s cooldown.");
            Assert.AreEqual(1, q.EffectiveCombatLevel(billy), "Outside stance, normal Q returns to LVL 1.");

            Run(sim, 0.35);
            float stanceDealt = hpBeforeStanceQ - enemy.Health;
            Assert.AreEqual(expectedStanceDmg, stanceDealt, 1.5f,
                "In-flight stance Q bullet must deal 55% primary Q damage even if Billy exited stance before impact.");
            Assert.AreEqual(4000f, sideDummy.Health, 0.1f, "Stance Q must not ricochet onto sideDummy.");

            // Verify 0.1 s-cooldown rapid 6-shot fanning inside stance + auto-exit & normal Q CD on the 6th shot!
            e.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            billy.MoveTarget = null;
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.50);
            Assert.IsTrue(e.InStance);
            Assert.AreEqual(0f, e.AmbientRangeHintFor(billy), 1e-3f, "Ambient E range ring hides while in stance.");
            Assert.AreEqual(BillyTalents.QuickdrawStanceMaxShots, e.StanceShotsRemaining);
            Assert.AreEqual((BillyTalents.QuickdrawStanceMaxShots, BillyTalents.QuickdrawStanceMaxShots), q.SlotCounter(billy));
            Assert.AreEqual((BillyTalents.QuickdrawStanceMaxShots, BillyTalents.QuickdrawStanceMaxShots), e.SlotCounter(billy));

            for (int shot = 1; shot <= BillyTalents.QuickdrawStanceMaxShots; shot++)
            {
                Assert.IsTrue(e.InStance, $"Stance must remain active before shot {shot}.");
                Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)), $"Stance shot {shot} must fire once 0.1 s CD expires.");
                if (shot < BillyTalents.QuickdrawStanceMaxShots)
                {
                    Assert.IsTrue(e.InStance, $"Stance must remain active after shot {shot} of 6.");
                    Assert.AreEqual(BillyTalents.QuickdrawStanceMaxShots - shot, e.StanceShotsRemaining);
                    Assert.AreEqual(BillyTalents.QuickdrawStanceQCooldown, q.CooldownRemaining, 1e-4f, "Q must apply 0.1 s CD between stance shots.");
                    Assert.IsFalse(sim.Apply(billy, Order.Cast(0, enemy.Position)), "Stance Q must stay blocked during 0.1 s CD.");
                    Run(sim, BillyTalents.QuickdrawStanceQCooldown + 0.02);
                }
            }
            Assert.IsFalse(e.InStance, "Firing the 6th stance shot must automatically exit Quickdraw stance.");
            Assert.AreEqual(0, e.StanceShotsRemaining);
            Assert.AreEqual((0, 0), q.SlotCounter(billy));
            Assert.AreEqual(3.0f, q.CooldownRemaining, 1e-2f, "Finishing 6th stance shot must put normal Q on 3.0 s CD to prevent accidental 7th full Q.");

            // Verify LVL 0 stance bullets are blocked by LVL 1 frontal shield and lose clashes to LVL 1 dashes.
            e.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            billy.MoveTarget = null;
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(450f, 0f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.50);
            Assert.IsTrue(e.InStance);
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 2f, angle: 180f, ParryKind.None);
            float shieldedHp = enemy.Health;
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            Run(sim, 0.20);
            Assert.AreEqual(shieldedHp, enemy.Health, 1e-3f, "LVL 0 EQ stance bullet must be blocked by LVL 1 shield.");

            var dashParams = new DashParams
            {
                Duration = 0.5f,
                HitRadius = 90f,
                CollisionRadius = 90f,
                Level = 1,
                NoUnitHits = true,
            };
            enemy.Position = new Vector2(500f, 0f);
            sim.StartDash(enemy, enemy.Abilities[0], billy.Position, 1200f, dashParams);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));
            Run(sim, 0.15);
            Assert.IsNotNull(enemy.Dash, "LVL 0 EQ stance bullet must lose clash to LVL 1 dash without stopping it.");
            Assert.AreEqual(shieldedHp, enemy.Health, 1e-3f, "LVL 0 EQ stance bullet losing clash must not damage LVL 1 dasher.");
            Run(sim, 0.45);
            e.CancelActive(sim, billy);

            // Exiting stance with 0 shots fired while Q was ready before E must leave Q ready (no penalty); while Q was on CD must restore SavedNormalQCooldown!
            e.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.50);
            Assert.IsTrue(e.InStance);
            Assert.IsTrue(sim.Apply(billy, Order.Move(billy.Position + new Vector2(0f, 200f))));
            Assert.IsFalse(e.InStance);
            Assert.AreEqual(0f, q.CooldownRemaining, 1e-3f, "Exiting stance without firing any shot must keep ready Q ready.");

            e.CooldownRemaining = 0f;
            billy.MoveTarget = null;
            billy.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(-400f, 0f), 0f)));
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.50);
            Assert.IsTrue(e.InStance);
            Assert.IsTrue(sim.Apply(billy, Order.Move(billy.Position + new Vector2(0f, 200f))));
            Assert.Greater(q.CooldownRemaining, 2.0f, "Exiting stance without firing must restore pre-stance normal Q cooldown (no CD-reset exploit).");

            // Timeout also exits stance if Billy stands still without shooting all 6 rounds.
            e.CooldownRemaining = 0f;
            q.CooldownRemaining = 0f;
            billy.MoveTarget = null;
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(500f, 0f);
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.50);
            Assert.IsTrue(e.InStance);
            Run(sim, BillyTalents.QuickdrawStanceMaxDuration + 0.10f);
            Assert.IsFalse(e.InStance, "Quickdraw stance must expire cleanly after QuickdrawStanceMaxDuration (3.2 s).");

            // Being stunned mid-dash prevents entering stance on dash finish.
            e.CooldownRemaining = 0f;
            billy.Position = Vector2.Zero;
            enemy.Position = new Vector2(400f, 0f);
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.15);
            Assert.IsTrue(e.StancePending);
            sim.ApplyModifier<StunModifier>(billy, enemy, 0.5f);
            Run(sim, 0.25);
            Assert.IsFalse(e.StancePending);
            Assert.IsFalse(e.InStance, "Stunning Billy during targeted E backdash must prevent entering stance.");
        }

        [Test]
        public void Red2_Quickdraw_RIgnoresRegularStun_BlocksEarlyReleaseWhileStunned_StillCancelsOnSilenceOrStrongStun()
        {
            // 1. Regular stun during R cast windup AND during R channel does NOT cancel R; early release while stunned is ignored; volley still fires at 2.0 s.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
                UnlockRed2(sim, billy);
                var r = BillyR.Of(billy);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, enemy.Position)));
                Run(sim, 0.10); // during 0.3 s cast windup
                sim.ApplyModifier<StunModifier>(billy, enemy, 0.4f);
                Run(sim, 0.30);
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage, "Regular stun during R cast windup must not cancel Red 2 R.");

                Run(sim, 0.40); // past 0.3 s cancel grace
                sim.ApplyModifier<StunModifier>(billy, enemy, 1.8f); // covers rest of 2.0 s channel
                Run(sim, 0.15);
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage, "Regular stun during R channel must not cancel Red 2 R.");
                Assert.IsTrue(sim.Apply(billy, Order.Move(new Vector2(-200f, 0f))));
                Assert.AreEqual(HighnoonStage.Channeling, r.Stage, "Manual early release must be blocked while Billy is stunned.");

                // Wait for full 2.0 s channel + fire delay: volley fires automatically through regular stun!
                Run(sim, 1.9);
                Assert.Less(enemy.Health, 1700f, "Red 2 Highnoon must finish channeling and fire full volley through regular stun.");
            }

            // 2. Silence still cancels Red 2 R with zero shots.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
                UnlockRed2(sim, billy);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, enemy.Position)));
                Run(sim, 0.6);
                Assert.AreEqual(HighnoonStage.Channeling, BillyR.Of(billy).Stage);
                sim.ApplyModifier<KiritsuguBulletModifier>(billy, enemy, 1.0f);
                Run(sim, 0.1);
                Assert.AreEqual(HighnoonStage.None, BillyR.Of(billy).Stage, "Silence must still cancel Red 2 R.");
                Run(sim, 0.6);
                Assert.AreEqual(2000f, enemy.Health, 0.1f);
            }

            // 3. Strong undispellable combo stun still cancels Red 2 R with zero shots.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 300f, Loadouts.Ikki);
                UnlockRed2(sim, billy);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(5, enemy.Position)));
                Run(sim, 0.6);
                Assert.AreEqual(HighnoonStage.Channeling, BillyR.Of(billy).Stage);
                sim.ApplyModifier<LiShuwenComboHoldModifier>(billy, enemy, 1.0f);
                Run(sim, 0.1);
                Assert.AreEqual(HighnoonStage.None, BillyR.Of(billy).Stage, "Strong undispellable stun must still cancel Red 2 R.");
                Run(sim, 0.6);
                Assert.AreEqual(2000f, enemy.Health, 0.1f);
            }
        }

        [Test]
        public void Red2_Quickdraw_SnapshotRoundTripsPendingStanceActiveStanceSavedCooldownAndInFlightShot()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 300f, Loadouts.Proto);
            UnlockRed2(sim, billy);

            // Put Q on cooldown, then start targeted E so StancePending is active.
            Assert.IsTrue(sim.Apply(billy, Order.CastVector(0, new Vector2(-400f, 0f), 0f)));
            Assert.IsTrue(sim.Apply(billy, Order.CastOn(2, enemy.Id, enemy.Position)));
            Run(sim, 0.15);
            Assert.IsTrue(BillyE.Of(billy).StancePending);

            var snapPending = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snapPending);
            CollectionAssert.AreEqual(snapPending, Snapshot(mirror), "StancePending snapshot must round-trip identically.");
            Assert.IsTrue(BillyE.Of(mirror.GetUnit(billy.Id)).StancePending);

            // Finish dash into active stance + fire stance Q so InStance, StanceRemaining, SavedNormalQCooldown, and VariantStance are all active.
            Run(sim, 0.35);
            Assert.IsTrue(BillyE.Of(billy).InStance);
            Assert.IsTrue(sim.Apply(billy, Order.Cast(0, enemy.Position)));

            var snapActive = Snapshot(sim);
            Restore(mirror, snapActive);
            CollectionAssert.AreEqual(snapActive, Snapshot(mirror), "Active stance + VariantStance snapshot must round-trip identically.");
            var mirrorBilly = mirror.GetUnit(billy.Id);
            var mirrorE = BillyE.Of(mirrorBilly);
            Assert.IsTrue(mirrorE.InStance);
            Assert.AreEqual(5, mirrorE.StanceShotsRemaining, "Snapshot must preserve remaining stance shot count (5/6 after 1 shot).");
            Assert.AreEqual(BillyE.Of(billy).StanceRemaining, mirrorE.StanceRemaining, 1e-4f);
            Assert.AreEqual(BillyE.Of(billy).SavedNormalQCooldown, mirrorE.SavedNormalQCooldown, 1e-4f);
            var mirrorProj = mirror.ProjectileOf(mirrorBilly, BillyQ.Of(mirrorBilly));
            Assert.IsNotNull(mirrorProj);
            Assert.AreEqual(BillyQ.VariantStance, mirrorProj.Variant);
        }
    }
}
