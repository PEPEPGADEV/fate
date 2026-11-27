using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    [DefaultExecutionOrder(-50)]
    public sealed class UnitViews : MonoBehaviour
    {
        sealed class Entry
        {
            public Transform Transform;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public ClipFades Fades;
            public Renderer Ring;
            public Renderer[] Renderers;
            // Created by ChatGPT/Codex: every bound effect shares one live pose provider for this drawn hero.
            public GameObject ModelPrefab;
            public SceneModelObject ParticleModel;
            public bool Hidden;
            // Created by ChatGPT/Codex: a full Q hides the mesh without hiding the unit's ground ring.
            public string Loadout, ZenitsuEffectPath;
            public VfxPlayer.Effect ZenitsuEffect;
            public bool MeshHidden;
            // Created by ChatGPT/Codex.
            public Transform Breath;
            public long SeenZenitsuFinisher, SeenZenitsuBurst;
            // Created by ChatGPT/Codex.
            public long SeenEHit, SeenEAir, SeenEDrop, SeenELand;
            public VfxPlayer.Effect ZenitsuRise, ZenitsuFall;
            // Created by ChatGPT/Codex: R retains every impact, including several within one drawn frame.
            public long SeenRAir, SeenRRelease;
            public int RHitCount;
            public VfxPlayer.Effect RImpulse;
            // Created by ChatGPT/Codex: T's pulse and pass effects follow the drawn sequence.
            public VfxPlayer.Effect TPulse;
            public long SeenDanceRelease, SeenDanceOpening;
            public int DanceHitCount;
            // Created by ChatGPT/Codex: combo one-shots and local music follow the drawn launch/flight timeline.
            public int SeenComboBlink;
            public long SeenComboBlast = -1, SeenComboLightning = -1, SeenComboCast = -1;
            public VfxPlayer.Effect ComboPulse;
            public AudioSource ComboMusic;
            public AudioSource ComboSfx;
            public bool ComboMusicStarted;
            public ThunderComboStage ComboStage;
            public readonly HashSet<int> HeardComboVictims = new HashSet<int>();
            // Created by ChatGPT/Codex: route beams have the source's owner/enemy visibility and end with planning.
            public readonly List<VfxPlayer.Effect> RouteEffects = new List<VfxPlayer.Effect>();
            public readonly HashSet<int> HeardGodspeedVictims = new HashSet<int>();
            public int ShownRouteCount;
            public long SeenFRelease, SeenFStrike;
            public string Clip;
            // Cast events already shown (Unit.LastCastTick / LastExecuteTick), and the cast clip's end time.
            public uint SeenEventId;
            public long SeenCast, SeenExecute;
            public int SeenCastAbility = -1, SeenExecuteAbility = -1;
            // Dash end and parry events already shown (Unit.LastDashEndTick / LastParriedTick).
            public long SeenDashEnd, SeenParry;
            public int SeenDashAbility = -1;
            // Combat Boost blink already shown (Unit.LastBlinkTick) and the effect kept while the boost lasts.
            public long SeenBlink;
            public VfxPlayer.Effect BoostFx;
            // Created by ChatGPT/Codex: persistent passive ring and the two-second proc burst.
            public VfxPlayer.Effect PassiveRing, PassiveProc;
            public float PassiveProcRemaining;
            public long SeenPassiveProc = -1;
            // Created by ChatGPT/Codex: T's stage and impact events are independent of ordinary cast completions.
            public int SeenTSwing, SeenTStrike, SeenTSecond;
            public HeavySlashStage TStage;
            public Transform Sword, HitLocation;
            // Created by ChatGPT/Codex: F-F keeps one pose and its sword effect across both moving stages.
            public Transform SwordTip;
            public VfxPlayer.Effect BoostDashSword;
            public BoostDashStage FFStage;
            public int SeenFFSequence, SeenFFStrike;
            // Created by ChatGPT/Codex: positional one-shots share the unit's drawn transform.
            public AudioSource Audio;
            public readonly HashSet<int> HeardFFVictims = new HashSet<int>();
            public float ActionUntil;
            // After ActionUntil the clip plays on at this rate until an order or its end; negative: none.
            public float PlayOutRate = -1f;
            public bool PlayingOut;
            public bool Resync;
            public bool WasPairedWithOwn;
            public long PredictedUntilTick = -1;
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
        // Created by ChatGPT/Codex.
        [SerializeField] GameObject zenitsuModel;

        // A parry burst within this many seconds of the last is the same one on a shifted client timeline.
        const float ParryRepeatSeconds = 0.3f;

        readonly List<Entry> entries = new List<Entry>();
        readonly HashSet<string> precachedLoadouts = new HashSet<string>();
        // Created by ChatGPT/Codex: collect marks once for the bars drawn this frame.
        readonly HashSet<int> thunderclapMarks = new HashSet<int>();
        // Created by ChatGPT/Codex: clips are resolved on first use and shared by all units.
        static readonly Dictionary<string, AudioClip> soundClips = new Dictionary<string, AudioClip>();
        readonly List<int> deadProjectiles = new List<int>();
        // Effects whose CP0 follows a unit (PATTACH_ABSORIGIN_FOLLOW).
        readonly List<(VfxPlayer.Effect effect, Transform at, Entry entry, Unit owner)> follows = new List<(VfxPlayer.Effect, Transform, Entry, Unit)>();
        // Created by ChatGPT/Codex: particle registry lifetimes run on the effect owner's ordinary clock.
        sealed class TimedEffect
        {
            public VfxPlayer.Effect Effect;
            public Transform Attachment;
            public Unit ClockOwner;
            // Created by ChatGPT/Codex: F-F's rope uses the strike timeline, including the release of D's slow.
            public IkkiFF BoostDash;
            public int TargetId;
            public float Remaining;
            public bool DestroyImmediate;
        }
        readonly List<TimedEffect> timedEffects = new List<TimedEffect>();
        // Own unit: predicted, smoothing hides per-tick steps and corrections.
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        ClientPrediction boundClient;
        // Created by ChatGPT/Codex: a local training selection changes the prediction timeline per hero.
        int boundUnitId = -1;
        MaterialPropertyBlock block;

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }
        // Created by ChatGPT/Codex: planning follows the last virtual endpoint instead of moving the hero.
        public Vector3? RouteCamera { get; private set; }
        // Created by ChatGPT/Codex: the camera reads the own predicted combo, never a remote player's flight.
        public ZenitsuCombo OwnCombo { get; private set; }

        /// <summary>Drawn transform of a unit by id, null if none; hidden is true for an invisible enemy.</summary>
        public Transform Drawn(int unitId, out bool hidden)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            hidden = e != null && (e.Hidden || !e.Transform.gameObject.activeSelf);
            return e?.Transform;
        }

        // Created by ChatGPT/Codex: marks follow the drawn caster's timeline, including local prediction.
        public bool HasThunderclapMark(int targetId) => thunderclapMarks.Contains(targetId);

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
            // Created by ChatGPT/Codex.
            thunderclapMarks.Clear();
            // Created by ChatGPT/Codex: a restarted local session can contain fewer test heroes.
            for (int i = 0; i < entries.Count; i++)
                entries[i].Transform.gameObject.SetActive(client != null && i < client.World.Units.Count);
            Own = null;
            // Created by ChatGPT/Codex.
            RouteCamera = null;
            // Created by ChatGPT/Codex.
            OwnCombo = null;
            if (client == null) { GameAudioManager.SuppressMatchMusic = false; Bind(null); return; }
            Bind(client);

            bool ownComboMusicPlaying = false;

            smoothing.Decay(Time.deltaTime);
            // Others: server snapshots, slightly in the past, adaptive delay (advanced by GameNet each frame).
            var remote = client.Remote;
            float t = (float)net.Network.TimeManager.GetTickPercentAsDouble();
            var world = client.World;
            var ownUnit = world.GetUnit(client.OwnUnitId);
            var ownE = ZenitsuE.Of(ownUnit);

            for (int i = 0; i < world.Units.Count; i++)
            {
                // Created by ChatGPT/Codex: ids can belong to a different hero after reconnecting.
                var loadout = world.Units[i].Loadout;
                if (i == entries.Count) entries.Add(Create(i, loadout));
                else if (entries[i].Loadout != loadout)
                {
                    CleanupEntry(entries[i], i, dropTimed: true);
                    Destroy(entries[i].Transform.gameObject);
                    entries[i] = Create(i, loadout);
                }
                var e = entries[i];
                var predicted = world.Units[i];
                bool own = predicted.Id == client.OwnUnitId;
                // Keep a unit paired with the own hero in Zenitsu E on the same predicted timeline until remote catches up.
                bool pairedWithOwn = !own && ownUnit != null
                    && ((ownE != null && ownE.OwnTarget && ownE.TargetId == predicted.Id)
                        || (ZenitsuE.Of(predicted) is ZenitsuE casterE && casterE.OwnTarget && casterE.TargetId == ownUnit.Id));
                if (pairedWithOwn) { e.WasPairedWithOwn = true; e.PredictedUntilTick = world.Tick; }
                else if (e.WasPairedWithOwn)
                {
                    e.WasPairedWithOwn = false;
                    e.PredictedUntilTick = world.Tick + SnapshotChunks.TicksPerSnapshot;
                }
                bool usePredicted = own || pairedWithOwn
                    || (!double.IsNaN(remote.RenderTick) && remote.RenderTick < e.PredictedUntilTick);
                // Others are drawn whole from the server state at their interpolated tick: position, events, clip and
                // facing on one timeline. (The predicted mirror runs them a round trip ahead of where they are drawn.)
                var unit = usePredicted ? predicted : remote.World.GetUnit(predicted.Id);
                if (unit == null)
                {
                    // Created by ChatGPT/Codex: no passive effect for a hero missing from this timeline.
                    CleanupEntry(e, i, dropTimed: false);
                    e.Transform.gameObject.SetActive(false);
                    e.Resync = true;
                    continue;
                }
                bool drawn = usePredicted
                    ? smoothing.TryGetPosition(unit.Id, t, out var p)
                    : remote.TryGetPosition(unit.Id, out p);
                var pos = WorldScale.ToWorld(drawn ? p : unit.Position);
                // Created by ChatGPT/Codex: vertical staging does not count as walking speed.
                var delta = new Vector3(pos.x - e.Transform.position.x, 0f, pos.z - e.Transform.position.z);
                e.Transform.position = pos;

                // Created by ChatGPT/Codex: flight lifts the model and bars; its target ring stays on the ground.
                bool drawnHeight = usePredicted
                    ? smoothing.TryGetHeight(unit.Id, t, out var h)
                    : remote.TryGetHeight(unit.Id, out h);
                float height = (drawnHeight ? h : (usePredicted ? world : remote.World).UnitHeight(unit)) * WorldScale.MetersPerUnit;
                e.Transform.position += Vector3.up * height;
                e.Ring.transform.position = pos + Vector3.up * 0.02f;

                float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
                if (unit.IsAlive)
                {
                    // Created by ChatGPT/Codex: W's corners turn faster than the ordinary run rotation.
                    var rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    bool zigzag = (unit.Dash is DashState route && route.AbilityIndex >= 0 && unit.Abilities[route.AbilityIndex] is ZenitsuW)
                        || ZenitsuR.Of(unit)?.Sequencing == true || ZenitsuT.Of(unit)?.Sequencing == true;
                    e.Transform.rotation = zigzag ? rotation
                        : Quaternion.RotateTowards(e.Transform.rotation, rotation, TurnDegreesPerSecond * Time.deltaTime);
                }

                var drawnWorld = usePredicted ? world : remote.World;
                if (e.Resync) { MarkSeen(e, drawnWorld, unit); e.Resync = false; }
                bool hidden = unit.IsInvisible && ownUnit != null && unit.Team != ownUnit.Team;
                ShowCastEvents(e, drawnWorld, unit, own, hidden);
                // Created by ChatGPT/Codex: windup, swing and recovery do not masquerade as new casts.
                ShowHeavySlash(e, unit, hidden);
                // Created by ChatGPT/Codex: a miss preserves the frozen pose during the first part of its stun.
                ShowBoostDash(e, unit, hidden);
                // Created by ChatGPT/Codex: read the charge and dash from the drawn simulation timeline.
                bool zenitsuActing = ShowZenitsuChargeAndDash(e, unit, hidden);
                zenitsuActing |= ShowZenitsuFinisher(e, unit, hidden);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuE(e, unit, hidden, own);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuF(e, unit, hidden, own, ownUnit);
                // Created by ChatGPT/Codex.
                ShowZenitsuR(e, unit, hidden);
                // Created by ChatGPT/Codex.
                ShowZenitsuT(e, unit, hidden);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuCombo(e, unit, hidden, own);
                if (own) OwnCombo = ZenitsuCombo.Of(unit);
                if (ZenitsuD.Of(unit) is ZenitsuD d) thunderclapMarks.UnionWith(d.MarkedTargets);
                // A cast ended without completing (stun, death) drops its clip at once.
                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick;
                bool acting = unit.IsAlive && (zenitsuActing || IkkiFF.Of(unit)?.Stage == BoostDashStage.Hold
                    || (!unit.IsStunned && !interrupted && (Time.time < e.ActionUntil || PlayOut(e, unit))));
                if (!acting)
                    Play(e, !unit.IsAlive ? "death"
                        : unit.Dash != null ? "spell_one"
                        : !unit.IsStunned && speed > RunThreshold ? "walk"
                        : "stand");

                FreezeDashClip(e, unit);

                if (own) Own = e.Transform;
                // Lua modifier_custom_invisible: enemies do not see the unit.
                // shortcut: allies see it as usual; Dota draws it translucent for them.
                // Created by ChatGPT/Codex: lightning replaces the full-charge mesh, but the hero is still targetable.
                bool meshHidden = hidden || (ZenitsuChargedDash.IsFullDash(unit) && e.ZenitsuEffect != null)
                    || (unit.Dash?.AbilityIndex >= 0 && unit.Abilities[unit.Dash.AbilityIndex] is ZenitsuF)
                    // Created by ChatGPT/Codex: the combo is represented by blink and lightning particles throughout flight.
                    || ZenitsuCombo.Of(unit)?.Hidden == true
                    || ZenitsuE.Of(unit)?.Falling == true;
                if (meshHidden != e.MeshHidden)
                {
                    e.MeshHidden = meshHidden;
                    if (e.Bodygroups != null) e.Bodygroups.SetMeshHidden(meshHidden, e.Renderers);
                    else foreach (var r in e.Renderers) if (r != null) r.enabled = !meshHidden;
                }
                e.Hidden = hidden || unit.IsComboProtected;
                e.Ring.enabled = !e.Hidden && GameSettings.Current.SelectionRings;
                if (own && e.ComboMusic != null && e.ComboMusic.isPlaying) ownComboMusicPlaying = true;
                block.SetColor("_BaseColor", !unit.IsAlive ? DeadColor
                    : unit.IsStunned ? StunColor
                    : own ? OwnColor
                    : EnemyColor);
                e.Ring.SetPropertyBlock(block);
                // Created by ChatGPT/Codex: passive visuals use the same drawn world as their hero.
                ShowPassive(e, unit, hidden);
            }
            GameAudioManager.SuppressMatchMusic = ownComboMusicPlaying;

            DrawProjectiles(world, t, ownProjectiles, client.OwnUnitId, own: true);
            DrawProjectiles(remote.World, remote.TicksPastWorld, remoteProjectiles, client.OwnUnitId, own: false);
            // Created by ChatGPT/Codex: update attachments after all heroes have reached their drawn positions.
            for (int i = timedEffects.Count - 1; i >= 0; i--)
            {
                var fx = timedEffects[i];
                float scale = fx.ClockOwner.TimeScale;
                if (fx.BoostDash != null) scale *= fx.BoostDash.Stage == BoostDashStage.Strike
                    ? fx.ClockOwner.Dash?.Clock.Scale ?? fx.BoostDash.StrikeClockScale : fx.BoostDash.StrikeClockScale;
                fx.Remaining -= Time.deltaTime * scale;
                bool hidden = fx.TargetId >= 0 && (fx.TargetId >= entries.Count || entries[fx.TargetId].Hidden
                    || !entries[fx.TargetId].Transform.gameObject.activeSelf);
                if (!fx.Effect.IsAlive || hidden)
                {
                    fx.Effect.Destroy(); timedEffects.RemoveAt(i); continue;
                }
                if (fx.Remaining <= 0f)
                {
                    if (fx.DestroyImmediate) fx.Effect.Destroy(); else fx.Effect.Stop();
                    timedEffects.RemoveAt(i); continue;
                }
                fx.Effect.TimeScale = scale;
            }

            for (int i = follows.Count - 1; i >= 0; i--)
            {
                var (effect, at, entry, owner) = follows[i];
                if (!effect.IsAlive || at == null) { follows.RemoveAt(i); continue; }
                if (entry.Hidden || !entry.Transform.gameObject.activeSelf)
                {
                    effect.Destroy(); follows.RemoveAt(i); continue;
                }
                effect.TimeScale = owner.TimeScale * (owner.Dash?.Clock.Scale ?? 1f);
                effect.SetControlPoint(0, at.position, at.rotation);
            }
        }

        static void MarkSeen(Entry e, Simulation drawnWorld, Unit unit)
        {
            uint maxEventId = 0;
            var events = drawnWorld.Events;
            for (int i = 0; i < events.Count; i++)
                if (events[i].UnitId == unit.Id && events[i].Id > maxEventId) maxEventId = events[i].Id;
            e.SeenEventId = maxEventId;
            e.SeenCast = unit.LastCastTick;
            e.SeenExecute = unit.LastExecuteTick;
            e.SeenCastAbility = unit.LastCastAbility;
            e.SeenExecuteAbility = unit.LastExecuteAbility;
            e.SeenDashEnd = unit.LastDashEndTick;
            e.SeenDashAbility = unit.LastDashAbility;
            e.SeenParry = unit.LastParriedTick;
            e.SeenBlink = unit.LastBlinkTick;
            // Created by ChatGPT/Codex.
            e.SeenPassiveProc = IkkiD.Of(unit)?.LastProcTick ?? -1;
            // Created by ChatGPT/Codex: joining or changing controlled heroes does not replay old T impacts.
            var t = IkkiT.Of(unit);
            e.SeenTSwing = t?.SwingEvent ?? 0;
            e.SeenTStrike = t?.StrikeEvent ?? 0;
            e.SeenTSecond = t?.SecondHitEvent ?? 0;
            e.TStage = HeavySlashStage.None;
            // Created by ChatGPT/Codex: don't replay old F-F bursts when joining or switching test heroes.
            var ff = IkkiFF.Of(unit);
            e.SeenFFSequence = ff?.SequenceId ?? 0; e.SeenFFStrike = ff?.StrikeEvent ?? 0;
            e.FFStage = BoostDashStage.None;
            // Created by ChatGPT/Codex: historical contacts are silent on join and when switching test heroes.
            e.HeardFFVictims.Clear();
            if (ff != null) e.HeardFFVictims.UnionWith(ff.HitTargetIds);
            // Created by ChatGPT/Codex: binding to a unit is silent for already-observed finishers.
            var d = ZenitsuD.Of(unit);
            e.SeenZenitsuFinisher = d?.LastFinisherTick ?? -1;
            e.SeenZenitsuBurst = d?.LastBurstTick ?? -1;
            // Created by ChatGPT/Codex.
            var air = ZenitsuE.Of(unit);
            e.SeenEHit = air?.LastHitTick ?? -1;
            e.SeenEAir = air?.LastAirTick ?? -1;
            e.SeenEDrop = air?.Falling == true ? air.LastAirTick : -1;
            e.SeenELand = air?.LastLandTick ?? -1;
            // Created by ChatGPT/Codex: joining does not replay R's old impacts.
            var launch = ZenitsuR.Of(unit);
            e.SeenRAir = launch?.LastAirTick ?? -1;
            e.SeenRRelease = unit.LastExecuteTick;
            e.RHitCount = launch?.HitTargets.Count ?? 0;
            // Created by ChatGPT/Codex: historical T events stay silent when joining.
            var dance = ZenitsuT.Of(unit);
            e.SeenDanceRelease = dance?.LastReleaseTick ?? -1;
            e.SeenDanceOpening = dance?.LastOpeningTick ?? -1;
            e.DanceHitCount = dance?.HitTargets.Count ?? 0;
            // Created by ChatGPT/Codex: joining or switching heroes does not replay combo explosions.
            var combo = ZenitsuCombo.Of(unit);
            e.SeenComboBlink = combo?.BlinkEvent ?? 0;
            e.SeenComboBlast = combo?.LastBlastTick ?? -1;
            e.SeenComboLightning = combo?.LastLightningTick ?? -1;
            e.SeenComboCast = unit.LastCastTick;
            // Created by ChatGPT/Codex: old release/strike sounds stay silent on join and control transfer.
            var godspeed = ZenitsuF.Of(unit);
            e.SeenFRelease = godspeed?.LastReleaseTick ?? -1;
            e.SeenFStrike = godspeed?.LastStrikeTick ?? -1;
            e.HeardGodspeedVictims.Clear();
            if (godspeed != null) e.HeardGodspeedVictims.UnionWith(godspeed.HitTargets);
        }

        /// <summary>
        /// A new cast start plays the ability's clip from its first frame; a new completion spawns its
        /// effect at the drawn unit. Re-simulated predictions repeat the same ticks, so each shows once.
        /// </summary>
        // shortcut: a cast the server later rejects (mispredicted) still shows its clip and effect.
        void ShowCastEvents(Entry e, Simulation drawnWorld, Unit unit, bool own, bool hidden)
        {
            var events = drawnWorld.Events;
            var boostLook = AbilityVisual.BoostOf(unit);
            if (!own)
            {
                // Remote units run on a monotonic interpolated timeline: SimEvent.Id delivers every rapid cue in order,
                // even across 30 Hz snapshot gaps, skipped frames or packet loss bursts.
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id || ev.Id <= e.SeenEventId) continue;
                    e.SeenEventId = ev.Id;
                    DispatchSimEvent(e, unit, ev, own: false, hidden, boostLook);
                }
            }
            else
            {
                // Own unit runs on the predicted mirror whose timeline can shift by a few ticks on reconciliation:
                // consume events in order with per-kind shift guards so adjacent instant casts fire without double-playing.
                for (int i = 0; i < events.Count; i++)
                {
                    var ev = events[i];
                    if (ev.UnitId != unit.Id) continue;
                    switch (ev.Kind)
                    {
                        case SimEventKind.CastStart:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenCastAbility, ref e.SeenCast))
                                DispatchSimEvent(e, unit, ev, own: true, hidden, boostLook);
                            break;
                        case SimEventKind.CastExecute:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenExecuteAbility, ref e.SeenExecute))
                                DispatchSimEvent(e, unit, ev, own: true, hidden, boostLook);
                            break;
                        case SimEventKind.DashEnd:
                            if (IsNew(unit, ev.AbilityIndex, ev.Tick, ref e.SeenDashAbility, ref e.SeenDashEnd))
                                DispatchSimEvent(e, unit, ev, own: true, hidden, boostLook);
                            break;
                        case SimEventKind.Parry:
                            if (ev.Tick > e.SeenParry)
                            {
                                bool shifted = e.SeenParry >= 0 && ev.Tick - e.SeenParry < ParryRepeatSeconds / Simulation.TickDt;
                                e.SeenParry = ev.Tick;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: true, hidden, boostLook);
                            }
                            break;
                        case SimEventKind.Blink:
                            if (ev.Tick > e.SeenBlink)
                            {
                                bool shifted = e.SeenBlink >= 0 && ev.Tick - e.SeenBlink < 6;
                                e.SeenBlink = ev.Tick;
                                if (!shifted) DispatchSimEvent(e, unit, ev, own: true, hidden, boostLook);
                            }
                            break;
                    }
                }
            }
            bool boosted = !hidden && CombatBoostModifier.Of(unit) != null;
            if (boosted && e.BoostFx == null && boostLook?.BoostEffect != null)
            {
                e.BoostFx = VfxPlayer.Play(boostLook.BoostEffect, e.Transform.position, e.Transform.rotation);
                if (e.BoostFx != null) follows.Add((e.BoostFx, e.Transform, e, unit));
            }
            else if (!boosted && e.BoostFx != null)
            {
                if (e.BoostFx.IsAlive) e.BoostFx.Stop();
                e.BoostFx = null;
            }
            // A dash that ends without an event the view saw (resync) must not hold its clip forever.
            if (e.ActionUntil == float.MaxValue && unit.Dash == null) e.ActionUntil = 0f;
        }

        void DispatchSimEvent(Entry e, Unit unit, SimEvent ev, bool own, bool hidden, AbilityVisual boostLook)
        {
            switch (ev.Kind)
            {
                case SimEventKind.CastStart:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    if (!hidden) PlaySound(e, visual?.CastSound);
                    if (!hidden && visual != null && ev.AbilityIndex >= 0 && unit.Abilities[ev.AbilityIndex] is ZenitsuD)
                        SpawnTimed(ZenitsuBreath, unit, unit.Id, e.Breath, 1.6f, e.Transform.position, e.Transform.rotation, boneAttachment: e.Breath != null);
                    if (visual?.Clip != null && ev.AbilityIndex >= 0 && PlayFromStart(e, visual.Clip, visual.Rate * unit.TimeScale))
                    {
                        e.ActionUntil = Time.time + (unit.Abilities[ev.AbilityIndex].CastTimeFor(unit) + visual.Tail) / unit.TimeScale;
                        e.PlayOutRate = visual.PlayOutRate;
                    }
                    break;
                }
                case SimEventKind.CastExecute:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    if (!hidden)
                    {
                        PlaySound(e, visual?.ExecuteSound);
                        if (visual?.DashSound != null && (unit.Dash?.AbilityIndex == ev.AbilityIndex
                            || (unit.LastDashAbility == ev.AbilityIndex && unit.LastDashEndTick >= ev.Tick)))
                            PlaySound(e, visual.DashSoundAlt != null && Random.Range(0, 2) == 0 ? visual.DashSoundAlt : visual.DashSound);
                        if (visual?.Effect != null) Spawn(e, unit, visual.Effect, visual.EffectFollows, visual.SetControlPoints, visual.EffectAhead);
                    }
                    if (own && visual != null && visual.Shake > 0f) FollowCamera.Shake(visual.Shake, visual.ShakeSeconds);
                    if (visual?.DashClip != null && unit.Dash != null && PlayFromStart(e, visual.DashClip, visual.DashRate * unit.TimeScale))
                        e.ActionUntil = float.MaxValue;
                    break;
                }
                case SimEventKind.DashEnd:
                {
                    var visual = Visual(unit, ev.AbilityIndex);
                    bool finished = ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Hit;
                    if (finished && !hidden) PlaySound(e, visual?.FinishSound);
                    if (visual?.DashClip != null && e.Clip == visual.DashClip && unit.LastCastTick < ev.Tick)
                    {
                        if (finished && unit.IsAlive)
                        {
                            e.Animation[visual.DashClip].speed = visual.RecoveryRate * unit.TimeScale;
                            e.ActionUntil = Time.time + visual.RecoveryLock / unit.TimeScale;
                            e.PlayOutRate = visual.PlayOutRate;
                        }
                        else e.ActionUntil = 0f;
                    }
                    if (!hidden && ev.DashEnd == DashEnd.Hit && visual?.HitEffect != null) Spawn(e, unit, visual.HitEffect, true, null);
                    if (!hidden && finished && visual?.FinishEffect != null) Spawn(e, unit, visual.FinishEffect, false, visual.SetFinishControlPoints);
                    if (finished && own && visual != null && visual.FinishShake > 0f) FollowCamera.Shake(visual.FinishShake, visual.FinishShakeSeconds);
                    break;
                }
                case SimEventKind.Parry:
                    if (!hidden) Spawn(e, unit, AbilityVisual.ParryEffect, false, null);
                    break;
                case SimEventKind.Blink:
                    if (!hidden)
                    {
                        PlaySound(e, boostLook?.BlinkSound);
                        if (boostLook?.BlinkEffect != null)
                        {
                            var from = WorldScale.ToWorld(ev.Position);
                            var away = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                            VfxPlayer.Play(boostLook.BlinkEffect, from, Quaternion.LookRotation(away));
                        }
                    }
                    break;
            }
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
                float scale = (source?.TimeScale ?? 1f) * p.Clock.Scale;
                float tick = Simulation.TickDt * scale;
                view.NearEnd = p.Duration - p.Elapsed <= 2f * tick || p.Distance - p.Traveled <= 2f * p.CurrentSpeed * tick;
                if (view.Effect == null || !view.Effect.IsAlive) continue;
                // Created by ChatGPT/Codex: attached particles slow with the projectile, including their lifetime.
                view.Effect.TimeScale = scale;
                var pos = WorldScale.ToWorld(p.Position + p.Direction * System.Math.Min(p.CurrentSpeed * tick * t, p.Distance - p.Traveled));
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var rot = Quaternion.LookRotation(dir);
                // CP0 only at the spawn (VfxPlayer.Play): an effect may bind it to a model it draws (ikki_e_main's
                // ghost sword, C_OP_SetControlPointsToModelParticles); Lua also sets it each tick, assumed to lose to that binding in Dota.
                // TimeScale already scales the particle step dt, so CP1/CP2 keep unscaled p.CurrentSpeed.
                view.Effect.SetControlPoint(3, pos, rot);
                view.Effect.SetControlPoint(1, pos + dir * (Mathf.Max(p.CurrentSpeed, 1f) * WorldScale.MetersPerUnit), rot);
                VfxPlayer.SetControlPointValue(view.Effect, 2, new Vector3(p.CurrentSpeed, 0f, 0f));
            }
            deadProjectiles.Clear();
            foreach (var kv in projectileViews)
            {
                if (kv.Value.Seen) continue;
                deadProjectiles.Add(kv.Key);
                var effect = kv.Value.Effect;
                if (effect == null || !effect.IsAlive) continue;
                if (kv.Value.NearEnd) effect.Stop(); else effect.Destroy();
            }
            for (int i = 0; i < deadProjectiles.Count; i++) projectileViews.Remove(deadProjectiles[i]);
        }

        // Lua ANIMATION_FREEZE_DELAY: the dash clip stops moving after that much of the dash.
        static void FreezeDashClip(Entry e, Unit unit)
        {
            if (!(unit.Dash is DashState d) || e.Animation == null) return;
            var visual = Visual(unit, d.AbilityIndex);
            if (visual?.DashClip == null || e.Clip != visual.DashClip) return;
            e.Animation[visual.DashClip].speed = visual.DashFreezeAt >= 0f && d.Elapsed >= visual.DashFreezeAt
                ? 0f : visual.DashRate * unit.TimeScale * d.Clock.Scale;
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
            // Created by ChatGPT/Codex.
            BindParticleModel(effect, e);
            setControlPoints?.Invoke(effect, unit);
            if (follow) follows.Add((effect, e.Transform, e, unit));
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

        // Created by ChatGPT/Codex: Dota's EmitSoundOn translated to a one-shot on the drawn unit.
        static void PlaySound(Entry entry, string name)
        {
            if (name == null || entry.Audio == null || !entry.Audio.isActiveAndEnabled) return;
            if (!soundClips.TryGetValue(name, out var clip))
            {
                // Created by ChatGPT/Codex: an impact can use Ikki's cue on another hero's emitter.
                clip = Resources.Load<AudioClip>((name.Contains("/") ? "Audio/" : "Audio/Ikki/") + name);
                soundClips.Add(name, clip);
                if (clip == null) Debug.LogWarning($"Missing ability audio: {name}");
            }
            if (clip != null) entry.Audio.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }

        // Created by ChatGPT/Codex: matches the imported Harpy RenderSound event used by each lightning root.
        const int MaxLightningVoices = 20;
        readonly List<AudioSource> lightningPool = new List<AudioSource>();
        int nextLightningVoice;

        void PlayLightningSound(Vector3 position)
        {
            string key = "Zenitsu/harpystorm_transfer_0" + Random.Range(1, 5);
            if (!soundClips.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + key);
                soundClips.Add(key, clip);
            }
            if (clip == null) return;
            AudioSource source = null;
            for (int i = 0; i < lightningPool.Count; i++)
                if (lightningPool[i] != null && !lightningPool[i].isPlaying) { source = lightningPool[i]; break; }
            if (source == null)
            {
                if (lightningPool.Count < MaxLightningVoices)
                {
                    source = new GameObject("Combo lightning sound").AddComponent<AudioSource>();
                    source.transform.SetParent(transform);
                    source.playOnAwake = false; source.spatialBlend = 1f; source.dopplerLevel = 0f;
                    source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 12f; source.maxDistance = 95f;
                    lightningPool.Add(source);
                }
                else
                {
                    source = lightningPool[nextLightningVoice++ % lightningPool.Count];
                }
            }
            source.transform.position = position;
            source.volume = GameSettings.Current.SfxVolume;
            source.clip = clip;
            source.Play();
        }

        // Created by ChatGPT/Codex: impacts play on the actual victim, including a lethal hit.
        void PlayImpact(int victimId)
        {
            if (victimId >= 0 && victimId < entries.Count && !entries[victimId].Hidden) PlaySound(entries[victimId], "YH-hit");
        }

        static void Play(Entry e, string clip)
        {
            if (e.Clip == clip || e.Animation == null || e.Animation[clip] == null) return;
            float fade = Fade(e);
            e.Clip = clip;
            e.Animation[clip].speed = 1f;
            e.Animation.CrossFade(clip, fade);
        }

        void CleanupEntry(Entry e, int id, bool dropTimed)
        {
            if (e.Audio != null) e.Audio.Stop();
            ClearPassive(e);
            ClearZenitsuEffect(e);
            e.BoostDashSword?.Destroy(); e.BoostDashSword = null;
            e.BoostFx?.Destroy(); e.BoostFx = null;
            e.ActionUntil = 0f;
            e.PlayOutRate = -1f;
            e.PlayingOut = false;
            if (dropTimed)
            {
                for (int i = follows.Count - 1; i >= 0; i--)
                    if (follows[i].at == e.Transform) { follows[i].effect?.Destroy(); follows.RemoveAt(i); }
                for (int i = timedEffects.Count - 1; i >= 0; i--)
                    if (timedEffects[i].TargetId == id || (timedEffects[i].Attachment != null && timedEffects[i].Attachment.IsChildOf(e.Transform)))
                    {
                        timedEffects[i].Effect.Destroy();
                        timedEffects.RemoveAt(i);
                    }
            }
        }

        // A new connection starts a new world: drop state from the old one.
        void Bind(ClientPrediction client)
        {
            if (client == boundClient && (client?.OwnUnitId ?? -1) == boundUnitId) return;
            boundClient = client;
            boundUnitId = client?.OwnUnitId ?? -1;
            smoothing.Clear();
            FollowCamera.ClearShake();
            foreach (var source in lightningPool) if (source != null) source.Stop();
            foreach (var v in ownProjectiles.Values) v.Effect?.Destroy();
            foreach (var v in remoteProjectiles.Values) v.Effect?.Destroy();
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            foreach (var f in follows) f.effect?.Destroy();
            follows.Clear();
            // Created by ChatGPT/Codex: one-shots and effects cannot survive a disconnected or rebound world.
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.Resync = true;
                e.WasPairedWithOwn = false;
                e.PredictedUntilTick = -1;
                CleanupEntry(e, i, dropTimed: false);
            }
            foreach (var fx in timedEffects) fx.Effect.Destroy();
            timedEffects.Clear();
        }

        // Created by ChatGPT/Codex: one uninterrupted spell_channel_two, with a separate clock per dash stage.
        void ShowBoostDash(Entry e, Unit unit, bool hidden)
        {
            var ff = IkkiFF.Of(unit);
            if (ff == null) return;
            var stage = ff.Stage;
            const string clip = "spell_channel_two";
            // Reset high-water counters if a mispredicted cast was rolled back by the server.
            if (ff.SequenceId < e.SeenFFSequence) { e.SeenFFSequence = ff.SequenceId; e.HeardFFVictims.Clear(); }
            if (ff.StrikeEvent < e.SeenFFStrike) e.SeenFFStrike = ff.StrikeEvent;
            bool started = ff.SequenceId > e.SeenFFSequence;
            if (started)
            {
                e.SeenFFSequence = ff.SequenceId;
                e.HeardFFVictims.Clear();
                if (!hidden) PlaySound(e, "YH-F2");
            }
            if (stage != BoostDashStage.None && unit.IsAlive)
            {
                if (started || e.Clip != clip) PlayFromStart(e, clip, 1f);
                float rate = stage == BoostDashStage.Windup ? IkkiFF.WindupAnimationRate
                    : stage == BoostDashStage.Strike ? IkkiFF.StrikeAnimationRate : 0f;
                if (e.Animation != null && e.Animation[clip] != null)
                    e.Animation[clip].speed = rate * unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
                e.ActionUntil = float.MaxValue; e.PlayOutRate = -1f;
            }
            else if (e.FFStage != BoostDashStage.None && e.Clip == clip) e.ActionUntil = 0f;
            bool sword = !hidden && (stage == BoostDashStage.Windup || stage == BoostDashStage.Strike);
            if (sword && e.BoostDashSword == null)
            {
                bool isBone = e.SwordTip != null;
                var at = isBone ? e.SwordTip : e.Transform;
                e.BoostDashSword = VfxPlayer.Play(AbilityVisual.IkkiFFSwordEffect, at.position, at.rotation, boneAttachment: isBone);
                if (e.BoostDashSword != null) { e.BoostDashSword.Attachment = at; e.BoostDashSword.AttachmentIsBone = isBone; }
            }
            if (e.BoostDashSword != null)
            {
                if (!sword || !unit.IsAlive) { e.BoostDashSword.Destroy(); e.BoostDashSword = null; }
                else
                {
                    e.BoostDashSword.TimeScale = unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
                    e.BoostDashSword.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                }
            }
            if (ff.StrikeEvent > e.SeenFFStrike)
            {
                e.SeenFFStrike = ff.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the attack phase shares the forward book dash cue.
                    PlaySound(e, "YH-R-Q");
                    var from = WorldScale.ToWorld(ff.StrikeOrigin) + Vector3.up * (128f * WorldScale.MetersPerUnit);
                    var forward = new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var rotation = Quaternion.LookRotation(forward);
                    var rope = SpawnTimed(AbilityVisual.IkkiFFRopeEffect, unit, -1, null, 1f, from, rotation);
                    if (rope != null)
                    {
                        rope.SetControlPoint(3, from + forward * (ff.Distance * WorldScale.MetersPerUnit), rotation);
                        timedEffects[timedEffects.Count - 1].BoostDash = ff;
                    }
                }
            }
            // Created by ChatGPT/Codex: new victims can arrive even after the dash has ended.
            if (ff.SequenceId == e.SeenFFSequence)
                foreach (int id in ff.HitTargetIds)
                    if (e.HeardFFVictims.Add(id)) PlayImpact(id);
            e.FFStage = stage;
        }

        // Created by ChatGPT/Codex: T replaces clips on stage changes, never at the strike itself.
        void ShowHeavySlash(Entry e, Unit unit, bool hidden)
        {
            var t = IkkiT.Of(unit);
            if (t == null) return;
            var stage = t.Stage;
            if (stage == HeavySlashStage.Tail && (unit.MoveTarget != null || unit.Dash != null || (unit.Casting != null && unit.Casting != t)))
                stage = HeavySlashStage.None;
            string clip = stage == HeavySlashStage.Windup ? "new_3"
                : stage >= HeavySlashStage.Swing ? "spell_channel_three" : null;
            if (clip != null)
            {
                if (e.Clip != clip) PlayFromStart(e, clip, 1.5f * unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null) e.Animation[clip].speed = 1.5f * unit.TimeScale;
                e.ActionUntil = float.MaxValue;
            }
            else if (e.TStage >= HeavySlashStage.Windup && (e.Clip == "new_3" || e.Clip == "spell_channel_three"))
                e.ActionUntil = 0f;
            e.TStage = stage;
            if (t.SwingEvent < e.SeenTSwing) e.SeenTSwing = t.SwingEvent;
            if (t.StrikeEvent < e.SeenTStrike) e.SeenTStrike = t.StrikeEvent;
            if (t.SecondHitEvent < e.SeenTSecond) e.SeenTSecond = t.SecondHitEvent;
            if (t.SwingEvent > e.SeenTSwing)
            {
                e.SeenTSwing = t.SwingEvent;
                if (!hidden) SpawnTimed(AbilityVisual.IkkiTSwordEffect, unit, unit.Id, e.Sword, 2f, e.Transform.position, e.Transform.rotation, boneAttachment: e.Sword != null);
            }
            if (t.StrikeEvent > e.SeenTStrike)
            {
                e.SeenTStrike = t.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: first strike plays the T cue, the delayed strike has its own cue.
                    PlaySound(e, "ikki_T");
                    var slash = SpawnTimed(AbilityVisual.IkkiTSlashEffect, unit, -1, null, 1f, e.Transform.position, e.Transform.rotation);
                    if (slash != null) AbilityVisual.For(t).SetControlPoints?.Invoke(slash, unit);
                    ShowHeavySlashHits(unit, t.FirstHitIds);
                }
            }
            if (t.SecondHitEvent > e.SeenTSecond)
            {
                e.SeenTSecond = t.SecondHitEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the second strike cue also plays if its targets died in the meantime.
                    PlaySound(e, "YY-R2TR");
                    foreach (int id in t.SecondHitIds) PlayImpact(id);
                    ShowHeavySlashHits(unit, t.SecondHitIds);
                }
            }
        }

        // Created by ChatGPT/Codex: Dota attaches red impact particles to each actual victim's hit location.
        void ShowHeavySlashHits(Unit caster, IReadOnlyList<int> ids)
        {
            foreach (int id in ids)
            {
                if (id < 0 || id >= entries.Count) continue;
                var e = entries[id];
                if (e.Hidden) continue;
                SpawnTimed(AbilityVisual.IkkiTHitEffect, caster, id, e.HitLocation, 1f, e.Transform.position, e.Transform.rotation, boneAttachment: e.HitLocation != null);
            }
        }

        // Created by ChatGPT/Codex.
        VfxPlayer.Effect SpawnTimed(string path, Unit owner, int targetId, Transform attachment, float seconds, Vector3 position, Quaternion rotation, bool boneAttachment = false, bool destroyImmediate = false)
        {
            var effect = VfxPlayer.Play(path, attachment != null ? attachment.position : position,
                attachment != null ? attachment.rotation : rotation, boneAttachment: attachment != null && boneAttachment);
            if (effect == null) return null;
            // Created by ChatGPT/Codex: particle model inputs read the actual target entity, not the clock owner.
            // World-origin effects (targetId < 0) carry no CP0 model, matching Dota's PATTACH_WORLDORIGIN.
            if ((uint)targetId < entries.Count) BindParticleModel(effect, entries[targetId]);
            effect.TimeScale = owner.TimeScale;
            effect.Attachment = attachment;
            effect.AttachmentIsBone = attachment != null && boneAttachment;
            timedEffects.Add(new TimedEffect { Effect = effect, ClockOwner = owner, TargetId = targetId, Attachment = attachment, Remaining = seconds, DestroyImmediate = destroyImmediate });
            return effect;
        }

        // Created by ChatGPT/Codex: supplying the model alone would leave particles following its bind pose.
        static void BindParticleModel(VfxPlayer.Effect effect, Entry entry)
        {
            if (effect == null || !effect.IsAlive || entry.ModelPrefab == null) return;
            if (entry.ParticleModel == null) entry.ParticleModel = new SceneModelObject(VfxLibrary.ModelOf(entry.ModelPrefab), entry.Transform.gameObject);
            effect.System.SetControlPointModel(0, entry.ParticleModel.Model, entry.ParticleModel);
        }

        // Created by ChatGPT/Codex: CP1.x carries the ring radius; it persists through death like Dota.
        void ShowPassive(Entry e, Unit unit, bool hidden)
        {
            var passive = IkkiD.Of(unit);
            if (passive == null || hidden)
            {
                ClearPassive(e);
                e.SeenPassiveProc = passive?.LastProcTick ?? -1;
                return;
            }
            if (e.PassiveRing == null)
            {
                e.PassiveRing = VfxPlayer.Play(AbilityVisual.IkkiDRingEffect, e.Transform.position, e.Transform.rotation);
                if (e.PassiveRing != null) VfxPlayer.SetControlPointValue(e.PassiveRing, 1, new Vector3(passive.Radius, 0f, 0f));
            }
            if (passive.LastProcTick > e.SeenPassiveProc)
            {
                bool shifted = e.SeenPassiveProc >= 0 && passive.LastProcTick - e.SeenPassiveProc
                    < passive.MinRecastTicks(unit.TimeScale, boundClient.World.Wtf);
                e.SeenPassiveProc = passive.LastProcTick;
                if (!shifted)
                {
                    // Created by ChatGPT/Codex: the D event has two samples in ikki_sounds.vsndevts.
                    PlaySound(e, Random.Range(0, 2) == 0 ? "YH-D" : "YH-D2");
                    e.PassiveProc?.Destroy();
                    e.PassiveProc = VfxPlayer.Play(AbilityVisual.IkkiDProcEffect, e.Transform.position, e.Transform.rotation);
                    e.PassiveProcRemaining = 2f;
                }
            }
            e.PassiveProcRemaining -= Time.deltaTime * unit.TimeScale;
            if (e.PassiveProcRemaining <= 0f) { e.PassiveProc?.Destroy(); e.PassiveProc = null; }
            if (e.PassiveRing != null)
            {
                e.PassiveRing.TimeScale = unit.TimeScale;
                e.PassiveRing.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
            if (e.PassiveProc != null)
            {
                e.PassiveProc.TimeScale = unit.TimeScale;
                e.PassiveProc.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
        }

        // Created by ChatGPT/Codex.
        static void ClearPassive(Entry e)
        {
            e.PassiveRing?.Destroy(); e.PassiveRing = null;
            e.PassiveProc?.Destroy(); e.PassiveProc = null;
        }

        // Created by ChatGPT/Codex.
        const string ZenitsuBreath = "particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf";
        const string ZenitsuBurst = "particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf";

        // Created by ChatGPT/Codex: the hold, clear cue and bursts follow the caster's drawn simulation.
        bool ShowZenitsuFinisher(Entry e, Unit unit, bool hidden)
        {
            var d = ZenitsuD.Of(unit);
            if (d == null) return false;
            if (NewZenitsuEvent(d.LastFinisherTick, ref e.SeenZenitsuFinisher) && !hidden && d.FinishDuration == ZenitsuD.FinisherDelay)
                PlaySound(e, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_clear" : "Zenitsu/zenitsu_d_clear2");
            if (NewZenitsuEvent(d.LastBurstTick, ref e.SeenZenitsuBurst))
            {
                foreach (int id in d.BurstTargets)
                {
                    if (id < 0 || id >= entries.Count) continue;
                    var target = entries[id];
                    if (target.Hidden || !target.Transform.gameObject.activeSelf) continue;
                    PlaySound(target, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_mark" : "Zenitsu/zenitsu_d_mark2");
                    SpawnTimed(ZenitsuBurst, unit, id, target.HitLocation, 0.75f, target.Transform.position, target.Transform.rotation, boneAttachment: target.HitLocation != null);
                }
            }
            if (!d.Finishing || d.FinishDuration != ZenitsuD.FinisherDelay) return false;
            const string clip = "spell17";
            float rate = ZenitsuD.FinisherRate * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate))
                    state.time = (ZenitsuD.FinisherDelay - unit.LockRemaining) * ZenitsuD.FinisherRate;
                state.speed = rate;
            }
            return true;
        }

        // Created by ChatGPT/Codex: a small reconciliation shift is still the same finisher event.
        static bool NewZenitsuEvent(long tick, ref long seen)
        {
            if (tick <= seen) return false;
            bool shifted = seen >= 0 && tick - seen < ZenitsuD.FinisherDelay / 2f / Simulation.TickDt;
            seen = tick;
            return !shifted;
        }

        // Created by ChatGPT/Codex: cues and height read the same drawn timeline as the paired motion.
        bool ShowZenitsuE(Entry e, Unit unit, bool hidden, bool own)
        {
            var air = ZenitsuE.Of(unit);
            if (air == null) return false;
            const string root = "particles/main/heroes/zenitsu/";
            var at = e.Transform;
            var ground = new Vector3(at.position.x, WorldScale.GroundY(at.position.x, at.position.z), at.position.z);
            if (!air.Airborne || air.Interrupted || ZenitsuE.AirDuration - air.AirRemaining >= ZenitsuE.RiseDuration)
            {
                e.ZenitsuRise?.Stop(); e.ZenitsuRise = null;
            }
            if (!air.Airborne) { e.ZenitsuFall?.Stop(); e.ZenitsuFall = null; }
            if (NewZenitsuEvent(air.LastHitTick, ref e.SeenEHit) && !hidden && air.TargetId >= 0 && air.TargetId < entries.Count)
            {
                var victim = entries[air.TargetId];
                if (!victim.Hidden) PlaySound(victim, "Zenitsu/zenitsu_e_hit");
            }
            if (NewZenitsuEvent(air.LastAirTick, ref e.SeenEAir) && !hidden && air.Airborne)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_lift");
                var rise = SpawnTimed(root + "zenitsu_e/kez_katana_impale.vpcf", unit, -1, null,
                    ZenitsuE.RiseDuration, at.position + Vector3.up * 2f, at.rotation);
                e.ZenitsuRise = rise;
                rise?.SetControlPoint(3, ground + Vector3.up * ((air.AirHeight + ZenitsuE.CasterHeightOffset) * WorldScale.MetersPerUnit), at.rotation);
            }
            if (air.Airborne && (air.Interrupted || air.AirRemaining <= ZenitsuE.FallDuration + ZenitsuE.FallEffectLead)
                && NewZenitsuEvent(air.LastAirTick, ref e.SeenEDrop) && !hidden)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_drop");
                var fall = SpawnTimed(root + "zenitsu_dash/zen_lighting_impale_strike.vpcf", unit, -1, null,
                    ZenitsuE.FallDuration + ZenitsuE.FallEffectLead, at.position + Vector3.up * 2.56f, at.rotation);
                e.ZenitsuFall = fall;
                fall?.SetControlPoint(3, at.position - Vector3.up * 7.68f, at.rotation);
            }
            if (NewZenitsuEvent(air.LastLandTick, ref e.SeenELand) && !hidden)
            {
                SpawnTimed(root + "zenitsu_e/zen_e_dust.vpcf", unit, -1, null, 1.6f, ground, at.rotation);
                // shortcut: stock projected decals, deferred light and inherited flecks are skipped by the VFX runtime; add them when this landing needs full Source parity.
                var crack = SpawnTimed(root + "zenitsu_dash/zen_aftershock_crack.vpcf", unit, -1, null, 1.5f, ground, at.rotation);
                VfxPlayer.SetControlPointValue(crack, 1, Vector3.one * 300f);
                crack?.SetControlPoint(3, ground, at.rotation);
                if (own) FollowCamera.Shake(22f, 0.4f);
            }
            if (!air.Airborne) return false;
            const string clip = "1";
            float rate = 0.7f * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate))
                    state.time = (ZenitsuE.AirDuration - air.AirRemaining) * 0.7f;
                state.speed = rate;
            }
            return true;
        }

        // Created by ChatGPT/Codex: mirror F's route visibility, precast, strike and per-victim sounds.
        bool ShowZenitsuF(Entry e, Unit unit, bool hidden, bool own, Unit viewer)
        {
            var f = ZenitsuF.Of(unit);
            if (own) RouteCamera = null;
            if (f == null) return false;
            const string root = "particles/main/heroes/zenitsu/";
            bool planning = unit.IsAlive && unit.Casting == f;
            int shown = planning && !hidden && (own || viewer != null && unit.Team != viewer.Team) ? f.Points.Count : 0;
            if (shown != e.ShownRouteCount)
            {
                if (shown < e.ShownRouteCount)
                {
                    foreach (var beam in e.RouteEffects) beam.Destroy();
                    e.RouteEffects.Clear(); e.ShownRouteCount = 0;
                }
                var start = WorldScale.ToWorld(e.ShownRouteCount > 0 ? f.Points[e.ShownRouteCount - 1] : f.Origin);
                for (int i = e.ShownRouteCount; i < shown; i++)
                {
                    var end = WorldScale.ToWorld(f.Points[i]);
                    var beam = VfxPlayer.Play(own ? root + "zenitsu_f/zenitsu_range.vpcf" : "particles/main/vfx/warning/zenitsu_f.vpcf", start, Quaternion.identity);
                    if (beam != null)
                    {
                        beam.SetControlPoint(2, own ? start : end, Quaternion.identity);
                        if (own)
                        {
                            beam.SetControlPoint(1, end, Quaternion.identity);
                            VfxPlayer.SetControlPointValue(beam, 4, Vector3.one * 255f);
                            VfxPlayer.SetControlPointValue(beam, 6, Vector3.right);
                        }
                        e.RouteEffects.Add(beam);
                    }
                    if (own)
                    {
                        var precast = VfxPlayer.Play(root + "zenitsu_f/zenitsu_precast_a.vpcf", start, Quaternion.identity);
                        if (precast != null) { precast.SetControlPoint(2, end, Quaternion.identity); e.RouteEffects.Add(precast); }
                    }
                    start = end;
                }
                e.ShownRouteCount = shown;
            }
            foreach (var beam in e.RouteEffects) beam.TimeScale = unit.TimeScale;
            if (own && planning && f.Points.Count > 0) RouteCamera = WorldScale.ToWorld(f.Points[f.Points.Count - 1]);
            if (f.LastReleaseTick > e.SeenFRelease)
            {
                e.SeenFRelease = f.LastReleaseTick;
                e.HeardGodspeedVictims.Clear();
                if (!hidden)
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f, e.Transform.position, e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo");
                }
            }
            if (f.LastStrikeTick > e.SeenFStrike)
            {
                e.SeenFStrike = f.LastStrikeTick;
                if (!hidden)
                {
                    var origin = WorldScale.ToWorld(f.StrikeOrigin) + Vector3.up * 0.5f;
                    var strike = SpawnTimed(root + "zenitsu_f/zenitsu_strike.vpcf", unit, -1, null, 3f, origin, Quaternion.identity);
                    strike?.SetControlPoint(1, origin + Vector3.up * 14f, Quaternion.identity);
                    PlaySound(e, "Zenitsu/zenitsu_F_vfx");
                    // Created by ChatGPT/Codex: the strike particle's original RenderSound cue is played explicitly.
                    PlaySound(e, "Zenitsu/harpystorm_transfer_0" + Random.Range(1, 5));
                    if (own || viewer != null && System.Numerics.Vector2.Distance(viewer.Position, f.StrikeOrigin) <= 1200f)
                        FollowCamera.Shake(12f, 1f);
                }
            }
            foreach (int id in f.HitTargets)
                if (e.HeardGodspeedVictims.Add(id) && !hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            if (!f.Releasing || !unit.IsAlive) return false;
            const string clip = "spell8";
            if (e.Animation?[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, unit.TimeScale)) state.time = ZenitsuF.ReleaseDuration - f.ReleaseRemaining;
                state.speed = unit.TimeScale;
            }
            return true;
        }

        // Created by ChatGPT/Codex: the impulse follows the lifted victim on the caster's clock.
        void ShowZenitsuR(Entry e, Unit unit, bool hidden)
        {
            var r = ZenitsuR.Of(unit);
            if (r == null) return;
            if (!r.OwnTarget || hidden) { e.RImpulse?.Destroy(); e.RImpulse = null; }
            if (NewZenitsuEvent(r.LastAirTick, ref e.SeenRAir) && !hidden && r.OwnTarget && r.TargetId >= 0 && r.TargetId < entries.Count)
            {
                var victim = entries[r.TargetId];
                e.RImpulse = SpawnTimed("particles/main/vfx/vfx_hit_impulse.vpcf", unit, r.TargetId, victim.Transform,
                    r.AirRemaining, victim.Transform.position, victim.Transform.rotation);
            }
            if (r.HitTargets.Count < e.RHitCount) e.RHitCount = r.HitTargets.Count;
            if (unit.LastExecuteAbility == 7 && NewZenitsuEvent(unit.LastExecuteTick, ref e.SeenRRelease)) e.RHitCount = 0;
            while (e.RHitCount < r.HitTargets.Count)
            {
                int id = r.HitTargets[e.RHitCount++];
                if (!hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        // Created by ChatGPT/Codex: T has a world opening, an attached charge seal and retained final contacts.
        void ShowZenitsuT(Entry e, Unit unit, bool hidden)
        {
            var t = ZenitsuT.Of(unit);
            if (t == null) return;
            if (NewZenitsuEvent(t.LastReleaseTick, ref e.SeenDanceRelease))
            {
                e.DanceHitCount = 0;
                if (!hidden) PlaySound(e, "Zenitsu/zenitsu_t_normal");
            }
            if (NewZenitsuEvent(t.LastOpeningTick, ref e.SeenDanceOpening) && !hidden)
            {
                var ground = WorldScale.ToWorld(t.OpeningPosition);
                var shock = SpawnTimed("particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
                    unit, -1, null, 1.5f, ground, Quaternion.identity);
                if (shock != null)
                {
                    VfxPlayer.SetControlPointValue(shock, 1, Vector3.one * t.AftershockRadius);
                    shock.SetControlPoint(3, ground, Quaternion.identity);
                }
            }
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == t && t.LastPulseTick >= 0;
            if (!pulsing) { e.TPulse?.Stop(); e.TPulse = null; }
            else
            {
                if (e.TPulse == null) e.TPulse = VfxPlayer.Play("particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
                    e.Transform.position, e.Transform.rotation);
                if (e.TPulse != null)
                {
                    e.TPulse.TimeScale = unit.TimeScale;
                    e.TPulse.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                }
            }
            while (e.DanceHitCount < t.HitTargets.Count)
            {
                int id = t.HitTargets[e.DanceHitCount++];
                if (!hidden && id >= 0 && id < entries.Count && !entries[id].Hidden)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        // Created by ChatGPT/Codex: the combo's camera remains local; its particles and impacts use the drawn timeline.
        bool ShowZenitsuCombo(Entry e, Unit unit, bool hidden, bool own)
        {
            var g = ZenitsuCombo.Of(unit);
            if (g == null) return false;
            const string root = "particles/main/heroes/zenitsu/";
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == g && g.LastPulseTick >= 0;
            if (!pulsing) { e.ComboPulse?.Stop(); e.ComboPulse = null; }
            else
            {
                if (e.ComboPulse == null) e.ComboPulse = VfxPlayer.Play(root + "zenitsu_shared/4261000_seal.vpcf", e.Transform.position, e.Transform.rotation);
                if (e.ComboPulse != null)
                {
                    e.ComboPulse.TimeScale = unit.TimeScale;
                    e.ComboPulse.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                }
            }
            if (g.BlinkEvent < e.SeenComboBlink) e.SeenComboBlink = g.BlinkEvent;
            if (g.LastBlastTick > e.SeenComboBlast)
            {
                bool shifted = e.SeenComboBlast >= 0 && g.LastBlastTick - e.SeenComboBlast < 12;
                e.SeenComboBlast = g.LastBlastTick;
                if (!hidden && !shifted)
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f,
                        WorldScale.ToWorld(g.LaunchOrigin), e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo");
                }
            }
            if (g.BlinkEvent > e.SeenComboBlink)
            {
                e.SeenComboBlink = g.BlinkEvent;
                if (!hidden) SpawnTimed(root + "zenitsu_g/zen_blinkv2.vpcf", unit, -1, null, 2f,
                    WorldScale.ToWorld(g.BlinkPosition) + Vector3.up * (g.BlinkHeight * WorldScale.MetersPerUnit), Quaternion.identity);
            }
            if (g.LastLightningTick > e.SeenComboLightning)
            {
                bool shifted = e.SeenComboLightning >= 0 && g.LastLightningTick - e.SeenComboLightning < 6;
                e.SeenComboLightning = g.LastLightningTick;
                if (!hidden && !shifted)
                    foreach (var position in g.LightningPositions)
                    {
                        var at = WorldScale.ToWorld(position);
                        var fx = SpawnTimed(root + "zenitsu_g/zenitsu_lighting_strike.vpcf", unit, -1, null, 0.9f, at, Quaternion.identity, destroyImmediate: true);
                        fx?.SetControlPoint(2, at, Quaternion.identity);
                        PlayLightningSound(at);
                    }
            }
            bool music = own && unit.IsAlive && g.Stage >= ThunderComboStage.Cinematic;
            if (e.ComboMusic == null && music)
            {
                e.ComboMusic = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboMusic.playOnAwake = false; e.ComboMusic.spatialBlend = 0f;
            }
            if (e.ComboSfx == null && music)
            {
                e.ComboSfx = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboSfx.playOnAwake = false; e.ComboSfx.spatialBlend = 0f;
            }
            if (e.ComboMusic != null) e.ComboMusic.volume = GameSettings.Current.MusicVolume;
            if (!music)
            {
                if (e.ComboMusic != null) e.ComboMusic.Stop();
            if (e.ComboSfx != null) e.ComboSfx.Stop();
                e.ComboMusicStarted = false;
            }
            else if (!e.ComboMusicStarted)
            {
                e.ComboMusicStarted = true;
                string ostKey = "Zenitsu/zenitsu_G_ost" + (Random.Range(0, 2) == 0 ? "" : "2");
                if (!soundClips.TryGetValue(ostKey, out var ostClip)) soundClips[ostKey] = ostClip = Resources.Load<AudioClip>("Audio/" + ostKey);
                e.ComboMusic.clip = ostClip;
                e.ComboMusic.Play();
            }
            if (unit.LastCastTick > e.SeenComboCast)
            {
                bool shifted = e.SeenComboCast >= 0 && unit.LastCastTick - e.SeenComboCast < 6;
                e.SeenComboCast = unit.LastCastTick;
                if (!shifted)
                {
                    if (unit.LastCastAbility == 9 && own) FollowCamera.Shake(10f, 5f);
                    if (unit.LastCastAbility == 10)
                    {
                        e.HeardComboVictims.Clear();
                        if (own && e.ComboSfx != null)
                        {
                            int sample = Random.Range(0, 3);
                            string qKey = "Zenitsu/zenitsu_G_q" + (sample == 0 ? "" : (sample + 1).ToString());
                            if (!soundClips.TryGetValue(qKey, out var clip)) soundClips[qKey] = clip = Resources.Load<AudioClip>("Audio/" + qKey);
                            if (clip != null) e.ComboSfx.PlayOneShot(clip, GameSettings.Current.SfxVolume);
                        }
                    }
                }
            }
            if (g.InFlight || e.ComboStage >= ThunderComboStage.Flight)
                foreach (int id in ZenitsuD.Of(unit).MarkedTargets)
                    if (e.HeardComboVictims.Add(id) && !hidden && id >= 0 && id < entries.Count && !entries[id].Hidden) PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            string pose = g.Stage == ThunderComboStage.Overcharge ? "spell8"
                : g.Stage == ThunderComboStage.DashPrecast ? "spell8_reserve"
                : g.Stage == ThunderComboStage.Flight || g.Stage == ThunderComboStage.Blink ? "spell9_reserve" : null;
            if (pose != null && !ZenitsuD.Of(unit).Finishing && e.Animation?[pose] is AnimationState state)
            {
                float rate = (g.Stage == ThunderComboStage.DashPrecast ? 1.2f : 1f) * unit.TimeScale;
                if (e.ComboStage != g.Stage || e.Clip != pose) PlayFromStart(e, pose, rate);
                state.speed = rate;
            }
            e.ComboStage = g.Stage;
            return g.Active;
        }

        // Created by ChatGPT/Codex: both the pose and the effect follow the actual charge/dash lifecycle.
        static bool ShowZenitsuChargeAndDash(Entry e, Unit unit, bool hidden)
        {
            bool charging = unit.IsAlive && !unit.IsStunned && (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF || unit.Casting is ZenitsuCombo);
            // Created by ChatGPT/Codex: R's final windup reuses the charge pose without restarting the charge particle.
            var dance = ZenitsuT.Of(unit);
            bool preparing = unit.IsAlive && !unit.IsStunned && (ZenitsuR.Of(unit)?.Stage == ThunderLaunchStage.Windup || dance?.Preparing == true);
            var dash = unit.Dash;
            bool routeDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuF;
            // Created by ChatGPT/Codex: combo Q uses the original enlarged lightning tree.
            bool comboDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuComboDash;
            bool dashing = unit.IsAlive && dash != null && dash.AbilityIndex >= 0 && (unit.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || routeDash || comboDash);
            // Created by ChatGPT/Codex: full E replaces the falling model with the same lightning as its dash.
            bool falling = ZenitsuE.Of(unit)?.Falling == true;
            const string root = "particles/main/heroes/zenitsu/";
            const string chargePath = root + "zenitsu_shared/zenitsu_charge.vpcf";
            string path = hidden ? null : charging ? chargePath
                : comboDash ? root + "zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf"
                : dashing && dance?.Stage == ThunderDanceStage.Passes ? root + "zenitsu_r/zen_dash_lightning.vpcf"
                : routeDash ? root + "zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf"
                : dashing || falling ? root + (falling || ZenitsuChargedDash.IsFullDash(unit) ? "zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf"
                    : "zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf") : null;

            var at = e.Transform;
            if (e.ZenitsuEffectPath != path)
            {
                if (e.ZenitsuEffect is VfxPlayer.Effect previous)
                {
                    if (hidden) previous.Destroy();
                    else
                    {
                        if (e.ZenitsuEffectPath != chargePath)
                            previous.SetControlPoint(2, at.position, at.rotation);
                        previous.Stop();
                    }
                }
                e.ZenitsuEffectPath = path;
                e.ZenitsuEffect = path != null ? VfxPlayer.Play(path, at.position, at.rotation) : null;
                // Created by ChatGPT/Codex.
                BindParticleModel(e.ZenitsuEffect, e);
            }

            // Created by ChatGPT/Codex: airborne staging owns its pose but keeps its lightning attached.
            if (!charging && !dashing && !preparing)
            {
                if (e.ZenitsuEffect != null)
                {
                    e.ZenitsuEffect.TimeScale = unit.TimeScale;
                    e.ZenitsuEffect.SetControlPoint(2, at.position, at.rotation);
                }
                return false;
            }
            string clip = charging || preparing ? "spell9" : routeDash ? "walk" : "spell15";
            float rate = unit.TimeScale * (dashing ? dash.Clock.Scale : 1f);
            // Created by ChatGPT/Codex: F stretches the entire charge pose over its remaining cast after spending D.
            float poseScale = charging && unit.Casting is ZenitsuF f && e.Animation?[clip] != null
                ? e.Animation[clip].length / f.ChargeCastDuration
                : charging && unit.Casting is ZenitsuT t && e.Animation?[clip] != null ? e.Animation[clip].length / t.CastTime : 1f;
            // Created by ChatGPT/Codex: the combo charge pose spans all three seconds without consuming D's reserve.
            if (charging && unit.Casting is ZenitsuCombo g && e.Animation?[clip] != null) poseScale = e.Animation[clip].length / g.CastTime;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate))
                {
                    float elapsed = charging ? unit.Casting is ZenitsuF godspeed ? godspeed.ChargeCastDuration - unit.CastRemaining
                        : unit.Casting.CastTime - unit.CastRemaining
                        : preparing ? dance?.Preparing == true
                            ? (dance.Stage == ThunderDanceStage.CloseWindup ? ZenitsuT.CloseWindupDuration : ZenitsuT.DistantWindupDuration) - dance.StageRemaining
                            : ZenitsuR.WindupDuration - ZenitsuR.Of(unit).StageRemaining : dash.Elapsed;
                    state.time = charging || preparing ? elapsed * poseScale : elapsed % state.length;
                }
                state.speed = rate * poseScale;
            }
            if (e.ZenitsuEffect != null)
            {
                e.ZenitsuEffect.TimeScale = rate;
                e.ZenitsuEffect.SetControlPoint(charging ? 0 : 2, at.position, at.rotation);
            }
            return true;
        }

        // Created by ChatGPT/Codex.
        static void ClearZenitsuEffect(Entry e)
        {
            // Created by ChatGPT/Codex: a rebind or disconnect stops owner-only music and charge particles.
            e.ComboPulse?.Destroy(); e.ComboPulse = null;
            if (e.ComboMusic != null) e.ComboMusic.Stop();
            if (e.ComboSfx != null) e.ComboSfx.Stop();
            e.ComboMusicStarted = false; e.ComboStage = ThunderComboStage.None;
            // Created by ChatGPT/Codex.
            e.TPulse?.Destroy(); e.TPulse = null;
            // Created by ChatGPT/Codex.
            e.RImpulse?.Destroy(); e.RImpulse = null;
            // Created by ChatGPT/Codex.
            foreach (var beam in e.RouteEffects) beam.Destroy();
            e.RouteEffects.Clear(); e.ShownRouteCount = 0;
            // Created by ChatGPT/Codex.
            e.ZenitsuRise?.Destroy(); e.ZenitsuRise = null;
            e.ZenitsuFall?.Destroy(); e.ZenitsuFall = null;
            e.ZenitsuEffect?.Destroy();
            e.ZenitsuEffect = null;
            e.ZenitsuEffectPath = null;
        }

        // Created by ChatGPT/Codex: instantiate the asset for this loadout once per drawn unit.
        Entry Create(int id, string loadout)
        {
            var go = Instantiate(loadout == Loadouts.Zenitsu ? zenitsuModel : unitModel, transform);
            go.name = $"Unit {id}";
            var bg = go.AddComponent<Bodygroups>();
            var anim = go.GetComponent<Animation>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);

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
            var entry = new Entry { Loadout = loadout, ModelPrefab = loadout == Loadouts.Zenitsu ? zenitsuModel : unitModel,
                Transform = go.transform, Animation = anim, Bodygroups = bg, Fades = go.GetComponent<ClipFades>(), Ring = ringRenderer, Renderers = renderers, Resync = true };
            if (entry.ModelPrefab != null) _ = VfxLibrary.ModelOf(entry.ModelPrefab).Geometry;
            if (precachedLoadouts.Add(loadout ?? "")) VfxPlayer.Precache(HeroVisual.For(loadout).Effects);
            // Created by ChatGPT/Codex: hidden dash/flight meshes still need an evaluated skeleton for particle attachments.
            if (anim != null) anim.cullingType = AnimationCullingType.AlwaysAnimate;
            // Created by ChatGPT/Codex: keep the Dota 3D cue local to each hero without dash Doppler shifts.
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 12f;
            audio.maxDistance = 95f;
            entry.Audio = audio;
            // Created by ChatGPT/Codex: these named attachments are imported from the hero's vmdl.
            foreach (var at in go.GetComponentsInChildren<Transform>(true))
            {
                if (at.name == "attach_sword") entry.Sword = at;
                // Created by ChatGPT/Codex: F-F attaches to the sword tip; T uses attach_sword.
                if (at.name == "attach_sword1") entry.SwordTip = at;
                if (at.name == "attach_hitloc") entry.HitLocation = at;
                // Created by ChatGPT/Codex.
                if (at.name == "attach_breath") entry.Breath = at;
            }
            return entry;
        }
    }
}
