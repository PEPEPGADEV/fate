using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    // shortcut: every unit uses one model; pick it per hero once heroes exist (roadmap step 6).
    public sealed class UnitViews : MonoBehaviour
    {
        sealed class Entry
        {
            public Transform Transform;
            public Animation Animation;
            public Renderer Ring;
            public string Clip;
        }

        // Drawn speed above which the run clip plays, m/s.
        const float RunThreshold = 0.3f;
        const float TurnDegreesPerSecond = 1080f;
        const float CrossFade = 0.15f;
        const float RingDiameter = 1.2f;

        static readonly Color OwnColor = new Color(0.2f, 0.8f, 0.3f);
        static readonly Color EnemyColor = new Color(0.85f, 0.25f, 0.2f);
        static readonly Color StunColor = Color.yellow;
        static readonly Color DeadColor = Color.gray;

        [SerializeField] GameNet net;
        [SerializeField] GameObject unitModel;

        readonly List<Entry> entries = new List<Entry>();
        // Own unit: predicted, smoothing hides per-tick steps and corrections.
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        // Others: server snapshots, slightly in the past, adaptive delay.
        readonly RemoteInterpolation remote = new RemoteInterpolation();
        ClientPrediction boundClient;
        MaterialPropertyBlock block;

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }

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
            Own = null;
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
                var pos = WorldScale.ToWorld(drawn ? p : unit.Position);
                var delta = pos - e.Transform.position;
                e.Transform.position = pos;

                float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
                if (unit.IsAlive && delta.sqrMagnitude > 1e-8f)
                    e.Transform.rotation = Quaternion.RotateTowards(e.Transform.rotation,
                        Quaternion.LookRotation(delta), TurnDegreesPerSecond * Time.deltaTime);

                // shortcut: clips named as in htyh2222.vmdl; map per hero once heroes have data.
                Play(e, !unit.IsAlive ? "death"
                    : unit.Dash != null ? "spell_one"
                    : speed > RunThreshold ? "walk"
                    : "stand");

                if (own) Own = e.Transform;
                block.SetColor("_BaseColor", !unit.IsAlive ? DeadColor
                    : unit.IsStunned ? StunColor
                    : own ? OwnColor
                    : EnemyColor);
                e.Ring.SetPropertyBlock(block);
            }
        }

        static void Play(Entry e, string clip)
        {
            if (e.Clip == clip || e.Animation == null || e.Animation[clip] == null) return;
            e.Clip = clip;
            e.Animation.CrossFade(clip, CrossFade);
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

        Entry Create(int id)
        {
            var go = Instantiate(unitModel, transform);
            go.name = $"Unit {id}";
            go.AddComponent<Bodygroups>();
            var anim = go.GetComponent<Animation>();

            // Ground ring: team and state at a glance (own, enemy, stunned, dead).
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ring.transform.localScale = new Vector3(RingDiameter, 0.005f, RingDiameter);
            var ringRenderer = ring.GetComponent<Renderer>();
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            return new Entry { Transform = go.transform, Animation = anim, Ring = ringRenderer };
        }
    }
}
