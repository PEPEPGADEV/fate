using System;
using System.IO;
using Fbt.Core;
using Fbt.Net;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.View.Tests
{
    [TestFixture]
    public sealed class LayerAuditFixTests
    {
        [OneTimeSetUp]
        public void LoadData()
        {
            foreach (var f in new[] { "ikki/ikki", "ikki/ikki_abilities", "zenitsu/zenitsu", "zenitsu/zenitsu_abilities", "vespa/vespa", "vespa/vespa_abilities" })
                HeroData.Load(File.ReadAllText($"Assets/Data/Resources/npc/heroes/{f}.kv.txt"));
            foreach (var f in new[] { "common_abilities", "master_units", "kiritsugu", "rin", "ilyasviel", "len" })
                HeroData.Load(File.ReadAllText($"Assets/Data/Resources/npc/masters/{f}.kv.txt"));
            foreach (string path in Directory.GetFiles("Assets/Data/Resources/npc/items", "*.kv.txt"))
                HeroData.Load(File.ReadAllText(path));
        }

        [Test]
        public void HeroPanel_DeadFoggedEnemyDoesNotLeakUnseenInventoryOrRelic()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);

            var flags = new byte[64 * 64];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var own = sim.Spawn(0, new Vector2(-1500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(1500f, 0f), 2000f, 300f, Loadouts.Zenitsu);

            // Enemy acquires VanishStep in fog and then dies in fog.
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.VanishStep));
            sim.ApplyDamage(own, enemy, 5000f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, own.Team));

            panel.Update(sim, own, enemy, suppressTooltip: true, inspecting: true, inspectedVisible: false);
            var invGrid = root.Q("inventory-grid");
            Assert.IsFalse(invGrid[0].ClassListContains("filled"),
                "Inspecting a dead enemy in fog must NOT leak unseen inventory items.");
        }

        [Test]
        public void DuelTopBar_ResetsFoggedEnemyHpCacheOnNewRound()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var topBar = new DuelTopBar(root, null);

            var flags = new byte[64 * 64];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var s0 = new Vector2(-1500f, 0f);
            var s1 = new Vector2(1500f, 0f);
            var own = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, s0 + new Vector2(100f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);

            // Damage enemy while visible in Round 1 (so LastVisibleHp caches ~0.25).
            enemy.Position = s0 + new Vector2(100f, 0f);
            sim.ApplyDamage(own, enemy, 1500f);
            topBar.Update(sim, null, own);
            var enemyCard = root.Q(className: "enemy-card");
            Assert.IsNotNull(enemyCard);
            var enemyHpFill = enemyCard.Q(className: "top-hp-fill");
            Assert.IsNotNull(enemyHpFill);
            Assert.Less(enemyHpFill.style.scale.value.value.x, 0.5f);

            // Advance to Round 2 where enemy respawns at full HP in fog at s1.
            sim.ApplyDamage(own, enemy, 1000f);
            for (int i = 0; i < 600 && sim.Rounds.RoundNumber < 2; i++) sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, own.Team));

            topBar.Update(sim, null, own);
            Assert.AreEqual(1f, enemyHpFill.style.scale.value.value.x, 0.01f,
                "DuelTopBar must reset enemy LastVisibleHp to 100% when Round 2 starts.");
        }

        [Test]
        public void GameNet_ApplySnapshotPacket_RejectsStaleEpochWhenInPreMatchLobby()
        {
            var sim = new Simulation();
            sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            sim.Step();
            byte[] payload;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                payload = ms.ToArray();
            }
            var chunks = SnapshotChunks.Split(payload, maxChunk: 1024);

            var client = new ClientPrediction();
            var assembler = new SnapshotAssembler();
            byte clientEpoch = 2;
            bool hasEpoch = true;
            long lastTick = -1;

            // Stale UDP snapshot from ended match (epoch == 2, same as lobby epoch) must be rejected when requireEpochAdvance == true.
            bool applied = GameNet.ApplySnapshotPacket(
                ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                new SnapshotBroadcast { Ack = 0, OwnUnit = 0, MatchEpoch = 2, Sequence = 1, Chunk = chunks[0] },
                now: 1.0, nav: null, out bool enteredMatch, requireEpochAdvance: true);
            Assert.IsFalse(applied);
            Assert.IsFalse(enteredMatch);
            Assert.AreEqual(-1, lastTick, "Stale UDP snapshot from an ended match must not apply or yank user out of PreMatch lobby.");

            // New match snapshot with strictly newer epoch (3 > 2) must be accepted cleanly.
            applied = GameNet.ApplySnapshotPacket(
                ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                new SnapshotBroadcast { Ack = 0, OwnUnit = 0, MatchEpoch = 3, Sequence = 2, Chunk = chunks[0] },
                now: 2.0, nav: null, out enteredMatch, requireEpochAdvance: true);
            Assert.IsTrue(applied);
            Assert.IsTrue(enteredMatch);
            Assert.AreEqual((byte)3, clientEpoch);
            Assert.AreEqual(1, lastTick);
        }
    }
}
