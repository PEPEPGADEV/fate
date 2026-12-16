using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fbt.Core;
using Fbt.Net;
using Fbt.Vfx;
using Fbt.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.View.Tests
{
    public sealed class AuditViewRegressionTests
    {
        const string HeroDataRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterDataRoot = "Assets/Data/Resources/npc/masters/";

        [OneTimeSetUp]
        public void LoadData() => Fbt.Core.Tests.TestData.EnsureNpcLoaded();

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
        public void HeroPanel_FoggedEnemyInspectHidesActiveFormSwapsAndFoggedHeroItemsViaMaster()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            Assert.IsNotNull(uxml);
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);

            var flags = new byte[64 * 64];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var sim = new Simulation { Nav = nav };
            var ownHero = sim.Spawn(0, new Vector2(-1500f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var enemyHero = sim.Spawn(1, new Vector2(1500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemyMaster = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);

            // Enemy Ikki activates E (projectile marker swaps slot 2 ActiveForm to IkkiEE at index 3).
            Assert.IsTrue(sim.Apply(enemyHero, Order.Cast(2, new Vector2(1800f, 0f))));
            for (int i = 0; i < 12; i++) sim.Step();
            Assert.AreSame(enemyHero.Abilities[3], sim.ActiveForm(enemyHero, 2));

            // Fogged enemy hero inspect must show base E slot, NOT leak active IkkiEE recast swap!
            panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: false);
            var slot2 = root.Q(className: "abilities")[2];
            Assert.IsFalse(slot2.ClassListContains("recast"),
                "Fogged enemy inspect must show base slot rather than leaking live ActiveForm recast swaps.");
            panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: true);
            slot2 = root.Q(className: "abilities")[2];
            Assert.IsTrue(slot2.ClassListContains("recast"),
                "Visible enemy inspect shows active IkkiEE recast swap.");

            // Summon enemy Master near ownHero (visible!), while enemyHero buys an item far away in fog (x=1500).
            enemyMaster.MasterState = MasterState.Active;
            enemyMaster.Position = new Vector2(-1300f, 0f);
            Assert.IsTrue(sim.IsVisibleToTeam(enemyMaster, ownHero.Team));
            Assert.IsFalse(sim.IsVisibleToTeam(enemyHero, ownHero.Team));
            Assert.IsTrue(sim.TryAddItem(enemyHero, ItemId.VanishStep));

            panel.Update(sim, ownHero, enemyMaster, suppressTooltip: true, inspecting: true, inspectedVisible: true);
            var invGrid = root.Q("inventory-grid");
            Assert.IsFalse(invGrid[0].ClassListContains("filled"),
                "Inspecting a visible enemy Master must NOT leak their fogged Hero's unseen inventory items.");
        }

        [Test]
        public void HeroPanel_PortraitCenterCameraBlocksFoggedEnemy_AndZeroBuyTimeRematchClearsFogCaches()
        {
            var camGo = new GameObject("TestFollowCam");
            try
            {
                var cam = camGo.AddComponent<FollowCamera>();
                var homeFocus = new Vector3(-48f, 0f, 0f);
                cam.CenterOn(homeFocus);

                var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
                var root = uxml.CloneTree();
                var panel = new HeroPanel(root);
                var topBar = new DuelTopBar(root, null);

                var flags = new byte[64 * 64];
                Array.Fill(flags, MapNavGrid.NavWalkable);
                var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
                var sim = new Simulation { Nav = nav };
                var s0 = new Vector2(-1500f, 0f);
                var s1 = new Vector2(1500f, 0f);
                var ownHero = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Zenitsu);
                var enemyHero = sim.Spawn(1, s1, 2000f, 300f, Loadouts.Ikki);
                sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
                sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);

                // Fogged enemy inspect must NOT snap FollowCamera to enemy's hidden position!
                panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: false);
                panel.CenterCameraOnControlled();
                Assert.AreEqual(homeFocus, cam.FocusPosition, "Clicking portrait while inspecting fogged enemy must NOT move camera to hidden enemy.");

                // Visible enemy at 25% HP with ZelretchSword gets cached, then upgrades Master in fog, then Rematch(buyTime: 0f) runs!
                var enemyMaster = sim.GetMaster(enemyHero);
                enemyHero.Position = new Vector2(-1300f, 0f);
                enemyHero.Health = 500f;
                Assert.IsTrue(sim.TryAddItem(enemyHero, ItemId.ZelretchSword));
                sim.Step();
                topBar.Update(sim, sim, ownHero);
                panel.Update(sim, ownHero, enemyHero, suppressTooltip: false, inspecting: true, inspectedVisible: true);
                Assert.IsTrue(root.Q("inventory-grid")[0].ClassListContains("filled"));
                panel.RefreshItemTooltipContent(0);
                string unupgradedDesc = root.Q<Label>(className: "tooltip-body").text;

                // Enemy walks into fog and upgrades Master: fogged cached item tooltip must NOT leak live MasterUpgraded text!
                enemyHero.Position = s1;
                enemyMaster.MasterUpgraded = true;
                panel.Update(sim, ownHero, enemyHero, suppressTooltip: false, inspecting: true, inspectedVisible: false);
                panel.RefreshItemTooltipContent(0);
                Assert.AreEqual(unupgradedDesc, root.Q<Label>(className: "tooltip-body").text,
                    "Fogged enemy item tooltip must not leak live MasterUpgraded state.");

                sim.Rematch(); // Even on an immediate Rematch with buyTime == 0f -> FreshMatchSeq increments!
                topBar.Update(sim, sim, ownHero);
                panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: false);

                Assert.IsFalse(root.Q("inventory-grid")[0].ClassListContains("filled"),
                    "Rematch with buyTime == 0f must clear cached enemy inventory in HeroPanel.");
                var enemyHpFill = root.Q("top-enemies").Q(className: "top-hp-fill");
                Assert.AreEqual(1f, enemyHpFill.style.scale.value.value.x, 0.01f,
                    "Rematch with buyTime == 0f must reset DuelTopBar LastVisibleHp scale to 1.0 (100%).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        static byte[] WriteSimState(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w, includeHistory: false);
            return ms.ToArray();
        }

        [Test]
        public void GameNet_SameTickPauseUnpauseAndControlSwitch_ApplyEvenAfterTickSnapshotWasAlreadyAssembled()
        {
            var server = new Simulation();
            var u0 = server.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var u1 = server.Spawn(1, new Vector2(300f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            for (int i = 0; i < 12; i++) server.Step(); // Even tick 12

            var client = new ClientPrediction();
            var assembler = new SnapshotAssembler();
            bool hasEpoch = false;
            byte clientEpoch = 0;
            long lastTick = -1;

            bool FeedAllChunks(byte[] stateBytes, int ownUnit, bool paused, sbyte pauseTeam, double now)
            {
                var chunks = SnapshotChunks.Split(stateBytes, 180);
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

            // 1) Normal even-tick snapshot 12 is assembled and applied first.
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: false, pauseTeam: -1, now: 0.2));
            Assert.AreEqual(12L, assembler.CompletedTick);
            Assert.IsFalse(client.World.Paused);

            // 2) F9 / disconnect pauses on the SAME even tick 12: must NOT be dropped by SnapshotAssembler!
            server.Paused = true;
            server.PauseTeam = 1;
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: true, pauseTeam: 1, now: 0.21),
                "Same-tick F9/disconnect pause must apply even when that tick's snapshot was already assembled.");
            Assert.IsTrue(client.World.Paused);
            Assert.AreEqual((sbyte)1, client.World.PauseTeam);

            // 3) F9 unpauses on the SAME tick 12: must apply immediately with 0 tick delay!
            server.Paused = false;
            server.PauseTeam = -1;
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u0.Id, paused: false, pauseTeam: -1, now: 3.5),
                "Same-tick unpause must apply immediately.");
            Assert.IsFalse(client.World.Paused);
            Assert.AreEqual((sbyte)-1, client.World.PauseTeam);

            // 4) Same-tick control switch across multi-chunk snapshot must reassemble and switch OwnUnitId.
            Assert.IsTrue(FeedAllChunks(WriteSimState(server), u1.Id, paused: false, pauseTeam: -1, now: 3.55));
            Assert.AreEqual(u1.Id, client.OwnUnitId);

            // 5) Odd-tick multi-chunk pause where chunk 1 is dropped by UDP must still apply ServerPaused on chunk 0 immediately!
            server.Step(); // Odd tick 13 (> lastTick = 12)
            server.Paused = true;
            server.PauseTeam = 0;
            var oddChunks = SnapshotChunks.Split(WriteSimState(server), 180);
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

            // 6) Even-tick splice where pre-pause chunk 1 (Paused=false in bytes) buffered before F9 paused and sent chunk 0 (ServerPaused=true):
            server.Paused = false; server.PauseTeam = -1;
            client.SetPaused(false);
            server.Step(); // Even tick 14
            var unpausedChunks14 = SnapshotChunks.Split(WriteSimState(server), 180);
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
            var pausedChunks14 = SnapshotChunks.Split(WriteSimState(server), 180);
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
                var chunks = SnapshotChunks.Split(stateBytes, 180);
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

            // Stream a few normal ticks first.
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }

            // Trigger Round 8 Event Briefing.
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

            // 1) Remote client clicks "Прочитал" -> same-tick newer Sequence updates remote client to 1/2!
            Assert.IsTrue(server.AcknowledgeEventBriefing(remoteHero));
            now += 0.5;
            Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)), "Same-tick briefing ack must apply on remote client.");
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.AcknowledgedCount);
            Assert.IsTrue(client.World.Rounds.EventBriefing.HasAcknowledged(remoteHero.Id));

            // 2) Stale/reordered older Sequence at the same tick must be ignored and never revert 1/2 back to 0/2!
            Assert.IsFalse(FeedSequencedChunks(initialBriefingBytes, initialBriefingSeq), "Older same-tick sequence must be rejected.");
            Assert.AreEqual(1, client.World.Rounds.EventBriefing.AcknowledgedCount);

            // 3) Host clicks "Прочитал" -> same-tick clear closes briefing on remote client and resumes advancing!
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

            // 4) Round 16: drop the same-tick clear packet completely; next tick must still unstick remote client!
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
            // Intentionally drop same-tick clear snapshot and advance server directly.
            for (int i = 0; i < 6; i++)
            {
                server.Step();
                now += Simulation.TickDt;
                Assert.IsTrue(FeedSequencedChunks(WriteSimState(server)));
                if (client.ShouldAdvanceRemote) client.Remote.Advance(now);
            }
            Assert.IsFalse(client.World.IsEventBriefingPaused);
            Assert.Greater(client.World.Tick, round16Tick);
        }

        [Test]
        public void HudMeshBuilder_AllPrimitivesEmitClockwiseFrontFacingTriangles_AndMinimapZonesNeverOverlapFuyuki()
        {
            // 1) Verify every triangle produced by HudMeshBuilder has CW winding (+2D cross product in Y-down UI Toolkit space)
            //    so capture-zone rings/arcs, base rings, minimap pings, and world beacons are never backface-culled.
            var mesh = new HudMeshBuilder(256, 768);
            mesh.AddLine(new UnityEngine.Vector2(10f, 20f), new UnityEngine.Vector2(80f, 35f), 2f, Color.white);
            mesh.AddPolyline(new[]
            {
                new UnityEngine.Vector2(0f, 0f),
                new UnityEngine.Vector2(40f, 10f),
                new UnityEngine.Vector2(60f, 50f),
                new UnityEngine.Vector2(10f, 60f),
            }, 0, 4, 2f, Color.cyan, closed: true);
            mesh.AddDisc(new UnityEngine.Vector2(50f, 50f), 14f, Color.green, segments: 16);
            mesh.AddRing(new UnityEngine.Vector2(50f, 50f), 18f, 1.8f, Color.yellow, segments: 24);
            mesh.AddArc(new UnityEngine.Vector2(50f, 50f), 18f, 1.6f, 0f, 22f, Color.white, segments: 2);
            mesh.AddArc(new UnityEngine.Vector2(50f, 50f), 18f, 1.6f, 180f, -22f, Color.white, segments: 2);
            mesh.AddRectOutline(new UnityEngine.Vector2(5f, 5f), 30f, 20f, 1.2f, Color.white);
            // Intentionally feed CCW triangle & quad to verify auto-normalization to CW.
            mesh.AddTriangle(new UnityEngine.Vector2(0f, 0f), new UnityEngine.Vector2(0f, 10f), new UnityEngine.Vector2(10f, 0f), Color.red, Color.red, Color.red);
            mesh.AddQuad(new UnityEngine.Vector2(0f, 0f), new UnityEngine.Vector2(0f, 10f), new UnityEngine.Vector2(10f, 10f), new UnityEngine.Vector2(10f, 0f), Color.blue, Color.blue, Color.blue, Color.blue);

            const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
            var verts = (Vertex[])typeof(HudMeshBuilder).GetField("verts", Priv).GetValue(mesh);
            var indices = (ushort[])typeof(HudMeshBuilder).GetField("indices", Priv).GetValue(mesh);
            int indexCount = (int)typeof(HudMeshBuilder).GetField("indexCount", Priv).GetValue(mesh);
            Assert.Greater(indexCount, 0);
            Assert.AreEqual(0, indexCount % 3);

            for (int i = 0; i < indexCount; i += 3)
            {
                var a = verts[indices[i]].position;
                var b = verts[indices[i + 1]].position;
                var c = verts[indices[i + 2]].position;
                float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                Assert.Greater(cross, 0f, $"Triangle #{i / 3} had non-CW winding ({cross}) and would be backface-culled by UI Toolkit.");
            }

            // 2) Verify northern Fuyuki coordinates (including top edge y=7232) stay in ArenaZone and NEVER jump to DuelZone.
            var extraBounds = new Dictionary<string, Rect>(StringComparer.Ordinal)
            {
                [MapWorld.SnowZone] = MapWorld.SnowZoneBounds,
                [MapWorld.DuelZone] = MapWorld.DuelZoneBounds,
                ["aotk"] = new Rect(-2016f, -6176f, 4608f, 3392f),
                ["ubw"] = new Rect(3936f, -6688f, 3904f, 3904f),
            };
            Assert.AreEqual(MapWorld.ArenaZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(0f, 5800f), extraBounds, false, true));
            Assert.AreEqual(MapWorld.ArenaZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(0f, 7232f), extraBounds, false, true));
            Assert.AreEqual(MapWorld.ArenaZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(-5000f, -1600f), extraBounds, false, true));
            Assert.AreEqual(MapWorld.DuelZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(0f, 10880f), extraBounds, false, true));
            Assert.AreEqual("duel_arena", HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(0f, 10880f), extraBounds, true, true));
            Assert.AreEqual(MapWorld.SnowZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(-5888f, -5120f), extraBounds, false, true));
            Assert.AreEqual(MapWorld.SnowZone, HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(-14080f, -5120f), extraBounds, false, true));
            Assert.AreEqual("ubw", HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(5888f, -4736f), extraBounds, false, true));
            Assert.AreEqual("aotk", HudMinimap.ResolveZoneForPoint(new UnityEngine.Vector2(288f, -4480f), extraBounds, false, true));
        }

        [Test]
        public void UnitViews_PrefabsWithoutAnimation_SpawnWardsAndMinesWithoutExceptionOrOrphanLeak()
        {
            var hostGo = new GameObject("UnitViewsWardTestHost");
            var fallbackGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackGo.SetActive(false);
            try
            {
                var net = hostGo.AddComponent<GameNet>();
                var views = hostGo.AddComponent<UnitViews>();
                typeof(UnitViews).GetField("unitModel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(views, fallbackGo);
                typeof(UnitViews).GetField("net", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(views, net);

                var server = new Simulation();
                var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Proto);
                var obs = server.Spawn(0, new Vector2(120f, 0f), 2f, 0f, Loadouts.WardObserver);
                obs.Kind = UnitKind.Ward;
                var sen = server.Spawn(0, new Vector2(240f, 0f), 2f, 0f, Loadouts.WardSentry);
                sen.Kind = UnitKind.Ward;
                var mine = server.Spawn(1, new Vector2(-200f, 0f), 100f, 0f, Loadouts.StrashilkaMine);
                mine.Kind = UnitKind.Summon;
                server.Step();

                var client = new ClientPrediction();
                client.OnSnapshot(WriteSimState(server), 0, hero.Id, 0.0);
                typeof(GameNet).GetProperty("Client").GetSetMethod(true).Invoke(net, new object[] { client });

                var updateMethod = typeof(UnitViews).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int f = 0; f < 4; f++)
                    Assert.DoesNotThrow(() => updateMethod.Invoke(views, null));

                Assert.AreEqual(4, views.transform.childCount, "Exactly 4 unit GameObjects should exist (zero orphan leaks).");

                // Simulate Play-exit order where a pooled child Transform was already destroyed before UnitViews.Update(client == null).
                UnityEngine.Object.DestroyImmediate(views.transform.GetChild(3).gameObject);
                typeof(GameNet).GetProperty("Client").GetSetMethod(true).Invoke(net, new object[] { null });
                Assert.DoesNotThrow(() => updateMethod.Invoke(views, null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fallbackGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void HeroPanelAndUnitBars_ResetFoggedStatCaches_HideEnemyMasterSeals_AndFreezeTrailsWhilePaused()
        {
            var uxml = Resources.Load<VisualTreeAsset>("Hud/GameHud");
            var root = uxml.CloneTree();
            var panel = new HeroPanel(root);

            var flags = new byte[64 * 64];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var sim = new Simulation { Nav = nav };
            var ownHero = sim.Spawn(0, new Vector2(-1500f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var ownMaster = sim.SpawnMaster(ownHero, Loadouts.Rin);
            var enemyHero = sim.Spawn(1, new Vector2(1500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemyMaster = sim.SpawnMaster(enemyHero, Loadouts.Rin);
            sim.Step();

            // 1) Render own hero, inspect unseen fogged enemy ("—"), then return to own hero: zero stuck "—" stats!
            panel.Update(sim, ownHero, ownHero, suppressTooltip: true);
            string expectedSpd = root.Q<Label>("stat-spd").text;
            string expectedTurn = root.Q<Label>("stat-turn").text;
            string expectedStr = root.Q<Label>("stat-str").text;
            Assert.AreNotEqual("—", expectedSpd);
            Assert.AreNotEqual("—", expectedTurn);

            panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: false);
            Assert.AreEqual("—", root.Q<Label>("stat-spd").text);
            Assert.AreEqual("—", root.Q<Label>("stat-turn").text);

            panel.Update(sim, ownHero, ownHero, suppressTooltip: true, inspecting: false, inspectedVisible: true);
            Assert.AreEqual(expectedStr, root.Q<Label>("stat-str").text, "stat-str must restore after fogged inspect.");
            Assert.AreEqual(expectedSpd, root.Q<Label>("stat-spd").text, "stat-spd must not stay stuck on '—'.");
            Assert.AreEqual(expectedTurn, root.Q<Label>("stat-turn").text, "stat-turn must not stay stuck on '—'.");

            // 2) Visible enemy Master while their Hero is in fog must NOT display "ПЕЧАТИ 7 / 7" (ZelretchSword leak),
            // whereas own Master DOES display its seal resource bar.
            enemyMaster.MasterState = MasterState.Active;
            enemyMaster.Position = new Vector2(-1300f, 0f);
            Assert.IsTrue(sim.IsVisibleToTeam(enemyMaster, ownHero.Team));
            Assert.IsFalse(sim.IsVisibleToTeam(enemyHero, ownHero.Team));

            panel.Update(sim, ownHero, enemyMaster, suppressTooltip: true, inspecting: true, inspectedVisible: true);
            Assert.AreEqual(DisplayStyle.None, root.Q("resource-bar").style.display.value,
                "Inspecting an enemy Master must never expose their Seal count or leak fogged Hero ZelretchSword (7/7).");

            panel.Update(sim, ownHero, ownMaster, suppressTooltip: true, inspecting: false, inspectedVisible: true);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("resource-bar").style.display.value);
            StringAssert.Contains("7 / 7", root.Q<Label>("resource-label").text);

            // Switching ResourceBarStyle when valTenths/maxTenths are equal (0 / 3 Seals <-> 0.0 / 3.0 Charge) must update resource-label prefix!
            ownMaster.MasterMana = 0;
            ownMaster.MasterMaxMana = 3;
            panel.Update(sim, ownHero, ownMaster, suppressTooltip: true, inspecting: false, inspectedVisible: true);
            StringAssert.StartsWith("ПЕЧАТИ", root.Q<Label>("resource-label").text);
            panel.Update(sim, ownHero, ownHero, suppressTooltip: true, inspecting: false, inspectedVisible: true);
            StringAssert.StartsWith("ЗАРЯД", root.Q<Label>("resource-label").text);

            // Enemy once-per-round IkkiF spent in fog must NOT leak "ИСП." when hideEnemyCd is active!
            Assert.IsTrue(sim.Apply(enemyHero, Order.Cast(4, enemyHero.Position))); // IkkiF (index 4, HUD slot 4)
            for (int t = 0; t < 10; t++) sim.Step();
            enemyHero.Position = new Vector2(-1300f, 0f);
            panel.Update(sim, ownHero, enemyHero, suppressTooltip: true, inspecting: true, inspectedVisible: true);
            var ikkiFSlot = root.Q(className: "abilities")[4];
            Assert.IsFalse(ikkiFSlot.ClassListContains("spent"), "Enemy once-per-round exhausted status must stay hidden when hideEnemyCd is true.");

            // 3) Damage trails on HeroPanel and UnitBars must freeze while world.Paused == true.
            var barsContainer = new VisualElement();
            var popupsContainer = new VisualElement();
            var unitBars = new UnitBars(barsContainer, popupsContainer);
            unitBars.SyncUnitBar(0, sim, sim, ownHero, ownHero, ownHero, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0.016f);
            panel.Update(sim, ownHero, ownHero, suppressTooltip: true);

            ownHero.Health = 800f;
            sim.Paused = true;
            panel.Update(sim, ownHero, ownHero, suppressTooltip: true);
            var trailField = typeof(HeroPanel).GetField("damageTrailFraction", BindingFlags.Instance | BindingFlags.NonPublic);
            float pausedTrail = (float)trailField.GetValue(panel);
            Assert.AreEqual(1f, pausedTrail, 0.001f, "HeroPanel damageTrailFraction must stay frozen while world.Paused == true.");

            unitBars.SyncUnitBar(0, sim, sim, ownHero, ownHero, ownHero, UnityEngine.Vector2.zero, showBars: true, showNumbers: true, dt: 0f);
            var barsList = (System.Collections.IList)typeof(UnitBars).GetField("bars", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(unitBars);
            var barTrailField = barsList[0].GetType().GetField("DamageTrail");
            Assert.AreEqual(1f, (float)barTrailField.GetValue(barsList[0]), 0.001f, "UnitBars DamageTrail must freeze when paused dt == 0.");
        }

        [Test]
        public void Wc3Textures_ParticleModelSamplers_MapSkyDirtyState_AndBlackMarketFit_StayClean()
        {
            // 1) Every imported WC3 .mdx (including bloodex2.mdx -> objects/spawnmodels/other/toonboom/toonsmokex) resolves cleanly.
            var mdxAssets = Resources.LoadAll<TextAsset>("wc3");
            Assert.IsNotEmpty(mdxAssets);
            foreach (var asset in mdxAssets)
            {
                var def = MdxDefinition.Parse(asset.name, asset.bytes);
                for (int t = 0; t < def.Textures.Count; t++)
                {
                    var texSlot = def.Textures[t];
                    if (texSlot.ReplaceableId != 0 || string.IsNullOrEmpty(texSlot.NormalizedStem)) continue;
                    var loaded = VfxLibrary.Wc3Texture(texSlot.NormalizedStem);
                    Assert.IsNotNull(loaded, $"Missing WC3 texture '{texSlot.NormalizedStem}' referenced by {asset.name}");
                }
            }

            // 2) UnityParticleModel attachment probe sampler cleans up HideAndDontSave GameObject and recreates on demand.
            var heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx");
            Assert.IsNotNull(heroPrefab);
            var upm = new UnityParticleModel(heroPrefab);
            Assert.IsTrue(upm.TryAttachment("attach_hitloc", 0, 0f, out _));
            UnityParticleModel.DisposeAllSamplers();
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                Assert.IsFalse(go.name.StartsWith("VFX attachment probe ", StringComparison.Ordinal), $"Leaked sampler probe: {go.name}");
            Assert.IsTrue(upm.TryAttachment("attach_hitloc", 0, 0.05f, out _));
            UnityParticleModel.DisposeAllSamplers();

            // 3) MapSky glow preset changes restore material values and clear Editor IsDirty state on clean assets.
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Maps/Fuyuki/Materials/fuyuki_lantern_glow.mat");
            if (glowMat != null && !EditorUtility.IsDirty(glowMat))
            {
                var skyGo = new GameObject("MapSkyDirtyTest");
                var dayPreset = ScriptableObject.CreateInstance<MapSkyPreset>();
                dayPreset.PresetName = "day";
                dayPreset.LampShare = 0f;
                var nightPreset = ScriptableObject.CreateInstance<MapSkyPreset>();
                nightPreset.PresetName = "night";
                nightPreset.LampShare = 1f;
                Color origEm = glowMat.GetColor("_EmissionColor");
                try
                {
                    var sky = skyGo.AddComponent<MapSky>();
                    sky.Configure(null, new[] { dayPreset, nightPreset }, new[]
                    {
                        new MapSky.GlowEntry
                        {
                            Material = glowMat,
                            UseShaderGlow = false,
                            DayEmission = origEm,
                            NightEmission = origEm + new Color(0.5f, 0.4f, 0.2f, 0f),
                        },
                    });
                    sky.ApplyImmediate(nightPreset);
                    Assert.IsFalse(EditorUtility.IsDirty(glowMat), "MapSky must not mark clean material assets IsDirty while active.");
                    skyGo.SetActive(false); // Triggers OnDisable -> RestoreMaterialGlow
                    Assert.AreEqual(origEm, glowMat.GetColor("_EmissionColor"));
                    Assert.IsFalse(EditorUtility.IsDirty(glowMat), "MapSky.RestoreMaterialGlow must not leave clean material assets IsDirty.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(skyGo);
                    UnityEngine.Object.DestroyImmediate(dayPreset);
                    UnityEngine.Object.DestroyImmediate(nightPreset);
                }
            }

            // 4) BlackMarketPanel scales 5-digit "$25,250" offers inside OfferTag (<= 41 px) so digits never touch '-' button.
            var container = new VisualElement();
            var tagFontField = typeof(BlackMarketPanel).GetField("TagFont", BindingFlags.NonPublic | BindingFlags.Static);
            var setBitmapMethod = typeof(BlackMarketPanel).GetMethod("SetBitmapText", BindingFlags.NonPublic | BindingFlags.Static);
            setBitmapMethod.Invoke(null, new object[] { container, tagFontField.GetValue(null), "$25,250", 41f });
            Assert.AreEqual(1, container.childCount);
            var glyphRow = container[0];
            float totalSpan = 0f;
            for (int i = 0; i < glyphRow.childCount; i++)
                totalSpan += glyphRow[i].style.marginLeft.value.value + glyphRow[i].style.width.value.value + glyphRow[i].style.marginRight.value.value;
            Assert.LessOrEqual(totalSpan, 41.05f, "5-digit Black Market bid must fit inside OfferTag without touching +/- buttons.");
        }

        [Test]
        public void FollowCameraAndPlayerInput_DestroyedMonoBehaviourReferences_NeverThrowOnFakeNull()
        {
            var hostGo = new GameObject("FakeNullHost");
            var deadHudGo = new GameObject("DeadHud");
            var deadViewsGo = new GameObject("DeadViews");
            try
            {
                var input = hostGo.AddComponent<PlayerInput>();
                var deadHud = deadHudGo.AddComponent<GameHud>();
                var deadViews = deadViewsGo.AddComponent<UnitViews>();
                typeof(PlayerInput).GetField("hud", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(input, deadHud);
                typeof(PlayerInput).GetField("views", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(input, deadViews);

                // Destroy deadHud & deadViews FIRST to produce real Unity Editor fake-null MonoBehaviour wrappers!
                UnityEngine.Object.DestroyImmediate(deadHudGo);
                deadHudGo = null;
                UnityEngine.Object.DestroyImmediate(deadViewsGo);
                deadViewsGo = null;
                Assert.IsFalse(ReferenceEquals(deadHud, null), "Destroyed MonoBehaviour in Editor must be a fake-null wrapper.");
                Assert.IsTrue(deadHud == null);

                var readPan = typeof(FollowCamera).GetMethod("ReadPanInput", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.DoesNotThrow(() => readPan.Invoke(null, new object[] { null, UnityEngine.InputSystem.Mouse.current, GameSettings.Current, deadHud }));

                // Disabling PlayerInput when GameHud & UnitViews were already destroyed on Play-exit must not touch fake-null objects.
                Assert.DoesNotThrow(() => hostGo.SetActive(false));
            }
            finally
            {
                if (deadHudGo != null) UnityEngine.Object.DestroyImmediate(deadHudGo);
                if (deadViewsGo != null) UnityEngine.Object.DestroyImmediate(deadViewsGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void StrashilkaBaitPose_OrientsAttachChestUpward_SoRaysRiseFromLid()
        {
            var mineGo = new GameObject("StrashilkaMinePoseTest");
            try
            {
                mineGo.transform.position = Vector3.zero;
                mineGo.transform.rotation = Quaternion.LookRotation(Vector3.back); // MINE_FACING = (0, -1, 0)
                mineGo.transform.localScale = Vector3.one * (1f / 1.5f);
                UnitViews.ComputeStrashilkaBaitPose(mineGo.transform, out var pos, out var rot);
                var cp = VfxPlayer.ToControlPoint(pos, rot);

                Assert.Greater(cp.Forward.Z, 0.99f, "attach_chest +X must point upward (+Z in Source).");
                Assert.Greater(pos.y, 1.0f, "attach_chest sits near the chest lid seam, not below the mesh.");

                var def = VfxLibrary.Definition("particles/main/items/strashilka/strashilka_bait.vpcf");
                Assert.IsNotNull(def);
                var sys = new Fbt.Vfx.ParticleSystem(def, 5);
                sys.SetControlPoint(0, cp);
                for (int f = 0; f < 10; f++) sys.Step(1f / 60f);

                var rays = sys.Children[0];
                Assert.Greater(rays.Particles.Count, 0);
                var positions = rays.Particles.Vectors(Fbt.Vfx.Field.Position);
                var previous = rays.Particles.Vectors(Fbt.Vfx.Field.PositionPrevious);
                float avgDz = 0f;
                for (int i = 0; i < rays.Particles.Count; i++) avgDz += positions[i].Z - previous[i].Z;
                avgDz /= rays.Particles.Count;
                Assert.Less(avgDz, -5f, "Negative Z velocity makes RenderTrails stretch bright spotlight beams upward out of the lid.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mineGo);
            }
        }

        [Test]
        public void VfxSoundPlayer_ResolvesAllRenderSoundEventsToAudioClips()
        {
            string[] events =
            {
                "Waitingforplayers_Boost_Hit",
                "DanteClock.Tok",
                "DanteClock.Tick",
                "n_creep_HarpyStorm.ChainLighting",
            };
            for (int i = 0; i < events.Length; i++)
            {
                var clip = VfxSoundPlayer.ResolveClip(events[i], out float vol);
                Assert.IsNotNull(clip, $"Missing AudioClip for RenderSound event {events[i]}");
                Assert.Greater(vol, 0f);
            }
        }

        [Test]
        public void VfxLibrary_ResolvesAllProjectedDecalMaterialsAndTextures()
        {
            Assert.IsNotNull(Shader.Find("Fbt/ParticleProjected"), "Missing Fbt/ParticleProjected shader");

            var specs = new (string vmat, string colorTex, string maskTex)[]
            {
                ("materials/particle/groundcracks_light_2_add_projected.vmat", "materials/particle/groundcracks_light_2_color.png", "materials/particle/groundcracks_light_2_d70fc754_trans.png"),
                ("materials/particle/particle_modulate_01_projected.vmat", "materials/particle/particle_modulate_01_color.png", "materials/particle/particle_modulate_01_c6b6697e_trans.png"),
                ("materials/particle/particle_modulate_04_projected.vmat", "materials/particle/particle_modulate_04_color.png", "materials/particle/particle_modulate_04_5ee6316f_trans.png"),
                ("materials/particle/particle_ring_aoe_default_add_projected.vmat", "materials/particle/particle_ring_aoe_default_color.png", "materials/particle/particle_ring_aoe_default_29ad9ecd_trans.png"),
                ("materials/particle/blood_decal/blood_splatter2_projected.vmat", "materials/particle/blood_decal/blood_splatter2_color.png", "materials/particle/blood_decal/blood_splatter2_691d8528_trans.png"),
                ("materials/particle/blood_decal/blood_splatter4_desat_projected.vmat", "materials/particle/blood_decal/blood_splatter4_desat_color.png", "materials/particle/blood_decal/blood_splatter4_desat_8a68ed98_trans.png"),
                ("materials/particle/ground/ground_crack_shatter_proj.vmat", "materials/particle/ground/ground_crack_shatter_color.png", "materials/particle/ground/ground_crack_shatter_94afba18_trans.png"),
                ("particles/main/heroes/ikki/ikki_g/ikki_g_red_world.vmat", "particles/main/heroes/ikki/ikki_g/ikki_g_red_world.png", null),
            };
            for (int i = 0; i < specs.Length; i++)
            {
                var (vmat, colorTex, maskTex) = specs[i];
                Assert.IsNotNull(VfxLibrary.Vmat(vmat), $"Missing imported decal vmat {vmat}");
                Assert.IsNotNull(VfxLibrary.MaterialTexture(colorTex), $"Missing decal color texture {colorTex}");
                if (maskTex != null)
                    Assert.IsNotNull(VfxLibrary.MaterialTexture(maskTex), $"Missing decal mask texture {maskTex}");
            }
        }

        [Test]
        public void UnitViews_DeadUnitsStayVisibleInSightAndRespectFog()
        {
            var flags = new byte[64 * 64];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            var sim = new Simulation { Nav = nav };
            var ownHero = sim.Spawn(0, new Vector2(-1500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var nearEnemy = sim.Spawn(1, new Vector2(-1200f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var farEnemy = sim.Spawn(1, new Vector2(1500f, 0f), 2000f, 300f, Loadouts.Vespa);

            // Kill both enemies: near enemy dies in sight, far enemy dies in fog.
            sim.ApplyDamage(ownHero, nearEnemy, 5000f);
            sim.ApplyDamage(ownHero, farEnemy, 5000f);
            Assert.IsFalse(nearEnemy.IsAlive);
            Assert.IsFalse(farEnemy.IsAlive);

            // Core IsVisibleToTeam stays false for dead units (targeting/combat contract), while View keeps visible corpses rendered.
            Assert.IsFalse(sim.IsVisibleToTeam(nearEnemy, ownHero.Team));
            Assert.IsTrue(UnitViews.IsUnitVisibleInView(sim, nearEnemy, nearEnemy, ownHero),
                "Enemy killed in team sight must remain visible to play its death animation.");
            Assert.IsFalse(UnitViews.IsUnitVisibleInView(sim, farEnemy, farEnemy, ownHero),
                "Enemy killed in fog of war must stay hidden.");

            // Own hero death remains visible to self even with no alive team vision left.
            sim.ApplyDamage(farEnemy, ownHero, 5000f);
            Assert.IsFalse(ownHero.IsAlive);
            Assert.IsTrue(UnitViews.IsUnitVisibleInView(sim, ownHero, ownHero, ownHero),
                "Own dead hero must remain visible to play its death animation.");
        }

        [TestCase("Assets/Art/Heroes/Ikki/htyh2222.fbx", "death")]
        [TestCase("Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx", "death")]
        [TestCase("Assets/Art/Heroes/Vespa/vespa.fbx", "lancer2_death")]
        public void UnitViews_SyncDeathAnimation_PlaysFromStartRepeatsOnSecondDeathAndClampsOnResync(
            string fbxPath, string expectedClip)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Assert.IsNotNull(prefab, "Missing prefab: " + fbxPath);
            var inst = UnityEngine.Object.Instantiate(prefab);
            inst.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var anim = inst.GetComponent<Animation>();
                var bg = inst.AddComponent<Bodygroups>();
                bg.Init(inst.GetComponentsInChildren<UnityEngine.Renderer>(true));
                var fades = inst.GetComponent<ClipFades>();

                // 1. Fresh death plays from frame 0 with ClampForever.
                string clip = "stand";
                float deathElapsed = -1f;
                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: true, stopPlayback: false, wasResync: false, worldPaused: false, dt: 0.016f, rate: 1f);
                Assert.AreEqual(expectedClip, clip);
                var st = anim[expectedClip];
                Assert.IsNotNull(st);
                Assert.AreEqual(WrapMode.ClampForever, st.wrapMode);
                Assert.LessOrEqual(st.time, 0.01f, "Fresh death must start at frame 0.");
                Assert.Greater(st.length, 0.5f);

                // Simulate reaching end of death clip, then reviving, then dying a second time.
                st.time = st.length;
                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: false, stopPlayback: false, wasResync: false, worldPaused: false, dt: 0.016f, rate: 1f);
                Assert.Less(deathElapsed, 0f);
                clip = "stand";

                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: true, stopPlayback: false, wasResync: false, worldPaused: false, dt: 0.016f, rate: 1f);
                Assert.AreEqual(expectedClip, clip);
                Assert.LessOrEqual(st.time, 0.01f, "Second death after revive must restart from frame 0.");

                // 2. Resync while already dead jumps straight to final corpse pose without replaying.
                clip = null;
                deathElapsed = -1f;
                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: true, stopPlayback: false, wasResync: true, worldPaused: false, dt: 0.016f, rate: 1f);
                Assert.AreEqual(expectedClip, clip);
                Assert.AreEqual(st.length, st.time, 0.01f, "Resync on already-dead unit must clamp to final corpse pose.");

                // 3. Dying in fog then revealing later clamps to elapsed time instead of replaying from 0.
                clip = null;
                deathElapsed = -1f;
                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: true, stopPlayback: true, wasResync: false, worldPaused: false, dt: 5f, rate: 1f);
                Assert.IsNull(clip);
                UnitViews.SyncDeathAnimation(anim, bg, fades, ref clip, ref deathElapsed,
                    dead: true, stopPlayback: false, wasResync: false, worldPaused: false, dt: 0.016f, rate: 1f);
                Assert.AreEqual(expectedClip, clip);
                Assert.AreEqual(st.length, st.time, 0.01f, "Corpse revealed after dying in fog must appear already fallen.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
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

            // 1. Two different items within 0.5 s retention window (GuardCharm + FatePig) must each fire once across frames.
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.GuardCharm));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.FatePig));
            sim.Step();
            Assert.IsTrue(sim.UseItem(hero, 0)); // GuardCharm
            var f1 = Poll(filter, sim.Events, sim.Tick, hero.Id);
            Assert.AreEqual(1, f1.Count);
            Assert.AreEqual((int)ItemId.GuardCharm, f1[0].AbilityIndex);

            for (int t = 0; t < 4; t++) sim.Step();
            Assert.IsTrue(sim.UseItem(hero, 1, new Vector2(400f, 0f))); // FatePig while GuardCharm event is still retained
            var f2 = Poll(filter, sim.Events, sim.Tick, hero.Id);
            Assert.AreEqual(1, f2.Count, "FatePig spawn must fire once, without re-triggering retained GuardCharm.");
            Assert.AreEqual((int)ItemId.FatePig, f2[0].AbilityIndex);

            for (int frame = 0; frame < 10; frame++)
            {
                sim.Step();
                Assert.AreEqual(0, Poll(filter, sim.Events, sim.Tick, hero.Id).Count,
                    "Subsequent frames while both ItemUse events remain retained must not replay sounds.");
            }

            // 2. Server reconciliation shifting ItemUse / ItemEffect backward by 1 tick or forward by 2 ticks with new Ids must not duplicate.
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
            Assert.AreEqual(0, Poll(filterRecon, reconBack, 107, 0).Count,
                "1-tick backward reconciliation must not replay FatePig summon or explosion.");
            var reconFwd = new List<SimEvent>
            {
                new SimEvent(92, 106, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(93, 108, 0, SimEventKind.ItemEffect, (int)ItemId.FatePig),
            };
            Assert.AreEqual(0, Poll(filterRecon, reconFwd, 108, 0).Count,
                "Small forward reconciliation must not replay FatePig summon or explosion.");

            // 3. Two rapid casts of the SAME item (WTF / multi-charge) within retention window both fire once and never spam.
            var filterWtf = new PredictedEventFilter();
            var firstCast = new List<SimEvent> { new SimEvent(1, 200, 0, SimEventKind.ItemUse, (int)ItemId.FatePig) };
            Assert.AreEqual(1, Poll(filterWtf, firstCast, 200, 0).Count);
            var secondCast = new List<SimEvent>
            {
                new SimEvent(1, 200, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(2, 202, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
            };
            Assert.AreEqual(1, Poll(filterWtf, secondCast, 202, 0).Count, "Second rapid FatePig cast must still fire once.");
            Assert.AreEqual(0, Poll(filterWtf, secondCast, 203, 0).Count, "Rapid same-item pair must not replay on next frame.");
            var reconBoth = new List<SimEvent>
            {
                new SimEvent(50, 199, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(51, 201, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
            };
            Assert.AreEqual(0, Poll(filterWtf, reconBoth, 203, 0).Count, "Reconciling both rapid casts must not duplicate either.");

            // 4. MarkSeen must suppress already-retained ItemUse/ItemEffect/Blink/Defense/Parry/Relic events even across resync shifts.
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
            Assert.AreEqual(0, Poll(filterMark, existing, 310, 0).Count,
                "MarkSeen must suppress all retained events on the same Update frame.");
            var shiftedAfterMark = new List<SimEvent>
            {
                new SimEvent(70, 299, 0, SimEventKind.ItemUse, (int)ItemId.FatePig),
                new SimEvent(71, 304, 0, SimEventKind.Blink),
            };
            Assert.AreEqual(0, Poll(filterMark, shiftedAfterMark, 311, 0).Count,
                "Reconciled events already present during MarkSeen must stay suppressed.");
        }
    }
}
