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
    public sealed class HudAndInputTests
    {
        const string HeroDataRoot = "Assets/Data/Resources/npc/heroes/";

        [OneTimeSetUp]
        public void LoadData()
        {
            HeroData.Load(File.ReadAllText(HeroDataRoot + "ikki/ikki.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroDataRoot + "ikki/ikki_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroDataRoot + "zenitsu/zenitsu.kv.txt"));
            HeroData.Load(File.ReadAllText(HeroDataRoot + "zenitsu/zenitsu_abilities.kv.txt"));
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static Type FindViewType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(fullName))
                .First(t => t != null);

        [Test]
        public void ClientOrderQueue_ContinuousMoveNeverOverwritesDiscreteCasts()
        {
            var queue = new ClientOrderQueue();
            var castQ = Order.Cast(0, new Vector2(300f, 0f));
            var castW = Order.Cast(1, new Vector2(400f, 0f));
            var heldMove = Order.Move(new Vector2(500f, 0f));

            queue.Enqueue(castQ, continuous: false);
            queue.Enqueue(heldMove, continuous: true);
            Assert.AreEqual(1, queue.PendingDiscreteCount);

            var first = queue.DequeueTick();
            Assert.AreEqual(OrderKind.Cast, first.Kind);
            Assert.AreEqual(0, first.AbilityIndex);

            // Stale continuous move from the cast frame does not fire on the next tick unless held again.
            Assert.AreEqual(OrderKind.None, queue.DequeueTick().Kind);

            // Two rapid discrete casts in one high-FPS render frame preserve FIFO order across ticks.
            queue.Enqueue(castQ, continuous: false);
            queue.Enqueue(castW, continuous: false);
            Assert.AreEqual(0, queue.DequeueTick().AbilityIndex);
            Assert.AreEqual(1, queue.DequeueTick().AbilityIndex);

            // Continuous move alone works when no discrete order is queued.
            queue.Enqueue(heldMove, continuous: true);
            var move = queue.DequeueTick();
            Assert.AreEqual(OrderKind.Move, move.Kind);
            Assert.AreEqual(500f, move.Point.X);

            // Overflow beyond MaxDiscrete drops the oldest discrete command cleanly.
            for (int i = 0; i < ClientOrderQueue.MaxDiscrete + 2; i++)
                queue.Enqueue(Order.Cast(i, Vector2.Zero));
            Assert.AreEqual(ClientOrderQueue.MaxDiscrete, queue.PendingDiscreteCount);
            Assert.AreEqual(2, queue.DequeueTick().AbilityIndex);
        }

        [Test]
        public void ZenitsuHudContracts_CountUpChargeThresholdsAndComboVisibility()
        {
            var sim = new Simulation();
            var zenitsu = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            Assert.Greater(zenitsu.BaseAgility, 0f);
            Assert.Greater(zenitsu.MagicResistance, 0f);

            Assert.IsTrue(sim.TryGetResourceBar(zenitsu, out var idleBar));
            Assert.AreEqual(ResourceBarStyle.Charge, idleBar.Style);
            Assert.AreEqual(10f, idleBar.Max, 0.01f);
            Assert.AreEqual(1f, idleBar.StepTick, 0.01f);

            var q = zenitsu.Abilities[0];
            Assert.AreEqual(3, q.EffectiveCombatLevel(zenitsu));
            Assert.IsTrue(q.CastCountsUp);

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.AreEqual(1, q.EffectiveCombatLevel(zenitsu));
            Assert.AreEqual(0f, q.CastDisplayValue(zenitsu), 0.05f);

            Run(sim, 1.6);
            Assert.AreEqual(2, q.EffectiveCombatLevel(zenitsu));
            Assert.AreEqual(1.6f, q.CastDisplayValue(zenitsu), 0.05f);
            Assert.IsTrue(sim.TryGetResourceBar(zenitsu, out var chargingBar));
            Assert.AreEqual(1f, chargingBar.Threshold1, 0.01f);
            Assert.AreEqual(1.5f, chargingBar.Threshold2, 0.01f);
            Assert.AreEqual(3f, chargingBar.Threshold3, 0.01f);

            // Combo overcharge and flight switch resource bar styles and hide non-Q slots during flight.
            var simCombo = new Simulation();
            var zCombo = simCombo.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            Assert.IsTrue(simCombo.Apply(zCombo, Order.Cast(9, new Vector2(400f, 0f))));
            Run(simCombo, 3.1);
            Assert.IsTrue(simCombo.TryGetResourceBar(zCombo, out var overchargeBar));
            Assert.AreEqual(ResourceBarStyle.Overcharge, overchargeBar.Style);

            Run(simCombo, 5.0);
            Assert.IsTrue(simCombo.IsSlotVisible(zCombo, 0));
            Assert.IsFalse(simCombo.IsSlotVisible(zCombo, 2));
            Assert.IsFalse(simCombo.IsSlotVisible(zCombo, 9));
            Assert.IsTrue(simCombo.TryGetResourceBar(zCombo, out var flightBar));
            Assert.AreEqual(ResourceBarStyle.ComboFlight, flightBar.Style);
        }

        [Test]
        public void IkkiHudContracts_ActiveWindowsAltSlotsAndBoostedLevels()
        {
            var sim = new Simulation();
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var q = ikki.Abilities[0];
            Assert.AreEqual(1, q.EffectiveCombatLevel(ikki));
            Assert.IsNotNull(q.AltSlotAbility(sim, ikki));

            // E marker exposes active recast window on IkkiEE.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, new Vector2(600f, 0f))));
            Run(sim, 0.2);
            var activeE = sim.ActiveForm(ikki, 2);
            Assert.IsInstanceOf<IkkiEE>(activeE);
            float win = activeE.ActiveWindowFraction(sim, ikki, out float remSec);
            Assert.Greater(win, 0.5f);
            Assert.Greater(remSec, 0.5f);

            // Combat Boost increases effective LVL of Q from 1 to 2 and exposes Shura blink telemetry.
            var simBoost = new Simulation();
            var boosted = simBoost.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(simBoost.Apply(boosted, Order.Cast(4, Vector2.Zero)));
            Run(simBoost, 1.6);
            var boostMod = CombatBoostModifier.Of(boosted);
            Assert.IsNotNull(boostMod);
            Assert.AreEqual(2, boosted.Abilities[0].EffectiveCombatLevel(boosted));
            Assert.IsTrue(boostMod.BlinkReady);
            Assert.AreEqual(0f, boostMod.BlinkCooldownRemaining, 0.001f);
        }

        [Test]
        public void HudVisualsAndTextures_CoverAllAbilitiesWithoutBlurOrHeroCoupling()
        {
            var abilityVisualType = FindViewType("Fbt.View.AbilityVisual");
            var heroVisualType = FindViewType("Fbt.View.HeroVisual");
            var forMethod = abilityVisualType.GetMethod("For", BindingFlags.Public | BindingFlags.Static);
            var heroForMethod = heroVisualType.GetMethod("For", BindingFlags.Public | BindingFlags.Static);
            var iconTexProp = abilityVisualType.GetProperty("IconTexture", BindingFlags.Public | BindingFlags.Instance);
            var getDescMethod = abilityVisualType.GetMethod("GetDescription", BindingFlags.Public | BindingFlags.Instance);
            var portraitTexProp = heroVisualType.GetProperty("PortraitTexture", BindingFlags.Public | BindingFlags.Instance);
            var topBannerTexProp = heroVisualType.GetProperty("TopBannerTexture", BindingFlags.Public | BindingFlags.Instance);

            var sim = new Simulation();
            foreach (string loadout in new[] { Loadouts.Proto, Loadouts.Ikki, Loadouts.Zenitsu })
            {
                var unit = sim.Spawn(0, Vector2.Zero, 2000f, 300f, loadout);
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    var ability = unit.Abilities[i];
                    var vis = forMethod.Invoke(null, new object[] { ability, false });
                    Assert.IsNotNull(vis, $"Missing AbilityVisual for {loadout} ability[{i}] ({ability.GetType().Name})");
                    var tex = (Texture2D)iconTexProp.GetValue(vis);
                    Assert.IsNotNull(tex, $"Missing icon texture for {ability.GetType().Name}");
                    Assert.AreEqual(1, tex.mipmapCount, $"Mipmaps must be disabled on HUD icon {tex.name}");
                    string desc = (string)getDescMethod.Invoke(vis, new object[] { ability, unit });
                    Assert.IsFalse(string.IsNullOrWhiteSpace(desc), $"Empty tooltip description for {ability.GetType().Name}");
                }

                if (loadout != Loadouts.Proto)
                {
                    var heroVis = heroForMethod.Invoke(null, new object[] { loadout });
                    var portrait = (Texture2D)portraitTexProp.GetValue(heroVis);
                    var topBanner = (Texture2D)topBannerTexProp.GetValue(heroVis);
                    Assert.IsNotNull(portrait, $"Missing portrait texture for {loadout}");
                    Assert.IsNotNull(topBanner, $"Missing top banner texture for {loadout}");
                    Assert.AreEqual(1, portrait.mipmapCount);
                    Assert.AreEqual(1, topBanner.mipmapCount);
                }
            }

            // NPOT portrait must retain native 320x384 instead of squashing to 256x512.
            var ikkiPortrait = Resources.Load<Texture2D>("Hud/ikki_portrait");
            Assert.IsNotNull(ikkiPortrait);
            Assert.AreEqual(320, ikkiPortrait.width);
            Assert.AreEqual(384, ikkiPortrait.height);

            // HUD widgets must stay hero-agnostic (zero Ikki* / Zenitsu* references).
            string viewDir = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View"));
            foreach (string file in new[] { "HeroPanel.cs", "GameHud.cs", "MatchMenu.cs", "UnitBars.cs", "DuelTopBar.cs" })
            {
                string code = File.ReadAllText(Path.Combine(viewDir, file));
                Assert.IsFalse(code.Contains("Ikki"), $"{file} should not reference hero-specific Ikki identifiers.");
                Assert.IsFalse(code.Contains("Zenitsu"), $"{file} should not reference hero-specific Zenitsu identifiers.");
            }
        }

        [Test]
        public void DefenseTelemetryEvents_EmitBlockParryPierceAndRoundTripSnapshots()
        {
            var sim = new Simulation();
            var defender = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);

            sim.ApplyDefense(defender, defender, level: 2, duration: 2f, angle: 180f, parry: ParryKind.None);
            Assert.AreEqual(DefenseResult.Blocked,
                sim.ResolveDefense(defender, attackLevel: 2, travel: new Vector2(-1f, 0f),
                    attackPosition: new Vector2(120f, 0f), canParry: true, out _));
            Assert.IsTrue(sim.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefenseBlocked));

            sim.Step();
            sim.ApplyDefense(defender, defender, level: 3, duration: 2f, angle: 180f, parry: ParryKind.Deflect);
            Assert.AreEqual(DefenseResult.Parried,
                sim.ResolveDefense(defender, attackLevel: 2, travel: new Vector2(-1f, 0f),
                    attackPosition: new Vector2(120f, 0f), canParry: true, out _));
            Assert.IsTrue(sim.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefenseParried));

            sim.Step();
            Assert.AreEqual(DefenseResult.Pierced,
                sim.ResolveDefense(defender, attackLevel: 4, travel: new Vector2(-1f, 0f),
                    attackPosition: new Vector2(120f, 0f), canParry: true, out _));
            Assert.IsTrue(sim.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefensePierced));

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w, includeHistory: false);
            ms.Position = 0;

            var copy = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(ms))
                copy.ReadState(r);

            Assert.IsTrue(copy.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefenseBlocked));
            Assert.IsTrue(copy.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefenseParried));
            Assert.IsTrue(copy.Events.Any(e => e.UnitId == defender.Id && e.Kind == SimEventKind.DefensePierced));
        }
    }
}
