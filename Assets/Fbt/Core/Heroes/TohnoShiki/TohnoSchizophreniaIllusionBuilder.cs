using System;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Pure read-only projection of <see cref="TohnoSchizophreniaState"/> into a <see cref="LocalIllusionState"/>
    /// snapshot for View/HUD/input presentation.
    /// </summary>
    internal static class TohnoSchizophreniaIllusionBuilder
    {
        internal static bool TryBuild(TohnoSchizophreniaState s, Unit caster, TohnoShikiD ownerD, out LocalIllusionState state)
        {
            if (s == null || caster == null || !caster.IsAlive || ownerD == null
                || ownerD.Evolution != TohnoEvolution.None || ownerD.QteTrial.Active
                || ownerD.MansionEventReached)
            {
                state = default;
                return false;
            }
            bool schizoAmbient = ownerD.SchizoRouteActive && !ownerD.VoidTrial.IsActive;
            float madness01 = schizoAmbient
                ? Math.Clamp((ownerD.NanayaStacks(caster) - s.MinNanayaStacks) / Math.Max(1f, (float)(ownerD.MaxStacks - s.MinNanayaStacks)), 0f, 1f)
                : 0f;
            float worldDereal = schizoAmbient ? Math.Clamp(0.24f + 0.76f * madness01, 0f, 1f) : 0f;
            bool glassesOff = TohnoShikiCombo.IsActive(caster);
            bool roundFlipActive = s.RoundCameraFlipped && !ownerD.VoidTrial.IsActive;
            if (s.ActiveKind == TohnoSchizoKind.None)
            {
                if (!schizoAmbient && !roundFlipActive)
                {
                    state = default;
                    return false;
                }
                state = new LocalIllusionState(
                    active: false,
                    replacePropsWithChairs: false,
                    chairStrain01: 0f,
                    chairsStacksGained: 0,
                    chairsStacksMax: s.ChairMaxStacks,
                    audioMuffle01: 0f,
                    heartbeatIntensity01: 0f,
                    heartbeatCalming: false,
                    hasPhantomMinimap: false,
                    phantomMinimapPos: default,
                    hasPhantomUnit: false,
                    phantomUnitPos: default,
                    phantomMimicUnitId: -1,
                    phantomUnitAlpha: 0f,
                    hostileDisguiseUnitId: -1,
                    paranoiaStrain01: 0f,
                    cursorPullActive: false,
                    cursorPullTargetPos: default,
                    cursorPullStrength01: 0f,
                    cameraFocusActive: false,
                    cameraFocusPos: default,
                    cameraFocusZoom: 1f,
                    cameraFocusWeight: 0f,
                    deathLinesIntensity01: 0f,
                    hasDeathLinesTarget: false,
                    deathLinesTargetPos: default,
                    fieldQteActive: false,
                    fieldQteBlocksSkillKeys: false,
                    fieldQteExpectedKey: QteKey.None,
                    fieldQteProgress: 0f,
                    fieldQteSweetSpot: 0.72f,
                    fieldQteLastJudge: QteJudge.None,
                    fieldQteJudgeSeq: 0,
                    fieldQteWorldAnchor: default,
                    fieldQteHasWorldAnchor: false,
                    hint: LocalIllusionHint.None,
                    hintProgress01: 0f,
                    schizoRouteAmbient: schizoAmbient,
                    madnessLevel01: madness01,
                    cameraOrbitYawDegrees: roundFlipActive ? 180f : 0f,
                    worldDerealization01: worldDereal,
                    glassesOffActive: glassesOff);
                return true;
            }

            bool chairs = s.ActiveKind == TohnoSchizoKind.Chairs;
            bool chairsAftermath = chairs && s.SubPhase == TohnoSchizoSubPhase.Aftermath;
            float chairsAftermathFade = chairsAftermath && s.Duration > 1e-4f
                ? Math.Clamp(1f - s.Elapsed / s.Duration, 0f, 1f)
                : 0f;
            float chairStrain = chairs
                ? (chairsAftermath ? chairsAftermathFade : Math.Clamp(s.SecondaryAccum, 0f, 1f))
                : 0f;
            bool chairsCombatPaused = chairs && s.CombatPaused;
            bool hasNearestChair = chairs && !s.CombatPaused && s.SubPhase == TohnoSchizoSubPhase.Active
                && s.SecondaryAccum > 0.05f && s.AnchorPos != default;

            bool heartbeat = s.ActiveKind == TohnoSchizoKind.Heartbeat && s.SubPhase == TohnoSchizoSubPhase.Active;
            float muffle = heartbeat ? Math.Clamp(s.SecondaryAccum, 0f, 1f) : 0f;
            float beatIntensity = heartbeat ? Math.Clamp(1f - s.Accumulator, 0f, 1f) : 0f;
            bool heartbeatCalming = heartbeat && s.Accumulator > 0.04f;

            bool fakeGankLive = s.ActiveKind == TohnoSchizoKind.FakeGank
                && (s.SubPhase == TohnoSchizoSubPhase.Active || s.SubPhase == TohnoSchizoSubPhase.Telegraph)
                && s.FakeGankInSight;
            bool fakeGankAftermathGlitch = s.ActiveKind == TohnoSchizoKind.FakeGank
                && s.SubPhase == TohnoSchizoSubPhase.Aftermath && s.Elapsed < 0.34f;
            bool fakeGankVisible = fakeGankLive || fakeGankAftermathGlitch;
            float fakeGankAlpha = fakeGankLive
                ? 1f
                : (fakeGankAftermathGlitch ? Math.Clamp(1f - s.Elapsed / 0.34f, 0f, 1f) : 0f);
            float fakeGankCastProg = fakeGankLive && s.SubPhase == TohnoSchizoSubPhase.Telegraph && s.Duration > 1e-4f
                && s.Elapsed <= s.Duration * 0.42f
                ? Math.Clamp(s.Elapsed / Math.Max(0.05f, s.Duration * 0.36f), 0f, 1f)
                : 0f;

            bool hostileAllies = s.ActiveKind == TohnoSchizoKind.HostileAllies;
            bool hostileAlliesWarn = hostileAllies && s.SubPhase == TohnoSchizoSubPhase.Telegraph;
            bool hostileAlliesLive = hostileAllies && s.SubPhase == TohnoSchizoSubPhase.Active;
            bool allAlliesHostile = hostileAlliesWarn || hostileAlliesLive;
            float hostileAllyFlicker = 0f;
            if (hostileAllies)
            {
                float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 1f;
                if (hostileAlliesWarn)
                    hostileAllyFlicker = 0.35f + 0.55f * u;
                else if (hostileAlliesLive)
                    hostileAllyFlicker = 1f;
                else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    hostileAllyFlicker = 1f - u;
            }

            int hostileAllyId = s.ActiveKind == TohnoSchizoKind.AllyParanoia && s.SubPhase == TohnoSchizoSubPhase.Active
                ? s.TargetUnitId
                : -1;
            float paranoiaStrain = hostileAllyId >= 0
                ? Math.Clamp(0.28f + 0.72f * (s.Accumulator / Math.Max(0.1f, s.AllyParanoiaTickInterval)), 0f, 1f)
                : 0f;
            bool cursorPullActive = hostileAllyId >= 0 && s.AnchorPos != default;
            float cursorPullStrength = cursorPullActive
                ? Math.Clamp(0.65f + 0.35f * paranoiaStrain, 0f, 1f)
                : 0f;

            bool phantomAttacking = s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && (s.SubPhase == TohnoSchizoSubPhase.Telegraph || s.SubPhase == TohnoSchizoSubPhase.FieldQte);
            bool phantomAftermathCam = s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && s.SubPhase == TohnoSchizoSubPhase.Aftermath && s.Elapsed < 0.34f;
            bool camFocusActive = phantomAttacking || phantomAftermathCam;
            Vector2 camFocusPos = default;
            float camFocusZoom = 1f;
            float camFocusWeight = 0f;
            if (phantomAttacking)
            {
                bool inQte = s.SubPhase == TohnoSchizoSubPhase.FieldQte;
                camFocusPos = s.QteIsDouble ? caster.Position : Vector2.Lerp(caster.Position, s.AnchorPos, inQte ? 0.42f : 0.26f);
                camFocusZoom = s.QteIsDouble ? (inQte ? 0.80f : 0.90f) : (inQte ? 0.66f : 0.88f);
                camFocusWeight = inQte ? 1f : Math.Clamp(s.Elapsed / Math.Max(0.05f, s.Duration), 0.25f, 0.68f);
            }
            else if (phantomAftermathCam)
            {
                float hold = Math.Clamp(1f - s.Elapsed / 0.34f, 0f, 1f);
                camFocusPos = s.QteIsDouble ? caster.Position : Vector2.Lerp(caster.Position, s.AnchorPos, 0.36f);
                camFocusZoom = s.QteIsDouble ? 0.80f : 0.68f;
                camFocusWeight = hold * hold;
            }

            float deathLines = 0f;
            bool hasDeathLinesTarget = false;
            Vector2 deathLinesTarget = default;
            if (hostileAllyId >= 0)
            {
                deathLines = Math.Clamp(0.55f + 0.45f * paranoiaStrain, 0f, 1f);
                hasDeathLinesTarget = s.AnchorPos != default;
                deathLinesTarget = s.AnchorPos;
            }
            else if (phantomAttacking)
            {
                deathLines = s.SubPhase == TohnoSchizoSubPhase.FieldQte ? 0.85f : 0.45f;
            }
            else if (chairs && (chairStrain > 0.05f || chairsAftermath))
            {
                deathLines = chairsAftermath ? 0.90f * chairsAftermathFade : chairStrain * 0.62f;
                if (hasNearestChair)
                {
                    hasDeathLinesTarget = true;
                    deathLinesTarget = s.AnchorPos;
                }
            }
            else if (s.ActiveKind == TohnoSchizoKind.FakeGank && s.SubPhase == TohnoSchizoSubPhase.Aftermath && s.FakeGankBaited)
            {
                float fade = s.Duration > 1e-4f ? Math.Clamp(1f - s.Elapsed / s.Duration, 0f, 1f) : 0f;
                deathLines = 0.85f * fade;
            }
            else if (s.ActiveKind == TohnoSchizoKind.SkillObsession)
            {
                if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    deathLines = 0.45f;
                else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath && s.StacksDeltaCount > 0)
                {
                    float fade = s.Duration > 1e-4f ? Math.Clamp(1f - s.Elapsed / s.Duration, 0f, 1f) : 0f;
                    deathLines = 0.85f * fade;
                }
            }
            else if (hostileAllies)
            {
                deathLines = 0.34f * hostileAllyFlicker;
            }

            bool inQteGrace = s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && s.SubPhase == TohnoSchizoSubPhase.Telegraph && (s.Duration - s.Elapsed) <= 0.12f;
            bool fieldQte = s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && (s.SubPhase == TohnoSchizoSubPhase.FieldQte || inQteGrace || s.SubPhase == TohnoSchizoSubPhase.Aftermath);
            bool blocksSkillKeys = s.ActiveKind == TohnoSchizoKind.PhantomNanaya
                && s.SubPhase == TohnoSchizoSubPhase.FieldQte;
            float qteProg = s.SubPhase == TohnoSchizoSubPhase.FieldQte && s.Duration > 1e-4f
                ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f)
                : (inQteGrace ? 0f : 1f);

            int replaceIconAbilityIndex = s.IsSkillIconDisguiseActive ? caster.abilities.IndexOf(ownerD) : -1;
            bool skillPressGrace = s.IsSkillPressGrace;
            bool forbidSkillPress = s.IsSkillPressForbidden;
            bool mirrorMoveWarn = s.IsMirrorControlsWarn;
            bool mirrorMoveActive = s.IsMirrorControlsActive;
            float chromaticShift = 0f;
            if (s.ActiveKind == TohnoSchizoKind.MirrorControls)
            {
                float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 1f;
                chromaticShift = s.SubPhase == TohnoSchizoSubPhase.Telegraph
                    ? 0.25f + 0.35f * u
                    : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1.0f : (1f - u));
            }
            else if (chairsAftermath)
            {
                chromaticShift = 0.72f * chairsAftermathFade;
            }
            else if (s.ActiveKind == TohnoSchizoKind.MansionFlashback)
            {
                chromaticShift = s.Elapsed < 0.45f ? 0.75f * (1f - s.Elapsed / 0.45f) : 0.14f;
            }

            bool mansionFlashback = s.ActiveKind == TohnoSchizoKind.MansionFlashback && s.SubPhase == TohnoSchizoSubPhase.Active;
            float cameraOrbitYawDeg = roundFlipActive && !mansionFlashback ? 180f : 0f;

            float silhouetteBlend = 0f;
            bool camPullActive = false;
            Vector2 camPullTarget = default;
            float camPullStrength = 0f;
            if (s.ActiveKind == TohnoSchizoKind.SilhouetteGaze)
            {
                if (s.SubPhase == TohnoSchizoSubPhase.Active)
                {
                    silhouetteBlend = s.SilhouetteGazeRampDuration > 1e-4f
                        ? Math.Clamp(s.Elapsed / s.SilhouetteGazeRampDuration, 0f, 1f)
                        : 1f;
                    camPullActive = silhouetteBlend > 0.12f;
                    camPullTarget = s.AnchorPos != default ? s.AnchorPos : caster.Position;
                    camPullStrength = Math.Clamp(0.35f + 0.58f * silhouetteBlend, 0f, 1f);
                }
                else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                {
                    float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 1f;
                    silhouetteBlend = 1f - u;
                }
            }

            Vector2 mansionVisualPos = default;
            float mansionElev = 0f;
            if (mansionFlashback)
            {
                var rel = caster.Position - s.AnchorStartPos;
                var raw = s.AnchorPos + rel;
                float minX = MapNavGrid.MansionCenter.X - (MapNavGrid.MansionHalfWidth - 180f);
                float maxX = MapNavGrid.MansionCenter.X + (MapNavGrid.MansionHalfWidth - 180f);
                float minY = MapNavGrid.MansionCenter.Y - (MapNavGrid.MansionHalfDepth - 180f);
                float maxY = MapNavGrid.MansionCenter.Y + (MapNavGrid.MansionHalfDepth - 180f);
                mansionVisualPos = new Vector2(Math.Clamp(raw.X, minX, maxX), Math.Clamp(raw.Y, minY, maxY));
                mansionElev = MapNavGrid.SampleMansionHeight(mansionVisualPos.X, mansionVisualPos.Y);
            }

            bool bloodEclipse = s.ActiveKind == TohnoSchizoKind.BloodEclipse;
            float bloodEclipse01 = 0f;
            if (bloodEclipse)
            {
                float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 1f;
                bloodEclipse01 = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                    : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
            }
            bool bloodEclipseActive = bloodEclipse && (s.SubPhase == TohnoSchizoSubPhase.Telegraph || s.SubPhase == TohnoSchizoSubPhase.Active);

            bool anemia = s.ActiveKind == TohnoSchizoKind.AnemiaAttack;
            float anemia01 = 0f;
            if (anemia)
            {
                if (s.SubPhase == TohnoSchizoSubPhase.Active)
                    anemia01 = Math.Clamp(0.28f + 0.72f * Math.Clamp(s.Elapsed / 0.85f, 0f, 1f), 0f, 1f);
                else if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
                    anemia01 = s.Duration > 1e-4f ? Math.Clamp(1f - s.Elapsed / s.Duration, 0f, 1f) * 0.6f : 0f;
            }

            bool blackout = s.ActiveKind == TohnoSchizoKind.StreetBlackout;
            float blackout01 = 0f;
            if (blackout)
            {
                float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 1f;
                blackout01 = s.SubPhase == TohnoSchizoSubPhase.Telegraph ? u
                    : (s.SubPhase == TohnoSchizoSubPhase.Active ? 1f : (1f - u));
            }
            bool blackoutActive = blackout && (s.SubPhase == TohnoSchizoSubPhase.Telegraph || s.SubPhase == TohnoSchizoSubPhase.Active);

            LocalIllusionHint hint = LocalIllusionHint.None;
            float hintProg = 0f;
            if (chairs && !s.CombatPaused)
            {
                hint = LocalIllusionHint.Chairs;
                hintProg = Math.Clamp(s.StacksDeltaCount / (float)Math.Max(1, s.ChairMaxStacks), 0f, 1f);
            }
            else if (heartbeat)
            {
                hint = heartbeatCalming ? LocalIllusionHint.HeartbeatCalming : LocalIllusionHint.HeartbeatCalm;
                hintProg = Math.Clamp(s.Accumulator, 0f, 1f);
            }
            else if (hostileAllyId >= 0)
            {
                hint = LocalIllusionHint.AllyParanoia;
                hintProg = Math.Clamp(s.SecondaryAccum / Math.Max(0.1f, s.AllyParanoiaCalmNeed), 0f, 1f);
            }
            else if (s.ActiveKind == TohnoSchizoKind.SkillObsession && (skillPressGrace || forbidSkillPress))
            {
                hint = LocalIllusionHint.SkillObsession;
                hintProg = forbidSkillPress && s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
            }
            else if (s.ActiveKind == TohnoSchizoKind.MirrorControls && (mirrorMoveWarn || mirrorMoveActive))
            {
                hint = LocalIllusionHint.MirrorControls;
                hintProg = mirrorMoveActive && s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
            }
            else if (s.ActiveKind == TohnoSchizoKind.SilhouetteGaze && s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                hint = s.SilhouetteCamAway ? LocalIllusionHint.SilhouetteGazeSafe : LocalIllusionHint.SilhouetteGaze;
                hintProg = Math.Clamp(s.SecondaryAccum / Math.Max(0.1f, s.SilhouetteGazeAwayNeed), 0f, 1f);
            }
            else if (mansionFlashback)
            {
                hint = LocalIllusionHint.MansionFlashback;
                hintProg = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
            }
            else if (bloodEclipseActive)
            {
                hint = LocalIllusionHint.BloodEclipse;
                hintProg = s.SubPhase == TohnoSchizoSubPhase.Active && s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
            }
            else if (anemia && s.SubPhase == TohnoSchizoSubPhase.Active)
            {
                hint = s.AnemiaStartedWithEyesOn ? LocalIllusionHint.AnemiaPutGlassesOn : LocalIllusionHint.AnemiaAttack;
                hintProg = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
            }
            else if (blackoutActive)
            {
                hint = LocalIllusionHint.StreetBlackout;
                hintProg = Math.Clamp(s.SecondaryAccum / Math.Max(0.1f, s.StreetBlackoutHoldNeed), 0f, 1f);
            }
            else if (allAlliesHostile)
            {
                hint = LocalIllusionHint.HostileAllies;
                float u = s.Duration > 1e-4f ? Math.Clamp(s.Elapsed / s.Duration, 0f, 1f) : 0f;
                hintProg = hostileAlliesWarn ? (1f - u) : u;
            }

            state = new LocalIllusionState(
                active: true,
                replacePropsWithChairs: chairs,
                chairStrain01: chairStrain,
                chairsStacksGained: chairs ? s.StacksDeltaCount : 0,
                chairsStacksMax: s.ChairMaxStacks,
                audioMuffle01: muffle,
                heartbeatIntensity01: beatIntensity,
                heartbeatCalming: heartbeatCalming,
                hasPhantomMinimap: fakeGankVisible,
                phantomMinimapPos: fakeGankVisible ? s.AnchorPos : default,
                hasPhantomUnit: fakeGankVisible,
                phantomUnitPos: fakeGankVisible ? s.AnchorPos : default,
                phantomMimicUnitId: fakeGankVisible ? s.TargetUnitId : -1,
                phantomUnitAlpha: fakeGankAlpha,
                hostileDisguiseUnitId: hostileAllyId,
                paranoiaStrain01: paranoiaStrain,
                cursorPullActive: cursorPullActive,
                cursorPullTargetPos: cursorPullActive ? s.AnchorPos : default,
                cursorPullStrength01: cursorPullStrength,
                cameraFocusActive: camFocusActive,
                cameraFocusPos: camFocusPos,
                cameraFocusZoom: camFocusZoom,
                cameraFocusWeight: camFocusWeight,
                deathLinesIntensity01: deathLines,
                hasDeathLinesTarget: hasDeathLinesTarget,
                deathLinesTargetPos: deathLinesTarget,
                fieldQteActive: fieldQte,
                fieldQteBlocksSkillKeys: blocksSkillKeys,
                fieldQteExpectedKey: fieldQte ? s.QteExpectedKey : QteKey.None,
                fieldQteProgress: qteProg,
                fieldQteSweetSpot: 0.72f,
                fieldQteLastJudge: s.QteLastJudge,
                fieldQteJudgeSeq: s.QteJudgeSeq,
                fieldQteWorldAnchor: s.ActiveKind == TohnoSchizoKind.PhantomNanaya ? Vector2.Lerp(caster.Position, s.AnchorPos, s.QteIsDouble ? 0.68f : 0.50f) : caster.Position,
                fieldQteHasWorldAnchor: s.ActiveKind == TohnoSchizoKind.PhantomNanaya,
                hint: hint,
                hintProgress01: hintProg,
                replaceSkillIconsAbilityIndex: replaceIconAbilityIndex,
                skillPressGraceActive: skillPressGrace,
                forbidSkillPressActive: forbidSkillPress,
                mirrorMoveWarnActive: mirrorMoveWarn,
                mirrorMoveActive: mirrorMoveActive,
                chromaticShift01: chromaticShift,
                schizoRouteAmbient: schizoAmbient,
                madnessLevel01: madness01,
                chairsCombatPaused: chairsCombatPaused,
                hasNearestChair: hasNearestChair,
                nearestChairPos: hasNearestChair ? s.AnchorPos : default,
                chairDangerRadius: chairs ? s.ChairProximityRadius : 0f,
                cameraOrbitYawDegrees: cameraOrbitYawDeg,
                silhouetteBlend01: silhouetteBlend,
                cameraPullActive: camPullActive,
                cameraPullTargetPos: camPullTarget,
                cameraPullStrength01: camPullStrength,
                silhouetteSafeDist: s.ActiveKind == TohnoSchizoKind.SilhouetteGaze ? s.SilhouetteGazeSafeCamDist : 0f,
                mansionFlashbackActive: mansionFlashback,
                mansionVisualPos: mansionVisualPos,
                mansionVisualElevation: mansionElev,
                hideMinimap: mansionFlashback,
                worldDerealization01: worldDereal,
                bloodEclipseActive: bloodEclipseActive,
                bloodEclipse01: bloodEclipse01,
                anemiaIntensity01: anemia01,
                glassesOffActive: glassesOff,
                streetBlackoutActive: blackoutActive,
                streetBlackout01: blackout01,
                streetBlackoutLampPos: blackout ? s.AnchorPos : default,
                streetBlackoutSafeRadius: blackout ? s.StreetBlackoutSafeRadius : 0f,
                phantomUnitCastProgress01: fakeGankCastProg,
                phantomUnitGlitch: fakeGankAftermathGlitch,
                fieldQteExpectedKey2: fieldQte && s.QteIsDouble ? s.QteExpectedKey2 : QteKey.None,
                fieldQteKey1Done: s.QteKey1Done,
                fieldQteKey2Done: s.QteKey2Done,
                fieldQteWorldAnchor2: s.ActiveKind == TohnoSchizoKind.PhantomNanaya && s.QteIsDouble ? Vector2.Lerp(caster.Position, s.GetPhantomSecondaryPos(caster), 0.68f) : default,
                fieldQteHasWorldAnchor2: s.ActiveKind == TohnoSchizoKind.PhantomNanaya && s.QteIsDouble,
                allAlliesHostile: allAlliesHostile,
                hostileAllySilhouetteFlicker01: hostileAllyFlicker,
                hostileAlliesWarnActive: hostileAlliesWarn);
            return true;
        }
    }
}
