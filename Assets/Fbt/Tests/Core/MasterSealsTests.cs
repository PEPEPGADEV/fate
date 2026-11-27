// Created by ChatGPT/Codex.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class MasterSealsTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";

        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllMasterAndHeroData()
        {
            HeroData.Load(File.ReadAllText(HeroRoot + "ikki/ikki.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroRoot + "ikki/ikki_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroRoot + "zenitsu/zenitsu.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroRoot + "zenitsu/zenitsu_abilities.kv.txt"));
            foreach (string file in new[] { "common_abilities", "master_units", "kiritsugu", "rin", "ilyasviel", "len" })
                HeroData.Load(File.ReadAllText(MasterRoot + file + ".kv.txt"));
        }

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        void ClearCooldowns()
        {
            sim.Wtf = true;
            sim.Wtf = false;
        }

        (Unit hero, Unit master) SpawnPair(string heroLoadout, string masterLoadout, int team = 0, float x = 0f)
        {
            var hero = sim.Spawn(team, new Vector2(x, 0f), 2000f, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        [Test]
        public void SpawnMaster_SetsParkedStateManaPoolSlotsAndSealsResourceBar()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            Assert.AreEqual(UnitKind.Master, rin.Kind);
            Assert.AreEqual(MasterState.Parked, rin.MasterState);
            Assert.IsFalse(rin.IsTargetable, "Parked master is untargetable in holding area");
            Assert.AreEqual(1000f, rin.MaxHealth);
            Assert.AreEqual(7, rin.MasterMaxMana);
            Assert.AreEqual(7, rin.MasterMana);
            Assert.AreSame(hero, sim.GetHero(rin));
            Assert.AreSame(rin, sim.GetMaster(hero));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, -1, 3, 4, 5, 6 }, Loadouts.Slots(Loadouts.Rin));

            Assert.IsTrue(sim.TryGetResourceBar(rin, out var bar));
            Assert.AreEqual(ResourceBarStyle.Seals, bar.Style);
            Assert.AreEqual(7f, bar.Max, 0.01f);
            Assert.AreEqual(7f, bar.Value, 0.01f);
        }

        [Test]
        public void ManaRestore_RunsOnHeroClock_HalvesForIlyasviel_AndIgnoresWtf()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (_, ilya) = SpawnPair(Loadouts.Zenitsu, Loadouts.Ilyasviel, team: 1, x: 500f);
            Assert.AreEqual(5, kiri.MasterMaxMana);
            Assert.AreEqual(10, ilya.MasterMaxMana);
            Assert.AreEqual(90f, ManaRestoreAbility.Of(kiri).Cooldown, 0.01f);
            Assert.AreEqual(45f, ManaRestoreAbility.Of(ilya).Cooldown, 0.01f);

            kiri.MasterMana = 3;
            sim.Wtf = true;
            Assert.Greater(ManaRestoreAbility.Of(kiri).CooldownRemaining, 89f, "WTF must not reset ManaRestore cycle");

            hero.TimeScale = 2f; // Hero clock runs 2x faster -> 90s cycle completes in 45 real seconds.
            kiri.TimeScale = 0.5f;
            Run(44.5);
            Assert.AreEqual(3, kiri.MasterMana);
            Run(1.0);
            Assert.AreEqual(4, kiri.MasterMana, "+1 Command Seal after 90s of hero clock");
        }

        [Test]
        public void SealQ_DelayedTeleport_Clamps3000_EmpoweredGlobal_StunCancels_AndIlyaHalvesCd()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(5000f, 0f)).WithMaster()));
            Assert.AreEqual(6, rin.MasterMana);
            Assert.AreEqual(60f, rin.Abilities[0].CooldownRemaining, 0.05f);
            Run(2.9);
            Assert.AreEqual(0f, hero.Position.X, 0.01f);
            Run(0.2);
            Assert.AreEqual(3000f, hero.Position.X, 0.01f, "Clamped to 3000 game units");

            // Empowered: 0 mana cost (1 - 1), global range, and Ilyasviel halves seal cooldown (30s).
            var (hero2, ilya) = SpawnPair(Loadouts.Ikki, Loadouts.Ilyasviel, team: 1, x: -500f);
            ilya.MasterEmpowered = true;
            Assert.IsTrue(sim.Apply(hero2, Order.Cast(0, new Vector2(4500f, 0f)).WithMaster()));
            Assert.AreEqual(10, ilya.MasterMana, "Empowered 1-mana seal costs 0");
            Assert.AreEqual(30f, ilya.Abilities[0].CooldownRemaining, 0.05f, "Ilyasviel -50% seal cooldown");
            Run(3.05);
            Assert.AreEqual(4500f, hero2.Position.X, 0.01f, "Empowered Q is global");

            // Hero stun cancels pending Q recall while keeping cooldown spent.
            ClearCooldowns();
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(0f, 0f)).WithMaster()));
            Run(1.0);
            sim.ApplyModifier<StunModifier>(hero, hero2, 0.5f);
            Run(2.5);
            Assert.AreEqual(3000f, hero.Position.X, 0.01f, "Stun aborted delayed recall");
        }

        [Test]
        public void SealW_ShortTeleport_DispelsInterruptsClamps_AndEmpoweredClearsZenitsuMarks()
        {
            var (hero, kiri) = SpawnPair(Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemyZen, _) = SpawnPair(Loadouts.Zenitsu, Loadouts.Rin, team: 1, x: 900f);
            IkkiD.Of(hero).Radius = 0f;

            // Apply stun + clamp 1100.
            sim.ApplyModifier<StunModifier>(hero, enemyZen, 2f);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(1, new Vector2(5000f, 0f)).WithMaster()));
            Assert.IsFalse(hero.IsStunned, "Basic dispel cleared stun immediately");
            Assert.AreEqual(1100f, hero.Position.X, 0.01f);

            // Empowered W: strong dispel clears enemy Zenitsu D mark and doubles range to 2200.
            ClearCooldowns();
            kiri.MasterEmpowered = true;
            Assert.IsTrue(sim.Apply(enemyZen, Order.Cast(1, Vector2.Zero))); // Zenitsu D refill (+3 reserve)
            Run(0.45);
            Assert.IsTrue(sim.Apply(enemyZen, Order.Cast(0, new Vector2(1500f, 0f)))); // Full Q across hero at X=1100
            Run(0.3);
            Assert.IsTrue(ZenitsuD.Of(enemyZen).HasMark(hero.Id), "Enemy Zenitsu Q marked hero");

            Assert.IsTrue(sim.Apply(hero, Order.Cast(1, hero.Position + new Vector2(3000f, 0f)).WithMaster()));
            Assert.IsFalse(ZenitsuD.Of(enemyZen).HasMark(hero.Id), "Empowered W strong-dispelled Zenitsu D mark");
            Assert.AreEqual(1100f + 2200f, hero.Position.X, 0.05f, "Empowered W clamps at 2200");

            // Anchored combo cast blocks W seal.
            Run(0.6);
            ClearCooldowns();
            sim.Apply(hero, Order.Cast(4, Vector2.Zero)); // Ikki F
            Run(IkkiF.StanceTime + 0.05);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(12, Vector2.Zero))); // Ikki G combo cast (IsComboAnchored)
            Assert.IsFalse(sim.Apply(hero, Order.Cast(1, Vector2.Zero).WithMaster()), "Combo anchor blocks W seal");
        }

        [Test]
        public void SealE_RecoveryBurst_HealsMissingHp_BuffsAllStats_AndKnocksBackEnemies()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            var enemyNear = sim.Spawn(1, new Vector2(250f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemyFar = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);

            sim.ApplyDamage(enemyNear, hero, 1000f); // 1000 missing HP
            float baseStr = hero.Strength, baseAgi = hero.Agility, baseInt = hero.Intelligence;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(2, Vector2.Zero).WithMaster()));
            Assert.AreEqual(5, rin.MasterMana, "E costs 2 seals");
            Assert.AreEqual(1250f, hero.Health, 0.01f, "25% of 1000 missing HP healed");
            Assert.AreEqual((baseStr + 15f, baseAgi + 15f, baseInt + 15f), (hero.Strength, hero.Agility, hero.Intelligence));
            Assert.IsTrue(enemyNear.IsStunned);
            Assert.IsNotNull(enemyNear.Knockback);
            Assert.IsFalse(enemyFar.IsStunned);

            Run(0.4);
            Assert.AreEqual(550f, enemyNear.Position.X, 1f, "Knocked back 300 units");

            // Empowered E: 1 mana, 50% missing HP heal, +30 all stats.
            ClearCooldowns();
            rin.MasterEmpowered = true;
            sim.ApplyDamage(enemyNear, hero, 250f); // Back to 1000 HP (1000 missing)
            Assert.IsTrue(sim.Apply(hero, Order.Cast(2, Vector2.Zero).WithMaster()));
            Assert.AreEqual(4, rin.MasterMana, "Empowered E costs 1 seal");
            Assert.AreEqual(1500f, hero.Health, 0.01f, "Empowered E heals 50% missing HP");
            Assert.AreEqual(baseAgi + 30f, hero.Agility, 0.01f);
        }

        [Test]
        public void SealD_Protection_BlocksEnemyDamageStunAndAttacks()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Ikki);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(3, Vector2.Zero).WithMaster()));
            Assert.IsTrue(hero.IsProtected);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, hero, 500f));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(hero, enemy, 2f));
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, Vector2.Zero)));
            Run(0.4);
            Assert.AreEqual(2000f, hero.Health);
            Assert.IsFalse(hero.IsStunned);

            Run(0.2);
            Assert.IsFalse(hero.IsProtected, "0.5s protection expired");
        }

        [Test]
        public void MasterHealth_ClampsAt1Hp_DownedBlocksSealsAndF_AndOnRoundStartRecovers()
        {
            var (hero, rin) = SpawnPair(Loadouts.Ikki, Loadouts.Rin);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);

            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, new Vector2(400f, 0f)).WithMaster()));
            Assert.AreEqual(MasterState.Active, rin.MasterState);
            Assert.IsTrue(rin.IsTargetable);

            sim.ApplyDamage(enemy, rin, 5000f);
            Assert.AreEqual(1f, rin.Health, 0.001f, "Master never dies below 1 HP");
            Assert.AreEqual(MasterState.Downed, rin.MasterState);
            Assert.IsFalse(rin.IsTargetable, "Downed master is untargetable");
            Assert.IsFalse(sim.Apply(hero, Order.Cast(1, new Vector2(200f, 0f)).WithMaster()), "Downed blocks seals");
            ClearCooldowns();
            Assert.IsFalse(sim.Apply(hero, Order.Cast(4, new Vector2(400f, 0f)).WithMaster()), "Downed blocks Master F");

            rin.MasterMana = 2;
            sim.OnRoundStart();
            Assert.AreEqual(MasterState.Parked, rin.MasterState);
            Assert.AreEqual(501f, rin.Health, 0.01f, "+50% MaxHealth recovered on round start");
            Assert.AreEqual(3, rin.MasterMana, "+1 Seal recovered on round start");
            Assert.IsTrue(sim.Apply(hero, Order.Cast(1, new Vector2(200f, 0f)).WithMaster()));
        }

        [Test]
        public void MasterHudVisuals_CoverAllMastersUpgradedFormsAndModifiers()
        {
            var abilityVisualType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Fbt.View.AbilityVisual")).First(t => t != null);
            var heroVisualType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Fbt.View.HeroVisual")).First(t => t != null);
            var forMethod = abilityVisualType.GetMethod("For", BindingFlags.Public | BindingFlags.Static);
            var heroForMethod = heroVisualType.GetMethod("For", BindingFlags.Public | BindingFlags.Static);
            var iconTexProp = abilityVisualType.GetProperty("IconTexture", BindingFlags.Public | BindingFlags.Instance);
            var getDescMethod = abilityVisualType.GetMethod("GetDescription", BindingFlags.Public | BindingFlags.Instance);
            var portraitTexProp = heroVisualType.GetProperty("PortraitTexture", BindingFlags.Public | BindingFlags.Instance);
            var topBannerTexProp = heroVisualType.GetProperty("TopBannerTexture", BindingFlags.Public | BindingFlags.Instance);

            foreach (string mLoadout in Loadouts.PlayableMasters)
            {
                var (_, master) = SpawnPair(Loadouts.Ikki, mLoadout);
                foreach (bool upgraded in new[] { false, true })
                {
                    master.MasterUpgraded = upgraded;
                    foreach (var ability in master.Abilities)
                    {
                        if (ability is MasterCoreAbility || ability is LenCatDash) continue;
                        var vis = forMethod.Invoke(null, new object[] { ability, upgraded });
                        Assert.IsNotNull(vis, $"Missing AbilityVisual for {mLoadout} {ability.GetType().Name} (upgraded={upgraded})");
                        var tex = (Texture2D)iconTexProp.GetValue(vis);
                        Assert.IsNotNull(tex, $"Missing icon texture for {ability.GetType().Name}");
                        Assert.AreEqual(1, tex.mipmapCount, $"Mipmaps must be disabled on {tex.name}");
                        string desc = (string)getDescMethod.Invoke(vis, new object[] { ability, master });
                        Assert.IsFalse(string.IsNullOrWhiteSpace(desc), $"Empty tooltip for {ability.GetType().Name}");
                    }
                }
                var hVis = heroForMethod.Invoke(null, new object[] { mLoadout });
                var portrait = (Texture2D)portraitTexProp.GetValue(hVis);
                var banner = (Texture2D)topBannerTexProp.GetValue(hVis);
                Assert.IsNotNull(portrait, $"Missing Master portrait for {mLoadout}");
                Assert.AreEqual(1, portrait.mipmapCount);
                if (banner != null) Assert.AreEqual(1, banner.mipmapCount);
            }
        }
    }
}
