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
    }

    // One player command, as data: it can be sent over the network and replayed.
    public readonly struct Order
    {
        public readonly OrderKind Kind;
        public readonly Vector2 Point;
        public readonly int AbilityIndex;
        // Created by ChatGPT/Codex: a stable unit id travels with targeted casts.
        public readonly int TargetUnitId;
        // Created by ChatGPT/Codex: the combo line keeps its wheel-selected world angle through replay.
        public readonly float Angle;
        // Created by ChatGPT/Codex: routes this command to the hero's paired Master support unit.
        public readonly bool ForMaster;

        public Order(OrderKind kind, Vector2 point, int abilityIndex, int targetUnitId = -1, float angle = 0f, bool forMaster = false)
        {
            Kind = kind;
            Point = point;
            AbilityIndex = abilityIndex;
            TargetUnitId = targetUnitId;
            Angle = angle;
            ForMaster = forMaster;
        }

        public static Order None => default;
        public static Order Move(Vector2 point) => new Order(OrderKind.Move, point, -1);
        public static Order AttackMove(Vector2 point) => new Order(OrderKind.AttackMove, point, -1);
        public static Order AttackUnit(int unitId, Vector2 point) => new Order(OrderKind.AttackMove, point, -1, unitId);
        public static Order Cast(int abilityIndex, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex);
        // Created by ChatGPT/Codex.
        public static Order CastOn(int abilityIndex, int unitId, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex, unitId);
        // Created by ChatGPT/Codex.
        public static Order CastLine(int abilityIndex, Vector2 point, float angle) => new Order(OrderKind.Cast, point, abilityIndex, -1, angle);
        // Created by ChatGPT/Codex: active inventory slot use (0..5) through the 60 Hz input stream.
        public static Order UseItem(int slot, Vector2 point = default, int targetUnitId = -1) =>
            new Order(OrderKind.UseItem, point, slot, targetUnitId);
        public Order WithMaster(bool forMaster = true) =>
            Kind == OrderKind.None ? this : new Order(Kind, Point, AbilityIndex, TargetUnitId, Angle, forMaster);
    }

    /// <summary>
    /// Sub-tick client order queue: keeps discrete casts across high-FPS frames within a 60 Hz tick so
    /// held-RMB auto-repeat never overwrites an earlier cast or rapid two-key combo.
    /// </summary>
    public sealed class ClientOrderQueue
    {
        public const int MaxDiscrete = 4;
        readonly System.Collections.Generic.Queue<Order> discrete = new System.Collections.Generic.Queue<Order>(MaxDiscrete);
        Order continuousMove;

        public int PendingDiscreteCount => discrete.Count;

        public void Enqueue(Order order, bool continuous = false)
        {
            if (order.Kind == OrderKind.None) return;
            if (continuous && order.Kind == OrderKind.Move)
            {
                continuousMove = order;
                return;
            }
            continuousMove = Order.None;
            if (discrete.Count >= MaxDiscrete) discrete.Dequeue();
            discrete.Enqueue(order);
        }

        public Order DequeueTick()
        {
            if (discrete.Count > 0)
            {
                continuousMove = Order.None;
                return discrete.Dequeue();
            }
            var move = continuousMove;
            continuousMove = Order.None;
            return move;
        }

        public void Clear()
        {
            discrete.Clear();
            continuousMove = Order.None;
        }
    }
}
