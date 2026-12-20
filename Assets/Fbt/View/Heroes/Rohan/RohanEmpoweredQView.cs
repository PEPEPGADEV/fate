using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    // The three sheets share one trajectory across the grab, leap and page rip.
    // Sample the current phase directly so reveals and dash slows keep the sheets in sync.
    internal sealed class RohanEmpoweredQView
    {
        const float FinishDuration = 0.28f;
        int rippingVictim = -1;
        float finishAge = FinishDuration;
        Vector3 finishCenter;
        Quaternion finishHeading;

        internal void Clear()
        {
            rippingVictim = -1;
            finishAge = FinishDuration;
        }

        internal void DrawSequence(UnitViews views, Unit caster)
        {
            var rip = RohanE.Of(caster);
            var melee = RohanQ.Of(caster)?.Melee;
            if (rip is { IsRipping: true, RipFromMelee: true })
            {
                rippingVictim = rip.RipVictimId;
                var target = views.Drawn(rippingVictim, out bool hidden);
                if (target != null && !hidden)
                    DrawLanding(target.position, Mathf.Clamp01(1f - rip.RipRemaining / rip.RipDuration));
                return;
            }

            rippingVictim = -1;
            if (melee == null || melee.EmpoweredVictimId < 0) return;
            var victim = views.Drawn(melee.EmpoweredVictimId, out bool fogged);
            if (fogged || victim == null) return;
            var origin = victim.position;
            if (caster.Casting == melee)
            {
                float t = melee.CastFraction(caster);
                DrawPages(origin, 90f * t - 90f, 1.95f - 1.35f * t, 1.28f, t * 0.7f, 0f);
            }
            else if (melee.IsJumping && caster.Dash is DashState dash)
            {
                float t = Mathf.Clamp01(dash.Elapsed / melee.JumpDuration);
                float rise = Mathf.Sin(t * Mathf.PI);
                DrawPages(origin, 250f + 200f * t, 1.25f - 0.86f * t, 1.28f + rise - 0.68f * t,
                    0.7f - 0.18f * t, 0f);
            }
            else if (melee.IsActive)
            {
                float t = Mathf.Clamp01(1f - melee.PhaseRemaining / melee.PunchDuration);
                float expand = 1f - Mathf.Pow(1f - t, 4f);
                DrawPages(origin, t * 250f, 0.6f + expand * 0.65f, 1.28f, 0.7f, 0f);
            }
        }

        static void DrawPages(Vector3 origin, float angle, float radius, float height, float scale, float tumble)
        {
            var center = origin + Vector3.up * height;
            var spin = Quaternion.Euler(18f, 0f, -12f) * Quaternion.Euler(0f, angle, 0f);
            float strength = Mathf.Clamp01(scale * 2f);
            RohanInkStrokes.DrawOrbit(center, spin, radius, strength, true);
            RohanInkStrokes.DrawOrbit(center, spin * Quaternion.Euler(0f, -12f, 0f), radius * 0.84f, strength, false);
            for (int i = 0; i < 3; i++)
            {
                var heading = spin * Quaternion.Euler(0f, i * 120f, 0f);
                var pos = center + heading * Vector3.forward * radius;
                var rotation = heading * Quaternion.Euler(44f + 240f * tumble, 0f, -24f - 145f * tumble);
                RohanPageVfx.DrawSheet(pos, rotation, scale, Mathf.Repeat(angle / 180f + i / 3f, 1f));
            }
        }

        static void DrawLanding(Vector3 origin, float t)
        {
            float wave = Mathf.Min(1f, t * 1.6f);
            float spread = 1f - Mathf.Pow(1f - wave, 3f);
            var ground = origin + Vector3.up * 0.25f;
            if (wave < 1f)
            {
                RohanInkStrokes.DrawBurst(ground, Quaternion.identity, 0.6f + 2.45f * spread, 1f - wave, true);
                RohanInkStrokes.DrawOrbit(ground, Quaternion.Euler(0f, wave * 115f, 0f),
                    0.45f + 2.15f * spread, 1.4f * (1f - wave), false);
            }
            if (t < 0.8f)
            {
                float fly = t / 0.8f;
                DrawPages(origin, 450f + 95f * spread, 0.39f + 1.68f * spread,
                    0.6f + Mathf.Sin(fly * Mathf.PI) * 0.95f, 0.52f * (1f - fly * fly), fly);
            }

            // Gather the ink back towards the page before the snap.
            float pull = Mathf.InverseLerp(0.52f, 1f, t);
            if (pull > 0f)
                RohanInkStrokes.DrawOrbit(origin + Vector3.up * 1.35f, Quaternion.Euler(-28f, 260f * pull, 0f),
                    1.65f - 1.36f * pull, pull, true);
        }

        internal bool TryFinish(int victimId, Vector3 center, Vector3 direction)
        {
            if (victimId != rippingVictim) return false;
            rippingVictim = -1;
            finishCenter = center;
            finishHeading = Quaternion.LookRotation(direction);
            finishAge = 0f;
            return true;
        }

        internal void StepFinish(float dt)
        {
            if (finishAge >= FinishDuration) return;
            float t = finishAge / FinishDuration;
            finishAge += dt;
            float spread = 1f - (1f - t) * (1f - t);
            float reveal = Mathf.Min(1.2f, 0.55f + t * 3f);
            float size = 1.15f + 1.1f * spread;
            RohanInkStrokes.DrawCut(finishCenter, finishHeading * Quaternion.Euler(0f, 0f, 42f),
                size, reveal, 1f - t, true);
            RohanInkStrokes.DrawCut(finishCenter, finishHeading * Quaternion.Euler(0f, 0f, 138f),
                size, reveal, 1f - t, false);
            RohanInkStrokes.DrawBurst(finishCenter, finishHeading, size * 1.3f, 1f - spread, true);
        }
    }
}
