using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Stage 1 presentation helper for Tohno Shiki across all three model rigs
    /// (<c>toono_shiki2.fbx</c>, <c>tohno_saju.fbx</c>, <c>qiye1.fbx</c>):
    /// <list type="bullet">
    /// <item>Auto-evolution bursts (Satsujinki / Pure Nanaya) and Stance-Cancel afterimage step.</item>
    /// <item><see cref="SatsujinkiF"/> (1-to-1 <c>jo_fbt YY_F2</c> / <c>A04D</c> Seomcho·Paljun) exact windup/ascent/dive/landing poses,
    /// 4+6 pure-white ghosts, <c>chongfeng2</c>/<c>bbb</c>/double <c>dash sfx</c>/double <c>tx</c>/<c>cleave</c> VFX,
    /// positional audio, fog-safe world cues, and caster + victim camera shakes.</item>
    /// </list>
    /// </summary>
    internal sealed class TohnoShikiStage1View
    {
        const string MdxDeathLineCut = "war3mapimported/re1.mdx";
        const string MdxDeathLineCutRed = AbilityVisual.TohnoSajuDeathLineRedMdx;
        const string MdxCutViolet = "war3mapimported/re211.mdx";
        const string MdxAirRing = "war3mapimported/white-qiquan.mdx";
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxDiveRing = AbilityVisual.SatsujinkiDiveRingMdx;
        const string MdxImpactWeb = AbilityVisual.SatsujinkiImpactWebMdx;
        const string MdxFissureTelegraph = AbilityVisual.SatsujinkiFissureTelegraphMdx;
        const string MdxFissureCleave = AbilityVisual.SatsujinkiFissureCleaveMdx;

        const string SfxDeathLineSlice = "TohnoShiki/YY-GQG";
        const string SfxDash = "TohnoShiki/LTL-SC";
        const string SfxFlash = "TohnoShiki/YY-EXG";
        const string SfxWindup = "TohnoShiki/YY-F2";
        const string SfxErupt = "TohnoShiki/YY-F4";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";

        // Exact jo_fbt YY_F2 windup (ticks 4, 8, 12, 14 @ 0.03 s, timeScale 0.0/0.3/0.6/0.9) and ascent ghost schedules.
        static readonly float[] SajuWindupGhostTimes = { 0.12f, 0.24f, 0.36f, 0.42f };
        static readonly float[] SajuWindupGhostRates = { 0.00f, 0.30f, 0.60f, 0.90f };
        static readonly float[] SajuAscentGhostTimes = { 0.08f, 0.18f, 0.28f, 0.36f, 0.42f, 0.50f };

        // Exact jo_fbt YY_F2 ghost color: pure white (255, 255, 255), alpha 80/255 windup & 100/255 ascent.
        static readonly Color YYF2GhostTint = Color.white;
        static readonly Color YYF2GhostGlow = new Color(0.14f, 0.22f, 0.34f, 1f);
        static readonly Color StanceGhostTint = new Color(0.90f, 0.92f, 0.98f, 1f);
        static readonly Color NanayaAuraTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);
        static readonly Color NanayaRingTint = new Color(0.72f, 0.34f, 1.00f, 0.72f);
        static readonly Color CrimsonTint = new Color(1.00f, 0.14f, 0.22f, 1.00f);
        static readonly Color TrueTohnoCyanTint = new Color(0.22f, 0.88f, 1.00f, 1.00f);

        VfxPlayer.Effect sajuDiveFx1;
        VfxPlayer.Effect sajuDiveFx2;
        float sajuDiveFxTimer;
        int sajuWindupGhosts;
        int sajuAscentGhosts;
        bool wasSajuLandingFreeze;
        Vector3 lastCasterWorld;
        bool hasLastCasterWorld;
        float lastDeferredPopSfxTime = -10f;

        public void Reset(bool destroyImmediate)
        {
            sajuWindupGhosts = 0;
            sajuAscentGhosts = 0;
            wasSajuLandingFreeze = false;
            hasLastCasterWorld = false;
            sajuDiveFxTimer = 0f;
            ReleaseDiveFx(ref sajuDiveFx1, destroyImmediate);
            ReleaseDiveFx(ref sajuDiveFx2, destroyImmediate);
        }

        static void ReleaseDiveFx(ref VfxPlayer.Effect fx, bool destroyImmediate)
        {
            if (fx != null)
            {
                if (fx.IsAlive && destroyImmediate) fx.Destroy();
                fx = null;
            }
        }

        public bool Step(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool hidden, float unitDt)
        {
            bool acting = false;
            var casterPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var fwd = FacingRot(unit.Facing);
            var anim = e.Animation;

            // Exact jo_fbt YY_F2 (L59083-L59090): both stacked dash sfx.mdx instances run at 1.75x for 0.25 s, then slow to 1.00x.
            if (sajuDiveFx1 != null || sajuDiveFx2 != null)
            {
                bool alive1 = sajuDiveFx1 != null && sajuDiveFx1.IsAlive;
                bool alive2 = sajuDiveFx2 != null && sajuDiveFx2.IsAlive;
                if (!alive1) sajuDiveFx1 = null;
                if (!alive2) sajuDiveFx2 = null;
                if (!alive1 && !alive2)
                {
                    sajuDiveFxTimer = 0f;
                }
                else
                {
                    sajuDiveFxTimer += unitDt;
                    if (sajuDiveFxTimer >= 0.25f)
                    {
                        float slowScale = 1.00f * Mathf.Max(0f, unit.TimeScale);
                        if (sajuDiveFx1 != null)
                        {
                            sajuDiveFx1.BindClock(unit.Id, 1.00f);
                            sajuDiveFx1.TimeScale = slowScale;
                            sajuDiveFx1 = null;
                        }
                        if (sajuDiveFx2 != null)
                        {
                            sajuDiveFx2.BindClock(unit.Id, 1.00f);
                            sajuDiveFx2.TimeScale = slowScale;
                            sajuDiveFx2 = null;
                        }
                        sajuDiveFxTimer = 0f;
                    }
                }
            }

            // True Tohno F (SatsujinkiF / jo_fbt YY_F2) multi-phase poses & afterimages on toono_shiki2.fbx (spell_slam 1.500 s, SEQ #21):
            //   Windup        (0.42 s) -> spell_slam (0.00 -> 0.34 s) + 4 pure-white ghosts (0.12/0.24/0.36/0.42 s)
            //   Ascent        (0.50 s) -> spell_slam (0.34 -> 0.88 s) + 6 pure-white ghosts (0.08..0.50 s)
            //   Dive          (0.28 s) -> spell_slam (0.88 -> 1.18 s), zero dive ghosts (exact jo_fbt)
            //   LandingFreeze (0.24 s) -> spell_slam frozen @ 1.18 s (speed 0), then smooth stand-up (1.18 -> 1.50 s @ 1.00x)
            var sf = SatsujinkiF.Of(unit);
            bool inLandingFreeze = sf != null && sf.Phase == SatsujinkiFPhase.LandingFreeze;
            if (wasSajuLandingFreeze && !inLandingFreeze && !hidden && unit.IsAlive && !unit.IsStunned
                && anim != null && (e.Clip == "spell_slam" || e.Clip == "spell_five") && anim[e.Clip] is AnimationState standSt)
            {
                float standRate = e.Clip == "spell_slam" ? 1.00f : 1.20f;
                standSt.speed = standRate * Mathf.Max(0f, unit.TimeScale);
                e.ActionBaseRate = standRate;
                e.ActionRemaining = 0.04f;
                e.PlayOutRate = standRate;
            }
            wasSajuLandingFreeze = inLandingFreeze;

            if (sf != null && sf.Phase != SatsujinkiFPhase.None)
            {
                acting = true;
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
                bool hasToonoSlam = anim != null && anim["spell_slam"] != null;

                switch (sf.Phase)
                {
                    case SatsujinkiFPhase.Windup:
                    {
                        float dur = Mathf.Max(0.05f, sf.WindupDuration);
                        string wClip = hasToonoSlam ? "spell_slam" : PickClip(anim, "spell_throw_three", "birth");
                        if (hasToonoSlam)
                        {
                            float targetTime = Mathf.Lerp(0.00f, 0.34f, Mathf.Clamp01(sf.Timer / dur));
                            EnsurePhaseClipSynced(e, unit, wClip, targetTime, 0.34f / dur, 0.05f);
                        }
                        else
                        {
                            EnsureClipFrom(e, unit, wClip, wClip == "spell_throw_three" ? 0.72f : 0.00f, 1.40f, 0.05f);
                        }
                        while (!hidden && e.ModelPrefab != null && !string.IsNullOrEmpty(wClip)
                            && sajuWindupGhosts < SajuWindupGhostTimes.Length
                            && sf.Timer >= SajuWindupGhostTimes[sajuWindupGhosts] - 1e-4f)
                        {
                            float gRate = SajuWindupGhostRates[sajuWindupGhosts];
                            float gTime = anim != null && anim[wClip] is AnimationState wst ? wst.time : 0.18f;
                            sajuWindupGhosts++;
                            owner.SpawnIkkiAfterimage(e.ModelPrefab, casterPos, fwd, wClip, gTime,
                                ownerEntryIndex: entryIndex, timeScale: unit.TimeScale, animRate: gRate,
                                freezeDuration: 0.10f, startAlpha: 0.31f, fadeDelay: 0.30f, fadeDuration: 0.24f,
                                tint: YYF2GhostTint, glow: YYF2GhostGlow, hideWithOwner: false);
                        }
                        break;
                    }

                    case SatsujinkiFPhase.Ascent:
                    {
                        float dur = Mathf.Max(0.05f, sf.AscentDuration);
                        string aClip = hasToonoSlam ? "spell_slam" : PickClip(anim, "spell_throw_four", "spell_three_alternate");
                        if (hasToonoSlam)
                        {
                            float targetTime = Mathf.Lerp(0.34f, 0.88f, Mathf.Clamp01(sf.Timer / dur));
                            EnsurePhaseClipSynced(e, unit, aClip, targetTime, 0.54f / dur, 0.04f);
                        }
                        else
                        {
                            EnsureClipFrom(e, unit, aClip, 0.20f, 2.20f, 0.05f);
                        }
                        while (!hidden && e.ModelPrefab != null && !string.IsNullOrEmpty(aClip)
                            && sajuAscentGhosts < SajuAscentGhostTimes.Length
                            && sf.Timer >= SajuAscentGhostTimes[sajuAscentGhosts] - 1e-4f)
                        {
                            float gTime = anim != null && anim[aClip] is AnimationState ast ? ast.time : 0.55f;
                            sajuAscentGhosts++;
                            owner.SpawnIkkiAfterimage(e.ModelPrefab, casterPos, fwd, aClip, gTime,
                                ownerEntryIndex: entryIndex, timeScale: unit.TimeScale, animRate: 0.85f,
                                freezeDuration: 0.10f, startAlpha: 0.39f, fadeDelay: 0.30f, fadeDuration: 0.30f,
                                tint: YYF2GhostTint, glow: YYF2GhostGlow, hideWithOwner: false);
                        }
                        break;
                    }

                    case SatsujinkiFPhase.Dive:
                    {
                        float dur = Mathf.Max(0.05f, sf.DiveDuration);
                        string dClip = hasToonoSlam ? "spell_slam" : PickClip(anim, "spell_five", "spell_four");
                        if (hasToonoSlam)
                        {
                            float targetTime = Mathf.Lerp(0.88f, 1.18f, Mathf.Clamp01(sf.Timer / dur));
                            EnsurePhaseClipSynced(e, unit, dClip, targetTime, 0.30f / dur, 0.03f);
                        }
                        else
                        {
                            EnsureClipFrom(e, unit, dClip, 0.28f, 2.04f, 0.04f);
                        }
                        break;
                    }

                    case SatsujinkiFPhase.LandingFreeze:
                    {
                        string lClip = hasToonoSlam ? "spell_slam" : PickClip(anim, "spell_five", "spell_channel_three");
                        EnsureFrozenAt(e, lClip, hasToonoSlam ? 1.18f : (lClip == "spell_five" ? 0.85f : 0.55f));
                        break;
                    }
                }
            }
            else
            {
                sajuWindupGhosts = 0;
                sajuAscentGhosts = 0;
            }

            lastCasterWorld = casterPos;
            hasLastCasterWorld = true;
            return acting;
        }

        public bool OnAbilityCue(UnitViews owner, UnitViews.Entry e, int entryIndex, Unit unit, Ability ab, SimEvent ev,
            bool own, bool hidden, bool hasOwnUnit, System.Numerics.Vector2 lastOwnUnitPos)
        {
            var casterWorld = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var fwd = FacingRot(unit.Facing);
            var evPos = ev.Position.LengthSquared() > 1e-4f ? WorldScale.ToWorld(ev.Position) : casterWorld;

            // --- D: Evolution & Stance-Cancel cues ---
            if (ab is TohnoShikiD)
            {
                if (ev.SecondaryId == TohnoShikiD.CueStanceCancel)
                {
                    if (!hidden)
                    {
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.28f,
                            casterWorld + Vector3.up * 0.90f, fwd * Quaternion.Euler(-90f, 0f, 0f), destroyImmediate: true);
                        if (ring != null) { ring.SetUniformScale(0.42f); ring.BindClock(unit.Id, 2.0f); ring.TimeScale = 2.0f; }
                        if (e.ModelPrefab != null && hasLastCasterWorld)
                        {
                            string clip = PickClip(e.Animation, "walk", "stand_ready", "stand");
                            owner.SpawnIkkiAfterimage(e.ModelPrefab, lastCasterWorld, fwd, clip, 0.05f,
                                ownerEntryIndex: entryIndex, timeScale: unit.TimeScale, animRate: 0f,
                                freezeDuration: 0.14f, startAlpha: 0.46f, fadeDelay: 0.04f, fadeDuration: 0.22f,
                                tint: StanceGhostTint, glow: new Color(0.22f, 0.36f, 0.65f, 1f), hideWithOwner: false);
                        }
                        UnitViews.PlaySound(e, SfxDash, 0.78f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueEvolveSatsujinki)
                {
                    if (!hidden)
                    {
                        var wave = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.50f, casterWorld + Vector3.up * 0.12f, fwd, destroyImmediate: true);
                        if (wave != null) { wave.SetUniformScale(1.15f); wave.SetTint(CrimsonTint); wave.BindClock(unit.Id, 2.0f); wave.TimeScale = 2.0f; }
                        var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.48f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                        if (circle != null) { circle.SetUniformScale(1.35f); circle.SetTint(CrimsonTint); circle.BindClock(unit.Id, 1.8f); circle.TimeScale = 1.8f; }
                        var cut = owner.SpawnTimed(MdxDeathLineCutRed, unit, -1, null, 0.42f, casterWorld + Vector3.up * 0.90f, fwd, destroyImmediate: true);
                        if (cut != null) { cut.SetUniformScale(2.35f); cut.BindClock(unit.Id, 1.5f); cut.TimeScale = 1.5f; }
                        UnitViews.PlaySound(e, SfxFlash, 1.00f);
                        UnitViews.PlaySound(e, SfxDeathLineSlice, 0.95f);
                    }
                    if (own)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.08f, 0.16f, 0.34f), new Color(0.12f, 0f, 0.02f, 0f), 0.28f);
                        FollowCamera.Shake(1.60f, 0.16f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueEvolvePureNanaya)
                {
                    if (!hidden)
                    {
                        var wave = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.50f, casterWorld + Vector3.up * 0.12f, fwd, destroyImmediate: true);
                        if (wave != null) { wave.SetUniformScale(1.15f); wave.SetTint(NanayaAuraTint); wave.BindClock(unit.Id, 2.0f); wave.TimeScale = 2.0f; }
                        var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.48f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                        if (circle != null) { circle.SetUniformScale(1.35f); circle.SetTint(NanayaRingTint); circle.BindClock(unit.Id, 1.8f); circle.TimeScale = 1.8f; }
                        var cut = owner.SpawnTimed(MdxCutViolet, unit, -1, null, 0.42f, casterWorld + Vector3.up * 0.90f, fwd, destroyImmediate: true);
                        if (cut != null) { cut.SetUniformScale(2.25f); cut.BindClock(unit.Id, 1.5f); cut.TimeScale = 1.5f; }
                        UnitViews.PlaySound(e, SfxFlash, 1.00f);
                        UnitViews.PlaySound(e, SfxErupt, 0.90f);
                    }
                    if (own)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.55f, 0.14f, 0.92f, 0.32f), new Color(0.08f, 0f, 0.14f, 0f), 0.28f);
                        FollowCamera.Shake(1.50f, 0.16f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueEvolveTrueTohno)
                {
                    if (!hidden)
                    {
                        var wave = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.52f, casterWorld + Vector3.up * 0.12f, fwd, destroyImmediate: true);
                        if (wave != null) { wave.SetUniformScale(1.20f); wave.SetTint(TrueTohnoCyanTint); wave.BindClock(unit.Id, 2.0f); wave.TimeScale = 2.0f; }
                        var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.50f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                        if (circle != null) { circle.SetUniformScale(1.40f); circle.SetTint(TrueTohnoCyanTint); circle.BindClock(unit.Id, 1.8f); circle.TimeScale = 1.8f; }
                        var cut = owner.SpawnTimed(MdxDeathLineCutRed, unit, -1, null, 0.44f, casterWorld + Vector3.up * 0.90f, fwd, destroyImmediate: true);
                        if (cut != null) { cut.SetUniformScale(2.40f); cut.BindClock(unit.Id, 1.5f); cut.TimeScale = 1.5f; }
                        UnitViews.PlaySound(e, SfxFlash, 1.00f);
                        UnitViews.PlaySound(e, SfxDeathLineSlice, 0.95f);
                    }
                    if (own)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.26f, 0.90f, 1.00f, 0.36f), new Color(0.88f, 0.10f, 0.20f, 0f), 0.30f);
                        FollowCamera.Shake(1.75f, 0.18f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueQteEnter)
                {
                    // unit.IsHiddenFromMap is already true on CueQteEnter tick, so check Fuyuki fog visibility directly.
                    bool enterVisible = own || IsCuePositionVisible(false, ev.Position);
                    if (enterVisible)
                    {
                        var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.46f, evPos + Vector3.up * 0.08f, fwd, destroyImmediate: true);
                        if (circle != null) { circle.SetUniformScale(1.25f); circle.SetTint(CrimsonTint); circle.BindClock(unit.Id, 1.8f); circle.TimeScale = 1.8f; }
                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.42f, evPos + Vector3.up * 0.12f, fwd, destroyImmediate: true);
                        if (burst != null) { burst.SetUniformScale(0.95f); burst.SetTint(CrimsonTint); burst.BindClock(unit.Id, 2.0f); burst.TimeScale = 2.0f; }
                        if (!own)
                            owner.PlayPositionalSound(SfxFlash, evPos, unit.TimeScale, unit.Id, 0.85f);
                    }
                    if (own)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.92f, 0.12f, 0.22f, 0.38f), new Color(0.02f, 0f, 0.02f, 0f), 0.26f);
                        FollowCamera.Shake(1.35f, 0.14f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueQteSuccess)
                {
                    if (!hidden)
                    {
                        var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.52f, casterWorld + Vector3.up * 0.12f, fwd, destroyImmediate: true);
                        if (burst != null) { burst.SetUniformScale(1.25f); burst.SetTint(TrueTohnoCyanTint); burst.BindClock(unit.Id, 1.9f); burst.TimeScale = 1.9f; }
                        var ring = owner.SpawnTimed(MdxAirRing, unit, -1, null, 0.46f, casterWorld + Vector3.up * 0.16f, Quaternion.identity, destroyImmediate: true);
                        if (ring != null) { ring.SetUniformScale(0.88f); ring.BindClock(unit.Id, 1.8f); ring.TimeScale = 1.8f; }
                        UnitViews.PlaySound(e, SfxFlash, 0.95f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueQteFail)
                {
                    if (!hidden)
                    {
                        var cut = owner.SpawnTimed(MdxCutViolet, unit, -1, null, 0.44f, casterWorld + Vector3.up * 0.90f, fwd, destroyImmediate: true);
                        if (cut != null) { cut.SetUniformScale(2.15f); cut.BindClock(unit.Id, 1.5f); cut.TimeScale = 1.5f; }
                        UnitViews.PlaySound(e, SfxHeavySlam, 0.95f);
                    }
                    if (own)
                    {
                        GameHud.TriggerScreenFlash(new Color(0.82f, 0.06f, 0.12f, 0.40f), new Color(0.10f, 0f, 0.02f, 0f), 0.30f);
                        FollowCamera.Shake(1.85f, 0.18f);
                    }
                    return true;
                }

                if (ev.SecondaryId == TohnoShikiD.CueDeferredPop)
                {
                    bool vis = own || IsCuePositionVisible(hidden, ev.Position);
                    if (vis)
                    {
                        var cutPos = evPos + Vector3.up * 0.92f;
                        var cut = owner.SpawnTimed(MdxDeathLineCut, unit, -1, null, 0.28f, cutPos, fwd, destroyImmediate: false);
                        if (cut != null)
                        {
                            cut.SetUniformScale(1.15f);
                            cut.BindClock(unit.Id, 1.35f);
                            cut.TimeScale = 1.35f;
                        }
                        if (Time.unscaledTime - lastDeferredPopSfxTime >= 0.09f)
                        {
                            lastDeferredPopSfxTime = Time.unscaledTime;
                            owner.PlayPositionalSound(SfxDeathLineSlice, cutPos, unit.TimeScale, unit.Id, 0.52f);
                        }
                    }
                    return true;
                }

                return false;
            }

            // --- F: Satsujinki Death Fissure (1-to-1 jo_fbt YY_F2 / A04D Seomcho·Paljun) ---
            if (ab is SatsujinkiF sf)
            {
                var fissureRot = FacingRot(sf.FissureDir.LengthSquared() > 1e-4f ? sf.FissureDir : unit.Facing);
                switch (ev.SecondaryId)
                {
                    case SatsujinkiF.CueWindup:
                        sajuWindupGhosts = 0;
                        sajuAscentGhosts = 0;
                        if (!hidden)
                            UnitViews.PlaySound(e, SfxWindup, 0.96f);
                        return true;

                    case SatsujinkiF.CueWindupFlash:
                        if (!hidden)
                            UnitViews.PlaySound(e, SfxFlash, 0.92f);
                        return true;

                    case SatsujinkiF.CueAscent:
                        sajuAscentGhosts = 0;
                        if (!hidden)
                        {
                            // Exact jo_fbt YY_F2 (L59264-L59291): chongfeng2.mdx @ -200 u behind (scale 1.75, 1.50 s) + bbb.mdx @ caster (scale 1.00, 1.50 s).
                            var backPos = casterWorld - fwd * Vector3.forward * 2.00f;
                            var cone = owner.SpawnTimed(MdxSonicCone, unit, -1, null, 1.50f, backPos + Vector3.up * 0.05f, fwd, destroyImmediate: true);
                            if (cone != null) { cone.SetUniformScale(1.75f); cone.BindClock(unit.Id, 1.00f); cone.TimeScale = 1.00f; }
                            var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 1.50f, casterWorld + Vector3.up * 0.05f, fwd, destroyImmediate: true);
                            if (burst != null) { burst.SetUniformScale(1.00f); burst.BindClock(unit.Id, 1.00f); burst.TimeScale = 1.00f; }
                            UnitViews.PlaySound(e, SfxDash, 0.95f);
                        }
                        return true;

                    case SatsujinkiF.CueDive:
                        if (!hidden)
                        {
                            // Exact jo_fbt YY_F2 (L59075-L59093): e01W (model = dash sfx.mdl, maxPitch = -45°) + attached dash sfx.mdx on origin
                            // -> 2x stacked dash sfx.mdx, scale 1.15, 1.75x for 0.25 s then slowed to 1.00x over 1.50 s.
                            var diveRot = fwd * Quaternion.Euler(45f, 0f, 0f);
                            var diveFx1 = owner.SpawnTimed(MdxDiveRing, unit, -1, null, 1.50f, casterWorld, diveRot, destroyImmediate: true);
                            var diveFx2 = owner.SpawnTimed(MdxDiveRing, unit, -1, null, 1.50f, casterWorld, diveRot, destroyImmediate: true);
                            if (diveFx1 != null) { diveFx1.SetUniformScale(1.15f); diveFx1.BindClock(unit.Id, 1.75f); diveFx1.TimeScale = 1.75f; }
                            if (diveFx2 != null) { diveFx2.SetUniformScale(1.15f); diveFx2.BindClock(unit.Id, 1.75f); diveFx2.TimeScale = 1.75f; }
                            sajuDiveFx1 = diveFx1;
                            sajuDiveFx2 = diveFx2;
                            sajuDiveFxTimer = 0f;
                        }
                        return true;

                    case SatsujinkiF.CueImpact:
                        if (IsCuePositionVisible(hidden, ev.Position))
                        {
                            // Exact jo_fbt YY_F2 (L58838-L58847):
                            // 1) cleave2.mdx (File00003021.mdx, scale 1.85) tears 11 blazing white fissure cracks across the 400 u circle over 1.00 s,
                            //    then plays its native 0.50 s Death fade when Stop() triggers at 1.00 s.
                            // 2) tx.mdx (laid flat at scale 2.60 = ~400 u radius so it never turns edge-on to East/West casts) overlays cyan Death Lines.
                            var impactBase = evPos + Vector3.up * 0.05f;
                            var cracks = owner.SpawnTimed(MdxFissureTelegraph, unit, -1, null, 1.00f, impactBase, fissureRot, destroyImmediate: false);
                            if (cracks != null) { cracks.SetUniformScale(1.85f); cracks.BindClock(unit.Id, 1.00f); cracks.TimeScale = 1.00f; }
                            var web = owner.SpawnTimed(MdxImpactWeb, unit, -1, null, 1.00f, evPos + Vector3.up * 0.08f, fissureRot * Quaternion.Euler(90f, 0f, 0f), destroyImmediate: true);
                            if (web != null) { web.SetUniformScale(2.60f); web.BindClock(unit.Id, 1.00f); web.TimeScale = 1.00f; }
                            owner.PlayPositionalSound(SfxHeavySlam, evPos, unit.TimeScale, unit.Id, 0.72f);
                        }
                        if (own) FollowCamera.Shake(1.35f, 0.14f);
                        return true;

                    case SatsujinkiF.CueFissureErupt:
                        if (IsCuePositionVisible(hidden, ev.Position))
                        {
                            // Exact jo_fbt YY_F2 (L58544-L58567): cleave.mdx (scale 1.85, exact same fissureRot as cleave2.mdx)
                            // erupts straight upward out of the exact same 11 ground crack branches + positional YY-F4.mp3.
                            var cleave = owner.SpawnTimed(MdxFissureCleave, unit, -1, null, 1.00f, evPos + Vector3.up * 0.05f, fissureRot, destroyImmediate: true);
                            if (cleave != null) { cleave.SetUniformScale(1.85f); cleave.BindClock(unit.Id, 1.00f); cleave.TimeScale = 1.00f; }
                            owner.PlayPositionalSound(SfxErupt, evPos, unit.TimeScale, unit.Id, 1.00f);
                        }
                        // Exact jo_fbt YY_F2 (L58586-L58592): shake local victim's camera (0.16 s) as well as caster's camera.
                        if (own || (hasOwnUnit && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 420f))
                        {
                            GameHud.TriggerScreenFlash(new Color(0.88f, 0.95f, 1.00f, 0.22f), new Color(0.06f, 0.10f, 0.14f, 0f), 0.16f);
                            FollowCamera.Shake(1.90f, 0.16f);
                        }
                        return true;

                    case SatsujinkiF.CueSkyReappear:
                        // Exact jo_fbt YY_F2 (L58505): udg_Special_Effects = "" on sky reappear (no invented sky blob).
                        return true;

                    case SatsujinkiF.CueSkySlam:
                        if (IsCuePositionVisible(hidden, ev.Position))
                        {
                            var stomp = owner.SpawnTimed(MdxGroundStomp, unit, -1, null, 0.85f, evPos + Vector3.up * 0.08f, Quaternion.identity, destroyImmediate: true);
                            if (stomp != null) { stomp.SetUniformScale(1.25f); stomp.BindClock(unit.Id, 1.40f); stomp.TimeScale = 1.40f; }
                            var burst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.48f, evPos + Vector3.up * 0.12f, Quaternion.identity, destroyImmediate: true);
                            if (burst != null) { burst.SetUniformScale(1.00f); burst.BindClock(unit.Id, 2.00f); burst.TimeScale = 2.00f; }
                            owner.PlayPositionalSound(SfxHeavySlam, evPos, unit.TimeScale, unit.Id, 1.00f);
                        }
                        if (own || (hasOwnUnit && System.Numerics.Vector2.Distance(lastOwnUnitPos, ev.Position) <= 160f))
                            FollowCamera.Shake(1.65f, 0.16f);
                        return true;
                }
                return true;
            }

            return false;
        }

        static bool IsCuePositionVisible(bool casterHidden, System.Numerics.Vector2 simPos)
        {
            if (simPos.LengthSquared() > 1e-4f && FogOfWarView.TrySampleSimPointVisible(simPos, out bool visible))
                return visible;
            return !casterHidden;
        }

        static Quaternion FacingRot(System.Numerics.Vector2 facing)
        {
            if (facing.LengthSquared() <= 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(new Vector3(facing.X, 0f, facing.Y), Vector3.up);
        }

        static string PickClip(Animation anim, string preferred, string fallback1 = null, string fallback2 = null, string fallback3 = null)
        {
            if (anim == null) return preferred;
            if (!string.IsNullOrEmpty(preferred) && anim[preferred] != null) return preferred;
            if (!string.IsNullOrEmpty(fallback1) && anim[fallback1] != null) return fallback1;
            if (!string.IsNullOrEmpty(fallback2) && anim[fallback2] != null) return fallback2;
            if (!string.IsNullOrEmpty(fallback3) && anim[fallback3] != null) return fallback3;
            return null;
        }

        static void EnsurePhaseClipSynced(UnitViews.Entry e, Unit unit, string clip, float targetTime, float rate, float fade)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(clip)) return;
            var st = e.Animation[clip];
            if (st == null) return;
            float clamped = Mathf.Clamp(targetTime, 0f, Mathf.Max(0f, st.length - 0.01f));
            float scaled = rate * Mathf.Max(0f, unit.TimeScale);
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                st.time = clamped;
                st.speed = scaled;
                e.Clip = clip;
                e.ActionBaseRate = rate;
                if (fade > 0.001f) e.Animation.CrossFade(clip, fade, PlayMode.StopAll);
                else e.Animation.Play(clip, PlayMode.StopAll);
            }
            else
            {
                if (Mathf.Abs(st.time - clamped) > 0.06f)
                    st.time = clamped;
                st.speed = scaled;
                e.ActionBaseRate = rate;
            }
        }

        static void EnsureClipFrom(UnitViews.Entry e, Unit unit, string clip, float startTime, float rate, float fade)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(clip)) return;
            var st = e.Animation[clip];
            if (st == null) return;
            float scaled = rate * Mathf.Max(0f, unit.TimeScale);
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                st.speed = scaled;
                e.Clip = clip;
                e.ActionBaseRate = rate;
                if (fade > 0.001f) e.Animation.CrossFade(clip, fade, PlayMode.StopAll);
                else e.Animation.Play(clip, PlayMode.StopAll);
            }
            else
            {
                st.speed = scaled;
                e.ActionBaseRate = rate;
            }
        }

        static void EnsureFrozenAt(UnitViews.Entry e, string clip, float holdTime)
        {
            if (e?.Animation == null || string.IsNullOrEmpty(clip)) return;
            var st = e.Animation[clip];
            if (st == null) return;
            st.time = Mathf.Clamp(holdTime, 0f, Mathf.Max(0f, st.length - 0.01f));
            st.speed = 0f;
            e.ActionBaseRate = 0f;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                e.Clip = clip;
                e.Animation.Play(clip, PlayMode.StopAll);
            }
        }
    }
}
