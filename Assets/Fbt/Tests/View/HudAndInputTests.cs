using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.View.Tests
{
    public sealed class HudAndInputTests
    {
        const string HeroDataRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterDataRoot = "Assets/Data/Resources/npc/masters/";
        const string ItemDataRoot = "Assets/Data/Resources/npc/items/";
        static readonly Regex CodeComments = new Regex(@"/\*[\s\S]*?\*/|//[^\r\n]*", RegexOptions.Compiled);

        [OneTimeSetUp]
        public void LoadData() => Fbt.Core.Tests.TestData.EnsureNpcLoaded();

        static int Ticks(double seconds) => (int)Math.Round(seconds * Simulation.TickRate);

        static void Run(Simulation sim, double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static Type InternalViewType(string name) =>
            typeof(UnitBars).Assembly.GetType("Fbt.View." + name, throwOnError: true);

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

            // Rapid discrete Move clicks coalesce to the newest point; a same-tick Cast/Stop supersedes a pending Move
            // for the same unit (hero vs Master), while Cast followed by Move keeps FIFO order.
            queue.Clear();
            queue.Enqueue(Order.Move(new Vector2(100f, 0f)), continuous: false);
            queue.Enqueue(Order.Move(new Vector2(200f, 0f)), continuous: false);
            Assert.AreEqual(1, queue.PendingDiscreteCount);
            Assert.AreEqual(200f, queue.DequeueTick().Point.X);

            queue.Enqueue(Order.Move(new Vector2(100f, 0f)), continuous: false);
            queue.Enqueue(castQ, continuous: false);
            Assert.AreEqual(1, queue.PendingDiscreteCount);
            Assert.AreEqual(OrderKind.Cast, queue.DequeueTick().Kind);

            queue.Enqueue(castQ, continuous: false);
            queue.Enqueue(Order.Move(new Vector2(350f, 0f)), continuous: false);
            Assert.AreEqual(2, queue.PendingDiscreteCount);
            Assert.AreEqual(OrderKind.Cast, queue.DequeueTick().Kind);
            Assert.AreEqual(OrderKind.Move, queue.DequeueTick().Kind);

            queue.Enqueue(Order.Move(new Vector2(100f, 0f)), continuous: false);
            queue.Enqueue(Order.Cast(0, new Vector2(300f, 0f)).WithMaster(true), continuous: false);
            Assert.AreEqual(2, queue.PendingDiscreteCount, "hero Move and Master Cast stay separate");
            Assert.AreEqual(OrderKind.Move, queue.DequeueTick().Kind);
            Assert.IsTrue(queue.DequeueTick().ForMaster);

            queue.Enqueue(Order.Move(new Vector2(100f, 0f)), continuous: false);
            queue.Enqueue(Order.Stop(), continuous: false);
            Assert.AreEqual(1, queue.PendingDiscreteCount);
            Assert.AreEqual(OrderKind.Stop, queue.DequeueTick().Kind);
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
            Assert.AreEqual(2, q.EffectiveCombatLevel(zenitsu));
            Assert.IsTrue(q.CastCountsUp);

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(1000f, 0f))));
            Assert.AreEqual(1, q.EffectiveCombatLevel(zenitsu));
            Assert.AreEqual(0f, q.CastDisplayValue(zenitsu), 0.05f);

            Run(sim, 1.6);
            Assert.AreEqual(1, q.EffectiveCombatLevel(zenitsu));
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
            Assert.IsTrue(simCombo.HidesHud(zCombo));
            var comboQ = simCombo.ActiveForm(zCombo, 0);
            Assert.Greater(comboQ.ActiveWindowFraction(simCombo, zCombo, out float flightRem), 0.5f);
            Assert.Greater(flightRem, 15f);
            Assert.IsTrue(simCombo.TryGetResourceBar(zCombo, out var flightBar));
            Assert.AreEqual(ResourceBarStyle.ComboFlight, flightBar.Style);
        }

        [Test]
        public void HeroPanel_ZenitsuComboFlightHidesHudChromeLeavingOnlyQButton()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);

            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            sim.SpawnMaster(zen, Loadouts.Rin);

            var deck = root.Q("deck");
            var portraitCol = root.Q(className: "portrait-col");
            var statsCol = root.Q(className: "stats-col");
            var healthTrack = root.Q("health-track");
            var resourceBar = root.Q("resource-bar");
            var buffBar = root.Q("buff-bar");
            var masterCard = root.Q("master-card");
            var bottomRight = root.Q(className: "bottom-right");
            var abilities = root.Q(className: "abilities");
            var comboCol = root.Q("combo-col");

            // Normal state: full HUD visible.
            panel.Update(sim, zen, zen);
            Assert.IsFalse(sim.HidesHud(zen));
            Assert.IsFalse(deck.ClassListContains("minimal-hud"));
            Assert.AreEqual(PickingMode.Position, deck.pickingMode);
            Assert.AreEqual(DisplayStyle.Flex, portraitCol.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, statsCol.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, healthTrack.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, masterCard.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, bottomRight.style.display.value);

            // Start combo and advance past charge/overcharge/cinematic into flight.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(9, new Vector2(400f, 0f))));
            Run(sim, 3.1);
            panel.Update(sim, zen, zen);
            Assert.IsFalse(sim.HidesHud(zen), "Overcharge keeps HUD visible before flight begins.");

            Run(sim, 5.0);
            Assert.IsTrue(sim.HidesHud(zen));
            panel.Update(sim, zen, zen);
            Assert.IsTrue(deck.ClassListContains("minimal-hud"));
            Assert.AreEqual(PickingMode.Ignore, deck.pickingMode);
            Assert.AreEqual(DisplayStyle.None, portraitCol.style.display.value);
            Assert.AreEqual(DisplayStyle.None, statsCol.style.display.value);
            Assert.AreEqual(DisplayStyle.None, healthTrack.style.display.value);
            Assert.AreEqual(DisplayStyle.None, resourceBar.style.display.value);
            Assert.AreEqual(DisplayStyle.None, buffBar.style.display.value);
            Assert.AreEqual(DisplayStyle.None, masterCard.style.display.value);
            Assert.AreEqual(DisplayStyle.None, bottomRight.style.display.value);
            Assert.AreEqual(DisplayStyle.None, comboCol.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, abilities[0].style.display.value, "Q button must stay visible during combo flight.");
            for (int i = 1; i < abilities.childCount; i++)
                Assert.AreEqual(DisplayStyle.None, abilities[i].style.display.value, $"Non-Q slot {i} must be hidden during combo flight.");

            // After flight expires, full HUD restores cleanly.
            Run(sim, 31.0);
            Assert.IsFalse(sim.HidesHud(zen));
            panel.Update(sim, zen, zen);
            Assert.IsFalse(deck.ClassListContains("minimal-hud"));
            Assert.AreEqual(PickingMode.Position, deck.pickingMode);
            Assert.AreEqual(DisplayStyle.Flex, portraitCol.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, statsCol.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, healthTrack.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, buffBar.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, masterCard.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, bottomRight.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, comboCol.style.display.value);
            var zenSlots = Loadouts.Slots(Loadouts.Zenitsu);
            for (int i = 0; i < abilities.childCount; i++)
            {
                var expected = i < zenSlots.Count && zenSlots[i] >= 0 && sim.IsSlotVisible(zen, zenSlots[i])
                    ? DisplayStyle.Flex : DisplayStyle.None;
                Assert.AreEqual(expected, abilities[i].style.display.value);
            }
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
            var sim = new Simulation();
            foreach (string loadout in new[] { Loadouts.Proto, Loadouts.Ikki, Loadouts.Zenitsu })
            {
                var unit = sim.Spawn(0, Vector2.Zero, 2000f, 300f, loadout);
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    var ability = unit.Abilities[i];
                    var vis = AbilityVisual.For(ability, false);
                    Assert.IsNotNull(vis, $"Missing AbilityVisual for {loadout} ability[{i}] ({ability.GetType().Name})");
                    var tex = vis.IconTexture;
                    Assert.IsNotNull(tex, $"Missing icon texture for {ability.GetType().Name}");
                    Assert.AreEqual(1, tex.mipmapCount, $"Mipmaps must be disabled on HUD icon {tex.name}");
                    string desc = vis.GetDescription(ability, unit);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(desc), $"Empty tooltip description for {ability.GetType().Name}");
                }

                if (loadout != Loadouts.Proto)
                {
                    var heroVis = HeroVisual.For(loadout);
                    var portrait = heroVis.PortraitTexture;
                    var topBanner = heroVis.TopBannerTexture;
                    Assert.IsNotNull(portrait, $"Missing portrait texture for {loadout}");
                    Assert.IsNotNull(topBanner, $"Missing top banner texture for {loadout}");
                    Assert.AreEqual(1, portrait.mipmapCount);
                    Assert.AreEqual(1, topBanner.mipmapCount);
                }
            }

            // Ikki portrait comes from the Dota addon's portraits/htyh2222_portrait.png (256x256, no mipmaps).
            var ikkiPortrait = Resources.Load<Texture2D>("Hud/ikki_portrait");
            Assert.IsNotNull(ikkiPortrait);
            Assert.AreEqual(256, ikkiPortrait.width);
            Assert.AreEqual(256, ikkiPortrait.height);

            // HUD widgets must stay hero-agnostic (zero Ikki* / Zenitsu* references in code).
            string viewDir = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View"));
            foreach (string file in new[] { "HeroPanel.cs", "HeroPanel.Slots.cs", "HeroPanel.Economy.cs", "HeroPanel.ItemMenu.cs", "HeroPanel.MasterAndTooltips.cs", "GameHud.cs", "MatchMenu.cs", "MatchMenu.Drawer.cs", "MatchMenu.Lobby.cs", "MatchMenu.Draft.cs", "CodexPanel.cs", "CodexPanel.Items.cs", "KitInspectorView.cs", "ScoreboardPanel.cs", "UnitBars.cs", "DuelTopBar.cs", "HudMinimap.cs", "HudChrome.cs" })
            {
                string code = CodeComments.Replace(File.ReadAllText(Path.Combine(viewDir, file)), string.Empty);
                Assert.IsFalse(code.Contains("Ikki"), $"{file} should not reference hero-specific Ikki identifiers.");
                Assert.IsFalse(code.Contains("Zenitsu"), $"{file} should not reference hero-specific Zenitsu identifiers.");
            }
        }

        [Test]
        public void StandaloneHudLayoutAndMinimapMath_MatchContracts()
        {
            var minimapType = InternalViewType("HudMinimap");
            var computeRect = minimapType.GetMethod("ComputeZoneRect", BindingFlags.NonPublic | BindingFlags.Static);
            var toView = minimapType.GetMethod("ToView", BindingFlags.NonPublic | BindingFlags.Static);
            var toSource = minimapType.GetMethod("ToSource", BindingFlags.NonPublic | BindingFlags.Static);

            var rawArena = new Rect(-8192f, -1600f, 16192f, 8832f);
            var bounds = (Rect)computeRect.Invoke(null, new object[] { rawArena });
            Assert.AreEqual(300f / 164f, bounds.width / bounds.height, 0.002f, "Minimap bounds must preserve 300:164 aspect ratio.");
            Assert.LessOrEqual(bounds.xMin, rawArena.xMin - 149f);
            Assert.GreaterOrEqual(bounds.xMax, rawArena.xMax + 149f);

            var viewSize = new UnityEngine.Vector2(268f, 146f);
            var simPt = new Vector2(1250f, 2400f);
            var px = (UnityEngine.Vector2)toView.Invoke(null, new object[] { simPt, bounds, viewSize });
            var roundTrip = (Vector2)toSource.Invoke(null, new object[] { px, bounds, viewSize });
            Assert.AreEqual(simPt.X, roundTrip.X, 0.5f);
            Assert.AreEqual(simPt.Y, roundTrip.Y, 0.5f);

            // Baked Fuyuki zone minimaps load cleanly.
            foreach (string z in new[] { "arena", "ubw", "aotk" })
            {
                var tex = Resources.Load<Texture2D>($"Hud/minimap_{z}");
                Assert.IsNotNull(tex, $"Missing baked minimap texture Hud/minimap_{z}");
            }

            // Verify key fate-standalone HUD & start-screen layout elements exist in GameHud.uxml.
            string uxml = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View/Resources/Hud/GameHud.uxml")));
            foreach (string id in new[]
            {
                "duel-frame", "alive-ally", "alive-enemy",
                "minimap-panel", "minimap-zone-arena", "minimap-zone-ubw", "minimap-zone-aotk",
                "bottom-dock", "master-seal-pips", "master-abilities-row", "item-drag-ghost",
                "lobby-nav-play", "lobby-nav-codex", "lobby-quit", "lobby-play-panel", "lobby-mode-host", "lobby-mode-join",
                "lobby-heroes-grid", "lobby-masters-grid", "lobby-start",
            })
                Assert.IsTrue(uxml.Contains($"name=\"{id}\""), $"Missing element '{id}' in GameHud.uxml");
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

        [Test]
        public void MobaCursorAndHoverOutline_MatchStateAndAssetContracts()
        {
            var cursorType = InternalViewType("GameCursor");
            var stateType = InternalViewType("CursorState");

            var resolve = cursorType.GetMethod("ResolveState", BindingFlags.NonPublic | BindingFlags.Static);
            var getTex = cursorType.GetMethod("GetTexture", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(resolve);
            Assert.IsNotNull(getTex);

            object State(string name) => Enum.Parse(stateType, name);

            Assert.AreEqual(State("Default"), resolve.Invoke(null, new object[] { false, false, true, true, true, true }));
            Assert.AreEqual(State("Default"), resolve.Invoke(null, new object[] { true, true, true, true, true, true }));
            Assert.AreEqual(State("AttackMove"), resolve.Invoke(null, new object[] { true, false, true, true, true, true }));
            Assert.AreEqual(State("CastTargetEnemy"), resolve.Invoke(null, new object[] { true, false, false, true, true, true }));
            Assert.AreEqual(State("CastTarget"), resolve.Invoke(null, new object[] { true, false, false, true, true, false }));
            Assert.AreEqual(State("CastTarget"), resolve.Invoke(null, new object[] { true, false, false, true, false, false }));
            Assert.AreEqual(State("HoverEnemy"), resolve.Invoke(null, new object[] { true, false, false, false, true, true }));
            Assert.AreEqual(State("HoverAlly"), resolve.Invoke(null, new object[] { true, false, false, false, true, false }));
            Assert.AreEqual(State("Default"), resolve.Invoke(null, new object[] { true, false, false, false, false, false }));

            // Every cursor state generates a 32x32 readable mip-less RGBA32 texture with opaque hotspot pixels.
            foreach (object val in Enum.GetValues(stateType))
            {
                var tex = (Texture2D)getTex.Invoke(null, new[] { val });
                Assert.IsNotNull(tex, $"Null texture for cursor state {val}");
                Assert.AreEqual(32, tex.width);
                Assert.AreEqual(32, tex.height);
                Assert.AreEqual(1, tex.mipmapCount);
                Assert.IsTrue(tex.isReadable, $"Cursor texture for {val} must be readable for Cursor.SetCursor");

                int idx = Convert.ToInt32(val);
                if (idx < Convert.ToInt32(State("AttackMove")))
                {
                    // Pointer tip at top-left (2, 2) -> Texture2D bottom-left row (32 - 1 - 2 = 29).
                    var tip = tex.GetPixel(2, 29);
                    Assert.Greater(tip.a, 0.5f, $"Pointer tip (2,2) must be opaque for {val}");

                    // Silhouette must be strictly symmetric across the 45-degree axis (x <-> y).
                    for (int y = 0; y < 32; y++)
                        for (int x = y + 1; x < 32; x++)
                            Assert.AreEqual(tex.GetPixel(x, 31 - y).a, tex.GetPixel(y, 31 - x).a, 0.02f,
                                $"Pointer silhouette must be symmetric at ({x},{y}) for {val}");
                }
                else
                {
                    // Reticle center at (16, 16) -> Texture2D bottom-left row (15).
                    var center = tex.GetPixel(16, 15);
                    Assert.Greater(center.a, 0.5f, $"Reticle center (16,16) must be opaque for {val}");
                }
            }

            // Hover silhouette outline + status overlay shader & URP renderer registrations exist on both PC and Mobile renderers.
            var hoverShader = Shader.Find("Fbt/HoverOutline");
            Assert.IsNotNull(hoverShader, "Missing Fbt/HoverOutline shader.");
            Assert.IsTrue(hoverShader.isSupported, "Fbt/HoverOutline shader failed to compile.");
            Assert.AreEqual(10, hoverShader.passCount, "Fbt/HoverOutline must expose 10 passes (HoverMask, HoverComposite, UnitStatusOverlay, FogOfWarOverlay, HeroDepthPrepass, RendSpaceComposite, GroundDecalHeroStencil, GroundDecalProject, SumiEMask, SumiEComposite).");
            var heroTransShader = Resources.Load<Shader>("HeroTranslucent") ?? Shader.Find("Fbt/HeroTranslucent");
            Assert.IsNotNull(heroTransShader, "Missing Fbt/HeroTranslucent shader in Resources.");
            Assert.IsTrue(heroTransShader.isSupported, "Fbt/HeroTranslucent shader failed to compile.");
            var heroTwoSidedShader = Resources.Load<Shader>("HeroLitTwoSided") ?? Shader.Find("Fbt/HeroLitTwoSided");
            Assert.IsNotNull(heroTwoSidedShader, "Missing Fbt/HeroLitTwoSided shader in Resources.");
            Assert.IsTrue(heroTwoSidedShader.isSupported, "Fbt/HeroLitTwoSided shader failed to compile.");
            var ringShader = Resources.Load<Shader>("SelectionRing") ?? Shader.Find("Fbt/SelectionRing");
            Assert.IsNotNull(ringShader, "Missing Fbt/SelectionRing shader in Resources.");
            Assert.IsTrue(ringShader.isSupported, "Fbt/SelectionRing shader failed to compile.");
            foreach (string rendererPath in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                string yaml = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", rendererPath)));
                Assert.IsTrue(yaml.Contains("HoverOutlineRenderFeature"),
                    $"{rendererPath} must include HoverOutlineRenderFeature.");
            }
        }

        [Test]
        public void RayIntersectsVerticalCapsule_MatchesTight3DUnitPicking()
        {
            var hitMethod = typeof(PlayerInput).GetMethod("RayIntersectsVerticalCapsule", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(hitMethod);

            bool Intersect(Ray ray, Vector3 bottom, Vector3 top, float radius, out float dist)
            {
                var args = new object[] { ray, bottom, top, radius, 0f };
                bool hit = (bool)hitMethod.Invoke(null, args);
                dist = (float)args[4];
                return hit;
            }

            // Typical hero capsule: feet at y=0, head at y=2.10, radius=0.58 -> bottom=0.58, top=1.52.
            var bot = new Vector3(0f, 0.58f, 0f);
            var top = new Vector3(0f, 1.52f, 0f);
            float r = 0.58f;

            // Direct hit on torso from camera at (0, 10, -10).
            var camPos = new Vector3(0f, 10f, -10f);
            var rayCenter = new Ray(camPos, (new Vector3(0f, 1.0f, 0f) - camPos).normalized);
            Assert.IsTrue(Intersect(rayCenter, bot, top, r, out float dCenter));
            Assert.Greater(dCenter, 10f);

            // Hit on head hemisphere (top cap) and feet hemisphere (bottom cap).
            var rayHead = new Ray(camPos, (new Vector3(0f, 2.02f, 0f) - camPos).normalized);
            Assert.IsTrue(Intersect(rayHead, bot, top, r, out _));
            var rayFeet = new Ray(camPos, (new Vector3(0f, 0.08f, 0f) - camPos).normalized);
            Assert.IsTrue(Intersect(rayFeet, bot, top, r, out _));

            // Miss just outside the radius (no giant screen-space bubble).
            var rayNearMiss = new Ray(camPos, (new Vector3(r + 0.08f, 1.0f, 0f) - camPos).normalized);
            Assert.IsFalse(Intersect(rayNearMiss, bot, top, r, out _));
            var rayFarMiss = new Ray(camPos, (new Vector3(2.0f, 0f, 0f) - camPos).normalized);
            Assert.IsFalse(Intersect(rayFarMiss, bot, top, r, out _));

            // Degenerate top-down vertical ray hits cleanly through top cap.
            var rayDown = new Ray(new Vector3(0.2f, 15f, 0.1f), Vector3.down);
            Assert.IsTrue(Intersect(rayDown, bot, top, r, out float dDown));
            Assert.Less(dDown, 15f);

            // Short unit (ward / cat) where bottom == top reduces to a sphere cleanly.
            var sphereCenter = new Vector3(0f, 0.45f, 0f);
            var raySphere = new Ray(camPos, (sphereCenter - camPos).normalized);
            Assert.IsTrue(Intersect(raySphere, sphereCenter, sphereCenter, 0.45f, out _));
            var raySphereMiss = new Ray(camPos, (new Vector3(0.6f, 0.45f, 0f) - camPos).normalized);
            Assert.IsFalse(Intersect(raySphereMiss, sphereCenter, sphereCenter, 0.45f, out _));

            // Ray pointing away from the unit does not hit.
            var rayAway = new Ray(camPos, -rayCenter.direction);
            Assert.IsFalse(Intersect(rayAway, bot, top, r, out _));

            // Closer unit along the same ray reports smaller hit distance.
            var frontBot = new Vector3(0f, 0.58f, -3f);
            var frontTop = new Vector3(0f, 1.52f, -3f);
            var rayThroughBoth = new Ray(new Vector3(0f, 1.0f, -10f), Vector3.forward);
            Assert.IsTrue(Intersect(rayThroughBoth, frontBot, frontTop, r, out float dFront));
            Assert.IsTrue(Intersect(rayThroughBoth, bot, top, r, out float dBack));
            Assert.Less(dFront, dBack);
        }

        [Test]
        public void UnitBars_PositionsViaLeftTopPreservingTranslateAndFormatsHeroMasterWardPlates()
        {
            MasterPresentationTests.LoadAllMasterAndHeroData();
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/items/wards.kv.txt"));
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/items/holy_grail_anti_stun.kv.txt"));

            var syncMethod = typeof(UnitBars).GetMethod("SyncUnitBar", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(syncMethod, "Missing UnitBars.SyncUnitBar");

            var container = new VisualElement();
            var combatContainer = new VisualElement();
            var bars = new UnitBars(container, combatContainer);

            var sim = new Simulation();
            var ownHero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ownMaster = sim.SpawnMaster(ownHero, Loadouts.Kiritsugu);
            var enemyHero = sim.Spawn(1, new Vector2(400f, 0f), 2200f, 300f, Loadouts.Zenitsu);
            sim.ApplyDamage(ownHero, enemyHero, 625f);
            Assert.IsTrue(sim.Apply(ownHero, Order.Cast(4, enemyHero.Position).WithMaster()));
            Assert.AreEqual(MasterState.Active, ownMaster.MasterState);

            Assert.IsTrue(sim.TryAddItem(ownHero, ItemId.WardObserver));
            Assert.IsTrue(sim.UseItem(ownHero, 0, new Vector2(200f, 0f)));
            var ward = sim.Units.First(u => u.Kind == UnitKind.Ward);

            void Sync(int idx, Unit predicted, Unit controlled, UnityEngine.Vector2 pos, bool showNums = true) =>
                syncMethod.Invoke(bars, new object[] { idx, sim, sim, ownHero, controlled, predicted, pos, true, showNums, 0.016f });

            Sync(0, ownHero, ownHero, new UnityEngine.Vector2(420f, 260f));
            var anchor0 = container[0];
            var bar0 = anchor0[0];
            Assert.AreEqual(DisplayStyle.Flex, anchor0.style.display.value);
            Assert.AreEqual(420f, anchor0.style.translate.value.x.value, 0.01f);
            Assert.AreEqual(260f, anchor0.style.translate.value.y.value, 0.01f);
            // Inner `.unit-bar` inline translate must stay unset so USS `translate: -50% -100%` centers the bar above headWorld.
            Assert.AreEqual(StyleKeyword.Null, bar0.style.translate.keyword);
            Assert.IsTrue(bar0.ClassListContains("own"));
            Assert.IsTrue(bar0.ClassListContains("kind-hero"));
            Assert.AreEqual("ИККИ", bar0.Q<Label>(className: "unit-bar-name").text);
            Assert.AreEqual("2000", bar0.Q<Label>(className: "unit-bar-hp").text);

            // Enemy hero: crimson enemy style, stun bar, parry pill, and anti-stun pill.
            sim.ApplyModifier<StunModifier>(enemyHero, ownHero, 1.2f);
            sim.ApplyDefense(enemyHero, enemyHero, level: 3, duration: 1.0f, angle: 180f, parry: ParryKind.Deflect);
            Sync(1, enemyHero, ownHero, new UnityEngine.Vector2(640f, 240f));
            var bar1 = container[1][0];
            Assert.IsTrue(bar1.ClassListContains("enemy"));
            Assert.IsTrue(bar1.ClassListContains("kind-hero"));
            Assert.AreEqual("ЗЕНИЦУ", bar1.Q<Label>(className: "unit-bar-name").text);
            Assert.AreEqual("1575", bar1.Q<Label>(className: "unit-bar-hp").text);
            Assert.AreEqual(DisplayStyle.Flex, bar1.Q(className: "world-stun-track").style.display.value);
            Assert.AreEqual("ПАРИР LVL 3", bar1.Q<Label>(className: "world-status").text);

            // Own Master switches between ally (blue) when controlling Hero and own (green) when controlling Master.
            Sync(2, ownMaster, ownHero, new UnityEngine.Vector2(380f, 280f));
            var bar2 = container[2][0];
            Assert.IsTrue(bar2.ClassListContains("ally"));
            Assert.IsTrue(bar2.ClassListContains("kind-master"));
            Assert.AreEqual("КИРИЦУГУ", bar2.Q<Label>(className: "unit-bar-name").text);
            Sync(2, ownMaster, ownMaster, new UnityEngine.Vector2(380f, 280f));
            Assert.IsTrue(bar2.ClassListContains("own"));

            // Allied ward uses compact kind-ward and shows remaining lifetime timer + micro-bar; enemies see neither.
            Sync(3, ward, ownHero, new UnityEngine.Vector2(500f, 300f));
            var bar3 = container[3][0];
            Assert.IsTrue(bar3.ClassListContains("kind-ward"));
            Assert.AreEqual(DisplayStyle.Flex, bar3.Q(className: "world-bar-header").style.display.value);
            Assert.AreEqual("6:00", bar3.Q<Label>(className: "unit-bar-hp").text);
            Assert.AreEqual(DisplayStyle.Flex, bar3.Q(className: "world-sub-track").style.display.value);

            syncMethod.Invoke(bars, new object[] { 3, sim, sim, enemyHero, enemyHero, ward, new UnityEngine.Vector2(500f, 300f), true, true, 0.016f });
            Assert.AreEqual(DisplayStyle.None, bar3.Q(className: "world-bar-header").style.display.value);
            Assert.AreEqual(DisplayStyle.None, bar3.Q(className: "world-sub-track").style.display.value);

            // Seal D ProtectionModifier hides the overhead health bar, matching Dota's no-health-bar invulnerability.
            sim.ApplyModifier<ProtectionModifier>(ownHero, ownMaster, 1.5f);
            Sync(0, ownHero, ownHero, new UnityEngine.Vector2(420f, 260f));
            Assert.AreEqual(DisplayStyle.None, anchor0.style.display.value);
        }

        [Test]
        public void ScoreboardKillFeedPauseAndBakedFuyukiNav_MatchContracts()
        {
            MasterPresentationTests.LoadAllMasterAndHeroData();
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/items/guard_charm.kv.txt"));
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/items/pig_brick.kv.txt"));

            // 1. Baked fuyuki.nav.bytes carries NavSightBlocked on buildings while keeping open river water and gentle slopes clear.
            var navBytes = File.ReadAllBytes("Assets/Data/Resources/Maps/fuyuki.nav.bytes");
            var fuyukiNav = new MapNavGrid();
            Assert.IsTrue(fuyukiNav.TryLoadBytes(navBytes, out string navErr), navErr);
            int sightBlockedCount = 0, treeCount = 0;
            var flags = fuyukiNav.Flags;
            for (int i = 0; i < flags.Length; i++)
            {
                if ((flags[i] & MapNavGrid.NavSightBlocked) != 0) sightBlockedCount++;
                if ((flags[i] & MapNavGrid.NavTree) != 0) treeCount++;
            }
            Assert.Greater(sightBlockedCount, 1500, "Baked fuyuki.nav.bytes must stamp NavSightBlocked on Fuyuki buildings/walls.");
            Assert.Greater(treeCount, 1000, "Baked fuyuki.nav.bytes must preserve NavTree cells.");
            Assert.IsTrue(fuyukiNav.HasLineOfSight(new Vector2(-450f, 1500f), new Vector2(450f, 1500f)), "River railings must not block LoS across Mion River.");
            Assert.IsTrue(fuyukiNav.HasLineOfSight(new Vector2(-4300f, 350f), new Vector2(-4600f, 600f)), "Gentle paved slope near Left Spawn must not block LoS.");

            // 2. ScoreboardPanel: buy-time banner, fight transition, pause overlay, dummy card, kill feed, and fog-safe items.
            var sbType = InternalViewType("ScoreboardPanel");
            var updateMethod = sbType.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance);
            var pinnedField = sbType.GetField("pinnedOpen", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(updateMethod);
            Assert.IsNotNull(pinnedField);

            var root = new VisualElement { name = "hud-root" };
            var panel = Activator.CreateInstance(sbType, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { root, null }, null);

            var wallGrid = new byte[60 * 6];
            var wallZones = new byte[60 * 6];
            var wallHeights = new float[120 * 12];
            for (int i = 0; i < wallGrid.Length; i++) { wallGrid[i] = MapNavGrid.NavWalkable; wallZones[i] = MapNavGrid.ZoneArena; }
            for (int r = 0; r < 6; r++) { wallGrid[r * 60 + 30] = MapNavGrid.NavSightBlocked; wallZones[r * 60 + 30] = MapNavGrid.ZoneOutside; }
            var nav = MapNavGrid.Create(60, 6, 64f, 0f, 0f, 120, 12, 32f, wallGrid, wallZones, wallHeights);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var s0 = nav.CellCenter(2, 3);
            var s1 = nav.CellCenter(55, 3);
            var ownHero = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Ikki);
            sim.SpawnMaster(ownHero, Loadouts.Kiritsugu);
            var enemyHero = sim.Spawn(1, s1, 500f, 300f, Loadouts.Zenitsu);
            sim.SpawnMaster(enemyHero, Loadouts.Rin);
            sim.StartMatch(s0, s1, new Vector2(-5000f, -5000f), buyTime: RoundState.DefaultBuyTime);

            // Enemy buys GuardCharm while hidden behind the wall in Fog of War.
            Assert.IsFalse(sim.IsVisibleToTeam(enemyHero, 0));
            Assert.IsTrue(sim.TryAddItem(enemyHero, ItemId.GuardCharm));

            pinnedField.SetValue(panel, true);
            void TickHud() => updateMethod.Invoke(panel, new object[] { sim, sim, ownHero, null, null, false, false, ownHero });

            TickHud();
            var banners = root.Q("match-banners");
            Assert.AreEqual(DisplayStyle.Flex, banners.style.display.value, "Buy-time banner should be visible.");

            // Pause overlay & Dummy DPS card respond to Simulation state.
            sim.Paused = true;
            sim.PauseTeam = 0;
            sim.Dummy.Enabled = true;
            TickHud();
            Assert.AreEqual(DisplayStyle.Flex, root.Q("pause-overlay").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("dummy-dps-card").style.display.value);
            sim.Paused = false;
            sim.Dummy.Enabled = false;

            // Advance past Buy-Time -> Fight banner triggers; kill enemy -> Kill Feed populates without leaking fogged items before sight.
            Run(sim, 5.2);
            TickHud();
            Assert.AreEqual(DisplayStyle.Flex, banners.style.display.value, "Fight banner should appear right after buy phase.");

            sim.ApplyDamage(ownHero, enemyHero, 600f);
            TickHud();
            var killFeed = root.Q("kill-feed");
            Assert.AreEqual(1, killFeed.childCount, "HeroKilled event must add one deduplicated row to #kill-feed.");
        }

        [Test]
        public void HeroPanel_InspectEnemyShowsStatsAndItemsReadOnlyWithoutLeakingGoldOrCooldowns()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new HeroPanel(root);

            var sim = new Simulation();
            var ownHero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var enemyHero = sim.Spawn(1, new Vector2(300f, 0f), 1800f, 320f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.TryAddItem(enemyHero, ItemId.GuardCharm));
            // Put enemy Q on cooldown to verify inspect mode does not leak live enemy cooldowns.
            Assert.IsTrue(sim.Apply(enemyHero, Order.Cast(0, ownHero.Position)));
            Assert.IsTrue(sim.Apply(enemyHero, Order.Cast(0, ownHero.Position)));
            Run(sim, 0.2);
            Assert.Greater(enemyHero.Abilities[0].CooldownRemaining, 0.5f);

            // Inspect visible enemy hero.
            panel.Update(sim, ownHero, enemyHero, suppressTooltip: false, inspecting: true, inspectedVisible: true);

            var heroName = root.Q<Label>("hero-name");
            var goldLabel = root.Q<Label>("gold-label");
            var shopBtn = root.Q<Button>("shop-toggle-btn");
            var stateLabel = root.Q<Label>("hero-state");
            var invGrid = root.Q("inventory-grid");
            var abilities = root.Q(className: "abilities");

            Assert.AreEqual("ЗЕНИЦУ", heroName.text);
            Assert.AreEqual(DisplayStyle.None, goldLabel.style.display.value, "Enemy gold must be hidden in inspect mode.");
            Assert.AreEqual(DisplayStyle.None, shopBtn.style.display.value, "Shop button must be hidden in inspect mode.");
            Assert.IsTrue(invGrid[0].ClassListContains("filled"), "Enemy inventory item must be visible in inspect mode.");
            var firstCd = abilities[0].Q<Label>(className: "cooldown");
            Assert.AreEqual("", firstCd.text, "Enemy live ability cooldown must not leak in inspect mode.");

            // When enemy enters fog of war, inspection stays open to read skills, freezes last-seen items, and hides new fogged purchases.
            Assert.IsTrue(sim.TryAddItem(enemyHero, ItemId.VanishStep));
            panel.Update(sim, ownHero, enemyHero, suppressTooltip: false, inspecting: true, inspectedVisible: false);
            Assert.AreEqual("ЗЕНИЦУ", heroName.text);
            Assert.AreEqual("В ТУМАНЕ", stateLabel.text);
            Assert.IsTrue(invGrid[0].ClassListContains("filled"), "Last-seen item stays visible.");
            Assert.IsFalse(invGrid[1].ClassListContains("filled"), "Fogged purchase must not leak during persistent inspect.");

            // Returning to own hero restores name and economy controls.
            panel.Update(sim, ownHero, ownHero, suppressTooltip: false, inspecting: false, inspectedVisible: true);
            Assert.AreEqual("ИККИ", heroName.text);
            Assert.AreEqual(DisplayStyle.Flex, goldLabel.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, shopBtn.style.display.value);
        }

        [Test]
        public void HeroAutoAttack_ChasesSwingsDealsAgilityDamageBreaksInvisAndRoundTripsSnapshots()
        {
            var sim = new Simulation();
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var zen = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 5f);
            Assert.IsTrue(ikki.IsInvisible);

            // AttackUnit chases enemy into melee range (200u), breaks invis on swing start, and lands Agility damage after HeroAttackPoint.
            Assert.IsTrue(sim.Apply(ikki, Order.AttackUnit(zen.Id, zen.Position)));
            Run(sim, 0.55); // ~160u chase at 350 u/s (~0.46s) -> swing started
            Assert.IsFalse(ikki.IsInvisible, "Starting an auto-attack swing breaks invisibility.");
            Assert.Greater(ikki.AttackSwingRemaining, 0f, "Hero should be mid-swing.");
            Assert.AreEqual(2000f, zen.Health, "Damage must not land before HeroAttackPoint completes.");

            // Snapshot preserves mid-swing state and LastAttackTick.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(snap)))
                mirror.ReadState(r);
            Assert.AreEqual(ikki.AttackWardId, mirror.GetUnit(ikki.Id).AttackWardId);
            Assert.AreEqual(ikki.AttackSwingRemaining, mirror.GetUnit(ikki.Id).AttackSwingRemaining, 1e-4f);
            Assert.AreEqual(ikki.LastAttackTick, mirror.GetUnit(ikki.Id).LastAttackTick);

            Run(sim, 0.45);
            Assert.AreEqual(2000f - ikki.Agility, zen.Health, 1e-3f, "First auto-attack deals Agility damage.");

            // Second swing lands after HeroAttackInterval (1.5s total cycle).
            Run(sim, 1.55);
            Assert.AreEqual(2000f - 2f * ikki.Agility, zen.Health, 1e-3f, "Second auto-attack lands after fixed 1.5s interval.");

            // AttackMove on ground near an enemy automatically engages them.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(-250f, 0f))));
            Assert.AreEqual(-1, ikki.AttackWardId);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(zen.Position + new Vector2(80f, 0f))));
            Assert.AreEqual(zen.Id, ikki.AttackWardId);
        }

        [Test]
        public void PredictedCastEvents_LenCancelRecastReplaysAnimWhileReconciliationShiftStaysDeduped()
        {
            var sim = new Simulation();
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            sim.SpawnMaster(ikki, Loadouts.Len);

            var tryCastStart = typeof(UnitViews).GetMethod("TryConsumePredictedCastStart", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(tryCastStart);

            int seenCastSeq = 0;

            int ConsumeEvents(Simulation world, Unit unit)
            {
                if (unit.CastSeq < seenCastSeq) seenCastSeq = unit.CastSeq;
                int dispatched = 0;
                var events = world.Events;
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id || ev.Kind != SimEventKind.CastStart) continue;
                    var args = new object[] { events, i, unit.Id, seenCastSeq };
                    bool ok = (bool)tryCastStart.Invoke(null, args);
                    seenCastSeq = (int)args[3];
                    if (ok) dispatched++;
                }
                return dispatched;
            }

            // 1. Cast Q -> observed.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            sim.Step();
            Assert.AreEqual(1, ConsumeEvents(sim, ikki), "First Q cast must dispatch animation.");

            // 2. Len cancels Q with Move -> emits CastCancel and round-trips through snapshots.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, 200f))));
            sim.Step();
            Assert.IsTrue(sim.Events.Any(e => e.UnitId == ikki.Id && e.Kind == SimEventKind.CastCancel));
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms)) { sim.WriteState(w); snap = ms.ToArray(); }
            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(snap))) mirror.ReadState(r);
            Assert.IsTrue(mirror.Events.Any(e => e.UnitId == ikki.Id && e.Kind == SimEventKind.CastCancel));
            Assert.AreEqual(0, ConsumeEvents(sim, ikki));

            // 3. Recast Q immediately (well inside MinRecastTicks) -> MUST dispatch animation again.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            sim.Step();
            Assert.AreEqual(1, ConsumeEvents(sim, ikki), "Recast Q after Len cancel must replay cast animation.");

            // 4. Cancel + recast within a single rendered frame -> still dispatches the recast once.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(0f, -200f))));
            sim.Step();
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, new Vector2(200f, 0f))));
            sim.Step();
            Assert.AreEqual(1, ConsumeEvents(sim, ikki), "Same-frame cancel + recast Q must dispatch the new Q cast.");

            // 5. Reconciliation shift (+2 ticks) of that cancel+recast sequence must NOT double-play.
            var shiftedSim = new Simulation();
            var shiftedIkki = shiftedSim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            shiftedSim.SpawnMaster(shiftedIkki, Loadouts.Len);
            shiftedSim.Step();
            shiftedSim.Step();
            Assert.IsTrue(shiftedSim.Apply(shiftedIkki, Order.Cast(0, new Vector2(200f, 0f))));
            shiftedSim.Step();
            Assert.IsTrue(shiftedSim.Apply(shiftedIkki, Order.Move(new Vector2(0f, 200f))));
            shiftedSim.Step();
            Assert.IsTrue(shiftedSim.Apply(shiftedIkki, Order.Cast(0, new Vector2(200f, 0f))));
            shiftedSim.Step();
            Assert.IsTrue(shiftedSim.Apply(shiftedIkki, Order.Move(new Vector2(0f, -200f))));
            shiftedSim.Step();
            Assert.IsTrue(shiftedSim.Apply(shiftedIkki, Order.Cast(0, new Vector2(200f, 0f))));
            shiftedSim.Step();

            Assert.AreEqual(0, ConsumeEvents(shiftedSim, shiftedIkki), "Reconciliation +2 tick shift must not double-play the active cast.");
        }

        [Test]
        public void SelectionRing_OrderFlashPulsesTwice()
        {
            float peak1 = UnitViews.EvaluateOrderFlash(0f, 0.6f, out float scaleStart);
            float dip = UnitViews.EvaluateOrderFlash(0.6f * 0.46f, 0.6f, out _);
            float peak2 = UnitViews.EvaluateOrderFlash(0.6f * 0.56f, 0.6f, out _);
            float end = UnitViews.EvaluateOrderFlash(0.6f, 0.6f, out float scaleEnd);

            Assert.Greater(peak1, 0.9f);
            Assert.Less(dip, 0.15f);
            Assert.Greater(peak2, 0.85f);
            Assert.AreEqual(0f, end, 0.001f);
            Assert.Greater(scaleStart, 1.2f);
            Assert.AreEqual(1f, scaleEnd, 0.001f);
        }

        [Test]
        public void PlayerInput_AllowsSpellbookWhileStunned_RejectsNormalAbilities()
        {
            var go = new GameObject("InputTest");
            try
            {
                var input = go.AddComponent<PlayerInput>();
                var validate = typeof(PlayerInput).GetMethod("ValidateSlotBeforeAim", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(validate);

                var sim = new Simulation();
                var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
                sim.ApplyModifier<StunModifier>(ikki, ikki, 1f);

                Assert.IsFalse((bool)validate.Invoke(input, new object[] { sim, ikki, ikki, 0, ikki.Abilities[0], 0 }),
                    "Normal ability Q must be rejected while stunned.");
                Assert.IsTrue((bool)validate.Invoke(input, new object[] { sim, ikki, ikki, 5, ikki.Abilities[5], 5 }),
                    "Spellbook R must remain usable while stunned.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PlayerInput_LetsARunningDisposalThroughControl_ButNotItsFirstPress()
        {
            var go = new GameObject("InputTest");
            try
            {
                var input = go.AddComponent<PlayerInput>();
                var validate = typeof(PlayerInput).GetMethod("ValidateSlotBeforeAim", BindingFlags.NonPublic | BindingFlags.Instance);
                var sim = new Simulation();
                var her = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Valencina);
                sim.Spawn(1, new Vector2(400f, 0f), 5000f, 300f);
                var g = ValencinaG.Of(her);
                int index = her.Abilities.ToList().IndexOf(g);
                bool Passes() => (bool)validate.Invoke(input, new object[] { sim, her, her, index, sim.ActiveForm(her, index), 7 });

                Assert.IsFalse(Passes(), "Closed before her first overheat.");
                g.Open = true;
                sim.ApplyModifier<StunModifier>(her, her, 0.1f);
                Assert.IsFalse(Passes(), "The first press needs her free.");
                for (int i = 0; i < 12; i++) sim.Step();
                Assert.IsTrue(Passes());
                Assert.IsTrue(sim.Apply(her, Order.Cast(index, new Vector2(400f, 0f))));
                for (int i = 0; i < 60 && her.Dash == null; i++) sim.Step();
                Assert.IsTrue(Passes(), "The input leaves a press inside the strike to the simulation.");
                for (int i = 0; i < 60 && g.NextStrike == 0; i++) sim.Step();
                sim.ApplyModifier<StunModifier>(her, her, 1f);
                Assert.IsTrue(Passes(), "The running series is pressed through a stun.");
                Assert.IsFalse((bool)validate.Invoke(input, new object[] { sim, her, her, 0, her.Abilities[0], 0 }), "Other skills are not.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CodexCatalog_CoversAllHeroesMastersRelationsAndItems()
        {
            foreach (string hero in Loadouts.PlayableHeroes)
            {
                var baseKit = CodexCatalog.BuildHeroKit(hero, withRelic: false);
                var relicKit = CodexCatalog.BuildHeroKit(hero, withRelic: true);
                Assert.IsNotNull(baseKit, $"Null CodexUnitKit for hero {hero}");
                Assert.IsNotNull(relicKit);
                Assert.Greater(baseKit.PrimaryAbilities.Count, 0);
                if (ItemCatalog.RelicForHero(hero) != ItemId.None)
                {
                    if (baseKit.PreviewUnit.Abilities.Any(a => a.IsCombo))
                        Assert.Greater(baseKit.SecondaryAbilities.Count, 0);
                    Assert.AreNotEqual(ItemId.None, baseKit.PersonalRelic);
                }
            }

            // Ikki recasts, book stances, F-F recast, and relic duration/agi preview.
            var ikkiBase = CodexCatalog.BuildHeroKit(Loadouts.Ikki, withRelic: false);
            var ikkiRelic = CodexCatalog.BuildHeroKit(Loadouts.Ikki, withRelic: true);
            var ikkiE = ikkiBase.PrimaryAbilities.First(n => n.Ability is IkkiE);
            Assert.AreEqual(1, ikkiE.Children.Count);
            Assert.IsInstanceOf<IkkiEE>(ikkiE.Children[0].Ability);
            Assert.AreEqual(CodexLinkKind.Recast, ikkiE.Children[0].LinkKind);

            var ikkiR = ikkiBase.PrimaryAbilities.First(n => n.Ability is IkkiR);
            Assert.AreEqual(3, ikkiR.Children.Count);
            Assert.IsTrue(ikkiR.Children.All(c => c.LinkKind == CodexLinkKind.StanceForm && c.Ability is IkkiBookDash));

            var ikkiF = ikkiBase.PrimaryAbilities.First(n => n.Ability is IkkiF);
            var ikkiFRelic = ikkiRelic.PrimaryAbilities.First(n => n.Ability is IkkiF);
            Assert.AreEqual(1, ikkiF.Children.Count);
            Assert.IsInstanceOf<IkkiFF>(ikkiF.Children[0].Ability);
            Assert.IsFalse(ikkiF.Children[0].RequiresRelic);
            Assert.AreEqual(ikkiF.Description, ikkiFRelic.Description, "Ikki relic only unlocks G without changing F numbers.");
            Assert.IsTrue(ikkiBase.SecondaryAbilities.First(n => n.Ability is IkkiCombo).RequiresRelic);

            // Zenitsu route commands (F->Q/W) and combo flight dash (G->Q).
            var zenBase = CodexCatalog.BuildHeroKit(Loadouts.Zenitsu, withRelic: false);
            var zenRelic = CodexCatalog.BuildHeroKit(Loadouts.Zenitsu, withRelic: true);
            var zenF = zenBase.PrimaryAbilities.First(n => n.Ability is ZenitsuF);
            Assert.AreEqual(2, zenF.Children.Count);
            Assert.IsTrue(zenF.Children.All(c => c.LinkKind == CodexLinkKind.RouteCommand));
            var zenG = zenBase.SecondaryAbilities.First(n => n.Ability is ZenitsuCombo);
            Assert.AreEqual(1, zenG.Children.Count);
            Assert.AreEqual(CodexLinkKind.ComboForm, zenG.Children[0].LinkKind);
            Assert.IsFalse(zenF.RequiresRelic, "Zenitsu F is unlocked by Yellow 4 talent, not Relic.");
            Assert.AreEqual(
                zenBase.PrimaryAbilities.First(n => n.Ability is ZenitsuD).Description,
                zenRelic.PrimaryAbilities.First(n => n.Ability is ZenitsuD).Description,
                "Zenitsu relic only unlocks G without altering D mark gain.");

            // Vespa recasts & stack replacement (Q->Q2, E->Stinger, R->Return).
            var vespaBase = CodexCatalog.BuildHeroKit(Loadouts.Vespa, withRelic: false);
            var vespaQ = vespaBase.PrimaryAbilities.First(n => n.Ability is VespaQ);
            Assert.AreEqual(1, vespaQ.Children.Count);
            Assert.IsInstanceOf<VespaQRecast>(vespaQ.Children[0].Ability);
            var vespaE = vespaBase.PrimaryAbilities.First(n => n.Ability is VespaE);
            Assert.AreEqual(1, vespaE.Children.Count);
            Assert.IsInstanceOf<VespaEStinger>(vespaE.Children[0].Ability);
            var vespaT = vespaBase.PrimaryAbilities.First(n => n.Ability is VespaT);
            Assert.AreEqual(5, vespaT.SlotIndex);
            Assert.AreEqual(2, vespaT.Children.Count);
            Assert.IsInstanceOf<VespaTReturn>(vespaT.Children[0].Ability);
            Assert.AreEqual("R → R", vespaT.Children[0].KeyOverride);
            Assert.IsInstanceOf<VespaTDash>(vespaT.Children[1].Ability);
            Assert.AreEqual("R → D", vespaT.Children[1].KeyOverride);

            // Masters: seals, unique skills, Heracles R upgrade (Ilya), Cat dash & Swap (Len), Zelretch (Rin).
            foreach (string master in Loadouts.PlayableMasters)
            {
                var mBase = CodexCatalog.BuildMasterKit(master, withUpgrade: false, withEmpowered: false);
                var mEmp = CodexCatalog.BuildMasterKit(master, withUpgrade: true, withEmpowered: true);
                Assert.IsNotNull(mBase, $"Null CodexUnitKit for master {master}");
                int expectedPrimary = (master == Loadouts.Ilyasviel || master == Loadouts.Len) ? 3 : 2;
                Assert.AreEqual(expectedPrimary, mBase.PrimaryAbilities.Count);
                Assert.AreEqual(5, mBase.SecondaryAbilities.Count);
                Assert.IsFalse(string.IsNullOrEmpty(mBase.Visual.UpgradeSummary));

                var qSealBase = mBase.SecondaryAbilities.First(n => n.Ability is SealDelayedTeleport);
                var qSealEmp = mEmp.SecondaryAbilities.First(n => n.Ability is SealDelayedTeleport);
                Assert.AreEqual(qSealBase.SealCost - 1, qSealEmp.SealCost);
            }

            var ilyaKit = CodexCatalog.BuildMasterKit(Loadouts.Ilyasviel, withUpgrade: true, withEmpowered: false);
            var ilyaQ = ilyaKit.SecondaryAbilities.First(n => n.Ability is SealDelayedTeleport);
            Assert.AreEqual(0, ilyaQ.Children.Count);
            var ilyaR = ilyaKit.PrimaryAbilities.First(n => n.Ability is HeraclesCharge);
            Assert.AreEqual(5, ilyaR.SlotIndex);
            Assert.IsTrue(ilyaR.RequiresMasterUpgrade);
            Assert.AreEqual(CodexLinkKind.MasterUpgrade, ilyaR.LinkKind);

            var lenKit = CodexCatalog.BuildMasterKit(Loadouts.Len, withUpgrade: true, withEmpowered: false);
            var lenF = lenKit.PrimaryAbilities.First(n => n.Ability is LenDream);
            Assert.AreEqual(2, lenF.Children.Count);
            Assert.IsInstanceOf<LenCatDash>(lenF.Children[0].Ability);
            Assert.IsInstanceOf<LenSwap>(lenF.Children[1].Ability);
            var lenR = lenKit.PrimaryAbilities.First(n => n.Ability is LenSleepOrb);
            Assert.AreEqual(5, lenR.SlotIndex);
            Assert.IsTrue(lenR.RequiresMasterUpgrade);
            Assert.AreEqual(CodexLinkKind.MasterUpgrade, lenR.LinkKind);
            Assert.AreEqual(1, lenR.Children.Count);
            Assert.IsInstanceOf<LenSnowstorm>(lenR.Children[0].Ability);
            Assert.AreEqual("R → R", lenR.Children[0].KeyOverride);

            var rinBase = CodexCatalog.BuildMasterKit(Loadouts.Rin, withUpgrade: false, withEmpowered: false);
            var rinUpg = CodexCatalog.BuildMasterKit(Loadouts.Rin, withUpgrade: true, withEmpowered: false);
            Assert.AreEqual(ItemId.ZelretchSword, rinBase.SpecialMasterItem);
            Assert.AreNotEqual(rinBase.SpecialMasterItemDescription, rinUpg.SpecialMasterItemDescription);

            // Items: all 9 base shop items, all 4 Black Market exclusives + Blue/Green tiers, relics & 4 Grail boons.
            var shopGroups = CodexCatalog.GetBaseShopGroups();
            var shopIds = shopGroups.SelectMany(g => g.Items).Select(i => i.Id).ToList();
            Assert.AreEqual(ItemCatalog.BaseShopItems.Length, shopIds.Count);
            foreach (var id in ItemCatalog.BaseShopItems)
                Assert.Contains(id, shopIds);

            var bmGroups = CodexCatalog.GetBlackMarketGroups();
            var bmIds = bmGroups.SelectMany(g => g.Items).Select(i => i.Id).ToList();
            foreach (var id in ItemCatalog.BlackMarketExclusives)
                Assert.Contains(id, bmIds);
            Assert.IsTrue(bmGroups.Any(g => g.Tier == BlackMarketTier.Blue && g.Items.All(i => i.AuctionStartPrice < i.Cost)));
            Assert.IsTrue(bmGroups.Any(g => g.Tier == BlackMarketTier.Green && g.Items.All(i => i.AuctionStartPrice < i.Cost)));

            int expectedRelicCount = Loadouts.PlayableHeroes.Count(h => ItemCatalog.RelicForHero(h) != ItemId.None);
            Assert.AreEqual(expectedRelicCount, CodexCatalog.GetRelicItems().Count);
            Assert.AreEqual(1, CodexCatalog.GetSpecialItems().Count);
            Assert.AreEqual(RoundState.GrailBoonCount, CodexCatalog.GetGrailBoons().Count);
        }

        [Test]
        public void CodexAndDraftInspector_BuildAndSwitchCleanly()
        {
            var vta = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(vta);
            var root = vta.Instantiate();
            var lobbyMain = root.Q("lobby-play-panel")?.parent;
            Assert.IsNotNull(lobbyMain);

            var codex = new CodexPanel(lobbyMain);
            codex.Show(true);
            Assert.IsTrue(codex.IsShown);
            Assert.Greater(codex.Root.Query(className: "kit-branch-row").ToList().Count, 0);

            var heroesView = codex.Root.Q("codex-heroes-view");
            var mastersView = codex.Root.Q("codex-masters-view");
            var itemsView = codex.Root.Q("codex-items-view");
            Assert.IsNotNull(heroesView);
            Assert.IsNotNull(mastersView);
            Assert.IsNotNull(itemsView);

            foreach (string hero in Loadouts.PlayableHeroes)
            {
                codex.SelectHero(hero);
                Assert.AreEqual(HeroVisual.For(hero).Name, heroesView.Q<Label>("kit-title")?.text);
                Assert.Greater(heroesView.Query(className: "kit-skill-card").ToList().Count, 0);
                var kit = CodexCatalog.BuildHeroKit(hero, withRelic: false);
                if (kit.PrimaryAbilities.Any(a => a.Children.Count > 0) || kit.SecondaryAbilities.Any(a => a.Children.Count > 0))
                    Assert.Greater(heroesView.Query(className: "kit-branch-row").ToList().Count, 0);
            }

            codex.SelectTab(CodexTab.Masters);
            foreach (string m in Loadouts.PlayableMasters)
            {
                codex.SelectMaster(m);
                Assert.AreEqual(HeroVisual.For(m).Name, mastersView.Q<Label>("kit-title")?.text);
            }

            codex.SelectTab(CodexTab.Items);
            codex.SelectItemsSubTab(CodexItemsSubTab.BaseShop);
            Assert.AreEqual(ItemCatalog.BaseShopItems.Length, itemsView.Query(className: "codex-item-card").ToList().Count);

            codex.SelectItemsSubTab(CodexItemsSubTab.BlackMarket);
            Assert.Greater(itemsView.Query(className: "bm-banner").ToList().Count, 0);
            Assert.Greater(itemsView.Query(className: "codex-item-card").ToList().Count, ItemCatalog.BlackMarketExclusives.Length);

            int expectedRelicCount = Loadouts.PlayableHeroes.Count(h => ItemCatalog.RelicForHero(h) != ItemId.None);
            codex.SelectItemsSubTab(CodexItemsSubTab.RelicsAndGrail);
            Assert.AreEqual(
                expectedRelicCount + 1 + CodexCatalog.GetMegaItems().Count + RoundState.GrailBoonCount,
                itemsView.Query(className: "codex-item-card").ToList().Count);

            var compactInspector = new KitInspectorView(compact: true);
            compactInspector.ShowHero(Loadouts.Ikki);
            Assert.IsTrue(compactInspector.Root.ClassListContains("compact"));
            Assert.Greater(compactInspector.Root.Query(className: "kit-skill-card").ToList().Count, 0);
            compactInspector.ShowHero(Loadouts.Vespa);
            Assert.Greater(compactInspector.Root.Query(className: "kit-branch-row").ToList().Count, 0);
            compactInspector.ShowMaster(Loadouts.Len);
            Assert.Greater(compactInspector.Root.Query(className: "kit-branch-row").ToList().Count, 0);
        }

        [Test]
        public void HudTimeline_LocalHostReadsAuthoritativeWorld_RemoteClientReadsRemoteWorld()
        {
            var server = new Simulation(isAuthority: true);
            var own = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.LiShuwen);
            var enemy = server.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            server.Step();

            static byte[] SnapshotBytes(Simulation sim)
            {
                using var ms = new MemoryStream();
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                return ms.ToArray();
            }

            // Remote client receives pre-hit snapshot into Remote.World (lagging behind server).
            var remoteClient = new ClientPrediction();
            byte[] preHit = SnapshotBytes(server);
            remoteClient.OnSnapshot(preHit, 0, own.Id, 0.0);
            remoteClient.Remote.Advance(0.1);

            // Server applies damage + stun on the next tick.
            server.ApplyMagicalDamage(own, enemy, 400f);
            server.ApplyModifier<StunModifier>(enemy, own, 1.5f);
            server.Step();
            byte[] postHit = SnapshotBytes(server);

            // Local host receives postHit directly on the same tick: RemoteWorld == World.
            var hostClient = new ClientPrediction();
            hostClient.SyncLocalHost(postHit, postHit.Length, own.Id);
            Assert.AreSame(hostClient.World, hostClient.RemoteWorld);

            var hostOwn = hostClient.OwnUnit;
            var hostEnemy = hostClient.World.GetUnit(enemy.Id);
            var resolvedHost = HudChrome.ResolveDrawnUnit(hostClient.World, hostClient.RemoteWorld, hostOwn, hostEnemy, out var hostSim);
            Assert.AreSame(hostEnemy, resolvedHost);
            Assert.AreSame(hostClient.World, hostSim);

            // Remote client keeps non-local units on monotonic Remote.World.
            var remoteOwn = remoteClient.OwnUnit;
            var remotePredEnemy = remoteClient.World.GetUnit(enemy.Id);
            var resolvedRemote = HudChrome.ResolveDrawnUnit(remoteClient.World, remoteClient.RemoteWorld, remoteOwn, remotePredEnemy, out var remoteSim);
            Assert.AreSame(remoteClient.Remote.World.GetUnit(enemy.Id), resolvedRemote);
            Assert.AreSame(remoteClient.Remote.World, remoteSim);

            var container = new VisualElement();
            var bars = new UnitBars(container);
            bars.SyncUnitBar(0, hostClient.World, hostClient.RemoteWorld, hostOwn, hostOwn, hostEnemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            var barRoot = container[0];
            Assert.AreEqual($"{Mathf.CeilToInt(hostEnemy.Health)}", barRoot.Q<Label>(className: "unit-bar-hp")?.text,
                "local host overhead bar must read authoritative post-hit HP immediately");
            Assert.AreEqual(DisplayStyle.Flex, barRoot.Q(className: "world-stun-track")?.style.display.value,
                "local host overhead stun bar must appear immediately on authoritative tick");
        }

        [Test]
        public void SoloTestLobby_EnemyCommandHudInfiniteHpBarAndOptimizedF10Drawer()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var sim = new Simulation(isAuthority: true);
            var own = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            sim.SpawnMaster(own, Loadouts.Kiritsugu);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.SpawnMaster(enemy, Loadouts.Rin);
            enemy.Gold = 5000;
            sim.Dummy.Enabled = true;
            sim.Dummy.InfiniteHp = true;
            sim.Dummy.ControlledUnitId = own.Id;

            var panel = new HeroPanel(root);

            // 1. Read-only enemy inspection hides keycaps and economy chrome.
            panel.Update(sim, own, enemy, inspecting: true, inspectedVisible: true, canCommandInspected: false);
            var abilities = root.Q(className: "abilities");
            Assert.Greater(abilities.childCount, 0);
            Assert.AreEqual("ВР", root.Q<Label>("portrait-badge")?.text);
            Assert.AreEqual(DisplayStyle.None, abilities[0].Q<Label>(className: "keycap")?.style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q<Label>("gold-label")?.style.display.value);
            Assert.IsTrue(root.Q<Label>("health")?.text.Contains("∞"), "Infinite-HP dummy HUD health label should display ∞");

            // 2. Solo-test controllable enemy selection keeps enemy badge while restoring keycaps, gold/shop, and enemy master card.
            panel.Update(sim, own, enemy, inspecting: true, inspectedVisible: true, canCommandInspected: true);
            Assert.AreEqual("ВР", root.Q<Label>("portrait-badge")?.text);
            Assert.AreEqual(DisplayStyle.Flex, abilities[0].Q<Label>(className: "keycap")?.style.display.value,
                "Commandable enemy hero must show ability keycaps");
            Assert.AreEqual(DisplayStyle.Flex, root.Q<Label>("gold-label")?.style.display.value,
                "Commandable enemy hero must show gold and economy controls");
            Assert.AreEqual(HeroVisual.For(Loadouts.Rin).ShortName.ToUpperInvariant(), root.Q<Label>("master-card-name")?.text,
                "Commandable enemy hero must display its own paired Master card");

            // 3. UnitBars renders ∞ suffix on infinite-HP training dummy.
            var barContainer = new VisualElement();
            var bars = new UnitBars(barContainer);
            bars.SyncUnitBar(0, sim, sim, own, own, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual("2000 ∞", barContainer[0].Q<Label>(className: "unit-bar-hp")?.text);
            sim.Dummy.InfiniteHp = false;
            bars.SyncUnitBar(0, sim, sim, own, own, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual("2000", barContainer[0].Q<Label>(className: "unit-bar-hp")?.text);

            // 4. Optimized F10 drawer has 3 tabs, pinned header/quick-bar/footer, and hides defense sub-dropdowns when defense is None.
            Assert.IsNotNull(root.Q<Button>("drawer-tab-heroes"));
            Assert.IsNotNull(root.Q<Button>("drawer-tab-dummy"));
            Assert.IsNotNull(root.Q<Button>("drawer-tab-match"));
            var paneHeroes = root.Q("drawer-pane-heroes");
            var paneDummy = root.Q("drawer-pane-dummy");
            var paneMatch = root.Q("drawer-pane-match");
            Assert.IsNotNull(paneHeroes);
            Assert.IsNotNull(paneDummy);
            Assert.IsNotNull(paneMatch);
            Assert.IsNotNull(root.Q("drawer-scroll"));
            Assert.IsNotNull(root.Q("drawer-footer"));
            Assert.IsNotNull(root.Q<Label>("drawer-active-target"));
            Assert.IsNotNull(paneHeroes.Q<Button>("give-talent-white-btn"), "Talent currency controls must live in Heroes tab");
            Assert.IsNotNull(paneHeroes.Q<Button>("give-talent-all-btn"));
            Assert.IsNotNull(paneHeroes.Q<Button>("reset-talents-btn"));
            Assert.IsNotNull(paneHeroes.Q<Button>("open-talent-tree-btn"));
            Assert.IsNull(paneMatch.Q<Button>("give-talent-white-btn"), "Talents must be moved out of Match tab");

            var matchMenu = new MatchMenu(root, net: null, views: null, openSettings: null, playerInput: null);
            Assert.AreEqual(DisplayStyle.Flex, paneHeroes.style.display.value);
            Assert.AreEqual(DisplayStyle.None, paneDummy.style.display.value);
            Assert.AreEqual(DisplayStyle.None, paneMatch.style.display.value);

            var selectTab = typeof(MatchMenu).GetMethod("SelectDrawerTab", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(selectTab);
            selectTab.Invoke(matchMenu, new object[] { 1 });
            Assert.AreEqual(DisplayStyle.None, paneHeroes.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, paneDummy.style.display.value);
            Assert.AreEqual(DisplayStyle.None, paneMatch.style.display.value);

            var defDetails = typeof(MatchMenu).GetField("dummyDefenseDetails", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(matchMenu) as VisualElement;
            Assert.IsNotNull(defDetails);
            Assert.AreEqual(DisplayStyle.None, defDetails.style.display.value, "Defense level/sector dropdowns must stay hidden when DefenseMode is None");
            var infToggle = typeof(MatchMenu).GetField("dummyInfiniteHpToggle", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(matchMenu) as Toggle;
            Assert.IsNotNull(infToggle);
            Assert.IsTrue(infToggle.value, "Infinite HP toggle should default to true");

            selectTab.Invoke(matchMenu, new object[] { 2 });
            Assert.AreEqual(DisplayStyle.Flex, paneMatch.style.display.value);

            // 5. All F10 match/economy/talent controls & HUD economy/talent buttons match C# bindings.
            foreach (var btnId in new[]
            {
                "round-end-btn", "round-restart-btn", "win-blue-btn", "win-red-btn",
                "give-gold-btn", "give-shard-btn", "give-relic-btn",
                "give-talent-white-btn", "give-talent-yellow-btn", "give-talent-red-btn",
                "give-talent-all-btn", "reset-talents-btn",
                "bm-resolve-btn", "bm-restart-btn", "bm-give-lot-btn",
                "grail-toggle-btn", "talent-toggle-btn", "black-market-btn", "shop-toggle-btn",
            })
            {
                Assert.IsNotNull(root.Q<Button>(btnId), $"Missing UXML button #{btnId}");
            }
            Assert.IsNotNull(root.Q<Toggle>("no-time-limit"), "Missing UXML toggle #no-time-limit");
        }

        [Test]
        public void UnitBars_StrictRulesBlinkCooldown_CoexistsWithRohanSideBadges()
        {
            var sim = new Simulation();
            sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
            var ric = sim.Spawn(0, Vector2.Zero, 2100f, 320f, Loadouts.Ricardo);
            var rohan = sim.Spawn(0, new Vector2(180f, 0f), 2000f, 310f, Loadouts.Rohan);
            var enemy = sim.Spawn(1, new Vector2(460f, 0f), 3000f, 300f, Loadouts.Ikki);

            Assert.IsTrue(sim.AddTalentCurrency(ric, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(ric, RicardoTalents.StrictRules));
            Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleDontTouchDad, activationSeconds: RicardoTalents.StrictRuleMinActivationSeconds));
            Run(sim, RicardoTalents.StrictRuleMinActivationSeconds + 0.15);

            // Enemy violates Strict Rules (> 1250 dmg to Ricardo) -> 30 s debuff with ready A-blink.
            sim.ApplyDamage(enemy, ric, 1300f, isDirect: true);
            Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(enemy));

            // Rohan inscribes a Command Book rule (creating BookIcons + BookCd) and lands a Q sheet (PersonalMark) on the same enemy.
            var book = RohanStandController.Of(rohan);
            Assert.IsNotNull(book);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.SelectCommandBookSlot(rohan, 0));
            int dIndex = rohan.abilities.IndexOf(book);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIndex, enemy.Id, enemy.Position)));
            Run(sim, book.CastTime + 0.35);
            rohan.Position = new Vector2(80f, 0f);
            rohan.MoveTarget = null;
            var sheet = RohanQ.Of(rohan);
            int qIndex = rohan.abilities.IndexOf(sheet);
            Assert.GreaterOrEqual(qIndex, 0);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(qIndex, enemy.Position)));
            Run(sim, sheet.CastTime + sheet.Range / Math.Max(1f, sheet.Speed) + 0.35f);
            Assert.IsNotNull(RohanPaperMarkModifier.Of(enemy, rohan));

            var container = new VisualElement();
            var bars = new UnitBars(container);

            // 1. Ricardo's view: BookIcons + BookCd + ready Strict Rules blink badge ("A", beside-other).
            bars.SyncUnitBar(0, sim, sim, ric, ric, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            var sideMarks = container[0].Q(className: "world-side-marks");
            var bookIcons = sideMarks.Q(className: "world-book-icons");
            var bookCd = sideMarks.Q(className: "world-book-cd");
            var blinkBadge = sideMarks.Q(className: "world-blink-cd");
            Assert.IsNotNull(blinkBadge);
            Assert.AreEqual(DisplayStyle.Flex, bookIcons.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, bookCd.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, blinkBadge.style.display.value);
            Assert.IsTrue(blinkBadge.ClassListContains("blink-ready"));
            Assert.IsTrue(blinkBadge.ClassListContains("beside-other"));
            Assert.AreEqual("A", blinkBadge.Q<Label>(className: "world-blink-cd-label")?.text);

            // 2. After Ricardo A-blinks, badge switches to 10 s countdown and stays cleanly separated beside Rohan's badges.
            Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
            bars.SyncUnitBar(0, sim, sim, ric, ric, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual(DisplayStyle.Flex, blinkBadge.style.display.value);
            Assert.IsFalse(blinkBadge.ClassListContains("blink-ready"));
            Assert.AreEqual("10", blinkBadge.Q<Label>(className: "world-blink-cd-label")?.text);
            Assert.AreEqual(DisplayStyle.Flex, blinkBadge.Q(className: "world-blink-cd-fill").style.display.value);

            // 3. Rohan's view: PersonalMark is inserted before TargetBlink in SideMarks so all 4 side badges lay out cleanly.
            bars.SyncUnitBar(0, sim, sim, rohan, rohan, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            var personalMark = sideMarks.Q(className: "world-personal-mark");
            Assert.IsNotNull(personalMark);
            Assert.AreEqual(DisplayStyle.Flex, personalMark.style.display.value);
            Assert.IsTrue(personalMark.ClassListContains("beside-rule"));
            Assert.AreEqual(DisplayStyle.Flex, blinkBadge.style.display.value);
            Assert.IsTrue(blinkBadge.ClassListContains("beside-other"));
            Assert.Less(sideMarks.IndexOf(personalMark), sideMarks.IndexOf(blinkBadge),
                "PersonalMark must sit before TargetBlink in SideMarks so margins never collapse.");

            // 4. Enemy's own view must not see Ricardo's blink cooldown indicator.
            bars.SyncUnitBar(0, sim, sim, enemy, enemy, enemy, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual(DisplayStyle.None, blinkBadge.style.display.value);
        }

        [Test]
        public void StrictRulesPanel_ShowsAllMultipleViolators_InBannerAndActiveStrip()
        {
            var sim = new Simulation();
            sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
            var ric = sim.Spawn(0, Vector2.Zero, 2100f, 320f, Loadouts.Ricardo);
            var ally = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 310f, Loadouts.Bruno);
            var enemy1 = sim.Spawn(1, new Vector2(360f, 0f), 3000f, 300f, Loadouts.Ikki);
            var enemy2 = sim.Spawn(1, new Vector2(520f, 0f), 3000f, 300f, Loadouts.Rohan);

            Assert.IsTrue(sim.AddTalentCurrency(ric, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(ric, RicardoTalents.StrictRules));
            Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleEndure, activationSeconds: RicardoTalents.StrictRuleMinActivationSeconds));
            Run(sim, RicardoTalents.StrictRuleMinActivationSeconds + 0.15);

            var root = new VisualElement();
            var panel = new StrictRulesPanel(root, net: null);

            // Three players (two enemies + one ally) violate RuleEndure via counter/defensive items.
            Assert.IsTrue(sim.TryAddItem(enemy1, ItemId.TohsakaTokiomi) && sim.Apply(enemy1, Order.UseItem(0)));
            Assert.IsTrue(sim.TryAddItem(enemy2, ItemId.GuardCharm) && sim.Apply(enemy2, Order.UseItem(0)));
            Assert.IsTrue(sim.TryAddItem(ally, ItemId.DanteClock) && sim.Apply(ally, Order.UseItem(0)));

            Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy1)?.HasStrictMark == true);
            Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy2)?.HasStrictMark == true);
            Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(ally));

            // 1. During Violated banner alert: all 3 violator portraits are displayed and banner text mentions all 3.
            panel.Update(sim, ric, ric, suppressHud: false);
            var vRow = root.Q("strict-rules-violators-row");
            Assert.IsNotNull(vRow);
            Assert.AreEqual(DisplayStyle.Flex, vRow.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-violator-icon").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-violator-icon-1").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-violator-icon-2").style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q("strict-rules-violator-icon-3").style.display.value);

            var descLabel = typeof(StrictRulesPanel).GetField("bannerDesc", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(panel) as Label;
            var headerLabel = typeof(StrictRulesPanel).GetField("bannerHeader", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(panel) as Label;
            Assert.IsNotNull(descLabel);
            Assert.IsNotNull(headerLabel);
            StringAssert.Contains("×3", headerLabel.text);
            StringAssert.Contains(HeroVisual.For(Loadouts.Ikki).ShortName, descLabel.text);
            StringAssert.Contains(HeroVisual.For(Loadouts.Rohan).ShortName, descLabel.text);
            StringAssert.Contains(HeroVisual.For(Loadouts.Bruno).ShortName, descLabel.text);

            // 2. After 2.5 s alert flash returns to Active rule mode, compact strip still shows all 3 violators.
            Run(sim, 2.7);
            panel.Update(sim, ric, ric, suppressHud: false);
            var activeRow = root.Q("strict-rules-active-violators");
            Assert.IsNotNull(activeRow);
            Assert.AreEqual(DisplayStyle.Flex, activeRow.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-active-violator-0").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-active-violator-1").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-active-violator-2").style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q("strict-rules-active-violator-3").style.display.value);

            // 3. When rule expires naturally, final banner still shows all 3 violators (not cleared on expiry).
            Run(sim, 7.0);
            panel.Update(sim, ric, ric, suppressHud: false);
            Assert.AreEqual(DisplayStyle.Flex, vRow.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("strict-rules-violator-icon-2").style.display.value);
        }

        [Test]
        public void ValencinaHud_HidesPrivateBuffsFromEnemies_AlignsDisposalIcon_AndStructuresCodex()
        {
            var sim = new Simulation();
            var valencina = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            var ally = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);

            var d = ValencinaD.Of(valencina);
            var g = ValencinaG.Of(valencina);
            Assert.IsNotNull(d);
            Assert.IsNotNull(g);

            d.Future = 6;
            d.Poise = 8;
            d.Drum = 7;
            d.FuocoHits = 2;
            d.DuelTargetId = enemy.Id;
            d.DuelRemaining = 2f;
            d.SpadaStacks = 1;
            d.SpadaRemaining = 3f;
            d.Foreseeing = true;
            d.Slips = 1;

            // Enemy viewer (both HeroPanel inspect and FPS UnitBars.Effects) must never receive private Valencina buffs.
            var enemyBuffs = new System.Collections.Generic.List<HudBuffInfo>();
            HudModifiers.Collect(sim, valencina, enemyBuffs, includeTooltipText: true, viewer: enemy);
            Assert.IsFalse(enemyBuffs.Any(b => b.Key == "valencina-rounds"), "Enemy must not see drum rounds.");
            Assert.IsFalse(enemyBuffs.Any(b => b.Key == "valencina-fuoco"), "Enemy must not see Fuoco counter.");
            Assert.IsFalse(enemyBuffs.Any(b => b.Key == "valencina-duel"), "Enemy must not see Duelist crit window.");
            Assert.IsFalse(enemyBuffs.Any(b => b.Key == "valencina-future"), "Enemy must not see Accelerating Future.");
            Assert.IsTrue(enemyBuffs.Any(b => b.Key == "valencina-poise"));
            Assert.IsTrue(enemyBuffs.Any(b => b.Key == "valencina-spada"));
            Assert.IsTrue(enemyBuffs.Any(b => b.Key == "valencina-foresight"));

            // Own/allied viewer sees all private buffs, and Разгон tooltip reports basic attack speed & move speed.
            var ownBuffs = new System.Collections.Generic.List<HudBuffInfo>();
            HudModifiers.Collect(sim, valencina, ownBuffs, includeTooltipText: true, viewer: ally);
            Assert.IsTrue(ownBuffs.Any(b => b.Key == "valencina-rounds"));
            Assert.IsTrue(ownBuffs.Any(b => b.Key == "valencina-fuoco"));
            Assert.IsTrue(ownBuffs.Any(b => b.Key == "valencina-duel"));
            var futureBuff = ownBuffs.First(b => b.Key == "valencina-future");
            StringAssert.Contains($"{d.Future * d.FutureAttackSpeedPct:0}%", futureBuff.Description);
            StringAssert.Contains($"+{d.Future * d.FutureMoveSpeed:0}", futureBuff.Description);

            // Disposal (G) ready icon aligns with WTF mode and does not falsely light up during a 2nd overheat.
            int gIdx = valencina.Abilities.ToList().IndexOf(g);
            Assert.AreEqual("Hud/valencina_g", AbilityVisual.ForSlot(sim, valencina, gIdx, out _).Icon);
            sim.Wtf = true;
            Assert.AreEqual("Hud/valencina_g_ready", AbilityVisual.ForSlot(sim, valencina, gIdx, out _).Icon);
            sim.Wtf = false;
            g.Open = true;
            d.Overheated = true;
            d.Eye = 0;
            Assert.AreEqual("Hud/valencina_g", AbilityVisual.ForSlot(sim, valencina, gIdx, out _).Icon, "2nd overheat must not show G as ready.");
            d.Overheated = false;
            d.Eye = d.EyeMax;
            Assert.AreEqual("Hud/valencina_g_ready", AbilityVisual.ForSlot(sim, valencina, gIdx, out _).Icon);

            // Codex covers E/T tags, follow-up strike children for F/R/G, and strict Russian structured descriptions.
            var kit = CodexCatalog.BuildHeroKit(Loadouts.Valencina, withRelic: true);
            Assert.IsNotNull(kit);
            Assert.Greater(kit.PrimaryAbilities.First(n => n.Ability is ValencinaE).Tags.Count, 0);
            Assert.Greater(kit.PrimaryAbilities.First(n => n.Ability is ValencinaT).Tags.Count, 0);
            Assert.AreEqual(2, kit.PrimaryAbilities.First(n => n.Ability is ValencinaF).Children.Count);
            Assert.AreEqual(3, kit.PrimaryAbilities.First(n => n.Ability is ValencinaR).Children.Count);
            Assert.AreEqual(4, kit.SecondaryAbilities.First(n => n.Ability is ValencinaG).Children.Count);

            static void AssertCleanRussian(string text, string label)
            {
                Assert.IsTrue(DescriptionBlocks.IsStructured(text), $"{label} must use DescriptionBlocks.");
                Assert.IsFalse(text.Contains("отброс"), $"{label} must not use 'отброс'.");
                Assert.IsFalse(text.Contains("Tremor Burst"), $"{label} must not use English 'Tremor Burst'.");
                Assert.IsFalse(text.Contains("Burn"), $"{label} must not use English 'Burn'.");
                Assert.IsFalse(text.Contains("Poise"), $"{label} must not use English 'Poise'.");
                Assert.IsFalse(text.Contains("HP"), $"{label} must not use 'HP'.");
            }
            foreach (var node in kit.PrimaryAbilities.Concat(kit.SecondaryAbilities))
            {
                AssertCleanRussian(node.Description, node.Title);
                foreach (var child in node.Children)
                    AssertCleanRussian(child.Description, child.Title);
            }

            // HeroPanel hides the underlying GradientBar and skips "ЗАРЯД" label for Eye style, and binds RhythmBar to a commandable dummy.
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);
            d.StartRhythm(valencina, ValencinaRhythmChain.Q, 0.39f);
            panel.Update(sim, enemy, valencina, inspecting: true, inspectedVisible: true, canCommandInspected: true);
            var resLabel = root.Q<Label>("resource-label");
            Assert.AreEqual(DisplayStyle.None, resLabel.style.display.value);
            Assert.IsFalse((resLabel.text ?? "").Contains("ЗАРЯД"), "Eye resource style must not format default ЗАРЯД label.");
            Assert.IsTrue(root.Q(className: "bottom-center").ClassListContains("has-rhythm"), "Commandable sandbox dummy must drive RhythmBar.");
        }
    }
}
