using System;
using System.IO;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.View.Tests
{
    public sealed class TalentPresentationTests
    {
        static readonly Regex CodeComments = new Regex(@"/\*[\s\S]*?\*/|//[^\r\n]*", RegexOptions.Compiled);

        [OneTimeSetUp]
        public void LoadData() => Fbt.Core.Tests.TestData.EnsureNpcLoaded();

        static void Run(Simulation sim, double seconds)
        {
            for (int i = (int)Math.Round(seconds * Simulation.TickRate); i > 0; i--) sim.Step();
        }

        [Test]
        public void TalentTreePanel_Builds14NodesUpdatesStatesAndCurrenciesLive()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var hudRoot = root.Q("hud-root");
            var overlay = root.Q("talent-tree-overlay");
            var lobby = root.Q("lobby");
            var menu = root.Q("menu");
            Assert.IsNotNull(overlay);
            Assert.IsNotNull(lobby);
            Assert.IsNotNull(menu);
            Assert.Greater(hudRoot.IndexOf(overlay), hudRoot.IndexOf(lobby),
                "Talent tree overlay must sit after #lobby so Codex/Draft talent preview renders above it.");
            Assert.Less(hudRoot.IndexOf(overlay), hudRoot.IndexOf(menu),
                "Talent tree overlay must sit before #menu so the F10 drawer remains above it in-match.");

            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Proto);

            panel.Open();
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(DisplayStyle.Flex, overlay.style.display.value);
            panel.Update(sim, hero);

            int whiteCount = 0, yellowCount = 0, redCount = 0;
            for (int i = 0; i < TalentCatalog.TotalCount; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing talent node #{i}");
                if (node.ClassListContains("tier-white")) whiteCount++;
                if (node.ClassListContains("tier-yellow")) yellowCount++;
                if (node.ClassListContains("tier-red")) redCount++;
            }
            Assert.AreEqual(TalentCatalog.WhiteCount, whiteCount);
            Assert.AreEqual(TalentCatalog.YellowCount, yellowCount);
            Assert.AreEqual(TalentCatalog.RedCount, redCount);

            // Initial state: no prerequisites — all 14 nodes start state-no-currency until currency is granted.
            for (int i = 0; i < 14; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-no-currency"), $"Node {i} should start state-no-currency.");

            // Grant 1 White currency -> 0..7 become available, 8..13 stay state-no-currency.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Белая: 1", root.Q<Label>("talent-curr-white-label").text);
            Assert.IsTrue(root.Q("talent-curr-white").ClassListContains("has-currency"));
            for (int i = 0; i < 8; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-available"), $"White node {i} should become state-available.");
            for (int i = 8; i < 14; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-no-currency"), $"Upper node {i} should remain state-no-currency.");

            // Unlock node 0 -> node 0 unlocked, remaining white nodes return to state-no-currency.
            Assert.IsTrue(sim.UnlockTalent(hero, 0));
            panel.Update(sim, hero);
            Assert.IsTrue(root.Q("talent-node-0").ClassListContains("state-unlocked"));
            Assert.AreEqual("✓", root.Q("talent-node-0").Q<Label>(className: "talent-node-badge").text);
            for (int i = 1; i < 14; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-no-currency"));

            // Grant 1 Yellow currency -> all 4 Yellow nodes become available directly.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Жёлтая: 1", root.Q<Label>("talent-curr-yellow-label").text);
            for (int i = 8; i <= 11; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-available"));

            // Unlock node 8 + grant 1 Red currency -> node 9 becomes state-excluded, both Red nodes become available.
            Assert.IsTrue(sim.UnlockTalent(hero, 8));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Красная: 1", root.Q<Label>("talent-curr-red-label").text);
            Assert.IsTrue(root.Q("talent-node-8").ClassListContains("state-unlocked"));
            Assert.IsTrue(root.Q("talent-node-9").ClassListContains("state-excluded"));
            Assert.IsTrue(root.Q("talent-node-12").ClassListContains("state-available"));
            Assert.IsTrue(root.Q("talent-node-13").ClassListContains("state-available"));

            // Unlock node 12 -> node 13 becomes state-excluded; counters show 1 / 8, 1 / 4, 1 / 2 and subtitle shows 3 / 14.
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            panel.Update(sim, hero);
            Assert.IsTrue(root.Q("talent-node-12").ClassListContains("state-unlocked"));
            Assert.IsTrue(root.Q("talent-node-13").ClassListContains("state-excluded"));
            Assert.AreEqual("1 / 8", root.Q<Label>("talent-count-white").text);
            Assert.AreEqual("1 / 4", root.Q<Label>("talent-count-yellow").text);
            Assert.AreEqual("1 / 2", root.Q<Label>("talent-count-red").text);
            StringAssert.Contains("3 / 14", root.Q<Label>("talent-hero-subtitle").text);

            // lobbyHidden closes the modal cleanly.
            panel.Update(sim, hero, lobbyHidden: true);
            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(DisplayStyle.None, overlay.style.display.value);
        }

        [Test]
        public void HeroPanel_TalentButtonHighlightsWhenUnlockableAndHidesInInspectOrMinimalHud()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new HeroPanel(root);
            var talentBtn = root.Q<Button>("talent-toggle-btn");
            var bottomRight = root.Q(className: "bottom-right");
            Assert.IsNotNull(talentBtn);
            Assert.IsNotNull(bottomRight);

            var sim = new Simulation();
            var own = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);

            // Initial state: visible, no currency, no highlight.
            panel.Update(sim, own, own);
            Assert.AreEqual(DisplayStyle.Flex, talentBtn.style.display.value);
            Assert.AreEqual("Таланты", talentBtn.text);
            Assert.IsFalse(talentBtn.ClassListContains("highlight"));

            // Red currency makes Red nodes immediately unlockable (no prerequisites) -> highlights button.
            Assert.IsTrue(sim.AddTalentCurrency(own, TalentTier.Red, 1));
            panel.Update(sim, own, own);
            Assert.IsTrue(TalentCatalog.HasAnyUnlockable(own));
            Assert.AreEqual("Таланты · 1", talentBtn.text);
            Assert.IsTrue(talentBtn.ClassListContains("highlight"));

            // Unlocking Red 12 excludes Red 13; another Red currency alone can no longer highlight.
            Assert.IsTrue(sim.UnlockTalent(own, 12));
            Assert.IsTrue(sim.AddTalentCurrency(own, TalentTier.Red, 1));
            panel.Update(sim, own, own);
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(own));
            Assert.AreEqual("Таланты · 1", talentBtn.text);
            Assert.IsFalse(talentBtn.ClassListContains("highlight"));

            // White currency makes White nodes unlockable -> highlights button again.
            Assert.IsTrue(sim.AddTalentCurrency(own, TalentTier.White, 1));
            panel.Update(sim, own, own);
            Assert.IsTrue(TalentCatalog.HasAnyUnlockable(own));
            Assert.AreEqual("Таланты · 2", talentBtn.text);
            Assert.IsTrue(talentBtn.ClassListContains("highlight"));

            // Read-only enemy inspect hides talent button.
            panel.Update(sim, own, enemy, suppressTooltip: false, inspecting: true, inspectedVisible: true);
            Assert.AreEqual(DisplayStyle.None, talentBtn.style.display.value);

            // Returning to own hero restores talent button and highlight.
            panel.Update(sim, own, own);
            Assert.AreEqual(DisplayStyle.Flex, talentBtn.style.display.value);
            Assert.IsTrue(talentBtn.ClassListContains("highlight"));

            // Minimal HUD (combo flight) hides bottom-right container holding talent button, then restores.
            Assert.IsTrue(sim.Apply(own, Order.Cast(9, new Vector2(400f, 0f))));
            Run(sim, 8.1);
            Assert.IsTrue(sim.HidesHud(own));
            panel.Update(sim, own, own);
            Assert.AreEqual(DisplayStyle.None, bottomRight.style.display.value);

            Run(sim, 31.0);
            Assert.IsFalse(sim.HidesHud(own));
            panel.Update(sim, own, own);
            Assert.AreEqual(DisplayStyle.Flex, bottomRight.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, talentBtn.style.display.value);
        }

        [Test]
        public void TalentTreePanel_VespaEmblemLayoutHasNonOverlappingNodesAndExclusionStates()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var vespa = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Vespa);

            panel.Open();
            panel.Update(sim, vespa);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Vespa emblem layout should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Vespa emblem layout should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Vespa));
            Assert.IsFalse(TalentVisual.UsesEmblemHitTest(Loadouts.Proto));
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Ricardo));
            Assert.IsTrue(TalentVisual.UsesCompactNodes(Loadouts.Ricardo));

            // Verify all 14 Vespa emblem marker pins sit cleanly inside stage bounds with zero overlap,
            // and direct shape hit-testing hits every object (including wing tips & stinger tips away from pins).
            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.VespaTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Vespa talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Vespa, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, pos), $"HitTest should resolve anchor of node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Vespa, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Node {i} overflows bottom edge.");
            }
            // Wing tips and stinger tips far from marker pins still hit their emblem objects; empty corner returns -1.
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.11f, 0.19f), stageW, stageH)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.27f, 0.11f), stageW, stageH)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.73f, 0.11f), stageW, stageH)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.89f, 0.19f), stageW, stageH)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.485f, 0.86f), stageW, stageH)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, TalentVisual.MapNodePosition(Loadouts.Vespa, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.515f, 0.86f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Vespa, stageRect, new UnityEngine.Vector2(8f, 8f)));
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Vespa talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Verify Vespa titles resolve to real talent names.
            Assert.AreEqual("Beesting", TalentVisual.TitleOf(tree[VespaTalents.Beesting], Loadouts.Vespa));
            Assert.AreEqual("Waspsting", TalentVisual.TitleOf(tree[VespaTalents.Waspsting], Loadouts.Vespa));
            Assert.AreEqual("Maximize speed", TalentVisual.TitleOf(tree[VespaTalents.MaximizeSpeed], Loadouts.Vespa));
            Assert.AreEqual("Cautious movement", TalentVisual.TitleOf(tree[VespaTalents.CautiousMovement], Loadouts.Vespa));
            Assert.AreEqual("Mang mastery", TalentVisual.TitleOf(tree[VespaTalents.MangMastery], Loadouts.Vespa));
            Assert.AreEqual("Shin mastery", TalentVisual.TitleOf(tree[VespaTalents.ShinMastery], Loadouts.Vespa));
            Assert.AreEqual("Higher speed movement", TalentVisual.TitleOf(tree[VespaTalents.HigherSpeedMovement], Loadouts.Vespa));
            Assert.AreEqual("Harpoon of reverberation", TalentVisual.TitleOf(tree[VespaTalents.HarpoonOfReverberation], Loadouts.Vespa));
            Assert.AreEqual("Relic", TalentVisual.TitleOf(tree[VespaTalents.Relic], Loadouts.Vespa));
            Assert.AreEqual("Protection of heart", TalentVisual.TitleOf(tree[VespaTalents.ProtectionOfHeart], Loadouts.Vespa));
            Assert.AreEqual("Perfect attunement", TalentVisual.TitleOf(tree[VespaTalents.PerfectAttunement], Loadouts.Vespa));
            Assert.AreEqual("Instinct", TalentVisual.TitleOf(tree[VespaTalents.Instinct], Loadouts.Vespa));
            Assert.AreEqual("Gungnir mastery", TalentVisual.TitleOf(tree[VespaTalents.GungnirMastery], Loadouts.Vespa));
            Assert.AreEqual("Apic Flashburst Blade Art - Hwando", TalentVisual.TitleOf(tree[VespaTalents.Hwando], Loadouts.Vespa));

            // Grant currencies and verify both yellows on the same wing remain unlockable while Red stays exclusive.
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));      // Left outer wing -> 9 stays available!
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.MaximizeSpeed)); // Right inner wing -> 11 stays available!
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.GungnirMastery)); // Left stinger -> excludes 13

            panel.Update(sim, vespa);
            foreach (int availYellowIdx in new[] { VespaTalents.Waspsting, VespaTalents.CautiousMovement })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Vespa sibling yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Vespa sibling yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q($"talent-node-{VespaTalents.Hwando}");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Node 13 should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.IsFalse(excludedRed.ClassListContains("state-locked"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_IkkiRatEmblemLayoutHasNonOverlappingNodesAndExclusionStates()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);

            panel.Open();
            panel.Update(sim, ikki);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Ikki rat emblem layout should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Ikki rat emblem layout should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Ikki));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.IkkiTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Ikki talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Ikki, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, pos), $"HitTest should resolve anchor of Ikki node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Ikki, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Ikki node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Ikki node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Ikki node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Ikki node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Ikki talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Extreme silhouette tips (tail tip, snout nose, both front arms, both hind legs, cupped ears, eye) hit cleanly; corner returns -1.
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.305f, 0.198f), stageW, stageH)));
            Assert.AreEqual(6, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.918f, 0.486f), stageW, stageH)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.818f, 0.706f), stageW, stageH)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.495f, 0.840f), stageW, stageH)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.495f, 0.788f), stageW, stageH)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.742f, 0.802f), stageW, stageH)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.622f, 0.184f), stageW, stageH)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.724f, 0.194f), stageW, stageH)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, TalentVisual.MapNodePosition(Loadouts.Ikki, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.778f, 0.432f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Ikki, stageRect, new UnityEngine.Vector2(8f, 8f)));

            // Verify Ikki yellow non-exclusion and Red ear mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(ikki, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(ikki, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.PhantomStrike));
            Assert.IsTrue(sim.UnlockTalent(ikki, IkkiTalents.EternalShura));
            panel.Update(sim, ikki);

            foreach (int availYellowIdx in new[] { IkkiTalents.BladeParry, IkkiTalents.ShuraMastery, IkkiTalents.BookMastery })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Ikki yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Ikki yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q($"talent-node-{IkkiTalents.CursedShura}");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Ikki CursedShura ear should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_LiShuwenYinYangEmblemLayoutHasNonOverlappingNodesAndExclusionStates()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var li = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.LiShuwen);

            panel.Open();
            panel.Update(sim, li);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Li Shuwen Yin-Yang emblem should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Li Shuwen Yin-Yang emblem should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.LiShuwen));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.LiShuwenTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Li Shuwen talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.LiShuwen, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, pos), $"HitTest should resolve anchor of Li Shuwen node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.LiShuwen, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Li Shuwen node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Li Shuwen node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Li Shuwen node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Li Shuwen node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Li Shuwen talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Verify 180-degree rotational symmetry of the Taijitu layout pairs.
            int[,] rotPairs = { { 0, 7 }, { 1, 6 }, { 2, 5 }, { 3, 4 }, { 8, 11 }, { 9, 10 }, { 12, 13 } };
            for (int r = 0; r < rotPairs.GetLength(0); r++)
            {
                var a = tree[rotPairs[r, 0]];
                var b = tree[rotPairs[r, 1]];
                Assert.AreEqual(1f, a.LayoutX + b.LayoutX, 1e-3f, $"Taijitu pair {a.Index}/{b.Index} should be 180-deg symmetric in X.");
                Assert.AreEqual(1f, a.LayoutY + b.LayoutY, 1e-3f, $"Taijitu pair {a.Index}/{b.Index} should be 180-deg symmetric in Y.");
            }

            // Direct shape hit-testing away from pins: magatama crowns/tails, swirling S-curve waves, twin eyes, and outside corners.
            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.44f, 0.14f), stageW, stageH)));
            Assert.AreEqual(1, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.14f, 0.46f), stageW, stageH)));
            Assert.AreEqual(2, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.14f, 0.54f), stageW, stageH)));
            Assert.AreEqual(3, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.30f, 0.84f), stageW, stageH)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.70f, 0.16f), stageW, stageH)));
            Assert.AreEqual(5, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.86f, 0.46f), stageW, stageH)));
            Assert.AreEqual(6, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.86f, 0.54f), stageW, stageH)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.56f, 0.86f), stageW, stageH)));
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.65f, 0.24f), stageW, stageH)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.65f, 0.34f), stageW, stageH)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.35f, 0.66f), stageW, stageH)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.35f, 0.76f), stageW, stageH)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.54f, 0.2875f), stageW, stageH)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, TalentVisual.MapNodePosition(Loadouts.LiShuwen, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.46f, 0.7125f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.LiShuwen, stageRect, new UnityEngine.Vector2(8f, 8f)));

            // Verify Yellow non-exclusion and Red eye mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.FlurryOfStrikes));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            panel.Update(sim, li);

            foreach (int availYellowIdx in new[] { LiShuwenTalents.TwinBarge, LiShuwenTalents.PhantomAssault, LiShuwenTalents.GhostLunge })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Li Shuwen yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Li Shuwen yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q($"talent-node-{LiShuwenTalents.GrandmasterFlow}");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Li Shuwen GrandmasterFlow eye should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_ZenitsuTwinBoltsEmblemLayoutHasNonOverlappingNodesAndExclusionStates()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);

            panel.Open();
            panel.Update(sim, zen);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Zenitsu twin bolts emblem should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Zenitsu twin bolts emblem should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Zenitsu));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.ZenitsuTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Zenitsu talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Zenitsu, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, pos), $"HitTest should resolve anchor of Zenitsu node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Zenitsu, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Zenitsu node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Zenitsu node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Zenitsu node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Zenitsu node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Zenitsu talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Mirror symmetry around x = 0.5 across both thunderbolts.
            int[,] mirrorPairs = { { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, { 8, 11 }, { 9, 10 }, { 12, 13 } };
            for (int r = 0; r < mirrorPairs.GetLength(0); r++)
            {
                var l = tree[mirrorPairs[r, 0]];
                var ri = tree[mirrorPairs[r, 1]];
                Assert.AreEqual(1f, l.LayoutX + ri.LayoutX, 1e-4f, $"Bolt pair {l.Index}/{ri.Index} should mirror X.");
                Assert.AreEqual(l.LayoutY, ri.LayoutY, 1e-4f, $"Bolt pair {l.Index}/{ri.Index} should share Y.");
            }

            // Direct shape hit-testing away from pins: crown tips, outer/inner Z-peaks, piercing strike tips, and empty center/corner.
            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.18f, 0.10f), stageW, stageH)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.82f, 0.10f), stageW, stageH)));
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.18f, 0.47f), stageW, stageH)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.40f, 0.53f), stageW, stageH)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.60f, 0.53f), stageW, stageH)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Yellow, 1, null, 0.82f, 0.47f), stageW, stageH)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.40f, 0.85f), stageW, stageH)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.60f, 0.85f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, TalentVisual.MapNodePosition(Loadouts.Zenitsu, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.50f, 0.55f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Zenitsu, stageRect, new UnityEngine.Vector2(8f, 8f)));

            // Verify Yellow non-exclusion and Red spearhead mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(zen, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(zen, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.LightningForm));
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.ThunderRetaliation));
            panel.Update(sim, zen);

            foreach (int availYellowIdx in new[] { ZenitsuTalents.OverchargedMarks, ZenitsuTalents.ThunderBreathing, ZenitsuTalents.RicochetFlash })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Zenitsu yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Zenitsu yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q($"talent-node-{ZenitsuTalents.EndlessThunder}");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Zenitsu EndlessThunder tip should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_LeiHengSwordLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var lh = sim.Spawn(0, Vector2.Zero, 2200f, 315f, Loadouts.LeiHeng);

            panel.Open();
            panel.Update(sim, lh);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"));
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"));
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.LeiHeng));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.LeiHengTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Lei Heng talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode);
                var pos = TalentVisual.MapNodePosition(Loadouts.LeiHeng, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.LeiHeng, stageRect, pos), $"HitTest should resolve anchor of Lei Heng node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.LeiHeng, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Lei Heng node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Lei Heng node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Lei Heng node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Lei Heng node {i} overflows bottom edge.");
            }
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.LeiHeng, stageRect, new UnityEngine.Vector2(8f, 8f)));
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Lei Heng talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }
        }

        [Test]
        public void TalentTreePanel_MetalBatEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);

            panel.Open();
            panel.Update(sim, mb);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"));
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"));
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.MetalBat));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.MetalBatTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Metal Bat talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode);
                var pos = TalentVisual.MapNodePosition(Loadouts.MetalBat, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.MetalBat, stageRect, pos), $"HitTest should resolve anchor of Metal Bat node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.MetalBat, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Metal Bat node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Metal Bat node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Metal Bat node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Metal Bat node {i} overflows bottom edge.");
            }
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.MetalBat, stageRect, new UnityEngine.Vector2(8f, 8f)));
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Metal Bat talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }
        }

        [TestCase(778f, 450f)]
        [TestCase(1100f, 780f)]
        public void TalentVisual_ValencinaSwordsPutEveryNodeOnItsOwnPartInsideTheStage(float stageW, float stageH)
        {
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Valencina));
            Assert.IsTrue(TalentVisual.UsesCompactNodes(Loadouts.Valencina));
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.ValencinaTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var pos = TalentVisual.MapNodePosition(Loadouts.Valencina, tree[i], stageW, stageH);
                Assert.AreEqual(tree[i].Index, TalentVisual.HitTestCustomStage(Loadouts.Valencina, stageRect, pos), $"Valencina node #{tree[i].Index} is off its part.");
                float size = TalentVisual.NodeSize(Loadouts.Valencina, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.IsTrue(rects[i].xMin >= 0f && rects[i].yMin >= 0f && rects[i].xMax <= stageW && rects[i].yMax <= stageH, $"Valencina node #{i} leaves the stage.");
                for (int b = 0; b < i; b++) Assert.IsFalse(rects[i].Overlaps(rects[b]), $"Valencina nodes {b} and {i} overlap.");
            }
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Valencina, stageRect, new UnityEngine.Vector2(4f, stageH * 0.5f)));
        }

        [Test]
        public void TalentVisual_ValencinaDescriptions_UseStructuredRussianCopyAndMatchingAbilityChips()
        {
            var tree = TalentCatalog.ValencinaTree;
            for (int i = 0; i < tree.Length; i++)
            {
                string title = TalentVisual.TitleOf(tree[i], Loadouts.Valencina);
                string desc = TalentVisual.DescriptionOf(tree[i], Loadouts.Valencina);
                Assert.IsFalse(string.IsNullOrWhiteSpace(title), $"Missing title for Valencina talent #{i}");
                Assert.IsTrue(DescriptionBlocks.IsStructured(desc), $"Valencina talent #{i} must use DescriptionBlocks.");
                Assert.IsFalse(desc.Contains("Poise"), $"Valencina talent #{i} must not use English 'Poise'.");
                Assert.IsFalse(desc.Contains("Burn"), $"Valencina talent #{i} must not use English 'Burn'.");
                Assert.IsFalse(desc.Contains("Tremor Burst"), $"Valencina talent #{i} must not use English 'Tremor Burst'.");
                Assert.IsFalse(desc.Contains("отброс"), $"Valencina talent #{i} must not use 'отброс'.");
            }

            string noBowDesc = TalentVisual.DescriptionOf(tree[ValencinaTalents.NoBow], Loadouts.Valencina);
            StringAssert.Contains("Hud/valencina_d", noBowDesc);
            StringAssert.Contains("Hud/valencina_r", noBowDesc);

            string deepCutDesc = TalentVisual.DescriptionOf(tree[ValencinaTalents.DeepCut], Loadouts.Valencina);
            StringAssert.Contains("Hud/valencina_d", deepCutDesc);
            StringAssert.Contains("Hud/valencina_r", deepCutDesc);

            // Unlocking every Valencina talent renders the callout cards that concern D (the resource ones live on the buff icons).
            var sim = new Simulation();
            var val = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            val.TalentMask = (ushort)((1 << TalentCatalog.TotalCount) - 1);
            var d = ValencinaD.Of(val);
            string dDesc = AbilityVisual.For(d, val).GetDescription(d, val);
            foreach (string heading in new[] { "БЕЗ ПОКЛОНА", "ГЛУБОКИЙ НАДРЕЗ", "LA SPADA DI PALERMO", "КОНТРАПУНКТ" })
                StringAssert.Contains(heading, dDesc);
        }

        [Test]
        public void TalentTreePanel_BillyRevolverEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1800f, 315f, Loadouts.Billy);

            panel.Open();
            panel.Update(sim, billy);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"));
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"));
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Billy));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.BillyTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Billy talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode);
                var pos = TalentVisual.MapNodePosition(Loadouts.Billy, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, pos), $"HitTest should resolve anchor of Billy node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Billy, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Billy node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Billy node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Billy node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Billy node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Billy talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Direct shape hit-testing away from gem pins: cartridge tips, flared base rims, chamber rims, and empty center/corner.
            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.600f, 0.175f), stageW, stageH)));
            Assert.AreEqual(3, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.912f, 0.450f), stageW, stageH)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.600f, 0.565f), stageW, stageH)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.912f, 0.842f), stageW, stageH)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.275f, 0.190f), stageW, stageH)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.Red, 1, null, 0.275f, 0.810f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, TalentVisual.MapNodePosition(Loadouts.Billy, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.275f, 0.500f), stageW, stageH)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Billy, stageRect, new UnityEngine.Vector2(8f, 8f)));

            // Verify Yellow non-exclusion and Red chamber mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, 8));
            Assert.IsTrue(sim.UnlockTalent(billy, 12));
            panel.Update(sim, billy);

            foreach (int availYellowIdx in new[] { 9, 10, 11 })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Billy yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Billy yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q("talent-node-13");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Billy bottom Red chamber should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);

            // Verify Billy White 1-8 and Yellow 1-4 titles and descriptions resolve to real Russian talent copy.
            Assert.AreEqual("Удлинённый ствол", TalentVisual.TitleOf(tree[BillyTalents.LongBarrel], Loadouts.Billy));
            Assert.AreEqual("Тяжёлая пуля", TalentVisual.TitleOf(tree[BillyTalents.HollowPoint], Loadouts.Billy));
            Assert.AreEqual("Ловкие руки", TalentVisual.TitleOf(tree[BillyTalents.QuickHands], Loadouts.Billy));
            Assert.AreEqual("Орлиный глаз", TalentVisual.TitleOf(tree[BillyTalents.EagleEye], Loadouts.Billy));
            Assert.AreEqual("Роковой полдень", TalentVisual.TitleOf(tree[BillyTalents.Deadeye], Loadouts.Billy));
            Assert.AreEqual("Защитный отскок", TalentVisual.TitleOf(tree[BillyTalents.SlipGuard], Loadouts.Billy));
            Assert.AreEqual("Счастливая монета", TalentVisual.TitleOf(tree[BillyTalents.LuckyCoin], Loadouts.Billy));
            Assert.AreEqual("Затяжной прицел", TalentVisual.TitleOf(tree[BillyTalents.SteadyAim], Loadouts.Billy));
            Assert.AreEqual("Заначка", TalentVisual.TitleOf(tree[BillyTalents.Stash], Loadouts.Billy));
            Assert.AreEqual("Искусство побега", TalentVisual.TitleOf(tree[BillyTalents.EscapeArt], Loadouts.Billy));
            Assert.AreEqual("Громовержец", TalentVisual.TitleOf(tree[BillyTalents.Thunderer], Loadouts.Billy));
            Assert.AreEqual("Разыскивается", TalentVisual.TitleOf(tree[BillyTalents.Wanted], Loadouts.Billy));
            Assert.AreEqual("Глазами стрелка", TalentVisual.TitleOf(tree[BillyTalents.FirstPerson], Loadouts.Billy));
            Assert.AreEqual("Быстрая рука", TalentVisual.TitleOf(tree[BillyTalents.Quickdraw], Loadouts.Billy));
            foreach (int idx in new[]
            {
                BillyTalents.LongBarrel, BillyTalents.HollowPoint, BillyTalents.QuickHands,
                BillyTalents.EagleEye, BillyTalents.Deadeye, BillyTalents.SlipGuard,
                BillyTalents.LuckyCoin, BillyTalents.SteadyAim,
                BillyTalents.Stash, BillyTalents.EscapeArt, BillyTalents.Thunderer, BillyTalents.Wanted,
                BillyTalents.FirstPerson, BillyTalents.Quickdraw,
            })
                StringAssert.DoesNotContain("Заготовка", TalentVisual.DescriptionOf(tree[idx], Loadouts.Billy));
        }

        [Test]
        public void TalentTreePanel_HeiMaskEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var hei = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Hei);

            panel.Open();
            panel.Update(sim, hei);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Hei mask layout should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Hei mask layout should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Hei));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.HeiTree;
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Hei talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Hei, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, pos), $"HitTest should resolve anchor of Hei node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Hei, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Hei node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Hei node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Hei node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Hei node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Hei talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Mirror symmetry around x = 0.5 across all 7 porcelain/eye pairs.
            int[,] mirrorPairs = { { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, { 8, 10 }, { 9, 11 }, { 12, 13 } };
            for (int r = 0; r < mirrorPairs.GetLength(0); r++)
            {
                var l = tree[mirrorPairs[r, 0]];
                var ri = tree[mirrorPairs[r, 1]];
                Assert.AreEqual(1f, l.LayoutX + ri.LayoutX, 1e-4f, $"Hei mask pair {l.Index}/{ri.Index} should mirror X.");
                Assert.AreEqual(l.LayoutY, ri.LayoutY, 1e-4f, $"Hei mask pair {l.Index}/{ri.Index} should share Y.");
            }

            // Direct shape hit-testing away from gem pins: temples, cheeks, jawlines, chin, cobalt bolt stem/Z-peak/fang, eyes, and empty stage corners.
            static UnityEngine.Vector2 MaskPos(float dx, float dy) =>
                TalentVisual.MapNodePosition(Loadouts.Hei, new TalentNodeDef(0, "", TalentTier.White, 1, null, 0.500f + dx * 0.890f, 0.055f + dy * 0.890f), stageW, stageH);

            Assert.AreEqual(HeiTalents.ExtraWireCharge, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.34f, 0.28f)));
            Assert.AreEqual(HeiTalents.ShadowStep, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.34f, 0.28f)));
            Assert.AreEqual(HeiTalents.ContractorAgility, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.32f, 0.49f)));
            Assert.AreEqual(HeiTalents.ConductiveOverload, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.32f, 0.49f)));
            Assert.AreEqual(HeiTalents.BulletproofCoat, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.26f, 0.72f)));
            Assert.AreEqual(HeiTalents.SteelThreadMastery, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.26f, 0.72f)));
            Assert.AreEqual(HeiTalents.HighVoltageWire, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.04f, 0.94f)));
            Assert.AreEqual(HeiTalents.NightEyes, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.04f, 0.94f)));
            Assert.AreEqual(HeiTalents.ShadowDouble, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.105f, 0.08f)));
            Assert.AreEqual(HeiTalents.ShadowDouble, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.26f, 0.23f)));
            Assert.AreEqual(HeiTalents.FakeDeath, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.22f, 0.50f)));
            Assert.AreEqual(HeiTalents.AirVolley, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.105f, 0.08f)));
            Assert.AreEqual(HeiTalents.DaggerNetwork, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.14f, 0.56f)));
            Assert.AreEqual(HeiTalents.ContractorJudgment, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(-0.31f, 0.37f)));
            Assert.AreEqual(HeiTalents.SkyReaper, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, MaskPos(0.31f, 0.37f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, new UnityEngine.Vector2(8f, 8f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Hei, stageRect, new UnityEngine.Vector2(stageW - 8f, stageH - 8f)));

            // Verify Yellow non-exclusion and Red eye mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(hei, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ShadowDouble));
            Assert.IsTrue(sim.UnlockTalent(hei, HeiTalents.ContractorJudgment));
            panel.Update(sim, hei);

            foreach (int availYellowIdx in new[] { HeiTalents.FakeDeath, HeiTalents.AirVolley, HeiTalents.DaggerNetwork })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Hei yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Hei yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q($"talent-node-{HeiTalents.SkyReaper}");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Hei right Red eye should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);

            // Verify all 14 Hei titles and descriptions resolve cleanly.
            for (int i = 0; i < tree.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(TalentVisual.TitleOf(tree[i], Loadouts.Hei)), $"Hei talent {i} missing title.");
                StringAssert.DoesNotContain("Заготовка", TalentVisual.DescriptionOf(tree[i], Loadouts.Hei));
            }
        }

        [Test]
        public void TalentTreePanel_BrunoStandEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var bruno = sim.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Bruno);

            panel.Open();
            panel.Update(sim, bruno);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Bruno Stand emblem should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Bruno Stand emblem should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Bruno));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.BrunoTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Bruno));
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Bruno talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Bruno, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, pos), $"HitTest should resolve anchor of Bruno node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Bruno, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Bruno node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Bruno node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Bruno node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Bruno node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Bruno talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Mirror symmetry around x = 0.5 across all 7 Sticky Fingers bust pairs.
            int[,] mirrorPairs = { { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, { 8, 10 }, { 9, 11 }, { 12, 13 } };
            for (int r = 0; r < mirrorPairs.GetLength(0); r++)
            {
                var l = tree[mirrorPairs[r, 0]];
                var ri = tree[mirrorPairs[r, 1]];
                Assert.AreEqual(1f, l.LayoutX + ri.LayoutX, 1e-4f, $"Bruno bust pair {l.Index}/{ri.Index} should mirror X.");
                Assert.AreEqual(l.LayoutY, ri.LayoutY, 1e-4f, $"Bruno bust pair {l.Index}/{ri.Index} should share Y.");
            }

            // Verify custom textured backdrop builds cleanly inside stage bounds for Bruno and stays off for DefaultTree.
            Assert.IsTrue(TalentVisual.TryBuildCustomBackdrop(Loadouts.Bruno, stageRect, 0, TalentCatalog.ValidMask, -1, -1, out var brunoTex, out var brunoBounds));
            Assert.IsNotNull(brunoTex);
            Assert.Greater(brunoBounds.width, 100f);
            Assert.Greater(brunoBounds.height, 100f);
            Assert.IsFalse(TalentVisual.TryBuildCustomBackdrop(Loadouts.Proto, stageRect, 0, TalentCatalog.ValidMask, -1, -1, out _, out _));

            // Direct pixel shape hit-testing away from gem pins: fists, biceps, pauldrons, visor halves, helmet domes, chest/abs/belt, and empty corners.
            static UnityEngine.Vector2 StandPos(float nx, float ny) =>
                TalentVisual.MapNodePosition(Loadouts.Bruno, new TalentNodeDef(0, "", TalentTier.White, 1, null, nx, ny), stageW, stageH);

            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.435f, 0.130f)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.565f, 0.130f)));
            Assert.AreEqual(1, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.390f, 0.510f)));
            Assert.AreEqual(5, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.610f, 0.510f)));
            Assert.AreEqual(2, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.400f, 0.720f)));
            Assert.AreEqual(6, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.600f, 0.720f)));
            Assert.AreEqual(3, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.390f, 0.910f)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.610f, 0.910f)));
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.435f, 0.245f)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.565f, 0.245f)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.268f, 0.520f)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.732f, 0.520f)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.125f, 0.490f)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.265f, 0.650f)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.875f, 0.490f)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, StandPos(0.735f, 0.650f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, new UnityEngine.Vector2(8f, 8f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Bruno, stageRect, new UnityEngine.Vector2(stageW - 8f, stageH - 8f)));

            // Verify Yellow non-exclusion and Red arm mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(bruno, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(bruno, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(bruno, 8));
            Assert.IsTrue(sim.UnlockTalent(bruno, 12));
            panel.Update(sim, bruno);

            foreach (int availYellowIdx in new[] { 9, 10, 11 })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Bruno yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Bruno yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q("talent-node-13");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Bruno right Red arm should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_RohanMangaEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var rohan = sim.Spawn(0, Vector2.Zero, 2000f, 325f, Loadouts.Rohan);

            panel.Open();
            panel.Update(sim, rohan);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Rohan manga emblem should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Rohan manga emblem should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Rohan));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.RohanTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Rohan));
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Rohan talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Rohan, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, pos), $"HitTest should resolve anchor of Rohan node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Rohan, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Rohan node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Rohan node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Rohan node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Rohan node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Rohan talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Verify custom textured manga backdrop builds cleanly and swaps Row 4 ending when Pig (12) vs Rooster (13) is unlocked.
            Assert.IsTrue(TalentVisual.TryBuildCustomBackdrop(Loadouts.Rohan, stageRect, (ushort)(1 << 4), 0, -1, -1, out var rohanTex, out var rohanBounds));
            Assert.IsNotNull(rohanTex);
            Assert.Greater(rohanBounds.width, 100f);
            Assert.Greater(rohanBounds.height, 100f);
            int sampleX = Mathf.RoundToInt(0.1193f * (rohanTex.width - 1));
            int sampleY = Mathf.RoundToInt((1f - 0.8397f) * (rohanTex.height - 1));
            Color32 neutralW4 = rohanTex.GetPixel(sampleX, sampleY);
            Assert.IsTrue(TalentVisual.TryBuildCustomBackdrop(Loadouts.Rohan, stageRect, (ushort)((1 << 4) | (1 << 12)), 0, -1, -1, out rohanTex, out _));
            Color32 pigW4 = rohanTex.GetPixel(sampleX, sampleY);
            Assert.IsTrue(TalentVisual.TryBuildCustomBackdrop(Loadouts.Rohan, stageRect, (ushort)((1 << 4) | (1 << 13)), 0, -1, -1, out rohanTex, out _));
            Color32 roosterW4 = rohanTex.GetPixel(sampleX, sampleY);
            Assert.IsTrue(neutralW4.r != pigW4.r || neutralW4.g != pigW4.g || neutralW4.b != pigW4.b, "Row 4 finale should change when Pig Red talent is unlocked.");
            Assert.IsTrue(pigW4.r != roosterW4.r || pigW4.g != roosterW4.g || pigW4.b != roosterW4.b, "Row 4 finale should differ between Pig Victory and Rooster Roast endings.");

            // Direct pixel shape hit-testing away from gem pins: all 13 manga frames (incl. Pig 12 & Rooster 13) + separate Fountain Pen 11 + empty corners.
            static UnityEngine.Vector2 MangaPos(float nx, float ny) =>
                TalentVisual.MapNodePosition(Loadouts.Rohan, new TalentNodeDef(0, "", TalentTier.White, 1, null, nx, ny), stageW, stageH);

            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.1312f, 0.1559f)));
            Assert.AreEqual(1, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.5185f, 0.1559f)));
            Assert.AreEqual(2, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.2723f, 0.6426f)));
            Assert.AreEqual(3, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.4010f, 0.6426f)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.1193f, 0.8397f)));
            Assert.AreEqual(5, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.2528f, 0.8397f)));
            Assert.AreEqual(6, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.3802f, 0.8397f)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.5336f, 0.6426f)));
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.3239f, 0.1559f)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.1283f, 0.6426f)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.5232f, 0.8397f)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.9280f, 0.2735f)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.7595f, 0.6765f)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.1870f, 0.3971f)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, MangaPos(0.4645f, 0.3971f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, new UnityEngine.Vector2(8f, 8f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Rohan, stageRect, new UnityEngine.Vector2(stageW - 8f, stageH - 8f)));

            // Verify Yellow non-exclusion (all 4 including Fountain Pen learnable) and Red Pig/Rooster mutual exclusion.
            Assert.IsTrue(sim.AddTalentCurrency(rohan, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(rohan, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(rohan, 11)); // Fountain Pen
            Assert.IsFalse(sim.UnlockTalent(rohan, 12), "Beneficial Art must stay locked when Rohan has no allied hero.");
            sim.Spawn(0, new System.Numerics.Vector2(300f, 0f), 2000f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim.UnlockTalent(rohan, 12)); // Classic Pig
            panel.Update(sim, rohan);

            foreach (int availYellowIdx in new[] { 8, 9, 10 })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Rohan yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Rohan yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q("talent-node-13");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Rohan Rooster Red frame should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_KiraStandEmblemLayoutHasNonOverlappingNodesAndHitTesting()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var panel = new TalentTreePanel(root, null);
            var sim = new Simulation();
            var kira = sim.Spawn(0, Vector2.Zero, 2000f, 330f, Loadouts.Kira);

            panel.Open();
            panel.Update(sim, kira);

            var nodesLayer = root.Q("talent-nodes-layer");
            Assert.IsNotNull(nodesLayer);
            Assert.IsTrue(nodesLayer.ClassListContains("compact-nodes"), "Kira Stand emblem should enable compact node styling.");
            Assert.IsTrue(nodesLayer.ClassListContains("emblem-pins"), "Kira Stand emblem should render minimal marker pins with direct shape hit-testing.");
            Assert.IsTrue(TalentVisual.UsesEmblemHitTest(Loadouts.Kira));

            const float stageW = 778f, stageH = 450f;
            var stageRect = new Rect(0f, 0f, stageW, stageH);
            var tree = TalentCatalog.KiraTree;
            Assert.AreSame(tree, TalentCatalog.TreeForHero(Loadouts.Kira));
            var rects = new Rect[tree.Length];
            for (int i = 0; i < tree.Length; i++)
            {
                var node = root.Q($"talent-node-{i}");
                Assert.IsNotNull(node, $"Missing Kira talent node #{i}");
                Assert.AreEqual(PickingMode.Ignore, node.pickingMode, $"Emblem marker pin {i} should pass pointer events to stage hit-test.");
                var pos = TalentVisual.MapNodePosition(Loadouts.Kira, tree[i], stageW, stageH);
                Assert.AreEqual(i, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, pos), $"HitTest should resolve anchor of Kira node #{i}.");
                float size = TalentVisual.NodeSize(Loadouts.Kira, tree[i].Tier, stageW, stageH);
                rects[i] = new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size);
                Assert.GreaterOrEqual(rects[i].xMin, 0f, $"Kira node {i} overflows left edge.");
                Assert.LessOrEqual(rects[i].xMax, stageW, $"Kira node {i} overflows right edge.");
                Assert.GreaterOrEqual(rects[i].yMin, 0f, $"Kira node {i} overflows top edge.");
                Assert.LessOrEqual(rects[i].yMax, stageH, $"Kira node {i} overflows bottom edge.");
            }
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"Kira talent nodes {a} and {b} overlap ({rects[a]} vs {rects[b]}).");
            }

            // Mirror symmetry around x = 0.5 across all 7 Killer Queen bust pairs.
            int[,] mirrorPairs = { { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }, { 8, 10 }, { 9, 11 }, { 12, 13 } };
            for (int r = 0; r < mirrorPairs.GetLength(0); r++)
            {
                var l = tree[mirrorPairs[r, 0]];
                var ri = tree[mirrorPairs[r, 1]];
                Assert.AreEqual(1f, l.LayoutX + ri.LayoutX, 1e-4f, $"Kira bust pair {l.Index}/{ri.Index} should mirror X.");
                Assert.AreEqual(l.LayoutY, ri.LayoutY, 1e-4f, $"Kira bust pair {l.Index}/{ri.Index} should share Y.");
            }

            // Verify custom textured backdrop builds cleanly inside stage bounds for Kira.
            Assert.IsTrue(TalentVisual.TryBuildCustomBackdrop(Loadouts.Kira, stageRect, 0, TalentCatalog.ValidMask, -1, -1, out var kiraTex, out var kiraBounds));
            Assert.IsNotNull(kiraTex);
            Assert.Greater(kiraBounds.width, 100f);
            Assert.Greater(kiraBounds.height, 100f);

            // Direct pixel shape hit-testing away from gem pins: cat ears, chest/abs/belt, feline eyes, skull shoulders, detonator arms, and empty corners.
            static UnityEngine.Vector2 StandPos(float nx, float ny) =>
                TalentVisual.MapNodePosition(Loadouts.Kira, new TalentNodeDef(0, "", TalentTier.White, 1, null, nx, ny), stageW, stageH);

            Assert.AreEqual(0, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.432f, 0.115f)));
            Assert.AreEqual(4, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.568f, 0.115f)));
            Assert.AreEqual(1, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.388f, 0.505f)));
            Assert.AreEqual(5, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.612f, 0.505f)));
            Assert.AreEqual(2, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.415f, 0.720f)));
            Assert.AreEqual(6, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.585f, 0.720f)));
            Assert.AreEqual(3, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.375f, 0.880f)));
            Assert.AreEqual(7, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.625f, 0.880f)));
            Assert.AreEqual(8, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.464f, 0.252f)));
            Assert.AreEqual(10, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.536f, 0.252f)));
            Assert.AreEqual(9, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.275f, 0.445f)));
            Assert.AreEqual(11, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.725f, 0.445f)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.115f, 0.475f)));
            Assert.AreEqual(12, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.240f, 0.620f)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.885f, 0.475f)));
            Assert.AreEqual(13, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, StandPos(0.760f, 0.620f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, new UnityEngine.Vector2(8f, 8f)));
            Assert.AreEqual(-1, TalentVisual.HitTestCustomStage(Loadouts.Kira, stageRect, new UnityEngine.Vector2(stageW - 8f, stageH - 8f)));

            // Verify Yellow non-exclusion and Red arm mutual exclusion in UI classes.
            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Yellow, 4));
            Assert.IsTrue(sim.AddTalentCurrency(kira, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(kira, 8));
            Assert.IsTrue(sim.UnlockTalent(kira, 12));
            panel.Update(sim, kira);

            foreach (int availYellowIdx in new[] { 9, 10, 11 })
            {
                var el = root.Q($"talent-node-{availYellowIdx}");
                Assert.IsFalse(el.ClassListContains("state-excluded"), $"Kira yellow {availYellowIdx} must NOT be excluded.");
                Assert.IsTrue(el.ClassListContains("state-available"), $"Kira yellow {availYellowIdx} should remain state-available.");
            }
            var excludedRed = root.Q("talent-node-13");
            Assert.IsTrue(excludedRed.ClassListContains("state-excluded"), "Kira right Red arm should show state-excluded.");
            Assert.IsFalse(excludedRed.ClassListContains("state-available"));
            Assert.AreEqual("✕", excludedRed.Q<Label>(className: "talent-node-badge").text);
        }

        [Test]
        public void TalentTreePanel_StaysHeroAgnostic()
        {
            string viewDir = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View"));
            string code = CodeComments.Replace(File.ReadAllText(Path.Combine(viewDir, "TalentTreePanel.cs")), string.Empty);
            Assert.IsFalse(code.Contains("Ikki"), "TalentTreePanel.cs must stay hero-agnostic (no Ikki references).");
            Assert.IsFalse(code.Contains("Zenitsu"), "TalentTreePanel.cs must stay hero-agnostic (no Zenitsu references).");
            Assert.IsFalse(code.Contains("Vespa"), "TalentTreePanel.cs must stay hero-agnostic (no Vespa references).");
            Assert.IsFalse(code.Contains("LiShuwen"), "TalentTreePanel.cs must stay hero-agnostic (no LiShuwen references).");
            Assert.IsFalse(code.Contains("LeiHeng"), "TalentTreePanel.cs must stay hero-agnostic (no LeiHeng references).");
            Assert.IsFalse(code.Contains("MetalBat"), "TalentTreePanel.cs must stay hero-agnostic (no MetalBat references).");
            Assert.IsFalse(code.Contains("Billy"), "TalentTreePanel.cs must stay hero-agnostic (no Billy references).");
            Assert.IsFalse(Regex.IsMatch(code, @"\bHei\b") || code.Contains("HeiTalents"), "TalentTreePanel.cs must stay hero-agnostic (no Hei references).");
            Assert.IsFalse(code.Contains("Bruno"), "TalentTreePanel.cs must stay hero-agnostic (no Bruno references).");
            Assert.IsFalse(code.Contains("Rohan"), "TalentTreePanel.cs must stay hero-agnostic (no Rohan references).");
            Assert.IsFalse(code.Contains("Kira"), "TalentTreePanel.cs must stay hero-agnostic (no Kira references).");
        }
    }
}
