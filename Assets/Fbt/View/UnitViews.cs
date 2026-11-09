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
            public Renderer[] Renderers;
            public bool Hidden;
            public string Clip;
            // Cast events already shown (Unit.LastCastTick / LastExecuteTick), and the cast clip's end time.
            public long SeenCast, SeenExecute;
            public int SeenCastAbility = -1, SeenExecuteAbility = -1;
            // Dash end and parry events already shown (Unit.LastDashEndTick / LastParriedTick).
            public long SeenDashEnd, SeenParry;
            public int SeenDashAbility = -1;
            // Combat Boost blink already shown (Unit.LastBlinkTick) and the effect kept while the boost lasts.
            public long SeenBlink;
            public VfxPlayer.Effect BoostFx;
            public float ActionUntil;
            // After ActionUntil the clip plays on at this rate until an order or its end; negative: none.
            public float PlayOutRate = -1f;
            public bool PlayingOut;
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

        // A parry burst within this many seconds of the last is the same one on a shifted client timeline.
        const float ParryRepeatSeconds = 0.3f;

        readonly List<Entry> entries = new List<Entry>();
        // Effects whose CP0 follows a unit (PATTACH_ABSORIGIN_FOLLOW).
        readonly List<(VfxPlayer.Effect effect, Transform at)> follows = new List<(VfxPlayer.Effect, Transform)>();
        // Own unit: predicted, smoothing hides per-tick steps and corrections.
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        ClientPrediction boundClient;
        MaterialPropertyBlock block;

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }

        /// <summary>Drawn transform of a unit by id, null if none; hidden is true for an invisible enemy.</summary>
        public Transform Drawn(int unitId, out bool hidden)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            hidden = e != null && (e.Hidden || !e.Transform.gameObject.activeSelf);
            return e?.Transform;
        }

        /// <summary>Current interpolation delay for other units, in milliseconds.</summary>
        public double RemoteDelayMs => (boundClient?.Remote.DelayTicks ?? 0) * Simulation.TickDt * 1000.0;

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
            // Others: server snapshots, slightly in the past, adaptive delay (advanced by GameNet each frame).
            var remote = client.Remote;
            float t = (float)net.Network.TimeManager.GetTickPercentAsDouble();
            var world = client.World;
            while (entries.Count < world.Units.Count) entries.Add(Create(entries.Count));
            var ownUnit = world.GetUnit(client.OwnUnitId);

            for (int i = 0; i < world.Units.Count; i++)
            {
                var e = entries[i];
                bool own = world.Units[i].Id == client.OwnUnitId;
                // Others are drawn whole from the server state at their interpolated tick: position, events, clip and
                // facing on one timeline. (The predicted mirror runs them a round trip ahead of where they are drawn.)
                var unit = own ? world.Units[i] : remote.World.GetUnit(world.Units[i].Id);
                if (unit == null)
                {
                    e.Transform.gameObject.SetActive(false);
                    e.Resync = true;
                    continue;
                }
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

                if (e.Resync) { MarkSeen(e, unit); e.Resync = false; }
                ShowCastEvents(e, unit, own);
                // A cast ended without completing (stun, death) drops its clip at once.
                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick;
                bool acting = unit.IsAlive && !unit.IsStunned && !interrupted && (Time.time < e.ActionUntil || PlayOut(e, unit));
                // shortcut: clips named as in htyh2222.vmdl; map per hero once heroes have data.
                if (!acting)
                    Play(e, !unit.IsAlive ? "death"
                        : unit.Dash != null ? "spell_one"
                        : speed > RunThreshold ? "walk"
                        : "stand");

                FreezeDashClip(e, unit);

                if (own) Own = e.Transform;
                // Lua modifier_custom_invisible: enemies do not see the unit.
                // shortcut: allies see it as usual; Dota draws it translucent for them.
                bool hidden = unit.IsInvisible && ownUnit != null && unit.Team != ownUnit.Team;
                if (hidden != e.Hidden)
                {
                    e.Hidden = hidden;
                    foreach (var r in e.Renderers) if (r != null) r.enabled = !hidden;
                }
                block.SetColor("_BaseColor", !unit.IsAlive ? DeadColor
                    : unit.IsStunned ? StunColor
                    : own ? OwnColor
                    : EnemyColor);
                e.Ring.SetPropertyBlock(block);
            }

            DrawProjectiles(world, t, ownProjectiles, client.OwnUnitId, own: true);
            DrawProjectiles(remote.World, remote.TicksPastWorld, remoteProjectiles, client.OwnUnitId, own: false);

            for (int i = follows.Count - 1; i >= 0; i--)
            {
                var (effect, at) = follows[i];
                if (!effect.IsAlive || at == null) follows.RemoveAt(i);
                else effect.SetControlPoint(0, at.position, at.rotation);
            }
        }

        static void MarkSeen(Entry e, Unit unit)
        {
            e.SeenCast = unit.LastCastTick;
            e.SeenExecute = unit.LastExecuteTick;
            e.SeenCastAbility = unit.LastCastAbility;
            e.SeenExecuteAbility = unit.LastExecuteAbility;
            e.SeenDashEnd = unit.LastDashEndTick;
            e.SeenDashAbility = unit.LastDashAbility;
            e.SeenParry = unit.LastParriedTick;
            e.SeenBlink = unit.LastBlinkTick;
        }

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit. Re-simulated predictions repeat the same ticks, so each shows once.
        /// </summary>
        // shortcut: a cast the server later rejects (mispredicted) still shows its clip and effect.
        void ShowCastEvents(Entry e, Unit unit, bool own)
        {
            if (IsNew(unit, unit.LastCastAbility, unit.LastCastTick, ref e.SeenCastAbility, ref e.SeenCast))
            {
                var visual = Visual(unit, unit.LastCastAbility);
                if (visual?.Clip != null && PlayFromStart(e, visual.Clip, visual.Rate * unit.TimeScale))
                {
                    e.ActionUntil = Time.time + (unit.Abilities[unit.LastCastAbility].CastTimeFor(unit) + visual.Tail) / unit.TimeScale;
                    e.PlayOutRate = visual.PlayOutRate;
                }
            }
            if (IsNew(unit, unit.LastExecuteAbility, unit.LastExecuteTick, ref e.SeenExecuteAbility, ref e.SeenExecute))
            {
                var visual = Visual(unit, unit.LastExecuteAbility);
                if (visual?.Effect != null) Spawn(e, unit, visual.Effect, visual.EffectFollows, visual.SetControlPoints, visual.EffectAhead);
                if (own && visual != null && visual.Shake > 0f) FollowCamera.Shake(visual.Shake, visual.ShakeSeconds);
                // The dash clip runs until the dash end event below.
                if (visual?.DashClip != null && unit.Dash != null && PlayFromStart(e, visual.DashClip, visual.DashRate * unit.TimeScale))
                    e.ActionUntil = float.MaxValue;
            }
            if (IsNew(unit, unit.LastDashAbility, unit.LastDashEndTick, ref e.SeenDashAbility, ref e.SeenDashEnd))
            {
                var visual = Visual(unit, unit.LastDashAbility);
                bool finished = unit.LastDashEnd == DashEnd.Completed || unit.LastDashEnd == DashEnd.Hit;
                if (visual?.DashClip != null && e.Clip == visual.DashClip)
                {
                    if (finished && unit.IsAlive)
                    {
                        e.Animation[visual.DashClip].speed = visual.RecoveryRate * unit.TimeScale;
                        e.ActionUntil = Time.time + visual.RecoveryLock / unit.TimeScale;
                        e.PlayOutRate = visual.PlayOutRate;
                    }
                    else e.ActionUntil = 0f;
                }
                if (unit.LastDashEnd == DashEnd.Hit && visual?.HitEffect != null) Spawn(e, unit, visual.HitEffect, true, null);
                if (finished && visual?.FinishEffect != null) Spawn(e, unit, visual.FinishEffect, false, visual.SetFinishControlPoints);
                if (finished && own && visual != null && visual.FinishShake > 0f) FollowCamera.Shake(visual.FinishShake, visual.FinishShakeSeconds);
            }
            if (unit.LastParriedTick > e.SeenParry)
            {
                bool shifted = e.SeenParry >= 0 && unit.LastParriedTick - e.SeenParry < ParryRepeatSeconds / Simulation.TickDt;
                e.SeenParry = unit.LastParriedTick;
                if (!shifted) Spawn(e, unit, AbilityVisual.ParryEffect, false, null);
            }
            var boostLook = AbilityVisual.BoostOf(unit);
            if (unit.LastBlinkTick > e.SeenBlink)
            {
                e.SeenBlink = unit.LastBlinkTick;
                if (boostLook?.BlinkEffect != null)
                {
                    var from = WorldScale.ToWorld(unit.LastBlinkFrom);
                    var away = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    VfxPlayer.Play(boostLook.BlinkEffect, from, Quaternion.LookRotation(away));
                }
            }
            bool boosted = CombatBoostModifier.Of(unit) != null;
            if (boosted && e.BoostFx == null && boostLook?.BoostEffect != null)
            {
                e.BoostFx = VfxPlayer.Play(boostLook.BoostEffect, e.Transform.position, e.Transform.rotation);
                if (e.BoostFx != null) follows.Add((e.BoostFx, e.Transform));
            }
            else if (!boosted && e.BoostFx != null)
            {
                if (e.BoostFx.IsAlive) e.BoostFx.Stop();
                e.BoostFx = null;
            }
            // A dash that ends without an event the view saw (resync) must not hold its clip forever.
            if (e.ActionUntil == float.MaxValue && unit.Dash == null) e.ActionUntil = 0f;
        }

        sealed class ProjectileView
        {
            public VfxPlayer.Effect Effect;
            public bool NearEnd, Seen;
        }

        // Separate maps: ids are the same counter in both worlds, a round trip apart, so they can collide.
        readonly Dictionary<int, ProjectileView> ownProjectiles = new Dictionary<int, ProjectileView>();
        readonly Dictionary<int, ProjectileView> remoteProjectiles = new Dictionary<int, ProjectileView>();

        /// <summary>
        /// Each projectile's effect, moved on between ticks: own ones from the predicted world, others' from the
        /// interpolated server state, on their caster's timeline. A projectile that ran out of distance or time ends
        /// its effect (endcap); one removed early (recast, death) drops it at once (Lua Destroy with bSilent).
        /// </summary>
        // t: ticks past world.Tick to draw at (a tick fraction for the predicted world, up to a snapshot interval for the remote one).
        void DrawProjectiles(Simulation world, float t, Dictionary<int, ProjectileView> projectileViews, int ownUnitId, bool own)
        {
            foreach (var v in projectileViews.Values) v.Seen = false;
            foreach (var p in world.Projectiles)
            {
                if ((p.SourceId == ownUnitId) != own) continue;
                var source = world.GetUnit(p.SourceId);
                if (!projectileViews.TryGetValue(p.Id, out var view))
                {
                    var path = source != null ? Visual(source, p.AbilityIndex)?.ProjectileEffect : null;
                    view = new ProjectileView { Effect = path != null ? VfxPlayer.Play(path, WorldScale.ToWorld(p.Position), Quaternion.identity) : null };
                    projectileViews.Add(p.Id, view);
                }
                view.Seen = true;
                float scale = source?.TimeScale ?? 1f;
                float speed = p.CurrentSpeed * scale;
                float tick = Simulation.TickDt * scale;
                view.NearEnd = p.Duration - p.Elapsed <= 2f * tick || p.Distance - p.Traveled <= 2f * p.CurrentSpeed * tick;
                if (view.Effect == null || !view.Effect.IsAlive) continue;
                var pos = WorldScale.ToWorld(p.Position + p.Direction * System.Math.Min(p.CurrentSpeed * tick * t, p.Distance - p.Traveled));
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var rot = Quaternion.LookRotation(dir);
                // CP0 only at the spawn (VfxPlayer.Play): an effect may bind it to a model it draws (ikki_e_main's
                // ghost sword, C_OP_SetControlPointsToModelParticles); Lua also sets it each tick, assumed to lose to that binding in Dota.
                view.Effect.SetControlPoint(3, pos, rot);
                view.Effect.SetControlPoint(1, pos + dir * (Mathf.Max(speed, 1f) * WorldScale.MetersPerUnit), rot);
                VfxPlayer.SetControlPointValue(view.Effect, 2, new Vector3(speed, 0f, 0f));
            }
            var gone = new List<int>();
            foreach (var kv in projectileViews)
            {
                if (kv.Value.Seen) continue;
                gone.Add(kv.Key);
                var effect = kv.Value.Effect;
                if (effect == null || !effect.IsAlive) continue;
                if (kv.Value.NearEnd) effect.Stop(); else effect.Destroy();
            }
            foreach (var id in gone) projectileViews.Remove(id);
        }

        // Lua ANIMATION_FREEZE_DELAY: the dash clip stops moving after that much of the dash.
        static void FreezeDashClip(Entry e, Unit unit)
        {
            if (!(unit.Dash is DashState d) || e.Animation == null) return;
            var visual = Visual(unit, d.AbilityIndex);
            if (visual?.DashClip == null || e.Clip != visual.DashClip || visual.DashFreezeAt < 0f) return;
            e.Animation[visual.DashClip].speed = d.Elapsed >= visual.DashFreezeAt ? 0f : visual.DashRate * unit.TimeScale;
        }

        // WC3 staging: after its pause the action clip runs on until the next order (or its own end).
        static bool PlayOut(Entry e, Unit unit)
        {
            if (e.PlayOutRate < 0f) return false;
            var state = e.Animation != null && e.Clip != null ? e.Animation[e.Clip] : null;
            bool ordered = unit.MoveTarget != null || unit.Casting != null || unit.Dash != null;
            if (state == null || ordered || !e.Animation.IsPlaying(e.Clip) || state.time >= state.length)
            {
                e.PlayOutRate = -1f;
                e.PlayingOut = false;
                return false;
            }
            if (!e.PlayingOut) { state.speed = e.PlayOutRate * unit.TimeScale; e.PlayingOut = true; }
            return true;
        }

        static bool PlayFromStart(Entry e, string clip, float speed)
        {
            var state = e.Animation != null ? e.Animation[clip] : null;
            if (state == null) return false;
            e.PlayOutRate = -1f;
            e.PlayingOut = false;
            state.speed = speed;
            state.time = 0f;
            e.Animation.CrossFade(clip, Fade(e));
            e.Clip = clip;
            return true;
        }

        void Spawn(Entry e, Unit unit, string path, bool follow, System.Action<VfxPlayer.Effect, Unit> setControlPoints, float ahead = 0f)
        {
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var at = e.Transform.position + facing.normalized * (ahead * WorldScale.MetersPerUnit);
            var effect = VfxPlayer.Play(path, at, Quaternion.LookRotation(facing));
            if (effect == null) return;
            setControlPoints?.Invoke(effect, unit);
            if (follow) follows.Add((effect, e.Transform));
        }
        // A later tick of the same ability closer than it can recast is the shown event re-predicted on a
        // shifted client timeline (connection start, jitter): moved, not repeated. Under WTF a recast can come
        // right after the cast, so only the cast time counts.
        bool IsNew(Unit unit, int ability, long tick, ref int seenAbility, ref long seenTick)
        {
            if (tick <= seenTick) return false;
            bool shifted = ability == seenAbility && seenTick >= 0 && ability >= 0 && ability < unit.Abilities.Count
                && tick - seenTick < unit.Abilities[ability].MinRecastTicks(unit.TimeScale, boundClient != null && boundClient.World.Wtf);
            seenAbility = ability;
            seenTick = tick;
            return !shifted;
        }

        // Blend time of a switch: the outgoing clip's vmdl fade_out_time.
        static float Fade(Entry e) => e.Fades != null && e.Clip != null ? e.Fades.FadeOut(e.Clip) : CrossFade;

        static AbilityVisual Visual(Unit unit, int index) =>
            index >= 0 && index < unit.Abilities.Count ? AbilityVisual.For(unit.Abilities[index], CombatBoostModifier.Of(unit) != null) : null;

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
            boundClient = client;
            smoothing.Clear();
            foreach (var v in ownProjectiles.Values) v.Effect?.Destroy();
            foreach (var v in remoteProjectiles.Values) v.Effect?.Destroy();
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            foreach (var e in entries) e.Resync = true;
        }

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

            // Casts from before this client joined are not replayed: Resync marks them seen from the world it is drawn from.
            return new Entry { Transform = go.transform, Animation = anim, Fades = go.GetComponent<ClipFades>(), Ring = ringRenderer, Renderers = go.GetComponentsInChildren<Renderer>(true), Resync = true };
        }
    }
}
