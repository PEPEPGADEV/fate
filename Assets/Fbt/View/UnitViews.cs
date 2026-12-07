using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

[assembly: InternalsVisibleTo("Fbt.View.Tests")]

namespace Fbt.View
{
    public enum CombatCalloutKind : byte
    {
        Block,
        Parry,
        Pierce,
        Clash,
        TremorBurst,
        WardDestroyed,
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
        partial interface IUnitLoadoutView
        {
            void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive);
            void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed);
            void OnPauseChanged(UnitViews owner, Entry e, bool paused) { }
            void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) { }
            string ResolveIdleClip(Simulation world, Unit unit, Animation anim) => null;
            string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult) { speedMult = 1f; return null; }
            bool SnapsTurn(Unit unit) => false;
            bool IsComboMusicActive => false;
        }

        sealed class Entry
        {
            public Transform Transform, HitLocation;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public ClipFades Fades;
            public Renderer Ring;
            public Color32 ShownRingColor;
            public bool HasRingColor, OrderFlashEnemy;
            public float OrderFlashElapsed = -1f, LastRingDiameter, LastRingY;
            public Vector3 LastRingGroundPos = new Vector3(float.NaN, 0f, 0f);
            public Quaternion LastRingRotation = Quaternion.identity;
            public Renderer[] Renderers;
            public GameObject ModelPrefab;
            public SceneModelObject ParticleModel;
            public AudioSource Audio, VoiceAudio, ComboMusic, StrashilkaWaitAudio;
            public AudioLowPassFilter AudioLowPass;

            public string Loadout, Clip, ScaledAnimClip;
            public IUnitLoadoutView LoadoutView;
            public Unit CurrentUnit;
            public float CurrentTimeScale = 1f, HeadHeight = 2.25f;
            public bool UntargetableForHud, HiddenByFog, HiddenInSky, MeshHidden;

            public float UnscaledAnimSpeed, LastAppliedAnimSpeed, LastAppliedAnimMult = 1f;
            public float ActionRemaining, ActionBaseRate = 1f, PlayOutRate = -1f, DeathElapsed = -1f;
            public bool ActionIgnoresStun, ActionIgnoresInterrupt, AttackAnimToggle;
            public long SeenAttackTick = -1, SeenTeleportTick = -1, SeenTurnTeleportTick = -1, SeenDamagedTick = -1;

            public uint SeenEventId;
            public int SeenCastSeq, SeenExecuteSeq, SeenDashEndSeq, SeenBleedStacks;
            public readonly PredictedEventFilter PredictedEvents = new PredictedEventFilter();
            public float HitFlashRemaining, KnockbackTrailTimer = -1f, BleedBurstRemaining, BleedApplyCooldown;
            public VfxPlayer.Effect StunFx, BoostFx, KiritsuguMark, BleedLoopFx, BleedBurstFx;
            public VfxPlayer.Effect GuardCharmFx, DanteClockFx, StrashilkaBaitFx;
            public int SeenStrashilkaOpen, SeenStrashilkaSpawn, SeenStrashilkaStep, SeenStrashilkaThrow;
            public float RenderedAlpha = 1f;
            public Color RenderedTint = Color.white;
            public bool UsingTranslucentMaterials, RenderedStealth, RenderedChameleon;
            public Material[][] DefaultMaterials;
            public Material[][] TranslucentMaterials;
            public UnityEngine.Rendering.ShadowCastingMode[] DefaultShadowModes;

            public int SeenTCastId, TGhostRemaining;
            public HeavySlashStage TStage;

            public bool Resync, WasUsingPredicted, WasUsingPredictedPose;
            public Vector3 PoseBlendOffset;
        }

        // Drawn speed above which the run clip plays, m/s.
        const float RunThreshold = 0.3f;
        // Only smooths the drawn turn: the facing itself turns in Core at the hero's turn rate.
        const float TurnDegreesPerSecond = 1440f;
        // Blend for a model without ClipFades (not imported from a vmdl).
        const float CrossFade = 0.15f;
        const float RingDiameter = 1.28f;
        const float OrderFlashDuration = 0.60f;

        static readonly Color OwnColor = new Color(0.28f, 0.96f, 0.48f, 0.95f);
        static readonly Color AllyColor = new Color(0.32f, 0.74f, 0.98f, 0.92f);
        static readonly Color EnemyColor = new Color(0.96f, 0.30f, 0.26f, 0.94f);

        [SerializeField] GameNet net;
        [SerializeField] GameObject unitModel;
        [SerializeField] GameObject zenitsuModel;
        [SerializeField] GameObject vespaModel;
        [SerializeField] GameObject vespaHarpoonModel;
        [SerializeField] GameObject liShuwenModel;
        [SerializeField] GameObject leiHengModel;
        [SerializeField] GameObject metalBatModel;
        [SerializeField] GameObject kiritsuguModel;
        [SerializeField] GameObject rinModel;
        [SerializeField] GameObject ilyasvielModel;
        [SerializeField] GameObject berserkerCarModel;
        [SerializeField] GameObject lenModel;
        [SerializeField] GameObject lenCatModel;
        [SerializeField] GameObject shiroModel;
        PlayerInput playerInput;

        readonly List<Entry> entries = new List<Entry>();
        readonly MapPropViews mapPropViews = new MapPropViews();
        VfxModelTable modelTable;
        readonly List<CombatCallout> pendingCallouts = new List<CombatCallout>(16);
        readonly HashSet<string> precachedLoadouts = new HashSet<string>();
        static readonly Dictionary<string, AudioClip> soundClips = new Dictionary<string, AudioClip>();
        readonly List<int> deadProjectiles = new List<int>();
        // Effects whose CP0 follows a unit (PATTACH_ABSORIGIN_FOLLOW).
        readonly List<(VfxPlayer.Effect effect, Transform at, Entry entry, int ownerId)> follows = new List<(VfxPlayer.Effect, Transform, Entry, int)>();

        sealed class TimedEffect
        {
            public VfxPlayer.Effect Effect;
            public Transform Attachment;
            public int ClockUnitId = -1;
            public IkkiFF BoostDash;
            public int TargetId;
            public float Remaining;
            public float BaseClockMultiplier = 1f;
            public bool FollowDashClock;
            public bool DestroyImmediate;
        }
        readonly List<TimedEffect> timedEffects = new List<TimedEffect>();
        readonly VisualSmoothing smoothing = new VisualSmoothing();
        ClientPrediction boundClient;
        int boundUnitId = -1;
        int hoveredUnitId = -1;
        Color hoveredOutlineColor;
        MaterialPropertyBlock block;

        bool pausedFromWorld;
        bool wasWorldPaused;
        float pausedTickFrac;
        float frameDt;

        internal struct DisorientCameraState
        {
            public bool Active;
            public float YawDegrees;
            public float LastStepDegrees;
            public float Remaining;
            public float TotalDuration;
            public int HitSeq;
        }

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }
        public bool HasWorld => boundClient?.World != null;
        public Vector3? RouteCamera { get; private set; }
        public ZenitsuCombo OwnCombo { get; private set; }
        internal DisorientCameraState DisorientCamera { get; private set; }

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

        internal void FlashOrderRing(int unitId, bool isEnemy)
        {
            if ((uint)unitId >= (uint)entries.Count) return;
            var e = entries[unitId];
            if (e == null) return;
            e.OrderFlashElapsed = 0f;
            e.OrderFlashEnemy = isEnemy;
        }

        void SyncHoverOutline()
        {
            if (hoveredUnitId < 0 || hoveredUnitId >= entries.Count) { HoverOutlineRenderFeature.Clear(); return; }
            var e = entries[hoveredUnitId];
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.UntargetableForHud || e.MeshHidden)
            {
                HoverOutlineRenderFeature.Clear();
                return;
            }
            HoverOutlineRenderFeature.SetTarget(e.Renderers, e.Ring, hoveredOutlineColor);
        }

        /// <summary>Drawn transform of a unit by id, null if none; hidden is true for an untargetable/fogged enemy.</summary>
        public Transform Drawn(int unitId, out bool hidden)
        {
            var e = unitId >= 0 && unitId < entries.Count ? entries[unitId] : null;
            hidden = e != null && (e.UntargetableForHud || e.Transform == null || !e.Transform.gameObject.activeSelf);
            return e != null && e.Transform != null ? e.Transform : null;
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
            if (sumiEScreenActive || e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.HiddenByFog || e.HiddenInSky)
            {
                groundPosition = headPosition = default;
                return false;
            }
            groundPosition = e.Ring != null ? e.Ring.transform.position : e.Transform.position;
            headPosition = e.Transform.position + Vector3.up * e.HeadHeight;
            return true;
        }

        /// <summary>Current interpolation delay for other units, in milliseconds.</summary>
        public double RemoteDelayMs => boundClient == null ? 0.0
            : boundClient.IsLocalHost ? Simulation.TickDt * 1000.0
            : boundClient.Remote.DelayTicks * Simulation.TickDt * 1000.0;

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            playerInput = FindFirstObjectByType<PlayerInput>();
            block = new MaterialPropertyBlock();
        }

        static bool IsLocalOwned(Simulation world, Unit unit, int ownUnitId) =>
            ownUnitId >= 0 && unit != null && (unit.Id == ownUnitId || world.GetHero(unit)?.Id == ownUnitId);

        bool IsPointVisible(System.Numerics.Vector2 simPos)
        {
            var world = boundClient?.World;
            if (world == null || boundClient.OwnUnitId < 0) return true;
            var ownUnit = world.GetUnit(boundClient.OwnUnitId);
            if (ownUnit == null) return true;
            return FogOfWarView.TrySampleSimPointVisible(simPos, out bool vis, ownUnit.Team)
                ? vis
                : world.HasTeamSight(simPos, ownUnit.Team);
        }

        GameObject FindTableModel(string sourcePath)
        {
            if (modelTable == null) modelTable = Resources.Load<VfxModelTable>("vfx/models");
            var found = modelTable != null ? modelTable.Find(sourcePath) : null;
            return found != null ? found : unitModel;
        }

        GameObject ResolveHeroPrefab(string loadout) => loadout switch
        {
            Loadouts.Zenitsu => zenitsuModel != null ? zenitsuModel : unitModel,
            Loadouts.Vespa => vespaModel != null ? vespaModel : unitModel,
            Loadouts.LiShuwen => liShuwenModel != null ? liShuwenModel : unitModel,
            Loadouts.LeiHeng => leiHengModel != null ? leiHengModel : unitModel,
            Loadouts.MetalBat => metalBatModel != null ? metalBatModel : unitModel,
            _ => unitModel,
        };

        GameObject ResolveModelPrefab(Simulation world, Unit unit)
        {
            if (unit == null) return unitModel;
            return unit.Loadout switch
            {
                Loadouts.Zenitsu or Loadouts.Vespa or Loadouts.LiShuwen or Loadouts.LeiHeng or Loadouts.MetalBat => ResolveHeroPrefab(unit.Loadout),
                Loadouts.Kiritsugu => kiritsuguModel != null ? kiritsuguModel : unitModel,
                Loadouts.Rin => rinModel != null ? rinModel : unitModel,
                Loadouts.Ilyasviel => ilyasvielModel != null ? ilyasvielModel : unitModel,
                Loadouts.HeraclesSummon => berserkerCarModel != null ? berserkerCarModel : unitModel,
                Loadouts.Len => unit.MasterIsLenCat && lenCatModel != null ? lenCatModel : (lenModel != null ? lenModel : unitModel),
                Loadouts.Shiro => shiroModel != null ? shiroModel : unitModel,
                Loadouts.HeroDecoy => ResolveHeroPrefab(world?.GetHero(unit)?.Loadout),
                Loadouts.WardObserver or Loadouts.WardSentry => FindTableModel("models/props_gameplay/default_ward.vmdl"),
                Loadouts.StrashilkaMine => FindTableModel("models/props_gameplay/neutral_stash.vmdl"),
                Loadouts.StrashilkaHunter => FindTableModel("models/items/strashilka/bashenan_hei.vmdl"),
                _ => unitModel,
            };
        }

        void SyncWorldPause(bool worldPaused)
        {
            if (worldPaused)
            {
                if (!wasWorldPaused)
                {
                    pausedTickFrac = net != null && net.Network != null && net.Network.TimeManager != null
                        ? (float)net.Network.TimeManager.GetTickPercentAsDouble()
                        : 0f;
                    SetPresentationPaused(true);
                }
                wasWorldPaused = true;
                pausedFromWorld = true;
                VfxPlayer.Paused = true;
                return;
            }
            if (wasWorldPaused)
            {
                wasWorldPaused = false;
                SetPresentationPaused(false);
            }
            if (pausedFromWorld)
            {
                pausedFromWorld = false;
                VfxPlayer.Paused = false;
            }
        }

        void SetPresentationPaused(bool paused)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null) continue;
                if (e.Animation != null) e.Animation.enabled = !paused;
                PauseSource(e.Audio, paused);
                PauseSource(e.VoiceAudio, paused);
                PauseSource(e.StrashilkaWaitAudio, paused);
                PauseSource(e.ComboMusic, paused);
                e.LoadoutView?.OnPauseChanged(this, e, paused);
            }
            for (int i = 0; i < lightningPool.Count; i++)
                PauseSource(lightningPool[i], paused);
        }

        static void PauseSource(AudioSource src, bool paused)
        {
            if (src == null) return;
            if (paused)
            {
                if (src.isPlaying) src.Pause();
            }
            else if (src.clip != null)
            {
                src.UnPause();
            }
        }

        void OnEnable()
        {
            VfxPlayer.UnitClockResolver = ResolveUnitClock;
            if (net == null) return;
            net.ClientTicked += OnClientTicked;
            net.SnapshotApplied += OnSnapshotApplied;
        }

        void OnDisable()
        {
            if (net != null)
            {
                net.ClientTicked -= OnClientTicked;
                net.SnapshotApplied -= OnSnapshotApplied;
            }
            SyncWorldPause(false);
            ClearHoveredUnit();
            ClearWorldAndOverlayFx(); HideShiroWorldVisuals(); ClearProjectilePoseTracks();
            mapPropViews.Dispose();
            FogOfWarView.Clear();
            BaseZoneView.HideAll();
            Bind(null);
            VfxPlayer.UnitClockResolver = null;
            ViewClock.GlobalTimeScale = 1f;
            ViewClock.OwnTimeScale = 1f;
            ViewClock.ResetMapShaderClock();
        }

        void OnDestroy()
        {
            mapPropViews.Dispose();
            FogOfWarView.Dispose();
            BaseZoneView.Dispose();
            DisposeIkkiAfterimages();
            DisposeHeroTranslucentMaterials();
            DisposeSharedMangAssets();
            DisposeSharedShinAssets();
            DisposeSharedRendSpaceAssets();
            DisposeSharedHarpoonHandAssets();
            DisposeSharedMetalBatAssets();
            DisposeSharedLiShuwenGlassesAssets(); DisposeSharedLiShuwenGComboAssets();
            DisposeSharedLeiHengVfxAssets(); DisposeShiroWorldVisuals();
            DisposeSelectionRing(); DisposeBisectionAssets(); DisposeSharedTeterivBeerAssets(); DisposeSharedGroundDecalAssets();
        }

        void OnClientTicked()
        {
            if (net == null) return;
            Bind(net.Client);
            if (net.Client != null && !net.Client.World.Paused)
                smoothing.OnTick(net.Client.World);
        }

        void OnSnapshotApplied()
        {
            if (net == null) return;
            Bind(net.Client);
            if (net.Client != null)
                smoothing.OnCorrected(net.Client.World);
        }

        void Update()
        {
            if (net == null) return;
            var client = net.Client;
            int activeCount = client != null ? client.World.Units.Count : 0;
            for (int i = activeCount; i < entries.Count; i++)
            {
                entries[i].CurrentUnit = null;
                if (entries[i].Transform != null && entries[i].Transform.gameObject.activeSelf)
                    entries[i].Transform.gameObject.SetActive(false);
            }
            Own = null;
            RouteCamera = null;
            OwnCombo = null;
            DisorientCamera = default;
            BeginStatusFxFrame();
            if (client == null)
            {
                SyncWorldPause(false);
                GameAudioManager.SuppressMatchMusic = false;
                ClearHoveredUnit();
                HoverOutlineRenderFeature.ClearStatusEntries(); ClearGroundDecals();
                HoverOutlineRenderFeature.ClearTranslucentEntries(); HoverOutlineRenderFeature.ClearSumiE();
                FogOfWarView.Clear();
                BaseZoneView.HideAll();
                Bind(null);
                ViewClock.GlobalTimeScale = 1f;
                ViewClock.OwnTimeScale = 1f;
                ViewClock.StepMapShaderClock(Time.deltaTime, 1f, VfxPlayer.Paused);
                return;
            }
            Bind(client);

            var world = client.World;
            bool worldPaused = world.Paused;
            SyncWorldPause(worldPaused);
            frameDt = worldPaused ? 0f : Time.deltaTime;
            bool ownComboMusicPlaying = false;

            if (!worldPaused) smoothing.Decay(frameDt);
            var remote = client.Remote;
            float t = worldPaused ? pausedTickFrac
                : (net.Network != null && net.Network.TimeManager != null ? (float)net.Network.TimeManager.GetTickPercentAsDouble() : 0f);
            ViewClock.GlobalTimeScale = world.GlobalTimeScale;
            ViewClock.StepMapShaderClock(frameDt, ViewClock.GlobalTimeScale, VfxPlayer.Paused);
            var ownUnit = world.GetUnit(client.OwnUnitId);
            if (ownUnit != null && ownUnit.IsAlive
                && LiShuwenDisorientModifier.Of(ownUnit) is LiShuwenDisorientModifier disorient
                && Mathf.Abs(disorient.YawDegrees) > 0.01f)
            {
                DisorientCamera = new DisorientCameraState
                {
                    Active = true,
                    YawDegrees = disorient.YawDegrees,
                    LastStepDegrees = disorient.LastStepDegrees,
                    Remaining = disorient.Remaining,
                    TotalDuration = disorient.TotalDuration,
                    HitSeq = disorient.HitSeq,
                };
            }
            ViewClock.OwnTimeScale = ownUnit?.TimeScale ?? world.GlobalTimeScale;
            bool localHost = client.IsLocalHost;
            var ownMaster = world.GetMaster(ownUnit);
            var ownHeracles = HeraclesCharge.Of(ownMaster);
            var ownE = ZenitsuE.Of(ownUnit);
            var ownLiR = LiShuwenR.Of(ownUnit);

            bool podiumActive = net.CurrentLobbyPhase == LobbyPhase.InMatch
                && ((world.Rounds.Enabled && world.Rounds.MatchEnded) || (net.CanPreview && net.PreviewPodium));
            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                bool ownHeroUnit = predicted.Id == client.OwnUnitId;
                bool localOwned = IsLocalOwned(world, predicted, client.OwnUnitId);
                bool useWorldState = localHost || localOwned;
                bool rollbackEvents = !localHost && localOwned;
                // Only hard positional grabs/katas blend remote enemies onto the predicted pose; state/events/HUD stay monotonic.
                bool pairedGrab = !localHost && !localOwned && ownUnit != null
                    && ((ownE != null && ownE.OwnTarget && ownE.TargetId == predicted.Id)
                        || (ownHeracles != null && ownHeracles.GrabOwned && ownHeracles.GrabbedUnitId == predicted.Id)
                        || (predicted.Loadout == Loadouts.HeraclesSummon
                            && HeraclesCharge.Of(world.GetUnit(predicted.OwnerUnitId)) is HeraclesCharge enemyHeracles
                            && enemyHeracles.GrabOwned && enemyHeracles.GrabbedUnitId == ownUnit.Id)
                        || (ZenitsuE.Of(predicted) is ZenitsuE casterE && casterE.OwnTarget && casterE.TargetId == ownUnit.Id)
                        || IsLiShuwenRPaired(ownLiR, ownUnit, predicted));
                bool usePredictedPose = useWorldState || pairedGrab;
                var drawnWorld = useWorldState ? world : remote.World;
                var unit = useWorldState ? predicted : remote.World.GetUnit(predicted.Id);

                var loadout = (unit ?? predicted).Loadout;
                var desiredPrefab = ResolveModelPrefab(drawnWorld, unit ?? predicted);
                if (i == entries.Count)
                {
                    entries.Add(Create(i, loadout, desiredPrefab));
                }
                else if (entries[i].Transform == null || entries[i].Loadout != loadout || entries[i].ModelPrefab != desiredPrefab)
                {
                    var prev = entries[i];
                    bool sameLoadoutVariant = prev.Loadout == loadout && !prev.Resync && prev.Transform != null;
                    CleanupEntry(prev, i, dropTimed: !sameLoadoutVariant);
                    if (prev.Transform != null) Destroy(prev.Transform.gameObject);
                    var next = Create(i, loadout, desiredPrefab);
                    if (sameLoadoutVariant)
                    {
                        CopyMasterCounters(prev, next);
                        next.WasUsingPredicted = prev.WasUsingPredicted;
                        next.WasUsingPredictedPose = prev.WasUsingPredictedPose;
                        next.PoseBlendOffset = prev.PoseBlendOffset;
                        next.SeenDamagedTick = prev.SeenDamagedTick;
                        next.HitFlashRemaining = prev.HitFlashRemaining;
                    }
                    entries[i] = next;
                }
                var e = entries[i];
                if (e.Animation != null && e.Animation.enabled == worldPaused) e.Animation.enabled = !worldPaused;
                if (unit == null)
                {
                    e.CurrentUnit = null;
                    e.CurrentTimeScale = ViewClock.GlobalTimeScale;
                    CleanupEntry(e, i, dropTimed: false);
                    if (e.Transform.gameObject.activeSelf) e.Transform.gameObject.SetActive(false);
                    e.Resync = true;
                    continue;
                }
                e.CurrentUnit = unit;
                e.CurrentTimeScale = unit.TimeScale;
                if (e.ParticleModel != null) e.ParticleModel.UnitTimeScale = unit.TimeScale;
                ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio, e.AudioLowPass, unit.TimeScale);
                float unitDt = frameDt * unit.TimeScale;
                if (e.LoadoutView is MasterLoadoutView mv && mv.KiritsuguHideRemaining > 0f)
                    mv.KiritsuguHideRemaining = Mathf.Max(0f, mv.KiritsuguHideRemaining - unitDt);
                if (e.ActionRemaining > 0f && !float.IsPositiveInfinity(e.ActionRemaining))
                    e.ActionRemaining = Mathf.Max(0f, e.ActionRemaining - unitDt);
                bool wasActive = e.Transform.gameObject.activeSelf;
                if (!wasActive)
                    e.Transform.gameObject.SetActive(true);
                var poseUnit = usePredictedPose ? predicted : unit;
                var poseWorld = usePredictedPose ? world : drawnWorld;
                bool drawn = usePredictedPose
                    ? smoothing.TryGetPosition(poseUnit.Id, t, out var p)
                    : remote.TryGetPosition(unit.Id, out p);
                var pos = WorldScale.ToWorld(drawn ? p : poseUnit.Position);
                var curPos = e.Transform.position;

                bool drawnHeight = usePredictedPose
                    ? smoothing.TryGetHeight(poseUnit.Id, t, out var h)
                    : remote.TryGetHeight(unit.Id, out h);
                float height = (drawnHeight ? h : poseWorld.UnitHeight(poseUnit)) * WorldScale.MetersPerUnit;
                var rawWorldPos = new Vector3(pos.x, pos.y + height, pos.z);
                if (e.WasUsingPredictedPose != usePredictedPose)
                {
                    if (!e.Resync && wasActive)
                    {
                        var jump = curPos - rawWorldPos;
                        float maxBlend = VisualSmoothing.SnapDistance * WorldScale.MetersPerUnit;
                        e.PoseBlendOffset = jump.sqrMagnitude <= maxBlend * maxBlend ? jump : Vector3.zero;
                    }
                    else e.PoseBlendOffset = Vector3.zero;
                    e.WasUsingPredictedPose = usePredictedPose;
                }
                else if (!worldPaused && e.PoseBlendOffset != Vector3.zero)
                {
                    e.PoseBlendOffset *= Mathf.Exp(-frameDt / 0.05f);
                    if (e.PoseBlendOffset.sqrMagnitude < 1e-6f) e.PoseBlendOffset = Vector3.zero;
                }
                var worldPos = rawWorldPos + e.PoseBlendOffset;
                var delta = new Vector3(worldPos.x - curPos.x, 0f, worldPos.z - curPos.z);
                bool transformMoved = (curPos - worldPos).sqrMagnitude > 1e-10f;
                if (transformMoved) e.Transform.position = worldPos;

                float speed = frameDt > 0f ? delta.magnitude / frameDt : 0f;
                float unitSpeed = speed / Mathf.Max(0.05f, unit.TimeScale);
                bool rotChanged = false;
                if (!worldPaused && unit.IsAlive && !(unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed))
                {
                    EnsureLoadoutViewForUnit(e, unit);
                    bool teleportedTurn = unit.LastTeleportTick > e.SeenTurnTeleportTick;
                    e.SeenTurnTeleportTick = unit.LastTeleportTick;
                    var rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    bool snapTurn = teleportedTurn || unit.Kind != UnitKind.Hero || e.LoadoutView?.SnapsTurn(unit) == true;
                    var prevRot = e.Transform.rotation;
                    var nextRot = snapTurn ? rotation
                        : Quaternion.RotateTowards(prevRot, rotation, TurnDegreesPerSecond * frameDt * unit.TimeScale);
                    if (prevRot.x != nextRot.x || prevRot.y != nextRot.y || prevRot.z != nextRot.z || prevRot.w != nextRot.w)
                    {
                        e.Transform.rotation = nextRot;
                        rotChanged = true;
                    }
                }
                float flashAlpha = 0f;
                float flashScale = 1f;
                if (e.OrderFlashElapsed >= 0f)
                {
                    flashAlpha = EvaluateOrderFlash(e.OrderFlashElapsed, OrderFlashDuration, out flashScale);
                    e.OrderFlashElapsed += Time.unscaledDeltaTime;
                    if (e.OrderFlashElapsed >= OrderFlashDuration) e.OrderFlashElapsed = -1f;
                }
                var ringGround = e.PoseBlendOffset != Vector3.zero
                    ? new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z)
                    : pos;
                PlaceSelectionRing(e, unit, ringGround, transformMoved || rotChanged, flashScale);

                bool wasResync = e.Resync;
                if (e.Resync || e.WasUsingPredicted != useWorldState)
                {
                    MarkSeen(e, drawnWorld, unit, resetActive: e.Resync);
                    SyncStatusSeen(e, unit, resetActive: e.Resync);
                    e.Resync = false;
                    e.WasUsingPredicted = useWorldState;
                }
                bool parkedMaster = unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Parked;
                bool despawnedCompanion = (unit.Kind == UnitKind.Summon || unit.Kind == UnitKind.Decoy || unit.Kind == UnitKind.Ward) && !unit.IsAlive;
                bool hidden = podiumActive || parkedMaster || despawnedCompanion || unit.IsHiddenByItem
                    || !IsUnitVisibleInView(drawnWorld, unit, ownUnit);
                bool downedMaster = unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed;
                bool sameTeam = ownUnit != null && unit.Team == ownUnit.Team;
                bool camoShader = unit.IsCamouflaged && (ownUnit == null || sameTeam || drawnWorld.IsCamouflagedFrom(unit, ownUnit.Team));
                bool hideCamoChrome = unit.IsCamouflaged && (ownUnit == null || (!sameTeam && drawnWorld.IsCamouflagedFrom(unit, ownUnit.Team)));
                e.HiddenByFog = hidden;
                e.HiddenInSky = ZenitsuCombo.Of(unit)?.Hidden == true;
                e.UntargetableForHud = hidden || !unit.IsAlive || unit.IsComboProtected || hideCamoChrome || unit.Kind == UnitKind.Summon || downedMaster;

                if (!worldPaused) RestoreAnimationChannelScale(e);
                ShowCastEvents(e, drawnWorld, unit, rollbackEvents, localOwned, hidden);
                if (unit.LastAttackTick < e.SeenAttackTick) e.SeenAttackTick = unit.LastAttackTick;
                if (unit.LastAttackTick > e.SeenAttackTick)
                {
                    bool shifted = rollbackEvents && e.SeenAttackTick >= 0 && unit.LastAttackTick - e.SeenAttackTick < 6;
                    e.SeenAttackTick = unit.LastAttackTick;
                    if (!shifted && !hidden && unit.IsAlive && unit.Casting == null && unit.Dash == null && e.Animation != null)
                    {
                        e.AttackAnimToggle = !e.AttackAnimToggle;
                        string rawAttackClip = e.AttackAnimToggle ? "attack_1" : "attack_2";
                        string clip = ResolveClip(e.Animation, rawAttackClip) ?? ResolveClip(e.Animation, "attack_1");
                        if (clip != null)
                        {
                            e.ActionBaseRate = 1.25f;
                            e.ActionRemaining = 0.65f;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, e.ActionBaseRate * unit.TimeScale, unit.TimeScale);
                        }
                    }
                }
                if (unitSpeed > RunThreshold && unit.Casting == null && unit.Dash == null && unit.AttackSwingRemaining <= 0f
                    && (e.Clip == "attack_1" || e.Clip == "attack_2" || e.Clip == "lancer2_attack_poke" || e.Clip == "lancer2_attack_thrash"))
                    e.ActionRemaining = 0f;
                if (hideCamoChrome) HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);
                ShowItemVisuals(e, drawnWorld, unit, hidden, ownUnit == null || sameTeam, camoShader);
                bool strashilkaActing = ShowStrashilka(e, drawnWorld, unit, hidden);
                ShowHeavySlash(e, i, unit, hidden, ownHeroUnit);
                ShowBoostDash(e, unit, hidden, ownHeroUnit);
                bool lenStealthEnemy = !sameTeam && drawnWorld.HasLenStealth(unit);
                ShowIkkiCombo(e, unit, hidden, ownHeroUnit, localMusic: lenStealthEnemy);
                bool masterActing = ShowMasterAndCompanions(e, drawnWorld, unit, localOwned, hidden, ownUnit, unitSpeed);
                ShowKiritsuguMark(e, unit, hidden);
                bool zenitsuActing = ShowAllZenitsu(e, drawnWorld, unit, rollbackEvents, hidden, ownHeroUnit, ownUnit);
                bool vespaActing = ShowVespa(e, i, drawnWorld, unit, rollbackEvents, localOwned, hidden, ownUnit, unitSpeed);
                bool liShuwenActing = ShowLiShuwen(e, i, drawnWorld, unit, rollbackEvents, hidden, ownHeroUnit, ownUnit, useWorldState ? t : remote.TicksPastWorld, unitSpeed);
                bool leiHengActing = ShowLeiHeng(e, i, drawnWorld, unit, rollbackEvents, localOwned, hidden, ownUnit);
                bool metalBatActing = ShowMetalBat(e, i, drawnWorld, unit, rollbackEvents, localOwned, hidden, ownUnit);
                UpdateLiShuwenEKnockbackTrail(e, drawnWorld, unit, hidden, worldPaused);
                if (ownHeroUnit) OwnCombo = ZenitsuCombo.Of(unit);

                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick && unit.LastAttackTick <= unit.LastCastTick;
                bool isDead = !unit.IsAlive || downedMaster;
                bool vanishFading = !hidden && !isDead && VanishStepModifier.Of(unit) is VanishStepModifier vsm && !vsm.Hidden;
                bool specialActing = masterActing || zenitsuActing || vespaActing || strashilkaActing || liShuwenActing || leiHengActing || metalBatActing || vanishFading
                    || IkkiFF.Of(unit)?.Stage == BoostDashStage.Hold;
                bool clipActing = ResolveClipActing(e, unit, isDead, specialActing, interrupted, worldPaused);
                bool acting = (!isDead && specialActing) || clipActing;
                bool stopHiddenIdle = hidden
                    && (e.ParticleModel == null || !VfxPlayer.HasBoundModelEffect(e.ParticleModel))
                    && !HasActiveBoneEffects(e, i);
                if (isDead)
                {
                    if (e.DeathElapsed < 0f) ClearActionClip(e);
                    SyncDeathAnimation(e.Animation, e.Bodygroups, e.Fades, ref e.Clip, ref e.DeathElapsed,
                        dead: true, stopPlayback: parkedMaster || despawnedCompanion || stopHiddenIdle || unit.Kind == UnitKind.Ward,
                        wasResync, worldPaused, frameDt, drawnWorld.GlobalTimeScale);
                    if (!worldPaused) ApplyAnimationChannelScale(e, unit, false);
                }
                else
                {
                    StepLivingAnimation(e, drawnWorld, unit, unitSpeed, acting, vanishFading,
                        parkedMaster, despawnedCompanion, stopHiddenIdle, worldPaused);
                }

                if (localOwned && unit.Kind == UnitKind.Master && playerInput != null && playerInput.ControllingMaster
                    && unit.MasterState == MasterState.Active && unit.MasterIsLenCat)
                    Own = e.Transform;
                else if (ownHeroUnit && Own == null)
                    Own = e.Transform;

                bool heraclesHidden = unit.Loadout == Loadouts.HeraclesSummon
                    && HeraclesCharge.Of(drawnWorld.GetUnit(unit.OwnerUnitId))?.Stage == HeraclesStage.Appear;
                bool kiritsuguDashHidden = !isDead && unit.Loadout == Loadouts.Kiritsugu
                    && e.LoadoutView is MasterLoadoutView kmv && kmv.KiritsuguHideRemaining > 0f;
                bool fullZenitsuDash = !isDead && ZenitsuChargedDash.IsFullDash(unit)
                    && e.LoadoutView is ZenitsuLoadoutView zkv && zkv.ZenitsuEffect != null;
                bool meshHidden = hidden || heraclesHidden || kiritsuguDashHidden || IsUnitBisected(unit.Id)
                    || fullZenitsuDash
                    || (!isDead && unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] is ZenitsuF)
                    || (!isDead && e.HiddenInSky)
                    || (!isDead && ZenitsuE.Of(unit)?.Falling == true);
                if (meshHidden != e.MeshHidden)
                {
                    e.MeshHidden = meshHidden;
                    if (e.Bodygroups != null) e.Bodygroups.SetMeshHidden(meshHidden, e.Renderers);
                    else foreach (var r in e.Renderers) if (r != null) r.enabled = !meshHidden;
                }
                SyncVespaHandHarpoon(e, unit);
                SyncLiShuwenGlassesRenderers(e, unit);
                bool canShowRing = !hidden && !e.HiddenInSky && unit.IsAlive && unit.Kind != UnitKind.Summon && !downedMaster && !hideCamoChrome;
                bool steadyRing = canShowRing && GameSettings.Current.SelectionRings;
                bool flashingRing = canShowRing && flashAlpha > 0.01f;
                e.Ring.enabled = steadyRing || flashingRing;
                bool nonSpatialComboMusic = e.ComboMusic == null || e.ComboMusic.spatialBlend < 0.5f;
                if ((e.ComboMusic != null && e.ComboMusic.isPlaying && nonSpatialComboMusic)
                    || (e.LoadoutView?.IsComboMusicActive == true && nonSpatialComboMusic))
                    ownComboMusicPlaying = true;
                if (e.Ring.enabled)
                {
                    var ringColor = unit.Kind == UnitKind.Ward
                        ? (unit.Loadout == Loadouts.WardSentry ? new Color(0.28f, 0.78f, 1f, 0.90f) : new Color(0.96f, 0.80f, 0.28f, 0.90f))
                        : localOwned ? OwnColor : sameTeam ? AllyColor : EnemyColor;
                    if (playerInput != null && playerInput.InspectedUnitId == unit.Id)
                        ringColor = Color.Lerp(ringColor, Color.white, 0.45f);
                    if (flashingRing)
                    {
                        var flashRgb = e.OrderFlashEnemy ? EnemyColor : OwnColor;
                        var brightFlash = Color.Lerp(flashRgb, Color.white, (steadyRing ? 0.55f : 0.22f) * flashAlpha);
                        ringColor = steadyRing
                            ? new Color(
                                Mathf.Lerp(ringColor.r, brightFlash.r, flashAlpha),
                                Mathf.Lerp(ringColor.g, brightFlash.g, flashAlpha),
                                Mathf.Lerp(ringColor.b, brightFlash.b, flashAlpha),
                                Mathf.Max(ringColor.a, flashAlpha))
                            : new Color(brightFlash.r, brightFlash.g, brightFlash.b, flashAlpha);
                    }
                    ApplyRingColor(e, ringColor);
                }
                ShowPassive(e, unit, rollbackEvents, hidden, hideRing: lenStealthEnemy);
                ShowIkkiCombatBoost(e, i, unit, hidden);
                ShowVespaAfterimages(e, i, unit, hidden);
                ShowIkkiSwordRibbon(e, drawnWorld, unit, hidden);
                CollectUnitStatusFx(e, unit, hidden, downedMaster, worldPaused);
            }
            StepIkkiAfterimages(worldPaused);
            StepPendingIkkiFFHits();
            StepRendSpaceWorldFx(worldPaused);
            StepLeiHengWorldFx(worldPaused);
            StepTimedGroundDecals(worldPaused);
            DrawAllProjectiles(world, t, localHost ? world : remote.World, localHost ? t : remote.TicksPastWorld, client.OwnUnitId, worldPaused);
            CommitRendSpaceScreenFx();
            SyncHoverOutline();
            CommitStatusFxFrame();
            bool inMatchWorld = net.CurrentLobbyPhase == LobbyPhase.InMatch && !podiumActive;
            FogOfWarView.Update(world, ownUnit, this, inMatchWorld);
            BaseZoneView.Update(world, ownUnit, this, inMatchWorld, frameDt);
            GameAudioManager.SuppressMatchMusic = ownComboMusicPlaying;

            for (int i = timedEffects.Count - 1; i >= 0; i--)
            {
                var fx = timedEffects[i];
                var owner = ResolveDrawnUnit(fx.ClockUnitId);
                float mult = fx.BoostDash != null
                    ? (fx.BoostDash.Stage == BoostDashStage.Strike ? owner?.Dash?.Clock.Scale ?? fx.BoostDash.StrikeClockScale : fx.BoostDash.StrikeClockScale)
                    : fx.FollowDashClock ? owner?.Dash?.Clock.Scale ?? 1f : 1f;
                fx.Effect.ClockMultiplier = fx.BaseClockMultiplier * mult;
                float scale = ResolveUnitClock(fx.ClockUnitId) * mult;
                fx.Remaining -= frameDt * scale;
                bool hidden = fx.TargetId >= 0 && (fx.TargetId >= entries.Count || entries[fx.TargetId].HiddenByFog
                    || entries[fx.TargetId].Transform == null || !entries[fx.TargetId].Transform.gameObject.activeSelf);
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
                if (!effect.IsAlive) { follows.RemoveAt(i); continue; }
                if (at == null || entry.HiddenByFog || entry.Transform == null || !entry.Transform.gameObject.activeSelf)
                {
                    effect.Destroy(); follows.RemoveAt(i); continue;
                }
                effect.ClockMultiplier = ResolveDrawnUnit(ownerId)?.Dash?.Clock.Scale ?? 1f;
                effect.SetControlPoint(0, at.position, at.rotation);
            }
        }
    }
}
