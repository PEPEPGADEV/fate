using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public enum CombatCalloutKind : byte
    {
        Block,
        Parry,
        Pierce,
        Clash,
    }

    public readonly struct CombatCallout
    {
        public readonly int UnitId;
        public readonly Vector3 WorldPosition;
        public readonly CombatCalloutKind Kind;

        public CombatCallout(int unitId, Vector3 worldPosition, CombatCalloutKind kind)
        {
            UnitId = unitId;
            WorldPosition = worldPosition;
            Kind = kind;
        }
    }

    [DefaultExecutionOrder(-50)]
    public sealed partial class UnitViews : MonoBehaviour
    {
        sealed class Entry
        {
            public Transform Transform;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public ClipFades Fades;
            public Renderer Ring;
            public Color32 ShownRingColor;
            public bool HasRingColor;
            public Vector3 LastRingGroundPos = new Vector3(float.NaN, 0f, 0f);
            public float LastRingDiameter;
            public float LastRingY;
            public Quaternion LastRingRotation = Quaternion.identity;
            public Renderer[] Renderers;
            // Created by ChatGPT/Codex: every bound effect shares one live pose provider for this drawn hero.
            public GameObject ModelPrefab;
            public SceneModelObject ParticleModel;
            public Unit CurrentUnit;
            public float CurrentTimeScale = 1f;
            public bool Hidden;
            public bool HiddenByInvisibility;
            public bool HiddenInSky;
            public float HeadHeight = 2.25f;
            public long SeenDefenseTick = -1;
            public SimEventKind SeenDefenseKind;
            public long SeenItemUseTick = -1;
            public int SeenItemUseId = -1;
            public long SeenRelicTick = -1;
            public long SeenItemEffectTick = -1;
            public int SeenItemEffectId = -1;
            public VfxPlayer.Effect GuardCharmFx, DanteClockFx, StrashilkaBaitFx;
            public int DanteTickCount;
            public bool DanteClockActive;
            public int SeenStrashilkaOpen, SeenStrashilkaSpawn, SeenStrashilkaStep, SeenStrashilkaThrow;
            public AudioSource StrashilkaWaitAudio;
            public float VanishFadeAlpha = 1f;
            public bool StealthDimmed;
            public long SeenDamagedTick = -1;
            public float HitFlashRemaining;
            public VfxPlayer.Effect StunFx;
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
            public long SeenTeleportTick = -1;
            public VfxPlayer.Effect BoostFx;
            // Created by ChatGPT/Codex: persistent passive ring and the two-second proc burst.
            public VfxPlayer.Effect PassiveRing, PassiveProc;
            public float PassiveProcRemaining;
            public long SeenPassiveProc = -1;
            // Created by ChatGPT/Codex: T's stage and impact events are independent of ordinary cast completions.
            public int SeenTCastId, SeenTStrikeCastId, SeenTStrike, SeenTSecond, TCastVortexCastId, TGhostRemaining;
            public float TGhostTimer, TGhostRate;
            public VfxPlayer.Effect TCastVortex;
            public HeavySlashStage TStage;
            public Transform Sword, SwordTip, HitLocation, LeftHand, RightHand;
            // Created by ChatGPT/Codex: F-F keeps one pose and its sword effect across both moving stages.
            public VfxPlayer.Effect BoostDashSword, IkkiFCastHand, IkkiBoostLeftHand, IkkiBoostRightHand;
            public VfxPlayer.BladeRibbon IkkiSwordRibbon;
            public float IkkiAfterimageAccum;
            public Vector3 IkkiAfterimageLastPos;
            public bool IkkiAfterimageHasPos;
            public BoostDashStage FFStage;
            public int SeenFFSequence, SeenFFStrike;
            // Ikki G combo cast rings, owner-only screen overlay, and music state.
            public VfxPlayer.Effect IkkiComboRings, IkkiComboOverlay;
            public int SeenIkkiComboCast, SeenIkkiComboActivate;
            public bool IkkiComboCasting, IkkiComboMusicStarted;
            // Master & Seal VFX state and event high-water marks.
            public Transform Gun, HandHit;
            public VfxPlayer.Effect SealQPreview, KiritsuguMark, IlyaCastFx, HeraclesAppearFx, HeraclesRoarFx, HeraclesChargeFx;
            public int SeenSealQPreview, SeenSealQArrival, SeenSealW, SeenSealE, SeenSealD;
            public int SeenKiritsuguDash, SeenKiritsuguShot, SeenKiritsuguHit;
            public float KiritsuguHideRemaining;
            public int SeenRinStart, SeenRinShot, SeenRinStones, SeenRinHit;
            public int SeenRinAnimCycle = -1;
            public int SeenIlyaStart, SeenIlyaComplete;
            public int SeenHeraclesSummon, SeenHeraclesRoar, SeenHeraclesSlam;
            public HeraclesStage SeenHeraclesStage;
            public int SeenLenSummon, SeenLenCatDash, SeenLenCatHit, SeenLenPause, SeenLenCarry, SeenLenTrapHit, SeenLenSwap;
            // Created by ChatGPT/Codex: positional one-shots share the unit's drawn transform.
            public AudioSource Audio;
            public AudioLowPassFilter AudioLowPass;
            public readonly HashSet<int> HeardFFVictims = new HashSet<int>();
            public float ActionRemaining, ActionBaseRate = 1f;
            public long SeenAttackTick = -1;
            public bool AttackAnimToggle;
            // After ActionRemaining the clip plays on at this rate until an order or its end; negative: none.
            public float PlayOutRate = -1f;
            public bool PlayingOut;
            public bool Resync;
            public bool WasUsingPredicted;
            public bool WasPairedWithOwn;
            public long PredictedUntilTick = -1;
        }

        // Drawn speed above which the run clip plays, m/s.
        const float RunThreshold = 0.3f;
        // Only smooths the drawn turn: the facing itself turns in Core at the hero's turn rate.
        const float TurnDegreesPerSecond = 1440f;
        // Blend for a model without ClipFades (not imported from a vmdl).
        const float CrossFade = 0.15f;
        const float RingDiameter = 1.28f;

        static readonly Color OwnColor = new Color(0.28f, 0.96f, 0.48f, 0.95f);
        static readonly Color AllyColor = new Color(0.32f, 0.74f, 0.98f, 0.92f);
        static readonly Color EnemyColor = new Color(0.96f, 0.30f, 0.26f, 0.94f);

        [SerializeField] GameNet net;
        [SerializeField] GameObject unitModel;
        // Created by ChatGPT/Codex.
        [SerializeField] GameObject zenitsuModel;
        [SerializeField] GameObject kiritsuguModel;
        [SerializeField] GameObject rinModel;
        [SerializeField] GameObject ilyasvielModel;
        [SerializeField] GameObject berserkerCarModel;
        [SerializeField] GameObject lenModel;
        [SerializeField] GameObject lenCatModel;
        PlayerInput playerInput;

        // A parry burst within this many seconds of the last is the same one on a shifted client timeline.
        const float ParryRepeatSeconds = 0.3f;

        readonly List<Entry> entries = new List<Entry>();
        VfxModelTable modelTable;
        readonly List<CombatCallout> pendingCallouts = new List<CombatCallout>(16);
        readonly HashSet<string> precachedLoadouts = new HashSet<string>();
        // Created by ChatGPT/Codex: collect marks once for the bars drawn this frame.
        readonly HashSet<int> thunderclapMarks = new HashSet<int>();
        // Created by ChatGPT/Codex: clips are resolved on first use and shared by all units.
        static readonly Dictionary<string, AudioClip> soundClips = new Dictionary<string, AudioClip>();
        readonly List<int> deadProjectiles = new List<int>();
        // Effects whose CP0 follows a unit (PATTACH_ABSORIGIN_FOLLOW).
        readonly List<(VfxPlayer.Effect effect, Transform at, Entry entry, int ownerId)> follows = new List<(VfxPlayer.Effect, Transform, Entry, int)>();
        // Created by ChatGPT/Codex: particle registry lifetimes run on the effect owner's ordinary clock.
        sealed class TimedEffect
        {
            public VfxPlayer.Effect Effect;
            public Transform Attachment;
            public int ClockUnitId = -1;
            // Created by ChatGPT/Codex: F-F's rope uses the strike timeline, including the release of D's slow.
            public IkkiFF BoostDash;
            public int TargetId;
            public float Remaining;
            public bool FollowDashClock;
            public bool DestroyImmediate;
        }
        readonly List<TimedEffect> timedEffects = new List<TimedEffect>();
        // Own unit: predicted, smoothing hides per-tick steps and corrections.
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        ClientPrediction boundClient;
        // Created by ChatGPT/Codex: a local training selection changes the prediction timeline per hero.
        int boundUnitId = -1;
        int hoveredUnitId = -1;
        Color hoveredOutlineColor;
        MaterialPropertyBlock block;

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }
        // Created by ChatGPT/Codex: planning follows the last virtual endpoint instead of moving the hero.
        public Vector3? RouteCamera { get; private set; }
        // Created by ChatGPT/Codex: the camera reads the own predicted combo, never a remote player's flight.
        public ZenitsuCombo OwnCombo { get; private set; }

        internal void SetHoveredUnit(int unitId, Color outlineColor)
        {
            hoveredUnitId = unitId;
            hoveredOutlineColor = outlineColor;
            SyncHoverOutline();
        }

        internal void ClearHoveredUnit()
        {
            if (hoveredUnitId < 0) return;
            hoveredUnitId = -1;
            HoverOutlineRenderFeature.Clear();
        }

        void SyncHoverOutline()
        {
            if (hoveredUnitId < 0 || hoveredUnitId >= entries.Count) { HoverOutlineRenderFeature.Clear(); return; }
            var e = entries[hoveredUnitId];
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.Hidden || e.MeshHidden)
            {
                HoverOutlineRenderFeature.Clear();
                return;
            }
            HoverOutlineRenderFeature.SetTarget(e.Renderers, e.Ring, hoveredOutlineColor);
        }

        /// <summary>Drawn transform of a unit by id, null if none; hidden is true for an invisible enemy.</summary>
        public Transform Drawn(int unitId, out bool hidden)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            hidden = e != null && (e.Hidden || !e.Transform.gameObject.activeSelf);
            return e?.Transform;
        }

        internal bool TryGetDrawnSimPosition(int unitId, out System.Numerics.Vector2 simPos)
        {
            var e = (uint)unitId < (uint)entries.Count ? entries[unitId] : null;
            if (e == null || e.CurrentUnit == null || e.Transform == null || !e.Transform.gameObject.activeSelf)
            {
                simPos = default;
                return false;
            }
            simPos = WorldScale.ToSim(e.Transform.position);
            return true;
        }

        public bool TryGetHudAnchor(int unitId, out Vector3 groundPosition, out Vector3 headPosition)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            if (e == null || !e.Transform.gameObject.activeSelf || e.HiddenByInvisibility || e.HiddenInSky)
            {
                groundPosition = headPosition = default;
                return false;
            }
            groundPosition = e.Ring != null ? e.Ring.transform.position : e.Transform.position;
            headPosition = e.Transform.position + Vector3.up * e.HeadHeight;
            return true;
        }

        // Created by ChatGPT/Codex: marks follow the drawn caster's timeline, including local prediction.
        public bool HasThunderclapMark(int targetId) => thunderclapMarks.Contains(targetId);

        /// <summary>Current interpolation delay for other units, in milliseconds.</summary>
        public double RemoteDelayMs => (boundClient?.Remote.DelayTicks ?? 0) * Simulation.TickDt * 1000.0;

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            playerInput = FindFirstObjectByType<PlayerInput>();
            block = new MaterialPropertyBlock();
        }

        static bool IsLocalOwned(Simulation world, Unit unit, int ownUnitId) =>
            ownUnitId >= 0 && unit != null && (unit.Id == ownUnitId || world.GetHero(unit)?.Id == ownUnitId);

        GameObject FindTableModel(string sourcePath)
        {
            if (modelTable == null) modelTable = Resources.Load<VfxModelTable>("vfx/models");
            return modelTable != null ? modelTable.Find(sourcePath) : null;
        }

        GameObject ResolveModelPrefab(Simulation world, Unit unit)
        {
            if (unit == null) return unitModel;
            return unit.Loadout switch
            {
                Loadouts.Zenitsu => zenitsuModel != null ? zenitsuModel : unitModel,
                Loadouts.Kiritsugu => kiritsuguModel != null ? kiritsuguModel : unitModel,
                Loadouts.Rin => rinModel != null ? rinModel : unitModel,
                Loadouts.Ilyasviel => ilyasvielModel != null ? ilyasvielModel : unitModel,
                Loadouts.HeraclesSummon => berserkerCarModel != null ? berserkerCarModel : unitModel,
                Loadouts.Len => unit.MasterIsLenCat && lenCatModel != null ? lenCatModel : (lenModel != null ? lenModel : unitModel),
                Loadouts.HeroDecoy => world?.GetHero(unit)?.Loadout == Loadouts.Zenitsu && zenitsuModel != null ? zenitsuModel : unitModel,
                Loadouts.WardObserver or Loadouts.WardSentry => FindTableModel("models/props_gameplay/default_ward.vmdl") ?? unitModel,
                Loadouts.StrashilkaMine => FindTableModel("models/props_gameplay/neutral_stash.vmdl") ?? unitModel,
                Loadouts.StrashilkaHunter => FindTableModel("models/items/strashilka/bashenan_hei.vmdl") ?? unitModel,
                _ => unitModel,
            };
        }

        void OnEnable()
        {
            VfxPlayer.UnitClockResolver = ResolveUnitClock;
            net.ClientTicked += OnClientTicked;
            net.SnapshotApplied += OnSnapshotApplied;
        }

        void OnDisable()
        {
            net.ClientTicked -= OnClientTicked;
            net.SnapshotApplied -= OnSnapshotApplied;
            ClearHoveredUnit();
            HoverOutlineRenderFeature.ClearStatusEntries();
            FogOfWarView.Clear();
            Bind(null);
            VfxPlayer.UnitClockResolver = null;
            ViewClock.GlobalTimeScale = 1f;
            ViewClock.OwnTimeScale = 1f;
            ViewClock.ResetMapShaderClock();
        }

        void OnDestroy()
        {
            FogOfWarView.Dispose();
            DisposeIkkiAfterimages();
            DisposeSelectionRing();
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
            int activeCount = client != null ? client.World.Units.Count : 0;
            for (int i = activeCount; i < entries.Count; i++)
            {
                entries[i].CurrentUnit = null;
                if (entries[i].Transform.gameObject.activeSelf)
                    entries[i].Transform.gameObject.SetActive(false);
            }
            Own = null;
            // Created by ChatGPT/Codex.
            RouteCamera = null;
            // Created by ChatGPT/Codex.
            OwnCombo = null;
            BeginStatusFxFrame();
            if (client == null)
            {
                GameAudioManager.SuppressMatchMusic = false; ClearHoveredUnit(); HoverOutlineRenderFeature.ClearStatusEntries(); FogOfWarView.Clear(); Bind(null);
                ViewClock.GlobalTimeScale = 1f; ViewClock.OwnTimeScale = 1f; ViewClock.StepMapShaderClock(Time.deltaTime, 1f, VfxPlayer.Paused);
                return;
            }
            Bind(client);

            bool ownComboMusicPlaying = false;

            smoothing.Decay(Time.deltaTime);
            // Others: server snapshots, slightly in the past, adaptive delay (advanced by GameNet each frame).
            var remote = client.Remote;
            float t = (float)net.Network.TimeManager.GetTickPercentAsDouble();
            var world = client.World;
            ViewClock.GlobalTimeScale = world.GlobalTimeScale;
            ViewClock.StepMapShaderClock(Time.deltaTime, ViewClock.GlobalTimeScale, VfxPlayer.Paused);
            var ownUnit = world.GetUnit(client.OwnUnitId);
            ViewClock.OwnTimeScale = ownUnit?.TimeScale ?? world.GlobalTimeScale;
            var ownMaster = world.GetMaster(ownUnit);
            var ownHeracles = HeraclesCharge.Of(ownMaster);
            var ownE = ZenitsuE.Of(ownUnit);

            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                bool ownHeroUnit = predicted.Id == client.OwnUnitId;
                bool localOwned = IsLocalOwned(world, predicted, client.OwnUnitId);
                // Keep a unit paired with the own hero in Zenitsu E or Heracles grab on the same predicted timeline until remote catches up.
                bool pairedWithOwn = !localOwned && ownUnit != null
                    && ((ownE != null && ownE.OwnTarget && ownE.TargetId == predicted.Id)
                        || (ownHeracles != null && ownHeracles.GrabOwned && ownHeracles.GrabbedUnitId == predicted.Id)
                        || (ZenitsuE.Of(predicted) is ZenitsuE casterE && casterE.OwnTarget && casterE.TargetId == ownUnit.Id));
                if (i < entries.Count)
                {
                    if (pairedWithOwn) { entries[i].WasPairedWithOwn = true; entries[i].PredictedUntilTick = world.Tick; }
                    else if (entries[i].WasPairedWithOwn)
                    {
                        entries[i].WasPairedWithOwn = false;
                        entries[i].PredictedUntilTick = world.Tick + SnapshotChunks.TicksPerSnapshot;
                    }
                }
                bool usePredicted = localOwned || pairedWithOwn
                    || (i < entries.Count && !double.IsNaN(remote.RenderTick) && remote.RenderTick < entries[i].PredictedUntilTick);
                var drawnWorld = usePredicted ? world : remote.World;
                var unit = usePredicted ? predicted : remote.World.GetUnit(predicted.Id);

                var loadout = (unit ?? predicted).Loadout;
                var desiredPrefab = ResolveModelPrefab(drawnWorld, unit ?? predicted);
                if (i == entries.Count)
                {
                    entries.Add(Create(i, loadout, desiredPrefab));
                }
                else if (entries[i].Loadout != loadout || entries[i].ModelPrefab != desiredPrefab)
                {
                    var prev = entries[i];
                    bool sameLoadoutVariant = prev.Loadout == loadout && !prev.Resync;
                    CleanupEntry(prev, i, dropTimed: !sameLoadoutVariant);
                    Destroy(prev.Transform.gameObject);
                    var next = Create(i, loadout, desiredPrefab);
                    if (sameLoadoutVariant)
                    {
                        CopyMasterCounters(prev, next);
                        next.WasUsingPredicted = prev.WasUsingPredicted;
                        next.SeenDamagedTick = prev.SeenDamagedTick;
                        next.HitFlashRemaining = prev.HitFlashRemaining;
                    }
                    entries[i] = next;
                }
                var e = entries[i];
                if (pairedWithOwn) { e.WasPairedWithOwn = true; e.PredictedUntilTick = world.Tick; }
                if (unit == null)
                {
                    e.CurrentUnit = null; e.CurrentTimeScale = ViewClock.GlobalTimeScale;
                    // Created by ChatGPT/Codex: no passive effect for a hero missing from this timeline.
                    CleanupEntry(e, i, dropTimed: false);
                    if (e.Transform.gameObject.activeSelf) e.Transform.gameObject.SetActive(false);
                    e.Resync = true;
                    continue;
                }
                e.CurrentUnit = unit;
                e.CurrentTimeScale = unit.TimeScale;
                if (e.ParticleModel != null) e.ParticleModel.UnitTimeScale = unit.TimeScale;
                ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio, e.AudioLowPass, unit.TimeScale);
                float unitDt = Time.deltaTime * unit.TimeScale;
                if (e.KiritsuguHideRemaining > 0f) e.KiritsuguHideRemaining = Mathf.Max(0f, e.KiritsuguHideRemaining - unitDt);
                if (e.ActionRemaining > 0f && !float.IsPositiveInfinity(e.ActionRemaining))
                    e.ActionRemaining = Mathf.Max(0f, e.ActionRemaining - unitDt);
                if (!e.Transform.gameObject.activeSelf)
                    e.Transform.gameObject.SetActive(true);
                bool drawn = usePredicted
                    ? smoothing.TryGetPosition(unit.Id, t, out var p)
                    : remote.TryGetPosition(unit.Id, out p);
                var pos = WorldScale.ToWorld(drawn ? p : unit.Position);
                var curPos = e.Transform.position;
                // Created by ChatGPT/Codex: vertical staging does not count as walking speed.
                var delta = new Vector3(pos.x - curPos.x, 0f, pos.z - curPos.z);

                // Created by ChatGPT/Codex: flight lifts the model and bars; its target ring stays on the ground.
                bool drawnHeight = usePredicted
                    ? smoothing.TryGetHeight(unit.Id, t, out var h)
                    : remote.TryGetHeight(unit.Id, out h);
                float height = (drawnHeight ? h : drawnWorld.UnitHeight(unit)) * WorldScale.MetersPerUnit;
                var worldPos = new Vector3(pos.x, pos.y + height, pos.z);
                bool transformMoved = (curPos - worldPos).sqrMagnitude > 1e-10f;
                if (transformMoved) e.Transform.position = worldPos;

                float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
                float unitSpeed = speed / Mathf.Max(0.05f, unit.TimeScale);
                bool rotChanged = false;
                if (unit.IsAlive && !(unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed))
                {
                    // Created by ChatGPT/Codex: W's corners and Master manifestations turn without lag.
                    var rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    bool snapTurn = unit.Kind != UnitKind.Hero
                        || (unit.Dash is DashState route && route.AbilityIndex >= 0 && unit.Abilities[route.AbilityIndex] is ZenitsuW)
                        || ZenitsuR.Of(unit)?.Sequencing == true || ZenitsuT.Of(unit)?.Sequencing == true;
                    var prevRot = e.Transform.rotation;
                    var nextRot = snapTurn ? rotation
                        : Quaternion.RotateTowards(prevRot, rotation, TurnDegreesPerSecond * Time.deltaTime * unit.TimeScale);
                    if (prevRot.x != nextRot.x || prevRot.y != nextRot.y || prevRot.z != nextRot.z || prevRot.w != nextRot.w)
                    {
                        e.Transform.rotation = nextRot;
                        rotChanged = true;
                    }
                }
                PlaceSelectionRing(e, unit, pos, transformMoved || rotChanged);

                if (e.Resync || e.WasUsingPredicted != usePredicted)
                {
                    MarkSeen(e, drawnWorld, unit, resetActive: e.Resync);
                    SyncStatusSeen(e, unit, resetActive: e.Resync);
                    e.Resync = false;
                    e.WasUsingPredicted = usePredicted;
                }
                bool parkedMaster = unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Parked;
                bool despawnedCompanion = (unit.Kind == UnitKind.Summon || unit.Kind == UnitKind.Decoy || unit.Kind == UnitKind.Ward) && !unit.IsAlive;
                bool hidden = parkedMaster || despawnedCompanion || unit.IsHiddenByItem
                    || (ownUnit != null && !drawnWorld.IsVisibleToTeam(unit, ownUnit.Team));

                ShowCastEvents(e, drawnWorld, unit, usePredicted, localOwned, hidden);
                if (unit.LastAttackTick < e.SeenAttackTick) e.SeenAttackTick = unit.LastAttackTick;
                if (unit.LastAttackTick > e.SeenAttackTick)
                {
                    bool shifted = usePredicted && e.SeenAttackTick >= 0 && unit.LastAttackTick - e.SeenAttackTick < 6;
                    e.SeenAttackTick = unit.LastAttackTick;
                    if (!shifted && !hidden && unit.IsAlive && unit.Casting == null && unit.Dash == null && e.Animation != null)
                    {
                        e.AttackAnimToggle = !e.AttackAnimToggle;
                        string clip = e.AttackAnimToggle ? "attack_1" : "attack_2";
                        if (e.Animation[clip] == null) clip = "attack_1";
                        if (e.Animation[clip] != null)
                        {
                            e.ActionBaseRate = 1.25f;
                            e.ActionRemaining = 0.65f;
                            e.PlayOutRate = -1f;
                            e.PlayingOut = false;
                            PlayFromStart(e, clip, e.ActionBaseRate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                }
                if (unitSpeed > RunThreshold && unit.Casting == null && unit.Dash == null && unit.AttackSwingRemaining <= 0f
                    && (e.Clip == "attack_1" || e.Clip == "attack_2"))
                    e.ActionRemaining = 0f;
                ShowItemVisuals(e, drawnWorld, unit, hidden);
                bool strashilkaActing = ShowStrashilka(e, drawnWorld, unit, hidden);
                // Created by ChatGPT/Codex: windup, swing and recovery do not masquerade as new casts.
                ShowHeavySlash(e, i, unit, hidden, ownHeroUnit);
                // Created by ChatGPT/Codex: a miss preserves the frozen pose during the first part of its stun.
                ShowBoostDash(e, unit, hidden, ownHeroUnit);
                ShowIkkiCombo(e, unit, hidden, ownHeroUnit);
                bool masterActing = ShowMasterAndCompanions(e, drawnWorld, unit, localOwned, hidden, ownUnit, unitSpeed);
                ShowKiritsuguMark(e, unit, hidden);
                // Created by ChatGPT/Codex: read the charge and dash from the drawn simulation timeline.
                bool zenitsuActing = ShowZenitsuChargeAndDash(e, unit, hidden);
                zenitsuActing |= ShowZenitsuFinisher(e, unit, hidden);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuE(e, unit, hidden, ownHeroUnit);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuF(e, unit, hidden, ownHeroUnit, ownUnit);
                // Created by ChatGPT/Codex.
                ShowZenitsuR(e, unit, hidden);
                // Created by ChatGPT/Codex.
                ShowZenitsuT(e, unit, hidden);
                // Created by ChatGPT/Codex.
                zenitsuActing |= ShowZenitsuCombo(e, unit, hidden, ownHeroUnit);
                if (ownHeroUnit) OwnCombo = ZenitsuCombo.Of(unit);
                if (ZenitsuD.Of(unit) is ZenitsuD d) thunderclapMarks.UnionWith(d.MarkedTargets);
                // A cast ended without completing (stun, death) drops its clip at once.
                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick;
                bool downedMaster = unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed;
                bool vanishFading = !hidden && VanishStepModifier.Of(unit) is VanishStepModifier vsm && !vsm.Hidden;
                bool specialActing = masterActing || zenitsuActing || strashilkaActing || vanishFading
                    || IkkiFF.Of(unit)?.Stage == BoostDashStage.Hold;
                bool clipActing = unit.IsAlive && !downedMaster && !specialActing && !unit.IsStunned && !interrupted
                    && (e.ActionRemaining > 0f || PlayOut(e, unit));
                if (clipActing && e.ActionRemaining > 0f && !float.IsPositiveInfinity(e.ActionRemaining)
                    && e.Clip != null && e.Animation?[e.Clip] is AnimationState actSt)
                    actSt.speed = e.ActionBaseRate * unit.TimeScale;
                bool acting = (unit.IsAlive && !downedMaster && specialActing) || clipActing;
                bool stopHiddenIdle = hidden
                    && (e.ParticleModel == null || !VfxPlayer.HasBoundModelEffect(e.ParticleModel))
                    && !HasActiveBoneEffects(e, i);
                if (vanishFading)
                    Play(e, "stand", unit.TimeScale, unit.TimeScale);
                else if (!acting && !parkedMaster && !despawnedCompanion && !stopHiddenIdle && unit.Kind != UnitKind.Ward)
                {
                    float idleRate = !unit.IsAlive || downedMaster ? drawnWorld.GlobalTimeScale : unit.TimeScale;
                    Play(e, (!unit.IsAlive || downedMaster) ? "death"
                        : unit.Dash != null ? "spell_one"
                        : !unit.IsStunned && unitSpeed > RunThreshold ? "walk"
                        : "stand", idleRate, idleRate);
                }
                else if ((parkedMaster || despawnedCompanion || (!acting && stopHiddenIdle)) && e.Clip != null)
                {
                    if (e.Animation != null) e.Animation.Stop();
                    e.Clip = null;
                }

                FreezeDashClip(e, unit);

                if (localOwned && unit.Kind == UnitKind.Master && playerInput?.ControllingMaster == true
                    && unit.MasterState == MasterState.Active && unit.MasterIsLenCat)
                    Own = e.Transform;
                else if (ownHeroUnit && Own == null)
                    Own = e.Transform;

                bool heraclesHidden = unit.Loadout == Loadouts.HeraclesSummon
                    && HeraclesCharge.Of(drawnWorld.GetUnit(unit.OwnerUnitId))?.Stage == HeraclesStage.Appear;
                bool kiritsuguDashHidden = unit.Loadout == Loadouts.Kiritsugu && e.KiritsuguHideRemaining > 0f;
                bool meshHidden = hidden || heraclesHidden || kiritsuguDashHidden
                    || (ZenitsuChargedDash.IsFullDash(unit) && e.ZenitsuEffect != null)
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
                e.HiddenByInvisibility = hidden;
                e.HiddenInSky = ZenitsuCombo.Of(unit)?.Hidden == true;
                e.Hidden = hidden || unit.IsComboProtected || unit.Kind == UnitKind.Summon || downedMaster;
                e.Ring.enabled = !hidden && !e.HiddenInSky && unit.IsAlive && unit.Kind != UnitKind.Summon && !downedMaster && GameSettings.Current.SelectionRings;
                if (e.ComboMusic != null && e.ComboMusic.isPlaying) ownComboMusicPlaying = true;
                bool sameTeam = ownUnit != null && unit.Team == ownUnit.Team;
                if (e.Ring.enabled)
                {
                    var ringColor = unit.Kind == UnitKind.Ward
                        ? (unit.Loadout == Loadouts.WardSentry ? new Color(0.28f, 0.78f, 1f, 0.90f) : new Color(0.96f, 0.80f, 0.28f, 0.90f))
                        : localOwned ? OwnColor : sameTeam ? AllyColor : EnemyColor;
                    if (playerInput?.InspectedUnitId == unit.Id)
                        ringColor = Color.Lerp(ringColor, Color.white, 0.45f);
                    Color32 c32 = ringColor;
                    if (!e.HasRingColor || e.ShownRingColor.r != c32.r || e.ShownRingColor.g != c32.g
                        || e.ShownRingColor.b != c32.b || e.ShownRingColor.a != c32.a)
                    {
                        e.ShownRingColor = c32;
                        e.HasRingColor = true;
                        e.Ring.sharedMaterial = GetRingMaterial(c32);
                    }
                }
                // Created by ChatGPT/Codex: passive visuals use the same drawn world as their hero.
                ShowPassive(e, unit, hidden);
                ShowIkkiCombatBoost(e, i, unit, hidden);
                ShowIkkiSwordRibbon(e, unit, hidden);
                CollectUnitStatusFx(e, unit, hidden, downedMaster);
            }
            StepIkkiAfterimages();
            StepPendingIkkiFFHits();
            SyncHoverOutline();
            CommitStatusFxFrame();
            FogOfWarView.Update(world, ownUnit, this, net.CurrentLobbyPhase == LobbyPhase.InMatch);
            GameAudioManager.SuppressMatchMusic = ownComboMusicPlaying;

            DrawProjectiles(world, t, ownProjectiles, client.OwnUnitId, own: true);
            DrawProjectiles(remote.World, remote.TicksPastWorld, remoteProjectiles, client.OwnUnitId, own: false);
            // Created by ChatGPT/Codex: update attachments after all heroes have reached their drawn positions.
            for (int i = timedEffects.Count - 1; i >= 0; i--)
            {
                var fx = timedEffects[i];
                var owner = ResolveDrawnUnit(fx.ClockUnitId);
                float mult = fx.BoostDash != null
                    ? (fx.BoostDash.Stage == BoostDashStage.Strike ? owner?.Dash?.Clock.Scale ?? fx.BoostDash.StrikeClockScale : fx.BoostDash.StrikeClockScale)
                    : fx.FollowDashClock ? owner?.Dash?.Clock.Scale ?? 1f : 1f;
                fx.Effect.ClockMultiplier = mult;
                float scale = ResolveUnitClock(fx.ClockUnitId) * mult;
                fx.Remaining -= Time.deltaTime * scale;
                bool hidden = fx.TargetId >= 0 && (fx.TargetId >= entries.Count || entries[fx.TargetId].HiddenByInvisibility
                    || !entries[fx.TargetId].Transform.gameObject.activeSelf);
                if (!fx.Effect.IsAlive || hidden)
                {
                    fx.Effect.Destroy(); timedEffects.RemoveAt(i); continue;
                }
                if (fx.Remaining <= 0f)
                {
                    if (fx.DestroyImmediate) fx.Effect.Destroy();
                    else fx.Effect.Stop();
                    timedEffects.RemoveAt(i);
                }
            }

            for (int i = follows.Count - 1; i >= 0; i--)
            {
                var (effect, at, entry, ownerId) = follows[i];
                if (!effect.IsAlive || at == null) { follows.RemoveAt(i); continue; }
                if (entry.HiddenByInvisibility || !entry.Transform.gameObject.activeSelf)
                {
                    effect.Destroy(); follows.RemoveAt(i); continue;
                }
                effect.ClockMultiplier = ResolveDrawnUnit(ownerId)?.Dash?.Clock.Scale ?? 1f;
                effect.SetControlPoint(0, at.position, at.rotation);
            }
        }
    }
}
