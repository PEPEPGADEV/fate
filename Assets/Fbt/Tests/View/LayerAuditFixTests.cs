using System;
using System.Collections.Generic;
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

        static byte[] WriteSimState(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w, includeHistory: false);
            return ms.ToArray();
        }

        [Test]
        public void GameNet_EpochAndPauseInputFilterRejectsStaleOrPausedPackets_AndStablePathHashIsDeterministic()
        {
            var queue = new ServerInputQueue();
            var scratch = new List<InputFrame>();
            var frames = new[] { new InputFrame(5, Order.Move(new Vector2(100f, 200f)), viewTick: 900.0) };
            byte[] payload = InputPacket.Write(frames);

            var sim = new Simulation();
            Assert.IsFalse(GameNet.TryEnqueueEpochInputs(
                queue, serverEpoch: 2, serverPaused: false,
                new InputBroadcast { Frames = payload, MatchEpoch = 1 },
                scratch),
                "In-flight UDP packet from previous MatchEpoch must be discarded before entering ServerInputQueue.");
            Assert.IsFalse(GameNet.TryEnqueueEpochInputs(
                queue, serverEpoch: 2, serverPaused: true,
                new InputBroadcast { Frames = payload, MatchEpoch = 2 },
                scratch),
                "InputBroadcast arriving while server.Paused is true must not enqueue or advance maxViewTick.");
            queue.ApplyTick(sim, null);
            Assert.AreEqual(0u, queue.LastApplied);

            Assert.IsTrue(GameNet.TryEnqueueEpochInputs(
                queue, serverEpoch: 2, serverPaused: false,
                new InputBroadcast { Frames = payload, MatchEpoch = 2 },
                scratch));
            queue.ApplyTick(sim, null);
            Assert.AreEqual(5u, queue.LastApplied);

            Assert.AreEqual(
                GameNet.StablePathHash("H:/fbt_unity/Assets"),
                GameNet.StablePathHash("H:/fbt_unity/Assets"));
            Assert.AreNotEqual(
                GameNet.StablePathHash("H:/fbt_unity/Assets"),
                GameNet.StablePathHash("H:/fbt_unity/Library/VP/mppm1/Assets"));
        }

        [Test]
        public void GameNet_SameTickPauseUnpauseAndControlSwitch_ApplyEvenAfterTickSnapshotWasAlreadyAssembled()
        {
            var server = new Simulation();
            var u0 = server.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var u1 = server.Spawn(1, new Vector2(300f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            for (int i = 0; i < 12; i++) server.Step();

            var client = new ClientPrediction();
            var assembler = new SnapshotAssembler();
            bool hasEpoch = false;
            byte clientEpoch = 0;
            long lastTick = -1;

            bool FeedAllChunks(byte[] stateBytes, int ownUnit, bool paused, sbyte pauseTeam, double now)
            {
                var chunks = SnapshotChunks.Split(stateBytes, 96);
                Assert.Greater(chunks.Count, 1, "Test should exercise multi-chunk SnapshotAssembler path.");
                bool anyApplied = false;
                for (int i = 0; i < chunks.Count; i++)
                {
                    anyApplied |= GameNet.ApplySnapshotPacket(
                        ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                        new SnapshotBroadcast
                        {
                            Chunk = chunks[i], Ack = 0, OwnUnit = ownUnit,
                            ServerPaused = paused, ServerPauseTeam = pauseTeam, MatchEpoch = 1,
                        },
                        now, null, out _);
                }
                return anyApplied;
            }

            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: false, pauseTeam: -1, now: 0.2));
            Assert.AreEqual(12L, assembler.CompletedTick);
            Assert.IsFalse(client.World.Paused);

            server.Paused = true;
            server.PauseTeam = 1;
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: true, pauseTeam: 1, now: 0.21),
                "Same-tick F9/disconnect pause must apply even when that tick's snapshot was already assembled.");
            Assert.IsTrue(client.World.Paused);
            Assert.AreEqual((sbyte)1, client.World.PauseTeam);

            server.Paused = false;
            server.PauseTeam = -1;
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: false, pauseTeam: -1, now: 3.5),
                "Same-tick unpause must apply immediately.");
            Assert.IsFalse(client.World.Paused);
            Assert.AreEqual((sbyte)-1, client.World.PauseTeam);

            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u1.Id, paused: false, pauseTeam: -1, now: 3.55));
            Assert.AreEqual(u1.Id, client.OwnUnitId);

            server.Step();
            server.Paused = true;
            server.PauseTeam = 0;
            var oddChunks = SnapshotChunks.Split(WriteSimState(server), 96);
            Assert.Greater(oddChunks.Count, 1);
            Assert.IsTrue(GameNet.ApplySnapshotPacket(
                ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                new SnapshotBroadcast
                {
                    Chunk = oddChunks[0], Ack = 0, OwnUnit = u1.Id,
                    ServerPaused = true, ServerPauseTeam = 0, MatchEpoch = 1,
                },
                3.60, null, out _),
                "Odd-tick pause must apply immediately from chunk 0 even when chunk 1 is lost in UDP.");
            Assert.IsTrue(client.World.Paused);
            Assert.AreEqual((sbyte)0, client.World.PauseTeam);

            server.Paused = false; server.PauseTeam = -1;
            client.SetPaused(false);
            server.Step();
            var unpausedChunks14 = SnapshotChunks.Split(WriteSimState(server), 96);
            Assert.Greater(unpausedChunks14.Count, 1);
            for (int i = 1; i < unpausedChunks14.Count; i++)
            {
                GameNet.ApplySnapshotPacket(
                    ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                    new SnapshotBroadcast
                    {
                        Chunk = unpausedChunks14[i], Ack = 0, OwnUnit = u1.Id,
                        ServerPaused = false, ServerPauseTeam = -1, MatchEpoch = 1,
                    },
                    3.62, null, out _);
            }
            server.Paused = true; server.PauseTeam = 1;
            var pausedChunks14 = SnapshotChunks.Split(WriteSimState(server), 96);
            Assert.IsTrue(GameNet.ApplySnapshotPacket(
                ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                new SnapshotBroadcast
                {
                    Chunk = pausedChunks14[0], Ack = 0, OwnUnit = u1.Id,
                    ServerPaused = true, ServerPauseTeam = 1, MatchEpoch = 1,
                },
                3.63, null, out _));
            Assert.IsTrue(client.World.Paused, "Authoritative msg.ServerPaused must win even when an earlier unpaused chunk completed the tick.");
            Assert.AreEqual((sbyte)1, client.World.PauseTeam);
        }

        [Test]
        public void GameNet_Round8And16EventBriefing_SameTickAcksAndCloseSyncToRemoteClientsWithoutDeadlock()
        {
            var server = new Simulation();
            var hostHero = server.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var remoteHero = server.Spawn(1, new Vector2(300f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            server.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true, buyTime: 0f);
            server.SyncEventBriefingRequiredMask((1UL << hostHero.Id) | (1UL << remoteHero.Id));

            var client = new ClientPrediction();
            var assembler = new SnapshotAssembler();
            bool hasEpoch = false;
            byte clientEpoch = 0;
            long lastTick = -1;
            uint seq = 0;
            double now = 1.0;

            bool FeedSequencedChunks(byte[] stateBytes, uint overrideSeq = 0)
            {
                uint packetSeq = overrideSeq != 0 ? overrideSeq : ++seq;
                var chunks = SnapshotChunks.Split(stateBytes, 96);
                Assert.Greater(chunks.Count, 1, "Multi-chunk path must be exercised.");
                bool anyApplied = false;
                for (int i = 0; i < chunks.Count; i++)
                {
                    anyApplied |= GameNet.ApplySnapshotPacket(
                        ref client, ref assembler, ref hasEpoch, ref clientEpoch, ref lastTick,
                        new SnapshotBroadcast
                        {
                            Chunk = chunks[i], Ack = 0, OwnUnit = remoteHero.Id,
                            ServerPaused = server.Paused, ServerPauseTeam = server.Paused ? server.PauseTeam : -1,
                            MatchEpoch = 1, Sequence = packetSeq,
                        },
                        now, null, out _);
                }
                return anyApplied;
            }

            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }

            server.Rounds.RoundNumber = DuelState.EventRound - 1;
            server.EndRound(0, RoundEndReason.Forced);
            server.Step();
            Assert.IsTrue(server.IsEventBriefingPaused);
            long briefingTick = server.Tick;

            now += Simulation.TickDt;
            uint initialBriefingSeq = ++seq;
            var initialBriefingBytes = WriteSimState(server);
            Assert.IsTrue(FeedSequencedChunks(initialBriefingBytes, initialBriefingSeq));
            for (int f = 0; f < 10 && client.ShouldAdvanceRemote; f++)
            {
                now += Simulation.TickDt;
                client.Remote.Advance(now);
            }
            Assert.IsTrue(client.World.IsEventBriefingPaused);
            Assert.AreEqual(0, client.World.Rounds.EventBriefing.AcknowledgedCount);
            Assert.AreEqual(2, client.World.Rounds.EventBriefing.RequiredCount);

            Assert.IsTrue(server.AcknowledgeEventBriefing(remoteHero));
            now += 0.5;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)), "Same-tick briefing ack must apply on remote client.");
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.AcknowledgedCount);
            Assert.IsTrue(client.World.Rounds.EventBriefing.HasAcknowledged(remoteHero.Id));

            Assert.IsFalse(FeedSequencedChunks(initialBriefingBytes, initialBriefingSeq), "Older same-tick sequence must be rejected.");
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.AcknowledgedCount);

            Assert.IsTrue(server.AcknowledgeEventBriefing(hostHero));
            Assert.IsFalse(server.IsEventBriefingPaused);
            now += 0.5;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
            Assert.IsFalse(client.World.IsEventBriefingPaused);
            Assert.IsTrue(client.ShouldAdvanceRemote);

            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }
            Assert.Greater(client.World.Tick, briefingTick);

            server.Rounds.RoundNumber = DuelState.RepeatEventRound - 1;
            server.EndRound(1, RoundEndReason.Forced);
            server.Step();
            long round16Tick = server.Tick;
            now += Simulation.TickDt;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
            for (int f = 0; f < 10 && client.ShouldAdvanceRemote; f++)
            {
                now += Simulation.TickDt;
                client.Remote.Advance(now);
            }
            Assert.IsTrue(client.World.IsEventBriefingPaused);

            Assert.IsTrue(server.AcknowledgeEventBriefing(hostHero));
            Assert.IsTrue(server.AcknowledgeEventBriefing(remoteHero));
            Assert.IsFalse(server.IsEventBriefingPaused);
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }
            Assert.IsFalse(client.World.IsEventBriefingPaused);
            Assert.Greater(client.World.Tick, round16Tick);

            // Same-tick skip vote -> remote client sees 1/2 skip vote, then 2/2 converts to normal Fuyuki round without deadlock.
            server.StartDuelEventRound(showBriefing: true);
            long skipTick = server.Tick;
            now += Simulation.TickDt;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
            for (int f = 0; f < 10 && client.ShouldAdvanceRemote; f++)
            {
                now += Simulation.TickDt;
                client.Remote.Advance(now);
            }
            Assert.IsTrue(client.World.IsEventBriefingPaused);

            Assert.IsTrue(server.VoteSkipEventBriefing(remoteHero));
            now += 0.5;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)), "Same-tick skip vote must apply on remote client.");
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.SkipVoteCount);
            Assert.IsTrue(client.World.Rounds.EventBriefing.HasVotedSkip(remoteHero.Id));

            Assert.IsTrue(server.VoteSkipEventBriefing(hostHero));
            Assert.IsFalse(server.IsEventBriefingPaused);
            Assert.IsFalse(server.Rounds.Duel.IsActive);
            now += 0.5;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)), "Same-tick skip resolution must apply on remote client.");
            Assert.IsFalse(client.World.IsEventBriefingPaused);
            Assert.IsFalse(client.World.Rounds.Duel.IsActive);
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.SkipSeq);
            Assert.AreEqual(RoundEventId.Round8Duel, client.World.Rounds.EventBriefing.LastSkippedEventId);
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }
            Assert.Greater(client.World.Tick, skipTick);
        }

        [Test]
        public void PredictedEventFilter_DeduplicatesRetainedItemsReconciliationAndMarkSeen()
        {
            var filter = new PredictedEventFilter();
            static List<SimEvent> Poll(PredictedEventFilter f, IReadOnlyList<SimEvent> events, long worldTick, int unitId)
            {
                var fired = new List<SimEvent>();
                f.BeginFrame(events, worldTick, unitId);
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId == unitId && PredictedEventFilter.IsTracked(ev.Kind) && f.TryConsume(in ev))
                        fired.Add(ev);
                }
                return fired;
            }

            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.GuardCharm));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.FatePig));
            sim.Step();
            Assert.IsTrue(sim.UseItem(hero, 0));
            var f1 = Poll(filter, sim.Events, sim.Tick, hero.Id);
            Assert.AreEqual(1, f1.Count);
            Assert.AreEqual((int)ItemId.GuardCharm, f1[0].AbilityIndex);

            for (int t = 0; t < 4; t++) sim.Step();
            Assert.IsTrue(sim.UseItem(hero, 1, new Vector2(400f, 0f)));
            var f2 = Poll(filter, sim.Events, sim.Tick, hero.Id);
            Assert.AreEqual(1, f2.Count, "FatePig spawn must fire once, without re-triggering retained GuardCharm.");
            Assert.AreEqual((int)ItemId.FatePig, f2[0].AbilityIndex);

            for (int frame = 0; frame < 10; frame++)
            {
                sim.Step();
                Assert.AreEqual(0, Poll(filter, sim.Events, sim.Tick, hero.Id).Count,
                    "Subsequent frames while both ItemUse events remain retained must not replay sounds.");
            }

            var filterRecon = new PredictedEventFilter();
            var pred = new List<SimEvent>
            {
                new SimEvent(10, 105, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(11, 107, 0, SimEventKind.ItemEffect, (int)ItemId.FatePig),
            };
            Assert.AreEqual(2, Poll(filterRecon, pred, 107, 0).Count);
            var reconBack = new List<SimEvent>
            {
                new SimEvent(90, 104, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(91, 106, 0, SimEventKind.ItemEffect, (int)ItemId.FatePig),
            };
            Assert.AreEqual(0, Poll(filterRecon, reconBack, 107, 0).Count);
            var reconFwd = new List<SimEvent>
            {
                new SimEvent(92, 106, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(93, 108, 0, SimEventKind.ItemEffect, (int)ItemId.FatePig),
            };
            Assert.AreEqual(0, Poll(filterRecon, reconFwd, 108, 0).Count);

            var filterWtf = new PredictedEventFilter();
            var firstCast = new List<SimEvent> { new SimEvent(1, 200, 0, SimEventKind.ItemUse, (int)ItemId.FatePig) };
            Assert.AreEqual(1, Poll(filterWtf, firstCast, 200, 0).Count);
            var secondCast = new List<SimEvent>
            {
                new SimEvent(1, 200, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(2, 202, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
            };
            Assert.AreEqual(1, Poll(filterWtf, secondCast, 202, 0).Count);
            Assert.AreEqual(0, Poll(filterWtf, secondCast, 203, 0).Count);
            var reconBoth = new List<SimEvent>
            {
                new SimEvent(50, 199, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(51, 201, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
            };
            Assert.AreEqual(0, Poll(filterWtf, reconBoth, 203, 0).Count);

            var filterMark = new PredictedEventFilter();
            var existing = new List<SimEvent>
            {
                new SimEvent(1, 300, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(2, 305, 0, SimEventKind.Blink),
                new SimEvent(3, 306, 0, SimEventKind.DefenseBlocked),
                new SimEvent(4, 307, 0, SimEventKind.DefenseParried),
                new SimEvent(5, 308, 0, SimEventKind.Parry),
                new SimEvent(6, 309, 0, SimEventKind.RelicAcquired, (int)ItemId.ZenitsuRelic),
            };
            filterMark.MarkSeen(existing, 310, 0);
            Assert.AreEqual(0, Poll(filterMark, existing, 310, 0).Count);
            var shiftedAfterMark = new List<SimEvent>
            {
                new SimEvent(70, 299, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(71, 304, 0, SimEventKind.Blink),
            };
            Assert.AreEqual(0, Poll(filterMark, shiftedAfterMark, 311, 0).Count);
        }

        [Test]
        public void GameNet_Chat_SanitizesTextRateLimitsAndRespectsTeamAndFfaPrivacy()
        {
            Assert.AreEqual("", GameNet.SanitizeChatText("   \r\n\t  "));
            Assert.AreEqual("привет мир", GameNet.SanitizeChatText("  привет\r\n\t   мир\u200B  "));
            string longText = new string('а', GameNet.MaxChatMessageLength + 40);
            Assert.AreEqual(GameNet.MaxChatMessageLength, GameNet.SanitizeChatText(longText).Length);

            // Channel routing & privacy invariants.
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.All, 0, 0, 1, 1, isFreeForAll: false));
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.All, 0, 0, 1, 1, isFreeForAll: true));
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 0, 2, isFreeForAll: false));
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 2, 5, isFreeForAll: false));
            Assert.IsFalse(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 1, 1, isFreeForAll: false),
                "Enemy team must never receive Team chat or Alt+LMB status announcements.");
            Assert.IsFalse(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 0, 2, isFreeForAll: true),
                "FFA opponents must never receive another player's Team chat or status announcements.");
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 0, 0, isFreeForAll: true));
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.Team, 0, 0, 2, 5, isFreeForAll: true));
            Assert.IsFalse(GameNet.CanReceiveChatMessage(ChatChannel.Team, 2, 5, 0, 0, isFreeForAll: false),
                "Spectator-only chat must not leak to active players.");
            Assert.IsTrue(GameNet.CanReceiveChatMessage(ChatChannel.Team, 2, 5, 2, 6, isFreeForAll: false));

            // Token-bucket anti-spam limiter.
            var limiter = new ChatRateLimiter();
            double t = 10.0;
            Assert.IsTrue(limiter.TryConsume(t), "First message must pass.");
            Assert.IsFalse(limiter.TryConsume(t + ChatRateLimiter.MinIntervalSeconds * 0.5),
                "Messages faster than MinIntervalSeconds must be throttled.");
            int accepted = 1;
            bool throttled = false;
            for (int i = 0; i < 12; i++)
            {
                t += ChatRateLimiter.MinIntervalSeconds + 0.01;
                if (limiter.TryConsume(t)) accepted++;
                else { throttled = true; break; }
            }
            Assert.GreaterOrEqual(accepted, (int)ChatRateLimiter.MaxBurst, "At least MaxBurst messages should pass.");
            Assert.IsTrue(throttled, "Sustained rapid burst must eventually hit token-bucket throttle.");
            Assert.IsTrue(limiter.TryConsume(t + 1.0), "Limiter must refill after waiting.");

            // Quick slash channel prefixes.
            var ch = ChatChannel.Team;
            Assert.AreEqual("gg", GameChatPanel.ParseChannelPrefix("/all gg", ref ch));
            Assert.AreEqual(ChatChannel.All, ch);
            Assert.AreEqual("го на точку", GameChatPanel.ParseChannelPrefix("/t го на точку", ref ch));
            Assert.AreEqual(ChatChannel.Team, ch);

            // Rich-text escaping neutralizes every '<' (including nested </noparse> attempts).
            Assert.AreEqual("plain text", GameChatPanel.EscapeRichText("plain text"));
            Assert.AreEqual("<noparse><</noparse>3 <noparse><</noparse>b>hi<noparse><</noparse>/b>",
                GameChatPanel.EscapeRichText("<3 <b>hi</b>"));
            Assert.AreEqual("<noparse><</noparse>/noparse><noparse><</noparse>size=99>",
                GameChatPanel.EscapeRichText("</noparse><size=99>"));
        }

        [Test]
        public void HudChatAnnouncer_AbilityAndItemStatus_RespectsCooldownsAndEnemyPrivacy()
        {
            var sim = new Simulation(isAuthority: true);
            var own = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(own, Loadouts.Kiritsugu);
            var enemy = sim.Spawn(1, new Vector2(1500f, 0f), 2000f, 300f, Loadouts.Zenitsu);

            // Own ability: ready -> cooling.
            var qAbility = own.Abilities[0];
            string ownReady = HudChatAnnouncer.FormatAbilityStatus(
                sim, own, own, 0, "Q",
                isEnemyInspect: false, fogged: false, hideCooldowns: false, hideEnemyDetails: false, canPreview: false);
            StringAssert.Contains("[Q]", ownReady);
            StringAssert.Contains("готово", ownReady);

            qAbility.CooldownRemaining = 4.3f;
            string ownCooling = HudChatAnnouncer.FormatAbilityStatus(
                sim, own, own, 0, "Q",
                isEnemyInspect: false, fogged: false, hideCooldowns: false, hideEnemyDetails: false, canPreview: false);
            StringAssert.Contains("перезарядка: 4.3 с", ownCooling);

            // Master ability with insufficient seals reports seal deficit.
            master.MasterMana = 0;
            string masterNoSeals = HudChatAnnouncer.FormatAbilityStatus(
                sim, own, master, 0, "Q",
                isEnemyInspect: false, fogged: false, hideCooldowns: false, hideEnemyDetails: false, canPreview: false);
            StringAssert.Contains("Мастер", masterNoSeals);
            StringAssert.Contains("не хватает печатей", masterNoSeals);

            // Enemy ability with hidden cooldowns must NEVER leak remaining cooldown.
            enemy.Abilities[0].CooldownRemaining = 9.5f;
            string enemySafe = HudChatAnnouncer.FormatAbilityStatus(
                sim, own, enemy, 0, "Q",
                isEnemyInspect: true, fogged: false, hideCooldowns: true, hideEnemyDetails: true, canPreview: false);
            StringAssert.Contains("Осторожно: у врага", enemySafe);
            StringAssert.DoesNotContain("перезарядка", enemySafe);
            StringAssert.DoesNotContain("9.5", enemySafe);

            // Own item: ready, cooling, stash.
            Assert.IsTrue(sim.TryAddItem(own, ItemId.VanishStep));
            string itemReady = HudChatAnnouncer.FormatItemStatus(
                own, own, own.Inventory[0], 0, isEnemyInspect: false, restrictEnemyItems: false, canPreview: false);
            StringAssert.Contains("готов", itemReady);

            var coolingSlot = own.Inventory[0];
            coolingSlot.CooldownRemaining = 12.4f;
            string itemCooling = HudChatAnnouncer.FormatItemStatus(
                own, own, coolingSlot, 0, isEnemyInspect: false, restrictEnemyItems: false, canPreview: false);
            StringAssert.Contains("перезарядка: 13 с", itemCooling);

            string stashItem = HudChatAnnouncer.FormatItemStatus(
                own, own, new ItemSlot { Id = ItemId.GuardCharm, Charges = 1 }, ItemCatalog.MainSlotCount,
                isEnemyInspect: false, restrictEnemyItems: false, canPreview: false);
            StringAssert.Contains("(в тайнике)", stashItem);

            // Enemy item with restricted enemy details must NEVER leak cooldown.
            var enemySlot = new ItemSlot { Id = ItemId.VanishStep, Charges = 1, CooldownRemaining = 22f };
            string enemyItemSafe = HudChatAnnouncer.FormatItemStatus(
                own, enemy, enemySlot, 0, isEnemyInspect: true, restrictEnemyItems: true, canPreview: false);
            StringAssert.Contains("Осторожно: у врага", enemyItemSafe);
            StringAssert.DoesNotContain("перезарядка", enemyItemSafe);
            StringAssert.DoesNotContain("22", enemyItemSafe);

            // Fogged enemy top-bar card calls missing without leaking HP.
            string enemyMissing = HudChatAnnouncer.FormatHeroCardStatus(sim, own, enemy, visible: false);
            StringAssert.Contains("пропал с карты", enemyMissing);
            StringAssert.DoesNotContain("%", enemyMissing);
        }

        [Test]
        public void ShopQuickBuyModel_StickyPersistenceQuickBuyQueueRttGuardAndExternalAutoPop()
        {
            var ints = new Dictionary<string, int>();
            var strs = new Dictionary<string, string>();
            var settings = new GameSettings(
                (k, d) => ints.TryGetValue(k, out var v) ? v : d,
                (k, v) => ints[k] = v,
                (k, d) => strs.TryGetValue(k, out var v) ? v : d,
                (k, v) => strs[k] = v,
                () => { });

            // Default binds & initial unconfigured sticky pins (null -> defaults).
            Assert.AreEqual(GameSettings.DefaultQuickBuyBind, settings.GetActionBind(ActionBinding.QuickBuy));
            Assert.AreEqual(GameSettings.DefaultStickyBuyBind, settings.GetActionBind(ActionBinding.StickyBuy));
            Assert.AreEqual(GameSettings.DefaultStickyBuy2Bind, settings.GetActionBind(ActionBinding.StickyBuy2));
            Assert.AreEqual(GameSettings.DefaultStickyBuy3Bind, settings.GetActionBind(ActionBinding.StickyBuy3));
            Assert.AreEqual(ActionBinding.StickyBuy, GameSettings.GetStickyBuyAction(0));
            Assert.AreEqual(ActionBinding.StickyBuy2, GameSettings.GetStickyBuyAction(1));
            Assert.AreEqual(ActionBinding.StickyBuy3, GameSettings.GetStickyBuyAction(2));
            Assert.IsTrue(settings.ShowShopQuickBuy);
            Assert.IsTrue(settings.ShowShopPinned);
            Assert.IsFalse(settings.ShopQuickBuyCollapsed);
            Assert.IsNull(settings.ShopPinnedItemsRaw);

            // Hiding quickbuy/pinned or collapsing persists across GameSettings reloads and resets with Interface tab.
            settings.ShowShopQuickBuy = false;
            settings.ShowShopPinned = false;
            settings.ShopQuickBuyCollapsed = true;
            var reloadedHidden = new GameSettings(
                (k, d) => ints.TryGetValue(k, out var v) ? v : d,
                (k, v) => ints[k] = v,
                (k, d) => strs.TryGetValue(k, out var v) ? v : d,
                (k, v) => strs[k] = v,
                () => { });
            Assert.IsFalse(reloadedHidden.ShowShopQuickBuy);
            Assert.IsFalse(reloadedHidden.ShowShopPinned);
            Assert.IsTrue(reloadedHidden.ShopQuickBuyCollapsed);
            reloadedHidden.ResetTab("interface");
            Assert.IsTrue(reloadedHidden.ShowShopQuickBuy);
            Assert.IsTrue(reloadedHidden.ShowShopPinned);
            Assert.IsFalse(reloadedHidden.ShopQuickBuyCollapsed);

            var model = new ShopQuickBuyModel(settings.ShopPinnedItemsRaw, raw => settings.ShopPinnedItemsRaw = raw);
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.WardObserver), model.GetSticky(0));
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.TeterivBeer), model.GetSticky(1));
            Assert.IsTrue(model.GetSticky(2).IsEmpty);

            // Clearing all 3 sticky slots persists empty string so reload does NOT revert to defaults.
            Assert.IsTrue(model.ClearStickySlot(0));
            Assert.IsTrue(model.ClearStickySlot(1));
            Assert.IsNotNull(settings.ShopPinnedItemsRaw);

            var reloadedEmpty = new GameSettings(
                (k, d) => ints.TryGetValue(k, out var v) ? v : d,
                (k, v) => ints[k] = v,
                (k, d) => strs.TryGetValue(k, out var v) ? v : d,
                (k, v) => strs[k] = v,
                () => { });
            var model2 = new ShopQuickBuyModel(reloadedEmpty.ShopPinnedItemsRaw, raw => reloadedEmpty.ShopPinnedItemsRaw = raw);
            Assert.IsTrue(model2.GetSticky(0).IsEmpty);
            Assert.IsTrue(model2.GetSticky(1).IsEmpty);
            Assert.IsTrue(model2.GetSticky(2).IsEmpty);

            // Pinning BaseItem, HeroRelic, MasterSeal round-trips through GameSettings; 4th toggle reports full.
            Assert.IsTrue(model2.ToggleStickyPin(ShopPinEntry.FromBaseItem(ItemId.GuardCharm), out bool p1, out bool full1) && p1 && !full1);
            Assert.IsTrue(model2.ToggleStickyPin(ShopPinEntry.HeroRelic, out bool p2, out bool full2) && p2 && !full2);
            Assert.IsTrue(model2.ToggleStickyPin(ShopPinEntry.MasterSeal, out bool p3, out bool full3) && p3 && !full3);
            Assert.IsFalse(model2.ToggleStickyPin(ShopPinEntry.FromBaseItem(ItemId.VanishStep), out _, out bool full4));
            Assert.IsTrue(full4);
            Assert.IsTrue(model2.SetStickySlot(0, ShopPinEntry.HeroRelic)); // Swaps slots 0 and 1 without duplicate.
            Assert.AreEqual(ShopPinEntry.HeroRelic, model2.GetSticky(0));
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.GuardCharm), model2.GetSticky(1));

            var model3 = new ShopQuickBuyModel(reloadedEmpty.ShopPinnedItemsRaw, _ => { });
            Assert.AreEqual(ShopPinEntry.HeroRelic, model3.GetSticky(0));
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.GuardCharm), model3.GetSticky(1));
            Assert.AreEqual(ShopPinEntry.MasterSeal, model3.GetSticky(2));

            // Quickbuy queue, RTT pendingSpendGold guard, and external acquisition auto-pop without double-pop.
            var sim = new Simulation();
            var hero = sim.Spawn(0, new Vector2(0f, 0f), 2000f, 300f, Loadouts.Ikki);
            int guardCost = sim.GetBaseShopItemCost(hero, ItemId.GuardCharm);
            int beerCost = sim.GetBaseShopItemCost(hero, ItemId.TeterivBeer);
            hero.Gold = guardCost + beerCost - 1; // Enough for GuardCharm OR Beer, NOT both.

            model3.ObserveHero(sim, hero, now: 1f, matchReset: false);
            Assert.IsTrue(model3.EnqueueQuickBuy(ShopPinEntry.FromBaseItem(ItemId.GuardCharm), sim, hero, out _));
            Assert.IsTrue(model3.EnqueueQuickBuy(ShopPinEntry.FromBaseItem(ItemId.TeterivBeer), sim, hero, out _));
            Assert.IsTrue(model3.EnqueueQuickBuy(ShopPinEntry.FromBaseItem(ItemId.TeterivBeer), sim, hero, out _));
            Assert.IsTrue(model3.EnqueueQuickBuy(ShopPinEntry.HeroRelic, sim, hero, out _));
            Assert.IsFalse(model3.EnqueueQuickBuy(ShopPinEntry.HeroRelic, sim, hero, out _), "Duplicate HeroRelic must not enqueue.");

            // First F5 buys GuardCharm; immediate second F5 before snapshot updates Gold is blocked by pendingSpendGold.
            Assert.IsTrue(model3.TryBuyFirstQuickBuy(sim, hero, now: 1.05f, out var bought1, out _));
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.GuardCharm), bought1);
            Assert.AreEqual(3, model3.QuickBuyCount);
            Assert.IsFalse(model3.TryBuyFirstQuickBuy(sim, hero, now: 1.08f, out _, out string fail2));
            Assert.IsNotNull(fail2);
            Assert.AreEqual(3, model3.QuickBuyCount);

            // Simulate server confirming GuardCharm purchase: expectedAcquired absorbs it without popping other items.
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.GuardCharm));
            model3.ObserveHero(sim, hero, now: 1.12f, matchReset: false);
            Assert.AreEqual(0, model3.PendingSpendGold);
            Assert.AreEqual(3, model3.QuickBuyCount);

            // External Beer purchase directly from shop auto-pops exactly ONE of the two queued Beers.
            hero.Gold = beerCost * 2;
            model3.ObserveHero(sim, hero, now: 1.2f, matchReset: false);
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.TeterivBeer));
            model3.ObserveHero(sim, hero, now: 1.25f, matchReset: false);
            Assert.AreEqual(2, model3.QuickBuyCount);
            Assert.AreEqual(ShopPinEntry.FromBaseItem(ItemId.TeterivBeer), model3.GetQuickBuy(0));
            Assert.AreEqual(ShopPinEntry.HeroRelic, model3.GetQuickBuy(1));

            // Buying HeroRelic externally auto-pops HeroRelic from Quickbuy while keeping Sticky slot intact.
            hero.Gold = sim.GetHeroRelicCost(hero);
            Assert.IsTrue(sim.BuyHeroRelic(hero));
            model3.ObserveHero(sim, hero, now: 1.3f, matchReset: false);
            Assert.AreEqual(1, model3.QuickBuyCount);
            Assert.AreEqual(ShopPinEntry.HeroRelic, model3.GetSticky(0));
            ShopQuickBuyModel.EvaluateEntry(sim, hero, ShopPinEntry.HeroRelic, hero.Gold, out var relicSt);
            Assert.AreEqual(ShopEntryState.Owned, relicSt.State);

            // Match reset clears Quickbuy queue while preserving persistent Sticky slots.
            model3.ObserveHero(sim, hero, now: 2f, matchReset: true);
            Assert.AreEqual(0, model3.QuickBuyCount);
            Assert.AreEqual(ShopPinEntry.HeroRelic, model3.GetSticky(0));
        }
    }
}
