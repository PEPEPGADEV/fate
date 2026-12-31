using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    // Right mouse (hold) = move; slot binds cast at the ground cursor; attack-move + left click = attack-move.
    [DefaultExecutionOrder(0)]
    public sealed partial class PlayerInput : MonoBehaviour
    {
        [SerializeField] GameNet net;
        [SerializeField] Camera cam;
        GameHud hud;
        UnitViews views;
        FollowCamera followCam;
        int aimingW = -1;
        int lastOwnId = -1;
        string lastOwnLoadout;
        int lastRoundNumber = -1;
        int lastFreshMatchSeq = -1;
        DuelPhase lastDuelPhase = DuelPhase.Inactive;
        bool lastOwnDuelIntruding;
        float comboAngle;
        int armedSlot = -1;
        int armedItemSlot = -1;
        int releaseAimSlot = -1;
        int releaseAimKeySlot = -1;
        bool releaseAimForMaster;
        int releaseAimItemSlot = -1;
        int releaseAimItemKeySlot = -1;
        int holdChargeSlot = -1;
        int holdChargeKeySlot = -1;
        int holdChargeAbilityIndex = -1;
        bool holdChargeForMaster;
        bool attackArmed;
        bool attackReleaseArmed;
        bool suppressRmbMoveUntilRelease;
        readonly PlayerControlSelector selector = new PlayerControlSelector();
        bool controllingMaster { get => selector.ControllingMaster; set => selector.ControllingMaster = value; }
        bool controllingCompanion { get => selector.ControllingCompanion; set => selector.ControllingCompanion = value; }
        int inspectedUnitId { get => selector.InspectedUnitId; set => selector.InspectedUnitId = value; }
        float nextHeldMovePulseTime;
        float nextHeldMoveSendTime;
        System.Numerics.Vector2 lastHeldMovePoint;
        float remoteCastGraceUntil;
        bool remoteCastGraceSteerable;
        bool remoteCastGraceForMaster;
        int remoteCastGraceCastSeq;
        bool remoteCastGraceHadCast;
        int lastInputSampleFrame = -1;
        int lastSilhouetteCamState = -1;

        const float HeldMovePulseInterval = 0.18f;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        public int ArmedSlot => armedSlot >= 0 ? armedSlot : (releaseAimSlot >= 0 && releaseAimForMaster == IsCommandingMaster ? releaseAimSlot : -1);
        public int ArmedItemSlot => armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;
        public bool IsAttackArmed => attackArmed || attackReleaseArmed;
        public bool ControllingMaster => selector.ControllingMaster;
        public bool ControllingCompanion => selector.ControllingCompanion;
        public int InspectedUnitId => selector.InspectedUnitId;
        public bool CanCommandInspected { get => selector.CanCommandInspected; private set => selector.SetTriadState(value, selector.CommandHeroId, selector.IsCommandingMaster); }
        public int CommandHeroId { get => selector.CommandHeroId; private set => selector.SetTriadState(selector.CanCommandInspected, value, selector.IsCommandingMaster); }
        public bool IsCommandingMaster { get => selector.IsCommandingMaster; private set => selector.SetTriadState(selector.CanCommandInspected, selector.CommandHeroId, value); }
        public bool IsCommandingCompanion => selector.IsCommandingCompanion;
        public int HoveredSlot { get; internal set; } = -1;
        public int HoveredItemSlot { get; internal set; } = -1;
        internal bool DraggingShareableItem { get; set; }
        public bool ConsumedWheelThisFrame { get; private set; }
        internal bool HasGroundCursor { get; private set; }
        internal System.Numerics.Vector2 GroundCursor { get; private set; }

        void ClearReadOnlyInspect()
        {
            if (inspectedUnitId < 0 || CanCommandInspected) return;
            inspectedUnitId = -1;
            SyncCommandSelectionState();
        }

        float RemoteInputLeadSeconds()
        {
            if (net == null || net.Client == null || net.Client.IsLocalHost) return 0f;
            double delayMs = views != null ? views.RemoteDelayMs : 0.0;
            return Mathf.Clamp((float)(net.PingMs + delayMs) * 0.001f + 0.05f, 0.06f, 0.35f);
        }

        float RemoteAbilityBufferLeadSeconds(Unit caster)
        {
            float lead = RemoteInputLeadSeconds();
            if (lead <= 0f) return 0f;
            bool busy = caster != null && (caster.Casting != null || caster.Dash != null || caster.LockRemaining > 0f);
            return busy ? lead + 0.18f : lead;
        }

        bool IsHardStunned(Unit u)
        {
            if (u == null || !u.IsStunned) return false;
            float lead = RemoteInputLeadSeconds();
            return lead <= 0f || MaxStunRemainingSeconds(u) > lead;
        }

        bool IsHardSilenced(Unit u)
        {
            if (u == null || !u.IsSilenced) return false;
            float lead = RemoteInputLeadSeconds();
            return lead <= 0f || MaxSilenceRemainingSeconds(u) > lead;
        }

        void ClearHoldChargeState()
        {
            holdChargeSlot = -1;
            holdChargeKeySlot = -1;
            holdChargeAbilityIndex = -1;
            holdChargeForMaster = false;
        }

        void ClearRemoteCastGrace()
        {
            remoteCastGraceUntil = 0f;
            remoteCastGraceSteerable = false;
            remoteCastGraceForMaster = false;
            remoteCastGraceCastSeq = 0;
            remoteCastGraceHadCast = false;
        }

        void RecordRemoteCastGrace(Order order, bool continuous)
        {
            if (order.Kind == OrderKind.Cast)
            {
                float lead = RemoteInputLeadSeconds();
                if (lead <= 0f) return;
                var world = net.Client.World;
                var commandHero = ResolveCommandHero(world);
                if (world == null || commandHero == null) return;
                var caster = order.ForMaster
                    ? world.GetMaster(commandHero) ?? commandHero
                    : (order.ForCompanion ? world.GetControlledCompanion(commandHero) ?? commandHero : commandHero);
                Ability active = caster != null && (uint)order.AbilityIndex < (uint)caster.Abilities.Count
                    ? world.ActiveForm(caster, order.AbilityIndex)
                    : null;
                if (caster == null || active == null || active.CastTimeFor(caster) <= 0f) return;
                remoteCastGraceUntil = Time.unscaledTime + lead;
                remoteCastGraceSteerable = active.CanSteerCast;
                remoteCastGraceForMaster = order.ForMaster;
                remoteCastGraceCastSeq = caster.CastSeq;
                remoteCastGraceHadCast = caster.Casting != null;
            }
            else if (order.Kind == OrderKind.Stop
                || order.Kind == OrderKind.ReleaseCast
                || (!continuous && (order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove)))
            {
                ClearRemoteCastGrace();
            }
        }

        void NotifyLocalRhythmPressIfMatched(Order order)
        {
            if (order.Kind != OrderKind.Cast || order.ForMaster || order.ForCompanion
                || hud == null || net == null || net.Client == null || net.Client.UsesLocalTimeline)
                return;
            var world = net.Client.World;
            if (world == null || world.IsSimulationPaused) return;
            var hero = ResolveCommandHero(world);
            if (hero == null || !hero.IsAlive) return;
            if (world.Rounds.Duel.IsTriadFighting && hero.Kind == UnitKind.Hero
                && world.Rounds.Duel.GetTriadRole(hero) == TriadRole.Head
                && world.GetUnit(world.Rounds.Duel.DuelistOf(hero.Team)) is Unit triadDuelist)
                hero = triadDuelist;
            if ((uint)order.AbilityIndex >= (uint)hero.Abilities.Count) return;
            float subTicks = net.Client.Remote.TicksPastWorld;
            if (RhythmScaleState.TryMatchPress(hero, hero.Abilities[order.AbilityIndex], subTicks,
                out var scaleState, out var matchedSlot, out bool inZone))
                hud.NotifyLocalRhythmPress(hero.Id, in scaleState, matchedSlot, inZone, RemoteInputLeadSeconds() + 0.08f);
        }

        public void QueueCommandOrder(Order order, bool continuous = false)
        {
            if (order.Kind != OrderKind.Aim)
                ClearReadOnlyInspect();
            if (IsCommandingCompanion && !order.ForMaster && order.Kind != OrderKind.UseItem && order.Kind != OrderKind.None)
                order = order.WithCompanion(true);
            RecordRemoteCastGrace(order, continuous);
            NotifyLocalRhythmPressIfMatched(order);
            if (GameSettings.Current.CancelActionOnlyWithStop)
                order = order.WithNoCancel();
            net?.QueueOrder(order, continuous, CanCommandInspected ? CommandHeroId : -1);
        }

        internal void WalkToDuelVoidMirror()
        {
            var world = net?.Client?.World;
            if (world == null || !world.Rounds.Enabled || !world.Rounds.Active || !world.Rounds.Duel.IsVoidMirrorActive) return;
            var own = net.Client.OwnUnit;
            var targetHero = CanCommandInspected && world.GetUnit(CommandHeroId) is Unit cmd && cmd.Kind == UnitKind.Hero ? cmd : own;
            if (targetHero == null || !targetHero.IsAlive || world.IsInVoidTrial(targetHero)) return;
            if (targetHero.Team != 0 && targetHero.Team != 1) return;
            if (!DuelState.IsInTeamLobby(targetHero.Team, targetHero.Position)) return;
            if (world.FindTeamVoidMansionHero(targetHero.Team, excludeUnitId: targetHero.Id) == null) return;

            if (DuelState.IsNearTeamVoidMirror(targetHero.Team, targetHero.Position))
            {
                hud?.OpenDuelVoidMirrorMapIfNear();
                return;
            }
            MoveHeroToDuelVoidMirror(targetHero);
        }

        void HandleDuelVoidMirrorClick(Simulation world, Unit targetHero)
        {
            if (world == null || targetHero == null) return;
            if (DuelState.IsNearTeamVoidMirror(targetHero.Team, targetHero.Position))
            {
                GameAudioManager.PlayUiClick();
                hud?.ToggleDuelVoidMirrorMap();
                return;
            }
            MoveHeroToDuelVoidMirror(targetHero);
        }

        void MoveHeroToDuelVoidMirror(Unit targetHero)
        {
            if (controllingMaster) SetControllingMaster(false);
            if (views != null && followCam != null && views.Drawn(targetHero.Id, out _) is Transform heroTr && heroTr != null)
                followCam.CenterOn(heroTr.position);
            var stand = MapNavGrid.DuelLobbyVoidMirrorStandCenter(targetHero.Team);
            QueueCommandOrder(Order.Move(stand));
        }

        void ClearAimAndHoverState(bool preserveReleaseAim = false)
        {
            ClearRemoteCastGrace();
            attackArmed = false;
            attackReleaseArmed = false;
            armedSlot = -1;
            armedItemSlot = -1;
            if (!preserveReleaseAim)
            {
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
            }
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            aimingW = -1;
            HoveredSlot = -1;
            HoveredItemSlot = -1;
            CancelVectorAim();
            if (hud != null)
            {
                hud.ClearDashRoute();
                hud.ClearElevatedRoute();
                hud.ClearBuildingHighlights();
                hud.ClearRangeCircle();
                hud.ClearCursorRing();
                hud.ClearPlacementLinkCircles();
            }
        }

        void SyncCommandSelectionState(Simulation world, Unit own, Unit master, out Unit commandHero, out Unit controlled)
        {
            Unit inspectedUnit = inspectedUnitId >= 0 && world != null ? world.GetUnit(inspectedUnitId) : null;
            bool canCommandForeign = net != null && net.CanCommandForeignUnits && inspectedUnit != null
                && (inspectedUnit.Kind == UnitKind.Hero || inspectedUnit.Kind == UnitKind.Master);
            if (TrySyncTriadCommandSelection(world, own, inspectedUnit, canCommandForeign, out commandHero, out controlled))
                return;

            selector.Sync(world, own, master, canCommandForeign, inspectedUnit, out commandHero, out controlled);
            if (net != null) net.SelectedTestUnitId = canCommandForeign ? CommandHeroId : -1;
        }

        void SyncCommandSelectionState()
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            var master = own != null && world != null ? world.GetMaster(own) : null;
            SyncCommandSelectionState(world, own, master, out _, out _);
        }

        void SetInspectedUnit(int unitId)
        {
            if (inspectedUnitId == unitId) return;
            inspectedUnitId = unitId;
            ClearAimAndHoverState();
            SyncCommandSelectionState();
        }

        public void InspectUnit(int unitId)
        {
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            var master = own != null && world != null ? world.GetMaster(own) : null;
            var companion = own != null && world != null ? world.GetControlledCompanion(own) : null;
            if (own != null && unitId == own.Id) SetControllingMaster(false);
            else if (master != null && unitId == master.Id) SetControllingMaster(true);
            else if (companion != null && unitId == companion.Id) SetControllingCompanion(true);
            else SetInspectedUnit(unitId);
            if (views != null && unitId >= 0)
            {
                var target = world?.GetUnit(unitId);
                views.FlashOrderRing(unitId, isEnemy: target != null && own != null && (own.IsSkillOpponent(target) || UnitViews.TryGetLocalHostileDisguise(own, target, out _)));
            }
        }

        internal void ClickTopBarUnit(int unitId)
        {
            InspectUnit(unitId);
            if (followCam == null) followCam = FindFirstObjectByType<FollowCamera>();
            if (followCam == null) return;
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            if (world == null || own == null || own.IsAlive) return;
            if (unitId == own.Id)
            {
                followCam.ClearSpectateUnit();
                return;
            }
            var target = world.GetUnit(unitId);
            if (target == null || target.Kind != UnitKind.Hero || !target.IsAlive
                || !world.AreAllies(target, own) || target.IsHiddenFromMap)
                return;
            if (world.HidesOutOfSightAllies(own) && !world.IsVisibleTo(target, own))
                return;
            var tr = views != null ? views.Drawn(target.Id, out _) : null;
            var pos = tr != null ? tr.position : WorldScale.ToWorld(target.Position);
            followCam.SpectateUnit(target.Id, pos);
        }

        public bool TryClearInspect()
        {
            if (inspectedUnitId < 0) return false;
            SetInspectedUnit(-1);
            return true;
        }

        public void OnControlledHeroSwitched()
        {
            selector.ResetAll();
            ClearAimAndHoverState();
            ResetFirstPersonMoveState();
            ResetTriadLegsMoveState();
            SyncCommandSelectionState();
            if (views != null && CommandHeroId >= 0)
                views.FlashOrderRing(CommandHeroId, isEnemy: false);
        }

        public void SetControllingMaster(bool value)
        {
            if (!selector.TrySetMaster(value, out bool clearedInspect, out bool clearedCompanion)) return;
            bool preserveRelease = !clearedInspect && !clearedCompanion && releaseAimSlot >= 0 && releaseAimForMaster != value;
            ClearAimAndHoverState(preserveReleaseAim: preserveRelease);
            SyncCommandSelectionState();
        }

        public void SetControllingCompanion(bool value)
        {
            if (!selector.TrySetCompanion(value)) return;
            ClearAimAndHoverState();
            SyncCommandSelectionState();
        }

        public void ToggleMasterControl()
        {
            var world = net != null ? net.Client?.World : null;
            if (selector.TryToggleControl(world, net?.Client?.OwnUnit, LocalTriadRole, out int newInspectId))
            {
                ClearAimAndHoverState();
                SyncCommandSelectionState();
            }
            else if (newInspectId >= 0)
            {
                SetInspectedUnit(newInspectId);
            }
        }

        void Awake()
        {
            if (net == null) net = FindFirstObjectByType<GameNet>();
            if (cam == null) cam = Camera.main;
            hud = FindFirstObjectByType<GameHud>();
            views = FindFirstObjectByType<UnitViews>();
            followCam = cam != null ? cam.GetComponent<FollowCamera>() : null;
            if (followCam == null) followCam = FindFirstObjectByType<FollowCamera>();
        }

        void OnEnable()
        {
            if (net != null) net.BeforeNetworkTick += OnBeforeNetworkTick;
        }

        void OnBeforeNetworkTick()
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Units);
            try
            {
                SampleCombatInput();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.Units, perfTok);
            }
        }

        void Update()
        {
            int perfTok = PerfSpikeTracker.BeginScope(PerfScope.Units);
            try
            {
                if (lastInputSampleFrame != Time.frameCount)
                    SampleCombatInput();
                RefreshHoverAndAimOverlays();
            }
            finally
            {
                PerfSpikeTracker.EndScope(PerfScope.Units, perfTok);
            }
        }

        void SampleCombatInput()
        {
            if (lastInputSampleFrame == Time.frameCount) return;
            lastInputSampleFrame = Time.frameCount;
            ConsumedWheelThisFrame = false;
            var settings = GameSettings.Current;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.isPressed || mouse.rightButton.wasPressedThisFrame)
                suppressRmbMoveUntilRelease = false;

            // Text entry in a dock setting takes precedence over ability keys.
            bool hudAlive = hud != null;
            var keyboard = hudAlive && hud.SuppressCombatInput ? null : Keyboard.current;
            var world = net != null ? net.Client?.World : null;
            var own = net != null ? net.Client?.OwnUnit : null;
            int ownId = own?.Id ?? -1;
            string ownLoadout = own?.Loadout;
            bool roundsEnabled = world != null && world.Rounds.Enabled;
            int curRoundNumber = roundsEnabled ? world.Rounds.RoundNumber : -1;
            int curFreshMatchSeq = roundsEnabled ? world.Rounds.FreshMatchSeq : -1;
            bool roundReset = roundsEnabled
                && ((lastRoundNumber >= 0 && curRoundNumber != lastRoundNumber)
                    || (lastFreshMatchSeq >= 0 && curFreshMatchSeq != lastFreshMatchSeq));
            lastRoundNumber = curRoundNumber;
            lastFreshMatchSeq = curFreshMatchSeq;

            if (ownId != lastOwnId || ownLoadout != lastOwnLoadout)
            {
                lastOwnId = ownId;
                lastOwnLoadout = ownLoadout;
                controllingMaster = false;
                inspectedUnitId = -1;
                ClearAimAndHoverState();
                ResetFirstPersonMoveState();
                ResetTriadLegsMoveState();
                ResetTriadHeadCameraState();
            }
            else if (roundReset)
            {
                controllingMaster = false;
                inspectedUnitId = -1;
                ClearAimAndHoverState();
                ResetFirstPersonMoveState();
                ResetTriadLegsMoveState();
                ResetTriadHeadCameraState();
            }

            var master = own != null && world != null ? world.GetMaster(own) : null;
            SyncDuelPhaseControlState(world, own, master, roundsEnabled);
            bool ownInVoidTrialNow = own != null && world != null && world.IsInVoidTrial(own);
            if (ownInVoidTrialNow && (controllingMaster || inspectedUnitId >= 0))
            {
                controllingMaster = false;
                inspectedUnitId = -1;
                ClearAimAndHoverState();
            }
            bool inTriadArenaNow = SyncTriadArenaMasterState(world, own, ref master);
            if (!inTriadArenaNow && controllingMaster && master != null && MasterCore.IsExecutionLocked(master))
                SetControllingMaster(false);
            bool deferSwitchToHero = false;
            if (own != null && !ownInVoidTrialNow && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput))
            {
                var selectHeroBind = settings.GetActionBind(ActionBinding.SelectHero);
                if (!(inTriadArenaNow && LocalTriadRole == TriadRole.Legs && IsTriadLegsMoveBind(selectHeroBind))
                    && settings.IsBindPressed(selectHeroBind, keyboard, mouse))
                {
                    if (selectHeroBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (inTriadArenaNow)
                        HandleTriadSelectHeroBind(world, own);
                    else if (controllingMaster && inspectedUnitId < 0 && master != null
                        && HasActiveMasterSlotPressedThisFrame(world, master, settings, keyboard, mouse))
                    {
                        deferSwitchToHero = true;
                    }
                    else
                    {
                        var deadHeroComp = !own.IsAlive && world != null ? world.GetControlledCompanion(own) : null;
                        if (deadHeroComp != null && deadHeroComp.IsAlive)
                        {
                            if (!controllingCompanion || inspectedUnitId >= 0)
                                SetControllingCompanion(true);
                            else if (views != null && followCam != null && views.Drawn(deadHeroComp.Id, out _) is Transform compTr && compTr != null)
                                followCam.CenterOn(compTr.position);
                            if (views != null) views.FlashOrderRing(deadHeroComp.Id, isEnemy: false);
                        }
                        else
                        {
                            if (controllingMaster || controllingCompanion || inspectedUnitId >= 0)
                                SetControllingMaster(false);
                            else if (views != null && followCam != null && views.Drawn(own.Id, out _) is Transform heroTr && heroTr != null)
                                followCam.CenterOn(heroTr.position);
                            if (views != null) views.FlashOrderRing(own.Id, isEnemy: false);
                        }
                    }
                }

                bool canSwitchToMaster = master != null && (!inTriadArenaNow || LocalTriadRole == TriadRole.Hands);
                if (canSwitchToMaster)
                {
                    var selectMasterBind = settings.GetActionBind(ActionBinding.SelectMaster);
                    if (settings.IsBindPressed(selectMasterBind, keyboard, mouse))
                    {
                        if (selectMasterBind.UsesWheel) ConsumedWheelThisFrame = true;
                        deferSwitchToHero = false;
                        if (inTriadArenaNow)
                            HandleTriadSelectMasterBind(world, own, master);
                        else if (!controllingMaster || controllingCompanion || inspectedUnitId >= 0)
                            SetControllingMaster(true);
                        else if (master.MasterState == MasterState.Active && views != null && followCam != null
                            && views.Drawn(master.Id, out _) is Transform masterTr && masterTr != null)
                            followCam.CenterOn(masterTr.position);
                        else if (world != null && world.Rounds.Duel.IsFighting && world.GetMasterTargetHero(master) is Unit duelTarget
                            && views != null && followCam != null
                            && views.Drawn(duelTarget.Id, out _) is Transform duelTr && duelTr != null)
                            followCam.CenterOn(duelTr.position);
                        if (views != null && master.MasterState != MasterState.Parked) views.FlashOrderRing(master.Id, isEnemy: false);
                    }
                }
                if ((canSwitchToMaster || (!inTriadArenaNow && CanCommandInspected)))
                {
                    var switchBind = settings.GetActionBind(ActionBinding.SwitchControl);
                    if (settings.IsBindPressed(switchBind, keyboard, mouse))
                    {
                        if (switchBind.UsesWheel) ConsumedWheelThisFrame = true;
                        if (!inTriadArenaNow && !CanCommandInspected && controllingMaster && inspectedUnitId < 0 && master != null
                            && HasActiveMasterSlotPressedThisFrame(world, master, settings, keyboard, mouse))
                        {
                            deferSwitchToHero = true;
                        }
                        else
                        {
                            ToggleMasterControl();
                        }
                    }
                }
            }
            if (controllingMaster && master == null) controllingMaster = false;
            ValidateInspectedUnit(world, own, master);

            SyncCommandSelectionState(world, own, master, out var commandHero, out var controlled);
            StreamTriadHeadCamera(world, hudAlive && (hud.LobbyBlocking || hud.IsStageCameraActive));
            bool forMaster = IsCommandingMaster;

            var masterAnchorHero = forMaster && controlled != null && world != null
                ? (world.GetMasterTargetHero(controlled) ?? commandHero)
                : commandHero;
            bool ownInVoidTrial = controlled != null && world != null && world.IsInVoidTrial(controlled);
            if (controlled == null || !controlled.IsAlive || StunBreaksAim(world, controlled)
                || (!ownInVoidTrial && world != null && (world.Rounds.Duel.IsPreFight || world.IsCombatFrozenByRoundEvent))
                || (forMaster && (masterAnchorHero == null || !masterAnchorHero.IsAlive || controlled.MasterState == MasterState.Downed)))
            {
                attackArmed = false;
                attackReleaseArmed = false;
                armedSlot = -1;
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
            }
            if (releaseAimSlot >= 0)
            {
                var relCaster = releaseAimForMaster
                    ? (world != null && commandHero != null ? world.GetMaster(commandHero) : master)
                    : (controlled != null && controlled.Kind != UnitKind.Master ? controlled : commandHero);
                var relAnchorHero = releaseAimForMaster && relCaster != null && world != null
                    ? (world.GetMasterTargetHero(relCaster) ?? commandHero)
                    : (relCaster ?? commandHero);
                if (relCaster == null || !relCaster.IsAlive || StunBreaksAim(world, relCaster)
                    || (world != null && (world.Rounds.Duel.IsPreFight || world.IsCombatFrozenByRoundEvent))
                    || (releaseAimForMaster && (relAnchorHero == null || !relAnchorHero.IsAlive || relCaster.MasterState == MasterState.Downed)))
                {
                    releaseAimSlot = -1;
                    releaseAimKeySlot = -1;
                    releaseAimForMaster = false;
                }
            }

            var skillDisorient = GetDisorientModifier(controlled);
            var itemDisorient = GetDisorientModifier(commandHero);
            var slots = Loadouts.Slots(controlled?.Loadout);
            ResolveTriadCursorScreenPos(world, mouse, hudAlive, out var mousePos, out bool triadScopeOverWorld);
            var point = default(System.Numerics.Vector2);
            bool overWorld = net != null && net.Client != null && mouse != null
                && (triadScopeOverWorld || hud == null || !hud.BlocksWorldInput(mousePos));
            bool cursorSampled = overWorld;
            bool worldInput = overWorld && TryGetCachedGroundCursor(mouse, mousePos, out point);
            HasGroundCursor = worldInput;
            if (worldInput) GroundCursor = point;

            bool combatActive = commandHero != null && controlled != null && world != null && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput);
            if (!combatActive)
            {
                TryCancelArmedOrder();
                if (hudAlive) hud.ClearDashRoute();
            }

            if (combatActive && PlayerInputTrials.TryFindActiveQteTrial(commandHero, out var qteTrial))
            {
                ClearAimAndHoverState();
                ClearHoldChargeState();
                ResetFirstPersonMoveState();
                ResetTriadLegsMoveState();
                if (Application.isFocused)
                {
                    var expectedKey = qteTrial.TryGetQteTrialState(commandHero, out var qteState)
                        ? qteState.ExpectedKey
                        : QteKey.None;
                    var qteKey = PlayerInputTrials.ReadPressedQteKey(settings, keyboard, mouse, expectedKey);
                    if (qteKey != QteKey.None)
                        QueueCommandOrder(Order.QteInput(qteKey));
                }
                return;
            }

            if (combatActive && !forMaster && StandoffDuelOverlay.TryFindActiveState(world, commandHero, out var standoffState)
                && (standoffState.Phase == StandoffDuelPhase.Waiting || standoffState.Phase == StandoffDuelPhase.Flash))
            {
                ClearAimAndHoverState();
                ClearHoldChargeState();
                ResetFirstPersonMoveState();
                if (Application.isFocused && standoffState.InputGraceRemaining <= 1e-4f)
                {
                    var standoffKey = PlayerInputTrials.ReadPressedStandoffKey(settings, keyboard, mouse, standoffState.IsCaster, standoffState.Phase == StandoffDuelPhase.Flash);
                    if (standoffKey != QteKey.None)
                        QueueCommandOrder(Order.QteInput(standoffKey));
                }
                return;
            }

            if (combatActive && Application.isFocused && PlayerInputTrials.TryFindActiveFieldQte(world, commandHero, out var fieldQteState))
            {
                if (fieldQteState.FieldQteBlocksSkillKeys)
                {
                    QteKey exp1 = !fieldQteState.FieldQteKey1Done ? fieldQteState.FieldQteExpectedKey : QteKey.None;
                    QteKey exp2 = !fieldQteState.FieldQteKey2Done ? fieldQteState.FieldQteExpectedKey2 : QteKey.None;
                    bool queuedAny = false;
                    if (exp1 != QteKey.None && PlayerInputTrials.IsFieldQteKeyPressed(settings, keyboard, mouse, exp1))
                    {
                        QueueCommandOrder(Order.QteInput(exp1));
                        queuedAny = true;
                    }
                    if (exp2 != QteKey.None && exp2 != exp1 && PlayerInputTrials.IsFieldQteKeyPressed(settings, keyboard, mouse, exp2))
                    {
                        QueueCommandOrder(Order.QteInput(exp2));
                        queuedAny = true;
                    }
                    if (queuedAny)
                        return;
                    var pressed = PlayerInputTrials.ReadPressedFieldQteKey(settings, keyboard, mouse, QteKey.None);
                    if (pressed != QteKey.None)
                    {
                        QueueCommandOrder(Order.QteInput(pressed));
                        return;
                    }
                }
                else if (fieldQteState.FieldQteProgress < 0.999f)
                {
                    QteKey exp1 = !fieldQteState.FieldQteKey1Done ? fieldQteState.FieldQteExpectedKey : QteKey.None;
                    QteKey exp2 = !fieldQteState.FieldQteKey2Done ? fieldQteState.FieldQteExpectedKey2 : QteKey.None;
                    bool queuedAny = false;
                    if (exp1 != QteKey.None && PlayerInputTrials.IsFieldQteKeyPressed(settings, keyboard, mouse, exp1))
                    {
                        QueueCommandOrder(Order.QteInput(exp1));
                        queuedAny = true;
                    }
                    if (exp2 != QteKey.None && exp2 != exp1 && PlayerInputTrials.IsFieldQteKeyPressed(settings, keyboard, mouse, exp2))
                    {
                        QueueCommandOrder(Order.QteInput(exp2));
                        queuedAny = true;
                    }
                    if (queuedAny)
                        return;
                }
            }

            if (combatActive && !forMaster && !CanCommandInspected && views != null && views.IllusionCameraFocus.PullActive && followCam != null)
            {
                var camSim = WorldScale.ToSim(followCam.FocusPosition);
                float minDistSq = float.PositiveInfinity;
                bool anyHero = false;
                for (int i = 0; i < world.Units.Count; i++)
                {
                    var u = world.Units[i];
                    if (u == null || !u.IsAlive || u == commandHero || u.Kind != UnitKind.Hero || u.IsHiddenFromMap) continue;
                    if (!world.AreAllies(u, commandHero) && !world.IsVisibleTo(u, commandHero)) continue;
                    float dSq = System.Numerics.Vector2.DistanceSquared(camSim, u.Position);
                    if (dSq < minDistSq) minDistSq = dSq;
                    anyHero = true;
                }
                if (!anyHero)
                    minDistSq = System.Numerics.Vector2.DistanceSquared(camSim, WorldScale.ToSim(views.IllusionCameraFocus.PullTargetPos));
                float safeDist = views.IllusionCameraFocus.SilhouetteSafeDist > 100f
                    ? views.IllusionCameraFocus.SilhouetteSafeDist
                    : 1350f;
                int desired = minDistSq >= safeDist * safeDist ? 1 : 0;
                if (desired != lastSilhouetteCamState)
                {
                    lastSilhouetteCamState = desired;
                    QueueCommandOrder(Order.QteInput(desired == 1 ? QteKey.CameraLookAway : QteKey.CameraLookAt));
                }
            }
            else
            {
                lastSilhouetteCamState = -1;
            }

            if (combatActive && !forMaster && !CanCommandInspected && Application.isFocused && mouse != null
                && PlayerInputTrials.TryFindLocalIllusionState(world, commandHero, out var cursorIllusion) && cursorIllusion.CursorPullActive)
            {
                mousePos = PlayerInputTrials.ApplyIllusionCursorPull(mouse, mousePos, cursorIllusion);
            }

            if (combatActive && !forMaster && !IsCommandingCompanion && PlayerInputTrials.TryFindFirstPersonAim(commandHero, out var fpAim))
            {
                ClearAimAndHoverState();
                ClearHoldChargeState();
                ResetFirstPersonMoveState();
                ResetTriadLegsMoveState();
                if (fpAim.IsFirstPersonAimReady(commandHero))
                {
                    Vector3 fwd = followCam != null && followCam.IsFirstPersonActive
                        ? followCam.FirstPersonForward
                        : new Vector3(commandHero.Facing.X, 0f, commandHero.Facing.Y);
                    var dir2 = new System.Numerics.Vector2(fwd.x, fwd.z);
                    if (dir2.LengthSquared() < 1e-5f) dir2 = MasterCore.SafeForward(commandHero);
                    else dir2 = System.Numerics.Vector2.Normalize(dir2);
                    var fpPoint = commandHero.Position + dir2 * 4000f;
                    float fpPitch = Mathf.Asin(Mathf.Clamp(fwd.y, -0.60f, 0.60f));
                    QueueCommandOrder(Order.Aim(fpPoint), continuous: true);

                    int fireSlot = fpAim.FirstPersonFireSlot;
                    bool fireKeyPressed = fireSlot >= 0 && fireSlot < GameSettings.SlotCount
                        && settings.GetSlotBind(fireSlot).WasPressedThisFrame(keyboard, mouse);
                    bool fpFirePressed = Simulation.HasFirstPersonMode(commandHero)
                        && settings.GetFirstPersonBind(FirstPersonBinding.Fire).WasPressedRaw(keyboard, mouse);
                    bool fireClickPressed = mouse != null && mouse.leftButton.wasPressedThisFrame && Application.isFocused;
                    if ((fireKeyPressed || fpFirePressed || fireClickPressed) && fireSlot >= 0 && fireSlot < slots.Count && slots[fireSlot] >= 0)
                    {
                        QueueCommandOrder(Order.CastLine(slots[fireSlot], fpPoint, fpPitch));
                        return;
                    }

                    var stopActionBind = settings.GetActionBind(ActionBinding.Stop);
                    bool stopPressed = (!Simulation.HasFirstPersonMode(commandHero) || !IsBoundInFirstPerson(settings, stopActionBind))
                        && stopActionBind.WasPressedThisFrame(keyboard, mouse);
                    bool rmbPressed = mouse != null && mouse.rightButton.wasPressedThisFrame;
                    bool comboRePress = slots.Count > 7 && slots[7] >= 0
                        && (settings.GetSlotBind(7).WasPressedThisFrame(keyboard, mouse)
                            || (Simulation.HasFirstPersonMode(commandHero)
                                && settings.GetFirstPersonBind(FirstPersonBinding.Combo).WasPressedRaw(keyboard, mouse)));
                    if (stopPressed || rmbPressed || comboRePress)
                        QueueCommandOrder(Order.Stop());
                }
                return;
            }

            if (combatActive && !CanCommandInspected && TryFindVoidTrial(commandHero, out var voidTrialState))
            {
                if (forMaster)
                    SetControllingMaster(false);
                HandleVoidFirstPersonInput(world, commandHero, slots, settings, keyboard, mouse, in voidTrialState);
                return;
            }

            if (combatActive && !CanCommandInspected && !IsCommandingCompanion && TryFindFirstPersonMode(commandHero, out _))
            {
                if (!forMaster)
                {
                    for (int s = 0; s < fpItemSlotMap.Length; s++)
                        fpItemSlotMap[s] = itemDisorient != null ? itemDisorient.ItemSlotForKey(s) : s;
                    HandleFirstPersonModeInput(world, commandHero, slots, settings, keyboard, mouse, fpItemSlotMap);
                    return;
                }
                if (settings.FirstPersonMaster && !world.IsBenchedInDuel(commandHero))
                {
                    for (int s = 0; s < fpSkillSlotMap.Length; s++)
                        fpSkillSlotMap[s] = skillDisorient != null ? skillDisorient.SkillSlotForKey(s) : s;
                    for (int s = 0; s < fpItemSlotMap.Length; s++)
                        fpItemSlotMap[s] = itemDisorient != null ? itemDisorient.ItemSlotForKey(s) : s;
                    HandleFirstPersonMasterInput(world, commandHero, controlled, slots, settings, keyboard, mouse, fpSkillSlotMap, fpItemSlotMap);
                    if (deferSwitchToHero)
                    {
                        SetControllingMaster(false);
                        if (views != null && own != null) views.FlashOrderRing(own.Id, isEnemy: false);
                    }
                    return;
                }
            }
            StopFirstPersonMovesOnExit(world, commandHero, combatActive);

            for (int s = 0; s < storySkillSlotMap.Length; s++)
            {
                int mapped = ResolveTriadHeadSkillSlotForKey(world, commandHero, forMaster, s);
                storySkillSlotMap[s] = skillDisorient != null ? skillDisorient.SkillSlotForKey(mapped) : mapped;
            }
            for (int s = 0; s < storyItemSlotMap.Length; s++)
                storyItemSlotMap[s] = itemDisorient != null ? itemDisorient.ItemSlotForKey(s) : s;
            if (HandleStoryDrawingMode(world, commandHero, controlled, slots, combatActive, forMaster, settings, keyboard, mouse, !overWorld, storySkillSlotMap, storyItemSlotMap))
                return;

            bool hasAimPoint = worldInput || (!cursorSampled && combatActive && TryGetCachedGroundCursor(mouse, mousePos, out point));
            if (TryHandleRemoveZoneBind(world, controlled, slots, combatActive, forMaster, settings, keyboard, mouse, worldInput, point, mousePos))
                return;
            if (TryHandleSpecialActionBind(world, controlled, combatActive, forMaster, settings, keyboard, mouse))
                return;
            var originUnit = forMaster
                ? (controlled != null && controlled.MasterState == MasterState.Active ? controlled : masterAnchorHero)
                : (controlled ?? masterAnchorHero);
            var castPoint = hasAimPoint ? point : (originUnit != null ? originUnit.Position + MasterCore.SafeForward(originUnit) * 200f : default);

            bool comboFlight = combatActive && !forMaster && !IsCommandingCompanion && ZenitsuCombo.Of(commandHero)?.InFlight == true;
            var w = combatActive && !forMaster && !comboFlight && controlled?.Loadout == Loadouts.Zenitsu
                && !(world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Head)
                ? world.ActiveForm(controlled, slots[1]) as ZenitsuW : null;
            int wKeySlot = ResolveTriadHeadSkillKeyForSlot(world, commandHero, forMaster, skillDisorient != null ? skillDisorient.SkillKeyForSlot(1) : 1);
            bool releaseW = !combatActive || comboFlight || forMaster
                ? false
                : UpdateWAim(world, controlled, w, settings, keyboard, mouse, hasAimPoint, castPoint, wKeySlot);

            if (comboFlight)
            {
                aimingW = -1;
                if (armedSlot != 0) armedSlot = -1;
                if (releaseAimSlot >= 0 && !releaseAimForMaster && releaseAimSlot != 0)
                {
                    releaseAimSlot = -1;
                    releaseAimKeySlot = -1;
                    releaseAimForMaster = false;
                }
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                attackArmed = false;
                attackReleaseArmed = false;
                if (worldInput)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll != 0f) comboAngle = (comboAngle + Mathf.Sign(scroll) * 5f * Mathf.Deg2Rad) % (2f * Mathf.PI);
                    if (ZenitsuCombo.CalculateRouteForArena(world, commandHero.Position, point, comboAngle, out var from, out var to))
                    {
                        System.Span<System.Numerics.Vector2> route = stackalloc System.Numerics.Vector2[1];
                        route[0] = to;
                        if (hudAlive) hud.ShowDashRoute(from, route);
                    }
                    else if (hudAlive) hud.ClearDashRoute();
                }
                else if (hudAlive) hud.ClearDashRoute();
            }
            else if (forMaster)
            {
                if (hudAlive) hud.ClearDashRoute();
            }

            if (combatActive)
            {
                bool triadArena = world.Rounds.Duel.IsTriadArena;
                var triadRole = LocalTriadRole;
                bool triadLegsKeyboardMove = triadArena && !forMaster && triadRole == TriadRole.Legs;
                if (triadArena && triadRole == TriadRole.Hands && worldInput)
                    StreamTriadHandsCursor(world, commandHero, point, mousePos, forMaster);

                var stopBind = settings.GetActionBind(ActionBinding.Stop);
                if (!(triadLegsKeyboardMove && IsTriadLegsMoveBind(stopBind))
                    && settings.IsBindPressed(stopBind, keyboard, mouse))
                {
                    if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                    TryCancelArmedOrder();
                    ClearHoldChargeState();
                    aimingW = -1;
                    if (hudAlive && !comboFlight) hud.ClearDashRoute();
                    releaseW = false;
                    if (mouse != null && mouse.rightButton.isPressed)
                        suppressRmbMoveUntilRelease = true;
                    if (IsTriadStopAllowed(world, forMaster))
                        QueueCommandOrder(Order.Stop().WithMaster(forMaster));
                }

                bool triadAllowsAttackMove = IsTriadAttackMoveAllowed(world, controlled, forMaster);

                if (attackReleaseArmed)
                {
                    var heldAtk = settings.GetActionBind(ActionBinding.AttackMove);
                    if (triadLegsKeyboardMove && IsTriadLegsMoveBind(heldAtk))
                    {
                        attackReleaseArmed = false;
                    }
                    else if (heldAtk.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                        if (triadAllowsAttackMove)
                            ExecuteAttackMove(world, commandHero, castPoint, mousePos, forMaster);
                    }
                    else if (!IsBaseBindHeld(heldAtk, keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                    }
                }

                var attackBind = settings.GetActionBind(ActionBinding.AttackMove);
                if (!(triadLegsKeyboardMove && IsTriadLegsMoveBind(attackBind))
                    && settings.IsBindPressed(attackBind, keyboard, mouse))
                {
                    if (attackBind.UsesWheel) ConsumedWheelThisFrame = true;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimKeySlot = -1;
                    releaseAimForMaster = false;
                    releaseAimItemSlot = -1;
                    releaseAimItemKeySlot = -1;
                    if (!triadAllowsAttackMove)
                    {
                        NotifyRejected(-1, "АВТОАТАКИ У НОГ");
                    }
                    else
                    {
                        var atkMode = settings.GetEffectiveAttackMoveCastMode();
                        if (atkMode == CastMode.Normal)
                        {
                            ClearReadOnlyInspect();
                            attackArmed = !attackArmed;
                            attackReleaseArmed = false;
                        }
                        else if (atkMode == CastMode.QuickRelease && !attackBind.UsesWheel)
                        {
                            if (attackBind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(attackBind, keyboard, mouse))
                            {
                                attackArmed = false;
                                attackReleaseArmed = false;
                                ExecuteAttackMove(world, commandHero, castPoint, mousePos, forMaster);
                            }
                            else
                            {
                                ClearReadOnlyInspect();
                                attackReleaseArmed = true;
                                attackArmed = false;
                            }
                        }
                        else
                        {
                            attackArmed = false;
                            attackReleaseArmed = false;
                            ExecuteAttackMove(world, commandHero, castPoint, mousePos, forMaster);
                        }
                    }
                }

                var wBind = settings.GetSlotBind(wKeySlot);
                bool skipWPress = !forMaster && w != null && controlled.Casting != w && !wBind.IsEmpty
                    && !wBind.UsesWheel && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal
                    && !settings.IsSelfCastActiveFor(wBind, keyboard, mouse);

                if (releaseW)
                    TryCastSlot(world, commandHero, controlled, slots, 1, castPoint, mousePos, comboFlight, forMaster);

                UpdateVectorAimAndPreview(world, commandHero, controlled, slots, settings, keyboard, mouse,
                    combatActive: true, worldInput, castPoint, mousePos, comboFlight, forMaster);

                if (holdChargeSlot >= 0)
                {
                    var heldChargeBind = settings.GetSlotBind(holdChargeKeySlot >= 0 ? holdChargeKeySlot : holdChargeSlot);
                    bool released = heldChargeBind.BaseWasReleasedThisFrame(keyboard, mouse);
                    bool lostHold = !released && !IsBaseBindHeld(heldChargeBind, keyboard, mouse);
                    if (released || lostHold || forMaster != holdChargeForMaster)
                    {
                        int relIndex = holdChargeAbilityIndex;
                        bool relMaster = holdChargeForMaster;
                        bool sameUnit = forMaster == holdChargeForMaster;
                        ClearHoldChargeState();
                        if ((released || lostHold) && sameUnit && relIndex >= 0)
                            QueueCommandOrder(Order.ReleaseCast(relIndex, castPoint).WithMaster(relMaster));
                    }
                }

                if (releaseAimSlot >= 0)
                {
                    var heldBind = settings.GetSlotBind(releaseAimKeySlot >= 0 ? releaseAimKeySlot : releaseAimSlot);
                    if (heldBind.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        int slot = releaseAimSlot;
                        bool relForMaster = releaseAimForMaster;
                        releaseAimSlot = -1;
                        releaseAimKeySlot = -1;
                        releaseAimForMaster = false;
                        var relCaster = relForMaster
                            ? (world != null && commandHero != null ? world.GetMaster(commandHero) : master)
                            : (controlled != null && controlled.Kind != UnitKind.Master ? controlled : commandHero);
                        if (relCaster != null)
                        {
                            var relSlots = Loadouts.Slots(relCaster.Loadout);
                            var relCastPoint = castPoint;
                            if (!hasAimPoint)
                            {
                                var relAnchorHero = relForMaster && world != null
                                    ? (world.GetMasterTargetHero(relCaster) ?? commandHero)
                                    : relCaster;
                                var relOrigin = relForMaster && relCaster.MasterState == MasterState.Active ? relCaster : relAnchorHero;
                                relCastPoint = relOrigin != null ? relOrigin.Position + MasterCore.SafeForward(relOrigin) * 200f : default;
                            }
                            TryCastSlot(world, commandHero, relCaster, relSlots, slot, relCastPoint, mousePos, !relForMaster && comboFlight, relForMaster);
                        }
                    }
                    else if (!IsBaseBindHeld(heldBind, keyboard, mouse))
                    {
                        releaseAimSlot = -1;
                        releaseAimKeySlot = -1;
                        releaseAimForMaster = false;
                    }
                }

                for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
                {
                    var bind = settings.GetSlotBind(keySlot);
                    if (triadLegsKeyboardMove && IsTriadLegsMoveBind(bind)) continue;
                    bool bindPressed = settings.IsBindPressed(bind, keyboard, mouse);
                    bool altCommandBook = !bind.IsEmpty && !bind.Alt && bind.WithAlt().WasPressedThisFrame(keyboard, mouse);
                    if (!bindPressed && !altCommandBook) continue;

                    if (bindPressed && keySlot == 7 && triadArena && !forMaster && triadRole == TriadRole.Head)
                    {
                        if (bind.UsesWheel) ConsumedWheelThisFrame = true;
                        TryCancelArmedOrder();
                        var triadActor = LocalTriadActorHeroId >= 0 ? (world.GetUnit(LocalTriadActorHeroId) ?? commandHero) : commandHero;
                        hud?.ToggleTriadRepairBook(world, triadActor);
                        continue;
                    }

                    int triadKeySlot = ResolveTriadHeadSkillSlotForKey(world, commandHero, forMaster, keySlot);
                    int i = skillDisorient != null ? skillDisorient.SkillSlotForKey(triadKeySlot) : triadKeySlot;
                    if (altCommandBook && i >= 0 && i < slots.Count && slots[i] >= 0)
                    {
                        int altIndex = slots[i];
                        if (world.IsSlotVisible(controlled, altIndex)
                            && world.ActiveForm(controlled, altIndex) is ICommandBookAbility cmdBook
                            && cmdBook.TryGetCommandBookState(world, controlled, out var cbState)
                            && cbState.ReadySlotCount >= 2)
                        {
                            if (bind.UsesWheel) ConsumedWheelThisFrame = true;
                            GameAudioManager.PlayUiClick();
                            net?.RequestSelectCommandBookSlot(-1);
                            continue;
                        }
                    }
                    if (!bindPressed) continue;
                    if (bind.UsesWheel) ConsumedWheelThisFrame = true;
                    bool selfCast = settings.IsSelfCastActiveFor(bind, keyboard, mouse);

                    if (skipWPress && i == 1) continue;
                    if (i < 0 || i >= slots.Count || slots[i] < 0) continue;
                    int index = slots[i];
                    if (HasDirectSlotInterceptModifier(controlled, i))
                    { TryCancelArmedOrder(); QueueCommandOrder(Order.Cast(index, selfCast ? controlled.Position : castPoint).WithMaster(forMaster)); continue; }
                    if (!world.IsSlotVisible(controlled, index)) continue;
                    if (!forMaster && PlayerInputTrials.TryFindLocalIllusionState(world, controlled, out var skillLockIll) && skillLockIll.ForbidSkillPressActive)
                    {
                        TryCancelArmedOrder();
                        NotifyRejected(i, "НЕ НАЖИМАЙ!");
                        QueueCommandOrder(Order.Cast(index, selfCast ? controlled.Position : castPoint));
                        continue;
                    }

                    var active = world.ActiveForm(controlled, index);
                    if (active.IsPassiveFor(controlled)) continue;
                    bool triadHeadHeroCast = triadArena && !forMaster && triadRole == TriadRole.Head;
                    if (triadArena && ((forMaster && triadRole != TriadRole.Hands) || (!forMaster && triadRole != TriadRole.Head)))
                    {
                        NotifyRejected(i, forMaster ? "МАСТЕР У РУК" : "СПОСОБНОСТИ У ГОЛОВЫ");
                        continue;
                    }
                    if (TryOpenCommandBook(world, commandHero, controlled, active)) continue;
                    var effectiveSlotPoint = triadHeadHeroCast ? world.Rounds.Duel.TriadCursorOf(commandHero.Team) : castPoint;
                    if (selfCast)
                    {
                        armedItemSlot = -1;
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                        TryCastSlot(world, commandHero, controlled, slots, i, effectiveSlotPoint, mousePos, comboFlight, forMaster, selfCast: true);
                        continue;
                    }
                    bool needsAim = !triadHeadHeroCast
                        && (active.AimOnHudClickFor(controlled) || active.RequiresUnitTargetFor(controlled))
                        && controlled.Casting != active
                        && !(active is IGrappleAnchorAbility activeGrapple && activeGrapple.IsGrappleActive(controlled));
                    var mode = triadHeadHeroCast ? CastMode.Quick : settings.GetEffectiveSlotCastMode(i);

                    if (!triadHeadHeroCast && TryBeginVectorKeyHold(world, commandHero, controlled, slots, i, keySlot, index, active, bind, mode, comboFlight, forMaster, castPoint, mousePos, keyboard, mouse))
                        continue;

                    bool useHoldCharge = settings.HoldChargeRelease && mode != CastMode.Normal && !bind.UsesWheel
                        && active.SupportsHoldChargeRelease(controlled) && controlled.Casting != active;
                    if (useHoldCharge)
                    {
                        armedItemSlot = -1;
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                        ClearHoldChargeState();
                        if (TryCastSlot(world, commandHero, controlled, slots, i, effectiveSlotPoint, mousePos, comboFlight, forMaster))
                        {
                            holdChargeSlot = i;
                            holdChargeKeySlot = keySlot;
                            holdChargeAbilityIndex = index;
                            holdChargeForMaster = forMaster;
                        }
                    }
                    else if (needsAim && mode == CastMode.Normal)
                    {
                        if (active is ICommandBookAbility && (armedSlot == i || !active.IsReady)
                            && !IsCommandBookOpenLocked(world, commandHero, active))
                        {
                            OpenCommandBook(world, commandHero);
                            continue;
                        }
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, commandHero, controlled, index, active, i))
                        {
                            ClearReadOnlyInspect();
                            armedSlot = armedSlot == i ? -1 : i;
                            armedItemSlot = -1;
                            releaseAimSlot = -1;
                            releaseAimKeySlot = -1;
                            releaseAimForMaster = false;
                            releaseAimItemSlot = -1;
                            releaseAimItemKeySlot = -1;
                            attackArmed = false;
                            attackReleaseArmed = false;
                        }
                    }
                    else if (needsAim && mode == CastMode.QuickRelease && !bind.UsesWheel)
                    {
                        if (active is ICommandBookAbility && !active.IsReady
                            && !IsCommandBookOpenLocked(world, commandHero, active))
                        {
                            OpenCommandBook(world, commandHero);
                            continue;
                        }
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, commandHero, controlled, index, active, i))
                        {
                            if (bind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(bind, keyboard, mouse))
                            {
                                armedItemSlot = -1;
                                releaseAimItemSlot = -1;
                                releaseAimItemKeySlot = -1;
                                TryCastSlot(world, commandHero, controlled, slots, i, effectiveSlotPoint, mousePos, comboFlight, forMaster);
                            }
                            else
                            {
                                ClearReadOnlyInspect();
                                releaseAimSlot = i;
                                releaseAimKeySlot = keySlot;
                                releaseAimForMaster = forMaster;
                                armedSlot = -1;
                                armedItemSlot = -1;
                                releaseAimItemSlot = -1;
                                releaseAimItemKeySlot = -1;
                                attackArmed = false;
                                attackReleaseArmed = false;
                            }
                        }
                    }
                    else
                    {
                        armedItemSlot = -1;
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                        TryCastSlot(world, commandHero, controlled, slots, i, effectiveSlotPoint, mousePos, comboFlight, forMaster);
                    }
                }

                if (deferSwitchToHero)
                {
                    deferSwitchToHero = false;
                    SetControllingMaster(false);
                    if (views != null && own != null) views.FlashOrderRing(own.Id, isEnemy: false);
                    SyncCommandSelectionState(world, own, master, out commandHero, out controlled);
                    forMaster = IsCommandingMaster;
                    slots = Loadouts.Slots(controlled?.Loadout);
                }

                if (releaseAimItemSlot >= 0)
                {
                    var heldItemBind = settings.GetItemBind(releaseAimItemKeySlot >= 0 ? releaseAimItemKeySlot : releaseAimItemSlot);
                    if (heldItemBind.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        int slot = releaseAimItemSlot;
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                        ExecuteTargetedItemSlot(world, commandHero, slot, castPoint, mousePos);
                    }
                    else if (!IsBaseBindHeld(heldItemBind, keyboard, mouse))
                    {
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                    }
                }

                for (int keySlot = 0; keySlot < GameSettings.ItemSlotCount; keySlot++)
                {
                    var itemBind = settings.GetItemBind(keySlot);
                    if (triadLegsKeyboardMove && IsTriadLegsMoveBind(itemBind)) continue;
                    if (!settings.IsBindPressed(itemBind, keyboard, mouse)) continue;
                    if (itemBind.UsesWheel) ConsumedWheelThisFrame = true;
                    bool selfCast = settings.IsSelfCastActiveFor(itemBind, keyboard, mouse);
                    int actualItemSlot = itemDisorient != null ? itemDisorient.ItemSlotForKey(keySlot) : keySlot;
                    TriggerItemSlot(actualItemSlot, fromHudClick: false, castPoint, mousePos, itemBind, keySlot, selfCast);
                }
            }

            if (deferSwitchToHero)
            {
                deferSwitchToHero = false;
                SetControllingMaster(false);
                if (views != null && own != null) views.FlashOrderRing(own.Id, isEnemy: false);
                SyncCommandSelectionState(world, own, master, out commandHero, out controlled);
                forMaster = IsCommandingMaster;
            }

            SampleTriadLegsKeyboardMove(world, commandHero, keyboard, combatActive);

            if (!combatActive || controlled == null)
                ClearHoldChargeState();

            if (!combatActive || controlled == null || Time.unscaledTime >= remoteCastGraceUntil
                || (remoteCastGraceForMaster == forMaster
                    && (controlled.CastSeq != remoteCastGraceCastSeq || (!remoteCastGraceHadCast && controlled.Casting != null))))
                ClearRemoteCastGrace();
            bool inRemoteCastGrace = combatActive
                && Time.unscaledTime < remoteCastGraceUntil
                && remoteCastGraceForMaster == forMaster;

            bool steeringActive = false;
            if (combatActive && hasAimPoint && controlled != null)
            {
                for (int i = 0; i < controlled.Abilities.Count; i++)
                    if (controlled.Abilities[i].CanSteerActive(controlled) && !(controlled.Abilities[i] is IFirstPersonModeAbility))
                    { steeringActive = true; break; }
                for (int i = 0; !steeringActive && i < controlled.Modifiers.Count; i++)
                    if (controlled.Modifiers[i].CanSteerParentActive(controlled))
                    { steeringActive = true; break; }
            }

            bool steeringCast = combatActive && hasAimPoint
                && !(world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Hands)
                && ((controlled.Casting != null && controlled.Casting.CanSteerCast)
                    || steeringActive
                    || (inRemoteCastGrace && remoteCastGraceSteerable));
            if (steeringCast)
                QueueCommandOrder(Order.Aim(point, world.Rounds.Duel.IsTriadArena ? HoverUnitUnderCursor(world, commandHero, mousePos) : -1).WithMaster(forMaster), continuous: true);

            // Dedicated Ping keybind (works over world or minimap, even while dead or paused; suppressed during Round 10 Mansion Event).
            if (world != null && own != null && hudAlive && !hud.LobbyBlocking && !hud.SuppressCombatInput && !hud.IsPingGestureActive
                && !world.Rounds.TohnoMansionEvent.Active)
            {
                var pingBind = settings.GetActionBind(ActionBinding.Ping);
                if (!pingBind.IsEmpty
                    && !(IsTriadLegsMoveActive && IsTriadLegsMoveBind(pingBind))
                    && settings.IsBindPressed(pingBind, keyboard, mouse))
                {
                    if (pingBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (hud.TryMinimapScreenToSimPos(mousePos, out var mapSimPos))
                    {
                        hud.BeginMapPingKeyGesture(pingBind, mousePos, mapSimPos, -1);
                        return;
                    }
                    if (worldInput)
                    {
                        int pingTarget = HoverUnitUnderCursor(world, own, mousePos);
                        hud.BeginMapPingKeyGesture(pingBind, mousePos, point, pingTarget);
                        return;
                    }
                }
            }

            if (hudAlive && hud.IsPingGestureActive) return;

            if (!worldInput || mouse == null) return;

            // Alt+LMB (quick/wheel ping) and Ctrl+Alt+LMB (instant Danger ping), works even while dead or paused (suppressed during Round 10 Mansion Event).
            if (mouse.leftButton.wasPressedThisFrame && world != null && own != null && hudAlive
                && !hud.LobbyBlocking && !hud.SuppressCombatInput && !world.Rounds.TohnoMansionEvent.Active
                && keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed))
            {
                bool ctrlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
                int pingTarget = HoverUnitUnderCursor(world, own, mousePos);
                if (ctrlHeld)
                    hud.SendQuickMapPing(MapPingKind.Danger, point, pingTarget);
                else
                    hud.BeginMapPingMouseGesture(mousePos, point, pingTarget);
                return;
            }

            if (combatActive && armedItemSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedItemSlot;
                armedItemSlot = -1;
                ExecuteTargetedItemSlot(world, commandHero, slot, point, mousePos);
            }
            else if (combatActive && armedSlot >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                int slot = armedSlot;
                armedSlot = -1;
                if (!TryBeginVectorMouseDrag(world, commandHero, controlled, slots, slot, point, mousePos, comboFlight, forMaster, mouse))
                    TryCastSlot(world, commandHero, controlled, slots, slot, point, mousePos, comboFlight, forMaster);
            }
            else if (combatActive && attackArmed && mouse.leftButton.wasPressedThisFrame)
            {
                attackArmed = false;
                ExecuteAttackMove(world, commandHero, point, mousePos, forMaster);
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                if (world != null && !(hudAlive && (hud.LobbyBlocking || hud.SuppressCombatInput)))
                {
                    var stallCam = HudChrome.MainCamera;
                    if (hudAlive && world.Rounds.Duel.IsSelection && !world.Rounds.Duel.IsTriad && stallCam != null
                        && DuelZoneView.TryHitMerchantStall(stallCam.ScreenPointToRay(mousePos), world, commandHero))
                    {
                        hud.OpenDuelMerchant();
                    }
                    else if (hudAlive && world.Rounds.Duel.IsVoidMirrorActive && stallCam != null
                        && DuelVoidMirrorView.TryHitVoidMirror(stallCam.ScreenPointToRay(mousePos), world, commandHero))
                    {
                        HandleDuelVoidMirrorClick(world, commandHero);
                    }
                    else if (Perception.Find(own, PerceptionEffect.Circles) != null)
                    {
                        if (inspectedUnitId >= 0) SetInspectedUnit(-1);
                    }
                    else if (IsTriadOwnCursorHidden(world, hudAlive))
                    {
                        // Head & Legs hide their own mouse cursors in Triad Arena; never inspect random units under the hidden pointer.
                    }
                    else
                    {
                        int picked = SelectUnitUnderCursor(world, own, mousePos);
                        var ownCompanion = own != null ? world.GetControlledCompanion(own) : null;
                        if (picked >= 0 && own != null && picked == own.Id)
                        {
                            SetControllingMaster(false);
                            if (views != null) views.FlashOrderRing(picked, isEnemy: false);
                        }
                        else if (picked >= 0 && master != null && picked == master.Id)
                        {
                            SetControllingMaster(true);
                            if (views != null) views.FlashOrderRing(picked, isEnemy: false);
                        }
                        else if (picked >= 0 && ownCompanion != null && picked == ownCompanion.Id)
                        {
                            SetControllingCompanion(true);
                            if (views != null) views.FlashOrderRing(picked, isEnemy: false);
                        }
                        else if (picked >= 0)
                        {
                            SetInspectedUnit(picked);
                            var pickedUnit = world.GetUnit(picked);
                            if (views != null) views.FlashOrderRing(picked, isEnemy: pickedUnit != null && own != null
                                && (own.IsSkillOpponent(pickedUnit) || UnitViews.TryGetLocalHostileDisguise(own, pickedUnit, out _)));
                        }
                        else if (inspectedUnitId >= 0)
                        {
                            SetInspectedUnit(-1);
                        }
                    }
                }
            }
            else if (combatActive)
            {
                bool triadLegsKeyboardMove = IsTriadLegsMoveActive;
                bool rmbDown = mouse.rightButton.wasPressedThisFrame;
                bool rmbHeld = !triadLegsKeyboardMove && settings.AutoRepeatRightMouse && mouse.rightButton.isPressed
                    && !suppressRmbMoveUntilRelease && !steeringCast && !inRemoteCastGrace;
                if (rmbDown || rmbHeld)
                {
                    bool hadAim = armedSlot >= 0 || armedItemSlot >= 0 || releaseAimSlot >= 0
                        || releaseAimItemSlot >= 0 || attackArmed || attackReleaseArmed || aimingW >= 0 || IsVectorAiming;
                    if (rmbDown)
                    {
                        if (forMaster && controlled.MasterState != MasterState.Active && hadAim && !settings.RightClickCancelsAim)
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                        TryCancelArmedOrder();
                        if (hadAim && settings.RightClickCancelsAim)
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                    }
                    if (!suppressRmbMoveUntilRelease && (rmbDown || !IsVectorAiming))
                    {
                        if (IsTriadRmbBlocked(world, controlled, forMaster))
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                        var rmbActor = IsCommandingCompanion && controlled != null ? controlled : commandHero;
                        if (triadLegsKeyboardMove)
                        {
                            if (rmbDown)
                                HandleTriadLegsRmbClick(world, rmbActor, point, mousePos, hudAlive);
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                        if (rmbDown && !forMaster && TryInteractGroundZone(world, rmbActor, point, mousePos, fromAttackMove: false))
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                        int attackTargetId = rmbDown && !forMaster && (rmbActor == null || !rmbActor.IsDisarmed) ? EnemyAttackTargetUnderCursor(world, rmbActor, mousePos) : -1;
                        if (attackTargetId >= 0)
                        {
                            QueueCommandOrder(Order.AttackUnit(attackTargetId, point));
                            if (views != null) views.FlashOrderRing(attackTargetId, isEnemy: true);
                            if (hudAlive && hud.cursorIllusions.Active)
                                ShowPointerClick(mousePos, point, GameHud.GroundClickKind.Move, 1f);
                            suppressRmbMoveUntilRelease = true;
                        }
                        else
                        {
                            int allyClickId = -1;
                            bool allyClickHostile = false;
                            if (rmbDown && commandHero != null)
                            {
                                int hoveredRmb = HoverUnitUnderCursor(world, commandHero, mousePos);
                                if (hoveredRmb >= 0 && (controlled == null || hoveredRmb != controlled.Id)
                                    && world.GetUnit(hoveredRmb) is Unit rmbUnit && world.AreAllies(rmbUnit, commandHero))
                                {
                                    allyClickId = hoveredRmb;
                                    allyClickHostile = UnitViews.TryGetLocalHostileDisguise(commandHero, rmbUnit, out _);
                                }
                            }
                            if (rmbDown
                                || (point - lastHeldMovePoint).LengthSquared() >= 576f
                                || Time.unscaledTime >= nextHeldMoveSendTime)
                            {
                                lastHeldMovePoint = point;
                                nextHeldMoveSendTime = Time.unscaledTime + 0.05f;
                                QueueCommandOrder(Order.Move(point).WithMaster(forMaster), continuous: !rmbDown);
                            }
                            if (rmbDown)
                            {
                                if (allyClickId >= 0 && views != null)
                                    views.FlashOrderRing(allyClickId, isEnemy: allyClickHostile);
                                if (hudAlive && (allyClickId < 0 || views == null || hud.cursorIllusions.Active))
                                    ShowPointerClick(mousePos, point, GameHud.GroundClickKind.Move, 1f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                            else if (Time.unscaledTime >= nextHeldMovePulseTime)
                            {
                                ShowPointerClick(mousePos, point, GameHud.GroundClickKind.Move, 0.72f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                        }
                    }
                }
            }
        }

        static LiShuwenDisorientModifier GetDisorientModifier(Unit unit) => LiShuwenDisorientModifier.Of(unit);

        static bool HasActiveMasterSlotPressedThisFrame(
            Simulation world, Unit master, GameSettings settings, Keyboard keyboard, Mouse mouse)
        {
            if (world == null || master == null) return false;
            var masterSlots = Loadouts.Slots(master.Loadout);
            if (masterSlots == null || masterSlots.Count == 0) return false;
            var disorient = GetDisorientModifier(master);
            for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
            {
                var bind = settings.GetSlotBind(keySlot);
                if (!settings.IsBindPressed(bind, keyboard, mouse)) continue;
                int slot = disorient != null ? disorient.SkillSlotForKey(keySlot) : keySlot;
                if (slot < 0 || slot >= masterSlots.Count || masterSlots[slot] < 0) continue;
                int index = masterSlots[slot];
                if (HasDirectSlotInterceptModifier(master, slot)) return true;
                if (!world.IsSlotVisible(master, index)) continue;
                var active = world.ActiveForm(master, index);
                if (active != null && !active.IsPassiveFor(master))
                    return true;
            }
            return false;
        }

        Unit ResolveCommandHero(Simulation world)
        {
            if (world == null || net?.Client == null) return null;
            Unit actorHero = CanCommandInspected && CommandHeroId >= 0 && world.GetUnit(CommandHeroId) is Unit cmdHero
                ? cmdHero
                : net.Client.OwnUnit;
            if (actorHero != null && world.GetPossessedUnit(actorHero) is Unit possessedHero && possessedHero.IsAlive)
                return possessedHero;
            if (world.Rounds.Duel.IsTriadArena && actorHero != null && (actorHero.Team == 0 || actorHero.Team == 1))
                return world.GetTriadControlledHero(actorHero) ?? actorHero;
            return actorHero;
        }

        Unit ResolveControlledUnit(Simulation world, Unit commandHero)
        {
            if (world == null || commandHero == null) return null;
            if (world.Rounds.Duel.IsTriadArena)
            {
                var triadMaster = world.GetMaster(commandHero);
                return LocalTriadRole == TriadRole.Hands && controllingMaster && triadMaster != null
                    ? triadMaster
                    : commandHero;
            }
            return selector.ResolveControlled(world, commandHero);
        }

        static bool TryGetAbilityAttackMoveBlinkRange(Simulation world, Unit unit, out float range)
        {
            if (world != null && unit != null)
            {
                var abilities = unit.Abilities;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IAttackMoveBlinkAbility blink && blink.HasAttackMoveBlinkReady(world, unit, out range))
                        return true;
            }
            range = 0f;
            return false;
        }

        void ExecuteAttackMove(Simulation world, Unit commandHero, System.Numerics.Vector2 point, Vector2 mousePos, bool forMaster)
        {
            var actor = !forMaster && IsCommandingCompanion && world != null && world.GetControlledCompanion(commandHero) is Unit comp && comp.IsAlive
                ? comp
                : commandHero;
            bool triadLegsAim = !forMaster && world != null && world.Rounds.Duel.IsTriadArena && LocalTriadRole == TriadRole.Legs;
            if (triadLegsAim)
                ResolveTriadLegsAim(world, actor, point, out point, out mousePos);
            if (!forMaster && TryInteractGroundZone(world, actor, point, mousePos, fromAttackMove: true, allowAllyAttackMoveFallback: false))
                return;
            bool boostBlinkReady = !forMaster && (TryGetAbilityAttackMoveBlinkRange(world, actor, out _)
                || TryFindGroundAttackAbility(world, actor, out _));
            int targetId = !forMaster && !boostBlinkReady
                ? (triadLegsAim ? ResolveTriadLegsAttackTarget(world, actor, point) : EnemyAttackTargetUnderCursor(world, actor, mousePos))
                : -1;
            if (targetId >= 0)
            {
                QueueCommandOrder(Order.AttackUnit(targetId, point, fromAttackCommand: true));
                if (views != null) views.FlashOrderRing(targetId, isEnemy: true);
                if (hud != null && hud.cursorIllusions.Active)
                    ShowPointerClick(mousePos, point, GameHud.GroundClickKind.AttackMove, 1.05f);
                return;
            }
            if (!forMaster && !boostBlinkReady && !GameSettings.Current.GroundZoneInteractByAttackClick
                && TryInteractGroundZone(world, actor, point, mousePos, fromAttackMove: true, allowAllyAttackMoveFallback: true))
                return;
            QueueCommandOrder(Order.AttackMove(point).WithMaster(forMaster));
            ShowPointerClick(mousePos, point, GameHud.GroundClickKind.AttackMove, 1.05f);
        }

        internal void ClickItemSlot(int slot) =>
            TriggerItemSlot(slot, fromHudClick: true, default, Vector2.zero, default, slot,
                selfCast: GameSettings.Current.IsSelfCastHeld(Keyboard.current, Mouse.current));

        void TriggerItemSlot(int slot, bool fromHudClick, System.Numerics.Vector2 point, Vector2 mousePos, InputBind bind, int keySlot, bool selfCast = false)
        {
            var world = net != null ? net.Client?.World : null;
            var commandHero = ResolveCommandHero(world);
            if (world == null || commandHero == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = commandHero.Inventory[slot];
            if (item.IsEmpty) return;
            if (world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Head)
            {
                NotifyRejected(-1, "ПРЕДМЕТЫ У ГОЛОВЫ");
                return;
            }
            bool triadHeadItem = world.Rounds.Duel.IsTriadArena && LocalTriadRole == TriadRole.Head;
            if (triadHeadItem)
                point = world.Rounds.Duel.TriadCursorOf(commandHero.Team);
            if (PlayerInputTrials.TryFindLocalIllusionState(world, commandHero, out var itemLockIll) && itemLockIll.ForbidSkillPressActive)
            {
                TryCancelArmedOrder();
                NotifyRejected(-1, "НЕ НАЖИМАЙ!");
                QueueCommandOrder(Order.UseItem(slot, selfCast ? commandHero.Position : point));
                return;
            }
            if (!ItemCatalog.IsActive(item.Id)) return;
            if (!commandHero.IsAlive) { NotifyRejected(-1, "ГЕРОЙ ПОГИБ"); return; }
            if (world.Rounds.Duel.IsPreFight) { NotifyRejected(-1, "ДО НАЧАЛА ДУЭЛИ"); return; }
            if (world.IsCombatFrozenByRoundEvent) { NotifyRejected(-1, "ФИНАЛ РАУНДА"); return; }
            if (world.IsItemLockedInDuel(commandHero, item))
            {
                NotifyRejected(-1, commandHero.BlocksItemUse(item.Id)
                    ? "ЗАБЛОКИРОВАНО ИЛЛЮЗИЕЙ"
                    : (world.Rounds.TohnoMansionEvent.Active ? "МАСТЕРА ЗАБЛОКИРОВАНЫ" : "ОТКЛЮЧЁН В ДУЭЛИ"));
                return;
            }
            if (item.Id == ItemId.DuelTagIn)
            {
                if (!world.Rounds.Duel.IsFighting || !world.IsBenchedInDuel(commandHero))
                {
                    NotifyRejected(-1, "ТОЛЬКО СОЮЗНИКУ В ДУЭЛИ");
                    return;
                }
            }
            else if (item.Id == ItemId.DuelSquashRain || item.Id == ItemId.DuelSquashSquad || item.Id == ItemId.DuelTomato || item.Id == ItemId.DuelBigBob)
            {
                if (!world.Rounds.Duel.IsFighting)
                {
                    NotifyRejected(-1, "ТОЛЬКО В БОЮ ДУЭЛИ");
                    return;
                }
            }
            else if (world.IsBenchedInDuel(commandHero))
            {
                NotifyRejected(-1, "ДУЭЛЬ 1×1");
                return;
            }
            if (world.Rounds.InBuyPhase && !ItemCatalog.UsableInBuyPhase(item.Id)) { NotifyRejected(-1, "ФАЗА ЗАКУПКИ"); return; }
            float inputLead = RemoteInputLeadSeconds();
            if (IsHardStunned(commandHero)) { NotifyRejected(-1, "ОГЛУШЕНИЕ"); return; }
            if (IsHardSilenced(commandHero)) { NotifyRejected(-1, "БЕЗМОЛВИЕ"); return; }
            if (commandHero.IsHiddenFromMap && !world.CanCastHiddenItem(commandHero, item.Id)) { NotifyRejected(-1, "НЕДОСТУПНО"); return; }
            bool batRecastReady = item.Id == ItemId.Bat && BatRecastModifier.Of(commandHero)?.CanRecastNow == true;
            if (!item.IsReady && !batRecastReady && (inputLead <= 0f || item.CooldownRemaining > inputLead)) { NotifyRejected(-1, "ПЕРЕЗАРЯДКА"); return; }

            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            if (targetKind == ItemTargetKind.EnemyHeroPicker)
            {
                if (selfCast)
                {
                    NotifyRejected(-1, "НЕЛЬЗЯ НА СЕБЯ");
                    return;
                }
                OpenContractPicker(commandHero, slot);
                return;
            }
            if (targetKind == ItemTargetKind.NoTarget)
            {
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                QueueCommandOrder(Order.UseItem(slot, selfCast ? commandHero.Position : point));
                return;
            }
            if (selfCast)
            {
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                if (targetKind == ItemTargetKind.UnitEnemy || targetKind == ItemTargetKind.Building)
                {
                    NotifyRejected(-1, "НЕЛЬЗЯ НА СЕБЯ");
                    return;
                }
                QueueCommandOrder(Order.UseItem(slot, commandHero.Position, triadHeadItem ? commandHero.Id : -1));
                return;
            }
            var mode = triadHeadItem ? CastMode.Quick : GameSettings.Current.GetEffectiveItemCastMode(slot);
            if (!triadHeadItem && (fromHudClick || mode == CastMode.Normal))
            {
                ClearReadOnlyInspect();
                armedItemSlot = armedItemSlot == slot ? -1 : slot;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
                attackArmed = false;
                attackReleaseArmed = false;
                return;
            }
            if (mode == CastMode.QuickRelease && !bind.UsesWheel)
            {
                var keyboard = hud != null && hud.SuppressCombatInput ? null : Keyboard.current;
                var mouse = Mouse.current;
                if (bind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(bind, keyboard, mouse))
                {
                    armedItemSlot = -1;
                    releaseAimItemSlot = -1;
                    releaseAimItemKeySlot = -1;
                    ExecuteTargetedItemSlot(world, commandHero, slot, point, mousePos);
                    return;
                }
                ClearReadOnlyInspect();
                releaseAimItemSlot = slot;
                releaseAimItemKeySlot = keySlot;
                armedItemSlot = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
                attackArmed = false;
                attackReleaseArmed = false;
                return;
            }
            armedItemSlot = -1;
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            ExecuteTargetedItemSlot(world, commandHero, slot, point, mousePos);
        }

        void ExecuteTargetedItemSlot(Simulation world, Unit commandHero, int slot, System.Numerics.Vector2 point, Vector2 mousePos)
        {
            if (world == null || commandHero == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = commandHero.Inventory[slot];
            if (item.IsEmpty) return;
            if (world.Rounds.Duel.IsTriadArena && LocalTriadRole != TriadRole.Head)
            {
                NotifyRejected(-1, "ПРЕДМЕТЫ У ГОЛОВЫ");
                return;
            }
            bool triadHeadItem = world.Rounds.Duel.IsTriadArena && LocalTriadRole == TriadRole.Head;
            if (triadHeadItem)
                point = world.Rounds.Duel.TriadCursorOf(commandHero.Team);
            if (PlayerInputTrials.TryFindLocalIllusionState(world, commandHero, out var itemLockIll) && itemLockIll.ForbidSkillPressActive)
            {
                TryCancelArmedOrder();
                NotifyRejected(-1, "НЕ НАЖИМАЙ!");
                QueueCommandOrder(Order.UseItem(slot, point));
                return;
            }
            float inputLead = RemoteInputLeadSeconds();
            if (!ItemCatalog.IsActive(item.Id)
                || (!item.IsReady && (inputLead <= 0f || item.CooldownRemaining > inputLead))) return;
            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            if (targetKind == ItemTargetKind.UnitEnemy)
            {
                int target = triadHeadItem
                    ? world.ResolveTriadItemEnemyTargetId(commandHero, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team))
                    : TargetUnderCursor(world, commandHero, mousePos, commandHero.Id);
                var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                if (unitTarget == null || !world.CanHitEnemy(commandHero, unitTarget, isDirect: true) || !world.IsVisibleTo(unitTarget, commandHero))
                {
                    NotifyRejected(-1, triadHeadItem ? "НЕТ ЦЕЛИ У РУК" : "НЕТ ЦЕЛИ");
                    return;
                }
                QueueCommandOrder(Order.UseItem(slot, point, target));
                if (views != null) views.FlashOrderRing(target, isEnemy: true);
                return;
            }
            if (targetKind == ItemTargetKind.PepsimanTarget)
            {
                if (!world.Rounds.PepsimanRace.IsActive)
                {
                    NotifyRejected(-1, "НЕТ ПЕПСИМЕНА");
                    return;
                }
                if (!world.Rounds.PepsimanRace.HasBreached)
                {
                    NotifyRejected(-1, "ПЕПСИМЕН ЕЩЁ НЕ ВЫЛЕЗ");
                    return;
                }
                int anomalyId = world.Rounds.PepsimanRace.AnomalyUnitId;
                var anomaly = anomalyId >= 0 ? world.GetUnit(anomalyId) : null;
                if (anomaly == null || !anomaly.IsAlive)
                {
                    NotifyRejected(-1, "НЕТ ПЕПСИМЕНА");
                    return;
                }
                // Check click proximity to the Pepsiman anomaly (or direct cursor hit).
                int hovered = HoverUnitUnderCursor(world, commandHero, mousePos);
                float clickDistSq = System.Numerics.Vector2.DistanceSquared(point, anomaly.Position);
                if (hovered != anomalyId && clickDistSq > 260f * 260f)
                {
                    NotifyRejected(-1, "НАВЕДИТЕ НА ПЕПСИМЕНА");
                    return;
                }
                QueueCommandOrder(Order.UseItem(slot, anomaly.Position, anomalyId));
                if (views != null) views.FlashOrderRing(anomalyId, isEnemy: false);
                return;
            }
            if (targetKind == ItemTargetKind.Building)
            {
                if (cam == null || MapWorld.Current == null
                    || !MapWorld.Current.TryPickBuilding(cam.ScreenPointToRay(mousePos), point, out int buildingId, out _))
                {
                    NotifyRejected(-1, "НУЖНО ЗДАНИЕ");
                    return;
                }
                var building = world.Nav?.GetBuilding(buildingId);
                if (building == null)
                {
                    NotifyRejected(-1, "НУЖНО ЗДАНИЕ");
                    return;
                }
                byte heroZone = world.Nav.ZoneId(commandHero.Position.X, commandHero.Position.Y);
                if (heroZone != MapNavGrid.ZoneOutside && building.Zone != heroZone)
                {
                    NotifyRejected(-1, "НУЖНО ЗДАНИЕ");
                    return;
                }
                if (item.Id == ItemId.Nanatsuyoru)
                {
                    if (!BuildingRiftGeometry.CanSliceBuildingDef(world, building))
                    {
                        NotifyRejected(-1, "НЕЛЬЗЯ РАЗРЕЗАТЬ");
                        return;
                    }
                    if (world.HasOwnBuildingRift(commandHero, buildingId))
                    {
                        NotifyRejected(-1, "УЖЕ РАЗРЕЗАНО");
                        return;
                    }
                    var targetPoint = building.DistanceToEdgeSq(point, world.Nav.Cell * 0.5f, out var wallPt) <= 220f * 220f
                        ? point
                        : wallPt;
                    QueueCommandOrder(Order.UseItem(slot, targetPoint));
                    return;
                }
                if (world.HasTeamInfestedBuilding(commandHero, buildingId))
                {
                    NotifyRejected(-1, "УЖЕ ЗАРАЖЕНО");
                    return;
                }
                QueueCommandOrder(Order.UseItem(slot, building.Center));
                return;
            }
            QueueCommandOrder(Order.UseItem(slot, point));
        }

        internal void ClickHudSlot(int slot)
        {
            var world = net != null ? net.Client?.World : null;
            var commandHero = ResolveCommandHero(world);
            if (world == null || commandHero == null) return;
            var controlled = ResolveControlledUnit(world, commandHero);
            bool forMaster = controlled.Kind == UnitKind.Master;
            if (slot == 7 && world.Rounds.Duel.IsTriadArena && !forMaster && LocalTriadRole == TriadRole.Head)
            {
                TryCancelArmedOrder();
                var triadActor = LocalTriadActorHeroId >= 0 ? (world.GetUnit(LocalTriadActorHeroId) ?? commandHero) : commandHero;
                hud?.ToggleTriadRepairBook(world, triadActor);
                return;
            }
            var slots = Loadouts.Slots(controlled.Loadout);
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (HasDirectSlotInterceptModifier(controlled, slot))
            { TryCancelArmedOrder(); QueueCommandOrder(Order.Cast(index, HasGroundCursor ? GroundCursor : controlled.Position).WithMaster(forMaster)); return; }
            if (!world.IsSlotVisible(controlled, index)) return;
            if (!forMaster && PlayerInputTrials.TryFindLocalIllusionState(world, controlled, out var clickLockIll) && clickLockIll.ForbidSkillPressActive)
            {
                TryCancelArmedOrder();
                NotifyRejected(slot, "НЕ НАЖИМАЙ!");
                QueueCommandOrder(Order.Cast(index, HasGroundCursor ? GroundCursor : controlled.Position));
                return;
            }
            var active = world.ActiveForm(controlled, index);
            var settings = GameSettings.Current;
            bool selfCast = settings.IsSelfCastHeld(Keyboard.current, Mouse.current);
            if (active.IsPassiveFor(controlled) || TryOpenCommandBook(world, commandHero, controlled, active)
                || TryOpenProjectionPicker(commandHero, controlled, index, active)) return;

            if (forMaster && !CanCommandInspected && TryFindFirstPersonMode(commandHero, out _)
                && settings.FirstPersonMaster && !world.IsBenchedInDuel(commandHero))
            {
                ClearReadOnlyInspect();
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
                armedItemSlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
                attackArmed = attackReleaseArmed = false;
                aimingW = -1;
                CancelVectorAim();
                ExecuteFirstPersonMasterHudSlotClick(world, commandHero, controlled, slot, index, active, selfCast);
                return;
            }

            if (selfCast)
            {
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
                armedItemSlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
                attackArmed = attackReleaseArmed = false;
                aimingW = -1;
                CancelVectorAim();
                bool comboFlightNow = !forMaster && !IsCommandingCompanion && ZenitsuCombo.Of(commandHero)?.InFlight == true;
                TryCastSlot(world, commandHero, controlled, slots, slot, controlled.Position, Vector2.zero, comboFlightNow, forMaster, selfCast: true);
                return;
            }

            if (active is ICommandBookAbility && !active.IsReady
                && !IsCommandBookOpenLocked(world, commandHero, active))
            {
                OpenCommandBook(world, commandHero);
                return;
            }

            if (active is ICommandBookAbility clickBook && clickBook.CastsAroundOwner(controlled) && controlled.Casting != active)
            {
                if (!clickBook.HasAnyAreaTargetInRange(world, controlled))
                {
                    if (clickBook.HasAnyAreaEnemyOnCooldownInRange(world, controlled, out float minCd))
                        NotifyRejected(slot, $"КД НА ЦЕЛЬ ({minCd:0.0} с)");
                    else
                        NotifyRejected(slot, "НЕТ ЦЕЛЕЙ В РАДИУСЕ");
                    return;
                }
            }

            if (ValidateSlotBeforeAim(world, commandHero, controlled, index, active, slot))
            {
                bool triadHeadClick = world.Rounds.Duel.IsTriadArena && !forMaster && LocalTriadRole == TriadRole.Head;
                if (triadHeadClick)
                {
                    var handsPt = world.Rounds.Duel.TriadCursorOf(commandHero.Team);
                    TryCastSlot(world, commandHero, controlled, slots, slot, handsPt, Vector2.zero, comboFlight: false, forMaster: false);
                    return;
                }
                if ((active.AimOnHudClickFor(controlled) || active.RequiresUnitTargetFor(controlled)) && controlled.Casting != active)
                {
                    ClearReadOnlyInspect();
                    armedSlot = armedSlot == slot ? -1 : slot;
                    releaseAimSlot = -1;
                    releaseAimKeySlot = -1;
                    releaseAimForMaster = false;
                    armedItemSlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
                    attackArmed = attackReleaseArmed = false;
                    aimingW = -1;
                    CancelVectorAim();
                    return;
                }
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
                armedItemSlot = releaseAimItemSlot = releaseAimItemKeySlot = -1;
                attackArmed = attackReleaseArmed = false;
                aimingW = -1;
                CancelVectorAim();
                var targetHero = forMaster ? (world.GetMasterTargetHero(controlled) ?? commandHero) : controlled;
                var originUnit = forMaster && controlled.MasterState == MasterState.Active ? controlled : targetHero;
                var aim = originUnit.Position + MasterCore.SafeForward(originUnit) * 200f;
                if (world.IsAbilityCastBlockedByModifiers(controlled, active, CastTarget.At(aim), out string clickBlockReason))
                {
                    NotifyRejected(slot, clickBlockReason);
                    return;
                }
                if (!forMaster && ZenitsuCombo.Of(commandHero)?.InFlight == true && slot == 0)
                    QueueCommandOrder(Order.CastLine(index, commandHero.Position, comboAngle));
                else
                    QueueCommandOrder(Order.Cast(index, aim).WithMaster(forMaster));
            }
        }

        static Unit ResolveSelfCastTarget(Simulation world, Unit caster, Unit anchorHero, Ability active, bool forMaster)
        {
            if (world == null || caster == null || active == null) return null;
            if (anchorHero != null && active.IsValidTarget(world, caster, CastTarget.On(anchorHero)))
                return anchorHero;
            if (forMaster && caster != anchorHero && active.IsValidTarget(world, caster, CastTarget.On(caster)))
                return caster;
            return null;
        }

        bool TryCastSlot(Simulation world, Unit commandHero, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            int slot, System.Numerics.Vector2 point, Vector2 mousePos, bool comboFlight, bool forMaster, bool selfCast = false)
        {
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return false;
            int index = slots[slot];
            if (!world.IsSlotVisible(caster, index)) return false;
            if (!forMaster && PlayerInputTrials.TryFindLocalIllusionState(world, caster, out var castLockIll) && castLockIll.ForbidSkillPressActive)
            {
                TryCancelArmedOrder();
                NotifyRejected(slot, "НЕ НАЖИМАЙ!");
                QueueCommandOrder(Order.Cast(index, point));
                return false;
            }

            var active = world.ActiveForm(caster, index);
            if (active.IsPassiveFor(caster) || TryOpenCommandBook(world, commandHero, caster, active)
                || TryOpenProjectionPicker(commandHero, caster, index, active)) return false;

            armedSlot = -1;
            if (releaseAimForMaster == forMaster)
            {
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimForMaster = false;
            }
            attackArmed = false;

            var anchorHero = forMaster ? (world.GetMasterTargetHero(caster) ?? commandHero) : caster;
            var selfOriginUnit = forMaster && caster.MasterState == MasterState.Active && !active.CenterRangeOnOwnerHero
                ? caster
                : (anchorHero ?? caster);
            var selfPoint = selfOriginUnit != null ? selfOriginUnit.Position : caster.Position;
            var cursorPoint = point;
            if (selfCast) point = selfPoint;

            if (!forMaster && comboFlight && slot == 0)
            {
                if (!active.CanUseInCurrentState(world, commandHero))
                {
                    NotifyRejected(slot, "НЕ ГОТОВО");
                    return false;
                }
                QueueCommandOrder(Order.CastLine(index, point, comboAngle));
                return true;
            }

            bool triadHeadAim = world.Rounds.Duel.IsTriadArena && !forMaster && LocalTriadRole == TriadRole.Head;
            if (triadHeadAim && !selfCast)
                point = world.Rounds.Duel.TriadCursorOf(commandHero.Team);

            Unit resolvedCommandBookTarget = null;
            if (active is ICommandBookAbility cmdBook && caster.Casting != active)
            {
                int topBarTargetId = !selfCast && hud != null ? hud.HoveredTopBarUnitId : -1;
                if (topBarTargetId >= 0)
                {
                    bool tbCast = TryCastTopBarCommandBook(world, commandHero, caster, index, slot,
                        active, cmdBook, topBarTargetId, forMaster, out bool tbHandled);
                    if (tbHandled) return tbCast;
                }
                if (selfCast && active.AllowsSelfTarget(caster))
                {
                    float selfCd = world.Wtf ? 0f : cmdBook.TargetCooldownRemaining(caster.Id);
                    if (selfCd > 1e-4f)
                    {
                        NotifyRejected(slot, $"КД НА ЦЕЛЬ ({selfCd:0.0} с)");
                        return false;
                    }
                }
                else if (triadHeadAim)
                {
                    if (!TryResolveTriadCommandBookTarget(world, commandHero, caster, active, cmdBook, slot, point, out resolvedCommandBookTarget))
                        return false;
                }
                else
                {
                    bool cursorOverWorld = hud == null || !hud.BlocksWorldInput(mousePos);
                    int directPick = cursorOverWorld
                        ? PickUnitByRay(world, commandHero, mousePos, excludeUnitId: -1, includeTargetable: true,
                            includeEnemyWardsOnly: false, includeAllWards: false, includeProtected: false, preferEnemy: false)
                        : -1;
                    bool hoveredSelf = directPick == caster.Id;
                    if (cmdBook.CastsAroundOwner(caster))
                    {
                        if (hoveredSelf && !IsCommandBookOpenLocked(world, commandHero, active))
                        {
                            OpenCommandBook(world, commandHero);
                            return false;
                        }
                        if (!cmdBook.HasAnyAreaTargetInRange(world, caster))
                        {
                            if (cmdBook.HasAnyAreaEnemyOnCooldownInRange(world, caster, out float minCd))
                                NotifyRejected(slot, $"КД НА ЦЕЛЬ ({minCd:0.0} с)");
                            else
                                NotifyRejected(slot, "НЕТ ЦЕЛЕЙ В РАДИУСЕ");
                            return false;
                        }
                    }
                    else
                    {
                        bool allowSelf = active.AllowsSelfTarget(caster);
                        bool preferAlly = active.PrefersAllyTarget(caster);
                        if ((!hoveredSelf || allowSelf) && directPick >= 0 && world.GetUnit(directPick) is Unit directUnit
                            && directUnit.Kind == UnitKind.Hero
                            && (preferAlly
                                ? (world.AreAllies(directUnit, caster) && (allowSelf || directUnit.Id != caster.Id))
                                : (world.CanHitEnemy(caster, directUnit, isDirect: true) && world.IsVisibleTo(directUnit, caster))))
                        {
                            float targetCd = world.Wtf ? 0f : cmdBook.TargetCooldownRemaining(directUnit.Id);
                            if (targetCd > 1e-4f)
                            {
                                NotifyRejected(slot, $"КД НА ЦЕЛЬ ({targetCd:0.0} с)");
                                return false;
                            }
                        }
                        int pickedTargetId = (hoveredSelf && !allowSelf) || !cursorOverWorld
                            ? -1
                            : TargetUnderCursorForAbility(world, commandHero, caster, active, mousePos);
                        var pickedTarget = pickedTargetId >= 0 ? world.GetUnit(pickedTargetId) : null;
                        if (!(hoveredSelf && !allowSelf) && cursorOverWorld
                            && (pickedTarget == null || !active.IsValidTarget(world, caster, CastTarget.On(pickedTarget))))
                        {
                            int snappedId = PickCommandBookTargetNearCursor(world, commandHero, caster, active, cmdBook, point, validOnly: true);
                            if (snappedId >= 0)
                            {
                                pickedTarget = world.GetUnit(snappedId);
                            }
                            else
                            {
                                int nearCdId = PickCommandBookTargetNearCursor(world, commandHero, caster, active, cmdBook, point, validOnly: false);
                                if (nearCdId >= 0)
                                {
                                    float nearCd = world.Wtf ? 0f : cmdBook.TargetCooldownRemaining(nearCdId);
                                    if (nearCd > 1e-4f)
                                    {
                                        NotifyRejected(slot, $"КД НА ЦЕЛЬ ({nearCd:0.0} с)");
                                        return false;
                                    }
                                }
                            }
                        }
                        if ((hoveredSelf && !allowSelf) || pickedTarget == null || !active.IsValidTarget(world, caster, CastTarget.On(pickedTarget)))
                        {
                            if (IsCommandBookOpenLocked(world, commandHero, active))
                            {
                                NotifyRejected(slot, "НЕТ ЦЕЛИ");
                                return false;
                            }
                            OpenCommandBook(world, commandHero);
                            return false;
                        }
                        resolvedCommandBookTarget = pickedTarget;
                    }
                }
            }

            if (!ValidateSlotBeforeAim(world, commandHero, caster, index, active, slot, selfCast)) return false;

            if (active.RequiresUnitTargetFor(caster) && caster.Casting != active)
            {
                Unit unitTarget;
                if (selfCast)
                {
                    unitTarget = ResolveSelfCastTarget(world, caster, anchorHero, active, forMaster);
                }
                else if (resolvedCommandBookTarget != null)
                {
                    unitTarget = resolvedCommandBookTarget;
                }
                else if (triadHeadAim)
                {
                    int target = world.ResolveTriadCastTargetId(caster, active, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team));
                    unitTarget = target >= 0 ? world.GetUnit(target) : null;
                }
                else
                {
                    int target = TargetUnderCursorForAbility(world, commandHero, caster, active, mousePos);
                    unitTarget = target >= 0 ? world.GetUnit(target) : null;
                }
                if (unitTarget != null)
                {
                    var uTarget = CastTarget.On(unitTarget);
                    if (world.IsAbilityCastBlockedByModifiers(caster, active, uTarget, out string unitBlockReason))
                    {
                        NotifyRejected(slot, unitBlockReason);
                        return false;
                    }
                    if (active.IsValidTarget(world, caster, uTarget))
                    {
                        string validTargetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, anchorHero ?? commandHero, caster, active, unitTarget);
                        if (validTargetReason != null)
                        {
                            NotifyRejected(slot, validTargetReason);
                            return false;
                        }
                        float unitRange = active.UnitCastRangeFor(world, caster, unitTarget);
                        if (unitRange > 0f && caster.Kind == UnitKind.Master
                            && (caster.MasterState != MasterState.Active || active.CenterRangeOnOwnerHero))
                        {
                            var rangeHero = anchorHero ?? commandHero;
                            var origin = active.CenterRangeOnOwnerHero || caster.MasterState == MasterState.Parked
                                ? rangeHero.Position
                                : caster.Position;
                            if (System.Numerics.Vector2.DistanceSquared(origin, unitTarget.Position) > unitRange * unitRange)
                            {
                                NotifyRejected(slot, "СЛИШКОМ ДАЛЕКО");
                                return false;
                            }
                        }
                        float cdLead = RemoteAbilityBufferLeadSeconds(caster);
                        if (!active.IsReadyForTarget(world, caster, uTarget)
                            && (cdLead <= 0f || active.CooldownRemainingForTarget(world, caster, uTarget) > cdLead))
                        {
                            NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                            return false;
                        }
                        var targetPos = selfCast ? unitTarget.Position : point;
                        QueueCommandOrder(Order.CastOn(index, unitTarget.Id, targetPos).WithMaster(forMaster));
                        if (views != null) views.FlashOrderRing(unitTarget.Id, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                        return true;
                    }
                    string targetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, anchorHero ?? commandHero, caster, active, unitTarget);
                    if (targetReason != null)
                    {
                        NotifyRejected(slot, targetReason);
                        return false;
                    }
                }
                if (active.AllowsPointTarget(caster))
                {
                    var ptTarget = CastTarget.At(point);
                    float cdLead = RemoteAbilityBufferLeadSeconds(caster);
                    if (!active.IsReadyForTarget(world, caster, ptTarget)
                        && (cdLead <= 0f || active.CooldownRemainingForTarget(world, caster, ptTarget) > cdLead))
                    {
                        NotifyRejected(slot, "ПЕРЕЗАРЯДКА");
                        return false;
                    }
                    if (!active.IsValidTarget(world, caster, ptTarget))
                    {
                        string ptReject = AbilityVisual.For(active)?.PointRejectReason?.Invoke(world, caster, active, point);
                        NotifyRejected(slot, ptReject ?? "НЕЛЬЗЯ ПРИМЕНИТЬ ЗДЕСЬ");
                        return false;
                    }
                    if (world.IsAbilityCastBlockedByModifiers(caster, active, ptTarget, out string ptBlockReason))
                    {
                        NotifyRejected(slot, ptBlockReason);
                        return false;
                    }
                    QueueCommandOrder(Order.Cast(index, point).WithMaster(forMaster));
                    return true;
                }
                NotifyRejected(slot, selfCast ? "НЕЛЬЗЯ НА СЕБЯ" : (triadHeadAim ? "НЕТ ЦЕЛИ У РУК" : "НЕТ ЦЕЛИ"));
                return false;
            }

            if (active.AllowsOptionalUnitTarget(caster) && caster.Casting != active)
            {
                if (selfCast)
                {
                    var unitTarget = ResolveSelfCastTarget(world, caster, anchorHero, active, forMaster);
                    if (unitTarget != null)
                    {
                        string targetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, anchorHero ?? commandHero, caster, active, unitTarget);
                        if (targetReason != null)
                        {
                            NotifyRejected(slot, targetReason);
                            return false;
                        }
                        var selfTargetPoint = active.PreservesCursorPointOnSelfCast(caster) ? cursorPoint : unitTarget.Position;
                        QueueCommandOrder(Order.CastOn(index, unitTarget.Id, selfTargetPoint).WithMaster(forMaster));
                        if (views != null) views.FlashOrderRing(unitTarget.Id, isEnemy: false);
                        return true;
                    }
                }
                else if (triadHeadAim)
                {
                    if (TryCastTriadOptionalUnitTarget(world, commandHero, caster, anchorHero, active, index, point, forMaster))
                        return true;
                }
                else
                {
                    int target = PickUnitByRay(world, commandHero, mousePos,
                        excludeUnitId: forMaster ? -1 : caster.Id,
                        includeTargetable: true, includeEnemyWardsOnly: false, includeAllWards: false,
                        includeProtected: false, preferEnemy: !active.PrefersAllyTarget(caster),
                        filter: u => active.IsValidTarget(world, caster, CastTarget.On(u)));
                    var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                    float range = active.RangeHintFor(caster);
                    var rangeHero = anchorHero ?? commandHero;
                    var origin = active.CenterRangeOnOwnerHero || (forMaster && caster.MasterState == MasterState.Parked) ? rangeHero.Position : caster.Position;
                    if (unitTarget != null && active.IsValidTarget(world, caster, CastTarget.On(unitTarget))
                        && (!caster.IsSkillOpponent(unitTarget) || range <= 0f || System.Numerics.Vector2.Distance(origin, unitTarget.Position) <= range))
                    {
                        string targetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, anchorHero ?? commandHero, caster, active, unitTarget);
                        if (targetReason != null)
                        {
                            NotifyRejected(slot, targetReason);
                            return false;
                        }
                        QueueCommandOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                        if (views != null) views.FlashOrderRing(target, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                        return true;
                    }
                }
            }

            if (!selfCast && !triadHeadAim)
            {
                if (active is IBuildingTargetAbility buildingTarget)
                    return TryCastBuildingTargetAbility(world, caster, slot, index, buildingTarget, point, mousePos, forMaster);

                if (active is IGrappleAnchorAbility grapple)
                    return TryCastGrappleAbility(world, caster, slot, index, grapple, point, mousePos, forMaster);

                if (active is IPriorityAirPointAbility airPoint && airPoint.IsAirPointTargetEnabled(caster))
                    point = ResolvePriorityAirPointAim(world, caster, airPoint, mousePos, point);
            }

            var areaTarget = CastTarget.At(point);
            if (caster.Casting != active && !active.IsValidTarget(world, caster, areaTarget))
            {
                string ptReject = AbilityVisual.For(active)?.PointRejectReason?.Invoke(world, caster, active, point);
                NotifyRejected(slot, ptReject ?? "НЕЛЬЗЯ ПРИМЕНИТЬ ЗДЕСЬ");
                return false;
            }

            if (world.IsAbilityCastBlockedByModifiers(caster, active, areaTarget, out string areaBlockReason))
            {
                NotifyRejected(slot, areaBlockReason);
                return false;
            }

            QueueCommandOrder(Order.Cast(index, point).WithMaster(forMaster));
            return true;
        }

        void OnDisable()
        {
            if (net != null) net.BeforeNetworkTick -= OnBeforeNetworkTick;
            lastInputSampleFrame = -1;
            ResetFirstPersonMoveState();
            ClearMangaDrawOnDisable();
            ClearTransientStateOnDisable();
        }
    }
}
