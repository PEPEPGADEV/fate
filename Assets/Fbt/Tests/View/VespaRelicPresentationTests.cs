using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fbt.Core;
using Fbt.Vfx;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View.Tests
{
    public sealed class VespaRelicPresentationTests
    {
        const string DataDir = "Assets/Data/Resources/npc/";

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "heroes/vespa/vespa_abilities.kv.txt"));
            HeroData.Load(File.ReadAllText(DataDir + "items/hero_relics.kv.txt"));
        }

        [Test]
        public void VespaRelic_IconsVfxCodexAndHudModifiers_AllResolve()
        {
            Assert.IsNotNull(ItemVisual.IconOf(ItemId.VespaRelic), "Missing Hud/item_vespa_relic texture");
            Assert.IsNotNull(AbilityVisual.VespaBleedIcon, "Missing Hud/vespa_bleed texture");
            Assert.IsNotNull(AbilityVisual.VespaTremorHemorrhageIcon, "Missing Hud/vespa_tremor_hemorrhage texture");
            Assert.AreEqual("Distortion detective", ItemVisual.TitleOf(ItemId.VespaRelic));
            Assert.IsFalse(string.IsNullOrEmpty(ItemVisual.DescribeItem(ItemId.VespaRelic, null, null)));

            var bleedMdx = VfxLibrary.Mdx(AbilityVisual.VespaBleedMdx);
            Assert.IsNotNull(bleedMdx, $"Missing Vespa bleed MDX: {AbilityVisual.VespaBleedMdx}");
            Assert.AreEqual(3, bleedMdx.ParticleEmitter2Count, "vespa_bleed.mdx should have 3 PRE2 emitters");
            foreach (var tex in bleedMdx.Textures)
            {
                if (!string.IsNullOrEmpty(tex.NormalizedStem))
                    Assert.IsNotNull(VfxLibrary.Wc3Texture(tex.NormalizedStem),
                        $"Missing WC3 texture '{tex.NormalizedStem}' referenced by {AbilityVisual.VespaBleedMdx}");
            }

            var mdxInst = new MdxInstance(bleedMdx, 123);
            for (int i = 0; i < 12; i++) mdxInst.Step(1f / 60f);
            Assert.Greater(mdxInst.LiveParticleCount, 0, "vespa_bleed.mdx must emit blood particles during stand");
            mdxInst.EndCap();
            for (int i = 0; i < 90; i++) mdxInst.Step(1f / 60f);
            Assert.IsTrue(mdxInst.IsFinished, "vespa_bleed.mdx must finish cleanly after EndCap");

            var relicEntries = CodexCatalog.GetRelicItems();
            Assert.IsTrue(relicEntries.Any(r => r.Id == ItemId.VespaRelic), "Codex Relics tab must include VespaRelic");

            var kit = CodexCatalog.BuildHeroKit(Loadouts.Vespa, withRelic: true);
            Assert.IsNotNull(kit);
            Assert.AreEqual(ItemId.VespaRelic, kit.PersonalRelic);
            var fNode = kit.PrimaryAbilities.FirstOrDefault(n => n.Ability is VespaF);
            Assert.IsNotNull(fNode);
            Assert.IsTrue(fNode.Tags.Any(t => t.Kind == CodexTagKind.Relic));
            var dNode = kit.PrimaryAbilities.FirstOrDefault(n => n.Ability is VespaD);
            Assert.IsNotNull(dNode);
            Assert.IsTrue(dNode.Tags.Any(t => t.Kind == CodexTagKind.Relic));

            // HUD modifiers show vespa-f-blink (2/2 -> 1/2 -> 0/2) and vespa-bleed debuff.
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 2000f, 300f);
            var buffs = new List<HudBuffInfo>(8);

            // Without relic: regular Tremor title & icon.
            VespaD.ApplyTremor(sim, vespa, enemy, 2);
            HudModifiers.Collect(sim, enemy, buffs);
            var baseTremorBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("Тремор", baseTremorBuff.Title);
            Assert.AreSame(AbilityVisual.VespaTremorIcon, baseTremorBuff.Icon);
            Assert.AreSame(AbilityVisual.VespaTremorIcon, AbilityVisual.VespaTremorIconFor(TremorModifier.Of(enemy)));

            // With relic: Tremor turns into Tremor - Hemorrhage visually & by title, plus Bleed debuff.
            Assert.IsTrue(sim.GiveHeroRelic(vespa));
            VespaD.ApplyTremor(sim, vespa, enemy, 4);
            HudModifiers.Collect(sim, enemy, buffs);
            var hemTremorBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("Tremor - Hemorrhage", hemTremorBuff.Title);
            Assert.AreSame(AbilityVisual.VespaTremorHemorrhageIcon, hemTremorBuff.Icon);
            Assert.AreSame(AbilityVisual.VespaTremorHemorrhageIcon, AbilityVisual.VespaTremorIconFor(TremorModifier.Of(enemy)));

            var bleedBuff = buffs.FirstOrDefault(b => b.Key == "vespa-bleed");
            Assert.AreEqual("vespa-bleed", bleedBuff.Key);
            Assert.AreEqual(HudBuffKind.Debuff, bleedBuff.Kind);
            Assert.AreEqual("×4", bleedBuff.Badge);
            Assert.AreSame(AbilityVisual.VespaBleedIcon, bleedBuff.Icon);
            Assert.Greater(bleedBuff.Remaining, 0f);
            Assert.IsFalse(string.IsNullOrEmpty(bleedBuff.Description));

            Assert.IsNotNull(VfxLibrary.Definition(AbilityVisual.VespaDashBlinkEffect),
                "Blink VFX assets must remain intact even while blinks are disabled");

            Assert.IsTrue(sim.Apply(vespa, Order.Cast(8, System.Numerics.Vector2.Zero)));
            for (int i = 0; i < 62; i++) sim.Step();

            HudModifiers.Collect(sim, vespa, buffs);
            var phaseBuff = buffs.FirstOrDefault(b => b.Key == "vespa-f-phase");
            Assert.AreEqual("vespa-f-phase", phaseBuff.Key);
            Assert.AreEqual(HudBuffKind.Ready, phaseBuff.Kind);
            Assert.AreEqual("ФАЗА", phaseBuff.Badge);
            Assert.AreSame(ItemVisual.IconOf(ItemId.VespaRelic), phaseBuff.Icon);
            Assert.IsFalse(buffs.Any(b => b.Key == "vespa-f-blink"), "Blink HUD buff must be disabled");
        }

        [Test]
        public void UnitBars_ShowsOverheadBleedAndHemorrhageTremorPills()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.GiveHeroRelic(vespa));

            var barsContainer = new VisualElement();
            var combatContainer = new VisualElement();
            var bars = new UnitBars(barsContainer, combatContainer);

            // Apply Tremor + Bleed via relic.
            VespaD.ApplyTremor(sim, vespa, enemy, 4);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);

            var enemyBar = barsContainer[0];
            var tremorPill = enemyBar.Q(className: "world-tremor");
            var tremorIcon = enemyBar.Q(className: "world-tremor-icon");
            var tremorCount = enemyBar.Q<Label>(className: "world-tremor-count");
            var bleedPill = enemyBar.Q(className: "world-bleed");
            var bleedIcon = enemyBar.Q(className: "world-bleed-icon");
            var bleedCount = enemyBar.Q<Label>(className: "world-bleed-count");

            Assert.IsNotNull(tremorPill);
            Assert.IsNotNull(bleedPill);
            Assert.AreEqual(DisplayStyle.Flex, tremorPill.style.display.value);
            Assert.AreSame(AbilityVisual.VespaTremorHemorrhageIcon, tremorIcon.style.backgroundImage.value.texture);
            Assert.AreEqual("4", tremorCount.text);

            Assert.AreEqual(DisplayStyle.Flex, bleedPill.style.display.value);
            Assert.AreSame(AbilityVisual.VespaBleedIcon, bleedIcon.style.backgroundImage.value.texture);
            Assert.AreEqual("4", bleedCount.text);

            // Detonate Tremor Burst -> Tremor hides, Bleed increases by floor(4 / 2) = 2 to 6 and stays visible.
            VespaD.TriggerTremorBurst(sim, vespa, enemy);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);

            Assert.AreEqual(DisplayStyle.None, tremorPill.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, bleedPill.style.display.value);
            Assert.AreEqual("6", bleedCount.text);

            // Dispel Bleed -> Bleed pill hides.
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual(DisplayStyle.None, bleedPill.style.display.value);
        }
    }
}
