using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class LeiHengTests
    {
        [SetUp]
        public void SetUp() => TestData.EnsureNpcLoaded();

        static Unit SpawnLeiHeng(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.LeiHengHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth", 2200f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.LeiHeng);
        }

        static byte[] Snapshot(Simulation sim)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w);
            return stream.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = (int)System.MathF.Ceiling(seconds / Simulation.TickDt);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static int IndexOf<T>(Unit unit) where T : Ability
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is T) return i;
            return -1;
        }

        [Test]
        public void Reload_RequiresFullCastTime_AndAbortsWithoutRefillWhenCancelled()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);
            Assert.IsNotNull(d);
            Assert.AreEqual(6, d.Ammo);

            d.Ammo = 1;
            int dSlot = Loadouts.Slots(Loadouts.LeiHeng)[3]; // D slot
            sim.Apply(lh, Order.Cast(dSlot, Vector2.Zero));
            StepSeconds(sim, 0.55f); // halfway through 1.1s cast
            Assert.AreEqual(1, d.Ammo, "Partial reload cast must not refill ammo early.");

            // Stun interrupts before 1.1s -> aborts without refilling!
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(400f, 0f));
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.5f);
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(1, d.Ammo, "Interrupted reload must abort without partial refill.");

            // Wait out cooldown and complete full 1.1s reload
            d.CooldownRemaining = 0f;
            sim.Apply(lh, Order.Cast(dSlot, Vector2.Zero));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(6, d.Ammo);
            Assert.AreEqual(LeiHengAmmoKind.Tigermark, d.LoadedKind);
        }

        [Test]
        public void ZeroAmmo_QStillExecutesAsUnpoweredSteelSlash_WithoutBurn()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);
            d.Ammo = 0;
            d.LoadedKind = LeiHengAmmoKind.None;

            float hpBefore = enemy.Health;
            sim.Apply(lh, Order.Cast(0, new Vector2(600f, 0f))); // Q
            StepSeconds(sim, 0.7f);

            Assert.Less(enemy.Health, hpBefore, "0-ammo Q should still deal base steel slash damage.");
            Assert.IsNull(LeiHengBurnModifier.Of(enemy), "0-ammo Q must not apply Burn.");
            Assert.LessOrEqual(lh.Position.X, 550f, "0-ammo Q uses shorter unpowered 540u dash distance.");
        }

        [Test]
        public void InnerStrength_Reaching100_ActivatesShin_AndReloadLoadsSavageRounds()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);
            d.Ammo = 2;

            d.GainInnerStrength(sim, lh, 100f);
            Assert.IsTrue(d.ShinActive);
            Assert.IsNotNull(ShinModifier.Of(lh));

            int dSlot = Loadouts.Slots(Loadouts.LeiHeng)[3];
            sim.Apply(lh, Order.Cast(dSlot, Vector2.Zero));
            StepSeconds(sim, 1.2f);

            Assert.AreEqual(6, d.Ammo);
            Assert.AreEqual(LeiHengAmmoKind.Savage, d.LoadedKind, "Reloading during Shin must load Crimson Savage Tigermark Rounds.");
        }

        [Test]
        public void ChachihuMomentum_IncreasesDamageFromBonusMoveSpeed_AndSuppressesWhenSlowed()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(600f, 0f));

            float baseMult = LeiHengD.ChachihuDamageMultiplier(lh);
            Assert.AreEqual(1f, baseMult, 1e-4f);

            // Activate F Overdrive (+95 MS) -> Chachihu grants +19% bonus damage
            int fIdx = IndexOf<LeiHengF>(lh);
            sim.Apply(lh, Order.Cast(fIdx, enemy.Position));
            StepSeconds(sim, 0.4f);

            float fastMult = LeiHengD.ChachihuDamageMultiplier(lh);
            Assert.Greater(fastMult, 1.15f, "Bonus MS above 315 must boost Chachihu damage multiplier.");

            // Apply a slow -> Chachihu immediately suppresses to 1.0x!
            lh.modifiers.Add(new LeiHengSlowModifier { Parent = lh, Caster = enemy, SlowPercent = 35f, TotalDuration = 2f, Remaining = 2f });
            Assert.AreEqual(1f, LeiHengD.ChachihuDamageMultiplier(lh), 1e-4f, "Slowing Lei Heng must immediately suppress Chachihu bonus damage.");
        }

        [Test]
        public void UnbreakableCoins_Deal35PercentChipAndBurnThroughBlockAgainstPrey_AndRespectProtection()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var defender = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 300f, Loadouts.Proto);
            Simulation.Face(defender, new Vector2(-1f, 0f), instant: true);

            // Mark defender with Prey via F
            int fIdx = IndexOf<LeiHengF>(lh);
            sim.Apply(lh, Order.Cast(fIdx, defender.Position));
            StepSeconds(sim, 0.4f);
            Assert.IsTrue(LeiHengPreyModifier.HasFrom(defender, lh));

            // Defender puts up an equal/higher LVL 2 frontal shield
            sim.ApplyDefense(defender, defender, level: 2, duration: 3f, angle: 180f, ParryKind.None);
            float hpBefore = defender.Health;

            // Cast Q1 (LVL 1 dash with Savage round) into LVL 2 shield -> dash is blocked, but deals 35% chip + Burn!
            sim.Apply(lh, Order.Cast(0, new Vector2(600f, 0f)));
            StepSeconds(sim, 0.5f);

            Assert.Less(defender.Health, hpBefore, "Unbreakable bullet hit against Prey must deal 35% chip damage through block.");
            Assert.IsNotNull(LeiHengBurnModifier.Of(defender), "Unbreakable bullet hit must apply Burn through block.");
            Assert.IsFalse(defender.IsStunned, "Unbreakable chip must not stun through block.");

            // True invulnerability (ProtectionModifier) must take ZERO chip damage
            defender.modifiers.Clear();
            sim.ApplyModifier<ProtectionModifier>(defender, defender, 2.0f);
            sim.ApplyDefense(defender, defender, level: 2, duration: 3f, angle: 180f, ParryKind.None);
            LeiHengQ.Of(lh).CooldownRemaining = 0f;
            LeiHengQ.Of(lh).RecastRemaining = 0f;
            float invulnHp = defender.Health;

            sim.Apply(lh, Order.Cast(0, defender.Position));
            StepSeconds(sim, 0.5f);
            Assert.AreEqual(invulnHp, defender.Health, 1e-3f, "True ProtectionModifier must block Unbreakable chip damage completely.");
        }

        [Test]
        public void SavageTigerslayerCombo_Ignites1Mang_FloorsAt1HpDuringPasses_AndExecutesOn6thBlitz()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var victim = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            victim.Health = 350f; // Low HP so passes 1..5 would easily kill without 1 HP floor!

            var d = LeiHengD.Of(lh);
            d.Ammo = 0;
            d.LoadedKind = LeiHengAmmoKind.None;

            var combo = LeiHengCombo.Of(lh);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            sim.Apply(lh, Order.Cast(gIdx, victim.Position));

            // Step into windup -> verify 1 Mang stack AND full Savage Tigermark cylinder loaded immediately!
            StepSeconds(sim, 0.2f);
            var mang = MangModifier.Of(lh);
            Assert.IsNotNull(mang, "G Combo windup must ignite MangModifier.");
            Assert.AreEqual(1, mang.Stacks, "Lei Heng must only have 1 Mang ring during G Combo.");
            Assert.AreEqual(d.EffectiveMaxAmmo(lh), d.Ammo, "G Combo cast windup must load a full cylinder.");
            Assert.AreEqual(LeiHengAmmoKind.Savage, d.LoadedKind, "G Combo cast windup must load Savage Tigermark Rounds.");

            // Step into heavy FlurryPass -> victim must be held at >= 1 HP and dashes must sweep boldly across victim!
            StepSeconds(sim, 2.4f);
            Assert.IsTrue(victim.IsAlive, "Victim must survive Coins 1..5 at 1 HP floor before Coin 6 blitz.");
            Assert.GreaterOrEqual(victim.Health, 1f);
            Assert.GreaterOrEqual(combo.PassOvershoot, 500f, "Combo passes must cover wide sweeping pass-through distances.");

            // Step tick-by-tick checking far ReIgnite standoff and landing cleanly IN FRONT OF victim on AerialBlitz!
            float reIgniteDist = 0f;
            bool reachedFinisher = false;
            for (int t = 0; t < 600; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.ReIgnite && reIgniteDist <= 0f)
                    reIgniteDist = Vector2.Distance(lh.Position, combo.VictimAnchor);
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    float landDist = Vector2.Distance(lh.Position, combo.VictimAnchor);
                    Assert.GreaterOrEqual(landDist, 150f, "6th-coin AerialBlitz must land IN FRONT OF the victim, not on top of them.");
                    Assert.LessOrEqual(landDist, 245f, "6th-coin AerialBlitz must stay within blade cleave reach of the victim.");
                    var toVictim = Vector2.Normalize(combo.VictimAnchor - lh.Position);
                    Assert.Greater(Vector2.Dot(lh.Facing, toVictim), 0.90f, "Lei Heng must face the victim on 6th-coin landing.");
                    Assert.IsTrue(combo.LastFinisherLethal, "Low-HP victim must flag LastFinisherLethal for vertical bisection.");
                    break;
                }
            }
            Assert.GreaterOrEqual(reIgniteDist, 550f, "Pre-jump Coin 5 must dash Lei Heng far away for a sweeping forward jump arc.");
            Assert.IsTrue(reachedFinisher, "G Combo must reach FinisherHold after AerialBlitz.");

            // Finish FinisherHold -> victim dies on Coin 6 detonation and Mang cleans up!
            StepSeconds(sim, 1.4f);
            Assert.IsFalse(victim.IsAlive, "Coin 6 Aerial Blitz + Tremor - Scorch must execute the low-HP victim.");
            Assert.IsFalse(combo.Active);
            Assert.IsNull(MangModifier.Of(lh), "Combo Mang ring must clean up once G Combo ends.");
        }

        [Test]
        public void SavageTigerslayerCombo_NonLethalFinisher_KnocksBackSurvivingVictim()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var victim = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            victim.MaxHealth = victim.Health = 8000f;

            var combo = LeiHengCombo.Of(lh);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            sim.Apply(lh, Order.Cast(gIdx, victim.Position));

            Vector2 anchor = victim.Position;
            bool reachedFinisher = false;
            for (int t = 0; t < 720; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    anchor = combo.VictimAnchor;
                    Assert.IsTrue(victim.IsAlive, "High-HP victim must survive Coin 6 finisher.");
                    Assert.IsFalse(combo.LastFinisherLethal, "Surviving victim must not flag LastFinisherLethal.");
                    Assert.IsNotNull(victim.Knockback, "Surviving victim must be knocked back on Coin 6 impact.");
                    break;
                }
            }
            Assert.IsTrue(reachedFinisher, "G Combo must reach FinisherHold.");

            StepSeconds(sim, 0.55f);
            float pushedDist = Vector2.Distance(victim.Position, anchor);
            Assert.GreaterOrEqual(pushedDist, 320f, "Non-lethal Coin 6 finisher must noticeably push the surviving enemy back.");
        }

        [Test]
        public void Snapshot_RoundTripsFullLeiHengState()
        {
            var server = new Simulation();
            var lh = SpawnLeiHeng(server, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(server, 1, new Vector2(360f, 0f));

            server.AddTalentCurrency(lh, TalentTier.White, 2);
            server.AddTalentCurrency(lh, TalentTier.Yellow, 2);
            server.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(server.UnlockTalent(lh, LeiHengTalents.ThumbMunitions));
            Assert.IsTrue(server.UnlockTalent(lh, LeiHengTalents.BlastVault));
            Assert.IsTrue(server.UnlockTalent(lh, LeiHengTalents.PerfectedFlurry));

            int fIdx = IndexOf<LeiHengF>(lh);
            server.Apply(lh, Order.Cast(fIdx, enemy.Position));
            StepSeconds(server, 0.4f);

            int eIdx = IndexOf<LeiHengE>(lh);
            server.Apply(lh, Order.Cast(eIdx, enemy.Position));
            StepSeconds(server, 0.50f); // mid E multi-hit stage!

            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "Lei Heng full combat + modifier + talent state must round-trip byte-for-byte.");
        }
    }
}
