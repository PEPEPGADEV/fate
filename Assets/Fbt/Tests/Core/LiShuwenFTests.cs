using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenFTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y, bool unlockF = true)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            var u = sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
            if (unlockF)
            {
                sim.AddTalentCurrency(u, TalentTier.Red, 1);
                sim.UnlockTalent(u, LiShuwenTalents.GrandmasterFlow);
            }
            return u;
        }

        [Test]
        public void F_StanceExpiresAfter1sWithoutProc_AndStartsCooldown()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var f = LiShuwenF.Of(li);
            Assert.IsNotNull(f);
            Assert.AreEqual(4, Loadouts.Slots(Loadouts.LiShuwen)[4], "LiShuwen F must sit in slot F (index 4)");
            Assert.AreEqual(1.0f, f.StanceDuration, 1e-4f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);
            Assert.Greater(f.CooldownRemaining, 0f);
            Assert.Greater(f.ActiveWindowFraction(sim, li, out float rem), 0.9f);
            Assert.Greater(rem, 0.9f);

            for (int i = 0; i < TestTime.Ticks(0.9f); i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage, "Counter stance should stay active until 1.0s");

            for (int i = 0; i < TestTime.Ticks(0.2f); i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.None, f.Stage, "Counter stance should end after 1.0s");
        }

        [Test]
        public void F_CounterProc_NegatesHit_TeleportsBehind_FreezesOnStrike_AndPushesAllEnemiesWith1sTornado()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var attacker = sim.Spawn(1, new Vector2(500f, 0f), 10000f, 300f, Loadouts.Proto);
            var bystander = sim.Spawn(1, new Vector2(820f, 30f), 10000f, 300f, Loadouts.Proto);
            var outside = sim.Spawn(1, new Vector2(700f, 450f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(attacker, Vector2.UnitX, instant: true);

            var f = LiShuwenF.Of(li);
            float liStartHp = li.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            sim.Step();

            // Incoming hit during stance is negated (damage, same-tick stun, and same-tick knockback).
            float dealt = sim.ApplyDamage(attacker, li, 450f);
            sim.ApplyModifier<StunModifier>(li, attacker, 2f);
            sim.ApplyKnockback(li, attacker, -Vector2.UnitX, 300f, 0.2f);
            Assert.AreEqual(0f, dealt, "Counter must negate triggering damage");
            Assert.AreEqual(liStartHp, li.Health, 1e-3f);
            Assert.IsFalse(li.IsStunned, "Counter proc must prevent same-tick stun");
            Assert.IsNull(li.Knockback, "Counter proc must prevent same-tick knockback");
            Assert.IsFalse(li.IsComboProtected, "Counter must block the triggering hit without granting invulnerability");
            Assert.IsFalse(li.IsProtected, "Counter must not grant invulnerability");
            Assert.IsTrue(attacker.IsStunned, "Counter proc must stop/stun the attacker immediately");
            Assert.AreEqual(LiShuwenFStage.Windup, f.Stage);
            Assert.AreEqual(1, f.ProcSeq);
            Assert.AreEqual(sim.Tick, li.LastTeleportTick);
            Assert.AreEqual(attacker.Position.X - f.BehindOffset, li.Position.X, 1e-2f, "Must teleport behind attacker");
            Assert.Greater(li.Facing.X, 0.99f, "Must face attacker's back");

            // Step 0.30s -> strike hits and freezes attacker while Li Shuwen keeps ticking normally.
            float attackerHpBeforeStrike = attacker.Health;
            int strikeTicks = TestTime.Ticks(f.StrikeDelay);
            for (int i = 0; i < strikeTicks; i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.FrozenHold, f.Stage);
            Assert.AreEqual(1, f.StrikeSeq);
            Assert.Less(attacker.Health, attackerHpBeforeStrike);
            Assert.AreEqual(0.0001f, attacker.BaseTimeScale, 1e-5f, "Strike must freeze enemy clock");
            Assert.AreEqual(1f, li.TimeScale, 1e-4f, "Li Shuwen must continue at normal speed while enemy is frozen");

            // Snapshot round-trip during FrozenHold preserves stage and frozen target.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mF = LiShuwenF.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(LiShuwenFStage.FrozenHold, mF.Stage);
            Assert.AreEqual(attacker.Id, mF.FrozenTargetId);

            // Step 0.60s -> unfreezes attacker, applies fast burst knockback FIRST, then schedules tornado after TornadoDelay.
            float attackerHpBeforeBurst = attacker.Health;
            int burstTicks = TestTime.Ticks(f.BurstDelay);
            for (int i = 0; i < burstTicks; i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.None, f.Stage, "Li Shuwen should be free to act once burst hits");
            Assert.AreEqual(1, f.BurstSeq);
            Assert.AreEqual(0, f.TornadoSeq, "Tornado must spawn after the burst knockback, not on the same tick");
            Assert.AreEqual(0f, f.TornadoRemaining, 1e-4f);
            Assert.Greater(f.TornadoDelayRemaining, 0f);
            Assert.AreEqual(1f, attacker.BaseTimeScale, 1e-4f, "Attacker must unfreeze at burst");
            Assert.Less(attacker.Health, attackerHpBeforeBurst);
            Assert.IsNotNull(attacker.Knockback, "Burst must apply fast initial knockback");

            // Snapshot round-trip during TornadoDelayRemaining.
            RoundTrip(sim, mirror);
            mF = LiShuwenF.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(f.TornadoDelayRemaining, mF.TornadoDelayRemaining, 1e-4f);
            Assert.AreEqual(0, mF.TornadoSeq);

            // Step through TornadoDelay & knockback handoff: target must advance every tick with zero stall gap.
            float attackerXAtBurst = attacker.Position.X;
            float prevX = attacker.Position.X;
            int handoffTicks = TestTime.Ticks(f.BurstKnockbackDuration + 0.08f);
            for (int i = 0; i < handoffTicks; i++)
            {
                sim.Step();
                Assert.Greater(attacker.Position.X, prevX, $"Tick {i}: burst knockback -> tornado handoff must not stall");
                prevX = attacker.Position.X;
            }
            Assert.AreEqual(1, f.TornadoSeq);
            Assert.Greater(f.TornadoRemaining, 0.85f);
            Assert.Greater(attacker.Position.X, attackerXAtBurst + 220f, "Fast burst push + seamless tornado pickup must advance continuously");

            // Snapshot round-trip during active tornado.
            RoundTrip(sim, mirror);
            mF = LiShuwenF.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(f.TornadoRemaining, mF.TornadoRemaining, 1e-4f);
            Assert.AreEqual(1, mF.TornadoSeq);

            // Step through 1.0s tornado: pushes both attacker and bystander along +X; leaves outside enemy untouched.
            float attackerXAtTornadoStart = attacker.Position.X;
            float bystanderXAtBurst = bystander.Position.X;
            float outsideXAtBurst = outside.Position.X;
            float outsideHpAtBurst = outside.Health;
            for (int i = 0; i < TestTime.Ticks(1.1f); i++) sim.Step();
            Assert.AreEqual(0f, f.TornadoRemaining, 1e-4f);
            Assert.Greater(attacker.Position.X, attackerXAtTornadoStart + 400f, "Tornado must push primary target further along +X");
            Assert.Greater(bystander.Position.X, bystanderXAtBurst + 300f, "Tornado must push any enemy in corridor");
            Assert.AreEqual(outsideXAtBurst, outside.Position.X, 1e-3f, "Enemy outside tornado corridor must not be pushed");
            Assert.AreEqual(outsideHpAtBurst, outside.Health, 1e-3f);
        }

        [Test]
        public void F_UnfreezesEnemy_IfLiShuwenDiesOrRoundResetsDuringFrozenHold()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var attacker = sim.Spawn(1, new Vector2(400f, 0f), 10000f, 300f, Loadouts.Proto);
            var f = LiShuwenF.Of(li);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            sim.Step();
            Assert.AreEqual(0f, sim.ApplyDamage(attacker, li, 200f));
            for (int i = 0; i < TestTime.Ticks(f.StrikeDelay); i++) sim.Step();
            Assert.AreEqual(LiShuwenFStage.FrozenHold, f.Stage);
            Assert.AreEqual(0.0001f, attacker.BaseTimeScale, 1e-5f);

            f.OnRoundReset(sim, li);
            Assert.AreEqual(LiShuwenFStage.None, f.Stage);
            Assert.AreEqual(-1, f.FrozenTargetId);
            Assert.AreEqual(1f, attacker.BaseTimeScale, 1e-4f, "Round reset must restore frozen target's time scale");
        }

        [Test]
        public void F_CounteringLiShuwenE_SuppressesEHitSeqAndKnockback()
        {
            var sim = new Simulation();
            var defender = SpawnLiShuwen(sim, 0, 200f, 0f);
            var attacker = SpawnLiShuwen(sim, 1, 0f, 0f);
            var defF = LiShuwenF.Of(defender);
            var atkE = LiShuwenE.Of(attacker);

            Assert.IsTrue(sim.Apply(defender, Order.Cast(4, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(attacker, Order.Cast(2, new Vector2(400f, 0f))));

            for (int i = 0; i < TestTime.Ticks(0.5f) && defF.Stage == LiShuwenFStage.Stance; i++) sim.Step();

            Assert.AreEqual(LiShuwenFStage.Windup, defF.Stage, "F stance must counter incoming LiShuwen E");
            Assert.AreEqual(0, atkE.HitSeq, "Countered E must not emit hit VFX seq (QQQQQ/nitu/stomp)");
            Assert.IsNull(defender.Knockback, "Countered E must not knock back defender");
        }

        static void RoundTrip(Simulation src, Simulation dst)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                src.WriteState(w, includeHistory: false);
            ms.Position = 0;
            using var r = new BinaryReader(ms);
            dst.ReadState(r);
        }
    }
}
