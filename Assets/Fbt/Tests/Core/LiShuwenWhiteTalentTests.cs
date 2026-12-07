using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenWhiteTalentTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
        }

        static Unit SpawnVespa(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        static void UnlockWhite(Simulation sim, Unit hero, params int[] nodes)
        {
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, nodes.Length));
            foreach (int n in nodes)
                Assert.IsTrue(sim.UnlockTalent(hero, n));
        }

        static MapNavGrid MakeWallNav(int width = 16, int height = 16, int wallStartCol = 8)
        {
            var flags = new byte[width * height];
            var zones = new byte[width * height];
            var heights = new float[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int idx = y * width + x;
                flags[idx] = x < wallStartCol ? MapNavGrid.NavWalkable : (byte)0;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            return MapNavGrid.Create(width, height, 64f, 0f, 0f, width, height, 64f, flags, zones, heights);
        }

        static StunModifier FindStun(Unit unit)
        {
            foreach (var mod in unit.Modifiers)
                if (mod is StunModifier sm) return sm;
            return null;
        }

        static float ExpectedShreddedDamage(Unit li, float startStat, float startMr, bool scalesWithAgi, params float[] multipliers)
        {
            var d = LiShuwenD.Of(li);
            float mrStep = d?.ShredMagicResistPerTick ?? 0f;
            float destGain = d?.EffectiveDestructionGainPer100Damage(li) ?? 0f;
            float statPerDest = d?.DestructionStatsPerPoint ?? 0f;
            float dest = 0f;
            float total = 0f;
            float destMult = scalesWithAgi ? 1f : 0f;
            for (int i = 0; i < multipliers.Length; i++)
            {
                float stat = startStat + dest * statPerDest * destMult;
                float hit = stat * multipliers[i] * (1f - (startMr - i * mrStep));
                total += hit;
                dest = Math.Min(d.DestructionMax, dest + (hit / 100f) * destGain);
            }
            return total;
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

        [Test]
        public void StatWhiteTalents_IronFist_TemperedBody_SwiftStep_SurviveBreak_SyncHealthDeltaAndSnapshot_AndGrantNoMr()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Proto);

            float baseStr = li.Strength;
            float baseAgi = li.Agility;
            float baseMaxHp = li.MaxHealth;
            float baseMs = li.CurrentMoveSpeed;
            float baseMr = li.MagicResistance;

            // IronFist: +12 STR.
            UnlockWhite(sim, li, LiShuwenTalents.IronFist);
            Assert.IsTrue(LiShuwenTalents.HasIronFist(li));
            Assert.AreEqual(baseStr + 12f, li.Strength, 1e-3f);
            Assert.AreEqual(baseAgi, li.Agility, 1e-3f);
            Assert.AreEqual(baseMaxHp, li.MaxHealth, 1e-3f);
            Assert.AreEqual(baseMr, li.MagicResistance, 1e-4f);

            // TemperedBody while damaged: +300 MaxHealth AND +300 live Health.
            li.Health = 1400f;
            UnlockWhite(sim, li, LiShuwenTalents.TemperedBody);
            Assert.IsTrue(LiShuwenTalents.HasTemperedBody(li));
            Assert.AreEqual(baseMaxHp + 300f, li.MaxHealth, 1e-3f);
            Assert.AreEqual(1700f, li.Health, 1e-3f, "Unlocking TemperedBody must add +300 to live Health");

            // SwiftStep: +12 AGI and +25 MoveSpeed.
            UnlockWhite(sim, li, LiShuwenTalents.SwiftStep);
            Assert.IsTrue(LiShuwenTalents.HasSwiftStep(li));
            Assert.AreEqual(baseAgi + 12f, li.Agility, 1e-3f);
            Assert.AreEqual(baseMs + 25f, li.CurrentMoveSpeed, 1e-3f);

            // Snapshot round-trip preserves TemperedBody MaxHealth and live Health > BaseMaxHealth.
            li.Health = baseMaxHp + 250f;
            var mirror = new Simulation(isAuthority: false);
            RoundTrip(sim, mirror);
            var mLi = mirror.GetUnit(li.Id);
            Assert.AreEqual(li.TalentMask, mLi.TalentMask);
            Assert.AreEqual(baseMaxHp + 300f, mLi.MaxHealth, 1e-3f);
            Assert.AreEqual(baseMaxHp + 250f, mLi.Health, 1e-3f);
            Assert.AreEqual(baseStr + 12f, mLi.Strength, 1e-3f);
            Assert.AreEqual(baseAgi + 12f, mLi.Agility, 1e-3f);
            Assert.AreEqual(baseMs + 25f, mLi.CurrentMoveSpeed, 1e-3f);

            // Passive break (ArePassivesDisabled) must NOT disable IronFist, TemperedBody, or SwiftStep
            // (KiritsuguBulletModifier applies -99% MoveSpeedPercent, so SwiftStep keeps (320+25)*0.01 = 3.45 instead of 3.20).
            sim.ApplyModifier<KiritsuguBulletModifier>(li, enemy, 2f);
            Assert.IsTrue(li.ArePassivesDisabled);
            Assert.AreEqual(baseStr + 12f, li.Strength, 1e-3f, "IronFist must not be disabled by passive break");
            Assert.AreEqual(baseMaxHp + 300f, li.MaxHealth, 1e-3f, "TemperedBody must not be disabled by passive break");
            Assert.AreEqual(baseAgi + 12f, li.Agility, 1e-3f, "SwiftStep agility must not be disabled by passive break");
            Assert.AreEqual((baseMs + 25f) * 0.01f, li.CurrentMoveSpeed, 1e-3f, "SwiftStep move speed must not be disabled by passive break");
            for (int i = 0; i < TestTime.Ticks(2.1f); i++)
                sim.Step();
            Assert.AreEqual(baseMs + 25f, li.CurrentMoveSpeed, 1e-3f);

            // ResetTalents drops MaxHealth back to base and clamps live Health down to BaseMaxHealth.
            Assert.IsTrue(sim.ResetTalents(li));
            Assert.AreEqual(baseMaxHp, li.MaxHealth, 1e-3f);
            Assert.AreEqual(baseMaxHp, li.Health, 1e-3f, "ResetTalents must clamp Health down to restored MaxHealth");
            Assert.AreEqual(baseStr, li.Strength, 1e-3f);
            Assert.AreEqual(baseAgi, li.Agility, 1e-3f);
            Assert.AreEqual(baseMs, li.CurrentMoveSpeed, 1e-3f);

            // Unlock TemperedBody at full HP -> full HP tracks new MaxHealth; reset while below BaseMaxHealth keeps current HP.
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.TemperedBody));
            Assert.AreEqual(baseMaxHp + 300f, li.Health, 1e-3f);
            li.Health = 1500f;
            Assert.IsTrue(sim.ResetTalents(li));
            Assert.AreEqual(baseMaxHp, li.MaxHealth, 1e-3f);
            Assert.AreEqual(1500f, li.Health, 1e-3f);

            // Unlocking all 8 white talents must grant zero Magic Resistance.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.White, 8));
            for (int i = 0; i < TalentCatalog.WhiteCount; i++)
                Assert.IsTrue(sim.UnlockTalent(li, i));
            Assert.AreEqual(baseMr, li.MagicResistance, 1e-4f, "No Li Shuwen white talent may grant magic resistance");
        }

        [Test]
        public void WallCrusher_BoostsWallSlamDamageAndStun_OnQ_W_E_AndTwinBargeSandwichAndDefenseEstimates()
        {
            var nav = MakeWallNav();

            // 1. Q wall-slam.
            var qSim = new Simulation { Nav = nav };
            var qLi = SpawnLiShuwen(qSim, 0, 128f, 512f);
            var qEnemy = qSim.Spawn(1, new Vector2(320f, 512f), 5000f, 300f, Loadouts.Proto);
            var q = LiShuwenQ.Of(qLi);
            UnlockWhite(qSim, qLi, LiShuwenTalents.WallCrusher);
            Assert.AreEqual(q.WallDamageMultiplier + 1.0f, q.EffectiveWallDamageMultiplier(qLi), 1e-4f);
            Assert.AreEqual(q.WallStunDuration + 0.35f, q.EffectiveWallStunDuration(qLi), 1e-4f);

            float qStartHp = qEnemy.Health;
            Assert.IsTrue(qSim.Apply(qLi, Order.Cast(0, new Vector2(700f, 512f))));
            for (int i = 0; i < TestTime.Ticks(q.CastTime + 1.0f); i++)
            {
                qSim.Step();
                if (qLi.Casting == null && qLi.Dash == null && qEnemy.Knockback == null && qEnemy.IsStunned) break;
            }
            var qStun = FindStun(qEnemy);
            Assert.IsNotNull(qStun, "Q wall-slam must stun target");
            Assert.AreEqual(q.WallStunDuration + 0.35f, qStun.Remaining, 1e-3f);
            Assert.AreEqual(
                ExpectedShreddedDamage(qLi, qLi.BaseStrength, qEnemy.BaseMagicResistance, false, q.MaxDamageMultiplier, q.WallDamageMultiplier + 1.0f),
                qStartHp - qEnemy.Health, 1.0f);

            // 2. W wall-slam.
            var wSim = new Simulation { Nav = nav };
            var wLi = SpawnLiShuwen(wSim, 0, 240f, 512f);
            var wEnemy = wSim.Spawn(1, new Vector2(380f, 512f), 5000f, 300f, Loadouts.Proto);
            var w = LiShuwenW.Of(wLi);
            UnlockWhite(wSim, wLi, LiShuwenTalents.WallCrusher);

            float wStartHp = wEnemy.Health;
            Assert.IsTrue(wSim.Apply(wLi, Order.CastOn(1, wEnemy.Id, wEnemy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.0f) && w.WallHitSeq == 0; i++) wSim.Step();
            Assert.AreEqual(1, w.WallHitSeq);
            var wStun = FindStun(wEnemy);
            Assert.IsNotNull(wStun);
            Assert.AreEqual(w.WallStunDuration + 0.35f, wStun.Remaining, 1e-3f);
            Assert.AreEqual(
                ExpectedShreddedDamage(wLi, wLi.BaseStrength, wEnemy.BaseMagicResistance, false, w.DamageMultiplier, w.WallDamageMultiplier + 1.0f),
                wStartHp - wEnemy.Health, 1.0f);

            // 3. E wall-slam.
            var eSim = new Simulation { Nav = nav };
            var eLi = SpawnLiShuwen(eSim, 0, 128f, 512f);
            var eEnemy = eSim.Spawn(1, new Vector2(320f, 512f), 5000f, 300f, Loadouts.Proto);
            var e = LiShuwenE.Of(eLi);
            UnlockWhite(eSim, eLi, LiShuwenTalents.WallCrusher);

            float eStartHp = eEnemy.Health;
            Assert.IsTrue(eSim.Apply(eLi, Order.Cast(2, new Vector2(700f, 512f))));
            for (int i = 0; i < TestTime.Ticks(1.0f) && e.WallHitSeq == 0; i++) eSim.Step();
            Assert.AreEqual(1, e.WallHitSeq);
            var eStun = FindStun(eEnemy);
            Assert.IsNotNull(eStun);
            Assert.AreEqual(e.WallStunDuration + 0.35f, eStun.Remaining, 1e-3f);
            Assert.AreEqual(
                ExpectedShreddedDamage(eLi, eLi.BaseStrength, eEnemy.BaseMagicResistance, false, e.DamageMultiplier, e.WallDamageMultiplier + 1.0f),
                eStartHp - eEnemy.Health, 1.0f);

            // 4. E + TwinBarge sandwich wall-slam in open space (no nav wall).
            var sandSim = new Simulation();
            var sLi = SpawnLiShuwen(sandSim, 0, 0f, 0f);
            var sEnemy = sandSim.Spawn(1, new Vector2(160f, 0f), 5000f, 300f, Loadouts.Proto);
            var sE = LiShuwenE.Of(sLi);
            Assert.IsTrue(sandSim.AddTalentCurrency(sLi, TalentTier.Yellow, 1));
            Assert.IsTrue(sandSim.UnlockTalent(sLi, LiShuwenTalents.TwinBarge));
            UnlockWhite(sandSim, sLi, LiShuwenTalents.WallCrusher);

            float sStartHp = sEnemy.Health;
            Assert.IsTrue(sandSim.Apply(sLi, Order.Cast(2, new Vector2(600f, 0f))));
            for (int i = 0; i < TestTime.Ticks(1.0f) && sE.WallHitSeq == 0; i++) sandSim.Step();
            Assert.AreEqual(1, sE.WallHitSeq);
            var sStun = FindStun(sEnemy);
            Assert.IsNotNull(sStun);
            Assert.AreEqual(sE.WallStunDuration + 0.35f, sStun.Remaining, 1e-3f);
            Assert.AreEqual(
                ExpectedShreddedDamage(sLi, sLi.BaseStrength, sEnemy.BaseMagicResistance, false, sE.DamageMultiplier, sE.WallDamageMultiplier + 1.0f),
                sStartHp - sEnemy.Health, 1.0f);

            // 5. TwinBarge sandwich defense blockedDamage estimate reflects WallCrusher in both clone-second and real-second paths.
            float blockedCloneSecond = MeasureTwinBargeBlockedSandwichDamage(withWallCrusher: true, cloneHitsSecond: true);
            float baseCloneSecond = MeasureTwinBargeBlockedSandwichDamage(withWallCrusher: false, cloneHitsSecond: true);
            Assert.Greater(blockedCloneSecond, baseCloneSecond + 30f, "Clone sandwich blockedDamage must include WallCrusher bonus");

            float blockedRealSecond = MeasureTwinBargeBlockedSandwichDamage(withWallCrusher: true, cloneHitsSecond: false);
            float baseRealSecond = MeasureTwinBargeBlockedSandwichDamage(withWallCrusher: false, cloneHitsSecond: false);
            Assert.Greater(blockedRealSecond, baseRealSecond + 30f, "Real-dash sandwich EstimateDashHitDamage must include WallCrusher bonus");
        }

        static float MeasureTwinBargeBlockedSandwichDamage(bool withWallCrusher, bool cloneHitsSecond)
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            float vespaX = cloneHitsSecond ? 160f : 440f;
            var vespa = SpawnVespa(sim, 1, vespaX, 0f);
            var e = LiShuwenE.Of(li);
            var guard = VespaGuard.Of(vespa);
            var vD = VespaD.Of(vespa);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.TwinBarge));
            if (withWallCrusher)
                UnlockWhite(sim, li, LiShuwenTalents.WallCrusher);

            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.CautiousMovement));
            // Raise VespaGuard defense to LVL 2 (+1 from Ilyasviel blessing) so it can block LVL 2 LiShuwenE.
            sim.ApplyModifier<IlyasvielBlessingModifier>(vespa, vespa, 10f);
            // Face the incoming second hit so the first hit lands in the back and the sandwich hit hits frontal guard.
            var guardDir = cloneHitsSecond ? Vector2.UnitX : -Vector2.UnitX;
            Assert.IsTrue(sim.IssueCast(vespa, guard, CastTarget.At(vespa.Position + guardDir * 100f)));
            Assert.IsTrue(guard.StanceActive);

            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(600f, 0f))));
            if (!cloneHitsSecond)
            {
                // Shift target closer to the clone right as dashes launch so the clone hits first and real Li hits second.
                for (int i = 0; i < TestTime.Ticks(e.CastTime + 0.02f) && e.CloneStage != LiShuwenECloneStage.Dashing; i++) sim.Step();
                vespa.Position = new Vector2(e.CloneStart.X - 110f, 0f);
            }
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                sim.Step();
                if (guard.LastBlockTick >= 0) break;
            }
            Assert.GreaterOrEqual(guard.LastBlockTick, 0, "Sandwich hit must be blocked by VespaGuard");
            bool firstLanded = cloneHitsSecond ? e.RealHitTargetId == vespa.Id : e.CloneHitTargetId == vespa.Id;
            Assert.IsTrue(firstLanded, "First hit must land before sandwich block");
            return vD.ShinCharge;
        }

        [Test]
        public void OneInchPower_ReducesTCooldownAndBoostsTotalDamage()
        {
            var baseSim = new Simulation();
            var baseLi = SpawnLiShuwen(baseSim, 0, 0f, 0f);
            var baseEnemy = baseSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var baseT = LiShuwenT.Of(baseLi);

            var talSim = new Simulation();
            var talLi = SpawnLiShuwen(talSim, 0, 0f, 0f);
            var talEnemy = talSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var talT = LiShuwenT.Of(talLi);

            Assert.AreEqual(26.3f, baseT.EffectiveCooldown(baseLi), 1e-3f);
            Assert.AreEqual(2.155f, baseT.EffectiveDamageMultiplier(baseLi), 1e-4f);

            UnlockWhite(talSim, talLi, LiShuwenTalents.OneInchPower);
            Assert.IsTrue(LiShuwenTalents.HasOneInchPower(talLi));
            Assert.AreEqual(26.3f, talT.EffectiveCooldown(talLi), 1e-3f);
            Assert.AreEqual(2.875f, talT.EffectiveDamageMultiplier(talLi), 1e-4f);

            float baseHp = baseEnemy.Health;
            float talHp = talEnemy.Health;
            Assert.IsTrue(baseSim.Apply(baseLi, Order.Cast(7, baseEnemy.Position)));
            Assert.IsTrue(talSim.Apply(talLi, Order.Cast(7, talEnemy.Position)));
            Assert.AreEqual(26.3f, baseT.CooldownRemaining, 1e-3f);
            Assert.AreEqual(26.3f, talT.CooldownRemaining, 1e-3f);

            for (int i = 0; i < TestTime.Ticks(3.0f) && (baseT.Active || talT.Active); i++)
            {
                baseSim.Step();
                talSim.Step();
            }
            Assert.IsFalse(baseT.Active);
            Assert.IsFalse(talT.Active);

            float baseDealt = baseHp - baseEnemy.Health;
            float talDealt = talHp - talEnemy.Health;
            float statSum = talLi.BaseStrength + talLi.BaseAgility;
            float expectedTal = ExpectedShreddedDamage(talLi, statSum, talEnemy.BaseMagicResistance, scalesWithAgi: true,
                2.875f * 0.15f, 2.875f * 0.20f, 2.875f * 0.25f, 2.875f * 0.40f);
            Assert.AreEqual(expectedTal, talDealt, 1.5f);
            Assert.Greater(talDealt, baseDealt + statSum * LiShuwenTalents.OneInchDamageBonus * (1f - talEnemy.BaseMagicResistance),
                "OneInchPower must add +0.72 x (STR + AGI) total damage to T");
        }

        [Test]
        public void RelentlessAdvance_ReducesQECooldowns_AndExtendsEDashAndTwinBargeSpan()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var q = LiShuwenQ.Of(li);
            var e = LiShuwenE.Of(li);

            Assert.AreEqual(12.8f, q.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(11.5f, e.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(550f, e.RangeHintFor(li), 1e-3f);

            UnlockWhite(sim, li, LiShuwenTalents.RelentlessAdvance);
            Assert.IsTrue(LiShuwenTalents.HasRelentlessAdvance(li));
            Assert.AreEqual(12.8f, q.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(11.5f, e.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(650f, e.RangeHintFor(li), 1e-3f);

            // Q uses reduced 12.8s cooldown.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.AreEqual(12.8f, q.CooldownRemaining, 0.05f);
            for (int i = 0; i < TestTime.Ticks(0.6f) && li.Dash != null; i++) sim.Step();

            // E uses reduced 11.5s cooldown and dashes 650u (+100u).
            li.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(1000f, 0f))));
            for (int i = 0; i < TestTime.Ticks(e.CastTime + 0.05f) && li.Dash == null; i++) sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(11.5f, e.CooldownRemaining, 0.05f);
            for (int i = 0; i < TestTime.Ticks(0.8f) && li.Dash != null; i++) sim.Step();
            Assert.AreEqual(650f, li.Position.X, 6f, "RelentlessAdvance must extend E dash from 550 to 650");

            // TwinBarge clone also spawns at the extended 650u reach and spans 650u back to Li Shuwen.
            var twinSim = new Simulation();
            var tLi = SpawnLiShuwen(twinSim, 0, 0f, 0f);
            var tE = LiShuwenE.Of(tLi);
            Assert.IsTrue(twinSim.AddTalentCurrency(tLi, TalentTier.Yellow, 1));
            Assert.IsTrue(twinSim.UnlockTalent(tLi, LiShuwenTalents.TwinBarge));
            UnlockWhite(twinSim, tLi, LiShuwenTalents.RelentlessAdvance);

            Assert.IsTrue(twinSim.Apply(tLi, Order.Cast(2, new Vector2(1000f, 0f))));
            Assert.AreEqual(LiShuwenECloneStage.Windup, tE.CloneStage);
            Assert.AreEqual(650f, tE.CloneStart.X, 1e-2f, "TwinBarge clone must spawn at extended 650u E reach");
            Assert.AreEqual(0f, tE.CloneDestination.X, 1e-2f);
        }

        [Test]
        public void CloseQuarters_ReducesWCooldown_ExtendsWRCastRange_AndBoostsRStrikeDamageAndDefenseEstimate()
        {
            // 1. Cast range 175 -> 225 (at 210u: base chases, CloseQuarters casts immediately) & W CD 10 -> 8s.
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(210f, 0f), 10000f, 300f, Loadouts.Proto);
            var w = LiShuwenW.Of(li);
            var r = LiShuwenR.Of(li);

            Assert.AreEqual(8f, w.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(175f, w.UnitCastRangeFor(li), 1e-3f);
            Assert.AreEqual(175f, w.RangeHintFor(li), 1e-3f);
            Assert.AreEqual(175f, r.UnitCastRangeFor(li), 1e-3f);
            Assert.AreEqual(175f, r.RangeHintFor(li), 1e-3f);
            Assert.AreEqual(0.635f, r.EffectiveStrikeDamageMultiplier(li), 1e-4f);

            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.IsNull(li.Casting, "Without CloseQuarters, W at 210u must chase instead of casting immediately");
            Assert.IsTrue(li.HasPendingCast);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.IsNull(li.Casting, "Without CloseQuarters, R at 210u must chase instead of casting immediately");
            Assert.IsTrue(li.HasPendingCast);
            Assert.IsTrue(sim.Apply(li, Order.Stop()));

            UnlockWhite(sim, li, LiShuwenTalents.CloseQuarters);
            Assert.IsTrue(LiShuwenTalents.HasCloseQuarters(li));
            Assert.AreEqual(8f, w.EffectiveCooldown(li), 1e-3f);
            Assert.AreEqual(225f, w.UnitCastRangeFor(li), 1e-3f);
            Assert.AreEqual(225f, w.RangeHintFor(li), 1e-3f);
            Assert.AreEqual(225f, r.UnitCastRangeFor(li), 1e-3f);
            Assert.AreEqual(225f, r.RangeHintFor(li), 1e-3f);
            Assert.AreEqual(0.845f, r.EffectiveStrikeDamageMultiplier(li), 1e-4f);

            // W casts immediately at 210u and starts 8s cooldown.
            Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
            Assert.AreSame(w, li.Casting, "With CloseQuarters, W at 210u must start casting immediately");
            Assert.IsFalse(li.HasPendingCast);
            for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.05f) && li.Casting != null; i++) sim.Step();
            Assert.AreEqual(8f, w.CooldownRemaining, 0.05f);

            // 2. R casts immediately at 210u and deals 6 x 0.845 x AGI (+0.21 per strike).
            var rSim = new Simulation();
            var rLi = SpawnLiShuwen(rSim, 0, 0f, 0f);
            var rEnemy = rSim.Spawn(1, new Vector2(210f, 0f), 10000f, 300f, Loadouts.Proto);
            var rAb = LiShuwenR.Of(rLi);
            UnlockWhite(rSim, rLi, LiShuwenTalents.CloseQuarters);

            float rStartHp = rEnemy.Health;
            Assert.IsTrue(rSim.Apply(rLi, Order.CastOn(3, rEnemy.Id, rEnemy.Position)));
            Assert.AreSame(rAb, rLi.Casting, "With CloseQuarters, R at 210u must start casting immediately");
            Assert.IsFalse(rLi.HasPendingCast);

            for (int i = 0; i < TestTime.Ticks(3.0f) && (rLi.Casting != null || rAb.Active); i++) rSim.Step();
            Assert.IsFalse(rAb.Active);
            float expectedR = ExpectedShreddedDamage(rLi, rLi.BaseAgility, rEnemy.BaseMagicResistance, true,
                0.845f, 0.845f, 0.845f, 0.845f, 0.845f, 0.845f);
            Assert.AreEqual(expectedR, rStartHp - rEnemy.Health, 1.5f);

            // 3. PhantomAssault keeps RangeHintFor == GlassesRange while UnitCastRangeFor stays 225, and projectile estimate uses 0.845.
            Assert.IsTrue(rSim.AddTalentCurrency(rLi, TalentTier.Yellow, 1));
            Assert.IsTrue(rSim.UnlockTalent(rLi, LiShuwenTalents.PhantomAssault));
            Assert.AreEqual(rAb.GlassesRange, rAb.RangeHintFor(rLi), 1e-3f, "PhantomAssault must keep GlassesRange as R RangeHintFor");
            Assert.AreEqual(225f, rAb.UnitCastRangeFor(rLi), 1e-3f, "Unit-targeted R cast range must still be 225 with PhantomAssault + CloseQuarters");
            float projEst = rAb.EstimateProjectileHitDamage(rSim, rLi, null, rEnemy);
            Assert.AreEqual(rLi.Agility * 0.845f * (1f - rEnemy.MagicResistance), projEst, 1e-2f);

            // 4. R glasses projectile (LVL 1) blocked by VespaGuard charges Shin using CloseQuarters 0.845x AGI,
            //    while melee R strikes (LVL 0 / no LVL) bypass VespaGuard cleanly.
            var defSim = new Simulation();
            var dLi = SpawnLiShuwen(defSim, 0, 0f, 0f);
            var vespa = SpawnVespa(defSim, 1, 400f, 0f);
            var dR = LiShuwenR.Of(dLi);
            var guard = VespaGuard.Of(vespa);
            var vD = VespaD.Of(vespa);
            UnlockWhite(defSim, dLi, LiShuwenTalents.CloseQuarters);
            Assert.IsTrue(defSim.AddTalentCurrency(dLi, TalentTier.Yellow, 1));
            Assert.IsTrue(defSim.UnlockTalent(dLi, LiShuwenTalents.PhantomAssault));
            Assert.IsTrue(defSim.AddTalentCurrency(vespa, TalentTier.Yellow, 1));
            Assert.IsTrue(defSim.UnlockTalent(vespa, VespaTalents.CautiousMovement));
            Assert.IsTrue(defSim.IssueCast(vespa, guard, CastTarget.At(new Vector2(0f, 0f))));
            Assert.IsTrue(defSim.Apply(dLi, Order.Cast(3, vespa.Position)));
            for (int i = 0; i < TestTime.Ticks(1.5f) && guard.LastBlockTick < 0; i++) defSim.Step();
            Assert.GreaterOrEqual(guard.LastBlockTick, 0, "VespaGuard must block LVL 1 Li Shuwen R glasses projectile");
            Assert.IsFalse(dR.Active, "Blocked glasses projectile must not trigger R strike sequence");
            float expectedBlocked = dLi.Agility * 0.845f * (1f - vespa.MagicResistance);
            Assert.AreEqual(expectedBlocked, vD.ShinCharge, 0.25f, "R glasses blockedDamage estimate must use CloseQuarters 0.845x AGI");

            var meleeDefSim = new Simulation();
            var mLi = SpawnLiShuwen(meleeDefSim, 0, 0f, 0f);
            var mVespa = SpawnVespa(meleeDefSim, 1, 160f, 0f);
            var mGuard = VespaGuard.Of(mVespa);
            Assert.IsTrue(meleeDefSim.AddTalentCurrency(mVespa, TalentTier.Yellow, 1));
            Assert.IsTrue(meleeDefSim.UnlockTalent(mVespa, VespaTalents.CautiousMovement));
            Assert.IsTrue(meleeDefSim.IssueCast(mVespa, mGuard, CastTarget.At(new Vector2(400f, 0f))));
            float mVespaHp = mVespa.Health;
            Assert.IsTrue(meleeDefSim.Apply(mLi, Order.CastOn(3, mVespa.Id, mVespa.Position)));
            for (int i = 0; i < TestTime.Ticks(0.75f); i++) meleeDefSim.Step();
            Assert.Less(mVespa.Health, mVespaHp, "No-LVL R melee strikes must bypass VespaGuard defense");
            Assert.Less(mGuard.LastBlockTick, 0, "No-LVL R melee strikes must not trigger VespaGuard block");
        }

        [Test]
        public void YinYangFlow_ExtendsShredDuration_BoostsHarmonyAndDestructionGain_DoesNotBoostMeditationHeal()
        {
            // 1. Shred duration 10s -> 12s (initial, refresh, and LethalShadow slow-shred).
            var baseSim = new Simulation();
            var baseLi = SpawnLiShuwen(baseSim, 0, 0f, 0f);
            var baseEnemy = baseSim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            var baseD = LiShuwenD.Of(baseLi);

            var talSim = new Simulation();
            var talLi = SpawnLiShuwen(talSim, 0, 0f, 0f);
            var talEnemy = talSim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            var talD = LiShuwenD.Of(talLi);
            UnlockWhite(talSim, talLi, LiShuwenTalents.YinYangFlow);
            Assert.IsTrue(LiShuwenTalents.HasYinYangFlow(talLi));

            Assert.AreEqual(10f, baseD.EffectiveShredDuration(baseLi), 1e-4f);
            Assert.AreEqual(12f, talD.EffectiveShredDuration(talLi), 1e-4f);

            // 2. Destruction gain from skill damage dealt: +15% (3.75 -> 4.3125 per 100 damage).
            Assert.AreEqual(400f, LiShuwenTalents.DealSkillDamage(baseSim, baseLi, baseEnemy, 400f / (1f - baseEnemy.MagicResistance)), 1e-2f);
            Assert.AreEqual(400f, LiShuwenTalents.DealSkillDamage(talSim, talLi, talEnemy, 400f / (1f - talEnemy.MagicResistance)), 1e-2f);
            Assert.AreEqual(15.0f, baseD.Destruction, 1e-3f);
            Assert.AreEqual(15.0f * 1.15f, talD.Destruction, 1e-3f, "YinYangFlow must boost Destruction gain by +15%");

            var baseShred = LiShuwenShredModifier.Of(baseEnemy);
            var talShred = LiShuwenShredModifier.Of(talEnemy);
            Assert.IsNotNull(baseShred);
            Assert.IsNotNull(talShred);
            Assert.AreEqual(10f, baseShred.Remaining, 1e-3f);
            Assert.AreEqual(12f, talShred.Remaining, 1e-3f);
            Assert.AreEqual(12f, talShred.TotalDuration, 1e-3f);

            // Refresh shred after 2s restores to 12s.
            for (int i = 0; i < TestTime.Ticks(2.0f); i++) talSim.Step();
            Assert.Less(talShred.Remaining, 10.5f);
            LiShuwenTalents.DealSkillDamage(talSim, talLi, talEnemy, 100f);
            Assert.AreEqual(12f, talShred.Remaining, 1e-3f);

            // Also works under LethalShadow (Red #1 slow shred).
            var redSim = new Simulation();
            var redLi = SpawnLiShuwen(redSim, 0, 0f, 0f);
            var redEnemy = redSim.Spawn(1, new Vector2(200f, 0f), 5000f, 300f, Loadouts.Proto);
            Simulation.Face(redEnemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(redSim.AddTalentCurrency(redLi, TalentTier.Red, 1));
            Assert.IsTrue(redSim.UnlockTalent(redLi, LiShuwenTalents.LethalShadow));
            UnlockWhite(redSim, redLi, LiShuwenTalents.YinYangFlow);
            LiShuwenTalents.DealSkillDamage(redSim, redLi, redEnemy, 200f);
            var redShred = LiShuwenShredModifier.Of(redEnemy);
            Assert.IsNotNull(redShred);
            Assert.AreEqual(12f, redShred.Remaining, 1e-3f);
            Assert.AreEqual(2f * 3.75f * 1.15f, LiShuwenD.Of(redLi).Destruction, 1e-3f);

            // 3. Harmony gain in Meditation: +15% (12.5/s -> 14.375/s).
            var hBaseSim = new Simulation();
            var hBaseLi = SpawnLiShuwen(hBaseSim, 0, 0f, 0f);
            var hBaseD = LiShuwenD.Of(hBaseLi);

            var hTalSim = new Simulation();
            var hTalLi = SpawnLiShuwen(hTalSim, 0, 0f, 0f);
            var hTalD = LiShuwenD.Of(hTalLi);
            UnlockWhite(hTalSim, hTalLi, LiShuwenTalents.YinYangFlow);

            // Enter Meditation cleanly on both.
            for (int i = 0; i < TestTime.Ticks(1.0f) && (!hBaseD.IsMeditating || !hTalD.IsMeditating); i++)
            {
                hBaseSim.Step();
                hTalSim.Step();
            }
            Assert.IsTrue(hBaseD.IsMeditating);
            Assert.IsTrue(hTalD.IsMeditating);

            float hBaseStart = hBaseD.Harmony;
            float hTalStart = hTalD.Harmony;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                hBaseSim.Step();
                hTalSim.Step();
            }
            float baseGain = hBaseD.Harmony - hBaseStart;
            float talGain = hTalD.Harmony - hTalStart;
            Assert.AreEqual(12.5f, baseGain, 0.2f);
            Assert.AreEqual(14.375f, talGain, 0.2f, "YinYangFlow must boost Meditation Harmony gain by +15%");

            // 4. YinYangFlow must NOT boost Meditation healing (verify at capped 100 Harmony where both have identical HealingMultiplier).
            for (int i = 0; i < TestTime.Ticks(12.0f); i++)
            {
                hBaseSim.Step();
                hTalSim.Step();
            }
            Assert.AreEqual(100f, hBaseD.Harmony, 1e-3f);
            Assert.AreEqual(100f, hTalD.Harmony, 1e-3f);
            Assert.AreEqual(hBaseLi.HealingMultiplier, hTalLi.HealingMultiplier, 1e-4f,
                "YinYangFlow must not alter HealingMultiplier");

            hBaseLi.Health = 1000f;
            hTalLi.Health = 1000f;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                hBaseSim.Step();
                hTalSim.Step();
            }
            Assert.AreEqual(hBaseLi.Health, hTalLi.Health, 1e-3f,
                "YinYangFlow must NOT grant any Meditation heal bonus");
            Assert.AreEqual(1135f, hTalLi.Health, 0.5f);
        }

        [Test]
        public void D_HarmonyAndDestructionGain_ScaleWithIlyasvielBlessing_WithoutAffectingLoss()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var ilya = sim.SpawnMaster(li, Loadouts.Ilyasviel);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            enemy.BaseMagicResistance = 0f;
            enemy.MagicResistance = 0f;
            var d = LiShuwenD.Of(li);
            var blessing = IlyasvielBlessing.Of(ilya);

            // Base Ilyasviel F (+15% outgoing damage, +25% resource gain).
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero).WithMaster()));
            for (int i = 0; i < TestTime.Ticks(blessing.CastTime + 0.05f); i++) sim.Step();
            Assert.AreEqual(1.15f, li.OutgoingDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.25f, li.ResourceGainMultiplier, 1e-4f);

            // Wait until meditating, then measure 1.0 s of Harmony gain: 12.5/s * 1.25 = 15.625/s.
            for (int i = 0; i < TestTime.Ticks(1.0f) && !d.IsMeditating; i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            float harmBefore = d.Harmony;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(15.625f, d.Harmony - harmBefore, 0.25f, "Base Ilyasviel F must boost Harmony gain by +25%");

            // Destruction gain from skill damage dealt: 200 raw * 1.15 = 230 dealt -> 2.3 * 3.75 * 1.25 = 10.78125 Destruction;
            // Harmony loss must NOT scale with ResourceGainMultiplier: 2.3 * 8 = 18.4 loss (not * 1.25).
            float harmBeforeHit = d.Harmony;
            float dealt = LiShuwenTalents.DealSkillDamage(sim, li, enemy, 200f);
            Assert.AreEqual(230f, dealt, 1e-2f);
            Assert.AreEqual(2.3f * 3.75f * 1.25f, d.Destruction, 1e-3f, "Base Ilyasviel F must boost Destruction gain by +25%");
            Assert.AreEqual(Math.Max(0f, harmBeforeHit - 2.3f * 8f), d.Harmony, 1e-2f, "Harmony loss must not scale with ResourceGainMultiplier");

            // Upgraded Ilyasviel F (+25% outgoing damage, +35% resource gain) + YinYangFlow (+15%).
            ilya.MasterUpgraded = true;
            blessing.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(li, Order.Cast(4, Vector2.Zero).WithMaster()));
            for (int i = 0; i < TestTime.Ticks(blessing.CastTime + 0.05f); i++) sim.Step();
            Assert.AreEqual(1.35f, li.ResourceGainMultiplier, 1e-4f);

            UnlockWhite(sim, li, LiShuwenTalents.YinYangFlow);
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true); // clear MR shred from first hit so dealt is exact 250
            float destBeforeUp = d.Destruction;
            float dealtUp = LiShuwenTalents.DealSkillDamage(sim, li, enemy, 200f);
            Assert.AreEqual(250f, dealtUp, 1e-2f);
            Assert.AreEqual(destBeforeUp + 2.5f * 3.75f * 1.15f * 1.35f, d.Destruction, 1e-3f,
                "Upgraded Ilyasviel F (+35%) must stack multiplicatively with YinYangFlow (+15%) for Destruction gain");

            // Taking damage reduces Destruction at unscaled rate (1.25 per 100 damage taken).
            float destBeforeTaken = d.Destruction;
            float taken = sim.ApplyDamage(enemy, li, 200f);
            Assert.AreEqual(destBeforeTaken - (taken / 100f) * d.DestructionLossPer100DamageTaken, d.Destruction, 1e-2f,
                "Destruction loss from damage taken must not scale with ResourceGainMultiplier");

            // Upgraded Ilyasviel F (+35%) + YinYangFlow (+15%) Harmony gain: 12.5 * 1.15 * 1.35 = 19.40625/s,
            // while Destruction decay during Meditation stays unscaled at 12/s.
            for (int i = 0; i < TestTime.Ticks(1.0f) && !d.IsMeditating; i++) sim.Step();
            Assert.IsTrue(d.IsMeditating);
            float harmUpStart = d.Harmony;
            float destMedStart = d.Destruction;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            Assert.AreEqual(12.5f * 1.15f * 1.35f, d.Harmony - harmUpStart, 0.3f,
                "Upgraded Ilyasviel F (+35%) must stack multiplicatively with YinYangFlow (+15%) for Harmony gain");
            Assert.AreEqual(Math.Max(0f, destMedStart - 12f), d.Destruction, 0.3f,
                "Meditation Destruction decay must not scale with ResourceGainMultiplier");
        }

        [Test]
        public void TwinBarge_QQ2WE_PredictsWKnockback_WallStop_Flurry_AndNeverBackHits()
        {
            // 1. Full Q -> Q2 -> W (base) -> E combo (both untalented Red and Harmony Red 2 high-shred knockback):
            //    W knocks the enemy away during E's 0.2s windup; the clone must mirror across the landing spot
            //    so the enemy never flies through/past the clone, and both collide on the exact same tick.
            foreach (bool withHarmony in new[] { false, true })
            {
                var sim = new Simulation();
                var li = SpawnLiShuwen(sim, 0, 0f, 0f);
                var enemy = sim.Spawn(1, new Vector2(300f, 0f), 20000f, 300f, Loadouts.Proto);
                var q = LiShuwenQ.Of(li);
                var q2 = LiShuwenQRecast.Of(li);
                var w = LiShuwenW.Of(li);
                var e = LiShuwenE.Of(li);

                Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
                Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.TwinBarge));
                if (withHarmony)
                {
                    Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
                    Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
                }

                // Q quick-cast -> hit -> Q2 teleport to ArriveOffset (100u) from enemy.
                Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.10f); i++) sim.Step();
                Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.5f) && !q.RecastOpen; i++) sim.Step();
                Assert.IsTrue(q.RecastOpen, "Q must hit and open Q2");

                Assert.IsTrue(sim.Apply(li, Order.Cast(0, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(0.5f) && q2.HitSeq == 0; i++) sim.Step();
                Assert.AreEqual(1, q2.HitSeq, "Q2 must teleport and hit");

                // Cast W -> wait until W lands and starts knocking enemy away from Li Shuwen.
                Assert.IsTrue(sim.Apply(li, Order.CastOn(1, enemy.Id, enemy.Position)));
                for (int i = 0; i < TestTime.Ticks(w.CastTime + 0.1f) && w.HitSeq == 0; i++) sim.Step();
                Assert.AreEqual(1, w.HitSeq, "W must hit after Q2");
                Assert.IsNotNull(enemy.Knockback, "W must knock enemy back");

                // Immediately cast E toward the knocked-back enemy!
                var aimDir = Vector2.Normalize(enemy.Position - li.Position);
                Assert.IsTrue(sim.Apply(li, Order.Cast(2, li.Position + aimDir * 500f)));
                Assert.AreEqual(LiShuwenECloneStage.Windup, e.CloneStage);
                float kbEndAlong = Vector2.Dot(enemy.Knockback.End - li.Position, aimDir);
                float cloneAlong = Vector2.Dot(e.CloneStart - li.Position, aimDir);
                Assert.AreEqual(kbEndAlong * 2f, cloneAlong, 4f,
                    $"TwinBarge clone must mirror across W knockback landing spot (harmony={withHarmony}), never behind the flying enemy");

                long realHitTick = -1, wallHitTick = -1;
                float launchDelay = -1f, launchSpeed = -1f;
                for (int i = 0; i < TestTime.Ticks(1.0f); i++)
                {
                    sim.Step();
                    if (launchDelay < 0f && e.CloneStage == LiShuwenECloneStage.Dashing)
                    {
                        launchDelay = e.CloneDelay;
                        launchSpeed = e.CloneSpeed;
                    }
                    if (realHitTick < 0 && e.HitSeq > 0) realHitTick = sim.Tick;
                    if (wallHitTick < 0 && e.WallHitSeq > 0) wallHitTick = sim.Tick;
                }
                Assert.AreEqual(0f, launchDelay, 0.005f, $"TwinBarge clone must launch without freezing (harmony={withHarmony})");
                Assert.AreEqual(e.DashSpeed, launchSpeed, 25f, $"TwinBarge clone must launch at normal dash speed (harmony={withHarmony})");
                Assert.Greater(realHitTick, 0, $"Real E must hit after W (harmony={withHarmony})");
                Assert.AreEqual(realHitTick, wallHitTick,
                    $"Real Li Shuwen and clone must sandwich on the exact same tick in Q-Q2-W-E (harmony={withHarmony})");
                Assert.AreEqual(0, e.CloneHitSeq, "Sandwich must not play regular solo clone hit");
                Assert.AreEqual(1, e.WallHitSeq);
                Assert.IsNull(enemy.Knockback, "Sandwich must halt knockback");
            }

            // 2. W knockback clipped early by a wall: clone predicts the wall-stop point, not the unclipped knockback end.
            int gw = 20, gh = 10;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 0; r < gh; r++)
            for (int c = 0; c < gw; c++)
            {
                int idx = r * gw + c;
                flags[idx] = (c == 6 || c == 7) ? MapNavGrid.NavSightBlocked : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var wallSim = new Simulation { Nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights) };
            var liW = SpawnLiShuwen(wallSim, 0, 128f, 320f);
            var enemyW = wallSim.Spawn(1, new Vector2(228f, 320f), 20000f, 300f, Loadouts.Proto);
            var wWall = LiShuwenW.Of(liW);
            var eWall = LiShuwenE.Of(liW);
            Assert.IsTrue(wallSim.AddTalentCurrency(liW, TalentTier.Yellow, 1));
            Assert.IsTrue(wallSim.UnlockTalent(liW, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(wallSim.Apply(liW, Order.CastOn(1, enemyW.Id, enemyW.Position)));
            for (int i = 0; i < TestTime.Ticks(wWall.CastTime + 0.1f) && wWall.HitSeq == 0; i++) wallSim.Step();
            Assert.IsTrue(wallSim.Apply(liW, Order.Cast(2, new Vector2(600f, 320f))));
            float wallStopMaxCloneX = 128f + (384f - 128f) * 2f; // wall starts at c=6 (x=384)
            Assert.LessOrEqual(eWall.CloneStart.X, wallStopMaxCloneX + 8f,
                "Clone must mirror across the wall-clipped knockback stop, not past the wall");
            long wallRealTick = -1, wallSlamTick = -1;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                wallSim.Step();
                if (wallRealTick < 0 && eWall.HitSeq > 0) wallRealTick = wallSim.Tick;
                if (wallSlamTick < 0 && eWall.WallHitSeq > 0) wallSlamTick = wallSim.Tick;
            }
            Assert.Greater(wallRealTick, 0);
            Assert.AreEqual(wallRealTick, wallSlamTick, "W-into-wall + E must sandwich on the exact same tick");

            // 3. W Flurry Finisher knocking enemy TOWARD Li Shuwen (after Li backs up) + E:
            //    clone mirrors across the mid-air intercept spot (+93) instead of the stale far start position (+650).
            var flSim = new Simulation();
            var liF = SpawnLiShuwen(flSim, 0, -150f, 0f);
            var enemyF = flSim.Spawn(1, new Vector2(250f, 0f), 20000f, 300f, Loadouts.Proto);
            var eF = LiShuwenE.Of(liF);
            Assert.IsTrue(flSim.AddTalentCurrency(liF, TalentTier.Yellow, 2));
            Assert.IsTrue(flSim.UnlockTalent(liF, LiShuwenTalents.FlurryOfStrikes));
            Assert.IsTrue(flSim.UnlockTalent(liF, LiShuwenTalents.TwinBarge));
            // Simulate W Finisher knocking enemy 360u toward Li Shuwen (-X): 250 -> -110 over 0.28s.
            flSim.ApplyKnockback(enemyF, liF, -Vector2.UnitX, 360f, 0.28f);
            Assert.IsTrue(flSim.Apply(liF, Order.Cast(2, new Vector2(250f, 0f))));
            // Intercept occurs at x ~ -28.5 (along ~121.5 from -150) -> mirrored clone at ~ +93 (NOT stale +650!).
            Assert.Less(eF.CloneStart.X, 130f,
                "TwinBarge must mirror across W Finisher knockback intercept spot instead of stale far position");
            long flRealTick = -1, flWallTick = -1;
            float flSpeed = -1f;
            for (int i = 0; i < TestTime.Ticks(1.0f); i++)
            {
                flSim.Step();
                if (flSpeed < 0f && eF.CloneStage == LiShuwenECloneStage.Dashing) flSpeed = eF.CloneSpeed;
                if (flRealTick < 0 && eF.HitSeq > 0) flRealTick = flSim.Tick;
                if (flWallTick < 0 && eF.WallHitSeq > 0) flWallTick = flSim.Tick;
            }
            Assert.AreEqual(eF.DashSpeed, flSpeed, 30f, "Mirrored intercept clone must not warp at boosted speed");
            Assert.Greater(flRealTick, 0);
            Assert.AreEqual(flRealTick, flWallTick, "Finisher knockback toward Li + E must sandwich on the exact same tick");

            // 4. Enemy blinking/moving BEHIND CloneStart during windup must NOT freeze the clone with CloneDelay
            //    and must NOT be struck behind the clone's back (FrontOnly).
            var backSim = new Simulation();
            var liB = SpawnLiShuwen(backSim, 0, 0f, 0f);
            var enemyB = backSim.Spawn(1, new Vector2(120f, 0f), 20000f, 300f, Loadouts.Proto);
            var eB = LiShuwenE.Of(liB);
            Assert.IsTrue(backSim.AddTalentCurrency(liB, TalentTier.Yellow, 1));
            Assert.IsTrue(backSim.UnlockTalent(liB, LiShuwenTalents.TwinBarge));
            Assert.IsTrue(backSim.Apply(liB, Order.Cast(2, new Vector2(600f, 0f))));
            Assert.AreEqual(240f, eB.CloneStart.X, 1e-2f);
            // Mid-windup, enemy blinks to x=310 (70u BEHIND CloneStart=240, within 144u radius if FrontOnly were false).
            backSim.Step();
            enemyB.Position = new Vector2(310f, 0f);
            float behindDelay = -1f;
            for (int i = 0; i < TestTime.Ticks(0.6f); i++)
            {
                backSim.Step();
                if (behindDelay < 0f && eB.CloneStage == LiShuwenECloneStage.Dashing)
                    behindDelay = eB.CloneDelay;
            }
            Assert.AreEqual(0f, behindDelay, 1e-4f, "Clone must not stall with CloneDelay for an enemy behind CloneStart");
            Assert.AreEqual(0, eB.CloneHitSeq, "Clone must not hit an enemy standing behind its back");
            Assert.AreEqual(0, eB.WallHitSeq, "Clone must not sandwich an enemy standing behind its back");
        }
    }
}
