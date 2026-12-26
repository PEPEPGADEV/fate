using System.Numerics;

namespace Fbt.Core
{
    public enum OrderKind : byte
    {
        None,
        Move,
        Cast,
        AttackMove,
        UseItem,
        Stop,
        Aim,
        Interact,
        ReleaseCast,
        WeaponSwitch,
        QteInput,
        DrawStroke,
        RemoveZone,
    }

    // One player command, as data: it can be sent over the network and replayed.
    public readonly struct Order
    {
        public readonly OrderKind Kind;
        public readonly Vector2 Point;
        public readonly int AbilityIndex;
        // A stable unit id travels with targeted casts.
        public readonly int TargetUnitId;
        // The combo line keeps its wheel-selected world angle through replay.
        public readonly float Angle;
        // Routes this command to the hero's paired Master support unit.
        public readonly bool ForMaster;
        // Routes this command to the player's active controllable companion unit (e.g. Dark Sakura's Corrupted Servant).
        public readonly bool ForCompanion;
        // When set (user setting: cancel actions only via Stop), this order must not cancel an active cast or dash.
        public readonly bool NoCancel;
        // When set on a Cast order, carries a two-leg vector-targeted angle (e.g. obstacle ricochet).
        public readonly bool IsVector;

        public Order(OrderKind kind, Vector2 point, int abilityIndex, int targetUnitId = -1, float angle = 0f, bool forMaster = false, bool noCancel = false, bool isVector = false, bool forCompanion = false)
        {
            Kind = kind;
            Point = point;
            AbilityIndex = abilityIndex;
            TargetUnitId = targetUnitId;
            Angle = angle;
            ForMaster = forMaster && !forCompanion && kind != OrderKind.None;
            ForCompanion = forCompanion && !forMaster && kind != OrderKind.None;
            NoCancel = noCancel && kind != OrderKind.None && kind != OrderKind.Stop;
            IsVector = isVector && kind == OrderKind.Cast;
        }

        public static Order None => default;
        public static Order Move(Vector2 point) => new Order(OrderKind.Move, point, -1);
        /// <summary>Direct directional movement (e.g. Triad Legs WASD/arrows): <see cref="Point"/> is the desired movement direction.</summary>
        public static Order MoveDirection(Vector2 direction) => new Order(OrderKind.Move, direction, 8);
        /// <summary>First-person direct movement carrying camera yaw in <see cref="Angle"/> (AbilityIndex: 1=walk, 2=jump, 5=crouch, 6=sprint).</summary>
        public static Order MoveFacing(Vector2 point, float yawRad, bool jump = false, bool crouch = false, bool sprint = false) =>
            new Order(OrderKind.Move, point, jump ? 2 : (crouch ? 5 : (sprint ? 6 : 1)), -1, yawRad);
        // Resolve a released movement key at the server's current position, including after buffering (3=stand, 4=jump, 7=crouch).
        public static Order StandFacing(float yawRad, bool jump = false, bool crouch = false) =>
            new Order(OrderKind.Move, default, jump ? 4 : (crouch ? 7 : 3), -1, yawRad);
        internal bool IsDirectionalMove => Kind == OrderKind.Move && AbilityIndex == 8;
        internal bool IsStandFacing => Kind == OrderKind.Move && (AbilityIndex == 3 || AbilityIndex == 4 || AbilityIndex == 7);
        internal bool HasFirstPersonFacing => Kind == OrderKind.Move && AbilityIndex >= 1 && AbilityIndex <= 7;
        internal bool RequestsJump => Kind == OrderKind.Move && (AbilityIndex == 2 || AbilityIndex == 4);
        internal bool RequestsCrouch => Kind == OrderKind.Move && (AbilityIndex == 5 || AbilityIndex == 7);
        internal bool RequestsSprint => Kind == OrderKind.Move && AbilityIndex == 6;
        internal bool IsExplicitAttackCommand => Kind == OrderKind.AttackMove && (TargetUnitId < 0 || AbilityIndex == 1);
        public static Order AttackMove(Vector2 point) => new Order(OrderKind.AttackMove, point, -1);
        public static Order AttackUnit(int unitId, Vector2 point, bool fromAttackCommand = false) =>
            new Order(OrderKind.AttackMove, point, fromAttackCommand ? 1 : -1, unitId);
        public static Order Cast(int abilityIndex, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex);
        public static Order CastOn(int abilityIndex, int unitId, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex, unitId);
        public static Order CastLine(int abilityIndex, Vector2 point, float angle) => new Order(OrderKind.Cast, point, abilityIndex, -1, angle);
        public static Order CastVector(int abilityIndex, Vector2 point, float angle) => new Order(OrderKind.Cast, point, abilityIndex, -1, angle, false, false, isVector: true);
        public static Order CastUnitVector(int abilityIndex, int targetUnitId, Vector2 point, float angle) => new Order(OrderKind.Cast, point, abilityIndex, targetUnitId, angle, false, false, isVector: true);
        // Active inventory slot use (0..5) through the 60 Hz input stream.
        public static Order UseItem(int slot, Vector2 point = default, int targetUnitId = -1) =>
            new Order(OrderKind.UseItem, point, slot, targetUnitId);
        public static Order Stop() => new Order(OrderKind.Stop, default, -1);
        public const int InteractAllyAbilityIndex = -2;
        public static Order Aim(Vector2 point, int targetUnitId = -1) => new Order(OrderKind.Aim, point, -1, targetUnitId);
        internal const int TriadCameraLockedFlag = 1 << 12;
        /// <summary>Streams the Triad Head pilot's arena camera focus, zoom percent, and hero-lock flag to teammates.</summary>
        public static Order TriadCamera(Vector2 focusPoint, int zoomPercent, bool lockedOnHero)
        {
            int clampedZoom = zoomPercent < DuelState.MinTriadCameraZoom ? DuelState.MinTriadCameraZoom
                : (zoomPercent > DuelState.MaxTriadCameraZoom ? DuelState.MaxTriadCameraZoom : zoomPercent);
            int packed = clampedZoom | (lockedOnHero ? TriadCameraLockedFlag : 0);
            return new Order(OrderKind.Aim, focusPoint, -1, packed);
        }
        internal bool TriadCameraLocked => Kind == OrderKind.Aim && TargetUnitId >= 0 && (TargetUnitId & TriadCameraLockedFlag) != 0;
        internal int TriadCameraZoomPercent => Kind == OrderKind.Aim && TargetUnitId >= 0
            ? (TargetUnitId & ~TriadCameraLockedFlag)
            : DuelState.DefaultTriadCameraZoom;
        public static Order Interact(Vector2 point, int abilityIndex = -1) => new Order(OrderKind.Interact, point, abilityIndex);
        public static Order ReleaseCast(int abilityIndex, Vector2 point) => new Order(OrderKind.ReleaseCast, point, abilityIndex);
        /// <summary>Switches first-person weapon (mode: 0 = toggle, 1 = primary/revolver, 2 = secondary/knife).</summary>
        public static Order WeaponSwitch(int mode = 0) => new Order(OrderKind.WeaponSwitch, default, mode);
        /// <summary>Delivers a discrete QTE trial keypress through the authoritative 60 Hz input stream.</summary>
        public static Order QteInput(QteKey key) => new Order(OrderKind.QteInput, default, (int)key);
        /// <summary>Freehand drawing stroke command (op: 0 = Lift, 1 = WallStart, 2 = WallMove, 3 = EraseStart, 4 = EraseMove).</summary>
        public static Order DrawStroke(Vector2 point, int op) => new Order(OrderKind.DrawStroke, point, op);
        /// <summary>Remotely removes a deployed ground/wall zone under <paramref name="point"/> (any range, hero-defined eligibility).</summary>
        public static Order RemoveZone(Vector2 point) => new Order(OrderKind.RemoveZone, point, -1);
        public Order WithMaster(bool forMaster = true) =>
            Kind == OrderKind.None ? this : new Order(Kind, Point, AbilityIndex, TargetUnitId, Angle, forMaster, NoCancel, IsVector, forCompanion: forMaster ? false : ForCompanion);
        public Order WithCompanion(bool forCompanion = true) =>
            Kind == OrderKind.None ? this : new Order(Kind, Point, AbilityIndex, TargetUnitId, Angle, forMaster: forCompanion ? false : ForMaster, NoCancel, IsVector, forCompanion: forCompanion);
        public Order WithNoCancel(bool noCancel = true) =>
            Kind == OrderKind.None || Kind == OrderKind.Stop ? this : new Order(Kind, Point, AbilityIndex, TargetUnitId, Angle, ForMaster, noCancel, IsVector, ForCompanion);
    }

    /// <summary>
    /// Sub-tick client order queue: keeps discrete casts across high-FPS frames within a 60 Hz tick so
    /// held-RMB auto-repeat never overwrites an earlier cast or rapid two-key combo, while coalescing
    /// a same-tick Move click superseded by a newer Move or combat action so casts never wait a tick behind walking.
    /// </summary>
    public sealed class ClientOrderQueue
    {
        public const int MaxDiscrete = 4;
        readonly System.Collections.Generic.List<Order> discrete = new System.Collections.Generic.List<Order>(MaxDiscrete);
        Order continuousOrder;

        public int PendingDiscreteCount => discrete.Count;

        public void Enqueue(Order order, bool continuous = false)
        {
            if (order.Kind == OrderKind.None) return;
            if (continuous && (order.Kind == OrderKind.Move || order.Kind == OrderKind.Aim))
            {
                continuousOrder = order;
                return;
            }
            continuousOrder = Order.None;
            if (discrete.Count > 0)
            {
                int lastIdx = discrete.Count - 1;
                var last = discrete[lastIdx];
                if (last.ForMaster == order.ForMaster && last.ForCompanion == order.ForCompanion)
                {
                    if (order.Kind == OrderKind.Stop)
                    {
                        while (discrete.Count > 0)
                        {
                            var tail = discrete[discrete.Count - 1];
                            if (tail.ForMaster != order.ForMaster || tail.ForCompanion != order.ForCompanion
                                || (tail.Kind != OrderKind.Move && tail.Kind != OrderKind.AttackMove && tail.Kind != OrderKind.Interact))
                                break;
                            discrete.RemoveAt(discrete.Count - 1);
                        }
                    }
                    else if ((last.Kind == OrderKind.Move
                        && (order.Kind == OrderKind.Move
                            || order.Kind == OrderKind.Cast
                            || order.Kind == OrderKind.AttackMove
                            || order.Kind == OrderKind.Interact
                            || order.Kind == OrderKind.UseItem
                            || order.Kind == OrderKind.ReleaseCast
                            || order.Kind == OrderKind.WeaponSwitch
                            || order.Kind == OrderKind.QteInput))
                        || (last.Kind == OrderKind.Interact && order.Kind == OrderKind.Interact))
                    {
                        if (last.RequestsJump && order.Kind == OrderKind.Move && (order.AbilityIndex == 1 || order.IsStandFacing))
                            order = new Order(OrderKind.Move, order.Point, order.IsStandFacing ? 4 : 2,
                                order.TargetUnitId, order.Angle, order.ForMaster, order.NoCancel, false, order.ForCompanion);
                        discrete[lastIdx] = order;
                        return;
                    }
                }
            }
            if (discrete.Count >= MaxDiscrete) discrete.RemoveAt(0);
            discrete.Add(order);
        }

        public Order DequeueTick()
        {
            if (discrete.Count > 0)
            {
                continuousOrder = Order.None;
                var head = discrete[0];
                discrete.RemoveAt(0);
                return head;
            }
            var cont = continuousOrder;
            continuousOrder = Order.None;
            return cont;
        }

        public void Clear()
        {
            discrete.Clear();
            continuousOrder = Order.None;
        }
    }
}
