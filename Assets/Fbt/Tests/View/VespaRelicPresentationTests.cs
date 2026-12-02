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
            Assert.IsNotNull(AbilityVisual.VespaTremorReverbIcon, "Missing Hud/vespa_tremor_reverb texture");
            Assert.IsNotNull(AbilityVisual.VespaTremorEntangledIcon, "Missing Hud/vespa_tremor_entangled texture");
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
            Assert.IsFalse(fNode.Tags.Any(t => t.Kind == CodexTagKind.Relic), "Vespa F free pathing is now a talent, not a relic tag");
            var dNode = kit.PrimaryAbilities.FirstOrDefault(n => n.Ability is VespaD);
            Assert.IsNotNull(dNode);
            Assert.IsFalse(dNode.Tags.Any(t => t.Kind == CodexTagKind.Relic), "Vespa D bleed is now a talent, not a relic tag");
            var comboNode = kit.SecondaryAbilities.FirstOrDefault(n => n.Ability is VespaCombo);
            Assert.IsNotNull(comboNode);
            Assert.IsTrue(comboNode.Tags.Any(t => t.Kind == CodexTagKind.Relic));

            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 2000f, 300f);
            var buffs = new List<HudBuffInfo>(8);

            // Relic alone keeps regular Tremor title & icon (and grants 1 Yellow + 1 Red currency).
            Assert.IsTrue(sim.GiveHeroRelic(vespa));
            Assert.AreEqual(1, vespa.YellowTalentCurrency);
            Assert.AreEqual(1, vespa.RedTalentCurrency);
            VespaD.ApplyTremor(sim, vespa, enemy, 2);
            HudModifiers.Collect(sim, enemy, buffs);
            var baseTremorBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("Тремор", baseTremorBuff.Title);
            Assert.AreSame(AbilityVisual.VespaTremorIcon, baseTremorBuff.Icon);
            Assert.AreSame(AbilityVisual.VespaTremorIcon, AbilityVisual.VespaTremorIconFor(TremorModifier.Of(enemy)));

            // Unlock Beesting -> Tremor turns into Tremor - Hemorrhage visually & by title, plus Bleed debuff.
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));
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
            Assert.Greater(bleedBuff.Remaining, 8.5f);
            Assert.IsFalse(string.IsNullOrEmpty(bleedBuff.Description));

            // Unlock Waspsting too (same wing!) -> combined Amplitude Entanglement icon & title, and Burst creates Reverb stat debuff.
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));
            HudModifiers.Collect(sim, enemy, buffs);
            var entangledBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("Amplitude Entanglement", entangledBuff.Title);
            Assert.AreSame(AbilityVisual.VespaTremorEntangledIcon, entangledBuff.Icon);
            Assert.AreSame(AbilityVisual.VespaTremorEntangledIcon, AbilityVisual.VespaTremorIconFor(TremorModifier.Of(enemy)));
            VespaD.TriggerTremorBurst(sim, vespa, enemy);
            HudModifiers.Collect(sim, enemy, buffs);
            var reverbDebuff = buffs.FirstOrDefault(b => b.Key == "vespa-reverb-debuff-0");
            Assert.AreEqual("vespa-reverb-debuff-0", reverbDebuff.Key);
            Assert.AreSame(AbilityVisual.VespaTremorReverbIcon, reverbDebuff.Icon);
            Assert.AreEqual("-12", reverbDebuff.Badge);

            // Reset and unlock ONLY Waspsting -> Tremor - Reverb title & icon.
            Assert.IsTrue(sim.ResetTalents(vespa, refundCurrency: true));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));
            VespaD.ApplyTremor(sim, vespa, enemy, 3);
            HudModifiers.Collect(sim, enemy, buffs);
            var reverbOnlyBuff = buffs.FirstOrDefault(b => b.Key == "vespa-tremor");
            Assert.AreEqual("Tremor - Reverb", reverbOnlyBuff.Title);
            Assert.AreSame(AbilityVisual.VespaTremorReverbIcon, reverbOnlyBuff.Icon);
            Assert.AreSame(AbilityVisual.VespaTremorReverbIcon, AbilityVisual.VespaTremorIconFor(TremorModifier.Of(enemy)));

            Assert.IsNotNull(VfxLibrary.Definition(AbilityVisual.VespaDashBlinkEffect),
                "Blink VFX assets must remain intact even while blinks are disabled");

            // Unlock Maximize speed -> F slot icon swaps to Maximize Speed art and F activates vespa-f-phase HUD buff.
            Assert.IsNotNull(AbilityVisual.VespaFMaximizeIcon, "Missing Hud/vespa_f_maximize texture");
            var fBefore = AbilityVisual.ForSlot(sim, vespa, 8, out _);
            Assert.AreNotSame(AbilityVisual.VespaFMaximizeIcon, fBefore?.IconTexture);
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.MaximizeSpeed));
            var fAfter = AbilityVisual.ForSlot(sim, vespa, 8, out _);
            Assert.AreSame(AbilityVisual.VespaFMaximizeIcon, fAfter?.IconTexture);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(8, System.Numerics.Vector2.Zero)));
            for (int i = 0; i < 62; i++) sim.Step();

            HudModifiers.Collect(sim, vespa, buffs);
            var phaseBuff = buffs.FirstOrDefault(b => b.Key == "vespa-f-phase");
            Assert.AreEqual("vespa-f-phase", phaseBuff.Key);
            Assert.AreEqual(HudBuffKind.Ready, phaseBuff.Kind);
            Assert.AreEqual("ФАЗА", phaseBuff.Badge);
            Assert.AreSame(AbilityVisual.VespaLightningFastIcon, phaseBuff.Icon);
            Assert.IsFalse(buffs.Any(b => b.Key == "vespa-f-blink"), "Blink HUD buff must be disabled");
        }

        [Test]
        public void UnitBars_ShowsOverheadBleedAndHemorrhageTremorPills()
        {
            var sim = new Simulation();
            var kv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, System.Numerics.Vector2.Zero, Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
            var enemy = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 2000f, 300f);
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));

            var barsContainer = new VisualElement();
            var combatContainer = new VisualElement();
            var bars = new UnitBars(barsContainer, combatContainer);

            // Apply Tremor + Bleed via Beesting.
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

            // Unlock Waspsting alongside Beesting -> overhead tremor pill switches to Amplitude Entanglement icon.
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreSame(AbilityVisual.VespaTremorEntangledIcon, tremorIcon.style.backgroundImage.value.texture);

            // Detonate Tremor Burst -> Tremor hides, Bleed increases by floor(4 / 2) = 2 to 6 and stays visible.
            VespaD.TriggerTremorBurst(sim, vespa, enemy);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);

            Assert.AreEqual(DisplayStyle.None, tremorPill.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, bleedPill.style.display.value);
            Assert.AreEqual("6", bleedCount.text);

            // Reset and unlock ONLY Waspsting -> overhead tremor pill shows Reverb icon.
            Assert.IsTrue(sim.ResetTalents(vespa, refundCurrency: true));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));
            VespaD.ApplyTremor(sim, vespa, enemy, 2);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreSame(AbilityVisual.VespaTremorReverbIcon, tremorIcon.style.backgroundImage.value.texture);
            VespaD.TriggerTremorBurst(sim, vespa, enemy);

            // Dispel Bleed -> Bleed pill hides.
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            bars.SyncUnitBar(0, sim, sim, vespa, vespa, enemy, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            Assert.AreEqual(DisplayStyle.None, bleedPill.style.display.value);

            // Protection of heart barrier shows "+400" on Vespa's overhead HP text.
            Assert.IsTrue(sim.AddTalentCurrency(vespa, TalentTier.White, 1));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.ProtectionOfHeart));
            sim.ApplyDamage(vespa, enemy, 1000f);
            Assert.AreEqual(400f, vespa.Barrier, 1e-2f);
            bars.SyncUnitBar(1, sim, sim, vespa, vespa, vespa, Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            var vespaHpText = barsContainer[1].Q<Label>(className: "unit-bar-hp");
            Assert.AreEqual("2000+400", vespaHpText.text);
        }
    }
}
