using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    public sealed partial class PlayerInput
    {
        struct TriadLegsDelayedSample
        {
            public float Time;
            public bool WantMove;
            public System.Numerics.Vector2 Dir;
        }

        const int TriadLegsDelayCapacity = 256;
        const float TriadLegsSampleInterval = 0.008f;
        const float TriadLegsDelaySeconds = 0.38f;
        const float TriadLegsCoastSeconds = 0.24f;
        const float TriadLegsTurnRateRad = 2.5f;
        const float TriadLegsVeerAmplitudeRad = 0.30f;

        TriadRole lastTriadRole = TriadRole.None;
        int lastTriadActorId = -1;
        System.Numerics.Vector2 lastTriadAimPoint;
        int lastTriadAimTarget = -2;
        float nextTriadAimSendTime;
        bool triadLegsWasMoving;
        System.Numerics.Vector2 lastTriadLegsMoveDir;
        float triadLegsAttackGraceUntil;
        readonly TriadLegsDelayedSample[] triadLegsDelayBuf = new TriadLegsDelayedSample[TriadLegsDelayCapacity];
        int triadLegsDelayHead;
        int triadLegsDelayCount;
        float triadLegsLastSampleTime = -10f;
        bool triadLegsBrokenActive;
        System.Numerics.Vector2 triadLegsSteeredDir;
        float triadLegsCoastUntil;
        bool hasSentTriadCam;
        System.Numerics.Vector2 lastTriadCamFocus;
        int lastTriadCamZoom = -1;
        bool lastTriadCamLocked;
        float nextTriadCamSendTime;

        public TriadRole LocalTriadRole { get; private set; }
        public int LocalTriadActorHeroId { get; private set; } = -1;
        internal bool IsTriadLegsMoveActive => LocalTriadRole == TriadRole.Legs && !IsCommandingMaster;
        internal bool IsTriadCameraFollower => LocalTriadRole == TriadRole.Legs;
        internal bool IsTriadHandsScopeActive => LocalTriadRole == TriadRole.Hands && followCam != null && followCam.IsTriadHandsScopeActive;
        internal float TriadHandsScopeZoomPercent => followCam != null ? followCam.TriadHandsScopeZoomPercent : 72f;
        internal bool TriadHandsScopeTargetLocked { get; private set; }

        internal bool IsTriadOwnCursorHidden(Simulation world, bool hudAlive) =>
            world != null && world.Rounds.Duel.IsTriadArena
            && (LocalTriadRole == TriadRole.Head || LocalTriadRole == TriadRole.Legs)
            && Application.isFocused && !VfxPlayer.Paused
            && !(hudAlive && (hud.LobbyBlocking || hud.SuppressCombatInput || hud.FreeCursorActive));

        void ResolveTriadCursorScreenPos(Simulation world, Mouse mouse, bool hudAlive, out Vector2 mousePos, out bool forceOverWorld)
        {
            bool scopeLocked = world != null && world.Rounds.Duel.IsTriadArena
                && LocalTriadRole == TriadRole.Hands
                && Application.isFocused && !VfxPlayer.Paused
                && !(hudAlive && (hud.FreeCursorActive || hud.LobbyBlocking || hud.SuppressCombatInput));
            if (scopeLocked)
            {
                mousePos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                forceOverWorld = true;
                return;
            }
            mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            forceOverWorld = false;
        }

        void ResetTriadLegsMoveState()
        {
            triadLegsWasMoving = false;
            lastTriadLegsMoveDir = default;
            triadLegsAttackGraceUntil = 0f;
            ResetTriadLegsMalfunctionBuffer();
            triadLegsBrokenActive = false;
        }

        void ResetTriadLegsMalfunctionBuffer()
        {
            triadLegsDelayHead = 0;
            triadLegsDelayCount = 0;
            triadLegsLastSampleTime = -10f;
            triadLegsSteeredDir = default;
            triadLegsCoastUntil = 0f;
        }

        internal bool IsTriadHeadConcussed(Simulation world, Unit hero)
        {
            if (world == null || !world.Rounds.Duel.IsTriadArena || LocalTriadRole != TriadRole.Head)
                return false;
            int team = hero != null ? hero.Team : -1;
            return (team == 0 || team == 1)
                && world.Rounds.Duel.HasTriadMalfunction(team, TriadMalfunction.HeadConcussed);
        }

        internal int ResolveTriadHeadSkillSlotForKey(Simulation world, Unit commandHero, bool forMaster, int keySlot)
        {
            if (!forMaster && IsTriadHeadConcussed(world, commandHero))
            {
                int team = commandHero.Team;
                return DuelState.TriadHeadSkillSlotForKey(team, world.Rounds.Duel.TriadHeadScrambleSeqOf(team), keySlot);
            }
            return keySlot;
        }

        internal int ResolveTriadHeadSkillKeyForSlot(Simulation world, Unit commandHero, bool forMaster, int actualSlot)
        {
            if (!forMaster && IsTriadHeadConcussed(world, commandHero))
            {
                int team = commandHero.Team;
                return DuelState.TriadHeadSkillKeyForSlot(team, world.Rounds.Duel.TriadHeadScrambleSeqOf(team), actualSlot);
            }
            return actualSlot;
        }

        void ResetTriadHeadCameraState()
        {
            hasSentTriadCam = false;
            lastTriadCamFocus = default;
            lastTriadCamZoom = -1;
            lastTriadCamLocked = false;
            nextTriadCamSendTime = 0f;
        }

        internal static bool IsTriadLegsMoveKey(Key key) =>
            key == Key.W || key == Key.A || key == Key.S || key == Key.D
            || key == Key.UpArrow || key == Key.DownArrow || key == Key.LeftArrow || key == Key.RightArrow;

        internal static bool IsTriadLegsMoveBind(InputBind bind) =>
            !bind.IsEmpty
            && bind.Mouse == BindMouseButton.None
            && !bind.Ctrl && !bind.Alt && !bind.Shift
            && IsTriadLegsMoveKey(bind.Key);

        bool TrySyncTriadCommandSelection(
            Simulation world, Unit own, Unit inspectedUnit, bool canCommandForeign,
            out Unit commandHero, out Unit controlled)
        {
            commandHero = null;
            controlled = null;
            Unit actorHero = own;
            if (canCommandForeign)
                actorHero = inspectedUnit.Kind == UnitKind.Master ? (world.GetHero(inspectedUnit) ?? own) : inspectedUnit;

            if (world == null || !world.Rounds.Duel.IsTriadArena
                || actorHero == null || (actorHero.Team != 0 && actorHero.Team != 1))
            {
                LocalTriadRole = TriadRole.None;
                LocalTriadActorHeroId = -1;
                ResetTriadLegsMoveState();
                ResetTriadHeadCameraState();
                return false;
            }

            var role = world.GetTriadRole(actorHero);
            var triadDuelist = world.GetTriadControlledHero(actorHero) ?? actorHero;
            var triadMaster = world.GetTriadControlledMaster(actorHero);
            LocalTriadRole = role;
            LocalTriadActorHeroId = actorHero.Id;
            commandHero = triadDuelist;
            bool useMaster = role == TriadRole.Hands && triadMaster != null
                && (controllingMaster || (canCommandForeign && inspectedUnit?.Kind == UnitKind.Master));
            controlled = useMaster ? triadMaster : triadDuelist;
            CanCommandInspected = canCommandForeign;
            CommandHeroId = actorHero.Id;
            IsCommandingMaster = controlled != null && controlled.Kind == UnitKind.Master;
            if (net != null) net.SelectedTestUnitId = canCommandForeign ? CommandHeroId : -1;
            return true;
        }

        void SyncDuelPhaseControlState(Simulation world, Unit own, Unit master, bool roundsEnabled)
        {
            var curDuelPhase = roundsEnabled ? world.Rounds.Duel.Phase : DuelPhase.Inactive;
            if (curDuelPhase != lastDuelPhase)
            {
                var prevDuelPhase = lastDuelPhase;
                lastDuelPhase = curDuelPhase;
                if ((curDuelPhase == DuelPhase.Intro || curDuelPhase == DuelPhase.Fighting) && own != null && world != null)
                {
                    if (world.Rounds.Duel.IsTriad)
                    {
                        var ownRole = world.GetTriadRole(own);
                        var triadMaster = world.GetTriadControlledMaster(own);
                        bool handsDefaultMaster = ownRole == TriadRole.Hands && triadMaster != null && !MasterCore.IsPermanentlyDead(triadMaster);
                        if (!(prevDuelPhase == DuelPhase.Intro && curDuelPhase == DuelPhase.Fighting))
                            SetControllingMaster(handsDefaultMaster);
                    }
                    else if (world.Rounds.Duel.IsDuelist(own))
                    {
                        if (!(prevDuelPhase == DuelPhase.Intro && curDuelPhase == DuelPhase.Fighting))
                            SetControllingMaster(false);
                    }
                    else if (world.IsBenchedInDuel(own) && !world.IsInVoidTrial(own) && master != null && !MasterCore.IsPermanentlyDead(master))
                    {
                        SetControllingMaster(true);
                    }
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
                else if (curDuelPhase == DuelPhase.Fighting && own != null && world != null && !world.Rounds.Duel.IsTriad && world.IsBenchedInDuel(own) && !world.IsInVoidTrial(own) && master != null && !MasterCore.IsPermanentlyDead(master))
                    SetControllingMaster(true);
            }
        }

        bool SyncTriadArenaMasterState(Simulation world, Unit own, ref Unit master)
        {
            bool inTriadArenaNow = world != null && world.Rounds.Duel.IsTriadArena
                && own != null && (own.Team == 0 || own.Team == 1);
            if (!inTriadArenaNow)
            {
                lastTriadRole = TriadRole.None;
                lastTriadActorId = -1;
                ResetTriadLegsMoveState();
                ResetTriadHeadCameraState();
                return false;
            }

            SyncCommandSelectionState(world, own, master, out _, out _);
            var actorUnit = world.GetUnit(LocalTriadActorHeroId) ?? own;
            var triadMaster = world.GetTriadControlledMaster(actorUnit);
            if (LocalTriadActorHeroId != lastTriadActorId || LocalTriadRole != lastTriadRole)
            {
                lastTriadActorId = LocalTriadActorHeroId;
                lastTriadRole = LocalTriadRole;
                ResetTriadLegsMoveState();
                ResetTriadHeadCameraState();
                bool shouldMaster = LocalTriadRole == TriadRole.Hands && triadMaster != null
                    && !MasterCore.IsPermanentlyDead(triadMaster);
                if (controllingMaster != shouldMaster)
                {
                    controllingMaster = shouldMaster;
                    ClearAimAndHoverState();
                }
            }
            if (LocalTriadRole != TriadRole.Hands || triadMaster == null || MasterCore.IsExecutionLocked(triadMaster))
                controllingMaster = false;
            master = triadMaster;
            return true;
        }

        void HandleTriadSelectHeroBind(Simulation world, Unit own)
        {
            var triadDuelist = world.GetTriadControlledHero(own);
            if (controllingMaster)
            {
                controllingMaster = false;
                ClearAimAndHoverState();
            }
            else if (triadDuelist != null && views != null && followCam != null
                && views.Drawn(triadDuelist.Id, out _) is Transform tdTr && tdTr != null)
            {
                followCam.CenterOn(tdTr.position);
            }
            if (views != null && triadDuelist != null) views.FlashOrderRing(triadDuelist.Id, isEnemy: false);
        }

        void HandleTriadSelectMasterBind(Simulation world, Unit own, Unit master)
        {
            if (!controllingMaster)
            {
                controllingMaster = true;
                ClearAimAndHoverState();
            }
            else if (master.MasterState == MasterState.Active && views != null && followCam != null
                && views.Drawn(master.Id, out _) is Transform mTr && mTr != null)
            {
                followCam.CenterOn(mTr.position);
            }
            else if (world.GetTriadControlledHero(own) is Unit td && views != null && followCam != null
                && views.Drawn(td.Id, out _) is Transform tdTr && tdTr != null)
            {
                followCam.CenterOn(tdTr.position);
            }
        }

        void StreamTriadHandsCursor(Simulation world, Unit commandHero, System.Numerics.Vector2 point, Vector2 mousePos, bool forMaster)
        {
            int triadHoverId = HoverUnitUnderCursor(world, commandHero, mousePos);
            if ((point - lastTriadAimPoint).LengthSquared() >= 16f
                || triadHoverId != lastTriadAimTarget
                || Time.unscaledTime >= nextTriadAimSendTime)
            {
                lastTriadAimPoint = point;
                lastTriadAimTarget = triadHoverId;
                nextTriadAimSendTime = Time.unscaledTime + 0.05f;
                QueueCommandOrder(Order.Aim(point, triadHoverId).WithMaster(forMaster), continuous: true);
            }
        }

        void StreamTriadHeadCamera(Simulation world, bool hudBlocking)
        {
            if (world == null || !world.Rounds.Duel.IsTriadArena || LocalTriadRole != TriadRole.Head)
            {
                ResetTriadHeadCameraState();
                return;
            }
            if (world.IsSimulationPaused || hudBlocking || followCam == null) return;
            if (!followCam.TryGetTriadHeadCameraState(out var focusWorld, out int zoomPercent, out bool lockedOnHero))
                return;

            var focusSim = WorldScale.ToSim(focusWorld);
            bool changed = !hasSentTriadCam
                || lockedOnHero != lastTriadCamLocked
                || zoomPercent != lastTriadCamZoom
                || (!lockedOnHero && (focusSim - lastTriadCamFocus).LengthSquared() >= 16f)
                || Time.unscaledTime >= nextTriadCamSendTime;
            if (!changed) return;

            hasSentTriadCam = true;
            lastTriadCamFocus = focusSim;
            lastTriadCamZoom = zoomPercent;
            lastTriadCamLocked = lockedOnHero;
            nextTriadCamSendTime = Time.unscaledTime + (lockedOnHero ? 0.12f : 0.05f);
            QueueCommandOrder(Order.TriadCamera(focusSim, zoomPercent, lockedOnHero), continuous: true);
        }

        bool IsTriadStopAllowed(Simulation world, bool forMaster) =>
            !world.Rounds.Duel.IsTriadArena
            || LocalTriadRole == TriadRole.Head
            || LocalTriadRole == TriadRole.Legs
            || (LocalTriadRole == TriadRole.Hands && forMaster);

        bool IsTriadAttackMoveAllowed(Simulation world, Unit controlled, bool forMaster) =>
            !world.Rounds.Duel.IsTriadArena
            || (LocalTriadRole == TriadRole.Legs && !forMaster)
            || (LocalTriadRole == TriadRole.Hands && forMaster && controlled.MasterIsLenCat);

        bool IsTriadRmbBlocked(Simulation world, Unit controlled, bool forMaster) =>
            world.Rounds.Duel.IsTriadArena
            && !((LocalTriadRole == TriadRole.Legs && !forMaster)
                || (LocalTriadRole == TriadRole.Hands && forMaster && controlled.MasterState == MasterState.Active));

        void ResolveTopDownMoveBasis(out System.Numerics.Vector2 right2, out System.Numerics.Vector2 fwd2)
        {
            var activeCam = cam != null ? cam : HudChrome.MainCamera;
            if (activeCam == null)
            {
                right2 = new System.Numerics.Vector2(1f, 0f);
                fwd2 = new System.Numerics.Vector2(0f, 1f);
                return;
            }
            Vector3 right3 = activeCam.transform.right;
            right3.y = 0f;
            if (right3.sqrMagnitude < 1e-6f) right3 = Vector3.right;
            else right3.Normalize();

            Vector3 fwd3 = activeCam.transform.up;
            fwd3.y = 0f;
            if (fwd3.sqrMagnitude < 1e-6f)
            {
                fwd3 = activeCam.transform.forward;
                fwd3.y = 0f;
                if (fwd3.sqrMagnitude < 1e-6f) fwd3 = Vector3.forward;
                else fwd3.Normalize();
            }
            else
            {
                fwd3.Normalize();
            }

            right2 = new System.Numerics.Vector2(right3.x, right3.z);
            fwd2 = new System.Numerics.Vector2(fwd3.x, fwd3.z);
        }

        void SampleTriadLegsKeyboardMove(Simulation world, Unit commandHero, Keyboard keyboard, bool combatActive)
        {
            if (world == null || !world.Rounds.Duel.IsTriadFighting || !IsTriadLegsMoveActive
                || commandHero == null || !commandHero.IsAlive)
            {
                ResetTriadLegsMoveState();
                return;
            }

            if (!combatActive || !Application.isFocused || keyboard == null)
            {
                if (triadLegsWasMoving)
                {
                    triadLegsWasMoving = false;
                    triadLegsAttackGraceUntil = 0f;
                    if (!world.IsSimulationPaused)
                        QueueCommandOrder(Order.Stop());
                }
                return;
            }

            bool holdUp = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
            bool holdDown = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
            bool holdLeft = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool holdRight = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;

            bool freshPress = keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame
                || keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                || keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame
                || keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;

            float fwdAxis = (holdUp ? 1f : 0f) - (holdDown ? 1f : 0f);
            float rightAxis = (holdRight ? 1f : 0f) - (holdLeft ? 1f : 0f);
            bool wantMove = Mathf.Abs(fwdAxis) > 0.01f || Mathf.Abs(rightAxis) > 0.01f;

            bool legsBroken = (commandHero.Team == 0 || commandHero.Team == 1)
                && world.Rounds.Duel.HasTriadMalfunction(commandHero.Team, TriadMalfunction.LegsControlsBroken);
            if (legsBroken != triadLegsBrokenActive)
            {
                triadLegsBrokenActive = legsBroken;
                ResetTriadLegsMalfunctionBuffer();
            }

            if (legsBroken)
            {
                float now = Time.unscaledTime;
                System.Numerics.Vector2 invertedDir = default;
                if (wantMove)
                {
                    ResolveTopDownMoveBasis(out var right2, out var fwd2);
                    invertedDir = System.Numerics.Vector2.Normalize(fwd2 * (-fwdAxis) + right2 * (-rightAxis));
                }

                // Buffer player WASD inputs and replay them 0.38 s later, inverted, with sluggish rudder steering & drunken drift.
                if (triadLegsDelayCount == 0 || freshPress || now - triadLegsLastSampleTime >= TriadLegsSampleInterval)
                {
                    triadLegsDelayBuf[triadLegsDelayHead] = new TriadLegsDelayedSample
                    {
                        Time = now,
                        WantMove = wantMove,
                        Dir = invertedDir,
                    };
                    triadLegsDelayHead = (triadLegsDelayHead + 1) % TriadLegsDelayCapacity;
                    if (triadLegsDelayCount < TriadLegsDelayCapacity) triadLegsDelayCount++;
                    triadLegsLastSampleTime = now;
                }

                bool delayedWant = false;
                System.Numerics.Vector2 delayedDir = default;
                float cutoff = now - TriadLegsDelaySeconds;
                for (int k = 0; k < triadLegsDelayCount; k++)
                {
                    int idx = (triadLegsDelayHead - 1 - k + TriadLegsDelayCapacity) % TriadLegsDelayCapacity;
                    if (triadLegsDelayBuf[idx].Time <= cutoff)
                    {
                        delayedWant = triadLegsDelayBuf[idx].WantMove;
                        delayedDir = triadLegsDelayBuf[idx].Dir;
                        break;
                    }
                }

                if (delayedWant && delayedDir.LengthSquared() > 0.01f)
                {
                    triadLegsCoastUntil = now + TriadLegsCoastSeconds;
                    float veer = Mathf.Sin(now * 4.1f) * TriadLegsVeerAmplitudeRad
                        + Mathf.Sin(now * 1.9f + 1.1f) * 0.14f;
                    float cs = Mathf.Cos(veer);
                    float sn = Mathf.Sin(veer);
                    var targetDir = new System.Numerics.Vector2(
                        delayedDir.X * cs - delayedDir.Y * sn,
                        delayedDir.X * sn + delayedDir.Y * cs);

                    if (triadLegsSteeredDir.LengthSquared() < 0.01f)
                    {
                        triadLegsSteeredDir = targetDir;
                    }
                    else
                    {
                        float curAng = Mathf.Atan2(triadLegsSteeredDir.Y, triadLegsSteeredDir.X);
                        float tgtAng = Mathf.Atan2(targetDir.Y, targetDir.X);
                        float maxDelta = TriadLegsTurnRateRad * Mathf.Clamp(Time.unscaledDeltaTime, 0.002f, 0.05f);
                        float nextAng = curAng + Mathf.Clamp(Mathf.DeltaAngle(curAng * Mathf.Rad2Deg, tgtAng * Mathf.Rad2Deg) * Mathf.Deg2Rad, -maxDelta, maxDelta);
                        triadLegsSteeredDir = new System.Numerics.Vector2(Mathf.Cos(nextAng), Mathf.Sin(nextAng));
                    }

                    if (commandHero.AttackSwingRemaining > 0f && Time.unscaledTime < triadLegsAttackGraceUntil)
                    {
                        triadLegsWasMoving = true;
                        return;
                    }
                    bool startedOrChanged = !triadLegsWasMoving
                        || (triadLegsSteeredDir - lastTriadLegsMoveDir).LengthSquared() > 0.002f;
                    lastTriadLegsMoveDir = triadLegsSteeredDir;
                    triadLegsWasMoving = true;
                    QueueCommandOrder(Order.MoveDirection(triadLegsSteeredDir), continuous: !startedOrChanged);
                }
                else if (now < triadLegsCoastUntil && triadLegsSteeredDir.LengthSquared() > 0.01f)
                {
                    if (commandHero.AttackSwingRemaining <= 0f)
                    {
                        lastTriadLegsMoveDir = triadLegsSteeredDir;
                        triadLegsWasMoving = true;
                        QueueCommandOrder(Order.MoveDirection(triadLegsSteeredDir), continuous: true);
                    }
                }
                else if (triadLegsWasMoving)
                {
                    triadLegsWasMoving = false;
                    triadLegsSteeredDir = default;
                    if (commandHero.AttackSwingRemaining <= 0f && Time.unscaledTime >= triadLegsAttackGraceUntil)
                        QueueCommandOrder(Order.Stop());
                }
                return;
            }

            if (freshPress)
                triadLegsAttackGraceUntil = 0f;

            bool inAttackSwing = !freshPress && (Time.unscaledTime < triadLegsAttackGraceUntil || commandHero.AttackSwingRemaining > 0f);
            if (wantMove)
            {
                if (inAttackSwing)
                {
                    triadLegsWasMoving = true;
                    return;
                }
                ResolveTopDownMoveBasis(out var right2, out var fwd2);
                var moveDir = System.Numerics.Vector2.Normalize(fwd2 * fwdAxis + right2 * rightAxis);
                bool startedOrChanged = !triadLegsWasMoving || freshPress
                    || (moveDir - lastTriadLegsMoveDir).LengthSquared() > 0.002f;
                lastTriadLegsMoveDir = moveDir;
                triadLegsWasMoving = true;
                QueueCommandOrder(Order.MoveDirection(moveDir), continuous: !startedOrChanged);
            }
            else if (triadLegsWasMoving)
            {
                triadLegsWasMoving = false;
                if (commandHero.AttackSwingRemaining <= 0f && Time.unscaledTime >= triadLegsAttackGraceUntil)
                    QueueCommandOrder(Order.Stop());
            }
        }

        void HandleTriadLegsRmbClick(Simulation world, Unit rmbActor, System.Numerics.Vector2 point, Vector2 mousePos, bool hudAlive)
        {
            ResolveTriadLegsAim(world, rmbActor, point, out var handsPt, out var handsScreenPos);
            if (TryInteractGroundZone(world, rmbActor, handsPt, handsScreenPos, fromAttackMove: false)
                || TryInteractGroundZone(world, rmbActor, handsPt, handsScreenPos, fromAttackMove: true, allowAllyAttackMoveFallback: false))
                return;

            bool boostBlinkReady = TryGetAbilityAttackMoveBlinkRange(world, rmbActor, out _)
                || TryFindGroundAttackAbility(world, rmbActor, out _);
            if (boostBlinkReady)
            {
                QueueCommandOrder(Order.AttackMove(handsPt));
                ShowPointerClick(handsScreenPos, handsPt, GameHud.GroundClickKind.AttackMove, 1.05f);
                return;
            }

            int attackTargetId = ResolveTriadLegsAttackTarget(world, rmbActor, handsPt);
            if (attackTargetId >= 0)
            {
                QueueCommandOrder(Order.AttackUnit(attackTargetId, handsPt));
                triadLegsAttackGraceUntil = Time.unscaledTime + Mathf.Max(0.12f, RemoteInputLeadSeconds() + 0.06f);
                if (views != null) views.FlashOrderRing(attackTargetId, isEnemy: true);
                if (hudAlive && hud.cursorIllusions.Active)
                    ShowPointerClick(handsScreenPos, handsPt, GameHud.GroundClickKind.AttackMove, 1f);
            }
        }

        void ResolveTriadLegsAim(Simulation world, Unit actor, System.Numerics.Vector2 fallbackPoint,
            out System.Numerics.Vector2 handsPt, out Vector2 handsScreenPos)
        {
            var duel = world?.Rounds.Duel;
            int team = actor != null ? actor.Team : -1;
            handsPt = duel != null && (team == 0 || team == 1) && duel.HasTriadCursorOf(team)
                ? duel.TriadCursorOf(team)
                : (actor != null ? actor.Position : fallbackPoint);
            handsScreenPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (cam != null)
            {
                var sp = cam.WorldToScreenPoint(WorldScale.ToWorld(handsPt));
                if (sp.z > 0f) handsScreenPos = new Vector2(sp.x, sp.y);
            }
        }

        int ResolveTriadLegsAttackTarget(Simulation world, Unit actor, System.Numerics.Vector2 handsPt)
        {
            if (world == null || actor == null || actor.IsDisarmed) return -1;
            var duel = world.Rounds.Duel;
            int team = actor.Team;
            if (team == 0 || team == 1)
            {
                int hoverId = duel.TriadHoverTargetOf(team);
                if (hoverId >= 0 && world.GetUnit(hoverId) is Unit hov && hov.IsAlive
                    && actor.IsSkillOpponent(hov) && world.IsVisibleTo(hov, actor))
                    return hov.Id;
            }

            float snapR2 = DuelState.TriadCursorTargetSnapRadius * DuelState.TriadCursorTargetSnapRadius;
            float baseReach = Simulation.WardAttackRange;
            for (int a = 0; a < actor.Abilities.Count; a++)
            {
                if (actor.Abilities[a] is IRangedBasicAttackAbility rp && rp.IsRangedBasicAttackActive(actor))
                {
                    baseReach = Mathf.Max(baseReach, rp.BasicAttackRange(actor));
                    break;
                }
            }
            float meleeR = baseReach + 150f;
            float meleeR2 = meleeR * meleeR;
            int bestScopeId = -1;
            float bestScopeD2 = float.PositiveInfinity;
            int bestNearId = -1;
            float bestNearD2 = float.PositiveInfinity;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || !actor.IsSkillOpponent(u) || !world.IsVisibleTo(u, actor))
                    continue;
                float dScope2 = System.Numerics.Vector2.DistanceSquared(u.Position, handsPt);
                if (dScope2 <= snapR2 && dScope2 < bestScopeD2)
                {
                    bestScopeD2 = dScope2;
                    bestScopeId = u.Id;
                }
                float dNear2 = System.Numerics.Vector2.DistanceSquared(u.Position, actor.Position);
                if (dNear2 <= meleeR2 && dNear2 < bestNearD2)
                {
                    bestNearD2 = dNear2;
                    bestNearId = u.Id;
                }
            }
            return bestScopeId >= 0 ? bestScopeId : bestNearId;
        }

        bool TryResolveTriadCommandBookTarget(
            Simulation world, Unit commandHero, Unit caster, Ability active, ICommandBookAbility cmdBook,
            int slot, System.Numerics.Vector2 point, out Unit resolvedTarget)
        {
            resolvedTarget = null;
            if (cmdBook.CastsAroundOwner(caster))
            {
                if (!cmdBook.HasAnyAreaTargetInRange(world, caster))
                {
                    if (cmdBook.HasAnyAreaEnemyOnCooldownInRange(world, caster, out float minCd))
                        NotifyRejected(slot, $"КД НА ЦЕЛЬ ({minCd:0.0} с)");
                    else
                        NotifyRejected(slot, "НЕТ ЦЕЛЕЙ В РАДИУСЕ");
                    return false;
                }
                return true;
            }
            int hId = world.ResolveTriadCastTargetId(caster, active, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team));
            var hTarget = hId >= 0 ? world.GetUnit(hId) : null;
            if (hTarget == null || !active.IsValidTarget(world, caster, CastTarget.On(hTarget)))
            {
                NotifyRejected(slot, "НЕТ ЦЕЛИ У РУК");
                return false;
            }
            resolvedTarget = hTarget;
            return true;
        }

        bool TryCastTriadOptionalUnitTarget(
            Simulation world, Unit commandHero, Unit caster, Unit anchorHero, Ability active,
            int index, System.Numerics.Vector2 point, bool forMaster)
        {
            int target = world.ResolveTriadCastTargetId(caster, active, point, world.Rounds.Duel.TriadHoverTargetOf(commandHero.Team));
            var unitTarget = target >= 0 ? world.GetUnit(target) : null;
            float range = active.RangeHintFor(caster);
            var rangeHero = anchorHero ?? commandHero;
            var origin = active.CenterRangeOnOwnerHero || (forMaster && caster.MasterState == MasterState.Parked) ? rangeHero.Position : caster.Position;
            if (unitTarget != null && active.IsValidTarget(world, caster, CastTarget.On(unitTarget))
                && (!caster.IsSkillOpponent(unitTarget) || range <= 0f || System.Numerics.Vector2.Distance(origin, unitTarget.Position) <= range))
            {
                QueueCommandOrder(Order.CastOn(index, target, point).WithMaster(forMaster));
                if (views != null) views.FlashOrderRing(target, isEnemy: commandHero.IsSkillOpponent(unitTarget));
                return true;
            }
            return false;
        }
    }
}
