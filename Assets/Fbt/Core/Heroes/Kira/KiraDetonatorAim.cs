using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Vector-aim direction resolution and Sheer Heart Attack magnetic assist for <see cref="KiraD"/>.
    /// Kept separate from detonation/mine state management in <see cref="KiraD"/>.
    /// </summary>
    internal static class KiraDetonatorAim
    {
        public static bool TryGetShaAssistTarget(
            Simulation sim,
            Unit caster,
            out Vector2 targetPos,
            out bool isAttacking,
            out bool isRecoilHop,
            out float blastRadius)
        {
            targetPos = default;
            isAttacking = false;
            isRecoilHop = false;
            blastRadius = 0f;
            if (sim == null || caster == null) return false;
            var kiraF = KiraF.Of(caster);
            var sha = kiraF?.GetActiveSha(sim);
            var shaAb = SheerHeartAttackAbility.Of(sha);
            if (sha == null || !sha.IsAlive || shaAb == null
                || shaAb.Stage == ShaStage.Idle || shaAb.Stage == ShaStage.Flipped)
                return false;

            isAttacking = shaAb.IsAttackingStage;
            isRecoilHop = shaAb.Stage == ShaStage.RecoilHop;
            blastRadius = kiraF.BlastRadius;
            targetPos = (isAttacking || shaAb.Stage == ShaStage.DeployHop) ? shaAb.LandPosition : sha.Position;
            return true;
        }

        public static Vector2 ApplyShaVectorMagnet(
            Simulation sim,
            Unit caster,
            float knockbackDist,
            Vector2 victimPos,
            Vector2 rawDir)
        {
            const float ShaMagnetMinDot = 0.94f; // ~20 deg half-angle magnetic lock onto SHA / locked blast zone
            if (!TryGetShaAssistTarget(sim, caster, out var shaPos, out bool isAttacking, out _, out float shaBlastRad))
                return rawDir;
            var toSha = shaPos - victimPos;
            float dSq = toSha.LengthSquared();
            float maxDist = knockbackDist + (isAttacking ? shaBlastRad * 0.85f : 240f);
            if (dSq < 35f * 35f || dSq > maxDist * maxDist)
                return rawDir;
            var dirToSha = toSha / MathF.Sqrt(dSq);
            return Vector2.Dot(rawDir, dirToSha) >= ShaMagnetMinDot ? dirToSha : rawDir;
        }

        public static Vector2 ResolveSmartDefaultDirection(
            KiraD kiraD,
            IReadOnlyList<KiraMine> mines,
            Simulation sim,
            Unit caster,
            Vector2 anchorPos,
            Unit contactEnemy,
            Unit primaryVictim,
            int mineIdx,
            bool isSelfCast = false)
        {
            var awayFromKira = caster != null
                ? Simulation.SafeDirection(caster.Position, anchorPos, Simulation.SafeForward(caster), out _)
                : Vector2.UnitX;
            if (sim == null || caster == null)
                return awayFromKira;

            bool isPropMine = mineIdx >= 0 && mineIdx < mines.Count && mines[mineIdx].Kind == KiraMineKind.Prop;

            // Alt+D (Self-Cast) on Kira's own nearby Coin/AirBubble always blast-jumps forward along Kira's facing/movement
            // direction instead of flipping backward toward a coin behind him.
            if (isSelfCast && mineIdx >= 0 && mineIdx < mines.Count && !isPropMine
                && Vector2.Distance(caster.Position, anchorPos) <= kiraD.BlastRadius + caster.HullRadius)
            {
                return Simulation.SafeForward(caster);
            }

            if (primaryVictim != null)
            {
                float kbDist = kiraD.EffectiveKnockbackDist(caster);

                // 1. Highest priority quick-tap: toss enemy directly into an actively attacking SHA's locked blast zone (360 deg).
                bool hasSha = TryGetShaAssistTarget(sim, caster, out var shaTargetPos, out bool shaAttacking, out bool shaRecoil, out float shaBlastRad);
                if (hasSha && shaAttacking)
                {
                    var toSha = shaTargetPos - primaryVictim.Position;
                    float dSq = toSha.LengthSquared();
                    float maxShaDist = kbDist + shaBlastRad * 0.80f;
                    if (dSq >= 45f * 45f && dSq <= maxShaDist * maxShaDist)
                        return toSha / MathF.Sqrt(dSq);
                }

                // 2. Quick-tap assists forward-cone armed pinball mines (never flips unexpectedly backward).
                float maxPinballDist = kbDist + kiraD.PinballCollisionRadius + 75f;
                float maxPinballSq = maxPinballDist * maxPinballDist;
                int bestPinIdx = -1;
                float bestPinScore = float.PositiveInfinity;
                for (int i = 0; i < mines.Count; i++)
                {
                    if (i == mineIdx) continue;
                    var m = mines[i];
                    if (m.IsLaunchedProjectile || m.ArmRemaining > 0f || m.Kind == KiraMineKind.None) continue;
                    var toMine = KiraD.ResolveMinePosition(sim, m) - primaryVictim.Position;
                    float dSq = toMine.LengthSquared();
                    if (dSq < 20f * 20f || dSq > maxPinballSq) continue;
                    var dir = toMine / MathF.Sqrt(dSq);
                    if (Vector2.Dot(dir, awayFromKira) < 0.35f) continue;
                    if (dSq < bestPinScore)
                    {
                        bestPinScore = dSq;
                        bestPinIdx = i;
                    }
                }
                if (bestPinIdx >= 0)
                    return Simulation.SafeDirection(primaryVictim.Position, KiraD.ResolveMinePosition(sim, mines[bestPinIdx]), awayFromKira, out _);

                // 3. Active chasing/deploying SHA within reach (360 deg — SHA deploys from Kira's hand so it is often between Kira and the enemy).
                if (hasSha && !shaAttacking && !shaRecoil)
                {
                    var toSha = shaTargetPos - primaryVictim.Position;
                    float dSq = toSha.LengthSquared();
                    float maxShaDist = kbDist + 220f;
                    if (dSq >= 45f * 45f && dSq <= maxShaDist * maxShaDist)
                        return toSha / MathF.Sqrt(dSq);
                }

                if (contactEnemy == null)
                {
                    var throughEnemy = Simulation.SafeDirection(anchorPos, primaryVictim.Position, awayFromKira, out double enemyDist);
                    if (enemyDist > 16.0)
                        return throughEnemy;
                }
                return awayFromKira;
            }

            // Self Blast Jump: if Kira is inside his own Coin/AirBubble blast radius with no enemy inside, launch away/forward.
            if (!isPropMine && Vector2.Distance(caster.Position, anchorPos) <= kiraD.BlastRadius + caster.HullRadius)
                return awayFromKira;

            // Only seek distant visible enemies when a hovering AirBubble is actually within Bubble Billiards reach.
            bool hasBubbleForBilliards = false;
            float billiardsReachSq = (kiraD.BlastRadius + 60f) * (kiraD.BlastRadius + 60f);
            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m.Kind == KiraMineKind.AirBubble && !m.IsLaunchedProjectile
                    && (i == mineIdx || Vector2.DistanceSquared(anchorPos, m.Position) <= billiardsReachSq))
                {
                    hasBubbleForBilliards = true;
                    break;
                }
            }
            if (hasBubbleForBilliards)
            {
                float nearestEnemySq = float.PositiveInfinity;
                Vector2 nearestEnemyPos = default;
                float seekSq = (KiraD.MaxDetonateRange * 0.65f) * (KiraD.MaxDetonateRange * 0.65f);
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, u) || !sim.IsVisibleTo(u, caster)) continue;
                    float dSq = Vector2.DistanceSquared(anchorPos, u.Position);
                    if (dSq > 16f * 16f && dSq <= seekSq && dSq < nearestEnemySq)
                    {
                        nearestEnemySq = dSq;
                        nearestEnemyPos = u.Position;
                    }
                }
                if (nearestEnemySq < float.PositiveInfinity)
                    return Simulation.SafeDirection(anchorPos, nearestEnemyPos, awayFromKira, out _);
            }

            return awayFromKira;
        }
    }
}
