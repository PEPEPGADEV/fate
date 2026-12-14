using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenBalanceTests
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
                src.WriteState(w, includeHistory: false);
            ms.Position = 0;
            using (var r = new BinaryReader(ms))
                dst.ReadState(r);
        }

        [Test]
        public void BaseMoveSpeed350_DestructionGrantsPlus2MsAnd03StatsPerPoint_AndRespectsBreak()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 20000f, 300f, Loadouts.Proto);
            var d = LiShuwenD.Of(li);

            Assert.AreEqual(350f, li.MoveSpeed, 1e-3f, "Li Shuwen base MS must be 350");
            Assert.AreEqual(350f, li.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(2.0f, d.DestructionMoveSpeedPerPoint, 1e-4f);
            Assert.AreEqual(0.15f, d.DestructionStatsPerPoint, 1e-4f);
            Assert.AreEqual(3.75f, d.DestructionGainPer100Damage, 1e-4f);
            Assert.AreEqual(1.25f, d.DestructionLossPer100DamageTaken, 1e-4f);
            Assert.AreEqual(50, d.Red1ShredMaxStacks);
            Assert.AreEqual(1.0f, d.Red1ShredMoveSpeedPercentPerTick, 1e-4f);
            Assert.AreEqual(1.0f, d.Red1ShredTurnRatePercentPerTick, 1e-4f);

            // Build 50 Destruction (1333.33 damage dealt at 3.75 per 100 dmg) -> +100 MS (450 total) and +7.5 to all stats.
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, (50f / 3.75f * 100f) / (1f - enemy.MagicResistance));
            Assert.AreEqual(50f, d.Destruction, 0.2f);
            Assert.AreEqual(350f + d.Destruction * 2.0f, li.CurrentMoveSpeed, 0.5f);
            Assert.AreEqual(li.BaseStrength + d.Destruction * 0.15f, li.Strength, 0.1f);
            Assert.AreEqual(li.BaseAgility + d.Destruction * 0.15f, li.Agility, 0.1f);
            Assert.AreEqual(li.BaseIntelligence + d.Destruction * 0.15f, li.Intelligence, 0.1f);

            // Passive break disables Destruction MS & all-stats bonus (KiritsuguBulletModifier applies -99% MS, so 350 * 0.01 = 3.5 instead of 450 * 0.01).
            sim.ApplyModifier<KiritsuguBulletModifier>(li, enemy, 1.0f);
            Assert.IsTrue(li.ArePassivesDisabled);
            Assert.AreEqual(li.BaseStrength, li.Strength, 1e-3f);
            Assert.AreEqual(li.BaseAgility, li.Agility, 1e-3f);
            Assert.AreEqual(li.BaseIntelligence, li.Intelligence, 1e-3f);
            Assert.AreEqual(350f * 0.01f, li.CurrentMoveSpeed, 1e-3f, "Passive break must disable Destruction MS bonus");
        }

        [Test]
        public void Destruction_ShredStacksEqualPercentMaxHpWithRemainder_Grants1PctAmpPerStack_AndRoundTrips()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            var enemy = sim.Spawn(1, new Vector2(150f, 0f), 2000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            // 1. Sub-stack damage (20 dmg on 2000 MaxHP = 1% * 0.5 = 0.5 stack): creates modifier with 0 stacks and 0.5 remainder.
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 20f);
            var shred = LiShuwenShredModifier.Of(enemy);
            Assert.IsNotNull(shred);
            Assert.AreEqual(0, shred.Stacks);
            Assert.AreEqual(0.5f, shred.StackRemainder, 1e-3f);
            Assert.AreEqual(1.0f, enemy.IncomingDamageMultiplier, 1e-4f);

            // Snapshot round-trip preserves StackRemainder and DamageAmpPercentPerStack.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mShred = LiShuwenShredModifier.Of(mirror.GetUnit(enemy.Id));
            Assert.IsNotNull(mShred);
            Assert.AreEqual(0, mShred.Stacks);
            Assert.AreEqual(0.5f, mShred.StackRemainder, 1e-3f);
            Assert.AreEqual(1.0f, mShred.DamageAmpPercentPerStack, 1e-4f);

            // 2. Another 30 dmg (1.5% * 0.5 = 0.75): 0.5 + 0.75 = 1.25 -> 1 stack + 0.25 remainder, +1% incoming damage amp!
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 30f);
            Assert.AreEqual(1, shred.Stacks);
            Assert.AreEqual(0.25f, shred.StackRemainder, 1e-3f);
            Assert.AreEqual(1.01f, enemy.IncomingDamageMultiplier, 1e-4f);

            // 3. Deal 390 raw pure dmg -> amplified by 1.01x = 393.9 dealt (19.695% * 0.5 = 9.8475) + 0.25 rem = 10.0975 -> +10 stacks (total 11).
            float dealt = LiShuwenTalents.DealSkillDamage(sim, li, enemy, 390f);
            Assert.AreEqual(390f * 1.01f, dealt, 0.2f);
            Assert.AreEqual(11, shred.Stacks);
            Assert.AreEqual(1.11f, enemy.IncomingDamageMultiplier, 1e-4f);
        }

        [Test]
        public void Destruction_BlinkArmsOnNonComboSkillCastOnly_DoesNotSpendDestruction_AndTChasesAsUnitTarget()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            var d = LiShuwenD.Of(li);
            var t = LiShuwenT.Of(li);
            var enemy = sim.Spawn(1, new Vector2(420f, 0f), 10000f, 300f, Loadouts.Proto);

            // 1. Combo G execute must NOT arm RedBlinkReady.
            Assert.IsFalse(d.RedBlinkReady);
            Assert.IsTrue(sim.Apply(li, Order.Cast(LiShuwenCombo.AbilitySlotIndex, new Vector2(0f, 900f))));
            for (int i = 0; i < TestTime.Ticks(1.3f) && LiShuwenCombo.Of(li).Active; i++) sim.Step();
            Assert.IsFalse(d.RedBlinkReady, "Casting combo G must NOT arm Destruction blink");

            // 2. Destruction T is hybrid target/point (200u chase range, 340u cone hint): out-of-range CastOn chases into 200u, then landing hits arms RedBlinkReady.
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(420f, 0f);
            Assert.IsTrue(t.RequiresUnitTargetFor(li));
            Assert.IsTrue(t.AllowsPointTarget(li));
            Assert.AreEqual(t.ManualSnapRadius, t.UnitCastRangeFor(li), 1e-3f);
            Assert.AreEqual(t.ConeLength, t.RangeHintFor(li), 1e-3f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(7, enemy.Id, enemy.Position)));
            Assert.IsTrue(li.HasPendingCast, "Out-of-range Destruction T must chase into 200u");
            Assert.AreEqual(LiShuwenTStage.None, t.Stage);

            for (int i = 0; i < TestTime.Ticks(1.5f) && t.Stage == LiShuwenTStage.None; i++) sim.Step();
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage, "Destruction T must execute once within 200u");
            Assert.LessOrEqual(Vector2.Distance(li.Position, enemy.Position), t.ManualSnapRadius + 5f);
            for (int i = 0; i < TestTime.Ticks(1.2f) && !d.RedBlinkReady; i++) sim.Step();
            Assert.IsTrue(d.RedBlinkReady, "Landing T hit must arm RedBlinkReady");
        }

        [Test]
        public void Harmony_SkillHitReducesOwnCooldownBy1PctPerStack_OncePerCast_AndDamageTakenReducesHarmony()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            var d = LiShuwenD.Of(li);
            var w = LiShuwenW.Of(li);
            var r = LiShuwenR.Of(li);
            var q = LiShuwenQ.Of(li);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 50000f, 300f, Loadouts.Proto);

            // Stack exactly 20 shred stacks on enemy via direct helper (no sourceAbility).
            for (int i = 0; i < 20; i++)
                LiShuwenTalents.DealSkillDamage(sim, li, enemy, 10f);
            Assert.AreEqual(20, LiShuwenShredModifier.Of(enemy).Stacks);

            // 1. Cast Harmony W (splits into 3 ticks!): must reduce W's 10s CD by EXACTLY 20% (-2.0s -> 8.0s), NOT 3x20%!
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(w.CastTime) + 1 && li.Casting != null; i++) sim.Step();
            Assert.AreEqual(23, LiShuwenShredModifier.Of(enemy).Stacks, "Harmony W 3-tick split must still add 3 stacks");
            Assert.AreEqual(w.EffectiveCooldown(li) * 0.80f, w.CooldownRemaining, 0.10f,
                "20 existing stacks must cut W's max cooldown by exact 20% once (not per multi-hit tick)");

            // 2. Cast R (6 strikes!) against target with 23 stacks -> reduces R's 30s CD by 23% (-6.9s) ONCE on strike 1, not 6 times!
            enemy.Knockback = null;
            enemy.Position = new Vector2(120f, 0f);
            li.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(r.CastTime + r.StrikeWindup + 0.05f) && r.HitSeq == 0; i++) sim.Step();
            Assert.AreEqual(1, r.HitSeq);
            float cdAfterStrike1 = r.CooldownRemaining;
            float expectedAfterStrike1 = r.EffectiveCooldown(li) * (1f - 0.23f);
            Assert.AreEqual(expectedAfterStrike1, cdAfterStrike1, 0.35f,
                "R strike 1 must reduce R cooldown by 23% of max CD");

            // Complete remaining 5 strikes: CD only ticks naturally (~0.9s), never jumps down again!
            for (int i = 0; i < TestTime.Ticks(2.5f) && r.Active; i++) sim.Step();
            Assert.AreEqual(6, r.HitSeq);
            Assert.Greater(r.CooldownRemaining, cdAfterStrike1 - 2.0f,
                "R strikes 2..6 must NOT re-trigger Harmony CDR");

            // 3. Q hits (reduces Q CD once), then Q2 hits (shares Q's primary CastFrom slot so it must NOT double-reduce Q CD).
            q.CooldownRemaining = 0f;
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(260f, 0f);
            enemy.Knockback = null;
            int stacksBeforeQ = LiShuwenShredModifier.Of(enemy).Stacks; // 29 stacks
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            float qCdAfterQ1 = q.CooldownRemaining;
            Assert.AreEqual(q.EffectiveCooldown(li) * (1f - stacksBeforeQ / 100f), qCdAfterQ1, 0.30f,
                "Q hit must reduce Q cooldown by stacks% once");

            Assert.IsTrue(sim.Apply(li, Order.Cast(0, Vector2.Zero)));
            for (int i = 0; i < TestTime.Ticks(0.35f) && li.Dash != null; i++) sim.Step();
            Assert.AreEqual(qCdAfterQ1, q.CooldownRemaining, 0.45f,
                "Q2 recast must NOT re-trigger Harmony CDR for Q after Q already reduced its own cooldown");

            // 4. Taking damage reduces Harmony (2.5 per 100 damage taken) and drops HarmonyStealthActive at <= 50.
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 10.5f); i++) sim.Step();
            Assert.AreEqual(100f, d.Harmony, 1e-2f);
            Assert.IsTrue(d.HarmonyStealthActive);
            float harmBeforeHit = d.Harmony;
            float taken = sim.ApplyDamage(enemy, li, 400f);
            Assert.AreEqual(harmBeforeHit - (taken / 100f) * d.HarmonyLossPer100DamageTaken, d.Harmony, 0.1f,
                "Taking damage must slightly reduce Harmony");
            Assert.Less(d.Harmony, harmBeforeHit);
        }

        [Test]
        public void T_Speedup25Pct_FirstHitStuns03s_AndHarmonyTGrantsStunImmunity()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            // 1. Verify 25% faster T timings & 0.3s first-hit stun.
            Assert.AreEqual(0.928f, t.ChargeDuration, 1e-4f);
            Assert.AreEqual(0.064f, t.ChargeFlashDelay, 1e-4f);
            Assert.AreEqual(0.48f, t.PostJabDelay, 1e-4f);
            Assert.AreEqual(0.068f, t.BurstTickInterval, 1e-4f);
            Assert.AreEqual(0.208f, t.RecoveryDuration, 1e-4f);
            Assert.AreEqual(0.3f, t.FirstHitStunDuration, 1e-4f);

            // Cast Base T -> step to jab -> enemy stunned for ~0.3s!
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, enemy.Position)));
            Assert.IsFalse(enemy.IsStunned);
            for (int i = 0; i < TestTime.Ticks(0.60f) && !t.JabEmitted; i++) sim.Step();
            Assert.IsTrue(t.JabEmitted);
            Assert.IsTrue(enemy.IsStunned, "T first hit (jab) must stun enemy for 0.3s");
            var jabStun = enemy.FindModifier<StunModifier>();
            Assert.IsNotNull(jabStun);
            Assert.AreEqual(0.3f, jabStun.Remaining, 0.03f);

            for (int i = 0; i < TestTime.Ticks(1.5f) && t.Active; i++) sim.Step();
            Assert.IsFalse(t.Active);

            // 2. Harmony T grants stun immunity (blocks ordinary StunModifier) while still yielding to undispellable combo hold.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            t.CooldownRemaining = 0f;
            enemy.Position = new Vector2(120f, 0f);
            enemy.Knockback = null;
            enemy.modifiers.Clear();

            Assert.IsTrue(sim.Apply(li, Order.Cast(7, enemy.Position)));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);
            Assert.IsNotNull(LiShuwenTStanceModifier.Of(li), "Harmony T should apply stance buff indicator");
            Assert.IsNull(sim.ApplyModifier<StunModifier>(li, enemy, 1.0f), "Harmony T must block ordinary stuns");
            Assert.IsFalse(li.IsStunned);
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);

            // Step to completion: Harmony T finishes all 4 burst ticks cleanly.
            float hpBefore = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(1.6f) && t.Active; i++) sim.Step();
            Assert.IsFalse(t.Active);
            Assert.Less(enemy.Health, hpBefore);
        }

        [Test]
        public void R_NeverStunsVictim_AndSurvivesOrdinaryStunDuringCastAndActiveStrikes()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var third = sim.Spawn(1, new Vector2(0f, 250f), 10000f, 300f, Loadouts.Proto);
            var r = LiShuwenR.Of(li);
            Assert.AreEqual(0f, r.StrikeStunDuration, 1e-4f);

            // 1. Stun Li Shuwen during R cast windup -> cast MUST complete and enter Active strikes!
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.AreSame(r, li.Casting);
            sim.Step();
            sim.ApplyModifier<StunModifier>(li, third, 0.6f);
            for (int i = 0; i < TestTime.Ticks(r.CastTime + 0.1f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active, "Ordinary stun during R cast must NOT interrupt R");

            // 2. Stun Li Shuwen again mid-combo -> all 6 strikes land and enemy is never stunned!
            sim.ApplyModifier<StunModifier>(li, third, 0.8f);
            for (int i = 0; i < TestTime.Ticks(2.5f) && r.Active; i++)
            {
                sim.Step();
                Assert.IsFalse(enemy.IsStunned, "R strikes must never stun the victim");
            }
            Assert.IsFalse(r.Active);
            Assert.AreEqual(6, r.HitSeq, "All 6 R strikes must land despite stuns on Li Shuwen");
        }

        [Test]
        public void Meditation_BlockedWhileVisibleToEnemy_AllowedWhenUnseenInvisibleOrBehindWall()
        {
            // 1. Solo training without enemies: Meditation works cleanly.
            var soloSim = new Simulation();
            var soloLi = SpawnLiShuwen(soloSim, 0, 0f, 0f);
            var soloD = LiShuwenD.Of(soloLi);
            for (int i = 0; i < TestTime.Ticks(soloD.StandDelay + 0.1f); i++) soloSim.Step();
            Assert.IsTrue(soloD.IsMeditating, "Solo Li Shuwen with no enemies spawned must be able to meditate");

            // 2. Navless arena: enemy within 1800u vision blocks Meditation; out of range allows it; spotting mid-meditation cancels it.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 5000f, 300f, Loadouts.Proto);
            var d = LiShuwenD.Of(li);
            li.Health = 1000f;

            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.3f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating, "Meditation must be blocked while visible to an enemy");
            Assert.AreEqual(0f, d.StillTime, 1e-4f);
            Assert.AreEqual(1000f, li.Health, 1e-3f);

            // Move enemy out of 1800u vision -> Meditation activates cleanly.
            enemy.Position = new Vector2(2200f, 0f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.2f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating, "Meditation must activate when enemy is outside vision range");
            Assert.Greater(li.Health, 1000f);

            // Enemy walks back into vision -> Meditation clears immediately.
            enemy.Position = new Vector2(500f, 0f);
            sim.Step();
            Assert.IsFalse(d.IsMeditating, "Being spotted by an enemy must cancel Meditation immediately");
            Assert.AreEqual(0f, d.StillTime, 1e-4f);

            // Invisible Li Shuwen can meditate even right next to an enemy without True Sight; True Sight breaks it.
            sim.ApplyModifier<InvisibleModifier>(li, li, 5f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.15f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating, "Invisible Li Shuwen without enemy True Sight must be able to meditate");

            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardSentry));
            int sentrySlot = enemy.FindItemSlot(ItemId.WardSentry);
            Simulation.Face(enemy, li.Position - enemy.Position, instant: true);
            Assert.IsTrue(sim.UseItem(enemy, sentrySlot, li.Position + new Vector2(80f, 0f)));
            sim.Step();
            Assert.IsTrue(sim.HasTrueSight(li, enemy.Team));
            Assert.IsFalse(d.IsMeditating, "Enemy True Sight revealing invisible Li Shuwen must cancel Meditation");

            // 3. Nav grid with solid sight-blocking wall: behind wall is unseen -> Meditation allowed; same side -> blocked.
            int gw = 24, gh = 12;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 0; r < gh; r++)
            for (int c = 0; c < gw; c++)
            {
                int idx = r * gw + c;
                flags[idx] = (c == 10 || c == 11) ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);
            var navSim = new Simulation { Nav = nav };
            var navLi = SpawnLiShuwen(navSim, 0, 320f, 384f);
            var navEnemy = navSim.Spawn(1, new Vector2(960f, 384f), 5000f, 300f, Loadouts.Proto);
            var navD = LiShuwenD.Of(navLi);
            Assert.IsFalse(navSim.IsVisibleToTeam(navLi, navEnemy.Team), "Wall must block enemy line of sight");

            for (int i = 0; i < TestTime.Ticks(navD.StandDelay + 0.15f); i++) navSim.Step();
            Assert.IsTrue(navD.IsMeditating, "Meditation must work while hidden behind a sight-blocking obstacle");

            navEnemy.Position = new Vector2(500f, 384f);
            Assert.IsTrue(navSim.IsVisibleToTeam(navLi, navEnemy.Team));
            navSim.Step();
            Assert.IsFalse(navD.IsMeditating, "Enemy stepping around obstacle into line of sight must cancel Meditation");
        }

        [Test]
        public void DestructionQ_HidesEnemyVisionCone_WhileBaseAndHarmonyQKeepItVisible()
        {
            VisionProfile ChargeVision(int? redTalent)
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                if (redTalent.HasValue)
                {
                    Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                    Assert.IsTrue(sim.UnlockTalent(li, redTalent.Value));
                }
                Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
                for (int i = 0; i < TestTime.Ticks(0.6f); i++) sim.Step();
                Assert.IsInstanceOf<LiShuwenQ>(li.Casting);
                return sim.GetUnitVision(li);
            }

            var baseProfile = ChargeVision(null);
            Assert.IsTrue(baseProfile.IsDirectional);
            Assert.Greater(baseProfile.ForwardRadius, Simulation.HeroVisionRange);
            Assert.IsFalse(baseProfile.HideEnemyCone, "Base Q must keep enemy vision cone visible");

            var harmonyProfile = ChargeVision(LiShuwenTalents.GrandmasterFlow);
            Assert.IsTrue(harmonyProfile.IsDirectional);
            Assert.Greater(harmonyProfile.ForwardRadius, Simulation.HeroVisionRange);
            Assert.IsFalse(harmonyProfile.HideEnemyCone, "Harmony Q must keep enemy vision cone visible");

            var destructionProfile = ChargeVision(LiShuwenTalents.LethalShadow);
            Assert.IsTrue(destructionProfile.IsDirectional);
            Assert.Greater(destructionProfile.ForwardRadius, Simulation.HeroVisionRange,
                "Destruction Q must still grant Li Shuwen his extended forward vision");
            Assert.IsTrue(destructionProfile.HideEnemyCone,
                "Destruction Q must hide the enemy vision cone indicator");
        }

        [Test]
        public void HarmonyShadowWalk_AutoDetachesAfter5Seconds_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(enemy, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            var d = LiShuwenD.Of(li);
            Assert.AreEqual(5.0f, d.ShadowMaxDuration, 1e-4f);

            // Enter Meditation while unseen, then attach to enemy within 450u.
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.1f); i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            enemy.Position = new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(li, Order.AttackUnit(enemy.Id, enemy.Position)));
            Assert.IsTrue(d.IsShadowWalking);
            Assert.AreEqual(5.0f, d.ShadowDurationRemaining, 1e-4f);

            // Step 2.0s and verify snapshot round-trips exact remaining duration.
            for (int i = 0; i < TestTime.Ticks(2.0f); i++) sim.Step();
            Assert.IsTrue(d.IsShadowWalking);
            Assert.AreEqual(3.0f, d.ShadowDurationRemaining, 0.05f);

            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mD = LiShuwenD.Of(mirror.GetUnit(li.Id));
            Assert.IsTrue(mD.IsShadowWalking);
            Assert.AreEqual(d.ShadowDurationRemaining, mD.ShadowDurationRemaining, 1e-4f);

            // Still attached just before 5.0s (at 4.9s), then auto-detaches cleanly past 5.0s.
            for (int i = 0; i < TestTime.Ticks(2.9f); i++) sim.Step();
            Assert.IsTrue(d.IsShadowWalking, "Shadow-Walk must remain active before 5.0s");
            Assert.Greater(d.ShadowDurationRemaining, 0.02f);

            for (int i = 0; i < TestTime.Ticks(0.2f); i++) sim.Step();
            Assert.IsFalse(d.IsShadowWalking, "Shadow-Walk must auto-detach after 5.0s");
            Assert.AreEqual(0f, d.ShadowDurationRemaining, 1e-4f);
            Assert.IsFalse(li.IsCamouflaged);
            Assert.IsTrue(li.HasUnitCollision);
        }

        [Test]
        public void HarmonyInvisibility_RevealsFor025sOnTakingOrDealingDamage_ThenRestealths_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            var d = LiShuwenD.Of(li);
            Assert.AreEqual(0.25f, d.HarmonyStealthBreakDuration, 1e-4f);

            // Meditate unseen to 100 Harmony -> Harmony invisibility activates.
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 10.5f); i++) sim.Step();
            Assert.AreEqual(100f, d.Harmony, 1e-2f);
            Assert.IsTrue(d.HarmonyStealthActive);
            Assert.IsTrue(li.IsInvisible);

            // 1. Taking damage breaks invisibility for 0.25s while keeping HarmonyStealthActive (Harmony > 50).
            sim.ApplyDamage(enemy, li, 200f);
            Assert.Greater(d.Harmony, d.HarmonyStealthDropThreshold);
            Assert.IsTrue(d.HarmonyStealthActive);
            Assert.AreEqual(0.25f, d.HarmonyStealthBreakRemaining, 1e-4f);
            Assert.IsFalse(li.IsInvisible, "Taking damage must temporarily reveal Harmony invisibility for 0.25s");

            // Snapshot round-trip preserves HarmonyStealthBreakRemaining and visible state.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mLi = mirror.GetUnit(li.Id);
            var mD = LiShuwenD.Of(mLi);
            Assert.IsTrue(mD.HarmonyStealthActive);
            Assert.AreEqual(0.25f, mD.HarmonyStealthBreakRemaining, 1e-4f);
            Assert.IsFalse(mLi.IsInvisible);

            // Still revealed at 0.20s, then re-stealths past 0.25s.
            for (int i = 0; i < TestTime.Ticks(0.20f); i++) sim.Step();
            Assert.IsFalse(li.IsInvisible, "Must remain revealed before 0.25s elapses");
            for (int i = 0; i < TestTime.Ticks(0.08f); i++) sim.Step();
            Assert.AreEqual(0f, d.HarmonyStealthBreakRemaining, 1e-4f);
            Assert.IsTrue(li.IsInvisible, "Harmony invisibility must return after 0.25s while Harmony > 50");

            // 2. Dealing damage (skill or direct damage) breaks invisibility for 0.25s, then re-stealths while Harmony > 50.
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 200f / (1f - enemy.MagicResistance));
            Assert.Greater(d.Harmony, d.HarmonyStealthDropThreshold);
            Assert.IsTrue(d.HarmonyStealthActive);
            Assert.AreEqual(0.25f, d.HarmonyStealthBreakRemaining, 1e-4f);
            Assert.IsFalse(li.IsInvisible, "Dealing damage must temporarily reveal Harmony invisibility for 0.25s");

            for (int i = 0; i < TestTime.Ticks(0.20f); i++) sim.Step();
            Assert.IsFalse(li.IsInvisible);
            for (int i = 0; i < TestTime.Ticks(0.08f); i++) sim.Step();
            Assert.IsTrue(li.IsInvisible, "Harmony invisibility must return after 0.25s post-hit reveal");

            // 3. Dropping Harmony <= 50 permanently ends HarmonyStealthActive (does not re-stealth after 0.25s).
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 600f / (1f - enemy.MagicResistance));
            Assert.LessOrEqual(d.Harmony, d.HarmonyStealthDropThreshold);
            Assert.IsFalse(d.HarmonyStealthActive);
            Assert.IsFalse(li.IsInvisible);
            for (int i = 0; i < TestTime.Ticks(0.35f); i++) sim.Step();
            Assert.IsFalse(li.IsInvisible, "Must not re-stealth once Harmony has dropped to <= 50");
        }

        [Test]
        public void FlurryOfStrikes_W_AbortsImmediately_WhenVictimUsesWSeal_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            var w = LiShuwenW.Of(li);

            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 10000f, 300f, Loadouts.Ikki);
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Kiritsugu);
            enemyMaster.MasterMana = 5;

            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsTrue(w.Active);
            Assert.AreEqual(enemy.Id, w.TargetId);

            // Snapshot round-trip preserves active flurry & target teleport/blink tick tracking.
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mW = LiShuwenW.Of(mirror.GetUnit(li.Id));
            Assert.IsTrue(mW.Active);
            Assert.AreEqual(enemy.Id, mW.TargetId);

            // Step until Strike 0 lands, then victim presses W Seal (even a short 200u teleport within FlurryLeashRange!).
            for (int i = 0; i < TestTime.Ticks(0.3f) && w.HitSeq == 0; i++) sim.Step();
            Assert.AreEqual(1, w.HitSeq, "Strike 0 should land before W Seal");
            Assert.IsTrue(w.Active);

            float hpAfterStrike0 = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(1, enemy.Position + new Vector2(200f, 0f)).WithMaster(true)),
                "Victim must be able to cast W Seal during W flurry stun");
            Assert.IsFalse(w.Active, "Talented W flurry must abort immediately when victim uses W Seal");
            Assert.AreEqual(-1, w.TargetId);

            for (int i = 0; i < TestTime.Ticks(1.2f); i++) sim.Step();
            Assert.AreEqual(1, w.HitSeq, "No follow-up flurry strikes may land after victim used W Seal");
            Assert.AreEqual(hpAfterStrike0, enemy.Health, 1e-3f);
        }

        [Test]
        public void Q_AlwaysLvl2EvenOnPartialCharge_StillLvl1WithLethalShadow()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var q = LiShuwenQ.Of(li);

            // Partial charge without LethalShadow is LVL 2.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            sim.Step();
            Assert.AreEqual(2, q.EffectiveCombatLevel(li));
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(2, li.Dash.Params.Level);

            // With LethalShadow (Red #1), Q is capped to LVL 1 on both partial and full charge.
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            q.CooldownRemaining = 0f;
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            sim.Step();
            Assert.AreEqual(1, q.EffectiveCombatLevel(li));
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(800f, 0f))));
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(1, li.Dash.Params.Level);
        }

        [Test]
        public void E_DefaultsToLvl2_CappedToLvl1WithLethalShadow_AndHarmonyDestructionPersistAcrossRoundsAndBuyPhase()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, -1500f, 0f);
            var enemy = sim.Spawn(1, new Vector2(1500f, 0f), 10000f, 300f, Loadouts.Proto);
            var e = LiShuwenE.Of(li);
            var d = LiShuwenD.Of(li);

            // 1. Default E is LVL 2, and LethalShadow caps it to LVL 1.
            Assert.AreEqual(2, e.BaseCombatLevel);
            Assert.AreEqual(2, e.EffectiveCombatLevel(li));
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(-1000f, 0f))));
            for (int i = 0; i < TestTime.Ticks(e.CastTime + 0.05f) && li.Dash == null; i++) sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(2, li.Dash.Params.Level);
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();

            // 2. Harmony & Destruction persist across round end/start and do not decay in intermission or Buy Phase.
            sim.StartMatch(new Vector2(-1500f, 0f), new Vector2(1500f, 0f), buyTime: 5f);
            for (int i = 0; i < TestTime.Ticks(5.1f); i++) sim.Step();
            Assert.IsFalse(sim.Rounds.InBuyPhase);

            // Build Destruction via skill damage first, then meditate unseen to build Harmony without draining Destruction to 0.
            d.OnSkillDamageDealt(sim, li, enemy, 2000f, e);
            for (int i = 0; i < TestTime.Ticks(2.5f); i++) sim.Step();
            float savedHarmony = d.Harmony;
            float savedDestruction = d.Destruction;
            Assert.Greater(savedHarmony, 10f);
            Assert.Greater(savedDestruction, 20f);

            // End round, sit idle through intermission + next round's full 5s Buy Phase.
            sim.EndRound(0);
            for (int i = 0; i < TestTime.Ticks(2.0f); i++) sim.Step();
            sim.StartRound();
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            for (int i = 0; i < TestTime.Ticks(4.5f); i++) sim.Step();
            Assert.IsFalse(d.IsMeditating, "Meditation must stay paused during Buy Phase");
            Assert.AreEqual(savedHarmony, d.Harmony, 1e-3f, "Harmony must not reset or drift across round start / Buy Phase");
            Assert.AreEqual(savedDestruction, d.Destruction, 1e-3f, "Destruction must not reset or decay across round start / Buy Phase");

            // LethalShadow still caps E to LVL 1, while Combo G stays LVL 3 and R backstab multiplier is 1.5x.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            Assert.AreEqual(1, e.EffectiveCombatLevel(li));
            Assert.AreEqual(3, LiShuwenCombo.Of(li).EffectiveCombatLevel(li), "Li Shuwen G combo must remain LVL 3 under Destruction");
            Assert.AreEqual(1.5f, LiShuwenR.BackstabMultiplier, 1e-4f, "Li Shuwen R backstab multiplier must be 1.5x");
            Assert.AreEqual(50, d.EffectiveShredMaxStacks(li), "Destruction shred cap must stay 50");

            // 3. Death resets Destruction (and armed RedBlinkReady) while keeping Harmony on base Li Shuwen.
            d.OnSkillDamageDealt(sim, li, enemy, 2000f, e);
            Assert.Greater(d.Destruction, 10f);
            Assert.IsTrue(d.RedBlinkReady);
            sim.ApplyDamage(enemy, li, li.MaxHealth * 10f);
            Assert.IsFalse(li.IsAlive);
            Assert.AreEqual(0f, d.Destruction, 1e-4f, "Destruction must reset to 0 on death");
            Assert.IsFalse(d.RedBlinkReady, "RedBlinkReady must clear on death");

            var baseLi = SpawnLiShuwen(sim, 0, -1200f, 0f);
            var baseD = LiShuwenD.Of(baseLi);
            var baseE = LiShuwenE.Of(baseLi);
            baseD.OnSkillDamageDealt(sim, baseLi, enemy, 2000f, baseE);
            baseD.AddHarmony(baseLi, 100f);
            float baseHarmonyBeforeDeath = baseD.Harmony;
            Assert.Greater(baseHarmonyBeforeDeath, 50f);
            Assert.Greater(baseD.Destruction, 50f);
            sim.ApplyDamage(enemy, baseLi, baseLi.Health);
            Assert.IsFalse(baseLi.IsAlive);
            Assert.AreEqual(0f, baseD.Destruction, 1e-4f, "Base Li Shuwen Destruction must also reset on death");
            Assert.Greater(baseD.Harmony, 0f, "Harmony must not be wiped to 0 by death");
        }

        [Test]
        public void Harmony_ShredMaxStacks_Is100_WhileBaseStays50()
        {
            var sim = new Simulation();
            var baseLi = SpawnLiShuwen(sim, 0, -500f, 0f);
            var harmLi = SpawnLiShuwen(sim, 0, -400f, 0f);
            var baseEnemy = sim.Spawn(1, new Vector2(500f, 0f), 10000f, 300f, Loadouts.Proto);
            var harmEnemy = sim.Spawn(1, new Vector2(600f, 0f), 10000f, 300f, Loadouts.Proto);

            Assert.IsTrue(sim.AddTalentCurrency(harmLi, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(harmLi, LiShuwenTalents.GrandmasterFlow));

            var baseD = LiShuwenD.Of(baseLi);
            var harmD = LiShuwenD.Of(harmLi);
            Assert.AreEqual(50, baseD.EffectiveShredMaxStacks(baseLi));
            Assert.AreEqual(100, harmD.EffectiveShredMaxStacks(harmLi));

            for (int i = 0; i < 120; i++)
            {
                baseD.OnSkillDamageDealt(sim, baseLi, baseEnemy, 50f);
                harmD.OnSkillDamageDealt(sim, harmLi, harmEnemy, 50f);
            }
            Assert.AreEqual(50, LiShuwenShredModifier.Of(baseEnemy).Stacks, "Base Li Shuwen shred must cap at 50");
            Assert.AreEqual(100, LiShuwenShredModifier.Of(harmEnemy).Stacks, "Harmony Li Shuwen shred must cap at 100");
        }
    }
}
