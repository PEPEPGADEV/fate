using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

[assembly: InternalsVisibleTo("Fbt.View.Tests")]
[assembly: InternalsVisibleTo("Fbt.Tools")]

namespace Fbt.View
{
    internal enum FirstPersonLockKind : byte
    {
        None = 0,
        Body = 1,
        Head = 2,
        OutOfRange = 3,
    }
    [DefaultExecutionOrder(-50)]
    public sealed partial class UnitViews : MonoBehaviour
    {
        internal partial interface IUnitLoadoutView
        {
            void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive);
            void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed);
            GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit) => null;
            bool UsesEmptyModelRoot => false;
            bool PreserveAcrossModelSwap => false;
            void OnModelSwapped(UnitViews owner, Entry prev, Entry next) { }
            void OnPauseChanged(UnitViews owner, Entry e, bool paused) { }
            void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) { }
            bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed) => false;
            string ResolveIdleClip(Simulation world, Unit unit, Animation anim) => null;
            string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult) { speedMult = 1f; return null; }
            bool SnapsTurn(Unit unit) => false;
            bool HidesUnitMesh => false;
            float TurnDegreesPerSecondOverride(Unit unit) => -1f;
            bool SuppressBasicAttackClip(Unit unit, float unitSpeed) => false;
            bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
            {
                clip = null;
                rate = 1.25f;
                duration = 0.65f;
                return false;
            }
            bool IsComboMusicActive => false;
            bool SuppressesMatchMusic => false;
            bool SuppressesDeathRecap => false;
            bool IsPassiveHeroMusic => false;
            bool LocksOwnCameraOnHero => false;
            bool HidesOwnAllHud => false;
            /// <summary>A basic attack has just begun to show: its clip (0 = attack_1, 1 = attack_2) runs at <paramref name="pace"/>.</summary>
            void OnAttackStart(UnitViews owner, Unit unit, int variant, float pace) { }
        }

        internal sealed class Entry
        {
            public Transform Transform, HitLocation, HeadBone;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public ClipFades Fades;
            public Renderer Ring;
            public Renderer ContactShadow;
            public Color32 ShownRingColor;
            public float ShownContactShadowAlpha = -1f;
            public bool HasRingColor, OrderFlashEnemy;
            public float OrderFlashElapsed = -1f, LastRingDiameter, LastRingY;
            public Vector3 LastRingGroundPos = new Vector3(float.NaN, 0f, 0f);
            public Quaternion LastRingRotation = Quaternion.identity;
            public Renderer[] Renderers;
            public CharacterDouble Double;
            public GameObject ModelPrefab;
            public SceneModelObject ParticleModel;
            public AudioSource Audio, VoiceAudio, ComboMusic, StrashilkaWaitAudio;
            public AudioLowPassFilter AudioLowPass;
            public readonly AudioClip[] RecentClips = new AudioClip[8];
            public readonly float[] RecentClipTimes = new float[8];
            public int RecentClipCursor;

            public string Loadout, Clip, ScaledAnimClip;
            public IUnitLoadoutView LoadoutView;
            public Unit CurrentUnit;
            public float CurrentTimeScale = 1f, HeadHeight = 2.25f;
            public bool UntargetableForHud, HiddenByFog, HiddenByCamo, HiddenInSky, MeshHidden;

            public float UnscaledAnimSpeed, LastAppliedAnimSpeed, LastAppliedAnimMult = 1f;
            public float ActionRemaining, ActionBaseRate = 1f, PlayOutRate = -1f, DeathElapsed = -1f;
            public bool ActionIgnoresStun, ActionIgnoresInterrupt, AttackAnimToggle;
            public long SeenAttackTick = -1, SeenTeleportTick = -1, SeenTurnTeleportTick = -1, SeenTurnBlinkTick = -1, SeenDamagedTick = -1;

            public uint SeenEventId;
            public int SeenCastSeq, SeenExecuteSeq, SeenDashEndSeq, SeenBleedStacks;
            public readonly PredictedEventFilter PredictedEvents = new PredictedEventFilter();
            public float HitFlashRemaining, KnockbackTrailTimer = -1f, BleedBurstRemaining, BleedApplyCooldown, SquashFlattenHold, SquashFlattenElapsed, SquashMenacingTimer;
            public VfxPlayer.Effect StunFx, BoostFx, KiritsuguMark, LenSleepMark, ShiroAvalonFx, BleedLoopFx, BleedBurstFx;
            public VfxPlayer.Effect GuardCharmFx, DanteClockFx, StrashilkaBaitFx, HitogamiRatFx, HitogamiPoisonFx, HitogamiInfestFx;
            public int SeenStrashilkaOpen, SeenStrashilkaSpawn, SeenStrashilkaStep, SeenStrashilkaThrow, HitogamiRatSeq = -1;
            public float RenderedAlpha = 1f;
            public float RenderedCorruption;
            public Vector4 RenderedChromaticSever;
            public Color RenderedTint = Color.white;
            public bool UsingTranslucentMaterials, RenderedStealth, RenderedChameleon;
            public Material[][] DefaultMaterials;
            public Material[][] TranslucentMaterials;
            public UnityEngine.Rendering.ShadowCastingMode[] DefaultShadowModes;

            public int SeenTCastId, TGhostRemaining;
            public HeavySlashStage TStage;

            public bool Resync, WasUsingPredicted;
            public float MoveSpeedHoldRemaining, HeldMoveSpeed;
        }

        // Drawn speed above which the run clip plays, m/s.
        internal const float RunThreshold = 0.3f;
        // Only smooths the drawn turn: the facing itself turns in Core at the hero's turn rate.
        const float TurnDegreesPerSecond = 1440f;
        // Blend for a model without ClipFades (not imported from a vmdl).
        const float CrossFade = 0.15f;
        const float RingDiameter = 1.28f;
        const float OrderFlashDuration = 0.60f;

        static readonly Color OwnColor = new Color(0.28f, 0.96f, 0.48f, 0.95f);
        static readonly Color AllyColor = new Color(0.32f, 0.74f, 0.98f, 0.92f);
        static readonly Color EnemyColor = new Color(0.96f, 0.30f, 0.26f, 0.94f);

        [SerializeField] internal GameNet net;
        [SerializeField] GameObject unitModel;
        [SerializeField] GameObject zenitsuModel;
        [SerializeField] GameObject vespaModel;
        [SerializeField] GameObject vespaHarpoonModel;
        [SerializeField] GameObject liShuwenModel;
        [SerializeField] GameObject leiHengModel;
        [SerializeField] GameObject metalBatModel;
        [SerializeField] GameObject heiModel;
        [SerializeField] GameObject billyModel;
        [SerializeField] GameObject ricardoModel;
        [SerializeField] GameObject brunoModel;
        [SerializeField] GameObject brunoStandModel;
        [SerializeField] GameObject rohanModel;
        [SerializeField] GameObject rohanStandModel;
        [SerializeField] GameObject tohnoShikiModel;
        [SerializeField] GameObject tohnoShikiQiyeModel;
        [SerializeField] GameObject tohnoShikiSajuModel;
        [SerializeField] GameObject valencinaModel;
        [SerializeField] GameObject kiraModel;
        [SerializeField] GameObject kiraKosakuModel;
        [SerializeField] GameObject kiraStandModel;
        [SerializeField] GameObject sheerHeartAttackModel;
        [SerializeField] GameObject okadaModel;
        [SerializeField] GameObject ryougiShikiModel;
        [SerializeField] GameObject voidShikiModel;
        [SerializeField] GameObject hassanS01Model;
        [SerializeField] GameObject hassanS02Model;
        [SerializeField] GameObject hassanS03Model;
        [SerializeField] GameObject kiritsuguModel;
        [SerializeField] GameObject rinModel;
        [SerializeField] GameObject ilyasvielModel;
        [SerializeField] GameObject berserkerCarModel;
        [SerializeField] GameObject lenModel;
        [SerializeField] GameObject lenCatModel;
        [SerializeField] GameObject shiroModel;
        [SerializeField] GameObject darkSakuraModel;
        [SerializeField] GameObject blackShadowModel;
        [SerializeField] GameObject shadowGiantModel;
        [SerializeField] GameObject angraGrailModel;
        PlayerInput playerInput;

        internal readonly List<Entry> entries = new List<Entry>();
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
        internal ClientPrediction boundClient;
        int boundUnitId = -1;
        int hoveredUnitId = -1;
        Renderer[] hoveredWorldRenderers;
        Color hoveredOutlineColor;
        MaterialPropertyBlock block;

        bool pausedFromWorld;
        internal bool wasWorldPaused;
        float pausedTickFrac;
        internal float frameDt;
        bool otherNonPassiveComboMusicActive;
        bool nextNonPassiveComboMusicActive;
        internal bool IsOtherComboMusicActive => otherNonPassiveComboMusicActive;
        float frameInterpT;
        bool frameIsLocalHost;
        // Signed sub-tick offset (in ticks) of the drawn frame relative to World.Tick:
        // local host blends [t - 1..0] toward the latest tick; remote client advances [0..TicksPastWorld] past World.Tick.
        float FrameSubTickDelta => frameIsLocalHost ? (Mathf.Clamp01(frameInterpT) - 1f) : frameInterpT;
        /// <summary>Sub-tick progression past World.Tick on remote clients for smooth display-FPS timing cues (0 on local host or pause).</summary>
        internal float RhythmSubTicks => frameIsLocalHost || wasWorldPaused ? 0f : frameInterpT;

        internal struct DisorientCameraState
        {
            public bool Active;
            public float YawDegrees;
            public float LastStepDegrees;
            public float Remaining;
            public float TotalDuration;
            public int HitSeq;
        }

        internal struct FirstPersonCameraState
        {
            public bool Active;
            public bool IsFreeMode;
            public Vector3 EyePosition;
            public Vector3 InitialForward;
            public float Blend;
            public float TargetFov;
            public float MinPitch;
            public float MaxPitch;
            public bool AimReady;
            public float RecoilPitch;
            public float RecoilYaw;
            public float RecoilRoll;
            public ushort WarpSeq;
            public Vector3 WarpForward;
        }

        internal struct GameplayCameraTiltState
        {
            public bool Active;
            public float PitchDegrees;
            public float DistanceScale;
            public float FieldOfView;
            public float FocusNorthOffsetMeters;
            public float FarClipPlane;
            public float BlendRate;
            public bool HideTopHud;
            public bool HideAllHud;
        }

        /// <summary>Drawn own unit, or null before connecting.</summary>
        public Transform Own { get; private set; }
        public bool HasWorld => boundClient?.World != null;
        public Vector3? RouteCamera { get; private set; }
        public ZenitsuCombo OwnCombo { get; private set; }
        internal DisorientCameraState DisorientCamera { get; private set; }
        internal float FlightZoomBoost { get; private set; }
        internal void ApplyFlightZoomBoost(float boost) => FlightZoomBoost = Mathf.Max(FlightZoomBoost, boost);
        internal Vector3 FlightLookAhead { get; private set; }
        internal GameplayCameraTiltState GameplayCameraTilt { get; private set; }
        internal void SetGameplayCameraTilt(in GameplayCameraTiltState state) => GameplayCameraTilt = state;
        internal FirstPersonCameraState ActiveFirstPersonCamera;
        internal int FirstPersonHiddenUnitId { get; private set; } = -1;
        internal void SetFirstPersonCamera(in FirstPersonCameraState state, int hiddenUnitId = -1)
        {
            ActiveFirstPersonCamera = state;
            FirstPersonHiddenUnitId = hiddenUnitId;
        }
        internal float FirstPersonHitmarkerAlpha { get; private set; }
        internal bool FirstPersonHitmarkerHeadshot { get; private set; }
        internal float FirstPersonHeadshotBannerAlpha { get; private set; }
        internal FirstPersonLockKind FirstPersonTargetLock { get; private set; }
        internal float FirstPersonLockedTargetDistance { get; private set; } = -1f;
        internal bool FirstPersonKnifeEquipped { get; private set; }
        internal bool SuppressesDeathRecap { get; private set; }
        internal bool OwnLocksCameraOnHero { get; private set; }
        internal bool OwnHidesAllHud { get; private set; }

        internal void SetHoveredUnit(int unitId, Color outlineColor)
        {
            hoveredUnitId = unitId;
            hoveredWorldRenderers = null;
            hoveredOutlineColor = outlineColor;
            SyncHoverOutline();
        }

        internal void SetHoveredRenderers(Renderer[] renderers, Color outlineColor)
        {
            hoveredUnitId = -1;
            hoveredWorldRenderers = renderers;
            hoveredOutlineColor = outlineColor;
            SyncHoverOutline();
        }

        internal void ClearHoveredUnit()
        {
            if (hoveredUnitId < 0 && hoveredWorldRenderers == null) return;
            hoveredUnitId = -1;
            hoveredWorldRenderers = null;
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
            if (hoveredWorldRenderers != null && hoveredWorldRenderers.Length > 0)
            {
                HoverOutlineRenderFeature.SetTarget(hoveredWorldRenderers, null, hoveredOutlineColor);
                return;
            }
            if (hoveredUnitId < 0 || hoveredUnitId >= entries.Count) { HoverOutlineRenderFeature.Clear(); return; }
            var e = entries[hoveredUnitId];
            if (e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.UntargetableForHud || e.MeshHidden
                || cinematicHiddenOutlineUnits.Contains(hoveredUnitId))
            {
                HoverOutlineRenderFeature.Clear();
                return;
            }
            HoverOutlineRenderFeature.SetTarget(e.Renderers, e.Ring, hoveredOutlineColor);
        }

        internal Simulation ActiveWorld => boundClient?.World;
        internal Unit ActiveOwnUnit => boundClient?.OwnUnit;
        internal bool TryGetMapPropVisual(int propId, out Bounds worldBounds, out Vector3 topAnchor)
        {
            if (mapPropViews != null && mapPropViews.TryGetPropVisual(propId, out _, out worldBounds, out _, out topAnchor))
                return true;
            worldBounds = default;
            topAnchor = default;
            return false;
        }
        internal bool VoidBlackBackdropActive { get; private set; }
        internal bool VoidMansionModeActive { get; private set; }

        internal struct IllusionCameraFocusState
        {
            public bool Active;
            public Vector3 Position;
            public float ZoomScale;
            public float Weight;
            public float HeartbeatIntensity;
            public float CameraOrbitYawDegrees;
            public float SilhouetteBlend01;
            public bool PullActive;
            public Vector3 PullTargetPos;
            public float PullStrength01;
            public float SilhouetteSafeDist;
            public bool MansionFlashbackActive;
            public Vector3 MansionWorldPos;
            public float MansionGroundY;
            public System.Numerics.Vector2 MansionSimPos;
            public bool HideMinimap;
            public float WorldDerealization01;
            public bool GlassesOffActive;
            public bool BloodEclipseActive;
            public float BloodEclipse01;
            public float AnemiaIntensity01;
            public float StreetBlackout01;
            public Vector3 StreetBlackoutLampWorldPos;
            public float StreetBlackoutSafeRadiusMeters;
            public bool HasAmbientMinimapGhost;
            public System.Numerics.Vector2 AmbientMinimapGhostPos;
            public bool SnapAtmosphere;
            public bool AllAlliesHostile;
            public float HostileAllySilhouetteFlicker01;
        }

        internal IllusionCameraFocusState IllusionCameraFocus { get; private set; }
        internal float IllusionFlickerClock { get; private set; }
        bool ambientMinimapGhostActive;
        System.Numerics.Vector2 ambientMinimapGhostPos;
        float ambientWorldLinesPulse;

        internal void SetAmbientMinimapGhost(bool active, System.Numerics.Vector2 simPos)
        {
            ambientMinimapGhostActive = active;
            ambientMinimapGhostPos = active ? simPos : default;
        }

        internal void SetAmbientWorldLinesPulse(float pulse01)
        {
            ambientWorldLinesPulse = Mathf.Clamp01(pulse01);
        }

        internal bool TryFindNearestVisibleHeroSilhouetteWorldPos(Vector3 fromWorld, out Vector3 nearestWorld)
        {
            nearestWorld = default;
            var own = boundClient?.OwnUnit;
            var world = boundClient?.World;
            if (own == null || world == null) return false;
            float bestSq = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var u = entry.CurrentUnit;
                if (u == null || !u.IsAlive || u == own || u.Kind != UnitKind.Hero) continue;
                if (entry.HiddenByFog || entry.HiddenByCamo || entry.Transform == null) continue;
                var p = entry.Transform.position;
                float dx = p.x - fromWorld.x;
                float dz = p.z - fromWorld.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    nearestWorld = p;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// During Classic Round 8/16 Duel, returns the allied Duelist's drawn transform when benched;
        /// during Round 16 Triad Duel, ALWAYS returns the allied Duelist's drawn transform for every teammate.
        /// </summary>
        internal Transform DuelistFocusTransform
        {
            get
            {
                var w = boundClient?.World;
                var own = boundClient?.OwnUnit;
                if (w == null || own == null || !(w.Rounds.Duel.IsIntro || w.Rounds.Duel.IsFighting)) return null;
                if (w.Rounds.Duel.IsTriadArena)
                {
                    int triadId = w.Rounds.Duel.DuelistOf(own.Team);
                    return triadId >= 0 ? Drawn(triadId, out _) : null;
                }
                if (!w.IsBenchedInDuel(own)) return null;
                if (w.Rounds.Duel.IsFighting && w.GetMaster(own) != null && playerInput != null && !playerInput.ControllingMaster) return null;
                int duelistId = w.Rounds.Duel.DuelistOf(own.Team);
                return duelistId >= 0 ? Drawn(duelistId, out _) : null;
            }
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
            if (sumiEScreenActive || unitId == FirstPersonHiddenUnitId || e == null || e.Transform == null || !e.Transform.gameObject.activeSelf || e.HiddenByFog || e.HiddenInSky)
            {
                groundPosition = headPosition = default;
                return false;
            }
            groundPosition = e.Ring != null ? e.Ring.transform.position : e.Transform.position;
            float anchorH = e.HeadHeight;
            bool isBigBob = e.CurrentUnit != null && e.CurrentUnit.Loadout == Loadouts.Squash
                && SquashAbility.Of(e.CurrentUnit)?.IsBigBob == true;
            bool isStrashilkaMine = e.CurrentUnit != null && e.CurrentUnit.Loadout == Loadouts.StrashilkaMine;
            bool isBigPepsiCan = e.CurrentUnit != null && e.CurrentUnit.Loadout == Loadouts.BigPepsiCanVehicle;
            bool isCrestWorm = e.CurrentUnit != null && e.CurrentUnit.IsAlive && DarkSakuraCrestWormModifier.Of(e.CurrentUnit) != null;
            if (isBigBob)
                anchorH = 2.75f;
            else if (isBigPepsiCan)
                anchorH = BigPepsiCanVehicleModifier.Of(e.CurrentUnit)?.IsSmall == true ? 1.45f : 2.45f;
            else if (isStrashilkaMine)
                anchorH = 1.45f;
            else if (isCrestWorm)
                anchorH = 0.95f;
            if (ActiveFirstPersonCamera.Active && e.CurrentUnit != null)
            {
                anchorH = e.CurrentUnit.Kind == UnitKind.Ward
                    ? 0.95f
                    : isCrestWorm ? 0.95f
                    : isStrashilkaMine ? 1.45f
                    : e.CurrentUnit.Loadout == Loadouts.Squash ? (isBigBob ? 2.75f : 1.55f)
                    : Mathf.Clamp(Loadouts.HeadHeight(e.CurrentUnit.Loadout) * WorldScale.MetersPerUnit + 0.36f, 1.65f, 2.45f);
            }
            headPosition = e.Transform.position + Vector3.up * anchorH;
            return true;
        }

        internal bool TryGetDoubleOffset(int unitId, out Vector3 offset)
        {
            var copy = (uint)unitId < (uint)entries.Count ? entries[unitId].Double : null;
            offset = copy?.Offset ?? default;
            return copy != null && copy.Visible;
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

        internal int LocalOwnUnitId => boundClient?.OwnUnitId ?? -1;
        internal int LocalOwnTeam => boundClient != null && boundClient.OwnUnitId >= 0
            ? (boundClient.World.GetUnit(boundClient.OwnUnitId)?.Team ?? -1)
            : -1;
        internal PlayerInput Input => playerInput;

        internal GameObject ResolveHeroPrefabForCinematic(string loadout) => ResolveHeroPrefab(loadout);

        internal bool IsMatchCameraEligibleForCinematic()
        {
            if (net == null) return true;
            if (net.CurrentLobbyPhase != LobbyPhase.InMatch) return false;
            var world = boundClient?.World;
            if (world != null && world.Rounds.Enabled && world.Rounds.MatchEnded) return false;
            if (net.CanPreview && net.PreviewPodium) return false;
            return true;
        }

        internal bool ShouldSuppressGlobalComboCue(Unit caster, bool hidden)
        {
            if (caster == null) return false;
            var world = boundClient?.World;
            if (world == null || boundClient.OwnUnitId < 0) return false;
            var viewer = world.GetUnit(boundClient.OwnUnitId);
            if (viewer == null || viewer.Id == caster.Id) return false;
            int casterSnowSlot = LenSnowstorm.SnowstormSlotOfUnit(world, caster.Id);
            int viewerSnowSlot = !viewer.IsAlive && MapWorld.Current != null
                ? (MapWorld.Current.ShownZone == MapWorld.SnowZone ? MapWorld.Current.ShownSnowSlot : -1)
                : LenSnowstorm.SnowstormSlotOfUnit(world, viewer.Id);
            if (viewerSnowSlot != casterSnowSlot) return true;
            if (hidden && world.Rounds.TohnoMansionEvent.Active) return true;
            return hidden && viewer.IsHostile(caster) && world.HasLenStealth(caster);
        }

        static bool IsLocalOwned(Simulation world, Unit unit, int ownUnitId) =>
            ownUnitId >= 0 && unit != null
            && (unit.Id == ownUnitId || world.GetHero(unit)?.Id == ownUnitId
                || unit.CompanionControllerHeroId == ownUnitId
                || unit.PossessedByHeroId == ownUnitId
                || (world.GetUnit(ownUnitId) is Unit ownHero && world.GetControlledCompanion(ownHero)?.Id == unit.Id));

        internal bool IsPointVisible(System.Numerics.Vector2 simPos)
        {
            var world = boundClient?.World;
            if (world == null || boundClient.OwnUnitId < 0) return true;
            var ownUnit = world.GetUnit(boundClient.OwnUnitId);
            if (ownUnit == null) return true;
            return FogOfWarView.TrySampleSimPointVisible(simPos, out bool vis, ownUnit.Team)
                ? vis
                : world.HasSightFor(ownUnit, simPos);
        }

        GameObject FindTableModel(string sourcePath)
        {
            if (modelTable == null) modelTable = Resources.Load<VfxModelTable>("vfx/models");
            var found = modelTable != null ? modelTable.Find(sourcePath) : null;
            return found != null ? found : unitModel;
        }

        internal static bool TryGetLocalHostileDisguise(Unit ownUnit, Unit targetUnit, out float silhouetteFlicker01)
        {
            silhouetteFlicker01 = 0f;
            if (ownUnit == null || !ownUnit.IsAlive || targetUnit == null || targetUnit.Id == ownUnit.Id)
                return false;
            var abs = ownUnit.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is ILocalIllusionAbility ill && ill.TryGetLocalIllusionState(ownUnit, out var st) && st.Active)
                {
                    if (st.IsUnitDisguisedAsHostile(ownUnit, targetUnit))
                    {
                        silhouetteFlicker01 = st.HostileAllySilhouetteFlicker01;
                        return true;
                    }
                    if (st.HostileAllySilhouetteFlicker01 > 0.01f && targetUnit.Team == ownUnit.Team
                        && !(targetUnit.SharesOwnerHealth && targetUnit.OwnerUnitId == ownUnit.Id)
                        && targetUnit.Kind != UnitKind.Master
                        && targetUnit.Kind != UnitKind.Decoy
                        && targetUnit.Kind != UnitKind.Ward)
                    {
                        silhouetteFlicker01 = st.HostileAllySilhouetteFlicker01;
                        return false;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Evaluates the intermittent crimson-silhouette horror flicker [0..1] on locally hostile-disguised allies:
        /// snaps sharply into a glowing crimson silhouette for brief bursts (with an occasional double-blink glitch)
        /// and returns to normal hero appearance between flashes.
        /// </summary>
        internal static float EvaluateHostileAllyRedFlicker(float time, int unitId, float strength01)
        {
            if (strength01 <= 0.01f) return 0f;
            float t = time + unitId * 1.731f;
            float raw = t * 1.32f + 0.24f * Mathf.Sin(t * 2.45f + unitId * 0.91f);
            float phase = raw - Mathf.Floor(raw);
            float flash = 0f;
            if (phase < 0.21f)
            {
                float u = phase / 0.21f;
                flash = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.72f) / 0.28f)));
            }
            else if (phase >= 0.27f && phase < 0.37f)
            {
                float u = (phase - 0.27f) / 0.10f;
                flash = 0.88f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.65f) / 0.35f)));
            }
            if (flash <= 0.005f) return 0f;
            float buzz = 0.88f + 0.12f * Mathf.Sin(t * 58f);
            return Mathf.Clamp01(flash * buzz * strength01);
        }

        static bool IsLocallyDisguisedAsHostile(Unit ownUnit, Unit targetUnit) =>
            TryGetLocalHostileDisguise(ownUnit, targetUnit, out _);

        internal GameObject ResolveHeroPrefab(string loadout)
        {
            if (loadout == Loadouts.Hei)
            {
                if (heiModel != null) return heiModel;
#if UNITY_EDITOR
                heiModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/hei/hei.fbx");
                if (heiModel != null) return heiModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.Bruno)
            {
                if (brunoModel != null) return brunoModel;
#if UNITY_EDITOR
                brunoModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/bruno.fbx");
                if (brunoModel != null) return brunoModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.BrunoStand)
            {
                if (brunoStandModel != null) return brunoStandModel;
#if UNITY_EDITOR
                brunoStandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/bruno_stand.fbx");
                if (brunoStandModel != null) return brunoStandModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.Rohan)
            {
                if (rohanModel != null) return rohanModel;
#if UNITY_EDITOR
                rohanModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/rohan/rohan.fbx");
                if (rohanModel != null) return rohanModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.RohanStand)
            {
                if (rohanStandModel != null) return rohanStandModel;
#if UNITY_EDITOR
                rohanStandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/rohan/rohan_stand.fbx");
                if (rohanStandModel != null) return rohanStandModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.Kira)
            {
                if (kiraModel != null) { hasDedicatedKiraModel = true; return kiraModel; }
#if UNITY_EDITOR
                kiraModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/kira/kira.fbx");
                if (kiraModel != null) { hasDedicatedKiraModel = true; return kiraModel; }
#endif
                hasDedicatedKiraModel = false;
                return ResolveKiraProxyFallback(stand: false);
            }
            if (loadout == Loadouts.KiraStand)
            {
                if (kiraStandModel != null) { hasDedicatedKiraStandModel = true; return kiraStandModel; }
#if UNITY_EDITOR
                kiraStandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/kira/kira_stand.fbx");
                if (kiraStandModel != null) { hasDedicatedKiraStandModel = true; return kiraStandModel; }
#endif
                hasDedicatedKiraStandModel = false;
                return ResolveKiraProxyFallback(stand: true);
            }
            if (loadout == Loadouts.SheerHeartAttack)
            {
                if (sheerHeartAttackModel != null) { hasDedicatedShaModel = true; return sheerHeartAttackModel; }
#if UNITY_EDITOR
                sheerHeartAttackModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/kira/sheer_heart_attack.fbx");
                if (sheerHeartAttackModel != null) { hasDedicatedShaModel = true; return sheerHeartAttackModel; }
#endif
                hasDedicatedShaModel = false;
                return ResolveKiraProxyFallback(stand: false);
            }
            if (loadout == Loadouts.Okada)
            {
                if (okadaModel != null) return okadaModel;
#if UNITY_EDITOR
                okadaModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/okada/okada.fbx");
                if (okadaModel != null) return okadaModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.RyougiShiki)
            {
                if (ryougiShikiModel != null) return ryougiShikiModel;
#if UNITY_EDITOR
                ryougiShikiModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/shiki_ryougi/shiki_ryougi.fbx");
                if (ryougiShikiModel != null) return ryougiShikiModel;
#endif
                return unitModel;
            }
            if (loadout == Loadouts.TohnoShiki)
                return ResolveTohnoShikiModel(0);
            if (loadout == Loadouts.Hassan)
                return ResolveHassanModel(0);
            return loadout switch
            {
                Loadouts.Zenitsu => zenitsuModel != null ? zenitsuModel : unitModel,
                Loadouts.Vespa => vespaModel != null ? vespaModel : unitModel,
                Loadouts.LiShuwen => liShuwenModel != null ? liShuwenModel : unitModel,
                Loadouts.LeiHeng => leiHengModel != null ? leiHengModel : unitModel,
                Loadouts.Valencina => valencinaModel != null ? valencinaModel : unitModel,
                Loadouts.MetalBat => metalBatModel != null ? metalBatModel : unitModel,
                Loadouts.Billy => billyModel != null ? billyModel : unitModel,
                Loadouts.Ricardo => ricardoModel != null ? ricardoModel : unitModel,
                _ => unitModel,
            };
        }

        static bool hasDedicatedKiraModel, hasDedicatedKiraStandModel, hasDedicatedShaModel;

        internal static bool HasDedicatedKiraPrefab(string loadout) => loadout switch
        {
            Loadouts.Kira => hasDedicatedKiraModel,
            Loadouts.KiraStand => hasDedicatedKiraStandModel,
            Loadouts.SheerHeartAttack => hasDedicatedShaModel,
            _ => false,
        };

        internal GameObject ResolveVoidShikiModel()
        {
            if (voidShikiModel != null) return voidShikiModel;
#if UNITY_EDITOR
            voidShikiModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/void_shiki/void_shiki.fbx");
            if (voidShikiModel != null) return voidShikiModel;
#endif
            return null;
        }

        GameObject ResolveKiraProxyFallback(bool stand)
        {
            if (stand)
            {
                if (brunoStandModel != null) return brunoStandModel;
                if (rohanStandModel != null) return rohanStandModel;
            }
            if (brunoModel != null) return brunoModel;
            if (rohanModel != null) return rohanModel;
#if UNITY_EDITOR
            if (stand)
            {
                brunoStandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/bruno_stand.fbx");
                if (brunoStandModel != null) return brunoStandModel;
                rohanStandModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/rohan/rohan_stand.fbx");
                if (rohanStandModel != null) return rohanStandModel;
            }
            brunoModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/bruno.fbx");
            if (brunoModel != null) return brunoModel;
            rohanModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/rohan/rohan.fbx");
            if (rohanModel != null) return rohanModel;
#endif
            return unitModel;
        }

        static GameObject cachedSquashPrefab;
        static GameObject ResolveSquashPrefab() =>
            cachedSquashPrefab != null ? cachedSquashPrefab : (cachedSquashPrefab = Resources.Load<GameObject>("Items/Squash"));

        internal GameObject ResolveStrashilkaHunterModel() =>
            FindTableModel("models/items/strashilka/bashenan_hei.vmdl");

        internal GameObject ResolveKiraKosakuModel()
        {
            if (kiraKosakuModel != null) return kiraKosakuModel;
#if UNITY_EDITOR
            kiraKosakuModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/kira/kira_kosaku.fbx");
            if (kiraKosakuModel != null) return kiraKosakuModel;
#endif
            return ResolveHeroPrefab(Loadouts.Kira);
        }

        internal GameObject ResolveTohnoShikiModel(int form)
        {
            switch (form)
            {
                case 1:
                    if (tohnoShikiQiyeModel != null) return tohnoShikiQiyeModel;
#if UNITY_EDITOR
                    tohnoShikiQiyeModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/tohno_shiki/qiye1.fbx");
                    if (tohnoShikiQiyeModel != null) return tohnoShikiQiyeModel;
#endif
                    return tohnoShikiModel != null ? tohnoShikiModel : unitModel;
                case 2:
                    if (tohnoShikiSajuModel != null) return tohnoShikiSajuModel;
#if UNITY_EDITOR
                    tohnoShikiSajuModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/tohno_shiki/tohno_saju.fbx");
                    if (tohnoShikiSajuModel != null) return tohnoShikiSajuModel;
#endif
                    return tohnoShikiModel != null ? tohnoShikiModel : unitModel;
                default:
                    if (tohnoShikiModel != null) return tohnoShikiModel;
#if UNITY_EDITOR
                    tohnoShikiModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/tohno_shiki/toono_shiki2.fbx");
                    if (tohnoShikiModel != null) return tohnoShikiModel;
#endif
                    return unitModel;
            }
        }

        internal GameObject ResolveHassanModel(int form)
        {
            switch (form)
            {
                case 1:
                    if (hassanS02Model != null) return hassanS02Model;
#if UNITY_EDITOR
                    hassanS02Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/hassan/hassan_s02.fbx");
                    if (hassanS02Model != null) return hassanS02Model;
#endif
                    return hassanS01Model != null ? hassanS01Model : unitModel;
                case 2:
                    if (hassanS03Model != null) return hassanS03Model;
#if UNITY_EDITOR
                    hassanS03Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/hassan/hassan_s03.fbx");
                    if (hassanS03Model != null) return hassanS03Model;
#endif
                    return hassanS01Model != null ? hassanS01Model : unitModel;
                default:
                    if (hassanS01Model != null) return hassanS01Model;
#if UNITY_EDITOR
                    hassanS01Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/hassan/hassan_s01.fbx");
                    if (hassanS01Model != null) return hassanS01Model;
#endif
                    return unitModel;
            }
        }

        GameObject ResolveModelPrefab(Simulation world, Unit unit, IUnitLoadoutView existingView = null)
        {
            if (unit == null) return unitModel;
            if (existingView?.UsesEmptyModelRoot == true) return null;
            var variant = existingView?.ResolveModelPrefab(this, world, unit);
            if (variant != null) return variant;
            return unit.Loadout switch
            {
                Loadouts.Zenitsu or Loadouts.Vespa or Loadouts.LiShuwen or Loadouts.LeiHeng or Loadouts.Valencina or Loadouts.MetalBat or Loadouts.Hei or Loadouts.Billy or Loadouts.Ricardo or Loadouts.Bruno or Loadouts.BrunoStand or Loadouts.Rohan or Loadouts.RohanStand or Loadouts.TohnoShiki or Loadouts.Kira or Loadouts.KiraStand or Loadouts.SheerHeartAttack or Loadouts.Okada or Loadouts.RyougiShiki or Loadouts.Hassan => ResolveHeroPrefab(unit.Loadout),
                Loadouts.Kiritsugu => kiritsuguModel != null ? kiritsuguModel : unitModel,
                Loadouts.Rin => rinModel != null ? rinModel : unitModel,
                Loadouts.Ilyasviel => ilyasvielModel != null ? ilyasvielModel : unitModel,
                Loadouts.HeraclesSummon => berserkerCarModel != null ? berserkerCarModel : unitModel,
                Loadouts.Len => unit.MasterIsLenCat && lenCatModel != null ? lenCatModel : (lenModel != null ? lenModel : unitModel),
                Loadouts.Shiro => shiroModel != null ? shiroModel : unitModel,
                Loadouts.DarkSakura => (world != null && !world.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked && blackShadowModel != null)
                    ? blackShadowModel
                    : (darkSakuraModel != null ? darkSakuraModel : unitModel),
                Loadouts.AngraGrail => angraGrailModel != null ? angraGrailModel : unitModel,
                Loadouts.HeroDecoy => ResolveHeroDecoyPrefab(world, unit),
                Loadouts.WardObserver or Loadouts.WardSentry => FindTableModel("models/props_gameplay/default_ward.vmdl"),
                Loadouts.StrashilkaMine => FindTableModel("models/props_gameplay/neutral_stash.vmdl"),
                Loadouts.StrashilkaHunter => ResolveStrashilkaHunterModel(),
                Loadouts.Squash => ResolveSquashPrefab() ?? unitModel,
                Loadouts.HitogamiRat => null,
                Loadouts.KnifeTrap => null,
                Loadouts.Pepsiman => Resources.Load<GameObject>("Events/Pepsiman/pepsiman") ?? unitModel,
                Loadouts.PepsiVending => Resources.Load<GameObject>("Events/Pepsiman/Vending/pepsi_vending") ?? unitModel,
                Loadouts.ColaVending => Resources.Load<GameObject>("Events/Pepsiman/Vending/cola_vending") ?? unitModel,
                Loadouts.BigPepsiCanVehicle => BigPepsiCanView.LoadPrefab() ?? unitModel,
                _ => unitModel,
            };
        }

        GameObject ResolveHeroDecoyPrefab(Simulation world, Unit decoy)
        {
            var hero = world?.GetMasterTargetHero(decoy);
            if (hero != null && (uint)hero.Id < (uint)entries.Count)
            {
                var variant = entries[hero.Id]?.LoadoutView?.ResolveModelPrefab(this, world, hero);
                if (variant != null) return variant;
            }
            return ResolveHeroPrefab(hero?.Loadout);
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
            PauseHeiAirDropAudio(paused);
            delusionWorldAudio.OnPauseChanged(paused);
        }

        internal static void PauseSource(AudioSource src, bool paused)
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
            ClearWorldAndOverlayFx(); HideShiroWorldVisuals(); ClearProjectilePoseTracks(); ClearSquashKatakana();
            VoidBlackBackdropActive = false;
            VoidMansionModeActive = false;
            MapWorld.Current?.SetMansionVoidMode(false);
            MapSky.Current?.SetLocalMadnessAtmosphere(0f, 0f, Vector3.zero);
            ambientMinimapGhostActive = false;
            MapWorld.Current?.SetBackdropHidden(false);
            HoverOutlineRenderFeature.ClearVoidMansionVeil();
            mapPropViews.Dispose();
            FogOfWarView.Clear();
            BaseZoneView.HideAll();
            DuelZoneView.HideAll();
            TriadCursorView.HideAll();
            RinBoundedFieldView.HideAll();
            DarkSakuraShadowGiantView.HideAll();
            DarkSakuraCorruptionView.HideAll();
            DarkSakuraDevourView.HideAll();
            AngraMainyuEventView.HideAll();
            LenSnowArenaView.HideAll();
            RyougiBoundaryArenaView.HideAll();
            TohnoMansionEventView.HideAll();
            TohnoMansionIllusionView.HideAll();
            RestoreEnvironmentAudioMuffle();
            Bind(null);
            VfxPlayer.UnitClockResolver = null;
            ViewClock.GlobalTimeScale = 1f;
            ViewClock.OwnTimeScale = 1f;
            ViewClock.ResetEnvironmentMuffle();
            ViewClock.ResetMapShaderClock();
        }

        void OnDestroy()
        {
            mapPropViews.Dispose();
            FogOfWarView.Dispose();
            BaseZoneView.Dispose();
            DuelZoneView.Dispose();
            TriadCursorView.Dispose();
            RinBoundedFieldView.Dispose();
            DarkSakuraShadowGiantView.Dispose();
            DarkSakuraCorruptionView.Dispose();
            DarkSakuraDevourView.Dispose();
            DarkSakuraWormView.Dispose();
            AngraMainyuEventView.Dispose();
            LenSnowArenaView.Dispose();
            FuyukiWinterTheme.Dispose();
            delusionWorldAudio.Dispose();
            TohnoMansionEventView.DisposeSharedAssets();
            TohnoMansionIllusionView.DisposeSharedAssets();
            DisposeIkkiAfterimages();
            DisposeHeroTranslucentMaterials();
            DisposeSharedMangAssets();
            DisposeSharedShinAssets();
            DisposeSharedRendSpaceAssets();
            DisposeSharedHarpoonHandAssets();
            DisposeSharedMetalBatAssets();
            DisposeSharedLiShuwenGlassesAssets(); DisposeSharedLiShuwenGComboAssets();
            DisposeSharedLeiHengVfxAssets(); DisposeShiroWorldVisuals(); DisposeSharedHeiAssets(); DisposeSharedBrunoAssets();
            DestroyBillyTrailRenderers(); DisposeBillyBulletTrailAssets(); DisposeBillyComboAssets(); DisposeBilly3pKnifeSharedAssets(); DisposeBillyFpRangeRing();
            DisposeSelectionRing(); DisposeBisectionAssets(); DisposeSharedTeterivBeerAssets(); DisposeSharedGroundDecalAssets(); DisposeSquashKatakana();
            RohanSharedVfxAssets.DisposeSharedAssets();
            RohanStoryVfx.DisposeSharedAssets();
            RohanPageVfx.DisposeSharedAssets();
            RohanInkStrokes.DisposeSharedAssets();
            RohanHudTearVfx.DisposeSharedAssets();
            SkillFxLayer.DisposeSharedAssets();
            ValencinaFx.DisposeSharedAssets();
            KiraWorldVfx.DisposeSharedAssets();
            KiraBtdCinematicView.DisposeSharedAssets();
            OkadaVfxEngine.DisposeSharedAssets();
            RyougiShikiVfxEngine.DisposeSharedAssets();
            RyougiBoundaryArenaView.Dispose();
            HassanWorldVfx.DisposeSharedAssets();
            HassanDirkFx.DisposeSharedAssets();
            HassanCloakFx.DisposeSharedAssets();
            HassanZabaniyaFx.DisposeSharedAssets();
            HassanTransplantFx.DisposeSharedAssets();
            HoverOutlineRenderFeature.DisposeMysticEyesResources();
            TohnoVoidEventView.DisposeSharedAssets();
            TohnoSchizophreniaView.DisposeSharedAssets();
            TohnoSchizoFuyukiDistricts.DisposeSharedAssets();
            TohnoSchizoEventFxView.DisposeSharedAssets();
            TrueTohnoTView.DisposeSharedAssets();
            VoidMansionMapPanel.DisposeSharedAssets();
            ViewRuntimeUtils.DisposeSharedAssets();
            ReleasePrewarmedAudio();
            ResetPrecacheState();
        }

        void OnClientTicked()
        {
            if (net == null) return;
            Bind(net.Client);
            if (net.Client != null && net.Client.UsesLocalTimeline && !net.Client.World.IsSimulationPaused)
                smoothing.OnTick(net.Client.World);
        }

        void OnSnapshotApplied()
        {
            if (net == null) return;
            Bind(net.Client);
            if (net.Client != null && net.Client.UsesLocalTimeline)
                smoothing.OnCorrected(net.Client.World);
        }

        void Update()
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Units);
            try { UpdateCore(); }
            finally { PerfSpikeTracker.EndScope(PerfScope.Units, perfTok); }
        }

        void UpdateCore()
        {
            if (net == null) return;
            var client = net.Client;
            int activeCount = client != null ? client.World.Units.Count : 0;
            for (int i = activeCount; i < entries.Count; i++)
            {
                CharacterDouble.Release(ref entries[i].Double);
                entries[i].CurrentUnit = null;
                if (entries[i].Transform != null && entries[i].Transform.gameObject.activeSelf)
                    entries[i].Transform.gameObject.SetActive(false);
                CleanupTeterivBeerRig(i);
                squashKatakanaVfx?.HideOwner(i);
            }
            Own = null;
            RouteCamera = null;
            OwnCombo = null;
            DisorientCamera = default;
            FlightZoomBoost = 0f;
            FlightLookAhead = Vector3.zero;
            GameplayCameraTilt = default;
            ActiveFirstPersonCamera = default;
            FirstPersonHiddenUnitId = -1;
            FirstPersonTargetLock = FirstPersonLockKind.None;
            FirstPersonLockedTargetDistance = -1f;
            FirstPersonKnifeEquipped = false;
            SuppressesDeathRecap = false;
            OwnLocksCameraOnHero = false;
            OwnHidesAllHud = false;
            BeginStatusFxFrame();
            if (client == null)
            {
                SyncWorldPause(false);
                GameAudioManager.SuppressMatchMusic = false;
                ClearHoveredUnit();
                HoverOutlineRenderFeature.ClearStatusEntries(); ClearGroundDecals();
                HoverOutlineRenderFeature.ClearTranslucentEntries(); HoverOutlineRenderFeature.ClearSumiE();
                HoverOutlineRenderFeature.ClearNoirAim();
                HoverOutlineRenderFeature.ClearChromaticSever();
                HoverOutlineRenderFeature.ClearDelusionDecay();
                MapSky.Current?.SetLocalDelusionDecay(0f);
                wasDelusionDecayRendered = false;
                delusionShatterRemaining = 0f;
                delusionWorldAudio.Clear();
                VoidBlackBackdropActive = false;
            VoidMansionModeActive = false;
            MapWorld.Current?.SetMansionVoidMode(false);
            MapSky.Current?.SetLocalMadnessAtmosphere(0f, 0f, Vector3.zero);
            ambientMinimapGhostActive = false;
            MapWorld.Current?.SetBackdropHidden(false);
            HoverOutlineRenderFeature.ClearVoidMansionVeil();
                mapPropViews.SetBackdropHidden(false);
                FogOfWarView.Clear();
                BaseZoneView.HideAll();
                DuelZoneView.HideAll();
                TriadCursorView.HideAll();
                DuelIntroTheaterView.CleanupAll();
                RinBoundedFieldView.HideAll();
            DarkSakuraShadowGiantView.HideAll();
                DarkSakuraCorruptionView.HideAll();
                DarkSakuraDevourView.HideAll();
                DarkSakuraWormView.HideAll();
                AngraMainyuEventView.HideAll();
                LenSnowArenaView.HideAll();
                RyougiBoundaryArenaView.HideAll();
                TohnoMansionEventView.HideAll();
                TohnoMansionIllusionView.HideAll();
                RestoreEnvironmentAudioMuffle();
                indexedEventsWorld = null;
                Bind(null);
                SyncMatchAudioLifecycle(null);
                ViewClock.GlobalTimeScale = 1f;
                ViewClock.OwnTimeScale = 1f;
                ViewClock.ResetEnvironmentMuffle();
                ViewClock.StepMapShaderClock(Time.deltaTime, 1f, VfxPlayer.Paused);
                StepPrecache(null);
                return;
            }
            Bind(client);
            SyncMatchAudioLifecycle(client);

            var world = client.World;
            SyncDelusionWorldTransition(client, world);
            StepPrecache(world);
            bool worldPaused = world.IsSimulationPaused;
            SyncWorldPause(worldPaused);
            frameDt = worldPaused ? 0f : Time.deltaTime;
            if (!worldPaused)
                IllusionFlickerClock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool ownComboMusicPlaying = false;
            nextNonPassiveComboMusicActive = false;

            bool localHost = client.UsesLocalTimeline;
            if (!worldPaused && localHost) smoothing.Decay(frameDt);
            var remote = client.Remote;
            float t = worldPaused ? pausedTickFrac
                : (net.Network != null && net.Network.TimeManager != null ? (float)net.Network.TimeManager.GetTickPercentAsDouble() : 0f);
            float interpT = localHost ? t : remote.TicksPastWorld;
            frameInterpT = interpT;
            frameIsLocalHost = localHost;
            SyncProjectilePoseTracks(world, world, client.OwnUnitId);
            ViewClock.GlobalTimeScale = world.GlobalTimeScale;
            ViewClock.StepMapShaderClock(frameDt, ViewClock.GlobalTimeScale, VfxPlayer.Paused);
            var ownUnit = world.GetUnit(client.OwnUnitId);
            var circles = Perception.Find(ownUnit, PerceptionEffect.Circles);
            var doubles = Perception.Find(ownUnit, PerceptionEffect.Doubles);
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

            bool podiumActive = net.CurrentLobbyPhase == LobbyPhase.InMatch
                && ((world.Rounds.Enabled && world.Rounds.MatchEnded) || (net.CanPreview && net.PreviewPodium));

            // Full-screen chromatic sever post-process for the affected victim player's own camera.
            var chromaticHost = ownUnit;
            if (chromaticHost != null && chromaticHost.Kind != UnitKind.Hero && world.GetHero(chromaticHost) is Unit hostHero)
                chromaticHost = hostHero;
            if (!podiumActive && chromaticHost != null
                && chromaticHost.TryGetScreenChromaticDrain(out int scCuts, out int scMask, out float scFlash, out float scWeight))
            {
                HoverOutlineRenderFeature.SetChromaticSever(
                    scCuts, scMask, scFlash, scCuts >= 10 ? 1f : 0f, scWeight, Time.unscaledTime);
            }
            else
            {
                HoverOutlineRenderFeature.ClearChromaticSever();
            }

            // Full 3D world-collapse (map buildings, ground, trees, sky, hero meshes) + refined optical finish
            // during the final ~1.5 s of a local delusion illusion, plus a crisp 0.26 s glass-break reveal on Phase 3.
            if (delusionShatterRemaining > 0f && !worldPaused)
                delusionShatterRemaining = Mathf.Max(0f, delusionShatterRemaining - frameDt);
            float delusionDecay = !podiumActive && client.IsDelusionIllusionActive
                ? client.DelusionCollapseProgress
                : 0f;
            float delusionShatter = !podiumActive && delusionShatterRemaining > 0f
                ? Mathf.Clamp01(delusionShatterRemaining / DelusionShatterDuration)
                : 0f;
            bool delusionSwapNeeded = !podiumActive && delusionDecay > 0.001f;
            FuyukiWinterTheme.SetDelusionMaterialSwapRequired(MapWorld.Current, delusionSwapNeeded);
            delusionWorldAudio.Sync(this, !podiumActive && client.IsDelusionIllusionActive, delusionDecay, worldPaused);
            if (delusionDecay > 0.001f || delusionShatter > 0.001f)
            {
                Vector3 victimWorld = ownUnit != null ? WorldScale.ToWorld(ownUnit.Position) : Vector3.zero;
                HoverOutlineRenderFeature.SetDelusionDecay(delusionDecay, delusionShatter, IllusionFlickerClock, victimWorld);
                MapSky.Current?.SetLocalDelusionDecay(delusionDecay);
                wasDelusionDecayRendered = true;
            }
            else if (wasDelusionDecayRendered)
            {
                wasDelusionDecayRendered = false;
                HoverOutlineRenderFeature.ClearDelusionDecay();
                MapSky.Current?.SetLocalDelusionDecay(0f);
            }

            BuildUnitEventIndex(world);
            Entry ownEntry = null;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var unit = world.Units[i];
                bool ownHeroUnit = unit.Id == client.OwnUnitId;
                bool localOwned = IsLocalOwned(world, unit, client.OwnUnitId);
                var drawnWorld = world;

                var loadout = unit.Loadout;
                var existingView = i < entries.Count && entries[i].Loadout == loadout ? entries[i].LoadoutView : null;
                var desiredPrefab = ResolveModelPrefab(drawnWorld, unit, existingView);
                if (i == entries.Count)
                {
                    entries.Add(Create(i, loadout, desiredPrefab));
                }
                else if (entries[i].Transform == null || entries[i].Loadout != loadout || entries[i].ModelPrefab != desiredPrefab)
                {
                    var prev = entries[i];
                    bool sameLoadoutVariant = prev.Loadout == loadout && !prev.Resync && prev.Transform != null;
                    bool preserveView = sameLoadoutVariant && prev.LoadoutView?.PreserveAcrossModelSwap == true;
                    var prevPos = sameLoadoutVariant ? prev.Transform.position : default;
                    var prevRot = sameLoadoutVariant ? prev.Transform.rotation : Quaternion.identity;
                    CleanupEntry(prev, i, dropTimed: !sameLoadoutVariant, preserveLoadoutView: preserveView);
                    if (prev.Transform != null) Destroy(prev.Transform.gameObject);
                    var next = Create(i, loadout, desiredPrefab);
                    if (sameLoadoutVariant)
                    {
                        if (preserveView)
                        {
                            next.LoadoutView = prev.LoadoutView;
                            next.LoadoutView.OnModelSwapped(this, prev, next);
                        }
                        CopyMasterCounters(prev, next);
                        next.Transform.SetPositionAndRotation(prevPos, prevRot);
                        next.WasUsingPredicted = prev.WasUsingPredicted;
                        next.SeenEventId = prev.SeenEventId;
                        next.SeenTeleportTick = prev.SeenTeleportTick;
                        next.SeenTurnTeleportTick = prev.SeenTurnTeleportTick;
                        next.SeenTurnBlinkTick = prev.SeenTurnBlinkTick;
                        next.SeenAttackTick = prev.SeenAttackTick;
                        next.SeenDamagedTick = prev.SeenDamagedTick;
                        next.SeenBleedStacks = prev.SeenBleedStacks;
                        next.HitFlashRemaining = prev.HitFlashRemaining;
                        next.Resync = false;
                    }
                    entries[i] = next;
                }
                var e = entries[i];
                if (ownHeroUnit) ownEntry = e;
                if (e.Animation != null && e.Animation.enabled == worldPaused) e.Animation.enabled = !worldPaused;
                e.CurrentUnit = unit;
                e.CurrentTimeScale = unit.TimeScale;
                if (e.ParticleModel != null) e.ParticleModel.UnitTimeScale = unit.TimeScale;
                int audioPriority = ownHeroUnit ? 32 : 64;
                if (e.Audio != null && e.Audio.priority != audioPriority) e.Audio.priority = audioPriority;
                if (e.VoiceAudio != null && e.VoiceAudio.priority != audioPriority) e.VoiceAudio.priority = audioPriority;
                if (e.ComboMusic != null)
                {
                    int musicPriority = e.ComboMusic.spatialBlend < 0.5f ? 32 : 64;
                    if (e.ComboMusic.priority != musicPriority) e.ComboMusic.priority = musicPriority;
                }
                ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio ?? e.VoiceAudio, e.AudioLowPass, unit.TimeScale);
                float unitDt = frameDt * unit.TimeScale;
                if (e.LoadoutView is MasterLoadoutView mv && mv.KiritsuguHideRemaining > 0f)
                    mv.KiritsuguHideRemaining = Mathf.Max(0f, mv.KiritsuguHideRemaining - unitDt);
                if (e.ActionRemaining > 0f && !float.IsPositiveInfinity(e.ActionRemaining))
                    e.ActionRemaining = Mathf.Max(0f, e.ActionRemaining - unitDt);
                if (!e.Transform.gameObject.activeSelf)
                    e.Transform.gameObject.SetActive(true);
                bool drawn = localHost
                    ? smoothing.TryGetPosition(unit.Id, t, out var p)
                    : remote.TryGetPosition(unit.Id, out p);
                var drawnSimPos = drawn ? p : unit.Position;
                var pos = WorldScale.ToWorld(drawnSimPos);
                var curPos = e.Transform.position;

                bool drawnHeight = localHost
                    ? smoothing.TryGetHeight(unit.Id, t, out var h)
                    : remote.TryGetHeight(unit.Id, out h);
                float height = (drawnHeight ? h : drawnWorld.UnitHeight(unit)) * WorldScale.MetersPerUnit;
                var worldPos = new Vector3(pos.x, pos.y + height, pos.z);
                var delta = new Vector3(worldPos.x - curPos.x, 0f, worldPos.z - curPos.z);
                bool transformMoved = (curPos - worldPos).sqrMagnitude > 1e-10f;
                if (transformMoved) e.Transform.position = worldPos;

                bool teleportedTurn = !e.Resync
                    && (unit.LastTeleportTick > e.SeenTurnTeleportTick
                        || unit.LastBlinkTick > e.SeenTurnBlinkTick);
                e.SeenTurnTeleportTick = unit.LastTeleportTick;
                e.SeenTurnBlinkTick = unit.LastBlinkTick;
                float dx = worldPos.x - curPos.x;
                float dz = worldPos.z - curPos.z;
                float horizDistSq = dx * dx + dz * dz;
                float snapMeters = Mathf.Max(3.5f, frameDt * 180f);
                bool unitSnapped = teleportedTurn || e.Resync
                    || (unit.Dash == null && horizDistSq > snapMeters * snapMeters);

                float speed = frameDt > 0f ? delta.magnitude / frameDt : 0f;
                float rawUnitSpeed = unitSnapped ? 0f : speed / Mathf.Max(0.05f, unit.TimeScale);
                if (unitSnapped)
                {
                    e.MoveSpeedHoldRemaining = 0f;
                    e.HeldMoveSpeed = 0f;
                }
                else if (rawUnitSpeed > RunThreshold)
                {
                    e.HeldMoveSpeed = rawUnitSpeed;
                    e.MoveSpeedHoldRemaining = 0.06f;
                }
                else if (!worldPaused && e.MoveSpeedHoldRemaining > 0f && (unit.MoveTarget.HasValue || (!localHost && remote.IsStarving)))
                {
                    e.MoveSpeedHoldRemaining -= frameDt;
                }
                else
                {
                    e.MoveSpeedHoldRemaining = 0f;
                    e.HeldMoveSpeed = rawUnitSpeed;
                }
                float unitSpeed = e.MoveSpeedHoldRemaining > 0f ? e.HeldMoveSpeed : rawUnitSpeed;
                bool rotChanged = false;
                if (!worldPaused && unit.IsAlive && !(unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed))
                {
                    EnsureLoadoutViewForUnit(e, unit);
                    var rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    bool snapTurn = unitSnapped || unit.Kind != UnitKind.Hero || e.LoadoutView?.SnapsTurn(unit) == true;
                    float turnRateOverride = e.LoadoutView != null ? e.LoadoutView.TurnDegreesPerSecondOverride(unit) : -1f;
                    float effectiveTurnRate = turnRateOverride > 0f ? turnRateOverride : TurnDegreesPerSecond;
                    var prevRot = e.Transform.rotation;
                    var nextRot = snapTurn ? rotation
                        : Quaternion.RotateTowards(prevRot, rotation, effectiveTurnRate * frameDt * unit.TimeScale);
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
                PlaceSelectionRing(e, unit, pos, transformMoved || rotChanged, flashScale);

                bool wasResync = e.Resync;
                if (e.Resync)
                {
                    MarkSeen(e, drawnWorld, unit, resetActive: true);
                    SyncStatusSeen(e, unit, resetActive: true);
                    e.Resync = false;
                }
                bool parkedMaster = unit.Kind == UnitKind.Master && (unit.MasterState == MasterState.Parked
                    || (unit.MasterState == MasterState.Downed && MasterCore.IsPermanentlyDead(unit)));
                bool grailDying = loadout == Loadouts.AngraGrail
                    && drawnWorld.Rounds.AngraMainyu.Active
                    && drawnWorld.Rounds.AngraMainyu.BossDefeated
                    && e.DeathElapsed < 1.30f;
                bool despawnedCompanion = (unit.Kind == UnitKind.Summon || unit.Kind == UnitKind.Decoy || unit.Kind == UnitKind.Ward || (unit.Kind == UnitKind.Objective && !grailDying)) && !unit.IsAlive;
                bool localVoidTrial = ownUnit != null && drawnWorld != null && drawnWorld.IsInVoidTrial(ownUnit);
                bool mansionFinale = drawnWorld != null && drawnWorld.Rounds.TohnoMansionEvent.Active && drawnWorld.Rounds.TohnoMansionEvent.FinaleActive;
                bool hidden = mansionFinale
                    ? true
                    : (localVoidTrial
                        ? (podiumActive || unit.Id != ownUnit.Id)
                        : (podiumActive || parkedMaster || despawnedCompanion || unit.IsHiddenFromMap
                            || !IsUnitVisibleInView(drawnWorld, unit, ownUnit)));
                bool downedMaster = unit.Kind == UnitKind.Master && unit.MasterState == MasterState.Downed;
                bool sameTeam = ownUnit != null && drawnWorld.AreAllies(unit, ownUnit);
                bool camoShader = unit.IsCamouflaged && (ownUnit == null || sameTeam || drawnWorld.IsCamouflagedFrom(unit, ownUnit));
                bool hideCamoChrome = unit.IsCamouflaged && (ownUnit == null || (!sameTeam && drawnWorld.IsCamouflagedFrom(unit, ownUnit)));
                e.HiddenByFog = hidden;
                e.HiddenByCamo = ownUnit != null && !sameTeam && camoShader;
                e.HiddenInSky = loadout == Loadouts.Zenitsu && ZenitsuCombo.Of(unit)?.Hidden == true;
                e.UntargetableForHud = hidden || !unit.IsAlive || unit.IsComboProtected || hideCamoChrome || unit.Kind == UnitKind.Summon || downedMaster;

                if (!worldPaused) RestoreAnimationChannelScale(e);
                ShowCastEvents(e, drawnWorld, unit, localOwned, hidden);
                if (unit.LastAttackTick < e.SeenAttackTick) e.SeenAttackTick = unit.LastAttackTick;
                if (unit.LastAttackTick > e.SeenAttackTick)
                {
                    e.SeenAttackTick = unit.LastAttackTick;
                    if (!hidden && unit.IsAlive && unit.Casting == null && unit.Dash == null && e.Animation != null
                        && !(e.LoadoutView?.SuppressBasicAttackClip(unit, unitSpeed) ?? false))
                    {
                        e.AttackAnimToggle = !e.AttackAnimToggle;
                        string clip;
                        float attackRate, attackDur;
                        if (e.LoadoutView == null || !e.LoadoutView.TryResolveBasicAttackAnim(unit, e.Animation, e.AttackAnimToggle, out clip, out attackRate, out attackDur))
                        {
                            string rawAttackClip = e.AttackAnimToggle ? "attack_1" : "attack_2";
                            clip = ResolveClip(e.Animation, rawAttackClip) ?? ResolveClip(e.Animation, "attack_1");
                            attackRate = 1.25f;
                            attackDur = 0.65f;
                        }
                        if (clip != null)
                        {
                            float pace = Mathf.Max(0.1f, Simulation.BasicAttackRate(unit));
                            e.ActionBaseRate = attackRate * pace;
                            e.ActionRemaining = attackDur / pace;
                            e.PlayOutRate = -1f;
                            PlayFromStart(e, clip, e.ActionBaseRate * unit.TimeScale, unit.TimeScale);
                            e.LoadoutView?.OnAttackStart(this, unit, e.AttackAnimToggle ? 0 : 1, pace);
                        }
                    }
                }
                if (unit.IsHeroCombatant && unitSpeed > RunThreshold && unit.Casting == null && unit.Dash == null && unit.AttackSwingRemaining <= 0f && unit.LockRemaining <= 0f
                    && (e.Clip == "attack_1" || e.Clip == "attack_2" || e.Clip == "attack_3" || e.Clip == "attack_heavy" || e.Clip == "attack" || e.Clip == "lancer2_attack_poke" || e.Clip == "lancer2_attack_thrash"))
                    e.ActionRemaining = 0f;
                bool disguise = circles != null
                    && (unit.Kind == UnitKind.Hero || unit.Kind == UnitKind.Master || unit.Kind == UnitKind.Decoy || unit.SharesOwnerHealth);
                if (hideCamoChrome) HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);
                ShowItemVisuals(e, drawnWorld, unit, hidden || disguise || e.MeshHidden, ownUnit == null || sameTeam, camoShader);
                bool strashilkaActing = (loadout == Loadouts.StrashilkaMine || loadout == Loadouts.StrashilkaHunter)
                    && ShowStrashilka(e, drawnWorld, unit, hidden);
                if (loadout == Loadouts.Squash)
                    ShowSquash(e, drawnWorld, unit, ownUnit, hidden, ownUnit == null || sameTeam);
                if (loadout == Loadouts.HitogamiRat)
                    ShowHitogamiRat(e, drawnWorld, unit, hidden, ownUnit == null || sameTeam);
                bool lenStealthEnemy = !sameTeam && drawnWorld.HasLenStealth(unit);
                bool masterActing = ShowMasterAndCompanions(e, drawnWorld, unit, localOwned, hidden, ownUnit, unitSpeed);
                ShowKiritsuguMark(e, unit, hidden);
                ShowLenSleepMark(e, unit, hidden);
                ShowShiroAvalonAura(e, unit, hidden);
                bool heroActing = false;
                switch (loadout)
                {
                    case Loadouts.Ikki:
                        ShowHeavySlash(e, i, unit, hidden, ownHeroUnit);
                        ShowBoostDash(e, unit, hidden, ownHeroUnit);
                        ShowIkkiCombo(e, unit, hidden, ownHeroUnit, localMusic: lenStealthEnemy);
                        heroActing = IkkiFF.Of(unit)?.Stage == BoostDashStage.Hold;
                        break;
                    case Loadouts.Zenitsu:
                        heroActing = ShowAllZenitsu(e, drawnWorld, unit, false, hidden, ownHeroUnit, ownUnit);
                        if (ownHeroUnit) OwnCombo = ZenitsuCombo.Of(unit);
                        break;
                    case Loadouts.Vespa:
                        heroActing = ShowVespa(e, i, drawnWorld, unit, false, localOwned, hidden, ownUnit, unitSpeed);
                        break;
                    case Loadouts.LiShuwen:
                        heroActing = ShowLiShuwen(e, i, drawnWorld, unit, false, hidden, ownHeroUnit, ownUnit, interpT, unitSpeed);
                        break;
                    case Loadouts.LeiHeng:
                        heroActing = ShowLeiHeng(e, i, drawnWorld, unit, false, localOwned, hidden, ownUnit);
                        break;
                    case Loadouts.MetalBat:
                        heroActing = ShowMetalBat(e, i, drawnWorld, unit, false, localOwned, hidden, ownUnit);
                        break;
                    case Loadouts.Hei:
                        if ((disguise || e.MeshHidden) && e.LoadoutView is HeiLoadoutView heiHiddenView)
                        {
                            heiHiddenView.DashAfterimageRemaining = 0f;
                            heiHiddenView.LatchAfterimageRemaining = 0f;
                        }
                        heroActing = ShowHei(e, i, drawnWorld, unit, hidden, ownHeroUnit, ownUnit, unitSpeed);
                        break;
                    case Loadouts.Billy:
                        heroActing = ShowBilly(e, i, drawnWorld, unit, hidden, ownHeroUnit, ownUnit);
                        break;
                    case Loadouts.Ricardo:
                        heroActing = ShowRicardo(e, i, drawnWorld, unit, false, hidden, ownHeroUnit, ownUnit, lenStealthEnemy);
                        break;
                    case Loadouts.Bruno:
                        heroActing = ShowBruno(e, drawnWorld, unit, hidden, ownHeroUnit, ownUnit);
                        break;
                    case Loadouts.BrunoStand:
                        heroActing = ShowBrunoStand(e, drawnWorld, unit, hidden);
                        break;
                    case Loadouts.Rohan:
                        heroActing = (e.LoadoutView as RohanLoadoutView)?.UpdateUnit(this, e, drawnWorld, unit, hidden) ?? false;
                        break;
                    case Loadouts.RohanStand:
                        heroActing = (e.LoadoutView as RohanStandLoadoutView)?.UpdateStand(this, e, drawnWorld, unit, hidden) ?? false;
                        break;
                    default:
                        heroActing = e.LoadoutView?.StepHeroView(this, e, i, drawnWorld, unit, hidden, ownHeroUnit, ownUnit, unitSpeed) ?? false;
                        break;
                }
                SyncBillyThundererMarkFx(e, unit, hidden);
                SyncRicardoVendettaMarkFx(e, unit, hidden);
                UpdateLiShuwenEKnockbackTrail(e, drawnWorld, unit, hidden, worldPaused);

                bool interrupted = unit.Casting == null && unit.LastExecuteTick < unit.LastCastTick && unit.LastAttackTick <= unit.LastCastTick;
                bool isDead = !unit.IsAlive || downedMaster;
                bool angraBossActing = !isDead && loadout == Loadouts.AngraGrail && AngraMainyuEventView.StepBossAnimation(e, drawnWorld, unit);
                bool vanishFading = !hidden && !isDead && VanishStepModifier.Of(unit) is VanishStepModifier vsm && !vsm.Hidden;
                bool specialActing = masterActing || heroActing || strashilkaActing || angraBossActing || vanishFading;
                bool clipActing = ResolveClipActing(e, unit, isDead, specialActing, interrupted, worldPaused);
                bool acting = (!isDead && specialActing) || clipActing;
                bool hasBoundModelFx = e.ParticleModel != null && VfxPlayer.HasBoundModelEffect(e.ParticleModel);
                bool hasBoneFx = HasActiveBoneEffects(e, i);
                bool stopHiddenIdle = hidden && !hasBoundModelFx && !hasBoneFx;
                if (isDead)
                {
                    if (e.DeathElapsed < 0f) ClearActionClip(e);
                    SyncDeathAnimation(e.Animation, e.Bodygroups, e.Fades, ref e.Clip, ref e.DeathElapsed,
                        dead: true, stopPlayback: parkedMaster || despawnedCompanion || stopHiddenIdle || unit.Kind == UnitKind.Ward || (unit.Kind == UnitKind.Objective && !grailDying),
                        wasResync, worldPaused, frameDt, drawnWorld.GlobalTimeScale);
                    if (!worldPaused) ApplyAnimationChannelScale(e, unit, false);
                    if (unit.Kind == UnitKind.Hero && !unit.CorpseDevoured
                        && DarkSakuraDevourView.TryGetPulledCorpseTransform(drawnWorld, unit.Id, out var pullPos, out var pullScale, out var pullSpinYaw))
                    {
                        e.Transform.position = pullPos;
                        e.Transform.localScale = Vector3.one * pullScale;
                        e.Transform.rotation = Quaternion.Euler(0f, pullSpinYaw, 0f);
                    }
                }
                else
                {
                    StepLivingAnimation(e, drawnWorld, unit, unitSpeed, acting, vanishFading,
                        parkedMaster, despawnedCompanion, stopHiddenIdle, worldPaused);
                    if (unit.Kind == UnitKind.Hero && AngraGrailAbsorbModifier.Of(unit) is AngraGrailAbsorbModifier absorb)
                    {
                        float absorbProg = absorb.Progress;
                        float shrink = absorbProg > 0.68f
                            ? Mathf.Lerp(1f, 0.16f, Mathf.Clamp01((absorbProg - 0.68f) / 0.32f))
                            : 1f;
                        e.Transform.localScale = Vector3.one * shrink;
                        e.Transform.rotation = Quaternion.Euler(0f, absorbProg * 420f, 0f);
                    }
                }

                if (ownHeroUnit && e.LoadoutView?.LocksOwnCameraOnHero == true)
                {
                    OwnLocksCameraOnHero = true;
                    Own = e.Transform;
                }
                else if (localOwned && unit.PossessedByHeroId == client.OwnUnitId && !isDead && !OwnLocksCameraOnHero)
                    Own = e.Transform;
                else if (localOwned && unit.IsCorruptedHero && !isDead && playerInput != null && playerInput.ControllingCompanion && !OwnLocksCameraOnHero)
                    Own = e.Transform;
                else if (localOwned && unit.Kind == UnitKind.Master && playerInput != null && playerInput.ControllingMaster
                    && unit.MasterState == MasterState.Active && unit.MasterIsLenCat && !OwnLocksCameraOnHero)
                    Own = e.Transform;
                else if (ownHeroUnit && Own == null)
                    Own = e.Transform;
                if (ownHeroUnit && e.LoadoutView?.HidesOwnAllHud == true)
                    OwnHidesAllHud = true;

                bool heraclesHidden = unit.Loadout == Loadouts.HeraclesSummon
                    && HeraclesCharge.Of(drawnWorld.GetUnit(unit.OwnerUnitId))?.Stage == HeraclesStage.Appear;
                bool kiritsuguDashHidden = !isDead && unit.Loadout == Loadouts.Kiritsugu
                    && e.LoadoutView is MasterLoadoutView kmv && kmv.KiritsuguHideRemaining > 0f;
                bool fullZenitsuDash = !isDead && ZenitsuChargedDash.IsFullDash(unit)
                    && e.LoadoutView is ZenitsuLoadoutView zkv && zkv.ZenitsuEffect != null;
                bool firstPersonOwnHidden = unit.Id == FirstPersonHiddenUnitId;
                bool raisedDeadBodyHidden = isDead && unit.Kind == UnitKind.Hero
                    && drawnWorld.GetControlledCompanion(unit) is Unit raisedBody && raisedBody.IsAlive && raisedBody.IsCorruptedHero
                    && raisedBody.CompanionControllerHeroId == unit.Id;
                bool devouredCorpseHidden = isDead && unit.Kind == UnitKind.Hero && unit.CorpseDevoured;
                bool crestWormHidden = !isDead && unit.Kind == UnitKind.Hero && DarkSakuraCrestWormModifier.Of(unit) != null;
                bool meshHidden = hidden || firstPersonOwnHidden || heraclesHidden || kiritsuguDashHidden || raisedDeadBodyHidden || devouredCorpseHidden || crestWormHidden || IsUnitBisected(unit.Id) || IsUnitZipperShattered(unit.Id)
                    || fullZenitsuDash
                    || (!isDead && unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] is ZenitsuF)
                    || (!isDead && e.HiddenInSky)
                    || (!isDead && e.LoadoutView?.HidesUnitMesh == true)
                    || (!isDead && IsCinematicMeshHidden(unit.Id))
                    || (!isDead && loadout == Loadouts.Zenitsu && ZenitsuE.Of(unit)?.Falling == true);
                bool showDouble = doubles != null && !isDead && !meshHidden && unit.Kind != UnitKind.Ward && unit.Kind != UnitKind.Objective;
                if (disguise)
                {
                    if (!meshHidden && !isDead && !hideCamoChrome)
                    {
                        ShowPerceptionCircle(pos, circles.Seed, unit.Id);
                        if (showDouble)
                            ShowPerceptionCircle(pos + CharacterDouble.Displacement(pos, doubles.Seed, unit.Id, drawnWorld.Nav, drawnSimPos), circles.Seed, unit.Id);
                    }
                    HideCinematicChromeFor(unit.Id);
                    meshHidden = true;
                }
                if (meshHidden != e.MeshHidden)
                {
                    e.MeshHidden = meshHidden;
                    if (e.Bodygroups != null) e.Bodygroups.SetMeshHidden(meshHidden, e.Renderers);
                    else foreach (var r in e.Renderers) if (r != null) r.enabled = !meshHidden;
                }
                if (loadout == Loadouts.Vespa) SyncVespaHandHarpoon(e, unit);
                else if (loadout == Loadouts.LiShuwen) SyncLiShuwenGlassesRenderers(e, unit);
                else if (loadout == Loadouts.Hei) SyncHeiHandDagger(e, unit);
                var squashForRing = loadout == Loadouts.Squash ? SquashAbility.Of(unit) : null;
                bool isGroundedSquash = squashForRing != null
                    && (squashForRing.Stage == SquashStage.Armed || squashForRing.Stage == SquashStage.Looking
                        || squashForRing.Stage == SquashStage.PreLaunch
                        || (squashForRing.IsBigBob && squashForRing.Stage == SquashStage.Slammed));
                bool canShowRing = !hidden && !disguise && !firstPersonOwnHidden && !e.HiddenInSky && !meshHidden && unit.IsAlive
                    && (unit.Kind != UnitKind.Summon || isGroundedSquash) && !downedMaster && !hideCamoChrome
                    && loadout != Loadouts.KnifeTrap;
                bool steadyRing = canShowRing && (GameSettings.Current.SelectionRings || isGroundedSquash);
                bool flashingRing = canShowRing && flashAlpha > 0.01f;
                e.Ring.enabled = steadyRing || flashingRing;
                if (e.ContactShadow != null)
                {
                    bool showShadow = !hidden && !disguise && !firstPersonOwnHidden && !e.HiddenInSky && !meshHidden
                        && unit.IsAlive && !downedMaster && !hideCamoChrome && !e.RenderedStealth && !e.RenderedChameleon
                        && unit.Kind != UnitKind.Ward
                        && loadout != Loadouts.HitogamiRat
                        && loadout != Loadouts.KnifeTrap;
                    e.ContactShadow.enabled = showShadow;
                    if (showShadow)
                        UpdateContactShadow(e, unit);
                }
                bool nonSpatialComboMusic = e.ComboMusic == null || e.ComboMusic.spatialBlend < 0.5f;
                if (e.LoadoutView?.SuppressesDeathRecap == true) SuppressesDeathRecap = true;
                bool unitComboMusic = (e.ComboMusic != null && e.ComboMusic.isPlaying && nonSpatialComboMusic)
                    || (e.LoadoutView?.IsComboMusicActive == true && nonSpatialComboMusic)
                    || e.LoadoutView?.SuppressesMatchMusic == true;
                if (unitComboMusic)
                {
                    ownComboMusicPlaying = true;
                    if (e.LoadoutView?.IsPassiveHeroMusic != true)
                        nextNonPassiveComboMusicActive = true;
                }
                if (e.Ring.enabled)
                {
                    HudChrome.ResolveTeamRelation(unit, ownUnit, out bool ringAlly, out bool ringTeamColor);
                    var ringColor = unit.Kind == UnitKind.Ward
                        ? (unit.Loadout == Loadouts.WardSentry ? new Color(0.28f, 0.78f, 1f, 0.90f) : new Color(0.96f, 0.80f, 0.28f, 0.90f))
                        : unit.IsCorruptedHero
                            ? (ringAlly || localOwned ? new Color(0.92f, 0.12f, 0.32f, 0.96f) : new Color(1.00f, 0.18f, 0.14f, 0.96f))
                        : localOwned ? OwnColor
                        : IsLocallyDisguisedAsHostile(ownUnit, unit) ? EnemyColor
                        : ringTeamColor ? (unit.Team == 0 ? AllyColor : EnemyColor)
                        : ringAlly ? (ownUnit == null ? OwnColor : AllyColor)
                        : EnemyColor;
                    if (playerInput != null && (playerInput.InspectedUnitId == unit.Id
                        || (playerInput.ControllingCompanion && unit.IsCorruptedHero && localOwned)))
                        ringColor = Color.Lerp(ringColor, Color.white, 0.40f);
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
                bool visualHidden = hidden || e.MeshHidden;
                if (loadout == Loadouts.Ikki)
                {
                    ShowPassive(e, unit, false, visualHidden);
                    ShowIkkiCombatBoost(e, i, unit, visualHidden);
                    ShowIkkiSwordRibbon(e, drawnWorld, unit, visualHidden);
                }
                else if (loadout == Loadouts.Vespa)
                {
                    ShowVespaAfterimages(e, i, unit, visualHidden);
                }
                UpdateTeterivBeerFx(e, unit, hidden || e.HiddenByCamo, wasWorldPaused);
                CollectUnitStatusFx(e, unit, ownUnit, hidden, downedMaster, worldPaused);
                if (doubles == null || disguise || isDead)
                    CharacterDouble.Release(ref e.Double);
                else if (showDouble)
                {
                    e.Double ??= new CharacterDouble(e);
                    e.Double.Show(CharacterDouble.Displacement(pos, doubles.Seed, unit.Id, drawnWorld.Nav, drawnSimPos));
                }
                else e.Double?.Hide();
            }
            bool inMatchWorld = net.CurrentLobbyPhase == LobbyPhase.InMatch && !podiumActive;
            AngraMainyuEventView.QueueIntroCameraIfActive(world, this, inMatchWorld);
            CommitSideCamera();
            SyncIllusionCameraFocus(world, ownUnit, ownEntry);
            bool ownVoidTrial = ownUnit != null && world != null && world.IsInVoidTrial(ownUnit);
            bool ownVoidInMansion = ownVoidTrial
                && ((world.Nav != null && world.Nav.IsLoaded && world.Nav.ZoneId(ownUnit.Position.X, ownUnit.Position.Y) == MapNavGrid.ZoneMansion)
                    || MapNavGrid.IsInsideMansionBounds(ownUnit.Position.X, ownUnit.Position.Y, 64f));
            bool ownMansionFlashback = !ownVoidTrial && IllusionCameraFocus.MansionFlashbackActive;
            bool mansionEventNocturnal = inMatchWorld && world != null && world.Rounds.TohnoMansionEvent.Active && !ownVoidTrial;
            VoidBlackBackdropActive = ownVoidTrial;
            VoidMansionModeActive = ownVoidInMansion || ownMansionFlashback;
            bool sideHasZoneBackdrop = ActiveSideCamera.Active && !string.IsNullOrEmpty(ActiveSideCamera.BackdropZone);
            bool blackBackdrop = (ActiveSideCamera.Active && ActiveSideCamera.BlackBackdrop) || ownVoidTrial;
            bool hideMapBackdrop = (ActiveSideCamera.Active && ActiveSideCamera.BlackBackdrop && !sideHasZoneBackdrop)
                || (ownVoidTrial && !ownVoidInMansion);
            MapWorld.Current?.SetBackdropHidden(hideMapBackdrop);
            MapWorld.Current?.SetMansionVoidMode(ownVoidInMansion || ownMansionFlashback || mansionEventNocturnal || (sideHasZoneBackdrop && ActiveSideCamera.NocturnalBackdrop));
            bool arenaForMadness = !ownVoidTrial && !ownMansionFlashback
                && MapWorld.Current != null && string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, System.StringComparison.Ordinal);
            float angraDereal = arenaForMadness ? AngraMainyuEventView.EclipseDereal01 : 0f;
            float angraEclipse = arenaForMadness ? AngraMainyuEventView.EclipseSky01 : 0f;
            MapSky.Current?.SetLocalMadnessAtmosphere(
                Mathf.Max(arenaForMadness ? IllusionCameraFocus.WorldDerealization01 : 0f, angraDereal),
                Mathf.Max(arenaForMadness ? IllusionCameraFocus.BloodEclipse01 : 0f, angraEclipse),
                ownEntry != null && ownEntry.Transform != null ? ownEntry.Transform.position : Vector3.zero,
                glassesOff01: arenaForMadness && IllusionCameraFocus.GlassesOffActive ? 1f : 0f,
                worldLinesPulse01: arenaForMadness ? ambientWorldLinesPulse : 0f,
                blackout01: arenaForMadness ? IllusionCameraFocus.StreetBlackout01 : 0f,
                blackoutLampWorldPos: arenaForMadness ? IllusionCameraFocus.StreetBlackoutLampWorldPos : Vector3.zero,
                blackoutLampRadiusMeters: arenaForMadness ? IllusionCameraFocus.StreetBlackoutSafeRadiusMeters : 0f,
                snapDereal: arenaForMadness && IllusionCameraFocus.SnapAtmosphere);
            mapPropViews.SetBackdropHidden(blackBackdrop);
            if (ownVoidInMansion && !ActiveFirstPersonCamera.Active)
                RequestHeroStencilMask();
            if (blackBackdrop)
            {
                HideAllSquashKatakana();
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].Ring != null && entries[i].Ring.enabled)
                        entries[i].Ring.enabled = false;
            }
            StepIkkiAfterimages(worldPaused);
            StepPendingIkkiFFHits();
            StepRendSpaceWorldFx(worldPaused);
            StepLeiHengWorldFx(worldPaused);
            StepBillyWorldFx(worldPaused);
            StepTimedGroundDecals(worldPaused);
            DrawAllProjectiles(world, interpT, world, interpT, client.OwnUnitId, worldPaused);
            StepHeiWorldFx(worldPaused);
            StepSquashKatakana(worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale);
            CommitRendSpaceScreenFx();
            CommitBillyNoirAimFrame(world, ownUnit, worldPaused);
            SyncHoverOutline();
            CommitStatusFxFrame();
            FogOfWarView.Update(world, ownUnit, this, inMatchWorld);
            bool mansionAcoustic = !blackBackdrop && inMatchWorld && world != null
                && world.Rounds.TohnoMansionEvent.Active && ownUnit != null && ownUnit.IsAlive && !ownVoidTrial;
            ViewClock.MansionFoWAcousticActive = mansionAcoustic;
            ViewClock.MansionFoWOwnTeam = mansionAcoustic ? ownUnit.Team : -1;
            if (blackBackdrop)
            {
                EnemyVisionConeView.HideAll();
                BaseZoneView.HideAll();
                DuelZoneView.HideAll();
                TriadCursorView.HideAll();
                DuelIntroTheaterView.CleanupAll();
                RinBoundedFieldView.HideAll();
                DarkSakuraShadowGiantView.HideAll();
                DarkSakuraCorruptionView.HideAll();
                DarkSakuraDevourView.HideAll();
                DarkSakuraWormView.HideAll();
                LenSnowArenaView.HideAll();
                RyougiBoundaryArenaView.HideAll();
                TohnoMansionEventView.HideAll();
                TohnoMansionIllusionView.HideAll();
                if (ownVoidInMansion)
                    TohnoMansionDoorController.StepActive(world, ownUnit, frameDt, ownOnly: true);
            }
            else
            {
                BaseZoneView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                DuelZoneView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                TriadCursorView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                RinBoundedFieldView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                DarkSakuraShadowGiantView.Update(world, ownUnit, this, shadowGiantModel, inMatchWorld, frameDt);
                DarkSakuraCorruptionView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                DarkSakuraDevourView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                DarkSakuraWormView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                LenSnowArenaView.Update(world, ownUnit, inMatchWorld, frameDt);
                TohnoMansionEventView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                TohnoMansionIllusionView.Update(world, ownUnit, this, inMatchWorld, frameDt);
                TohnoMansionDoorController.StepActive(world, ownUnit, frameDt);
            }
            AngraMainyuEventView.Update(
                world, ownUnit, this, darkSakuraModel, angraGrailModel,
                inMatchWorld, frameDt, ownComboMusicPlaying, suppressWorldVisuals: blackBackdrop);
            DuelIntroTheaterView.Update(world, inMatchWorld, frameDt, ownComboMusicPlaying);
            ApplyEnvironmentAudioMuffle();
            otherNonPassiveComboMusicActive = nextNonPassiveComboMusicActive;
            GameAudioManager.SuppressMatchMusic = ownComboMusicPlaying
                || DuelIntroTheaterView.IsEventMusicActive
                || TohnoMansionEventView.IsEventMusicActive
                || AngraMainyuEventView.IsEventMusicActive;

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

        void SyncIllusionCameraFocus(Simulation world, Unit ownUnit, Entry ownEntry)
        {
            if (world == null || ownUnit == null || !ownUnit.IsAlive)
            {
                IllusionCameraFocus = default;
                return;
            }
            if (world.TryGetLocalIllusionState(ownUnit, out var st)
                && (st.Active || st.SchizoRouteAmbient || st.SnapAtmosphere || Mathf.Abs(st.CameraOrbitYawDegrees) > 1f))
            {
                if (!st.Active)
                {
                    IllusionCameraFocus = new IllusionCameraFocusState
                    {
                        CameraOrbitYawDegrees = st.CameraOrbitYawDegrees,
                        WorldDerealization01 = st.WorldDerealization01,
                        GlassesOffActive = st.GlassesOffActive,
                        HasAmbientMinimapGhost = ambientMinimapGhostActive,
                        AmbientMinimapGhostPos = ambientMinimapGhostPos,
                        SnapAtmosphere = st.SnapAtmosphere,
                    };
                    return;
                }
                Vector3 mansionWorld = default;
                float mansionGroundY = 0f;
                var mansionSim = st.MansionVisualPos;
                if (st.MansionFlashbackActive)
                {
                    var baseW = WorldScale.ToWorldFlat(st.MansionVisualPos);
                    float smoothDx = 0f, smoothDz = 0f, jumpLift = 0f;
                    if (ownEntry != null && ownEntry.Transform != null)
                    {
                        var rawW = WorldScale.ToWorldFlat(ownUnit.Position);
                        var drawnPos = ownEntry.Transform.position;
                        float dx = drawnPos.x - rawW.x;
                        float dz = drawnPos.z - rawW.z;
                        if (dx * dx + dz * dz < 4f)
                        {
                            smoothDx = dx;
                            smoothDz = dz;
                        }
                        jumpLift = Mathf.Max(0f, drawnPos.y - WorldScale.GroundY(drawnPos.x, drawnPos.z));
                    }
                    float s = WorldScale.MetersPerUnit;
                    float minX = (MapNavGrid.MansionCenter.X - (MapNavGrid.MansionHalfWidth - 180f)) * s;
                    float maxX = (MapNavGrid.MansionCenter.X + (MapNavGrid.MansionHalfWidth - 180f)) * s;
                    float minZ = (MapNavGrid.MansionCenter.Y - (MapNavGrid.MansionHalfDepth - 180f)) * s;
                    float maxZ = (MapNavGrid.MansionCenter.Y + (MapNavGrid.MansionHalfDepth - 180f)) * s;
                    float wx = Mathf.Clamp(baseW.x + smoothDx, minX, maxX);
                    float wz = Mathf.Clamp(baseW.z + smoothDz, minZ, maxZ);
                    mansionSim = new System.Numerics.Vector2(wx / s, wz / s);
                    mansionGroundY = MapNavGrid.SampleMansionHeight(mansionSim.X, mansionSim.Y) * s;
                    mansionWorld = new Vector3(wx, mansionGroundY + jumpLift, wz);
                }
                IllusionCameraFocus = new IllusionCameraFocusState
                {
                    Active = st.CameraFocusActive,
                    Position = st.CameraFocusActive ? WorldScale.ToWorld(st.CameraFocusPos) : Vector3.zero,
                    ZoomScale = st.CameraFocusZoom > 0.2f ? st.CameraFocusZoom : 1f,
                    Weight = st.CameraFocusWeight,
                    HeartbeatIntensity = st.HeartbeatIntensity01,
                    CameraOrbitYawDegrees = st.CameraOrbitYawDegrees,
                    SilhouetteBlend01 = st.SilhouetteBlend01,
                    PullActive = st.CameraPullActive,
                    PullTargetPos = st.CameraPullActive ? WorldScale.ToWorld(st.CameraPullTargetPos) : Vector3.zero,
                    PullStrength01 = st.CameraPullStrength01,
                    SilhouetteSafeDist = st.SilhouetteSafeDist,
                    MansionFlashbackActive = st.MansionFlashbackActive,
                    MansionWorldPos = mansionWorld,
                    MansionGroundY = mansionGroundY,
                    MansionSimPos = mansionSim,
                    HideMinimap = st.HideMinimap,
                    WorldDerealization01 = st.WorldDerealization01,
                    GlassesOffActive = st.GlassesOffActive,
                    BloodEclipseActive = st.BloodEclipseActive,
                    BloodEclipse01 = st.BloodEclipse01,
                    AnemiaIntensity01 = st.AnemiaIntensity01,
                    StreetBlackout01 = st.StreetBlackout01,
                    StreetBlackoutLampWorldPos = st.StreetBlackout01 > 0.005f ? WorldScale.ToWorld(st.StreetBlackoutLampPos) : Vector3.zero,
                    StreetBlackoutSafeRadiusMeters = st.StreetBlackoutSafeRadius * WorldScale.MetersPerUnit,
                    HasAmbientMinimapGhost = ambientMinimapGhostActive && !st.HideMinimap,
                    AmbientMinimapGhostPos = ambientMinimapGhostPos,
                    SnapAtmosphere = st.SnapAtmosphere,
                    AllAlliesHostile = st.AllAlliesHostile,
                    HostileAllySilhouetteFlicker01 = st.HostileAllySilhouetteFlicker01,
                };
                return;
            }
            IllusionCameraFocus = default;
        }
    }
}
