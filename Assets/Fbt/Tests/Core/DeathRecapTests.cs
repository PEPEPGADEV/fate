using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class DeathRecapTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            using var r = new BinaryReader(ms);
            sim.ReadState(r);
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = 0; i < TestTime.Ticks(seconds); i++)
                sim.Step();
        }

        [Test]
        public void DeathRecap_TracksAbilitiesItemsBasicAttacksAndTypes_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var victim = sim.Spawn(0, Vector2.Zero, 800f, 320f, Loadouts.Ikki);
            var attacker = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Ikki);
            var master = sim.SpawnMaster(attacker, Loadouts.Rin);
            master.MasterMana = 5;

            // 1. Magical hero ability hit (Ikki Q, index 0) + barrier absorption.
            var barrier = sim.ApplyModifier<MetalBatBarrierModifier>(victim, victim, 10f);
            barrier.CurrentAmount = 50f;
            barrier.MaxAmount = 50f;
            sim.activeDamageAbilityCode = 0;
            sim.activeDamageSource = DamageSourceKind.Ability;
            float magDealt = sim.ApplyMagicalDamage(attacker, victim, 200f);
            sim.activeDamageAbilityCode = int.MinValue;

            // 2. Item damage (PigBrick).
            sim.activeDamageAbilityCode = -(int)ItemId.PigBrick - 2;
            sim.activeDamageSource = DamageSourceKind.Item;
            float itemDealt = sim.ApplyMagicalDamage(attacker, victim, 120f);
            sim.activeDamageAbilityCode = int.MinValue;

            // 3. Basic attack damage.
            sim.activeDamageSource = DamageSourceKind.BasicAttack;
            float atkDealt = sim.ApplyDamage(attacker, victim, 80f);
            sim.activeDamageSource = DamageSourceKind.Ability;

            // 4. Advance 2 s, then lethal Pure ability hit (Ikki T, index 6).
            Run(sim, 2.0);
            sim.activeDamageAbilityCode = 6;
            sim.activeDamageSource = DamageSourceKind.Ability;
            float pureDealt = sim.ApplyDamage(attacker, victim, 900f);
            sim.activeDamageAbilityCode = int.MinValue;

            Assert.IsFalse(victim.IsAlive);
            var recap = victim.DeathRecap;
            Assert.IsTrue(recap.HasData);
            Assert.AreEqual(1, recap.DeathId);
            Assert.AreEqual(attacker.Id, recap.KillerHeroId);
            Assert.AreEqual(magDealt + itemDealt + atkDealt + pureDealt, recap.TotalDamage, 0.5f);
            Assert.AreEqual(magDealt + itemDealt, recap.TotalMagicalDamage, 0.5f);
            Assert.AreEqual(pureDealt, recap.TotalPureDamage, 0.5f);
            Assert.AreEqual(atkDealt, recap.TotalAttackDamage, 0.5f);
            Assert.AreEqual(50f, recap.TotalBarrierAbsorbed, 0.5f);
            Assert.AreEqual(2.0f, recap.DurationSeconds, 0.05f);
            Assert.AreEqual(4, recap.Entries.Count);

            var kb = recap.Entries.Single(e => e.KillingBlow);
            Assert.AreEqual(DeathRecapSourceKind.HeroAbility, kb.SourceKind);
            Assert.AreEqual(6, kb.SourceIndex);
            Assert.AreEqual(DeathRecapDamageType.Pure, kb.DamageType);

            var itemEntry = recap.Entries.Single(e => e.SourceKind == DeathRecapSourceKind.Item);
            Assert.AreEqual((short)ItemId.PigBrick, itemEntry.SourceIndex);
            Assert.AreEqual(DeathRecapDamageType.Magical, itemEntry.DamageType);

            var atkEntry = recap.Entries.Single(e => e.SourceKind == DeathRecapSourceKind.BasicAttack);
            Assert.AreEqual(DeathRecapDamageType.Attack, atkEntry.DamageType);

            // Snapshot binary round-trip must preserve DeathRecap identically.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));

            var mirrorRecap = mirror.GetUnit(victim.Id).DeathRecap;
            Assert.AreEqual(recap.DeathId, mirrorRecap.DeathId);
            Assert.AreEqual(recap.KillerHeroId, mirrorRecap.KillerHeroId);
            Assert.AreEqual(recap.TotalDamage, mirrorRecap.TotalDamage, 0.01f);
            Assert.AreEqual(recap.TotalBarrierAbsorbed, mirrorRecap.TotalBarrierAbsorbed, 0.01f);
            Assert.AreEqual(recap.Entries.Count, mirrorRecap.Entries.Count);
            for (int i = 0; i < recap.Entries.Count; i++)
                Assert.AreEqual(recap.Entries[i], mirrorRecap.Entries[i]);
        }

        [Test]
        public void DeathRecap_ResetsStaleRollingDamageAfterIdleWindow_AndAttributesRealCastAndMaster()
        {
            var sim = new Simulation();
            var victim = sim.Spawn(0, Vector2.Zero, 350f, 320f);
            var attacker = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 320f, Loadouts.Ikki);
            attacker.BaseStrength = 65f;
            var ilya = sim.SpawnMaster(attacker, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            ilya.MasterMana = 5;

            // Early poke that should expire after > 15 s without taking damage.
            sim.activeDamageSource = DamageSourceKind.BasicAttack;
            sim.ApplyDamage(attacker, victim, 50f);
            sim.activeDamageSource = DamageSourceKind.Ability;

            Run(sim, DeathRecap.CombatResetIdleSeconds + 0.5);

            // Real Master R (HeraclesCharge, index 8) cast kills victim after idle gap.
            Assert.IsTrue(sim.Apply(attacker, Order.Cast(8, Vector2.Zero).WithMaster()));
            Run(sim, 4.0);

            Assert.IsFalse(victim.IsAlive);
            var recap = victim.DeathRecap;
            Assert.IsTrue(recap.HasData);
            Assert.AreEqual(attacker.Id, recap.KillerHeroId);
            Assert.IsFalse(recap.Entries.Any(e => e.SourceKind == DeathRecapSourceKind.BasicAttack),
                "Poke older than the idle reset window must not appear in Death Recap");
            Assert.IsTrue(recap.Entries.Any(e => e.SourceKind == DeathRecapSourceKind.MasterAbility && e.SourceIndex == 8),
                "Damage from Ilyasviel's HeraclesCharge (R) must be attributed to MasterAbility index 8");
        }

        [Test]
        public void DeathRecap_AttributesZenitsuMarkFinisherStepPostTurnToZenitsuD()
        {
            var sim = new Simulation();
            var victim = sim.Spawn(0, new Vector2(200f, 0f), 100f, 320f);
            var zenitsu = sim.Spawn(1, Vector2.Zero, 2000f, 320f, Loadouts.Zenitsu);
            zenitsu.BaseAgility = 80f;
            var d = ZenitsuD.Of(zenitsu);
            Assert.IsNotNull(d);
            int dIndex = zenitsu.abilities.IndexOf(d);
            Assert.GreaterOrEqual(dIndex, 0);

            // Simulate a completed charged dash that leaves a Thunder Mark finisher pending in StepPostTurn.
            d.MarkTarget(zenitsu, victim, d.MarkMinCharge);
            d.FinishDash(sim, zenitsu, DashEnd.Completed);
            Run(sim, ZenitsuD.FinisherDelay + 0.1);

            Assert.IsFalse(victim.IsAlive);
            var recap = victim.DeathRecap;
            Assert.IsTrue(recap.HasData);
            Assert.IsFalse(recap.Entries.Any(e => e.SourceKind == DeathRecapSourceKind.Unknown),
                "Zenitsu D mark finisher must not fall through to Unknown ('Прочий урон')");
            Assert.IsTrue(recap.Entries.Any(e =>
                    e.SourceKind == DeathRecapSourceKind.HeroAbility
                    && e.SourceIndex == dIndex
                    && e.DamageType == DeathRecapDamageType.Magical
                    && e.KillingBlow),
                "Zenitsu D mark finisher must be attributed to ZenitsuD as Magical killing blow");
        }
    }
}
