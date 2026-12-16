using System;
using System.IO;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Application = UnityEngine.Application;

namespace Fbt.Core.Tests
{
    public class IkkiComboTests
    {
        Simulation sim;
        Unit ikki, enemy;
        IkkiCombo Combo => IkkiCombo.Of(ikki);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Ikki);
        }

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void ActivateBoost() { Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero))); Run(IkkiF.StanceTime + 0.05); }
        bool CastG() => sim.Apply(ikki, Order.Cast(12, Vector2.Zero));

        static byte[] Snapshot(Simulation world)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) world.WriteState(w);
            return ms.ToArray();
        }

        [Test]
        public void G_RequiresCombatBoost_AndRefreshesBoostDurationOnCastStart()
        {
            Assert.IsFalse(CastG(), "G must require active Combat Boost (F)");
            ActivateBoost();
            Run(10.0);
            float beforeRefresh = CombatBoostModifier.Of(ikki).Remaining;
            Assert.That(beforeRefresh, Is.LessThan(21f));

            Assert.IsTrue(CastG());
            Assert.That(CombatBoostModifier.Of(ikki).Remaining, Is.EqualTo(30f).Within(0.1f));
        }

        [Test]
        public void G_RefreshAfterExpiredBlinkCooldown_KeepsBlinkReady()
        {
            ActivateBoost();
            Run(10.0);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(0f, 500f))));
            Assert.AreEqual(new Vector2(0f, 500f), ikki.Position);
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsFalse(boost.BlinkReady);

            // Wait past the 8 s blink cooldown so BlinkReady is true with ~11.5 s boost remaining.
            Run(8.5);
            Assert.IsTrue(boost.BlinkReady);
            Assert.AreEqual(0f, boost.BlinkCooldownRemaining, 1e-4f);

            // Casting G refreshes Remaining to 30 s without re-locking blink for 18+ s.
            Assert.IsTrue(CastG());
            Assert.That(boost.Remaining, Is.EqualTo(30f).Within(0.1f));
            Assert.IsTrue(boost.BlinkReady);
            Assert.AreEqual(0f, boost.BlinkCooldownRemaining, 1e-4f);

            Run(Combo.CastTime + 0.05);
            var target = ikki.Position + new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(target)));
            Assert.AreEqual(target, ikki.Position);
        }

        [Test]
        public void G_RefreshDuringActiveBlinkCooldown_PreservesRemainingBlinkCooldown()
        {
            ActivateBoost();
            Run(10.0);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(new Vector2(0f, 500f))));
            var boost = CombatBoostModifier.Of(ikki);
            Assert.That(boost.BlinkCooldownRemaining, Is.EqualTo(8f).Within(0.05f));

            Run(3.0);
            float cdBefore = boost.BlinkCooldownRemaining;
            Assert.That(cdBefore, Is.EqualTo(5f).Within(0.1f));

            Assert.IsTrue(CastG());
            Assert.That(boost.Remaining, Is.EqualTo(30f).Within(0.1f));
            Assert.IsFalse(boost.BlinkReady);
            Assert.That(boost.BlinkCooldownRemaining, Is.EqualTo(cdBefore).Within(1e-4f));
        }

        [Test]
        public void Wtf_RecastingIkkiFWhileBlinkOnCooldown_ResetsBlinkReady()
        {
            sim.Wtf = true;
            sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f));
            ActivateBoost();
            var boost = CombatBoostModifier.Of(ikki);
            Assert.IsNotNull(boost);

            var firstDest = ikki.Position + new Vector2(0f, 400f);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(firstDest)));
            Assert.AreEqual(firstDest, ikki.Position);
            Assert.IsFalse(boost.BlinkReady);
            Assert.Greater(boost.BlinkCooldownRemaining, 7f);

            // In Rounds + Wtf without IkkiRelic, slot 4 stays IkkiF while boosted; recasting F resets blink.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Assert.IsInstanceOf<IkkiF>(ikki.Casting);
            Run(IkkiF.StanceTime + 0.05);

            Assert.IsTrue(boost.BlinkReady);
            Assert.AreEqual(0f, boost.BlinkCooldownRemaining, 1e-4f);
            var secondDest = ikki.Position + new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(secondDest)));
            Assert.AreEqual(secondDest, ikki.Position);
        }

        [Test]
        public void G_StartsCooldownOnCastStart_PreservesElapsedTimeOnExecute_AndBlocksStunAndKnockback()
        {
            ActivateBoost();
            Assert.IsTrue(CastG());
            Assert.That(Combo.CooldownRemaining, Is.EqualTo(500f).Within(0.05f));
            Assert.IsTrue(ikki.IsComboAnchored);

            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Assert.IsFalse(ikki.IsStunned, "combo cast window resists stun");
            var before = ikki.Position;
            sim.ApplyKnockback(ikki, enemy, Vector2.UnitX, 300f, 0.2f);
            Run(0.3);
            Assert.AreEqual(before, ikki.Position, "combo cast window resists forced movement");

            // Damage still lands during the 5 s cast.
            float dealt = sim.ApplyDamage(enemy, ikki, 500f);
            Assert.AreEqual(500f, dealt);

            Run(Combo.CastTime - 0.3 + 0.05);
            Assert.IsNull(ikki.Casting);
            Assert.IsNotNull(IkkiComboTimeSlowModifier.Of(ikki));
            Assert.That(Combo.CooldownRemaining, Is.EqualTo(495f).Within(0.2f));
        }

        [Test]
        public void G_PushesEnemyProjectilesAwayDuringCast()
        {
            ActivateBoost();
            IkkiD.Of(ikki).Radius = 0f;
            enemy.Position = new Vector2(800f, 0f);
            Assert.IsTrue(CastG());

            // Launch an enemy linear projectile and a tracking projectile straight at Ikki from outside PushRadius.
            var linear = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 1500f, 2f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: true), origin: new Vector2(650f, 0f));
            var tracking = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 9999f, 5f,
                ProjectileParams.Tracking(ikki.Id, radius: 40f, level: 1), origin: new Vector2(680f, 60f));

            Run(0.35);

            Assert.Greater(linear.Direction.X, 0.9f, "linear enemy projectile must be pushed outward");
            Assert.Greater(linear.Position.X, 450f, "linear enemy projectile must not reach Ikki");
            Assert.AreEqual(enemy.Team, linear.Team, "pushing does not flip projectile team ownership");

            Assert.AreEqual(-1, tracking.TargetUnitId, "tracking projectile loses homing lock when pushed");
            Assert.Greater(tracking.Direction.X, 0.8f, "tracking enemy projectile must be pushed outward");
            Assert.AreEqual(enemy.Team, tracking.Team);
        }

        [Test]
        public void G_PushesEnemiesOutDuringCast_AndAbortsOnDeath()
        {
            ActivateBoost();
            float startX = enemy.Position.X;
            Assert.IsTrue(CastG());
            Run(0.5);
            Assert.Greater(enemy.Position.X, startX + 100f, "nearby enemies are continuously pushed out");

            sim.ApplyDamage(enemy, ikki, 5000f);
            Assert.IsFalse(ikki.IsAlive);
            Assert.IsTrue(Combo.LastCastAborted);
            Assert.IsNull(IkkiComboTimeSlowModifier.Of(ikki));
            Assert.That(sim.GlobalTimeScale, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void G_SlowsGlobalTimeByMissingHealth_PinsIkkiClock_DrainsNonLethalHp_AndCapsAt50Or65WithCursedShura()
        {
            ActivateBoost();
            // Drop Ikki to 70% HP before activating G -> 30% missing HP -> ~30% global slow (below 50% cap).
            sim.ApplyDamage(enemy, ikki, 600f);
            Assert.IsTrue(CastG());
            Run(Combo.CastTime + 0.05);

            var slow = IkkiComboTimeSlowModifier.Of(ikki);
            Assert.IsNotNull(slow);
            Assert.IsTrue(ikki.HealingDisabled);
            Assert.That(slow.SlowPercent, Is.EqualTo(30f).Within(0.6f));
            Assert.That(ikki.TimeScale, Is.EqualTo(1f).Within(1e-4f), "Ikki's own clock stays pinned at 1x");
            Assert.That(enemy.TimeScale, Is.EqualTo(0.7f).Within(0.02f), "other units slow by global factor");

            // After 1 second on Ikki's clock, Ikki loses 1.5% max HP (30 HP) and slow increases.
            float hpBefore = ikki.Health;
            float slowBefore = slow.SlowPercent;
            Run(1.0);
            Assert.That(ikki.Health, Is.EqualTo(hpBefore - 30f).Within(1f));
            Assert.Greater(slow.SlowPercent, slowBefore);

            // Non-lethal drain at 1 HP caps base slow at 50%.
            sim.ApplyDamage(enemy, ikki, ikki.Health - 5f);
            Run(1.0);
            Assert.AreEqual(1f, ikki.Health);
            Assert.IsTrue(ikki.IsAlive);
            Assert.That(slow.SlowPercent, Is.EqualTo(50f).Within(0.5f));
            Assert.That(enemy.TimeScale, Is.EqualTo(0.50f).Within(0.01f));

            // With Red 2 (CursedShura), slow cap rises to 65%.
            sim.AddTalentCurrency(ikki, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.CursedShura));
            Run(0.1);
            Assert.That(slow.SlowPercent, Is.EqualTo(65f).Within(0.5f));
            Assert.That(enemy.TimeScale, Is.EqualTo(0.35f).Within(0.01f));
        }

        [Test]
        public void G_QHitReducesOtherCooldownsOncePerCast_WhileTimeSlowActive()
        {
            ActivateBoost();
            sim.ApplyDamage(enemy, ikki, 1000f);
            // Put E on cooldown (22 s) before starting G; cast E backward so marker doesn't interfere.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(-400f, 0f))));
            Assert.IsTrue(CastG());
            Run(Combo.CastTime + 0.05);

            // Spawn two fresh enemies right in front of Ikki to verify reduction happens once per Q.
            var e1 = sim.Spawn(1, ikki.Position + ikki.Facing * 100f, 2000f, 300f, Loadouts.Ikki);
            var e2 = sim.Spawn(1, ikki.Position + ikki.Facing * 120f, 2000f, 300f, Loadouts.Ikki);
            float eCdBefore = ikki.Abilities[2].CooldownRemaining;
            Assert.Greater(eCdBefore, 10f);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(IkkiQ.FromData().BoostedCastTime + 0.05);

            Assert.Less(e1.Health, 2000f);
            Assert.Less(e2.Health, 2000f);
            // E lost 3 s (plus ~0.29 s elapsed) — not 6 s.
            float eCdDropped = eCdBefore - ikki.Abilities[2].CooldownRemaining;
            Assert.That(eCdDropped, Is.InRange(3.15f, 3.6f));
        }

        [Test]
        public void G_ExpiryRemovesCombatBoostAndRestoresGlobalTimeScale()
        {
            ActivateBoost();
            sim.ApplyDamage(enemy, ikki, 1000f);
            Assert.IsTrue(CastG());
            Run(Combo.CastTime + 0.05);
            Assert.Less(sim.GlobalTimeScale, 0.6f);

            Run(Combo.BuffDuration + 0.1);
            Assert.IsNull(IkkiComboTimeSlowModifier.Of(ikki));
            Assert.IsNull(CombatBoostModifier.Of(ikki), "ending G also spends Combat Boost");
            Assert.That(sim.GlobalTimeScale, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(enemy.TimeScale, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void G_FFDoesNotInterruptTimeSlow_StillConsumesNonPermanentCombatBoost()
        {
            sim.AddTalentCurrency(ikki, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.ShuraMastery));
            ActivateBoost();
            sim.ApplyDamage(enemy, ikki, 1000f);
            Assert.IsTrue(CastG());
            Run(Combo.CastTime + 0.05);
            Assert.IsNotNull(IkkiComboTimeSlowModifier.Of(ikki));
            Assert.Less(sim.GlobalTimeScale, 1f);

            // Cast F-F (slot 4 swaps to IkkiFF while boosted); allow time in case enemy Ikki D slows the strike.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, new Vector2(800f, 0f))));
            Run(IkkiFF.WindupDuration + 1.5);
            Assert.IsNotNull(IkkiComboTimeSlowModifier.Of(ikki), "F-F must not interrupt Ikki G combo");
            Assert.IsNull(CombatBoostModifier.Of(ikki), "F-F still consumes non-permanent Combat Boost");
            Assert.Less(sim.GlobalTimeScale, 1f);
        }

        [Test]
        public void G_RoundTripsThroughSnapshots_PreservingTimeSlowAndCastState()
        {
            ActivateBoost();
            sim.ApplyDamage(enemy, ikki, 1000f);
            Assert.IsTrue(CastG());
            Run(Combo.CastTime + 1.2);

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(Snapshot(sim)))) mirror.ReadState(r);

            var mIkki = mirror.GetUnit(ikki.Id);
            var mEnemy = mirror.GetUnit(enemy.Id);
            var mSlow = IkkiComboTimeSlowModifier.Of(mIkki);
            Assert.IsNotNull(mSlow);
            Assert.That(mirror.GlobalTimeScale, Is.EqualTo(sim.GlobalTimeScale).Within(1e-4f));
            Assert.That(mIkki.TimeScale, Is.EqualTo(ikki.TimeScale).Within(1e-4f));
            Assert.That(mEnemy.TimeScale, Is.EqualTo(enemy.TimeScale).Within(1e-4f));
            Assert.AreEqual(IkkiComboTimeSlowModifier.Of(ikki).HealthLossTicks, mSlow.HealthLossTicks);
        }

        [Test]
        public void G_VfxEffectsLoadAndSimulateWithNoUnsupportedClassesOrUnreadFields()
        {
            const string vfxRoot = "Assets/Art/Vfx/Resources/vfx/";
            Func<string, ParticleSystemDefinition> loadDef = null;
            loadDef = p =>
            {
                string full = Path.Combine(Application.dataPath, "..", vfxRoot, p + ".txt");
                return File.Exists(full) ? new ParticleSystemDefinition(p, File.ReadAllText(full), loadDef) : null;
            };

            string ringsPath = "particles/main/heroes/ikki/ikki_g/ikki_g_rings2.vpcf";
            var ringsDef = loadDef(ringsPath);
            if (ringsDef == null) Assert.Ignore("Ikki G particles not imported.");
            Assert.IsEmpty(ringsDef.Unsupported, "ikki_g_rings2 should have no unsupported classes");
            Assert.AreEqual(1, ringsDef.Children.Count);
            Assert.IsEmpty(ringsDef.Children[0].Definition.Unsupported, "ikki_g_wind should have no unsupported classes");

            var ringsSys = new ParticleSystem(ringsDef, 1);
            for (int i = 0; i < 60; i++) ringsSys.Step(1f / 60f);
            Assert.Greater(ringsSys.Particles.Count, 0);
            Assert.Greater(ringsSys.Children[0].Particles.Count, 0);
            // NormalAlignToCP aligns ring normals to CP4 (-90 pitch -> Z-aligned normal, non-zero).
            Assert.Greater(ringsSys.Particles.Vectors(Field.Normal)[0].Length(), 0.9f);
            // StopAfterCPDuration stops emission after 5 s.
            for (int i = 0; i < 300; i++) ringsSys.Step(1f / 60f);
            Assert.IsTrue(ringsSys.EmissionStopped);

            string overlayPath = "particles/main/heroes/ikki/ikki_g/ikki_g_red_overlay.vpcf";
            var overlayDef = loadDef(overlayPath);
            Assert.IsEmpty(overlayDef.Unsupported);
            Assert.IsTrue(overlayDef.IsScreenSpaceEffect);
            var overlaySys = new ParticleSystem(overlayDef, 2);
            overlaySys.SetControlPoint(1, ControlPoint.At(Vector3.Zero));
            overlaySys.SetControlPoint(2, ControlPoint.At(new Vector3(10f, 0f, 0f)));
            overlaySys.Step(1f / 60f);
            Assert.AreEqual(1, overlaySys.Particles.Count);
            Assert.That(overlaySys.Particles.Floats(Field.LifeDuration)[0], Is.EqualTo(10f).Within(1e-3f));
            // Early EndCap smoothly fades alpha to 0 over 0.35 s before decaying.
            overlaySys.EndCap();
            for (int i = 0; i < 11; i++) overlaySys.Step(1f / 60f);
            Assert.AreEqual(1, overlaySys.Particles.Count);
            Assert.That(overlaySys.Particles.Floats(Field.Alpha)[0], Is.InRange(0.25f, 0.70f));
            for (int i = 0; i < 15; i++) overlaySys.Step(1f / 60f);
            Assert.AreEqual(0, overlaySys.Particles.Count);
        }
    }
}
