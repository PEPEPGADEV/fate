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
        int releaseAimItemSlot = -1;
        int releaseAimItemKeySlot = -1;
        int holdChargeSlot = -1;
        int holdChargeKeySlot = -1;
        int holdChargeAbilityIndex = -1;
        bool holdChargeForMaster;
        bool attackArmed;
        bool attackReleaseArmed;
        bool suppressRmbMoveUntilRelease;
        bool controllingMaster;
        int inspectedUnitId = -1;
        float nextHeldMovePulseTime;
        float nextHeldMoveSendTime;
        System.Numerics.Vector2 lastHeldMovePoint;
        float remoteCastGraceUntil;
        bool remoteCastGraceSteerable;
        bool remoteCastGraceForMaster;
        int remoteCastGraceCastSeq;
        bool remoteCastGraceHadCast;
        int lastInputSampleFrame = -1;

        const float HeldMovePulseInterval = 0.18f;

        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);

        public int ArmedSlot => armedSlot >= 0 ? armedSlot : releaseAimSlot;
        public int ArmedItemSlot => armedItemSlot >= 0 ? armedItemSlot : releaseAimItemSlot;
        public bool IsAttackArmed => attackArmed || attackReleaseArmed;
        public bool ControllingMaster => controllingMaster;
        public int InspectedUnitId => inspectedUnitId;
        public bool CanCommandInspected { get; private set; }
        public int CommandHeroId { get; private set; } = -1;
        public bool IsCommandingMaster { get; private set; }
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
                var caster = order.ForMaster ? world.GetMaster(commandHero) ?? commandHero : commandHero;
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

        public void QueueCommandOrder(Order order, bool continuous = false)
        {
            if (order.Kind != OrderKind.Aim)
                ClearReadOnlyInspect();
            RecordRemoteCastGrace(order, continuous);
            if (GameSettings.Current.CancelActionOnlyWithStop)
                order = order.WithNoCancel();
            net?.QueueOrder(order, continuous, CanCommandInspected ? CommandHeroId : -1);
        }

        void ClearAimAndHoverState()
        {
            ClearRemoteCastGrace();
            attackArmed = false;
            attackReleaseArmed = false;
            armedSlot = -1;
            armedItemSlot = -1;
            releaseAimSlot = -1;
            releaseAimKeySlot = -1;
            releaseAimItemSlot = -1;
            releaseAimItemKeySlot = -1;
            aimingW = -1;
            HoveredSlot = -1;
            HoveredItemSlot = -1;
            CancelVectorAim();
            if (hud != null)
            {
                hud.ClearDashRoute();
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
            commandHero = own;
            controlled = controllingMaster && master != null ? master : own;
            if (canCommandForeign)
            {
                if (inspectedUnit.Kind == UnitKind.Master)
                {
                    commandHero = world.GetHero(inspectedUnit) ?? own;
                    controlled = inspectedUnit;
                }
                else
                {
                    commandHero = inspectedUnit;
                    controlled = inspectedUnit;
                }
            }
            CanCommandInspected = canCommandForeign;
            CommandHeroId = commandHero?.Id ?? -1;
            IsCommandingMaster = controlled != null && controlled.Kind == UnitKind.Master;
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
            if (own != null && unitId == own.Id) SetControllingMaster(false);
            else if (master != null && unitId == master.Id) SetControllingMaster(true);
            else SetInspectedUnit(unitId);
            if (views != null && unitId >= 0)
            {
                var target = world?.GetUnit(unitId);
                views.FlashOrderRing(unitId, isEnemy: target != null && own != null && target.Team != own.Team);
            }
        }

        public bool TryClearInspect()
        {
            if (inspectedUnitId < 0) return false;
            SetInspectedUnit(-1);
            return true;
        }

        public void OnControlledHeroSwitched()
        {
            inspectedUnitId = -1;
            controllingMaster = false;
            ClearAimAndHoverState();
            ResetFirstPersonMoveState();
            SyncCommandSelectionState();
            if (views != null && CommandHeroId >= 0)
                views.FlashOrderRing(CommandHeroId, isEnemy: false);
        }

        public void SetControllingMaster(bool value)
        {
            bool clearedInspect = inspectedUnitId >= 0;
            inspectedUnitId = -1;
            if (controllingMaster == value && !clearedInspect) return;
            controllingMaster = value;
            ClearAimAndHoverState();
            SyncCommandSelectionState();
        }

        public void ToggleMasterControl()
        {
            if (CanCommandInspected)
            {
                var world = net != null ? net.Client?.World : null;
                if (world != null)
                {
                    var sel = world.GetUnit(inspectedUnitId);
                    if (sel?.Kind == UnitKind.Hero && world.GetMaster(sel) is Unit foreignMaster)
                        SetInspectedUnit(foreignMaster.Id);
                    else if (sel?.Kind == UnitKind.Master && world.GetHero(sel) is Unit foreignHero)
                        SetInspectedUnit(foreignHero.Id);
                }
                return;
            }
            SetControllingMaster(!controllingMaster);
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

        void OnBeforeNetworkTick() => SampleCombatInput();

        void Update()
        {
            if (lastInputSampleFrame != Time.frameCount)
                SampleCombatInput();
            RefreshHoverAndAimOverlays();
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
            }
            else if (roundReset)
            {
                controllingMaster = false;
                inspectedUnitId = -1;
                ClearAimAndHoverState();
                ResetFirstPersonMoveState();
            }

            var master = own != null && world != null ? world.GetMaster(own) : null;
            var curDuelPhase = roundsEnabled ? world.Rounds.Duel.Phase : DuelPhase.Inactive;
            if (curDuelPhase != lastDuelPhase)
            {
                lastDuelPhase = curDuelPhase;
                if ((curDuelPhase == DuelPhase.Intro || curDuelPhase == DuelPhase.Fighting) && own != null && world != null)
                {
                    if (world.Rounds.Duel.IsDuelist(own))
                        SetControllingMaster(false);
                    else if (world.IsBenchedInDuel(own) && master != null)
                        SetControllingMaster(true);
                }
                else if (curDuelPhase == DuelPhase.Selection)
                {
                    SetControllingMaster(false);
                }
            }
            bool curIntruding = own != null && DuelIntrusionModifier.Of(own) != null;
            if (curIntruding != lastOwnDuelIntruding)
            {
                lastOwnDuelIntruding = curIntruding;
                if (curIntruding)
                    SetControllingMaster(false);
                else if (curDuelPhase == DuelPhase.Fighting && own != null && world != null && world.IsBenchedInDuel(own) && master != null)
                    SetControllingMaster(true);
            }
            if (own != null && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput))
            {
                var selectHeroBind = settings.GetActionBind(ActionBinding.SelectHero);
                if (selectHeroBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (selectHeroBind.UsesWheel) ConsumedWheelThisFrame = true;
                    if (controllingMaster || inspectedUnitId >= 0)
                        SetControllingMaster(false);
                    else if (views != null && followCam != null && views.Drawn(own.Id, out _) is Transform heroTr && heroTr != null)
                        followCam.CenterOn(heroTr.position);
                    if (views != null) views.FlashOrderRing(own.Id, isEnemy: false);
                }

                if (master != null)
                {
                    var selectMasterBind = settings.GetActionBind(ActionBinding.SelectMaster);
                    if (selectMasterBind.WasPressedThisFrame(keyboard, mouse))
                    {
                        if (selectMasterBind.UsesWheel) ConsumedWheelThisFrame = true;
                        if (!controllingMaster || inspectedUnitId >= 0)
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
                if (master != null || CanCommandInspected)
                {
                    var switchBind = settings.GetActionBind(ActionBinding.SwitchControl);
                    if (switchBind.WasPressedThisFrame(keyboard, mouse))
                    {
                        if (switchBind.UsesWheel) ConsumedWheelThisFrame = true;
                        ToggleMasterControl();
                    }
                }
            }
            if (controllingMaster && master == null) controllingMaster = false;
            ValidateInspectedUnit(world, own, master);

            SyncCommandSelectionState(world, own, master, out var commandHero, out var controlled);
            bool forMaster = IsCommandingMaster;

            var masterAnchorHero = forMaster && controlled != null && world != null
                ? (world.GetMasterTargetHero(controlled) ?? commandHero)
                : commandHero;
            if (controlled == null || !controlled.IsAlive || IsHardStunned(controlled)
                || (world != null && world.Rounds.Duel.IsPreFight)
                || (forMaster && (masterAnchorHero == null || !masterAnchorHero.IsAlive || controlled.MasterState == MasterState.Downed)))
            {
                attackArmed = false;
                attackReleaseArmed = false;
                armedSlot = -1;
                armedItemSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
            }

            var skillDisorient = LiShuwenDisorientModifier.Of(controlled);
            var itemDisorient = LiShuwenDisorientModifier.Of(commandHero);
            var slots = Loadouts.Slots(controlled?.Loadout);
            var mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            var point = default(System.Numerics.Vector2);
            bool overWorld = net != null && net.Client != null && mouse != null && (hud == null || !hud.BlocksWorldInput(mousePos));
            bool cursorSampled = overWorld;
            bool worldInput = overWorld && CursorOnGround(mouse, out point);
            HasGroundCursor = worldInput;
            if (worldInput) GroundCursor = point;

            bool combatActive = commandHero != null && controlled != null && world != null && !(hudAlive && hud.LobbyBlocking) && !(hudAlive && hud.SuppressCombatInput);
            if (!combatActive)
            {
                TryCancelArmedOrder();
                if (hudAlive) hud.ClearDashRoute();
            }

            if (combatActive && !forMaster && TryFindFirstPersonAim(commandHero, out var fpAim))
            {
                ClearAimAndHoverState();
                ClearHoldChargeState();
                ResetFirstPersonMoveState();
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

            if (combatActive && !CanCommandInspected && TryFindFirstPersonMode(commandHero, out _))
            {
                if (!forMaster)
                {
                    for (int s = 0; s < fpItemSlotMap.Length; s++)
                        fpItemSlotMap[s] = itemDisorient != null ? itemDisorient.ItemSlotForKey(s) : s;
                    HandleFirstPersonModeInput(world, commandHero, slots, settings, keyboard, mouse, fpItemSlotMap);
                    return;
                }
                if (settings.FirstPersonMaster)
                {
                    for (int s = 0; s < fpItemSlotMap.Length; s++)
                        fpItemSlotMap[s] = itemDisorient != null ? itemDisorient.ItemSlotForKey(s) : s;
                    HandleFirstPersonMasterInput(world, commandHero, controlled, slots, settings, keyboard, mouse, fpItemSlotMap);
                    return;
                }
            }
            StopFirstPersonMovesOnExit(world, commandHero, combatActive);

            bool hasAimPoint = worldInput || (!cursorSampled && combatActive && CursorOnGround(mouse, out point));
            var originUnit = forMaster && controlled != null && controlled.MasterState == MasterState.Active ? controlled : masterAnchorHero;
            var castPoint = hasAimPoint ? point : (originUnit != null ? originUnit.Position + MasterCore.SafeForward(originUnit) * 200f : default);

            bool comboFlight = combatActive && !forMaster && ZenitsuCombo.Of(commandHero)?.InFlight == true;
            var w = combatActive && !forMaster && !comboFlight && commandHero?.Loadout == Loadouts.Zenitsu
                ? world.ActiveForm(commandHero, slots[1]) as ZenitsuW : null;
            int wKeySlot = skillDisorient != null ? skillDisorient.SkillKeyForSlot(1) : 1;
            bool releaseW = !combatActive || comboFlight || forMaster
                ? false
                : UpdateWAim(world, commandHero, w, settings, keyboard, mouse, hasAimPoint, castPoint, wKeySlot);

            if (comboFlight)
            {
                aimingW = -1;
                if (armedSlot != 0) armedSlot = -1;
                if (releaseAimSlot != 0) releaseAimSlot = -1;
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
                var stopBind = settings.GetActionBind(ActionBinding.Stop);
                if (stopBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (stopBind.UsesWheel) ConsumedWheelThisFrame = true;
                    TryCancelArmedOrder();
                    ClearHoldChargeState();
                    aimingW = -1;
                    if (hudAlive && !comboFlight) hud.ClearDashRoute();
                    releaseW = false;
                    if (mouse != null && mouse.rightButton.isPressed)
                        suppressRmbMoveUntilRelease = true;
                    QueueCommandOrder(Order.Stop().WithMaster(forMaster));
                }

                if (attackReleaseArmed)
                {
                    var heldAtk = settings.GetActionBind(ActionBinding.AttackMove);
                    if (heldAtk.BaseWasReleasedThisFrame(keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                        ExecuteAttackMove(world, commandHero, castPoint, mousePos, forMaster);
                    }
                    else if (!IsBaseBindHeld(heldAtk, keyboard, mouse))
                    {
                        attackReleaseArmed = false;
                    }
                }

                var attackBind = settings.GetActionBind(ActionBinding.AttackMove);
                if (attackBind.WasPressedThisFrame(keyboard, mouse))
                {
                    if (attackBind.UsesWheel) ConsumedWheelThisFrame = true;
                    armedSlot = -1;
                    armedItemSlot = -1;
                    releaseAimSlot = -1;
                    releaseAimItemSlot = -1;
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

                var wBind = settings.GetSlotBind(wKeySlot);
                bool skipWPress = !forMaster && w != null && commandHero.Casting != w && !wBind.IsEmpty
                    && !wBind.UsesWheel && settings.GetEffectiveSlotCastMode(1) != CastMode.Normal;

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
                        releaseAimSlot = -1;
                        releaseAimKeySlot = -1;
                        TryCastSlot(world, commandHero, controlled, slots, slot, castPoint, mousePos, comboFlight, forMaster);
                    }
                    else if (!IsBaseBindHeld(heldBind, keyboard, mouse))
                    {
                        releaseAimSlot = -1;
                        releaseAimKeySlot = -1;
                    }
                }

                for (int keySlot = 0; keySlot < GameSettings.SlotCount; keySlot++)
                {
                    var bind = settings.GetSlotBind(keySlot);
                    if (!bind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (bind.UsesWheel) ConsumedWheelThisFrame = true;

                    int i = skillDisorient != null ? skillDisorient.SkillSlotForKey(keySlot) : keySlot;
                    if (skipWPress && i == 1) continue;
                    if (i < 0 || i >= slots.Count || slots[i] < 0) continue;
                    int index = slots[i];
                    if (HasDirectSlotInterceptModifier(controlled, i))
                    { TryCancelArmedOrder(); QueueCommandOrder(Order.Cast(index, castPoint).WithMaster(forMaster)); continue; }
                    if (!world.IsSlotVisible(controlled, index)) continue;

                    var active = world.ActiveForm(controlled, index);
                    if (active.IsPassiveFor(controlled)) continue;
                    if (TryOpenEnemyHeroPicker(world, commandHero, controlled, i, index, active)) continue;
                    bool needsAim = (active.AimOnHudClickFor(controlled) || active.RequiresUnitTargetFor(controlled))
                        && controlled.Casting != active
                        && !(active is IGrappleAnchorAbility activeGrapple && activeGrapple.IsGrappleActive(controlled));
                    var mode = settings.GetEffectiveSlotCastMode(i);

                    if (TryBeginVectorKeyHold(world, commandHero, controlled, slots, i, keySlot, index, active, bind, mode, comboFlight, forMaster, castPoint, mousePos, keyboard, mouse))
                        continue;

                    bool useHoldCharge = settings.HoldChargeRelease && mode != CastMode.Normal && !bind.UsesWheel
                        && active.SupportsHoldChargeRelease(controlled) && controlled.Casting != active;
                    if (useHoldCharge)
                    {
                        armedItemSlot = -1;
                        releaseAimItemSlot = -1;
                        releaseAimItemKeySlot = -1;
                        ClearHoldChargeState();
                        if (TryCastSlot(world, commandHero, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster))
                        {
                            holdChargeSlot = i;
                            holdChargeKeySlot = keySlot;
                            holdChargeAbilityIndex = index;
                            holdChargeForMaster = forMaster;
                        }
                    }
                    else if (needsAim && mode == CastMode.Normal)
                    {
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, commandHero, controlled, index, active, i))
                        {
                            ClearReadOnlyInspect();
                            armedSlot = armedSlot == i ? -1 : i;
                            armedItemSlot = -1;
                            releaseAimSlot = -1;
                            releaseAimKeySlot = -1;
                            releaseAimItemSlot = -1;
                            releaseAimItemKeySlot = -1;
                            attackArmed = false;
                            attackReleaseArmed = false;
                        }
                    }
                    else if (needsAim && mode == CastMode.QuickRelease && !bind.UsesWheel)
                    {
                        if ((!forMaster && comboFlight && i == 0) || ValidateSlotBeforeAim(world, commandHero, controlled, index, active, i))
                        {
                            if (bind.BaseWasReleasedThisFrame(keyboard, mouse) || !IsBaseBindHeld(bind, keyboard, mouse))
                            {
                                armedItemSlot = -1;
                                releaseAimItemSlot = -1;
                                releaseAimItemKeySlot = -1;
                                TryCastSlot(world, commandHero, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster);
                            }
                            else
                            {
                                ClearReadOnlyInspect();
                                releaseAimSlot = i;
                                releaseAimKeySlot = keySlot;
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
                        TryCastSlot(world, commandHero, controlled, slots, i, castPoint, mousePos, comboFlight, forMaster);
                    }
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
                    if (!itemBind.WasPressedThisFrame(keyboard, mouse)) continue;
                    if (itemBind.UsesWheel) ConsumedWheelThisFrame = true;
                    int actualItemSlot = itemDisorient != null ? itemDisorient.ItemSlotForKey(keySlot) : keySlot;
                    TriggerItemSlot(actualItemSlot, fromHudClick: false, castPoint, mousePos, itemBind, keySlot);
                }
            }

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
                && ((controlled.Casting != null && controlled.Casting.CanSteerCast)
                    || steeringActive
                    || (inRemoteCastGrace && remoteCastGraceSteerable));
            if (steeringCast)
                QueueCommandOrder(Order.Aim(point).WithMaster(forMaster), continuous: true);

            // Dedicated Ping keybind (works over world or minimap, even while dead or paused).
            if (world != null && own != null && hudAlive && !hud.LobbyBlocking && !hud.SuppressCombatInput && !hud.IsPingGestureActive)
            {
                var pingBind = settings.GetActionBind(ActionBinding.Ping);
                if (!pingBind.IsEmpty && pingBind.WasPressedThisFrame(keyboard, mouse))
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

            // Alt+LMB (quick/wheel ping) and Ctrl+Alt+LMB (instant Danger ping), works even while dead or paused.
            if (mouse.leftButton.wasPressedThisFrame && world != null && own != null && hudAlive
                && !hud.LobbyBlocking && !hud.SuppressCombatInput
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
                    if (hudAlive && world.Rounds.Duel.IsSelection && stallCam != null
                        && DuelZoneView.TryHitMerchantStall(stallCam.ScreenPointToRay(mousePos), world, own))
                    {
                        hud.OpenDuelMerchant();
                    }
                    else
                    {
                        int picked = SelectUnitUnderCursor(world, own, mousePos);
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
                        else if (picked >= 0)
                        {
                            SetInspectedUnit(picked);
                            var pickedUnit = world.GetUnit(picked);
                            if (views != null) views.FlashOrderRing(picked, isEnemy: pickedUnit != null && own != null && pickedUnit.Team != own.Team);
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
                bool rmbDown = mouse.rightButton.wasPressedThisFrame;
                bool rmbHeld = settings.AutoRepeatRightMouse && mouse.rightButton.isPressed
                    && !suppressRmbMoveUntilRelease && !steeringCast && !inRemoteCastGrace;
                if (rmbDown || rmbHeld)
                {
                    bool hadAim = armedSlot >= 0 || armedItemSlot >= 0 || releaseAimSlot >= 0
                        || releaseAimItemSlot >= 0 || attackArmed || attackReleaseArmed || aimingW >= 0 || IsVectorAiming;
                    if (rmbDown)
                    {
                        TryCancelArmedOrder();
                        if (hadAim && settings.RightClickCancelsAim)
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                    }
                    if (!suppressRmbMoveUntilRelease && (rmbDown || !IsVectorAiming))
                    {
                        if (rmbDown && !forMaster && TryInteractGroundZone(world, commandHero, point, mousePos, fromAttackMove: false))
                        {
                            suppressRmbMoveUntilRelease = true;
                            return;
                        }
                        int attackTargetId = rmbDown && !forMaster && (commandHero == null || !commandHero.IsDisarmed) ? EnemyAttackTargetUnderCursor(world, commandHero, mousePos) : -1;
                        if (attackTargetId >= 0)
                        {
                            QueueCommandOrder(Order.AttackUnit(attackTargetId, point));
                            if (views != null) views.FlashOrderRing(attackTargetId, isEnemy: true);
                            suppressRmbMoveUntilRelease = true;
                        }
                        else
                        {
                            int allyClickId = -1;
                            if (rmbDown && commandHero != null)
                            {
                                int hoveredRmb = HoverUnitUnderCursor(world, commandHero, mousePos);
                                if (hoveredRmb >= 0 && (controlled == null || hoveredRmb != controlled.Id)
                                    && world.GetUnit(hoveredRmb) is Unit rmbUnit && rmbUnit.Team == commandHero.Team)
                                    allyClickId = hoveredRmb;
                            }
                            if (rmbDown
                                || (point - lastHeldMovePoint).LengthSquared() >= 16f
                                || Time.unscaledTime >= nextHeldMoveSendTime)
                            {
                                lastHeldMovePoint = point;
                                nextHeldMoveSendTime = Time.unscaledTime + 0.05f;
                                QueueCommandOrder(Order.Move(point).WithMaster(forMaster), continuous: !rmbDown);
                            }
                            if (rmbDown)
                            {
                                if (allyClickId >= 0 && views != null)
                                    views.FlashOrderRing(allyClickId, isEnemy: false);
                                else if (hudAlive)
                                    hud.ShowGroundClick(point, GameHud.GroundClickKind.Move, 1f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                            else if (Time.unscaledTime >= nextHeldMovePulseTime)
                            {
                                if (hudAlive) hud.ShowGroundClick(point, GameHud.GroundClickKind.Move, 0.72f);
                                nextHeldMovePulseTime = Time.unscaledTime + HeldMovePulseInterval;
                            }
                        }
                    }
                }
            }
        }

        static bool TryFindFirstPersonAim(Unit unit, out IFirstPersonAimAbility fpAim)
        {
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IFirstPersonAimAbility fp && fp.IsFirstPersonActive(unit))
                    {
                        fpAim = fp;
                        return true;
                    }
                }
            }
            fpAim = null;
            return false;
        }

        Unit ResolveCommandHero(Simulation world)
        {
            if (world == null || net?.Client == null) return null;
            if (CanCommandInspected && CommandHeroId >= 0 && world.GetUnit(CommandHeroId) is Unit cmdHero)
                return cmdHero;
            return net.Client.OwnUnit;
        }

        Unit ResolveControlledUnit(Simulation world, Unit commandHero)
        {
            if (world == null || commandHero == null) return null;
            if (CanCommandInspected && inspectedUnitId >= 0 && world.GetUnit(inspectedUnitId) is Unit insp)
                return insp;
            return controllingMaster ? world.GetMaster(commandHero) ?? commandHero : commandHero;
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
            if (!forMaster && TryInteractGroundZone(world, commandHero, point, mousePos, fromAttackMove: true, allowAllyAttackMoveFallback: false))
                return;
            bool boostBlinkReady = !forMaster && (CombatBoostModifier.Of(commandHero)?.BlinkReady == true
                || TryGetAbilityAttackMoveBlinkRange(world, commandHero, out _)
                || TryFindGroundAttackAbility(world, commandHero, out _));
            int targetId = !forMaster && !boostBlinkReady ? EnemyAttackTargetUnderCursor(world, commandHero, mousePos) : -1;
            if (targetId >= 0)
            {
                QueueCommandOrder(Order.AttackUnit(targetId, point));
                if (views != null) views.FlashOrderRing(targetId, isEnemy: true);
                return;
            }
            if (!forMaster && !boostBlinkReady && !GameSettings.Current.GroundZoneInteractByAttackClick
                && TryInteractGroundZone(world, commandHero, point, mousePos, fromAttackMove: true, allowAllyAttackMoveFallback: true))
                return;
            QueueCommandOrder(Order.AttackMove(point).WithMaster(forMaster));
            if (hud != null) hud.ShowGroundClick(point, GameHud.GroundClickKind.AttackMove, 1.05f);
        }

        internal void ClickItemSlot(int slot) =>
            TriggerItemSlot(slot, fromHudClick: true, default, Vector2.zero, default, slot);

        void TriggerItemSlot(int slot, bool fromHudClick, System.Numerics.Vector2 point, Vector2 mousePos, InputBind bind, int keySlot)
        {
            var world = net != null ? net.Client?.World : null;
            var commandHero = ResolveCommandHero(world);
            if (world == null || commandHero == null || slot < 0 || slot >= ItemCatalog.MainSlotCount) return;
            var item = commandHero.Inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)) return;
            if (!commandHero.IsAlive) { NotifyRejected(-1, "ГЕРОЙ ПОГИБ"); return; }
            if (world.Rounds.Duel.IsPreFight) { NotifyRejected(-1, "ДО НАЧАЛА ДУЭЛИ"); return; }
            if (world.IsItemLockedInDuel(commandHero, item)) { NotifyRejected(-1, "ОТКЛЮЧЁН В ДУЭЛИ"); return; }
            if (item.Id == ItemId.DuelTagIn)
            {
                if (!world.Rounds.Duel.IsFighting || !world.IsBenchedInDuel(commandHero))
                {
                    NotifyRejected(-1, "ТОЛЬКО СОЮЗНИКУ В ДУЭЛИ");
                    return;
                }
            }
            else if (item.Id == ItemId.DuelSquashRain || item.Id == ItemId.DuelSquashSquad || item.Id == ItemId.DuelTomato)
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
                OpenContractPicker(commandHero, slot);
                return;
            }
            if (targetKind == ItemTargetKind.NoTarget)
            {
                armedItemSlot = -1;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                QueueCommandOrder(Order.UseItem(slot, point));
                return;
            }
            var mode = GameSettings.Current.GetEffectiveItemCastMode(slot);
            if (fromHudClick || mode == CastMode.Normal)
            {
                ClearReadOnlyInspect();
                armedItemSlot = armedItemSlot == slot ? -1 : slot;
                releaseAimItemSlot = -1;
                releaseAimItemKeySlot = -1;
                armedSlot = -1;
                releaseAimSlot = -1;
                releaseAimKeySlot = -1;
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
            float inputLead = RemoteInputLeadSeconds();
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id)
                || (!item.IsReady && (inputLead <= 0f || item.CooldownRemaining > inputLead))) return;
            var targetKind = ItemCatalog.TargetKindOf(item.Id);
            if (targetKind == ItemTargetKind.UnitEnemy)
            {
                int target = TargetUnderCursor(world, commandHero, mousePos, commandHero.Id);
                var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                if (unitTarget == null || !world.CanHitEnemy(commandHero, unitTarget, isDirect: true) || !world.IsVisibleTo(unitTarget, commandHero))
                {
                    NotifyRejected(-1, "НЕТ ЦЕЛИ");
                    return;
                }
                QueueCommandOrder(Order.UseItem(slot, point, target));
                if (views != null) views.FlashOrderRing(target, isEnemy: true);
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
            var slots = Loadouts.Slots(controlled.Loadout);
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return;
            int index = slots[slot];
            if (HasDirectSlotInterceptModifier(controlled, slot))
            { TryCancelArmedOrder(); QueueCommandOrder(Order.Cast(index, HasGroundCursor ? GroundCursor : controlled.Position).WithMaster(forMaster)); return; }
            if (!world.IsSlotVisible(controlled, index)) return;
            var active = world.ActiveForm(controlled, index);
            if (active.IsPassiveFor(controlled) || TryOpenProjectionPicker(commandHero, controlled, index, active)
                || TryOpenEnemyHeroPicker(world, commandHero, controlled, slot, index, active)) return;

            if (ValidateSlotBeforeAim(world, commandHero, controlled, index, active, slot))
            {
                if ((active.AimOnHudClickFor(controlled) || active.RequiresUnitTargetFor(controlled)) && controlled.Casting != active)
                {
                    ClearReadOnlyInspect();
                    armedSlot = armedSlot == slot ? -1 : slot;
                    releaseAimSlot = -1;
                    armedItemSlot = releaseAimItemSlot = -1;
                    attackArmed = attackReleaseArmed = false;
                    return;
                }
                armedSlot = -1;
                releaseAimSlot = -1;
                armedItemSlot = releaseAimItemSlot = -1;
                attackArmed = attackReleaseArmed = false;
                var originUnit = forMaster && controlled.MasterState == MasterState.Active ? controlled : commandHero;
                var aim = originUnit.Position + MasterCore.SafeForward(originUnit) * 200f;
                if (!forMaster && ZenitsuCombo.Of(commandHero)?.InFlight == true && slot == 0)
                    QueueCommandOrder(Order.CastLine(index, commandHero.Position, comboAngle));
                else
                    QueueCommandOrder(Order.Cast(index, aim).WithMaster(forMaster));
            }
        }

        bool TryCastSlot(Simulation world, Unit commandHero, Unit caster, System.Collections.Generic.IReadOnlyList<int> slots,
            int slot, System.Numerics.Vector2 point, Vector2 mousePos, bool comboFlight, bool forMaster)
        {
            if (slot < 0 || slot >= slots.Count || slots[slot] < 0) return false;
            int index = slots[slot];
            if (!world.IsSlotVisible(caster, index)) return false;

            var active = world.ActiveForm(caster, index);
            if (active.IsPassiveFor(caster) || TryOpenProjectionPicker(commandHero, caster, index, active)
                || TryOpenEnemyHeroPicker(world, commandHero, caster, slot, index, active)) return false;

            armedSlot = -1;
            releaseAimSlot = -1;
            attackArmed = false;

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

            if (!ValidateSlotBeforeAim(world, commandHero, caster, index, active, slot)) return false;

            if (active.RequiresUnitTargetFor(caster) && caster.Casting != active)
            {
                int target = TargetUnderCursorForAbility(world, commandHero, caster, active, mousePos);
                var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                if (unitTarget != null)
                {
                    if (active.IsValidTarget(world, caster, CastTarget.On(unitTarget)))
                    {
                        string validTargetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, commandHero, caster, active, unitTarget);
                        if (validTargetReason != null)
                        {
                            NotifyRejected(slot, validTargetReason);
                            return false;
                        }
                        float unitRange = active.UnitCastRangeFor(world, caster, unitTarget);
                        if (unitRange > 0f && caster.Kind == UnitKind.Master
                            && (caster.MasterState != MasterState.Active || active.CenterRangeOnOwnerHero))
                        {
                            var rangeHero = forMaster ? (world.GetMasterTargetHero(caster) ?? commandHero) : commandHero;
                            var origin = active.CenterRangeOnOwnerHero || caster.MasterState == MasterState.Parked
                                ? rangeHero.Position
                                : caster.Position;
                            if (System.Numerics.Vector2.DistanceSquared(origin, unitTarget.Position) > unitRange * unitRange)
                            {
                                NotifyRejected(slot, "СЛИШКОМ ДАЛЕКО");
                                return false;
                            }
                        }
                        QueueCommandOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                        if (views != null) views.FlashOrderRing(target, isEnemy: unitTarget.Team != commandHero.Team);
                        return true;
                    }
                    string targetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, commandHero, caster, active, unitTarget);
                    if (targetReason != null)
                    {
                        NotifyRejected(slot, targetReason);
                        return false;
                    }
                }
                if (active.AllowsPointTarget(caster))
                {
                    QueueCommandOrder(Order.Cast(index, point).WithMaster(forMaster));
                    return true;
                }
                NotifyRejected(slot, "НЕТ ЦЕЛИ");
                return false;
            }

            if (active.AllowsOptionalUnitTarget(caster) && caster.Casting != active)
            {
                int target = TargetUnderCursor(world, commandHero, mousePos, forMaster ? -1 : caster.Id);
                var unitTarget = target >= 0 ? world.GetUnit(target) : null;
                float range = active.OptionalUnitTargetRangeFor(caster);
                var rangeHero = forMaster ? (world.GetMasterTargetHero(caster) ?? commandHero) : commandHero;
                var origin = active.CenterRangeOnOwnerHero || (forMaster && caster.MasterState == MasterState.Parked) ? rangeHero.Position : caster.Position;
                if (unitTarget != null && active.IsValidTarget(world, caster, CastTarget.On(unitTarget))
                    && (unitTarget.Team == caster.Team || range <= 0f || System.Numerics.Vector2.Distance(origin, unitTarget.Position) <= range))
                {
                    string targetReason = AbilityVisual.For(active)?.TargetRejectReason?.Invoke(world, commandHero, caster, active, unitTarget);
                    if (targetReason != null)
                    {
                        NotifyRejected(slot, targetReason);
                        return false;
                    }
                    QueueCommandOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                    if (views != null) views.FlashOrderRing(target, isEnemy: unitTarget.Team != commandHero.Team);
                    return true;
                }
            }

            if (active is IGrappleAnchorAbility grapple)
                return TryCastGrappleAbility(world, caster, slot, index, grapple, point, mousePos, forMaster);

            if (active is ISurfaceAnchorAbility surfaceAnchor)
                return TryCastSurfaceAnchorAbility(world, caster, index, surfaceAnchor, point, mousePos, forMaster);

            if (active is IPriorityAirPointAbility airPoint && airPoint.IsAirPointTargetEnabled(caster))
                point = ResolvePriorityAirPointAim(world, caster, airPoint, mousePos, point);

            QueueCommandOrder(Order.Cast(index, point).WithMaster(forMaster));
            return true;
        }

        void OnDisable()
        {
            if (net != null) net.BeforeNetworkTick -= OnBeforeNetworkTick;
            lastInputSampleFrame = -1;
            ResetFirstPersonMoveState();
            ClearTransientStateOnDisable();
        }
    }
}
