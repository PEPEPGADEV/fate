using System.Numerics;

namespace Fbt.Core
{
    public enum OrderKind : byte
    {
        None,
        Move,
        Cast,
        AttackMove,
    }

    // One player command, as data: it can be sent over the network and replayed.
    public readonly struct Order
    {
        public readonly OrderKind Kind;
        public readonly Vector2 Point;
        public readonly int AbilityIndex;

        public Order(OrderKind kind, Vector2 point, int abilityIndex)
        {
            Kind = kind;
            Point = point;
            AbilityIndex = abilityIndex;
        }

        public static Order None => default;
        public static Order Move(Vector2 point) => new Order(OrderKind.Move, point, -1);
        public static Order AttackMove(Vector2 point) => new Order(OrderKind.AttackMove, point, -1);
        public static Order Cast(int abilityIndex, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex);
    }
}
