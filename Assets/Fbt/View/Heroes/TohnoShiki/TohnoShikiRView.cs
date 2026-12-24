using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation controller for Tohno Shiki R (<see cref="TohnoShikiR"/>, 17·Split / <c>jo_fbt YY_F</c>):
    /// crouch windup with afterimages, slow-mo leap, flash-through passage trail, centered 17-slash
    /// dimensional cage with Mystic Eyes Death-Line accents, and glass-shatter climax synced with <c>YY-F3</c>.
    /// </summary>
    internal sealed class TohnoShikiRView
    {
        const string MdxCastCircle = "war3mapimported/sprint_cast_base.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxDimensionSlash = "war3mapimported/slash_sb3.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxHitSparkCrimson = "war3mapimported/qqqqqr.mdx";
        const string MdxDeathLineCyan = "war3mapimported/re1.mdx";
        const string MdxDeathLineRed = AbilityVisual.TohnoSajuDeathLineRedMdx;
        const string MdxDeathShatter = "war3mapimported/deathanimve.mdx";
        const string MdxBloodMist = "war3mapimported/kuriyamaq.mdx";

        internal const string SfxWindup = "TohnoShiki/YY-F2";
        const string SfxWindupVoice = "TohnoShiki/YY-FYY";
        const string SfxHitFlash = "TohnoShiki/YY-F4";
        const string SfxHitVoice = "TohnoShiki/YY-FYY2";
        const string SfxCutTick = "TohnoShiki/YY-F1";
        const string SfxFinish = "TohnoShiki/YY-F3";

        // Measured slash_sb3.mdx visible beam midpoint along local +Y at scale=1.0 (PIVT Z=130 * 0.0065 m/u).
        const float DimensionSlashPivotY = 0.855f;
        // Rotates qqqqq.mdx warm orange Flame4 sparks to crisp electric ice-cyan for Base/True Tohno.
        const float CyanSparkHueShift = 0.54f;
        // Rotates deathanimve.mdx cyan glass shards to crimson for Satsujinki while keeping full luminance.
        const float SajuShatterHueShift = 0.46f;

        static readonly Color TohnoGhostTint = new Color(0.92f, 0.96f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.14f, 0.24f, 0.42f, 1f);
        static readonly Color SajuGhostTint = new Color(1.00f, 0.88f, 0.90f, 1f);
        static readonly Color SajuGhostGlow = new Color(0.42f, 0.08f, 0.14f, 1f);
        // Tint colors slash_sb3's white-cyan core vivid scarlet-red (HueShift alone leaves the white core pale pink).
        static readonly Color SajuSlashTint = new Color(1.00f, 0.16f, 0.22f, 1.00f);
        static readonly Color SajuShatterTint = new Color(1.00f, 0.55f, 0.58f, 1.00f);

        int slashCounter;
        int windupGhostCount;
        float nextLeapGhostAt;
        readonly List<int> activeVictimIds = new List<int>(8);

        public void Reset()
        {
            slashCounter = 0;
            windupGhostCount = 0;
            nextLeapGhostAt = 0f;
            activeVictimIds.Clear();
        }

        void SyncVictims(TohnoShikiR rAb)
        {
            if (rAb == null || rAb.SlashedTargetIds.Count == 0)
                return;
            activeVictimIds.Clear();
            var ids = rAb.SlashedTargetIds;
            for (int i = 0; i < ids.Count; i++)
                activeVictimIds.Add(ids[i]);
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            bool hidden,
            bool sajuForm)
        {
            if (!(TohnoShikiR.Of(unit) is TohnoShikiR tr) || tr.Phase == TohnoRPhase.None)
                return false;

            string windupClip = sajuForm ? "spell_throw_three" : "birth";
            string leapClip = sajuForm ? "spell_throw_four" : "spell_three_alternate";
            string slashClip = sajuForm ? "spell_channel_three" : "spell_ready_alternate";
            Color gTint = sajuForm ? SajuGhostTint : TohnoGhostTint;
            Color gGlow = sajuForm ? SajuGhostGlow : TohnoGhostGlow;

            if (tr.Phase == TohnoRPhase.Windup)
            {
                TohnoShikiLoadoutView.EnsureLoopingOrHeldClip(e, unit, windupClip, sajuForm ? 0.68f : 0f, sajuForm ? 0.90f : 0.50f);
                // Drive 7 frozen crouch afterimages from sim tr.Timer (WC3 ticks 5/10/15/20/25/30/33 = 0.10..0.65 s),
                // snapshotting the caster's live pose (animRate = 0) instead of WC3's fast-forward workaround.
                float nextWindupAt = windupGhostCount < 6 ? (windupGhostCount + 1) * 0.10f : 0.65f;
                if (!hidden && windupGhostCount < 7 && tr.Timer + 1e-4f >= nextWindupAt)
                {
                    windupGhostCount++;
                    if (e.ModelPrefab != null && e.Transform != null)
                    {
                        float clipTime = e.Animation != null && e.Animation[windupClip] is AnimationState st
                            ? st.time
                            : (sajuForm ? 0.68f : 0f);
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            windupClip,
                            clipTime,
                            ownerEntryIndex: entryIndex,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0f,
                            startAlpha: 0.32f,
                            fadeDelay: 0.24f,
                            fadeDuration: 0.24f,
                            tint: gTint,
                            glow: gGlow,
                            hideWithOwner: true);
                    }
                }
            }
            else if (tr.Phase == TohnoRPhase.Leaping)
            {
                TohnoShikiLoadoutView.EnsureLoopingOrHeldClip(e, unit, leapClip, sajuForm ? 0.15f : 0f, sajuForm ? 0.95f : 1.00f);
                if (!hidden && tr.Timer + 1e-4f >= nextLeapGhostAt)
                {
                    nextLeapGhostAt = tr.Timer + 0.12f;
                    if (e.ModelPrefab != null && e.Transform != null)
                    {
                        float clipTime = e.Animation != null && e.Animation[leapClip] is AnimationState st ? st.time : (sajuForm ? 0.15f : 0f);
                        owner.SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            leapClip,
                            clipTime,
                            ownerEntryIndex: entryIndex,
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0f,
                            startAlpha: 0.49f,
                            fadeDelay: 0.06f,
                            fadeDuration: 0.32f,
                            tint: gTint,
                            glow: gGlow,
                            hideWithOwner: true);
                    }
                }
            }
            else if (tr.Phase == TohnoRPhase.Slashing)
            {
                TohnoShikiLoadoutView.EnsureLoopingOrHeldClip(e, unit, slashClip, 0f, 1.00f);
            }

            return true;
        }

        public void OnAbilityCue(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            TohnoShikiR rAb,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool sajuForm,
            bool isSajuUnit,
            Vector3 casterWorld,
            Vector3 cueWorld,
            Quaternion fwd)
        {
            switch (ev.SecondaryId)
            {
                case TohnoShikiR.CueWindup:
                    slashCounter = 0;
                    windupGhostCount = 0;
                    nextLeapGhostAt = 0.12f;
                    activeVictimIds.Clear();
                    if (!hidden)
                    {
                        if (sajuForm)
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_throw_three", 0.68f, 0.90f, 0.68f, -1f, 0.10f);
                        else
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "birth", 0f, 0.50f, 0.68f, -1f, 0.12f);
                        var circle = owner.SpawnTimed(MdxCastCircle, unit, -1, null, 0.30f, casterWorld + Vector3.up * 0.07f, fwd, destroyImmediate: true);
                        if (circle != null) circle.Scale = 2.50f;
                        UnitViews.PlaySound(e, SfxWindup, 0.90f);
                        UnitViews.PlaySound(e, isSajuUnit ? TohnoShikiAudio.SajuTohnoKill1 : SfxWindupVoice, 0.92f);
                    }
                    break;

                case TohnoShikiR.CueLeap:
                    nextLeapGhostAt = 0.12f;
                    if (!hidden)
                    {
                        if (sajuForm)
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_throw_four", 0.15f, 0.95f, 1.70f, -1f, 0.08f);
                        else
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_three_alternate", 0f, 1.00f, 1.70f, -1f, 0.10f);
                    }
                    break;

                case TohnoShikiR.CueHitLand:
                    slashCounter = 0;
                    SyncVictims(rAb);
                    if (!hidden)
                    {
                        if (sajuForm)
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_channel_three", 0f, 1.00f, 0.60f, 1.00f, 0.00f);
                        else
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_ready_alternate", 0f, 1.00f, 0.60f, 1.00f, 0.00f);

                        // Connect contact point -> +400u landing point with fading pass-through ghosts + horizontal slash line.
                        SpawnPassThroughTrail(owner, e, entryIndex, unit, cueWorld, casterWorld, fwd, sajuForm, isSajuUnit);

                        // Immediate Death-Line cut + sparks attached directly to each hit enemy's chest (WC3 chest attachment).
                        SpawnChestBurstOnVictims(owner, unit, activeVictimIds, ev.Position, rAb.SlashRadius, cueWorld, fwd, isSajuUnit,
                            sparkScale: 1.35f, sparkDur: 0.55f, deathLineScale: 1.25f, deathLineRate: 1.35f, deathLineDur: 0.30f);

                        // Ground landing shockwave anchoring Tohno's crouched finish pose.
                        var landBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.68f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: false);
                        if (landBurst != null)
                        {
                            landBurst.Scale = 0.90f;
                            landBurst.BindClock(unit.Id, 1.45f);
                            landBurst.TimeScale = 1.45f;
                        }

                        UnitViews.PlaySound(e, SfxHitFlash, 0.86f);
                        UnitViews.PlaySound(e, isSajuUnit ? TohnoShikiAudio.SajuTohnoKill2 : SfxHitVoice, 0.95f);
                    }
                    if (own) FollowCamera.Shake(1.35f, 0.12f);
                    break;

                case TohnoShikiR.CueSlashTick:
                    slashCounter++;
                    SyncVictims(rAb);
                    if (!hidden)
                    {
                        float angle = slashCounter * 137.5f * Mathf.Deg2Rad;
                        // Tight radial spread (0.05..0.52 m) so all 17 cuts cross directly through each struck target.
                        float radial = 0.05f + ((slashCounter * 37) % 100) * 0.0047f;
                        float h = 0.35f + ((slashCounter * 53) % 100) * 0.0080f;
                        var offset = new Vector3(Mathf.Cos(angle) * radial, h, Mathf.Sin(angle) * radial);
                        var cutRot = Quaternion.Euler(
                            ((slashCounter * 67) % 136) - 68f,
                            (slashCounter * 113) % 360f,
                            ((slashCounter * 89) % 160) - 80f);
                        float cutScale = 1.55f + (slashCounter % 3) * 0.15f; // 1.55..1.85 compact cage around target
                        Vector3 soundCenter = cueWorld + offset;
                        bool spawnedOnVictim = false;
                        var world = owner.ActiveWorld;
                        if (world != null && activeVictimIds.Count > 0)
                        {
                            for (int i = 0; i < activeVictimIds.Count; i++)
                            {
                                var v = world.GetUnit(activeVictimIds[i]);
                                if (v == null || !v.IsAlive || v.IsHiddenFromMap || v.IsProtected) continue;
                                Vector3 vWorld = WorldScale.ToWorld(v.Position, world.UnitHeight(v));
                                Vector3 center = vWorld + offset;
                                if (!spawnedOnVictim) soundCenter = center;
                                spawnedOnVictim = true;
                                SpawnDimensionSlash(owner, unit, center, cutRot, cutScale, 0.54f, 1.00f, isSajuUnit, destroyImmediate: false);
                            }
                        }
                        if (!spawnedOnVictim)
                            SpawnDimensionSlash(owner, unit, soundCenter, cutRot, cutScale, 0.54f, 1.00f, isSajuUnit, destroyImmediate: false);

                        // Attach chest sparks (odd ticks) and Mystic Eyes Death-Line accents (ticks 5 & 11) to each hit enemy's chest.
                        bool spawnSpark = (slashCounter & 1) == 1;
                        bool spawnEyeLine = TohnoShikiCombo.IsActive(unit) && (slashCounter == 5 || slashCounter == 11);
                        if (spawnSpark || spawnEyeLine)
                        {
                            SpawnChestBurstOnVictims(owner, unit, activeVictimIds, ev.Position, rAb.SlashRadius, cueWorld, fwd, isSajuUnit,
                                sparkScale: spawnSpark ? 1.15f : 0f, sparkDur: 0.48f,
                                deathLineScale: spawnEyeLine ? 1.10f : 0f, deathLineRate: 1.45f, deathLineDur: 0.28f);
                        }

                        if ((slashCounter & 1) == 1)
                        {
                            float pitch = 0.98f + (slashCounter / 17f) * 0.08f;
                            owner.PlayPositionalSound(SfxCutTick, soundCenter, unit.TimeScale, unit.Id, 0.40f, pitchScale: pitch);
                        }
                    }
                    break;

                case TohnoShikiR.CueFinish:
                    SyncVictims(rAb);
                    if (!hidden)
                    {
                        e.ActionRemaining = 0.08f;
                        e.PlayOutRate = 1.00f;

                        // Climax glass shatter + final Death-Line + blood burst attached to each hit/killed enemy's chest.
                        SpawnChestFinishOnVictims(owner, unit, activeVictimIds, ev.Position, rAb.SlashRadius, cueWorld, fwd, isSajuUnit);

                        owner.PlayPositionalSound(SfxFinish, cueWorld + Vector3.up * 0.95f, unit.TimeScale, unit.Id, 0.88f);
                    }
                    activeVictimIds.Clear();
                    if (own) FollowCamera.Shake(1.25f, 0.11f);
                    break;

                case TohnoShikiR.CueMissLand:
                    if (!hidden)
                    {
                        if (sajuForm)
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "tiaoyuezhanji", 1.10f, 1.00f, 0.46f, 1.00f, 0.06f);
                        else
                            TohnoShikiLoadoutView.PlayClipAt(e, unit, "spell_four_alternate", 0f, 1.65f, 0.54f, -1f, 0.10f);
                        var missBurst = owner.SpawnTimed(MdxBurst, unit, -1, null, 0.52f, casterWorld + Vector3.up * 0.08f, fwd, destroyImmediate: false);
                        if (missBurst != null)
                        {
                            missBurst.Scale = 0.80f;
                            missBurst.BindClock(unit.Id, 1.80f);
                            missBurst.TimeScale = 1.80f;
                        }
                    }
                    if (own) FollowCamera.Shake(0.45f, 0.06f);
                    break;
            }
        }

        static void SpawnPassThroughTrail(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Unit unit,
            Vector3 impactWorld,
            Vector3 landWorld,
            Quaternion fwd,
            bool sajuForm,
            bool isSajuUnit)
        {
            Vector3 span = landWorld - impactWorld;
            float dist = new Vector2(span.x, span.z).magnitude;
            Quaternion travelRot = dist > 0.15f
                ? Quaternion.LookRotation(new Vector3(span.x, 0f, span.z).normalized, Vector3.up)
                : fwd;

            // Horizontal slash_sb3 beam runs along WC3 +Y (Unity -X), so +90 deg yaw aligns it straight along travelRot.
            Vector3 passMid = Vector3.Lerp(impactWorld, landWorld, 0.45f) + Vector3.up * 0.95f;
            Quaternion passRot = travelRot * Quaternion.Euler(0f, 90f, 0f);
            float passScale = Mathf.Clamp(dist * 0.50f, 1.35f, 2.05f);
            SpawnDimensionSlash(owner, unit, passMid, passRot, passScale, 0.42f, 1.35f, isSajuUnit, destroyImmediate: false);

            if (e.ModelPrefab == null || dist < 0.75f)
                return;

            string leapClip = sajuForm ? "spell_zhanji" : "spell_three_alternate";
            float clipTime = sajuForm ? 0.48f : 0.28f;
            Color gTint = sajuForm ? SajuGhostTint : TohnoGhostTint;
            Color gGlow = sajuForm ? SajuGhostGlow : TohnoGhostGlow;

            for (int i = 0; i < 3; i++)
            {
                float frac = i == 0 ? 0.22f : (i == 1 ? 0.54f : 0.82f);
                float lift = i == 0 ? 0.48f : (i == 1 ? 0.20f : 0.04f);
                float alpha = i == 0 ? 0.48f : (i == 1 ? 0.36f : 0.26f);
                Vector3 pos = Vector3.Lerp(impactWorld, landWorld, frac) + Vector3.up * lift;
                owner.SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    pos,
                    travelRot,
                    leapClip,
                    clipTime,
                    ownerEntryIndex: entryIndex,
                    timeScale: unit.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0f,
                    startAlpha: alpha,
                    fadeDelay: 0.04f + i * 0.02f,
                    fadeDuration: 0.22f + i * 0.03f,
                    tint: gTint,
                    glow: gGlow,
                    hideWithOwner: true);
            }
        }

        static void SpawnDimensionSlash(
            UnitViews owner,
            Unit unit,
            Vector3 worldCenter,
            Quaternion rot,
            float scale,
            float duration,
            float timeScale,
            bool crimson,
            bool destroyImmediate)
        {
            var origin = worldCenter - rot * Vector3.up * (DimensionSlashPivotY * scale);
            var fx = owner.SpawnTimed(MdxDimensionSlash, unit, -1, null, duration, origin, rot, destroyImmediate: destroyImmediate);
            if (fx != null)
            {
                fx.Scale = scale;
                if (Mathf.Abs(timeScale - 1f) > 0.01f)
                {
                    fx.BindClock(unit.Id, timeScale);
                    fx.TimeScale = timeScale;
                }
                if (crimson) fx.SetTint(SajuSlashTint);
            }
        }

        static void SpawnChestBurstOnVictims(
            UnitViews owner,
            Unit caster,
            List<int> victimIds,
            System.Numerics.Vector2 impactCenter,
            float slashRadius,
            Vector3 fallbackWorld,
            Quaternion fwd,
            bool crimson,
            float sparkScale,
            float sparkDur,
            float deathLineScale,
            float deathLineRate,
            float deathLineDur)
        {
            bool anyVictim = false;
            var world = owner.ActiveWorld;
            if (world != null && caster != null)
            {
                if (victimIds != null && victimIds.Count > 0)
                {
                    for (int i = 0; i < victimIds.Count; i++)
                    {
                        var u = world.GetUnit(victimIds[i]);
                        if (u == null || u == caster || world.AreAllies(caster, u) || !u.IsAlive || u.IsHiddenFromMap || u.IsProtected)
                            continue;
                        if (AttachChestBurst(owner, caster, u.Id, crimson, sparkScale, sparkDur, deathLineScale, deathLineRate, deathLineDur))
                            anyVictim = true;
                    }
                }
                else
                {
                    var units = world.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u == null || u == caster || world.AreAllies(caster, u) || !u.IsAlive || u.IsHiddenFromMap || u.IsProtected)
                            continue;
                        if (System.Numerics.Vector2.Distance(impactCenter, u.Position) > slashRadius + u.ExtraHullRadius)
                            continue;
                        if (AttachChestBurst(owner, caster, u.Id, crimson, sparkScale, sparkDur, deathLineScale, deathLineRate, deathLineDur))
                            anyVictim = true;
                    }
                }
            }

            if (!anyVictim)
            {
                Vector3 chestPos = fallbackWorld + Vector3.up * 0.95f;
                if (sparkScale > 0f)
                    SpawnMatchedSpark(owner, caster, chestPos, fwd, sparkScale, sparkDur, crimson);
                if (deathLineScale > 0f)
                    SpawnDeathLineAccent(owner, caster, chestPos, fwd, deathLineScale, deathLineRate, deathLineDur, crimson);
            }
        }

        static bool AttachChestBurst(
            UnitViews owner,
            Unit caster,
            int targetId,
            bool crimson,
            float sparkScale,
            float sparkDur,
            float deathLineScale,
            float deathLineRate,
            float deathLineDur)
        {
            bool hit = false;
            if (sparkScale > 0f)
            {
                var sp = owner.SpawnWc3ChestEffect(crimson ? MdxHitSparkCrimson : MdxHitSpark, caster, targetId, sparkDur, sparkScale);
                if (sp != null)
                {
                    hit = true;
                    if (!crimson) sp.SetHueShift(CyanSparkHueShift);
                }
            }
            if (deathLineScale > 0f)
            {
                var dl = owner.SpawnWc3ChestEffect(crimson ? MdxDeathLineRed : MdxDeathLineCyan, caster, targetId, deathLineDur, deathLineScale);
                if (dl != null)
                {
                    hit = true;
                    dl.BindClock(caster.Id, deathLineRate);
                    dl.TimeScale = deathLineRate;
                }
            }
            return hit;
        }

        static void SpawnChestFinishOnVictims(
            UnitViews owner,
            Unit caster,
            List<int> victimIds,
            System.Numerics.Vector2 impactCenter,
            float slashRadius,
            Vector3 fallbackWorld,
            Quaternion fwd,
            bool crimson)
        {
            bool anyVictim = false;
            var world = owner.ActiveWorld;
            if (world != null && caster != null)
            {
                if (victimIds != null && victimIds.Count > 0)
                {
                    for (int i = 0; i < victimIds.Count; i++)
                    {
                        var u = world.GetUnit(victimIds[i]);
                        if (u == null || u == caster || world.AreAllies(caster, u) || u.IsHiddenFromMap || u.IsProtected)
                            continue;
                        if (AttachChestFinish(owner, caster, u.Id, crimson))
                            anyVictim = true;
                    }
                }
                else
                {
                    var units = world.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        // Include enemies killed on the final slash so lethal R still shatters right on their chest.
                        if (u == null || u == caster || world.AreAllies(caster, u) || u.IsHiddenFromMap || u.IsProtected)
                            continue;
                        if (System.Numerics.Vector2.Distance(impactCenter, u.Position) > slashRadius + u.ExtraHullRadius)
                            continue;
                        if (AttachChestFinish(owner, caster, u.Id, crimson))
                            anyVictim = true;
                    }
                }
            }

            if (!anyVictim)
            {
                var shatter = owner.SpawnTimed(MdxDeathShatter, caster, -1, null, 1.10f, fallbackWorld + Vector3.up * 1.00f, fwd, destroyImmediate: true);
                if (shatter != null) ConfigureShatter(shatter, caster.Id, crimson);
                SpawnDeathLineAccent(owner, caster, fallbackWorld + Vector3.up * 0.98f, fwd, 1.45f, 1.30f, 0.38f, crimson);
                var mist = owner.SpawnTimed(MdxBloodMist, caster, -1, null, 0.80f, fallbackWorld + Vector3.up * 0.65f, fwd, destroyImmediate: false);
                if (mist != null)
                {
                    mist.Scale = 0.75f;
                    mist.BindClock(caster.Id, 1.25f);
                    mist.TimeScale = 1.25f;
                }
            }
        }

        static bool AttachChestFinish(UnitViews owner, Unit caster, int targetId, bool crimson)
        {
            bool hit = false;
            var shatter = owner.SpawnWc3ChestEffect(MdxDeathShatter, caster, targetId, 1.10f, 2.75f, destroyImmediate: true);
            if (shatter != null)
            {
                hit = true;
                ConfigureShatter(shatter, caster.Id, crimson);
            }

            var finCut = owner.SpawnWc3ChestEffect(crimson ? MdxDeathLineRed : MdxDeathLineCyan, caster, targetId, 0.38f, 1.45f);
            if (finCut != null)
            {
                hit = true;
                finCut.BindClock(caster.Id, 1.30f);
                finCut.TimeScale = 1.30f;
            }

            var mist = owner.SpawnWc3ChestEffect(MdxBloodMist, caster, targetId, 0.80f, 0.75f);
            if (mist != null)
            {
                hit = true;
                mist.BindClock(caster.Id, 1.25f);
                mist.TimeScale = 1.25f;
            }
            return hit;
        }

        static void ConfigureShatter(VfxPlayer.Effect shatter, int clockUnitId, bool crimson)
        {
            shatter.Scale = 2.75f;
            shatter.BindClock(clockUnitId, 1.95f);
            shatter.TimeScale = 1.95f;
            if (crimson)
            {
                shatter.SetHueShift(SajuShatterHueShift);
                shatter.SetTint(SajuShatterTint);
            }
            shatter.Stop(); // Enter SEQ[1] Death glass-shard burst immediately.
        }

        static void SpawnDeathLineAccent(
            UnitViews owner,
            Unit unit,
            Vector3 worldPos,
            Quaternion rot,
            float scale,
            float timeScale,
            float duration,
            bool crimson)
        {
            var fx = owner.SpawnTimed(crimson ? MdxDeathLineRed : MdxDeathLineCyan, unit, -1, null, duration, worldPos, rot, destroyImmediate: false);
            if (fx != null)
            {
                fx.Scale = scale;
                fx.BindClock(unit.Id, timeScale);
                fx.TimeScale = timeScale;
            }
        }

        static void SpawnMatchedSpark(
            UnitViews owner,
            Unit unit,
            Vector3 worldPos,
            Quaternion rot,
            float scale,
            float duration,
            bool crimson)
        {
            var fx = owner.SpawnTimed(crimson ? MdxHitSparkCrimson : MdxHitSpark, unit, -1, null, duration, worldPos, rot, destroyImmediate: false);
            if (fx != null)
            {
                fx.Scale = scale;
                if (!crimson) fx.SetHueShift(CyanSparkHueShift);
            }
        }
    }
}
