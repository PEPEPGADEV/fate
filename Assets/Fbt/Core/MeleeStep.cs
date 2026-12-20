using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Melee approach step shared by sword series: forward motion that stops short of visible enemies and walls.</summary>
    internal static class MeleeStep
    {
        /// <summary>Distance kept to an enemy ahead.</summary>
        internal const float StandOff = 64f;
        /// <summary>Enemies this far off the step's line still stop it.</summary>
        internal const float BodyBlockHalfWidth = 135f;

        /// <summary>
        /// Moves <paramref name="caster"/> along <paramref name="dir"/> (normalized), ending its walk order and any knockback.
        /// <paramref name="attackLevel"/> is the LVL the step meets spatial barriers with.
        /// </summary>
        internal static void Forward(Simulation sim, Unit caster, Vector2 dir, float stepDistance, int directTargetId = -1,
            bool useLivePositions = false, int attackLevel = 0, int attackLevelClampDelta = 0)
        {
            caster.MoveTarget = null;
            caster.Knockback = null;
            if (caster.IsRooted || stepDistance <= 1e-4f) return;

            float allowedStep = stepDistance;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                bool isDirect = u.Id == directTargetId;
                if (!sim.CanHitEnemy(caster, u, isDirect: isDirect) || (!isDirect && !sim.IsVisibleTo(u, caster))) continue;
                var rel = (useLivePositions ? u.Position : sim.SeenPosition(caster, u)) - caster.Position;
                float along = Vector2.Dot(rel, dir);
                if (along <= 0f) continue;
                float perp = MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
                if (perp <= BodyBlockHalfWidth)
                    allowedStep = Math.Min(allowedStep, Math.Max(0f, along - StandOff));
            }
            if (allowedStep <= 1e-4f) return;

            var origin = caster.Position;
            var moved = sim.SlidePath(caster, origin, dir, allowedStep, attackLevel, attackLevelClampDelta);
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte startZone = sim.Nav.ZoneId(origin.X, origin.Y);
                ushort startComp = sim.Nav.ComponentId(origin.X, origin.Y);
                moved = sim.Nav.SettleDashPosition(moved, origin, startZone, startComp);
            }
            caster.Position = sim.FindClearSpace(caster, moved);
        }
    }
}