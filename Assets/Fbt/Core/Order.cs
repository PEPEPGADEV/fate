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
        // Created by ChatGPT/Codex: a stable unit id travels with targeted casts.
        public readonly int TargetUnitId;
        // Created by ChatGPT/Codex: the combo line keeps its wheel-selected world angle through replay.
        public readonly float Angle;

        public Order(OrderKind kind, Vector2 point, int abilityIndex, int targetUnitId = -1, float angle = 0f)
        {
            Kind = kind;
            Point = point;
            AbilityIndex = abilityIndex;
            TargetUnitId = targetUnitId;
            Angle = angle;
        }

        public static Order None => default;
        public static Order Move(Vector2 point) => new Order(OrderKind.Move, point, -1);
        public static Order AttackMove(Vector2 point) => new Order(OrderKind.AttackMove, point, -1);
        public static Order Cast(int abilityIndex, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex);
        // Created by ChatGPT/Codex.
        public static Order CastOn(int abilityIndex, int unitId, Vector2 point) => new Order(OrderKind.Cast, point, abilityIndex, unitId);
        // Created by ChatGPT/Codex.
        public static Order CastLine(int abilityIndex, Vector2 point, float angle) => new Order(OrderKind.Cast, point, abilityIndex, -1, angle);
    }
}
