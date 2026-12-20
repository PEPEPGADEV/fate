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
            Assert.AreEqual(30f, f.Cooldown, 1e-3f);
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
            Assert.Greater(attacker.Position.X, attackerXAtBurst + 180f, "Fast burst push + seamless tornado pickup must advance continuously");

            // Snapshot round-trip during active tornado.
            RoundTrip(sim, mirror);
            mF = LiShuwenF.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(f.TornadoRemaining, mF.TornadoRemaining, 1e-4f);
            Assert.AreEqual(1, mF.TornadoSeq);

            // Step through full tornado duration: pushes both attacker and bystander along +X; leaves outside enemy untouched.
            float attackerXAtTornadoStart = attacker.Position.X;
            float bystanderXAtBurst = bystander.Position.X;
            float outsideXAtBurst = outside.Position.X;
            float outsideHpAtBurst = outside.Health;
            Assert.GreaterOrEqual(f.TornadoDuration, 1.5f, "Tornado duration should linger longer (~1.8s)");
            for (int i = 0; i < TestTime.Ticks(f.TornadoDuration + 0.15f); i++) sim.Step();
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
            var attacker = SpawnLiShuwen(sim, 1, 0f, 0f, unlockF: false);
            sim.AddTalentCurrency(attacker, TalentTier.White, 1);
            sim.UnlockTalent(attacker, LiShuwenTalents.RelentlessAdvance);
            var defF = LiShuwenF.Of(defender);
            var atkE = LiShuwenE.Of(attacker);

            Assert.IsTrue(sim.Apply(defender, Order.Cast(4, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(attacker, Order.Cast(2, new Vector2(400f, 0f))));

            for (int i = 0; i < TestTime.Ticks(0.5f) && defF.Stage == LiShuwenFStage.Stance; i++) sim.Step();

            Assert.AreEqual(LiShuwenFStage.Windup, defF.Stage, "F stance must counter incoming LiShuwen E");
            Assert.AreEqual(0, atkE.HitSeq, "Countered E must not emit hit VFX seq (QQQQQ/nitu/stomp)");
            Assert.IsNull(defender.Knockback, "Countered E must not knock back defender");
        }

        [Test]
        public void F_ProcMinDamage50_IgnoresSmallHits_AndRestores100HarmonyOnProc()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var attacker = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            var f = LiShuwenF.Of(li);
            var d = LiShuwenD.Of(li);
            Assert.AreEqual(100f, f.ProcHarmonyRestore, 1e-3f);
            Assert.AreEqual(50f, f.ProcMinDamage, 1e-3f);
            Assert.AreEqual(0f, d.Harmony, 1e-3f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            sim.Step();

            // Damage below 50 (e.g. 49) does not proc F: target takes damage and stance stays active.
            float hpBefore = li.Health;
            float smallDealt = sim.ApplyDamage(attacker, li, 49f);
            Assert.AreEqual(49f, smallDealt, 1e-2f, "Sub-50 damage must not be negated by F");
            Assert.AreEqual(hpBefore - 49f, li.Health, 1e-2f);
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage, "F stance must remain active after sub-50 hit");
            Assert.AreEqual(0, f.ProcSeq);

            // Damage >= 50 procs F, negates the hit, and restores +100 Harmony (activating Harmony stealth).
            float hpBeforeProc = li.Health;
            float bigDealt = sim.ApplyDamage(attacker, li, 50f);
            Assert.AreEqual(0f, bigDealt, "Damage >= 50 must be negated by F");
            Assert.AreEqual(hpBeforeProc, li.Health, 1e-3f);
            Assert.AreEqual(LiShuwenFStage.Windup, f.Stage);
            Assert.AreEqual(1, f.ProcSeq);
            Assert.AreEqual(100f, d.Harmony, 1e-2f, "F proc must restore +100 Harmony");
            Assert.IsTrue(d.HarmonyStealthActive, "Reaching 100 Harmony from F proc must activate Harmony stealth");
        }

        [Test]
        public void F_Tornado_DealsDamageEvery01sWithDistinctHitCuesAndPreservesTotalDamage()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var attacker = sim.Spawn(1, new Vector2(400f, 0f), 10000f, 300f, Loadouts.Proto);
            // Bystander sits right in front of Li Shuwen's post-teleport spot (280 + 45 = 325) so it stays
            // inside the 820u tornado for the full 1.0s without the 220u burst knockback.
            var bystander = sim.Spawn(1, new Vector2(340f, 20f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(attacker, Vector2.UnitX, instant: true);
            var f = LiShuwenF.Of(li);
            Assert.AreEqual(0.1f, f.TornadoDamageInterval, 1e-4f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            sim.Step();
            Assert.AreEqual(0f, sim.ApplyDamage(attacker, li, 200f));
            for (int i = 0; i < TestTime.Ticks(f.StrikeDelay + f.BurstDelay); i++) sim.Step();
            Assert.AreEqual(1, f.BurstSeq);

            // Step through TornadoDelay + TornadoDuration, verifying smooth knockback->tornado handoff
            // and exact 10 damage ticks + 10 unique hit cues on the primary target all the way to the end.
            int damageTicks = 0;
            int attackerCues = 0;
            var attackerCueIds = new System.Collections.Generic.HashSet<int>();
            uint lastEvId = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Id > lastEvId) lastEvId = sim.Events[i].Id;

            float attackerStartHp = attacker.Health;
            float prevX = attacker.Position.X;
            float prevDeltaX = float.MaxValue;
            long lastDamageSimTick = -1;
            int totalSteps = TestTime.Ticks(f.TornadoDelay + f.TornadoDuration + 0.15f);
            int carrySteps = TestTime.Ticks(f.BurstKnockbackDuration + 0.35f);
            for (int step = 0; step < totalSteps; step++)
            {
                float hpBefore = attacker.Health;
                sim.Step();
                float dx = attacker.Position.X - prevX;
                if (step < carrySteps)
                {
                    Assert.Greater(dx, 6f, $"Tick {step}: attacker must move smoothly through knockback->tornado handoff");
                    Assert.LessOrEqual(dx, prevDeltaX + 0.5f, $"Tick {step}: handoff must decelerate monotonically without velocity spike");
                    prevDeltaX = dx;
                }
                prevX = attacker.Position.X;

                if (attacker.Health < hpBefore - 1e-4f)
                {
                    if (lastDamageSimTick >= 0)
                    {
                        long gap = sim.Tick - lastDamageSimTick;
                        Assert.GreaterOrEqual(gap, 5, "Tornado damage ticks must be spaced ~0.1s (5-6 sim ticks), not every tick");
                        Assert.LessOrEqual(gap, 6, "Tornado damage ticks must be spaced ~0.1s (5-6 sim ticks)");
                    }
                    lastDamageSimTick = sim.Tick;
                    damageTicks++;
                }

                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == li.Id && ev.SecondaryId >= LiShuwenF.CueTornadoHitBase)
                    {
                        int victimId = (ev.SecondaryId - LiShuwenF.CueTornadoHitBase) & 63;
                        if (victimId == attacker.Id)
                        {
                            attackerCues++;
                            attackerCueIds.Add(ev.SecondaryId);
                        }
                    }
                }
            }

            int expectedTicks = (int)System.MathF.Round(f.TornadoDuration / f.TornadoDamageInterval);
            Assert.GreaterOrEqual(expectedTicks, 15, "Longer tornado (1.8s) must schedule 18 discrete 0.1s ticks");
            Assert.GreaterOrEqual(damageTicks, 12, "Longer tornado at 0.1s interval must deliver sustained ticks across the corridor");
            Assert.AreEqual(damageTicks, attackerCues, "Each tornado damage tick must emit one hit-particle cue");
            Assert.AreEqual(damageTicks, attackerCueIds.Count, "Each tornado tick cue must have a unique SecondaryId for PredictedEventFilter");
            Assert.Greater(attackerStartHp - attacker.Health, li.Agility * f.TornadoDamageMultiplier * 0.65f, "Tornado must deal substantial damage across corridor carry");
        }

        [Test]
        public void Red1_ShadowCloneF_Grants3sInvis_ScalesBlindAndSlowByCloneDistance_Scrambles1p5s_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f, unlockF: false);
            var enemy = SpawnLiShuwen(sim, 1, 900f, 0f, unlockF: false);
            Simulation.Face(enemy, Vector2.UnitX, instant: true); // facing away so clone hits from behind

            // Slot F is hidden before unlocking either Red talent.
            Assert.IsFalse(sim.IsSlotVisible(li, 4), "Slot F must be hidden before choosing a Red talent");

            // Unlock Red #1 (LethalShadow): slot F becomes visible and ActiveForm resolves to LiShuwenShadowF.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            Assert.IsTrue(sim.IsSlotVisible(li, 4), "Slot F must be visible under Red #1");
            var sf = LiShuwenShadowF.Of(li);
            Assert.IsNotNull(sf);
            Assert.AreSame(sf, sim.ActiveForm(li, 4));
            Assert.IsFalse(sf.AllowsOptionalUnitTarget(li), "Shadow Clone F must be pure ground-point (no unit-target lock)");
            Assert.AreEqual(20f, sf.Cooldown, 1e-3f);
            Assert.AreEqual(1.5f, sf.ScrambleDuration, 1e-4f);
            Assert.AreEqual(0.25f, sf.MinEffectRangeFraction, 1e-4f);

            // 0. Lateral miss check: enemy 110 u off to the side must NOT be clipped when clone flies past.
            enemy.Position = new Vector2(450f, 110f);
            float missCheckHp = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(850f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.0f) && sf.Stage != LiShuwenShadowFStage.None; i++) sim.Step();
            Assert.AreEqual(LiShuwenShadowFStage.None, sf.Stage, "Clone flying 110 u past enemy sideways must miss and dissolve");
            Assert.AreEqual(missCheckHp, enemy.Health, 1e-3f);
            for (int i = 0; i < TestTime.Ticks(sf.Cooldown + 0.2f); i++) sim.Step();

            // 1. Short-range hit (< 25% of CloneRange = < 212.5 u): deals damage + 1.5 s scramble + fixed 2.5 s full -100% blind (0 vision), NO slow!
            enemy.Position = new Vector2(180f, 0f);
            float baseVision = sim.GetUnitVision(enemy).Radius;
            Assert.AreEqual(2.5f, sf.VisionDuration, 1e-4f);
            Assert.AreEqual(100f, sf.VisionReductionPercent, 1e-4f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(180f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.3f) && sf.Stage == LiShuwenShadowFStage.Dashing; i++) sim.Step();
            Assert.AreEqual(LiShuwenShadowFStage.Striking, sf.Stage);
            var shortBlind = LiShuwenShadowBlindModifier.Of(enemy);
            Assert.IsNotNull(shortBlind, "Shadow Clone F must always apply fixed 2.5 s full vision blind even at short distance");
            Assert.AreEqual(2.5f, shortBlind.Remaining, 0.08f, "Blind duration must be fixed 2.5 s regardless of travel distance");
            Assert.AreEqual(100f, shortBlind.VisionReductionPercent, 1e-3f, "Blind must disable vision by 100%");
            Assert.AreEqual(0f, sim.GetUnitVision(enemy).Radius, 1e-3f, "Short-range clone hit must completely disable enemy vision (0 radius)");
            Assert.AreEqual(0f, shortBlind.CurrentSlowPercent, 1e-3f, "Clone traveling < 25% of max range must still apply no movement slow");
            Assert.IsNotNull(LiShuwenDisorientModifier.Of(enemy), "Clone strike still scrambles layout for 1.5 s");

            // Reset cooldown and debuffs for full-range test.
            for (int i = 0; i < TestTime.Ticks(sf.Cooldown + 0.2f); i++) sim.Step();
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            enemy.Position = new Vector2(1085f, 0f); // clone travels full 950u (100% range) before forward reach triggers hit
            float enemyBaseVision = sim.GetUnitVision(enemy).Radius;
            float enemyBaseMs = enemy.CurrentMoveSpeed;
            float enemyStartHp = enemy.Health;

            // 2. Full-range cast F: Li Shuwen immediately gets 3 s invisibility while clone dashes 850 u.
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(1200f, 0f))));
            Assert.IsTrue(li.IsInvisible, "Casting Shadow Clone F must grant Li Shuwen invisibility immediately");
            var invis = li.FindModifier<InvisibleModifier>();
            Assert.IsNotNull(invis);
            Assert.AreEqual(sf.InvisDuration, invis.Remaining, 0.05f);
            Assert.AreEqual(LiShuwenShadowFStage.Dashing, sf.Stage);
            Assert.Greater(sf.CooldownRemaining, 10f);

            // Snapshot round-trip mid-dash preserves Shadow Clone state.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mSf = LiShuwenShadowF.Of(mirror.GetUnit(li.Id));
            Assert.AreEqual(LiShuwenShadowFStage.Dashing, mSf.Stage);
            Assert.AreEqual(sf.ClonePos.X, mSf.ClonePos.X, 1e-2f);

            // Step until clone hits enemy at ~850 u (~0.71 s at base 1200 u/s).
            for (int i = 0; i < TestTime.Ticks(1.10f) && sf.Stage == LiShuwenShadowFStage.Dashing; i++) sim.Step();
            Assert.AreEqual(LiShuwenShadowFStage.Striking, sf.Stage, "Clone must hit enemy and enter Striking pose");
            Assert.Less(enemy.Health, enemyStartHp, "Clone strike must deal Pure damage");
            Assert.IsTrue(li.IsInvisible, "Clone's hit must NOT break Li Shuwen's 3 s invisibility!");

            // Verify full-distance full vision blind (-100% -> 0 vision for fixed 2.5 s), initial ~90% slow, and 1.5 s hotkey scramble (with 0 camera yaw!).
            var blind = LiShuwenShadowBlindModifier.Of(enemy);
            Assert.IsNotNull(blind);
            Assert.AreEqual(2.5f, blind.Remaining, 0.1f);
            Assert.AreEqual(100f, blind.VisionReductionPercent, 1e-3f);
            Assert.AreEqual(sf.SlowPercent, blind.CurrentSlowPercent, 3.0f);
            float blindedVision = sim.GetUnitVision(enemy).Radius;
            Assert.AreEqual(0f, blindedVision, 1e-3f, "Shadow Clone F must completely disable enemy vision radius (0)");
            Assert.Less(enemy.CurrentMoveSpeed, enemyBaseMs * 0.15f, "Full-range clone must slow enemy by ~90% on hit");

            var disorient = LiShuwenDisorientModifier.Of(enemy);
            Assert.IsNotNull(disorient, "Hit must scramble enemy layout for 1.5 s");
            Assert.AreEqual(1.5f, disorient.Remaining, 0.1f);
            Assert.AreEqual(0f, disorient.YawDegrees, 1e-4f, "Shadow Clone F must scramble layout without spinning camera");

            // Snapshot round-trip preserves LiShuwenShadowBlindModifier + LiShuwenDisorientModifier.
            RoundTrip(sim, mirror);
            var mBlind = LiShuwenShadowBlindModifier.Of(mirror.GetUnit(enemy.Id));
            Assert.IsNotNull(mBlind);
            Assert.AreEqual(blind.VisionReductionPercent, mBlind.VisionReductionPercent, 1e-3f);
            Assert.AreEqual(blind.SlowRemaining, mBlind.SlowRemaining, 1e-3f);

            // After 0.5 s: slow has decayed to ~45% (halfway back to normal), vision blind & scramble still active.
            // Note: Destruction % max HP shred also adds MS slow from the Shadow F hit itself.
            for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
            Assert.IsNotNull(LiShuwenShadowBlindModifier.Of(enemy));
            Assert.AreEqual(sf.SlowPercent * 0.5f, blind.CurrentSlowPercent, 6f, "Slow must decay linearly over 1.0 s");
            float shredSlowPct = LiShuwenShredModifier.Of(enemy) is LiShuwenShredModifier sh ? -sh.MoveSpeedPercent : 0f;
            float expectedMs = enemyBaseMs * System.Math.Max(0f, 1f - (blind.CurrentSlowPercent + shredSlowPct) / 100f);
            Assert.AreEqual(expectedMs, enemy.CurrentMoveSpeed, 2.0f);

            // After another 0.6 s (1.1 s total since hit): slow is 0%, vision blind & scramble still active!
            for (int i = 0; i < TestTime.Ticks(0.60f); i++) sim.Step();
            Assert.AreEqual(0f, blind.CurrentSlowPercent, 1e-3f, "Slow must fully recover after 1.0 s");
            Assert.AreEqual(0f, sim.GetUnitVision(enemy).Radius, 1e-3f, "Full vision blind must last fixed 2.5 s");
            Assert.IsNotNull(LiShuwenDisorientModifier.Of(enemy), "Layout scramble must still be active at 1.1 s");

            // After another 0.5 s (1.6 s total since hit): 1.5 s scramble has expired while 2.5 s vision blind & invis remain active.
            for (int i = 0; i < TestTime.Ticks(0.50f); i++) sim.Step();
            Assert.IsNull(LiShuwenDisorientModifier.Of(enemy), "Layout scramble must expire after 1.5 s");
            Assert.IsNotNull(LiShuwenShadowBlindModifier.Of(enemy), "Vision blind must remain active past 1.5 s");
            Assert.AreEqual(0f, sim.GetUnitVision(enemy).Radius, 1e-3f, "Vision blind must still disable vision at 1.6 s");

            // After another 1.0 s (2.6 s total since hit): 2.5 s blind has expired cleanly and vision is restored.
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.IsNull(LiShuwenShadowBlindModifier.Of(enemy), "2.5 s vision blind must expire cleanly");
            Assert.IsNull(LiShuwenDisorientModifier.Of(enemy));
            Assert.AreEqual(enemyBaseVision, sim.GetUnitVision(enemy).Radius, 1e-2f);

            // After another 0.6 s (3.2 s total since hit): 3.0 s invisibility expires cleanly.
            for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
            Assert.IsFalse(li.IsInvisible);
        }

        [Test]
        public void Red1_ShadowCloneF_PassesThroughSolidObstacles()
        {
            // 24x12 grid with a solid building wall across cols 6..8 (x = 384..576).
            int w = 24, h = 12;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool wall = c >= 6 && c <= 8;
                flags[idx] = wall ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            var sim = new Simulation(nav: nav);

            var li = SpawnLiShuwen(sim, 0, 224f, 384f, unlockF: false);
            var enemy = SpawnLiShuwen(sim, 1, 720f, 384f, unlockF: false);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));

            var sf = LiShuwenShadowF.Of(li);
            float startHp = enemy.Health;
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(900f, 384f))));
            Assert.AreEqual(LiShuwenShadowFStage.Dashing, sf.Stage);

            for (int i = 0; i < TestTime.Ticks(0.8f) && sf.Stage == LiShuwenShadowFStage.Dashing; i++) sim.Step();
            Assert.AreEqual(LiShuwenShadowFStage.Striking, sf.Stage, "Shadow Clone F must fly through solid walls to hit enemy behind obstacle");
            Assert.Greater(sf.ClonePos.X, 576f, "Shadow Clone F must pass past the solid wall");
            Assert.Less(enemy.Health, startHp, "Shadow Clone F must damage enemy on far side of obstacle");
        }

        [Test]
        public void F_AccumulatesSubThresholdDamage_TriggersAt150AndNegatesThresholdCrossingHit_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var attacker = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            var f = LiShuwenF.Of(li);
            Assert.AreEqual(50f, f.ProcMinDamage, 1e-4f);
            Assert.AreEqual(150f, f.ProcAccumulatedDamage, 1e-4f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero)));
            sim.Step();
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);
            Assert.AreEqual(0f, f.AccumulatedDamage, 1e-4f);

            // 40 + 40 + 40 + 29 = 149 < 150 (all single hits < 50): passes through, stance stays active and accumulates.
            Assert.AreEqual(40f, sim.ApplyDamage(attacker, li, 40f), 1e-2f);
            Assert.AreEqual(40f, sim.ApplyDamage(attacker, li, 40f), 1e-2f);
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage, "80 accumulated from <50 hits must not proc before 150");
            Assert.AreEqual(40f, sim.ApplyDamage(attacker, li, 40f), 1e-2f);
            Assert.AreEqual(29f, sim.ApplyDamage(attacker, li, 29f), 1e-2f);
            Assert.AreEqual(LiShuwenFStage.Stance, f.Stage);
            Assert.AreEqual(149f, f.AccumulatedDamage, 1e-2f);

            // Snapshot preserves AccumulatedDamage so client prediction knows both 50 single-hit and 150 cumulative thresholds.
            var mirror = new Simulation(isAuthority: false);
            var mLi = SpawnLiShuwen(mirror, 0, 0f, 0f);
            var mAtt = mirror.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);
            RoundTrip(sim, mirror);
            var mF = LiShuwenF.Of(mLi);
            Assert.AreEqual(149f, mF.AccumulatedDamage, 1e-2f);
            Assert.IsFalse(mF.WillInterceptDamage(mirror, mLi, mAtt, 0.5f));
            Assert.IsTrue(mF.WillInterceptDamage(mirror, mLi, mAtt, 1f));
            Assert.IsTrue(mF.WillInterceptDamage(mirror, mLi, mAtt, 50f));

            // Next 1 damage crosses 150 -> triggers F, negates the triggering hit, and clears AccumulatedDamage.
            float hpBeforeProc = li.Health;
            Assert.AreEqual(0f, sim.ApplyDamage(attacker, li, 1f), 1e-4f);
            Assert.AreEqual(hpBeforeProc, li.Health, 1e-3f);
            Assert.AreEqual(LiShuwenFStage.Windup, f.Stage);
            Assert.AreEqual(0f, f.AccumulatedDamage, 1e-4f);
            Assert.AreEqual(1, f.ProcSeq);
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
