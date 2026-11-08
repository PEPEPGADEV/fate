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
            public ClipFades Fades;
            public Renderer Ring;
            public string Clip;
            // Cast events already shown (Unit.LastCastTick / LastExecuteTick), and the cast clip's end time.
            public long SeenCast, SeenExecute;
            public int SeenCastAbility = -1, SeenExecuteAbility = -1;
            public float ActionUntil;
            public bool Resync;
        }

        // Drawn speed above which the run clip plays, m/s.
        const float RunThreshold = 0.3f;
        // Only smooths the drawn turn: the facing itself turns in Core at the hero's turn rate.
        const float TurnDegreesPerSecond = 1440f;
        // Blend for a model without ClipFades (not imported from a vmdl).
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
            while (entries.Count < world.Units.Count) entries.Add(Create(entries.Count, world.Units[entries.Count]));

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
                if (unit.IsAlive)
                    e.Transform.rotation = Quaternion.RotateTowards(e.Transform.rotation,
                        Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y)), TurnDegreesPerSecond * Time.deltaTime);

                if (e.Resync) { e.SeenCast = unit.LastCastTick; e.SeenExecute = unit.LastExecuteTick; e.SeenCastAbility = unit.LastCastAbility; e.SeenExecuteAbility = unit.LastExecuteAbility; e.Resync = false; }
                ShowCastEvents(e, unit);
                // A cast ended without completing (stun, death) drops its clip at once.
                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick;
                bool acting = unit.IsAlive && !unit.IsStunned && !interrupted && Time.time < e.ActionUntil;
                // shortcut: clips named as in htyh2222.vmdl; map per hero once heroes have data.
                if (!acting)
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

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit. Re-simulated predictions repeat the same ticks, so each shows once.
        /// </summary>
        // shortcut: a cast the server later rejects (mispredicted) still shows its clip and effect.
        static void ShowCastEvents(Entry e, Unit unit)
        {
            if (IsNew(unit, unit.LastCastAbility, unit.LastCastTick, ref e.SeenCastAbility, ref e.SeenCast))
            {
                var visual = Visual(unit, unit.LastCastAbility);
                var state = visual != null && e.Animation != null ? e.Animation[visual.Clip] : null;
                if (state != null)
                {
                    var ability = unit.Abilities[unit.LastCastAbility];
                    state.speed = visual.Rate * unit.TimeScale;
                    state.time = 0f;
                    e.Animation.CrossFade(visual.Clip, Fade(e));
                    e.Clip = visual.Clip;
                    e.ActionUntil = Time.time + (ability.CastTime + visual.Tail) / unit.TimeScale;
                }
            }
            if (IsNew(unit, unit.LastExecuteAbility, unit.LastExecuteTick, ref e.SeenExecuteAbility, ref e.SeenExecute))
            {
                var visual = Visual(unit, unit.LastExecuteAbility);
                if (visual?.Effect == null) return;
                var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                var effect = VfxPlayer.Play(visual.Effect, e.Transform.position, Quaternion.LookRotation(facing));
                if (effect != null) visual.SetControlPoints?.Invoke(effect, unit);
            }
        }


        // A later tick of the same ability closer than it can recast is the shown event re-predicted on a
        // shifted client timeline (connection start, jitter): moved, not repeated.
        static bool IsNew(Unit unit, int ability, long tick, ref int seenAbility, ref long seenTick)
        {
            if (tick <= seenTick) return false;
            bool shifted = ability == seenAbility && seenTick >= 0 && ability >= 0 && ability < unit.Abilities.Count
                && tick - seenTick < unit.Abilities[ability].MinRecastTicks(unit.TimeScale);
            seenAbility = ability;
            seenTick = tick;
            return !shifted;
        }

        // Blend time of a switch: the outgoing clip's vmdl fade_out_time.
        static float Fade(Entry e) => e.Fades != null && e.Clip != null ? e.Fades.FadeOut(e.Clip) : CrossFade;

        static AbilityVisual Visual(Unit unit, int index) =>
            index >= 0 && index < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[index]) : null;

        static void Play(Entry e, string clip)
        {
            if (e.Clip == clip || e.Animation == null || e.Animation[clip] == null) return;
            float fade = Fade(e);
            e.Clip = clip;
            e.Animation[clip].speed = 1f;
            e.Animation.CrossFade(clip, fade);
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
            foreach (var e in entries) e.Resync = true;
        }

        void OnRestored(Simulation serverState) =>
            remote.Record(serverState, boundClient.OwnUnitId, Time.realtimeSinceStartupAsDouble);

        Entry Create(int id, Unit unit)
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

            // Casts from before this client joined are not replayed.
            return new Entry { Transform = go.transform, Animation = anim, Fades = go.GetComponent<ClipFades>(), Ring = ringRenderer, SeenCast = unit.LastCastTick, SeenExecute = unit.LastExecuteTick, SeenCastAbility = unit.LastCastAbility, SeenExecuteAbility = unit.LastExecuteAbility };
        }
    }
}
