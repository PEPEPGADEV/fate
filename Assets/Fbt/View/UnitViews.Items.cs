using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly string[] StrashilkaHitSounds = { "Items/Strashilka/BS-Hit2", "Items/Strashilka/BS-Hit3" };
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        readonly Dictionary<int, (Renderer[] renderers, Color color)> appliedWardColors = new Dictionary<int, (Renderer[], Color)>();

        void ShowItemVisuals(Entry e, Simulation world, Unit unit, bool hidden, bool friendly, bool camoHidden)
        {
            bool hasGuard = !hidden && unit.IsAlive && HasPersistentDefense(unit);
            SyncLoopEffect(ref e.GuardCharmFx, hasGuard, "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
                unit.Id, HitPos(e), e.Transform.rotation, destroyOnEnd: true);

            var dante = !hidden ? DanteClockModifier.Of(unit) : null;
            if (dante != null)
            {
                SyncLoopEffect(ref e.DanteClockFx, true, "particles/main/items/dante_clock/shrine_recharge_timer.vpcf",
                    unit.Id, e.Transform.position, e.Transform.rotation,
                    onSpawn: fx => VfxPlayer.SetControlPointValue(fx, 24, new Vector3(202f, 150f, 61f)));
            }
            else if (e.DanteClockFx != null)
            {
                e.DanteClockFx.Destroy();
                e.DanteClockFx = null;
            }

            var poison = !hidden && unit.IsAlive ? HitogamiPoisonModifier.Of(unit) : null;
            SyncLoopEffect(ref e.HitogamiPoisonFx, poison != null, ItemVisual.HitogamiRatPoisonMdx,
                unit.Id, e.Transform.position + Vector3.up * 0.45f, Quaternion.identity, destroyOnEnd: true,
                onSpawn: fx =>
                {
                    fx.SetUniformScale(0.95f);
                    if (fx.Mdx != null) fx.Mdx.Tint = new System.Numerics.Vector4(0.65f, 1.35f, 0.42f, 0.85f);
                });

            if (unit.Loadout != Loadouts.Squash && unit.Loadout != Loadouts.StrashilkaMine && unit.Loadout != Loadouts.HitogamiRat)
            {
                var flat = unit.IsAlive ? SquashFlattenedModifier.Of(unit) : null;
                if (flat != null)
                {
                    e.SquashFlattenHold = 0f;
                    e.SquashFlattenElapsed = 0f;
                    float subTickDt = frameInterpT * Simulation.TickDt * unit.TimeScale;
                    float smoothRem = Mathf.Max(0f, flat.Remaining - subTickDt);
                    float smoothElapsed = Mathf.Max(0f, flat.TotalDuration - smoothRem);
                    float squishT = Mathf.Clamp01(smoothElapsed / 0.10f);
                    float squishEase = 1f - (1f - squishT) * (1f - squishT);
                    if (smoothRem >= 0.20f)
                    {
                        float xz = Mathf.Lerp(1f, 1.58f, squishEase);
                        float y = Mathf.Lerp(1f, 0.08f, squishEase);
                        e.Transform.localScale = new Vector3(xz, y, xz);
                    }
                    else
                    {
                        float pop = Mathf.Clamp01(1f - smoothRem / 0.20f);
                        float bounce = Mathf.Sin(pop * Mathf.PI) * 0.14f;
                        float xz = Mathf.Lerp(1.58f, 1f, pop) - bounce * 0.5f;
                        float y = Mathf.Lerp(0.08f, 1f, pop) + bounce;
                        e.Transform.localScale = new Vector3(xz, y, xz);
                    }
                }
                else if (!unit.IsAlive && e.SquashFlattenHold > 0f)
                {
                    if (!wasWorldPaused)
                    {
                        float dtScaled = frameDt * unit.TimeScale;
                        e.SquashFlattenHold = Mathf.Max(0f, e.SquashFlattenHold - dtScaled);
                        e.SquashFlattenElapsed += dtScaled;
                    }
                    float squishT = Mathf.Clamp01(e.SquashFlattenElapsed / 0.10f);
                    float squishEase = 1f - (1f - squishT) * (1f - squishT);
                    e.Transform.localScale = new Vector3(
                        Mathf.Lerp(1f, 1.58f, squishEase),
                        Mathf.Lerp(1f, 0.08f, squishEase),
                        Mathf.Lerp(1f, 1.58f, squishEase));
                }
                else
                {
                    if (unit.IsAlive) { e.SquashFlattenHold = 0f; e.SquashFlattenElapsed = 0f; }
                    if (e.Transform.localScale != Vector3.one)
                        e.Transform.localScale = Vector3.one;
                }
            }

            var kaleidoscope = unit.IsAlive ? KaleidoscopeModifier.Of(unit) : null;
            if (kaleidoscope != null && (friendly || IsPointVisible(kaleidoscope.MarkedPosition)))
            {
                var markWorld = WorldScale.ToWorld(kaleidoscope.MarkedPosition);
                float progress = kaleidoscope.TotalDuration > 1e-4f
                    ? Mathf.Clamp01(1f - kaleidoscope.Remaining / kaleidoscope.TotalDuration)
                    : 1f;
                float spinDeg = progress * 240f;
                var baseCol = friendly
                    ? new Color(0.28f, 0.78f, 1.00f, 0.44f)
                    : new Color(0.95f, 0.34f, 0.72f, 0.44f);
                var glowCol = friendly
                    ? new Color(0.56f, 0.90f, 1.00f, 0.85f)
                    : new Color(1.00f, 0.48f, 0.82f, 0.85f);
                PushAoeZoneDecal(markWorld, 92f, baseCol, glowCol, yawDeg: spinDeg, dashed: true);
                PushAoeZoneDecal(markWorld, 64f, baseCol * new Color(1f, 1f, 1f, 0.65f), glowCol * new Color(1f, 1f, 1f, 0.85f), yawDeg: -spinDeg * 0.75f, dashed: false);
                PushAoeFillPulseDecal(markWorld, 92f, progress, glowCol * new Color(1f, 1f, 1f, 0.55f), yawDeg: spinDeg);
            }

            var vanish = !hidden && unit.IsAlive ? VanishStepModifier.Of(unit) : null;
            float vanishAlpha = vanish != null && !vanish.Hidden ? Mathf.Clamp01(1f - vanish.FadeProgress) : 1f;
            float dissolveAlpha = 1f;
            Color dissolveTint = Color.white;
            bool hasDissolve = !hidden && unit.IsAlive && e.LoadoutView != null
                && e.LoadoutView.TryGetDissolveVisual(unit, out dissolveAlpha, out dissolveTint);
            float combinedAlpha = vanishAlpha * Mathf.Clamp01(dissolveAlpha);
            bool camouflaged = !hidden && unit.IsAlive && unit.IsCamouflaged;
            bool stealth = !hidden && unit.IsAlive && ((unit.IsInvisible && e.LoadoutView?.StaysSolidWhenInvisible != true) || (camouflaged && !camoHidden));
            float silhouetteBlend = !hidden && unit.IsAlive && unit != ActiveOwnUnit && unit.Kind == UnitKind.Hero
                ? IllusionCameraFocus.SilhouetteBlend01
                : 0f;
            float hostileRedFlicker = 0f;
            if (!hidden && unit.IsAlive && unit != ActiveOwnUnit && unit.Kind != UnitKind.Ward)
            {
                TryGetLocalHostileDisguise(ActiveOwnUnit, unit, out float flickerStrength);
                if (flickerStrength > 0.01f)
                    hostileRedFlicker = EvaluateHostileAllyRedFlicker(IllusionFlickerClock, unit.Id, flickerStrength);
            }
            if (silhouetteBlend > 0.25f && e.Ring != null && e.Ring.enabled)
                e.Ring.enabled = false;
            if (unit.Kind != UnitKind.Ward)
            {
                float corruption = !hidden && unit.IsAlive && unit.IsCorruptedOrOwnedByCorrupted ? 1f : 0f;
                Vector4 chromaticSever = default;
                if (!hidden && unit.TryGetChromaticDrain(out int sevCuts, out int sevMask, out float sevFlash))
                    chromaticSever = new Vector4(sevCuts, sevMask, sevFlash, sevCuts >= 10 ? 1f : 0f);
                Color baseTint = hasDissolve ? dissolveTint : (stealth ? StealthTint : Color.white);
                if (silhouetteBlend > 0.01f)
                    baseTint = Color.Lerp(baseTint, new Color(0.012f, 0.008f, 0.018f, 1f), silhouetteBlend);
                else if (hostileRedFlicker > 0.01f)
                    baseTint = Color.Lerp(baseTint, new Color(0.11f, 0.004f, 0.008f, 1f), hostileRedFlicker * 0.96f);
                if (camouflaged && camoHidden)
                    ApplyUnitAlpha(e, combinedAlpha * StealthAlpha, (silhouetteBlend > 0.01f || hostileRedFlicker > 0.01f) ? baseTint : (hasDissolve ? dissolveTint : Color.white), stealth: friendly, chameleon: true, corruption: corruption, chromaticSever: chromaticSever);
                else
                    ApplyUnitAlpha(e, combinedAlpha * (stealth ? StealthAlpha : 1f), baseTint, stealth: stealth, chameleon: false, corruption: corruption, chromaticSever: chromaticSever);
            }

            if (unit.Kind == UnitKind.Ward && unit.IsAlive && e.Renderers != null)
            {
                var wardColor = unit.Loadout == Loadouts.WardSentry
                    ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.58f, 1f);
                if (!appliedWardColors.TryGetValue(unit.Id, out var prev) || prev.renderers != e.Renderers || prev.color != wardColor)
                {
                    appliedWardColors[unit.Id] = (e.Renderers, wardColor);
                    block ??= new MaterialPropertyBlock();
                    for (int i = 0; i < e.Renderers.Length; i++)
                    {
                        var r = e.Renderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(block);
                        block.SetColor(IdBaseColor, wardColor);
                        r.SetPropertyBlock(block);
                    }
                }
            }
        }

        static bool HasPersistentDefense(Unit unit)
        {
            // Avalon renders its own pure golden sanctuary dome — suppress generic blue Guard Charm sphere while active.
            if (ShiroAvalonModifier.Of(unit) != null) return false;
            for (int i = 0; i < unit.Modifiers.Count; i++)
                if (unit.Modifiers[i] is DefenseModifier dm && dm.Persistent) return true;
            return false;
        }

        // attach_chest in neutral_stash.vmdl (chest_root → chest_cog → attach_chest): local +X points up so rays rise from the lid.
        static readonly Vector3 StrashilkaAttachChestLocalPos = new Vector3(0.1236f, 1.694f, 0.053f);
        static readonly Quaternion StrashilkaAttachChestLocalRot =
            Quaternion.LookRotation(new Vector3(0f, 0.9997875f, 0.02061423f), Vector3.left);

        internal static void ComputeStrashilkaBaitPose(Transform mineTransform, out Vector3 position, out Quaternion rotation)
        {
            position = mineTransform.TransformPoint(StrashilkaAttachChestLocalPos);
            rotation = mineTransform.rotation * StrashilkaAttachChestLocalRot;
        }

        bool ShowStrashilka(Entry e, Simulation world, Unit unit, bool hidden)
        {
            if (unit.Loadout == Loadouts.StrashilkaMine)
            {
                var mine = StrashilkaMineAbility.Of(unit);
                if (mine == null) return false;
                if (mine.OpenEvent < e.SeenStrashilkaOpen) e.SeenStrashilkaOpen = mine.OpenEvent;

                e.Transform.localScale = Vector3.one * (1f / 1.5f);
                bool showBait = !hidden && unit.IsAlive && mine.Stage != StrashilkaMineStage.Idle;
                ComputeStrashilkaBaitPose(e.Transform, out var baitPos, out var baitRot);
                SyncLoopEffect(ref e.StrashilkaBaitFx, showBait, "particles/main/items/strashilka/strashilka_bait.vpcf",
                    unit.Id, baitPos, baitRot, destroyOnEnd: true);

                if (!hidden && unit.IsAlive && mine.Stage == StrashilkaMineStage.Armed)
                {
                    float ramp = ItemCatalog.StrashilkaRampDuration;
                    float smoothArmed = mine.ArmedElapsed + (wasWorldPaused ? 0f : frameInterpT * Simulation.TickDt * unit.TimeScale);
                    float chargeFrac = ramp > 1e-4f ? Mathf.Clamp01(smoothArmed / ramp) : 1f;
                    bool full = chargeFrac >= 0.999f;
                    float phase = (wasWorldPaused ? 0f : Time.time) * (full ? 4.2f : 2.4f) + unit.Id;
                    float ringRadius = 92f;
                    Color baseCol = mine.HasSquashPayload
                        ? Color.Lerp(new Color(0.34f, 0.88f, 0.24f, 0.34f), new Color(0.86f, 0.98f, 0.28f, 0.48f), chargeFrac)
                        : Color.Lerp(new Color(0.92f, 0.64f, 0.16f, 0.30f), new Color(0.98f, 0.20f, 0.18f, 0.48f), chargeFrac);
                    Color glowCol = mine.HasSquashPayload
                        ? Color.Lerp(new Color(0.68f, 1.00f, 0.36f, 0.72f), new Color(1.00f, 0.96f, 0.46f, 0.95f), chargeFrac)
                        : Color.Lerp(new Color(1.00f, 0.78f, 0.28f, 0.70f), new Color(1.00f, 0.32f, 0.24f, 0.96f), chargeFrac);
                    PushAoeZoneDecal(e.Transform.position, ringRadius, baseCol, glowCol, yawDeg: phase * 18f, dashed: !full);
                    PushAoeFillPulseDecal(e.Transform.position, ringRadius, chargeFrac, glowCol * new Color(1f, 1f, 1f, full ? 0.52f : 0.40f), yawDeg: -phase * 12f);
                }

                if (mine.OpenEvent > e.SeenStrashilkaOpen)
                {
                    e.SeenStrashilkaOpen = mine.OpenEvent;
                    if (!hidden)
                    {
                        var fx = SpawnTimed("particles/valve/techies/techies_stasis_trap_explode.vpcf", unit, -1, null, 2f, e.Transform.position, Quaternion.identity);
                        fx?.SetControlPoint(0, e.Transform.position, Quaternion.identity);
                    }
                }
                return true;
            }

            if (unit.Loadout == Loadouts.StrashilkaHunter)
            {
                var hunter = StrashilkaHunterAbility.Of(unit);
                if (hunter == null) return false;
                if (hunter.SpawnEvent < e.SeenStrashilkaSpawn) e.SeenStrashilkaSpawn = hunter.SpawnEvent;
                if (hunter.StepEvent < e.SeenStrashilkaStep) e.SeenStrashilkaStep = hunter.StepEvent;
                if (hunter.ThrowEvent < e.SeenStrashilkaThrow) e.SeenStrashilkaThrow = hunter.ThrowEvent;

                if (hunter.SpawnEvent > e.SeenStrashilkaSpawn)
                {
                    e.SeenStrashilkaSpawn = hunter.SpawnEvent;
                    if (!hidden)
                    {
                        SpawnTimed("particles/main/emoji/bo_sinn.vpcf", unit, unit.Id, e.Transform, 5f, e.Transform.position, e.Transform.rotation);
                        if (e.StrashilkaWaitAudio == null)
                        {
                            e.StrashilkaWaitAudio = e.VoiceAudio != null
                                ? ConfigureAudioSource(e.VoiceAudio, spatial: true, minDist: 8f, maxDist: 42f)
                                : AddAudioSource(e.Transform.gameObject, spatial: true, minDist: 8f, maxDist: 42f);
                        }
                        ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio, e.AudioLowPass, unit.TimeScale);
                        PlayOneShotOn(e.StrashilkaWaitAudio, "Items/Strashilka/freddy_laugh");
                        PlayOneShotOn(e.StrashilkaWaitAudio, "Items/Strashilka/freddy_music_box");
                    }
                }

                if (hunter.Stage != StrashilkaHunterStage.Dash && e.StrashilkaWaitAudio != null && e.StrashilkaWaitAudio.isPlaying)
                    e.StrashilkaWaitAudio.Stop();

                if (hunter.Stage == StrashilkaHunterStage.Dash && unit.IsAlive)
                {
                    Play(e, "strashilka", 0.5f * unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f), unit.TimeScale);
                    return true;
                }

                if (hunter.StepEvent > e.SeenStrashilkaStep)
                {
                    e.SeenStrashilkaStep = hunter.StepEvent;
                    int idx = hunter.LastStepIndex;
                    if (!hidden && idx >= 0 && idx < StrashilkaHunterAbility.ComboSteps.Length)
                    {
                        var step = StrashilkaHunterAbility.ComboSteps[idx];
                        PlayFromStart(e, step.Sequence, unit.TimeScale, unit.TimeScale);
                        if (step.Hit)
                        {
                            PlaySound(e, StrashilkaHitSounds[Random.Range(0, StrashilkaHitSounds.Length)]);
                            if (hunter.VictimUnitId >= 0 && hunter.VictimUnitId < entries.Count)
                            {
                                var ve = entries[hunter.VictimUnitId];
                                if (!ve.HiddenByFog && ve.Transform != null && ve.Transform.gameObject.activeSelf)
                                    SpawnTimed("particles/main/vfx/vfx_hit_red.vpcf", unit, hunter.VictimUnitId, ve.HitLocation != null ? ve.HitLocation : ve.Transform, 1f, HitPos(ve), Quaternion.identity, boneAttachment: ve.HitLocation != null);
                            }
                        }
                        if (step.Sounds != null)
                            for (int s = 0; s < step.Sounds.Length; s++)
                                PlaySound(e, step.Sounds[s]);
                        if (step.CloneIndex >= 0)
                        {
                            var cloneFx = SpawnTimed("particles/main/items/strashilka/strashilka_realnostrashno.vpcf", unit, -1, null, 1f, e.Transform.position, e.Transform.rotation);
                            if (cloneFx != null)
                            {
                                cloneFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                                VfxPlayer.SetControlPointValue(cloneFx, 2, new Vector3(step.CloneIndex, 0f, 0f));
                            }
                        }
                    }
                }

                if (hunter.ThrowEvent > e.SeenStrashilkaThrow)
                {
                    e.SeenStrashilkaThrow = hunter.ThrowEvent;
                    if (!hidden)
                    {
                        PlaySound(e, "Items/Strashilka/BS-F5");
                        PlaySound(e, "Items/Strashilka/K-UW-WBZ");
                    }
                }

                if (hunter.Stage == StrashilkaHunterStage.Combo)
                {
                    if (e.Clip != null && e.Animation != null && e.Animation[e.Clip] != null) e.Animation[e.Clip].speed = unit.TimeScale;
                    return true;
                }
                return false;
            }

            return false;
        }

        const float SquashJumpPeakMeters = 4.8f;
        const float SquashSkyFallPeakMeters = 12.5f;
        const float BigBobJumpPeakMeters = 6.2f;
        const float BigBobSkyFallPeakMeters = 14.5f;
        const float SquashLaunchLiftMeters = 0.35f;

        BrunoKatakanaVfx squashKatakanaVfx;

        BrunoKatakanaVfx EnsureSquashKatakanaVfx() => squashKatakanaVfx ??= new BrunoKatakanaVfx(transform);

        void StepSquashKatakana(float dt) => squashKatakanaVfx?.Step(dt, HudChrome.MainCamera);

        void HideAllSquashKatakana() => squashKatakanaVfx?.HideAll();

        void ClearSquashKatakana() => squashKatakanaVfx?.Clear();

        void DisposeSquashKatakana()
        {
            squashKatakanaVfx?.Dispose();
            squashKatakanaVfx = null;
        }

        void ShowSquash(Entry e, Simulation world, Unit unit, Unit ownUnit, bool hidden, bool friendly)
        {
            var squash = SquashAbility.Of(unit);
            if (squash == null || !unit.IsAlive || squash.Stage == SquashStage.Idle)
            {
                e.Transform.localScale = Vector3.one;
                e.SquashMenacingTimer = 0f;
                squashKatakanaVfx?.HideOwner(unit.Id);
                return;
            }

            bool isBigBob = squash.IsBigBob;
            float sizeMult = isBigBob ? DuelState.BigBobVisualScale : 1f;
            float jumpPeak = isBigBob ? BigBobJumpPeakMeters : SquashJumpPeakMeters;
            float skyFallPeak = isBigBob ? BigBobSkyFallPeakMeters : SquashSkyFallPeakMeters;
            float launchLift = SquashLaunchLiftMeters * (isBigBob ? 1.35f : 1f);

            // Sub-tick continuous progress so high-FPS and 0.1x slow-mo stay 100% smooth without tick stepping.
            float smoothElapsed = squash.StageElapsed + frameInterpT * Simulation.TickDt * unit.TimeScale;
            float p = squash.StageDuration > 1e-4f ? Mathf.Clamp01(smoothElapsed / squash.StageDuration) : 1f;
            float jumpY = 0f;
            float tiltZDeg = 0f;
            Vector3 scale = Vector3.one;

            switch (squash.Stage)
            {
                case SquashStage.Armed:
                {
                    // PvZ Squash.reanim anim_idle breathing (sx: 0.95..1.05, sy: 0.92..1.08)
                    float phase = (wasWorldPaused ? 0f : Time.time) * (isBigBob ? 4.4f : 3.8f) + unit.Id * 1.17f;
                    float breath = Mathf.Sin(phase);
                    scale = new Vector3(1f - breath * 0.05f, 1f + breath * 0.08f, 1f - breath * 0.05f);
                    if (!hidden && !isBigBob)
                    {
                        var baseCol = friendly
                            ? new Color(0.36f, 0.86f, 0.22f, 0.26f)
                            : new Color(0.96f, 0.24f, 0.16f, 0.28f);
                        var glowCol = friendly
                            ? new Color(0.58f, 0.98f, 0.34f, 0.46f)
                            : new Color(1.00f, 0.44f, 0.22f, 0.58f);
                        PushAoeZoneDecal(e.Transform.position, ItemCatalog.SquashDetectionRadius, baseCol, glowCol,
                            yawDeg: friendly ? phase * 8f : -phase * 10f, dashed: true);
                    }
                    break;
                }
                case SquashStage.Looking:
                {
                    // PvZ STATE_SQUASH_LOOK (0.80 s): "Hm?!" reaction — stays firmly on ground, cocks head and glares.
                    float cock = p < 0.22f ? (p / 0.22f)
                        : p < 0.82f ? 1f
                        : 1f - (p - 0.82f) / 0.18f;
                    float ease = cock * cock * (3f - 2f * cock);
                    tiltZDeg = ((unit.Id & 1) == 0 ? 1f : -1f) * 11f * ease;
                    scale = new Vector3(1f + 0.04f * ease, 1f - 0.04f * ease, 1f + 0.04f * ease);
                    DrawSquashLandingDecal(squash, ownUnit, friendly, hidden, 0f);
                    break;
                }
                case SquashStage.PreLaunch:
                {
                    if (squash.LaunchedFromChest)
                    {
                        // Bursting out of Strashilka chest lid: rapidly pops out & expands into spring launch.
                        if (p < 0.55f)
                        {
                            float popT = p / 0.55f;
                            float ease = 1f - (1f - popT) * (1f - popT);
                            float xz = Mathf.Lerp(0.22f, 1.24f, ease);
                            float y = Mathf.Lerp(0.18f, 0.78f, ease);
                            scale = new Vector3(xz, y, xz);
                            jumpY = Mathf.Lerp(0.42f, 0.90f, ease);
                        }
                        else
                        {
                            float springT = (p - 0.55f) / 0.45f;
                            float ease = springT * springT * (3f - 2f * springT);
                            scale = new Vector3(Mathf.Lerp(1.24f, 0.86f, ease), Mathf.Lerp(0.78f, 1.24f, ease), Mathf.Lerp(1.24f, 0.86f, ease));
                            jumpY = Mathf.Lerp(0.90f, SquashLaunchLiftMeters, ease);
                        }
                    }
                    else if (p < 0.60f)
                    {
                        // PvZ STATE_SQUASH_PRE_LAUNCH (0.45 s, anim_jumpup): deep coil crouch -> spring release (matches Rising start).
                        float coilT = p / 0.60f;
                        float ease = coilT * coilT * (3f - 2f * coilT);
                        scale = new Vector3(Mathf.Lerp(1f, 1.26f, ease), Mathf.Lerp(1f, 0.62f, ease), Mathf.Lerp(1f, 1.26f, ease));
                    }
                    else
                    {
                        float springT = (p - 0.60f) / 0.40f;
                        float ease = springT * springT * (3f - 2f * springT);
                        scale = new Vector3(Mathf.Lerp(1.26f, 0.86f, ease), Mathf.Lerp(0.62f, 1.24f, ease), Mathf.Lerp(1.26f, 0.86f, ease));
                        jumpY = launchLift * (springT * springT);
                    }
                    DrawSquashLandingDecal(squash, ownUnit, friendly, hidden, p * 0.15f);
                    break;
                }
                case SquashStage.Rising:
                {
                    // PvZ STATE_SQUASH_RISING (0.50 s): seamless rise from launch lift -> peak over LandPosition.
                    float inv = 1f - p;
                    float ease = 1f - inv * inv * inv;
                    jumpY = Mathf.Lerp(launchLift, jumpPeak, ease);
                    float sEase = 1f - inv * inv;
                    scale = new Vector3(Mathf.Lerp(0.86f, 1.06f, sEase), Mathf.Lerp(1.24f, 1.04f, sEase), Mathf.Lerp(0.86f, 1.06f, sEase));
                    DrawSquashLandingDecal(squash, ownUnit, friendly, hidden, 0.15f + p * 0.55f);
                    break;
                }
                case SquashStage.Falling:
                {
                    // PvZ STATE_SQUASH_FALLING: true constant-gravity parabola to exact 0.00 m touchdown.
                    float fallPeak = squash.FallingFromSky ? skyFallPeak : jumpPeak;
                    jumpY = fallPeak * (1f - p * p);
                    if (p < 0.80f)
                    {
                        float t = p / 0.80f;
                        float ease = t * t * (3f - 2f * t);
                        scale = new Vector3(Mathf.Lerp(1.06f, 0.88f, ease), Mathf.Lerp(1.04f, 1.22f, ease), Mathf.Lerp(1.06f, 0.88f, ease));
                    }
                    else
                    {
                        float t = (p - 0.80f) / 0.20f;
                        scale = new Vector3(Mathf.Lerp(0.88f, 1f, t), Mathf.Lerp(1.22f, 1f, t), Mathf.Lerp(0.88f, 1f, t));
                    }
                    float decalAlpha = squash.FallingFromSky ? (0.45f + p * 0.55f) : (0.70f + p * 0.30f);
                    DrawSquashLandingDecal(squash, ownUnit, friendly, hidden, decalAlpha);
                    break;
                }
                case SquashStage.Slammed:
                {
                    if (isBigBob)
                    {
                        // Big Bob squishes heavily on impact, holds briefly, then springs back upright for the next hop.
                        if (p < 0.24f)
                        {
                            float t = p / 0.24f;
                            float ease = 1f - (1f - t) * (1f - t);
                            scale = new Vector3(Mathf.Lerp(1f, 1.56f, ease), Mathf.Lerp(1f, 0.38f, ease), Mathf.Lerp(1f, 1.56f, ease));
                        }
                        else if (p < 0.54f)
                        {
                            float t = (p - 0.24f) / 0.30f;
                            float ease = t * t * (3f - 2f * t);
                            scale = new Vector3(Mathf.Lerp(1.56f, 1.38f, ease), Mathf.Lerp(0.38f, 0.50f, ease), Mathf.Lerp(1.56f, 1.38f, ease));
                        }
                        else
                        {
                            float recoverT = (p - 0.54f) / 0.46f;
                            float ease = recoverT * recoverT * (3f - 2f * recoverT);
                            scale = new Vector3(Mathf.Lerp(1.38f, 1f, ease), Mathf.Lerp(0.50f, 1f, ease), Mathf.Lerp(1.38f, 1f, ease));
                        }
                    }
                    else
                    {
                        // Quick 0.38 s impact squish -> brief hold -> pop-vanish so the pancaked enemy stays clearly visible.
                        if (p < 0.28f)
                        {
                            float t = p / 0.28f;
                            float ease = 1f - (1f - t) * (1f - t);
                            scale = new Vector3(Mathf.Lerp(1f, 1.56f, ease), Mathf.Lerp(1f, 0.38f, ease), Mathf.Lerp(1f, 1.56f, ease));
                        }
                        else if (p < 0.62f)
                        {
                            float t = (p - 0.28f) / 0.34f;
                            float ease = t * t * (3f - 2f * t);
                            scale = new Vector3(Mathf.Lerp(1.56f, 1.38f, ease), Mathf.Lerp(0.38f, 0.50f, ease), Mathf.Lerp(1.56f, 1.38f, ease));
                        }
                        else
                        {
                            float shrinkT = (p - 0.62f) / 0.38f;
                            float s = Mathf.Max(0.01f, 1f - shrinkT * shrinkT);
                            scale = new Vector3(1.38f * s, 0.50f * s, 1.38f * s);
                        }
                    }
                    break;
                }
            }

            if (jumpY > 1e-4f)
            {
                var pos = e.Transform.position;
                pos.y += jumpY;
                e.Transform.position = pos;
            }
            if (Mathf.Abs(tiltZDeg) > 0.01f)
            {
                var flatFacing = unit.Facing.LengthSquared() > 1e-4f
                    ? Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y))
                    : Quaternion.Euler(0f, e.Transform.eulerAngles.y, 0f);
                e.Transform.rotation = flatFacing * Quaternion.Euler(0f, 0f, tiltZDeg);
            }
            e.Transform.localScale = scale * sizeMult;

            if (!hidden && !squash.IsPrivateHallucination)
            {
                e.SquashMenacingTimer -= wasWorldPaused ? 0f : frameDt * unit.TimeScale;
                if (e.SquashMenacingTimer <= 0f)
                {
                    var kata = EnsureSquashKatakanaVfx();
                    Vector3 auraCenter = e.Transform.position;
                    if (isBigBob)
                    {
                        bool airborne = squash.Stage == SquashStage.Rising || squash.Stage == SquashStage.Falling;
                        e.SquashMenacingTimer = airborne ? 0.30f : 0.44f;
                        kata.SpawnMenacingAura(auraCenter, radius: 1.45f, count: airborne ? 1 : 3, scale: 1.32f,
                            paletteOverride: BrunoKatakanaVfx.Palette.MenacingPurple, ownerUnitId: unit.Id);
                    }
                    else if (squash.FallingFromSky)
                    {
                        e.SquashMenacingTimer = 0.45f;
                        if (kata.ActiveCount < 44)
                            kata.SpawnMenacingAura(auraCenter, radius: 0.72f, count: 1, scale: 0.76f,
                                paletteOverride: BrunoKatakanaVfx.Palette.MenacingPurple, ownerUnitId: unit.Id);
                    }
                    else
                    {
                        bool tense = squash.Stage == SquashStage.Looking || squash.Stage == SquashStage.PreLaunch;
                        e.SquashMenacingTimer = tense ? 0.38f : 0.65f;
                        if (kata.ActiveCount < 56)
                            kata.SpawnMenacingAura(auraCenter, radius: 0.85f, count: tense ? 2 : 1, scale: tense ? 0.92f : 0.76f,
                                paletteOverride: BrunoKatakanaVfx.Palette.MenacingPurple, ownerUnitId: unit.Id);
                    }
                }
            }
            else
            {
                e.SquashMenacingTimer = 0f;
                squashKatakanaVfx?.HideOwner(unit.Id);
            }
        }

        void DrawSquashLandingDecal(SquashAbility squash, Unit ownUnit, bool friendly, bool hidden, float fillProgress)
        {
            if (squash.IsPrivateHallucination
                && (ownUnit == null || ownUnit.Id != squash.PrivateTargetUnitId || !Simulation.RevealsInvisibleStalkers(ownUnit)))
                return;
            if (hidden)
            {
                if (squash.IsPrivateHallucination)
                {
                    if (!squash.IsBigBob || !IsPointVisible(squash.LandPosition))
                        return;
                }
                else if (!friendly && !IsPointVisible(squash.LandPosition))
                {
                    return;
                }
            }
            var landWorld = WorldScale.ToWorld(squash.LandPosition);
            float directR = squash.IsBigBob ? DuelState.BigBobDirectRadius : ItemCatalog.SquashDirectRadius;
            float outerR = squash.IsBigBob ? DuelState.BigBobImpactRadius : ItemCatalog.SquashImpactRadius;
            var baseCol = friendly
                ? new Color(0.45f, 0.92f, 0.22f, 0.40f)
                : new Color(0.98f, 0.32f, 0.16f, 0.44f);
            var glowCol = friendly
                ? new Color(0.72f, 1.00f, 0.38f, 0.85f)
                : new Color(1.00f, 0.52f, 0.24f, 0.92f);
            PushAoeZoneDecal(landWorld, directR, baseCol, glowCol, yawDeg: fillProgress * 120f, dashed: false);
            PushAoeZoneDecal(landWorld, outerR, baseCol * new Color(1f, 1f, 1f, 0.55f), glowCol * new Color(1f, 1f, 1f, 0.55f),
                yawDeg: -fillProgress * 70f, dashed: true);
            if (fillProgress > 0.01f)
                PushAoeFillPulseDecal(landWorld, directR, fillProgress, glowCol * new Color(1f, 1f, 1f, 0.65f));
        }

        // WC3 Rat.mdx sequences: [0] Stand, [1] Walk, [2] Stand - 3, [3] Attack, [4] Death, [5] Spell
        const int HitogamiRatSeqStand = 0;
        const int HitogamiRatSeqWalk = 1;
        const int HitogamiRatSeqAttack = 3;
        const int HitogamiRatSeqSpell = 5;
        const float HitogamiRatBaseScale = 2.05f;
        const float HitogamiRatMaxScale = 4.85f;
        // Rat.mdx geoset 0 paws start at Z ≈ +6.5 WC3 u (6.5 * 0.65 * 0.01 ≈ 0.0423 m per unit scale).
        const float HitogamiRatFootOffsetPerScale = 0.045f;

        static Vector3 ResolveHitogamiHeadTop(Entry victimEntry)
        {
            if (victimEntry == null || victimEntry.Transform == null)
                return Vector3.zero;
            if (victimEntry.HeadBone != null)
                return victimEntry.HeadBone.position + Vector3.up * 0.14f;
            if (victimEntry.HitLocation != null)
                return victimEntry.HitLocation.position + Vector3.up * 0.42f;
            float fallbackH = Mathf.Clamp(victimEntry.HeadHeight - 0.85f, 1.05f, 1.55f);
            return victimEntry.Transform.position + Vector3.up * fallbackH;
        }

        void ShowHitogamiRat(Entry e, Simulation world, Unit unit, bool hidden, bool friendly)
        {
            var rat = HitogamiRatAbility.Of(unit);
            if (rat == null || hidden || !unit.IsAlive || rat.Stage == HitogamiRatStage.Idle)
            {
                if (e.HitogamiRatFx != null)
                {
                    e.HitogamiRatFx.Destroy();
                    e.HitogamiRatFx = null;
                }
                if (e.HitogamiInfestFx != null)
                {
                    e.HitogamiInfestFx.Destroy();
                    e.HitogamiInfestFx = null;
                }
                e.HitogamiRatSeq = -1;
                if ((!unit.IsAlive || rat == null || rat.Stage == HitogamiRatStage.Idle) && e.VoiceAudio != null && e.VoiceAudio.isPlaying)
                    e.VoiceAudio.Stop();
                return;
            }

            if (rat.Stage == HitogamiRatStage.Infested)
            {
                if (e.HitogamiRatFx != null)
                {
                    e.HitogamiRatFx.Destroy();
                    e.HitogamiRatFx = null;
                }
                e.HitogamiRatSeq = -1;

                var building = world.Nav?.GetBuilding(rat.BuildingId);
                Vector3 infestCenter = building != null ? WorldScale.ToWorld(building.Center) : e.Transform.position;
                float fxY = infestCenter.y + 1.4f;
                float fxScale = building != null ? Mathf.Clamp(building.ApproxRadius * 0.0045f, 1.15f, 2.60f) : 1.50f;
                if (MapWorld.Current != null && rat.BuildingId >= 0)
                {
                    if (MapWorld.Current.TryGetBuildingBounds(rat.BuildingId, out var bBounds))
                    {
                        infestCenter = new Vector3(bBounds.center.x, bBounds.min.y, bBounds.center.z);
                        fxY = bBounds.min.y + Mathf.Min(2.4f, bBounds.size.y * 0.45f);
                    }
                    var bRenderers = MapWorld.Current.GetBuildingRenderers(rat.BuildingId);
                    if (bRenderers != null && bRenderers.Length > 0)
                    {
                        float phase = (wasWorldPaused ? 0f : Time.time) * 2.8f + unit.Id * 1.3f;
                        float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
                        statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                        {
                            Renderers = bRenderers,
                            Fill = new Color(0.24f, 0.92f, 0.20f, 0.14f + 0.10f * pulse),
                            Rim = new Color(0.55f, 1.00f, 0.30f, 0.72f + 0.24f * pulse),
                            RimPower = 1.9f,
                        });
                    }
                }

                SyncLoopEffect(ref e.HitogamiInfestFx, true, ItemVisual.HitogamiRatPoisonMdx,
                    unit.Id, new Vector3(infestCenter.x, fxY, infestCenter.z), Quaternion.identity, destroyOnEnd: true,
                    onSpawn: fx =>
                    {
                        fx.SetUniformScale(fxScale);
                        if (fx.Mdx != null) fx.Mdx.Tint = new System.Numerics.Vector4(0.55f, 1.40f, 0.35f, 0.80f);
                    });

                if (building != null)
                {
                    float ringR = building.ApproxRadius + ItemCatalog.HitogamiRatTriggerRadius;
                    float ringPhase = (wasWorldPaused ? 0f : Time.time) * 14f + unit.Id * 23f;
                    PushAoeZoneDecal(
                        WorldScale.ToWorld(building.Center),
                        ringR,
                        new Color(0.26f, 0.88f, 0.20f, 0.18f),
                        new Color(0.52f, 1.00f, 0.34f, 0.46f),
                        yawDeg: ringPhase,
                        dashed: true,
                        height: 5.0f);
                }
                return;
            }

            if (rat.Stage != HitogamiRatStage.Chasing && e.HitogamiInfestFx != null)
            {
                e.HitogamiInfestFx.Destroy();
                e.HitogamiInfestFx = null;
            }

            float subTickDt = wasWorldPaused ? 0f : frameInterpT * Simulation.TickDt * unit.TimeScale;
            float smoothElapsed = rat.StageElapsed + subTickDt;
            float p = rat.StageDuration > 1e-4f ? Mathf.Clamp01(smoothElapsed / rat.StageDuration) : 1f;

            Entry victimEntry = rat.TargetUnitId >= 0 && rat.TargetUnitId < entries.Count ? entries[rat.TargetUnitId] : null;
            bool ridingLiveVictim = victimEntry != null && victimEntry.Transform != null
                && victimEntry.CurrentUnit != null && victimEntry.CurrentUnit.IsAlive
                && !victimEntry.HiddenByFog && victimEntry.Transform.gameObject.activeSelf;

            Vector3 groundBase = e.Transform.position;
            Vector3 worldPos = groundBase;
            Quaternion worldRot = e.Transform.rotation;
            float ratScale = HitogamiRatBaseScale;
            int desiredSeq = HitogamiRatSeqWalk;
            float animSpeed = 1.75f;
            var tint = new System.Numerics.Vector4(1.08f, 1.08f, 1.05f, 1f);

            switch (rat.Stage)
            {
                case HitogamiRatStage.Chasing:
                {
                    worldPos.y -= ratScale * HitogamiRatFootOffsetPerScale;
                    desiredSeq = HitogamiRatSeqWalk;
                    animSpeed = 1.65f;
                    float chasePhase = (wasWorldPaused ? 0f : Time.time) * 10f + unit.Id * 1.7f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(chasePhase);
                    tint = new System.Numerics.Vector4(0.76f + 0.30f * pulse, 1.58f + 0.35f * pulse, 0.36f, 1f);

                    var chaseBase = friendly
                        ? new Color(0.28f, 0.94f, 0.24f, 0.34f + 0.14f * pulse)
                        : new Color(0.98f, 0.52f, 0.12f, 0.40f + 0.18f * pulse);
                    var chaseGlow = friendly
                        ? new Color(0.56f, 1.00f, 0.36f, 0.78f + 0.20f * pulse)
                        : new Color(1.00f, 0.88f, 0.20f, 0.88f + 0.12f * pulse);
                    float chaseRingR = Mathf.Max(92f, ItemCatalog.HitogamiRatLatchRange + 10f);
                    PushAoeZoneDecal(groundBase, chaseRingR, chaseBase, chaseGlow, yawDeg: chasePhase * 18f, dashed: false);
                    PushAoeFillPulseDecal(groundBase, chaseRingR, 0.35f + 0.55f * (1f - p), chaseGlow * new Color(1f, 1f, 1f, 0.42f));

                    SyncLoopEffect(ref e.HitogamiInfestFx, true, ItemVisual.HitogamiRatPoisonMdx,
                        unit.Id, groundBase + Vector3.up * 0.28f, Quaternion.identity, destroyOnEnd: true,
                        onSpawn: fx =>
                        {
                            fx.SetUniformScale(0.72f);
                            if (fx.Mdx != null) fx.Mdx.Tint = new System.Numerics.Vector4(0.55f, 1.55f, 0.32f, 0.92f);
                        });
                    if (e.HitogamiInfestFx != null)
                        e.HitogamiInfestFx.SetUniformScale(0.72f);
                    break;
                }
                case HitogamiRatStage.Leaping:
                {
                    Vector3 fromPos = WorldScale.ToWorld(rat.StartPosition);
                    Vector3 headTop = ridingLiveVictim
                        ? ResolveHitogamiHeadTop(victimEntry)
                        : WorldScale.ToWorld(rat.LandPosition) + Vector3.up * 1.25f;
                    Vector3 horiz = Vector3.Lerp(fromPos, headTop, p);
                    float arcY = Mathf.Sin(p * Mathf.PI) * 0.65f;
                    worldPos = new Vector3(horiz.x, horiz.y + arcY - ratScale * HitogamiRatFootOffsetPerScale, horiz.z);
                    Vector3 flatDelta = headTop - fromPos;
                    flatDelta.y = 0f;
                    if (flatDelta.sqrMagnitude > 1e-4f)
                        worldRot = Quaternion.LookRotation(flatDelta.normalized);
                    desiredSeq = HitogamiRatSeqAttack;
                    animSpeed = 2.2f;
                    break;
                }
                case HitogamiRatStage.Inflating:
                {
                    Vector3 anchorBase = ridingLiveVictim
                        ? victimEntry.Transform.position
                        : e.Transform.position;
                    float swell = Mathf.Pow(p, 1.32f);
                    float pulse = Mathf.Sin(p * p * 38f) * (0.04f + 0.14f * p);
                    ratScale = Mathf.Lerp(HitogamiRatBaseScale, HitogamiRatMaxScale, swell) * (1f + pulse);

                    float shakeAmp = p > 0.50f ? ((p - 0.50f) / 0.50f) * 0.10f : 0f;
                    float tPhase = (wasWorldPaused ? 0f : Time.time) * 44f + unit.Id * 2.1f;
                    Vector3 jitter = shakeAmp > 0f
                        ? new Vector3(Mathf.Sin(tPhase) * shakeAmp, Mathf.Abs(Mathf.Cos(tPhase * 1.3f)) * shakeAmp * 0.4f, Mathf.Cos(tPhase * 1.7f) * shakeAmp)
                        : Vector3.zero;

                    Vector3 seatPos = ridingLiveVictim ? ResolveHitogamiHeadTop(victimEntry) : anchorBase;
                    seatPos.y -= ratScale * HitogamiRatFootOffsetPerScale;
                    worldPos = seatPos + jitter;
                    if (ridingLiveVictim)
                        worldRot = victimEntry.Transform.rotation * Quaternion.Euler(0f, Mathf.Sin(p * 14f) * 10f * p, Mathf.Sin(tPhase * 0.5f) * 8f * p);

                    desiredSeq = p < 0.72f ? HitogamiRatSeqSpell : HitogamiRatSeqStand;
                    animSpeed = Mathf.Lerp(1.2f, 3.2f, p);

                    float flash = 0.5f + 0.5f * Mathf.Sin(p * p * 42f);
                    float rTint = Mathf.Lerp(1.05f, 1.55f, swell) + flash * 0.35f * p;
                    float gTint = Mathf.Lerp(1.12f, 1.45f, Mathf.Sin(p * Mathf.PI)) * Mathf.Lerp(1f, 0.35f, swell * swell);
                    float bTint = Mathf.Lerp(1.02f, 0.22f, swell);
                    tint = new System.Numerics.Vector4(rTint, gTint, bTint, 1f);

                    float blastR = ItemCatalog.HitogamiRatExplosionRadius;
                    var baseCol = friendly
                        ? new Color(0.32f, 0.92f, 0.24f, 0.26f + 0.20f * p)
                        : new Color(0.74f, 0.94f, 0.18f, 0.30f + 0.24f * p);
                    var glowCol = friendly
                        ? new Color(0.55f, 1.00f, 0.36f, 0.58f + 0.34f * p)
                        : new Color(0.98f, 0.42f, 0.16f, 0.66f + 0.32f * p);
                    PushAoeZoneDecal(anchorBase, blastR, baseCol, glowCol, yawDeg: p * 160f, dashed: p < 0.78f);
                    PushAoeFillPulseDecal(anchorBase, blastR, p, glowCol * new Color(1f, 1f, 1f, 0.48f), yawDeg: -p * 110f);
                    break;
                }
            }

            e.Transform.position = worldPos;
            e.Transform.rotation = worldRot;

            if (e.HitogamiRatFx == null || !e.HitogamiRatFx.IsAlive)
            {
                e.HitogamiRatFx = VfxPlayer.Play(ItemVisual.HitogamiRatMdx, worldPos, worldRot);
                e.HitogamiRatFx?.BindClock(unit.Id);
                e.HitogamiRatSeq = -1;
            }
            if (e.HitogamiRatFx != null)
            {
                e.HitogamiRatFx.SetControlPoint(0, worldPos, worldRot);
                e.HitogamiRatFx.SetUniformScale(ratScale);
                e.HitogamiRatFx.TimeScale = animSpeed * unit.TimeScale;
                if (e.HitogamiRatFx.Mdx != null)
                {
                    if (e.HitogamiRatSeq != desiredSeq)
                    {
                        e.HitogamiRatFx.Mdx.SetSequence(desiredSeq);
                        e.HitogamiRatSeq = desiredSeq;
                    }
                    e.HitogamiRatFx.Mdx.Tint = tint;
                }
            }
        }
    }
}
