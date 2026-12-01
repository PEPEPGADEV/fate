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
            Assert.IsNotNull(overlay);
            Assert.IsNotNull(lobby);
            Assert.Less(hudRoot.IndexOf(overlay), hudRoot.IndexOf(lobby),
                "Talent tree overlay must sit before #lobby so #menu (F10 drawer) remains above it.");

            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);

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

            // Initial state: 0..7 white nodes reachable without currency; 8..13 locked.
            for (int i = 0; i < 8; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-no-currency"), $"White node {i} should start state-no-currency.");
            for (int i = 8; i < 14; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-locked"), $"Upper node {i} should start state-locked.");

            // Grant 1 White currency -> 0..7 become available.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.White, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Белая: 1", root.Q<Label>("talent-curr-white-label").text);
            Assert.IsTrue(root.Q("talent-curr-white").ClassListContains("has-currency"));
            for (int i = 0; i < 8; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-available"), $"White node {i} should become state-available.");

            // Unlock node 0 -> node 0 unlocked, node 8 prereq met (state-no-currency), 9..13 stay locked.
            Assert.IsTrue(sim.UnlockTalent(hero, 0));
            panel.Update(sim, hero);
            Assert.IsTrue(root.Q("talent-node-0").ClassListContains("state-unlocked"));
            Assert.AreEqual("✓", root.Q("talent-node-0").Q<Label>(className: "talent-node-badge").text);
            for (int i = 1; i < 8; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-no-currency"));
            Assert.IsTrue(root.Q("talent-node-8").ClassListContains("state-no-currency"));
            for (int i = 9; i < 14; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-locked"));

            // Grant 1 Yellow currency -> node 8 becomes available, 9..11 stay locked.
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Yellow, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Жёлтая: 1", root.Q<Label>("talent-curr-yellow-label").text);
            Assert.IsTrue(root.Q("talent-node-8").ClassListContains("state-available"));
            for (int i = 9; i <= 11; i++)
                Assert.IsTrue(root.Q($"talent-node-{i}").ClassListContains("state-locked"));

            // Unlock node 8 + grant 1 Red currency -> node 12 becomes available, node 13 stays locked.
            Assert.IsTrue(sim.UnlockTalent(hero, 8));
            Assert.IsTrue(sim.AddTalentCurrency(hero, TalentTier.Red, 1));
            panel.Update(sim, hero);
            Assert.AreEqual("Красная: 1", root.Q<Label>("talent-curr-red-label").text);
            Assert.IsTrue(root.Q("talent-node-8").ClassListContains("state-unlocked"));
            Assert.IsTrue(root.Q("talent-node-12").ClassListContains("state-available"));
            Assert.IsTrue(root.Q("talent-node-13").ClassListContains("state-locked"));

            // Unlock node 12 -> counters show 1 / 8, 1 / 4, 1 / 2 and subtitle shows 3 / 14.
            Assert.IsTrue(sim.UnlockTalent(hero, 12));
            panel.Update(sim, hero);
            Assert.IsTrue(root.Q("talent-node-12").ClassListContains("state-unlocked"));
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

            // Red currency alone is not unlockable yet -> shows count but does not highlight.
            Assert.IsTrue(sim.AddTalentCurrency(own, TalentTier.Red, 1));
            panel.Update(sim, own, own);
            Assert.IsFalse(TalentCatalog.HasAnyUnlockable(own));
            Assert.AreEqual("Таланты · 1", talentBtn.text);
            Assert.IsFalse(talentBtn.ClassListContains("highlight"));

            // White currency makes White nodes unlockable -> highlights button.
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
        public void TalentTreePanel_StaysHeroAgnostic()
        {
            string viewDir = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View"));
            string code = CodeComments.Replace(File.ReadAllText(Path.Combine(viewDir, "TalentTreePanel.cs")), string.Empty);
            Assert.IsFalse(code.Contains("Ikki"), "TalentTreePanel.cs must stay hero-agnostic (no Ikki references).");
            Assert.IsFalse(code.Contains("Zenitsu"), "TalentTreePanel.cs must stay hero-agnostic (no Zenitsu references).");
            Assert.IsFalse(code.Contains("Vespa"), "TalentTreePanel.cs must stay hero-agnostic (no Vespa references).");
        }
    }
}
