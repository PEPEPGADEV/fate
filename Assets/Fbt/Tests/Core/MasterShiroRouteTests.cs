using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [Ignore("Shirou route choice temporarily disabled (ShiroEvolution.RoutesEnabled = false); kept for future return.")]
    public sealed class MasterShiroRouteTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static (Simulation sim, Unit hero, Unit master, ShiroSwordBarrage barrage, int fSlot) SpawnAtStage4(
            string heroLoadout = Loadouts.Ikki, bool universalShop = false, bool stage7 = false)
        {
            var sim = new Simulation();
            sim.Rounds.UniversalShop = universalShop;
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);
            master.MasterMaxMana = stage7 ? 6 : 3;
            master.MasterMana = master.MasterMaxMana;
            if (stage7) master.MasterUpgraded = true;
            MasterCore.SpendMana(master, ShiroEvolution.Stage4SpentThreshold, wtf: false);
            ShiroEvolution.Sync(sim, master);
            var barrage = ShiroSwordBarrage.Of(master);
            int fSlot = -1;
            for (int i = 0; i < master.Abilities.Count; i++)
                if (master.Abilities[i] == barrage) { fSlot = i; break; }
            return (sim, hero, master, barrage, fSlot);
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = (int)MathF.Ceiling(seconds * Simulation.TickRate);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void RouteChoice_LockedBeforeStage4_PermanentInMatch_SwitchableInTraining()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);

            Assert.IsFalse(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate), "Route must stay locked before Stage 4");

            master.MasterMaxMana = 3;
            master.MasterMana = 3;
            MasterCore.SpendMana(master, ShiroEvolution.Stage4SpentThreshold, wtf: false);
            ShiroEvolution.Sync(sim, master);

            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate));
            Assert.AreEqual(ShiroRoute.Fate, ShiroEvolution.ActiveRoute(master));
            Assert.IsFalse(sim.SelectMasterRoute(hero, (int)ShiroRoute.Ubw), "Normal match locks route once chosen");

            sim.Rounds.UniversalShop = true;
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.HeavensFeel), "Training mode allows switching routes");
            Assert.AreEqual(ShiroRoute.HeavensFeel, ShiroEvolution.ActiveRoute(master));
        }

        [Test]
        public void Routes_ApplyDistinctBuffsAndDebuffs_AndAvalonRegen()
        {
            var (sim, hero, master, _, _) = SpawnAtStage4(universalShop: true, stage7: true);
            var evo = ShiroEvolutionModifier.Of(hero);
            var proj = ShiroProjection.Of(master);

            // Fate: +15% DR (Stage 7), +10% MR (+20% total), +28 HP/s Avalon regen, -12% outgoing dmg, +10% CD delta
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate));
            Assert.AreEqual(15f, evo.IncomingDamageReductionPercent, 1e-3f);
            Assert.AreEqual(0.20f, evo.MagicResistanceBonus, 1e-4f);
            Assert.AreEqual(-12f, evo.OutgoingDamagePercent, 1e-3f);
            Assert.AreEqual(0f, evo.CooldownPercent, 1e-3f);
            hero.Health = 1000f;
            StepSeconds(sim, 1f);
            Assert.Greater(hero.Health, 1020f, "Fate Avalon regen must heal alive hero");

            // UBW: -20% total CDR, +15% total stats, +10% extra projection discount, +10% incoming amp
            int fateDiscount = proj.DiscountPercent(master);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Ubw));
            Assert.AreEqual(15f, evo.AllStatsPercent, 1e-3f);
            Assert.AreEqual(-20f, evo.CooldownPercent, 1e-3f);
            Assert.AreEqual(10f, evo.IncomingDamageAmpPercent, 1e-3f);
            Assert.AreEqual(fateDiscount + 10, proj.DiscountPercent(master));

            // Heaven's Feel: +40% total stats (Stage 7), +15% outgoing dmg, +8% MS, -10% net MR, +18% incoming amp, -25% healing
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.HeavensFeel));
            Assert.AreEqual(40f, evo.AllStatsPercent, 1e-3f);
            Assert.AreEqual(15f, evo.OutgoingDamagePercent, 1e-3f);
            Assert.AreEqual(8f, evo.MoveSpeedPercent, 1e-3f);
            Assert.AreEqual(-0.10f, evo.MagicResistanceBonus, 1e-4f);
            Assert.AreEqual(18f, evo.IncomingDamageAmpPercent, 1e-3f);
            Assert.AreEqual(25f, evo.IncomingHealingReductionPercent, 1e-3f);
        }

        [Test]
        public void Fate_Caliburn_DealsWaveDamageStunKnockback_AndHealsHeroAtStage5Upgrade()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate));
            Assert.IsInstanceOf<ShiroCaliburn>(sim.ActiveForm(master, fSlot));

            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            hero.Health = 1200f;
            float enemyHpBefore = enemy.Health;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(400f, 0f)).WithMaster(true)));
            StepSeconds(sim, 0.72f);

            Assert.Less(enemy.Health, enemyHpBefore - 150f, "Caliburn wave must deal heavy magical damage");
            Assert.IsTrue(enemy.IsStunned, "Caliburn wave must stun struck enemy");
            Assert.Greater(enemy.Position.X, 360f, "Caliburn wave must knock back struck enemy");
            Assert.Greater(hero.Health, 1380f, "Stage 5 + Upgrade Caliburn must heal owner hero via Avalon");
            Assert.Greater(barrage.CooldownRemaining, 10f, "Caliburn must share F cooldown with base slot");
        }

        [Test]
        public void Fate_Caliburn_WaveTravelsProgressively_AndRoundTripsMidWaveSnapshot()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate));

            var nearEnemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            var farEnemy = sim.Spawn(1, new Vector2(620f, 0f), 3000f, 300f, Loadouts.Ikki);
            float nearHp0 = nearEnemy.Health;
            float farHp0 = farEnemy.Health;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(650f, 0f)).WithMaster(true)));
            // Right after CastTime (0.44s), near enemy is hit immediately at blade impact while far enemy (620u) waits for wave!
            StepSeconds(sim, 0.46f);
            Assert.Less(nearEnemy.Health, nearHp0 - 150f, "Near enemy must be hit immediately at blade strike");
            Assert.AreEqual(farHp0, farEnemy.Health, 1e-2f, "Far enemy must NOT be hit before traveling wave arrives");
            Assert.IsTrue(barrage.Caliburn.WaveActive, "Caliburn wave must still be traveling mid-flight");

            // Snapshot mid-wave must preserve active wave state cleanly
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                var mirror = new Simulation(isAuthority: false);
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
                var mCal = ShiroCaliburn.Of(mirror.GetUnit(master.Id));
                Assert.IsTrue(mCal.WaveActive, "Mid-wave snapshot must preserve WaveActive");
                Assert.Greater(mCal.WaveProgress, 80f);
            }

            // Once wave finishes traveling (~0.24s), far enemy is hit too
            StepSeconds(sim, 0.30f);
            Assert.Less(farEnemy.Health, farHp0 - 150f, "Far enemy must be hit when golden wave reaches them");
            Assert.IsFalse(barrage.Caliburn.WaveActive, "Caliburn wave must deactivate after WaveLength");
        }

        [Test]
        public void HeavensFeel_NineLives_DashesAndLandsFlurryPlusFinisher_RespectsSharedCooldown()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.HeavensFeel));
            Assert.IsInstanceOf<ShiroNineLives>(sim.ActiveForm(master, fSlot));

            var enemy = sim.Spawn(1, new Vector2(520f, 0f), 4000f, 300f, Loadouts.Zenitsu);
            float enemyHpBefore = enemy.Health;

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            // Mid-flurry snapshot round-trip preserves SlashHitDone, SlashesDone, and PhaseTimer!
            StepSeconds(sim, 0.90f);
            var nl = barrage.NineLives;
            Assert.AreEqual(ShiroNineLives.StrikePhase.Flurry, nl.Phase, "Nine Lives must be mid-Flurry at t=0.90s");
            {
                using var ms = new MemoryStream();
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w);
                ms.Position = 0;
                var mirror = new Simulation(isAuthority: false);
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
                var mNl = ShiroNineLives.Of(mirror.GetUnit(master.Id));
                Assert.AreEqual(nl.Phase, mNl.Phase);
                Assert.AreEqual(nl.SlashesDone, mNl.SlashesDone);
                Assert.AreEqual(nl.SlashHitDone, mNl.SlashHitDone);
                Assert.AreEqual(nl.PhaseTimer, mNl.PhaseTimer, 1e-4f);
            }
            StepSeconds(sim, 1.30f);

            Assert.Less(enemy.Health, enemyHpBefore - 250f, "Nine Lives 8-slash flurry + finisher must deal substantial damage");
            Assert.Greater(enemy.Position.X, 520f, "Nine Lives 9th finisher must knock back target");
            Assert.Greater(barrage.CooldownRemaining, 10f);
            Assert.AreEqual(barrage.CooldownRemaining, barrage.Azoth.CooldownRemaining, 1e-3f, "Nine Lives and Azoth must share cooldown");
        }

        [Test]
        public void HeavensFeel_ToggleToAzoth_StrongDispelsBuffs_AndRefundsCooldownOnStage5Upgrade()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.HeavensFeel));
            Assert.IsInstanceOf<ShiroNineLives>(sim.ActiveForm(master, fSlot));

            // Right-click toggle switches HF active form to Azoth
            Assert.IsTrue(sim.ToggleAbilityMode(master, fSlot));
            Assert.IsInstanceOf<ShiroAzoth>(sim.ActiveForm(master, fSlot));

            var enemy = sim.Spawn(1, new Vector2(420f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            // Apply a buff that requires Strong Dispel (ShiroSwordOrbitModifier only dispels with strong: true)
            var orbit = sim.ApplyModifier<ShiroSwordOrbitModifier>(enemy, enemy, 12f, bypassInvulnerability: true);
            orbit.InitSlots(2);
            Assert.IsNotNull(ShiroSwordOrbitModifier.Of(enemy));

            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            StepSeconds(sim, 0.50f);

            Assert.IsNull(ShiroSwordOrbitModifier.Of(enemy), "Azoth must strong-dispel enemy buffs");
            Assert.Less(enemy.Health, enemyHpBefore - 120f, "Azoth must deal magical damage");
            // Base CD 25s, Stage 6 -10% -> 22.5s, 35% dispel refund -> ~14.6s
            Assert.Less(barrage.CooldownRemaining, 16.5f, "Azoth Stage 5+Upg must refund 35% CD when stripping a buff");
            Assert.AreEqual(barrage.CooldownRemaining, barrage.NineLives.CooldownRemaining, 1e-3f);
        }

        [Test]
        public void Snapshot_RoundTripsRouteAndHeavensFeelMode()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.HeavensFeel));
            Assert.IsTrue(sim.ToggleAbilityMode(master, fSlot));

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);
            ms.Position = 0;

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var mMaster = mirror.GetUnit(master.Id);
            var mHero = mirror.GetUnit(hero.Id);
            var mBarrage = ShiroSwordBarrage.Of(mMaster);
            Assert.AreEqual(ShiroRoute.HeavensFeel, mBarrage.SelectedRoute);
            Assert.IsTrue(mBarrage.HfUseAzoth);
            Assert.IsInstanceOf<ShiroAzoth>(mirror.ActiveForm(mMaster, fSlot));
            Assert.AreEqual(ShiroRoute.HeavensFeel, ShiroEvolutionModifier.Of(mHero)?.Route);
        }

        [Test]
        public void Fate_ToggleToAvalon_StrongDispelsDebuffs_BlocksAttackAndCounterPulses()
        {
            var (sim, hero, master, barrage, fSlot) = SpawnAtStage4(stage7: true);
            Assert.IsTrue(sim.SelectMasterRoute(hero, (int)ShiroRoute.Fate));
            Assert.IsInstanceOf<ShiroCaliburn>(sim.ActiveForm(master, fSlot));

            // Right-click toggle switches Fate active form to Avalon and back, exposing AltSlotAbility on both forms
            Assert.AreSame(barrage.Avalon, barrage.Caliburn.AltSlotAbility(sim, master));
            Assert.IsTrue(sim.ToggleAbilityMode(master, fSlot));
            Assert.IsInstanceOf<ShiroAvalon>(sim.ActiveForm(master, fSlot));
            Assert.AreSame(barrage.Caliburn, barrage.Avalon.AltSlotAbility(sim, master));
            Assert.IsTrue(barrage.Avalon.IsToggleOn(master));

            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            sim.ApplyModifier<StunModifier>(hero, enemy, 2.0f, bypassInvulnerability: true);
            Assert.IsTrue(hero.IsStunned);
            hero.Health = 1000f;
            float enemyHpBefore = enemy.Health;

            // Avalon works even while owner hero is stunned
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 0.35f);

            Assert.IsFalse(hero.IsStunned, "Avalon must strong-dispel debuffs including stun");
            var avalonMod = ShiroAvalonModifier.Of(hero);
            Assert.IsNotNull(avalonMod, "Avalon modifier must be active on hero");
            Assert.AreEqual(4, avalonMod.DefenseLevel, "Stage 7 Avalon must grant LVL 4 defense");
            Assert.AreEqual(80f, avalonMod.IncomingDamageReductionPercent, 1e-3f);
            Assert.AreEqual(barrage.CooldownRemaining, barrage.Caliburn.CooldownRemaining, 1e-3f, "Avalon and Caliburn must share cooldown");

            // Enemy LVL 3 attack gets blocked by LVL 4 Avalon shield -> triggers Stage 5+Upg golden counter-pulse!
            var dir = Vector2.Normalize(hero.Position - enemy.Position);
            var res = sim.ResolveDefense(hero, 3, dir, enemy.Position, canParry: false, out _);
            Assert.AreEqual(DefenseResult.Blocked, res);
            DefenseModifier def = null;
            for (int i = 0; i < hero.Modifiers.Count; i++)
                if (hero.Modifiers[i] is DefenseModifier d) { def = d; break; }
            Assert.IsNotNull(def, "Avalon must apply a DefenseModifier");
            sim.NotifyDefenseBlockedDamage(hero, def, 100f, parried: false, attacker: enemy);

            Assert.Less(enemy.Health, enemyHpBefore - 100f, "Avalon counter-pulse must damage nearby enemy on block");
            Assert.IsTrue(enemy.IsStunned, "Avalon counter-pulse must stun nearby enemy");
            Assert.IsFalse(avalonMod.CounterArmed, "Avalon counter-pulse triggers once per cast");

            StepSeconds(sim, 1.0f);
            Assert.Greater(hero.Health, 1250f, "Avalon must rapidly heal protected hero");

            // Snapshot round-trip preserves FateUseAvalon + ShiroAvalonModifier
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);
            ms.Position = 0;

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            Assert.IsTrue(ShiroSwordBarrage.Of(mirror.GetUnit(master.Id)).FateUseAvalon);
            Assert.IsNotNull(ShiroAvalonModifier.Of(mirror.GetUnit(hero.Id)));
        }
    }
}
