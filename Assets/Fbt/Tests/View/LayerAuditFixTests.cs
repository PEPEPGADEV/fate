using System;
using System.IO;
using System.Reflection;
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
        public void LoadData() => Fbt.Core.Tests.TestData.EnsureNpcLoaded();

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

        [Test]
        public void MatchMenu_MainScreenHeroAndMasterPreselectUnlockedInLobbyAndAcrossReenter()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();

            var go = new GameObject("TestGameNet");
            try
            {
                var net = go.AddComponent<GameNet>();
                var menu = new MatchMenu(root, net, views: null, openSettings: null, playerInput: null);

                const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
                var chooseHero = typeof(MatchMenu).GetMethod("ChooseLobbyHero", Priv);
                var chooseMaster = typeof(MatchMenu).GetMethod("ChooseLobbyMaster", Priv);
                var prepLobby = typeof(MatchMenu).GetMethod("PrepareLobbySelectionFromMainMenu", Priv);
                var updateOverlay = typeof(MatchMenu).GetMethod("UpdateLobbyOverlay", Priv);
                var onLobbyState = typeof(GameNet).GetMethod("OnLobbyState", Priv);
                var channelReliable = Enum.ToObject(onLobbyState.GetParameters()[1].ParameterType, 0);
                var selectedDraftHeroField = typeof(MatchMenu).GetField("selectedDraftHero", Priv);
                var selectedDraftMasterField = typeof(MatchMenu).GetField("selectedDraftMaster", Priv);
                var draftConfirmField = typeof(MatchMenu).GetField("draftConfirmBtn", Priv);
                var draftHeroCardsField = typeof(MatchMenu).GetField("draftHeroCards", Priv);
                var draftMasterCardsField = typeof(MatchMenu).GetField("draftMasterCards", Priv);
                var roomSubtitleField = typeof(MatchMenu).GetField("roomSubtitle", Priv);

                object FindDraftCard(FieldInfo listField, string loadout)
                {
                    var list = (System.Collections.IList)listField.GetValue(menu);
                    foreach (var item in list)
                        if ((string)item.GetType().GetField("Loadout").GetValue(item) == loadout) return item;
                    return null;
                }

                byte[] PackOwnSlot(string hero, string master, bool heroLocked, bool masterLocked)
                {
                    using var ms = new MemoryStream();
                    using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    {
                        w.Write((ushort)1);
                        w.Write(0); w.Write("Tester"); w.Write((byte)0);
                        w.Write(false); w.Write(true); w.Write(heroLocked); w.Write(masterLocked);
                        w.Write(hero); w.Write(master); w.Write(-1);
                    }
                    return ms.ToArray();
                }

                void PushLobby(LobbyPhase phase, string hero, string master, bool heroLocked, bool masterLocked) =>
                    onLobbyState.Invoke(net, new object[]
                    {
                        new LobbyStateBroadcast
                        {
                            Phase = (byte)phase, DraftRemaining = 30f, OwnSlotIndex = 0, MatchEpoch = 1,
                            SlotsData = PackOwnSlot(hero, master, heroLocked, masterLocked),
                        },
                        channelReliable,
                    });

                // 1. Main-screen selection syncs immediately into GameNet and PreMatch/Draft state without locking.
                chooseHero.Invoke(menu, new object[] { Loadouts.Vespa });
                chooseMaster.Invoke(menu, new object[] { Loadouts.Shiro });
                Assert.AreEqual(Loadouts.Vespa, net.SelectedHero);
                Assert.AreEqual(Loadouts.Shiro, net.SelectedMaster);

                prepLobby.Invoke(menu, new object[] { false });
                PushLobby(LobbyPhase.PreMatch, Loadouts.Vespa, Loadouts.Shiro, heroLocked: false, masterLocked: false);
                updateOverlay.Invoke(menu, new object[] { true });
                var subtitle = (Label)roomSubtitleField.GetValue(menu);
                StringAssert.Contains("Предвыбор:", subtitle.text);

                PushLobby(LobbyPhase.DraftHero, Loadouts.Vespa, Loadouts.Shiro, heroLocked: false, masterLocked: false);
                updateOverlay.Invoke(menu, new object[] { true });

                Assert.AreEqual(Loadouts.Vespa, selectedDraftHeroField.GetValue(menu));
                Assert.AreEqual(Loadouts.Shiro, selectedDraftMasterField.GetValue(menu));
                var vespaCard = FindDraftCard(draftHeroCardsField, Loadouts.Vespa);
                var vespaBtn = (Button)vespaCard.GetType().GetField("Button").GetValue(vespaCard);
                var vespaBadge = (Label)vespaCard.GetType().GetField("Badge").GetValue(vespaCard);
                Assert.IsTrue(vespaBtn.ClassListContains("active"), "Main-screen Servant card must be highlighted in DraftHero.");
                Assert.AreEqual(DisplayStyle.None, vespaBadge.style.display.value, "Pre-selected Servant must not show a locked checkmark badge.");

                var shiroCard = FindDraftCard(draftMasterCardsField, Loadouts.Shiro);
                var shiroBtn = (Button)shiroCard.GetType().GetField("Button").GetValue(shiroCard);
                var shiroBadge = (Label)shiroCard.GetType().GetField("Badge").GetValue(shiroCard);
                Assert.IsTrue(shiroBtn.ClassListContains("active"), "Main-screen Master card must be highlighted in DraftHero.");
                Assert.AreNotEqual("✓", shiroBadge.text, "Pre-selected Master must not be marked locked.");

                var confirmBtn = (Button)draftConfirmField.GetValue(menu);
                Assert.IsTrue(confirmBtn.enabledSelf, "Pre-selected Servant must remain unlocked so the player can confirm or switch.");
                Assert.AreEqual("ПОДТВЕРДИТЬ СЛУГУ", confirmBtn.text);

                // 2. Leave lobby, choose a different pair on Main Screen, and re-enter the same DraftHero phase.
                updateOverlay.Invoke(menu, new object[] { false });
                chooseHero.Invoke(menu, new object[] { Loadouts.LeiHeng });
                chooseMaster.Invoke(menu, new object[] { Loadouts.Rin });
                prepLobby.Invoke(menu, new object[] { false });
                PushLobby(LobbyPhase.DraftHero, Loadouts.LeiHeng, Loadouts.Rin, heroLocked: false, masterLocked: false);
                updateOverlay.Invoke(menu, new object[] { true });

                Assert.AreEqual(Loadouts.LeiHeng, selectedDraftHeroField.GetValue(menu));
                Assert.AreEqual(Loadouts.Rin, selectedDraftMasterField.GetValue(menu));

                // 3. Advancing to DraftMaster keeps the pre-selected Master highlighted and unlocked.
                PushLobby(LobbyPhase.DraftMaster, Loadouts.LeiHeng, Loadouts.Rin, heroLocked: true, masterLocked: false);
                updateOverlay.Invoke(menu, new object[] { true });

                Assert.AreEqual(Loadouts.Rin, selectedDraftMasterField.GetValue(menu));
                var rinCard = FindDraftCard(draftMasterCardsField, Loadouts.Rin);
                var rinBtn = (Button)rinCard.GetType().GetField("Button").GetValue(rinCard);
                var rinBadge = (Label)rinCard.GetType().GetField("Badge").GetValue(rinCard);
                Assert.IsTrue(rinBtn.ClassListContains("active"), "Pre-selected Master card must be highlighted in DraftMaster.");
                Assert.AreNotEqual("✓", rinBadge.text, "Pre-selected Master must remain unlocked in DraftMaster.");
                Assert.IsTrue(confirmBtn.enabledSelf, "Pre-selected Master must remain unlocked in DraftMaster.");
                Assert.AreEqual("СКРЕПИТЬ КОНТРАКТ", confirmBtn.text);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GameNet_SoloSandbox_RunsCompletelyOfflineWithoutNetwork()
        {
            const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
            var go = new GameObject("GameNetOfflineSandboxTest");
            try
            {
                var net = go.AddComponent<GameNet>();
                net.SelectedHero = Loadouts.Ikki;
                net.SelectedMaster = Loadouts.Kiritsugu;

                Assert.IsTrue(net.StartQuickPlay(), "Offline Polygon must start without any NetworkManager or socket.");
                Assert.IsTrue(net.IsSoloSandbox);
                Assert.IsTrue(net.IsSessionActive);
                Assert.IsTrue(net.IsHostAuthority);
                Assert.IsTrue(net.CanPreview);
                Assert.AreEqual(LobbyPhase.InMatch, net.CurrentLobbyPhase);
                Assert.IsNotNull(net.Client);
                Assert.IsTrue(net.Client.IsLocalHost);
                Assert.IsNotNull(net.Client.OwnUnit);
                Assert.AreEqual(Loadouts.Ikki, net.Client.OwnUnit.Loadout);
                Assert.IsTrue(net.TestDummy.Enabled);
                Assert.AreEqual(1, net.LobbySlots.Count);

                long tickBefore = net.Client.World.Tick;
                var onTick = typeof(GameNet).GetMethod("OnTick", Priv);
                onTick.Invoke(net, null);
                Assert.Greater(net.Client.World.Tick, tickBefore, "Offline Polygon must advance simulation ticks directly.");

                // Match actions (shop) execute directly without FishNet broadcasts.
                net.RunSoloTest((_, u) => u.Gold = 5000);
                net.RequestBuyShopItem(ItemId.GuardCharm);
                Assert.IsTrue(net.Client.OwnUnit.HasItem(ItemId.GuardCharm));

                // Lobby commands: Pause and Rematch work offline; ReturnToDraft is blocked.
                net.RequestTogglePause();
                Assert.IsTrue(net.Client.World.Paused);
                net.RequestRematch();
                Assert.IsFalse(net.Client.World.Paused);
                net.RequestReturnToDraft();
                Assert.AreEqual(LobbyPhase.InMatch, net.CurrentLobbyPhase);

                net.Disconnect();
                Assert.IsFalse(net.IsSoloSandbox);
                Assert.IsFalse(net.IsSessionActive);
                Assert.IsFalse(net.IsHostAuthority);
                Assert.IsNull(net.Client);
                Assert.AreEqual(0, net.LobbySlots.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
