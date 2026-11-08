using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    // shortcut: capsule placeholders until real models (roadmap step 4).
    public sealed class UnitViews : MonoBehaviour
    {
        sealed class Entry
        {
            public Transform Transform;
            public Renderer Renderer;
        }

        [SerializeField] GameNet net;

        readonly List<Entry> entries = new List<Entry>();
        // Own unit: predicted, smoothing hides per-tick steps and corrections.
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        // Others: server snapshots, slightly in the past, adaptive delay.
        readonly RemoteInterpolation remote = new RemoteInterpolation();
        MaterialPropertyBlock block;
        ClientPrediction boundClient;

        /// <summary>Current interpolation delay for other units, in milliseconds.</summary>
        public double RemoteDelayMs => remote.DelayTicks * Simulation.TickDt * 1000.0;

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            net.ClientTicked += OnClientTicked;
            net.SnapshotApplied += OnSnapshotApplied;
        }

        void OnDisable()
        {
            net.ClientTicked -= OnClientTicked;
            net.SnapshotApplied -= OnSnapshotApplied;
            Bind(null);
        }

        void OnClientTicked()
        {
            Bind(net.Client);
            smoothing.OnTick(net.Client.World);
        }

        void OnSnapshotApplied()
        {
            Bind(net.Client);
            smoothing.OnCorrected(net.Client.World);
        }

        void Update()
        {
            var client = net.Client;
            foreach (var e in entries) e.Transform.gameObject.SetActive(client != null);
            if (client == null) return;
            Bind(client);

            smoothing.Decay(Time.deltaTime);
            remote.Advance(Time.realtimeSinceStartupAsDouble);
            float t = (float)net.Network.TimeManager.GetTickPercentAsDouble();
            var world = client.World;
            while (entries.Count < world.Units.Count) entries.Add(Create(entries.Count));

            for (int i = 0; i < world.Units.Count; i++)
            {
                var unit = world.Units[i];
                var e = entries[i];
                bool own = unit.Id == client.OwnUnitId;
                bool drawn = own
                    ? smoothing.TryGetPosition(unit.Id, t, out var p)
                    : remote.TryGetPosition(unit.Id, out p);
                e.Transform.position = Ground(drawn ? p : unit.Position);

                Color color = !unit.IsAlive ? Color.gray
                    : unit.IsStunned ? Color.yellow
                    : own ? new Color(0.2f, 0.8f, 0.3f)
                    : new Color(0.85f, 0.25f, 0.2f);
                block.SetColor("_BaseColor", color);
                e.Renderer.SetPropertyBlock(block);
            }
        }

        // A new connection starts a new world: drop state from the old one.
        void Bind(ClientPrediction client)
        {
            if (client == boundClient) return;
            if (boundClient != null) boundClient.Restored -= OnRestored;
            boundClient = client;
            if (client != null) client.Restored += OnRestored;
            smoothing.Clear();
            remote.Clear();
        }

        void OnRestored(Simulation serverState) =>
            remote.Record(serverState, boundClient.OwnUnitId, Time.realtimeSinceStartupAsDouble);

        static Vector3 Ground(System.Numerics.Vector2 p) => WorldScale.ToWorld(p) + Vector3.up;

        Entry Create(int id)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = $"Unit {id}";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            return new Entry { Transform = go.transform, Renderer = go.GetComponent<Renderer>() };
        }
    }
}
