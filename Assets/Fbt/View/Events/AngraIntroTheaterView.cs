using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Isolated 3D Heaven's Feel cinematic theater for the Stage 5 «Призыв Ангра Майнью» awakening
    /// (<see cref="AngraMainyuEventState.IntroDuration"/> = 8.0 s):
    /// <list type="bullet">
    /// <item><b>Shots 1–5 (0.00–7.05 s, <c>BlackBackdrop = true</c>)</b>: isolated underground stage at
    /// <see cref="StageOrigin"/> with authentic FUC Stage 8 blood-cavern sky dome, cracked obsidian floor,
    /// boiling Grail lake, overhead bleeding Eclipse Rift, 4-light anime drama rig, and Dark Sakura acting
    /// through her real FUC motions (<c>agony_kneel</c> → <c>agony_hunch</c> → <c>agony_burst</c>) as the
    /// colossal Black Grail rises directly behind her silhouette and consumes her in a shockwave eruption.</item>
    /// <item><b>Shot 6 (7.05–8.00 s, live eclipsed Fuyuki)</b>: clean dark-crimson transition back onto the
    /// real <c>ArenaCenter</c> from a high obstacle-free 46° establishing angle straight into gameplay.</item>
    /// </list>
    /// </summary>
    internal static class AngraIntroTheaterView
    {
        internal static readonly Vector3 StageOrigin = new Vector3(0f, -280f, 0f);
        internal const float TheaterEndTime = 7.05f;
        internal const float TotalDuration = AngraMainyuEventState.IntroDuration; // 8.0 s

        const float Shot1End = 1.45f; // Tight 3/4 portrait: Sakura clutches chest in cold moonlight
        const float Shot2End = 3.00f; // Low floor-level front shot: staggers & drops to both knees covering mouth
        const float Shot3End = 4.15f; // Tight Dutch side-3/4: doubled over trembling, tendrils erupting behind her
        const float Shot4End = 5.65f; // Iconic worm's-eye 2-shot: Sakura flings arms wide as Black Grail rises behind her
        // Shot 5: 5.65..7.05 s       // Shockwave consumes Sakura -> monumental low-angle sweep of Black Grail + Eclipse
        // Shot 6: 7.05..8.00 s       // High-angle safe reveal of eclipsed Fuyuki ArenaCenter -> seamless gameplay handoff

        const float GrailOffsetZ = 5.20f;
        const int TendrilCount = 8;
        const int TendrilSegs = 24;
        const int EmberCount = 34;
        const int MistCardCount = 4;

        static readonly int IdEnkeiTex = Shader.PropertyToID("_EnkeiTex");
        static readonly int IdCloudTex = Shader.PropertyToID("_CloudTex");
        static readonly int IdGroundTex = Shader.PropertyToID("_GroundTex");
        static readonly int IdFogTex = Shader.PropertyToID("_FogTex");
        static readonly int IdMode = Shader.PropertyToID("_Mode");
        static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdTimeOffset = Shader.PropertyToID("_TimeOffset");
        static readonly int IdPrimaryColor = Shader.PropertyToID("_PrimaryColor");
        static readonly int IdAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdSeed = Shader.PropertyToID("_Seed");
        static readonly int IdCorruption = Shader.PropertyToID("_Corruption");

        static readonly Color AbyssBlack = new Color(0.006f, 0.002f, 0.005f, 1f);
        static readonly Color StageCrimson = new Color(1.25f, 0.030f, 0.045f, 1f);
        static readonly Color HotCrimson = new Color(1.95f, 0.055f, 0.070f, 1f);

        // Shared shader/materials/textures
        static bool sharedLoaded;
        static bool reloadHooked;
        static Texture2D texEnkei, texCloud, texGround, texFog;
        static Material domeMat, floorMat, eclipseMat, mistMat;
        static Mesh domeMesh, floorMesh, eclipseMesh, mistMesh, lakeMesh, blastMesh;

        // Pooled theater hierarchy
        static GameObject theaterRoot;
        static MeshRenderer domeRenderer, floorRenderer, eclipseRenderer, lakeRenderer, blastRenderer;
        static readonly MeshRenderer[] mistRenderers = new MeshRenderer[MistCardCount];
        static MaterialPropertyBlock domeMpb, floorMpb, eclipseMpb, mistMpb, lakeMpb, blastMpb;

        static GameObject tendrilGo;
        static MeshRenderer tendrilRenderer;
        static Mesh tendrilMesh;
        static MaterialPropertyBlock tendrilMpb;
        static Vector3[] tendrilVerts;
        static Color[] tendrilColors;

        static GameObject emberGo;
        static MeshRenderer emberRenderer;
        static Mesh emberMesh;
        static MaterialPropertyBlock emberMpb;
        static Vector3[] emberVerts;
        static Color[] emberColors;

        static Light keyLight, rimLight, underLight, grailLight;

        static GameObject sakuraGo, sakuraSrcPrefab;
        static Animation sakuraAnim;
        static Renderer[] sakuraRenderers;
        static MaterialPropertyBlock sakuraMpb;

        static GameObject grailGo, grailSrcPrefab;
        static Animation grailAnim;

        static bool theaterVisible;
        static int lastShotId = -1;
        static int beatAudioMask;

        internal static bool IsTheaterStageActive => theaterVisible;

        internal static void PrewarmAssets()
        {
            EnsureSharedAssets();
            if (domeMat != null) VfxPlayer.EnqueueMaterialWarmup(domeMat);
            if (floorMat != null) VfxPlayer.EnqueueMaterialWarmup(floorMat);
            if (eclipseMat != null) VfxPlayer.EnqueueMaterialWarmup(eclipseMat);
            if (mistMat != null) VfxPlayer.EnqueueMaterialWarmup(mistMat);
        }

        internal static void ResetBeats()
        {
            lastShotId = -1;
            beatAudioMask = 0;
        }

        /// <summary>
        /// Queues the 6-shot anime camera choreography (5 hard-cut Theater shots + 1 safe high-angle Fuyuki handoff)
        /// right before <c>UnitViews.CommitSideCamera()</c>.
        /// </summary>
        internal static void QueueIntroCamera(Simulation world, UnitViews views)
        {
            if (world == null || views == null || !world.IsAngraIntroActive) return;

            var ev = world.Rounds.AngraMainyu;
            float elapsed = Mathf.Clamp(TotalDuration - ev.IntroRemaining, 0f, TotalDuration);
            float cx = ev.ArenaCenter.X * WorldScale.MetersPerUnit;
            float cz = ev.ArenaCenter.Y * WorldScale.MetersPerUnit;
            float cy = DarkSakuraCorruptionView.SampleGroundY(world.Nav, cx, cz);
            Vector3 arenaCenterWorld = new Vector3(cx, cy, cz);

            EvaluateShotCamera(elapsed, arenaCenterWorld,
                out int shotId, out bool useTheater,
                out Vector3 camPos, out Vector3 lookTarget, out float fov, out float roll);

            bool hardCut = shotId != lastShotId;
            lastShotId = shotId;

            views.QueueSideComboCamera(new UnitViews.SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = hardCut ? 0f : 22f,
                SnapOnEnter = true,
                SnapImmediate = hardCut,
                FieldOfView = fov,
                DutchRollDegrees = roll,
                NearClipPlane = useTheater ? 0.08f : 0f,
                FarClipPlane = useTheater ? 140f : 0f,
                BlackBackdrop = useTheater,
                BackdropColor = AbyssBlack,
                HideHud = true,
                SuppressFogOfWar = true,
                ExitRevealZoom = 0.96f,
                ExitRevealFov = 58f,
            });
        }

        static void EvaluateShotCamera(
            float elapsed, Vector3 arenaCenterWorld,
            out int shotId, out bool useTheater,
            out Vector3 camPos, out Vector3 lookTarget, out float fov, out float roll)
        {
            Vector3 o = StageOrigin;
            Vector3 grailPos = o + new Vector3(0f, 0f, GrailOffsetZ);

            if (elapsed < Shot1End)
            {
                // Shot 1 (0.00..1.45 s): Tight unsettling 3/4 portrait in cold moonlight as corruption begins
                shotId = 1;
                useTheater = true;
                float t = ViewRuntimeUtils.SmoothStep01(elapsed / Shot1End);
                float tremor = elapsed > 0.35f ? Mathf.Sin(elapsed * 31f) * 0.012f * t : 0f;
                camPos = o + Vector3.Lerp(new Vector3(-0.66f, 1.54f, -2.35f), new Vector3(-0.40f, 1.44f, -1.86f), t)
                    + new Vector3(tremor, tremor * 0.5f, 0f);
                lookTarget = o + new Vector3(0f, Mathf.Lerp(1.42f, 1.34f, t), 0f);
                fov = Mathf.Lerp(35f, 30f, t);
                roll = Mathf.Lerp(-2.5f, 3.2f, t);
            }
            else if (elapsed < Shot2End)
            {
                // Shot 2 (1.45..3.00 s): HARD CUT to low floor-level front shot watching her collapse to both knees
                shotId = 2;
                useTheater = true;
                float t = ViewRuntimeUtils.SmoothStep01((elapsed - Shot1End) / (Shot2End - Shot1End));
                float tremor = Mathf.Sin(elapsed * 37f) * 0.016f * (0.35f + 0.65f * t);
                camPos = o + Vector3.Lerp(new Vector3(0.88f, 0.72f, -2.85f), new Vector3(0.50f, 0.58f, -2.25f), t)
                    + new Vector3(tremor, 0f, 0f);
                lookTarget = o + new Vector3(0f, Mathf.Lerp(1.06f, 0.72f, t), 0f);
                fov = Mathf.Lerp(40f, 36f, t);
                roll = Mathf.Lerp(3.8f, -3.2f, t);
            }
            else if (elapsed < Shot3End)
            {
                // Shot 3 (3.00..4.15 s): HARD CUT to tight Dutch side-3/4 as she doubles over and tendrils rip out behind her
                shotId = 3;
                useTheater = true;
                float t = ViewRuntimeUtils.SmoothStep01((elapsed - Shot2End) / (Shot3End - Shot2End));
                float tremor = Mathf.Sin(elapsed * 47f) * 0.024f;
                camPos = o + Vector3.Lerp(new Vector3(-1.55f, 1.12f, -2.15f), new Vector3(-1.26f, 0.96f, -1.78f), t)
                    + new Vector3(tremor, tremor * 0.6f, 0f);
                lookTarget = o + new Vector3(0.08f, Mathf.Lerp(0.96f, 0.86f, t), 0.25f);
                fov = Mathf.Lerp(38f, 34f, t);
                roll = Mathf.Lerp(6.2f, 10.5f, t);
            }
            else if (elapsed < Shot4End)
            {
                // Shot 4 (4.15..5.65 s): HARD CUT to iconic low worm's-eye 2-shot (Rule of Thirds!):
                // Sakura foreground-left flinging arms wide while the colossal Black Grail + Bleeding Eclipse rise center-right behind her!
                shotId = 4;
                useTheater = true;
                float t = ViewRuntimeUtils.SmoothStep01((elapsed - Shot3End) / (Shot4End - Shot3End));
                camPos = o + Vector3.Lerp(new Vector3(0.68f, 1.04f, -3.55f), new Vector3(1.18f, 1.48f, -5.15f), t);
                lookTarget = o + Vector3.Lerp(new Vector3(-0.35f, 2.05f, 1.50f), new Vector3(-0.22f, 4.35f, 3.60f), t);
                fov = Mathf.Lerp(46f, 58f, t);
                roll = Mathf.Lerp(-3.8f, -1.0f, t);
            }
            else if (elapsed < TheaterEndTime)
            {
                // Shot 5 (5.65..7.05 s): HARD CUT on shockwave blast — monumental low-angle hero sweep framing BOTH
                // the full Black Grail monolith AND the colossal Bleeding Eclipse Eye cleanly hovering above its jagged crown!
                shotId = 5;
                useTheater = true;
                float t = ViewRuntimeUtils.SmoothStep01((elapsed - Shot4End) / (TheaterEndTime - Shot4End));
                float yaw = Mathf.Lerp(-12f, 9f, t);
                float dist = Mathf.Lerp(16.2f, 18.6f, t);
                float h = Mathf.Lerp(2.35f, 3.90f, t);
                Vector3 orbit = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -dist);
                camPos = grailPos + orbit + Vector3.up * h;
                lookTarget = grailPos + new Vector3(0f, Mathf.Lerp(6.45f, 6.75f, t), 0f);
                fov = Mathf.Lerp(54f, 58f, t);
                roll = Mathf.Lerp(1.4f, 0f, t);
            }
            else
            {
                // Shot 6 (7.05..8.00 s): Clean dark-crimson cut onto REAL eclipsed Fuyuki from a safe high 46° angle
                // (never clips lampposts, railings, or buildings — glides straight into playable top-down view!)
                shotId = 6;
                useTheater = false;
                float t = ViewRuntimeUtils.SmoothStep01((elapsed - TheaterEndTime) / Mathf.Max(0.1f, TotalDuration - TheaterEndTime));
                camPos = arenaCenterWorld + new Vector3(
                    Mathf.Lerp(-1.8f, 0f, t),
                    Mathf.Lerp(10.6f, 13.8f, t),
                    Mathf.Lerp(-10.8f, -11.4f, t));
                lookTarget = arenaCenterWorld + new Vector3(0f, Mathf.Lerp(2.4f, 1.1f, t), 0f);
                fov = Mathf.Lerp(50f, 58f, t);
                roll = 0f;
            }
        }

        internal static void Update(
            Simulation world, GameObject darkSakuraPrefab, GameObject angraGrailPrefab,
            float elapsed, bool paused, Action<string, float> play2dCue)
        {
            if (world == null || !world.IsAngraIntroActive || elapsed >= TheaterEndTime)
            {
                Hide();
                return;
            }

            // Staged audio & camera-shake narrative beats synced 1-to-1 with the 5 hard cuts!
            if (!paused && Application.isPlaying && play2dCue != null)
            {
                FireAudioBeat(0, elapsed >= 0.30f, () =>
                {
                    play2dCue("Audio/TohnoShiki/QY-T2", 0.78f);
                    play2dCue("Audio/Events/AngraMainyu/sakura_agony_1", 0.76f);
                    FollowCamera.Shake(3.8f, 0.22f);
                });
                FireAudioBeat(1, elapsed >= Shot1End, () =>
                {
                    play2dCue("Audio/TohnoShiki/QY-T2", 0.90f);
                    play2dCue("Audio/Events/AngraMainyu/sakura_agony_2", 0.84f);
                    FollowCamera.Shake(6.0f, 0.28f);
                });
                FireAudioBeat(2, elapsed >= Shot2End, () =>
                {
                    play2dCue("Audio/TohnoShiki/QY-T2", 0.96f);
                    play2dCue("Audio/Masters/sakura_devour_pull", 0.90f);
                    play2dCue("Audio/Events/AngraMainyu/sakura_agony_break", 0.82f);
                    FollowCamera.Shake(9.0f, 0.36f);
                });
                FireAudioBeat(3, elapsed >= Shot3End, () =>
                {
                    play2dCue("Audio/Events/AngraMainyu/angra_roar_sfx", 0.96f);
                    FollowCamera.Shake(12.5f, 0.48f);
                });
                FireAudioBeat(4, elapsed >= Shot4End, () =>
                {
                    play2dCue("Audio/Events/AngraMainyu/angra_blast_sfx", 1.00f);
                    FollowCamera.Shake(18.5f, 0.62f);
                });
            }

            EvaluateShotCamera(elapsed, Vector3.zero, out _, out _, out Vector3 camPos, out Vector3 lookTarget, out _, out _);
            Vector3 lookFwd = (lookTarget - camPos).sqrMagnitude > 1e-4f ? (lookTarget - camPos).normalized : Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, lookFwd);
            if (camRight.sqrMagnitude < 1e-4f) camRight = Vector3.right;
            else camRight.Normalize();
            Vector3 camUp = Vector3.Cross(lookFwd, camRight).normalized;

            RenderTheaterFrame(darkSakuraPrefab, angraGrailPrefab, elapsed, camPos, camRight, camUp);
        }

        /// <summary>Deterministic visual audit entry point for rendering any exact timestamp of the 5 Theater shots.</summary>
        internal static void RenderAuditShot(
            GameObject darkSakuraPrefab, GameObject angraGrailPrefab, float elapsed,
            out Vector3 camPos, out Vector3 lookTarget, out float fov, out float roll)
        {
            EvaluateShotCamera(elapsed, Vector3.zero, out _, out _, out camPos, out lookTarget, out fov, out roll);
            Vector3 lookFwd = (lookTarget - camPos).sqrMagnitude > 1e-4f ? (lookTarget - camPos).normalized : Vector3.forward;
            Vector3 camRight = Vector3.Cross(Vector3.up, lookFwd);
            if (camRight.sqrMagnitude < 1e-4f) camRight = Vector3.right;
            else camRight.Normalize();
            Vector3 camUp = Vector3.Cross(lookFwd, camRight).normalized;
            RenderTheaterFrame(darkSakuraPrefab, angraGrailPrefab, elapsed, camPos, camRight, camUp);
        }

        static void FireAudioBeat(int bit, bool condition, Action action)
        {
            if (!condition || (beatAudioMask & (1 << bit)) != 0) return;
            beatAudioMask |= 1 << bit;
            action();
        }

        static void RenderTheaterFrame(
            GameObject darkSakuraPrefab, GameObject angraGrailPrefab,
            float elapsed, Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            EnsureSharedAssets();
            var auraMat = DarkSakuraCorruptionView.GetAuraGroundMaterial();
            var burstMat = DarkSakuraCorruptionView.GetBurstGroundMaterial();
            var aerialMat = DarkSakuraCorruptionView.GetAerialMaterial();
            if (domeMat == null || floorMat == null || eclipseMat == null || mistMat == null
                || auraMat == null || burstMat == null || aerialMat == null)
            {
                Hide();
                return;
            }

            EnsureTheaterHierarchy(auraMat, burstMat, aerialMat);
            if (!theaterRoot.activeSelf) theaterRoot.SetActive(true);
            theaterVisible = true;

            float dread = ViewRuntimeUtils.SmoothRange01(0.15f, 5.45f, elapsed);
            float blastT = elapsed >= Shot4End ? Mathf.Clamp01((elapsed - Shot4End) / 1.15f) : -1f;
            float blastFlash = blastT >= 0f ? Mathf.Pow(1f - Mathf.Clamp01(blastT / 0.42f), 2f) : 0f;

            // 1) FUC Stage 8 Blood Cavern Dome + Cracked Obsidian Floor
            domeMpb.Clear();
            domeMpb.SetFloat(IdMode, 0f);
            domeMpb.SetFloat(IdIntensity, Mathf.Lerp(0.18f, 1.0f, dread) + blastFlash * 0.35f);
            domeMpb.SetFloat(IdAlpha, 1f);
            domeMpb.SetFloat(IdTimeOffset, elapsed);
            domeMpb.SetColor(IdPrimaryColor, AbyssBlack);
            domeMpb.SetColor(IdAccentColor, StageCrimson);
            domeRenderer.SetPropertyBlock(domeMpb);

            floorMpb.Clear();
            floorMpb.SetFloat(IdMode, 1f);
            floorMpb.SetFloat(IdIntensity, dread);
            floorMpb.SetFloat(IdAlpha, 1f);
            floorMpb.SetFloat(IdTimeOffset, elapsed);
            floorMpb.SetColor(IdPrimaryColor, AbyssBlack);
            floorMpb.SetColor(IdAccentColor, StageCrimson);
            floorRenderer.SetPropertyBlock(floorMpb);

            // 2) Boiling Grail Mud Lake expanding under Sakura's knees -> full abyssal sea under the Grail
            // Keep floor glossy pitch-obsidian with refined hairline crimson cracks so Sakura & Grail silhouettes read razor-clean!
            float lakeRadius = Mathf.Lerp(1.65f, 6.80f, ViewRuntimeUtils.SmoothRange01(0.20f, 5.10f, elapsed));
            lakeRenderer.transform.localPosition = new Vector3(0f, 0.036f, Mathf.Lerp(0f, GrailOffsetZ * 0.45f, ViewRuntimeUtils.SmoothRange01(3.2f, 5.6f, elapsed)));
            lakeRenderer.transform.localScale = new Vector3(lakeRadius, 1f, lakeRadius);
            lakeMpb.Clear();
            lakeMpb.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
            lakeMpb.SetColor(IdAccentColor, elapsed >= Shot3End ? StageCrimson : new Color(0.95f, 0.024f, 0.035f, 1f));
            lakeMpb.SetFloat(IdMode, 0f);
            lakeMpb.SetFloat(IdProgress, Mathf.Lerp(0.08f, 0.42f, ViewRuntimeUtils.SmoothRange01(2.80f, 5.65f, elapsed)));
            lakeMpb.SetFloat(IdAlpha, Mathf.Lerp(0.76f, 0.98f, dread));
            lakeMpb.SetFloat(IdSeed, 7.77f);
            lakeRenderer.SetPropertyBlock(lakeMpb);

            // 3) Colossal Bleeding Eclipse Eye hovering cleanly ABOVE the Black Grail's jagged chalice crown (exact perspective clearance!)
            float eclipseAlpha = ViewRuntimeUtils.SmoothRange01(2.40f, 4.95f, elapsed) * 0.98f;
            if (eclipseAlpha > 0.01f)
            {
                float eclipseScale = Mathf.Lerp(4.2f, 6.1f, ViewRuntimeUtils.SmoothRange01(3.4f, 5.8f, elapsed))
                    + blastFlash * 0.75f;
                eclipseRenderer.transform.localPosition = new Vector3(0f, 13.85f, GrailOffsetZ + 4.8f);
                eclipseRenderer.transform.localRotation = Quaternion.Euler(10f, 0f, elapsed * 4f);
                eclipseRenderer.transform.localScale = new Vector3(eclipseScale, eclipseScale, 1f);
                eclipseMpb.Clear();
                eclipseMpb.SetFloat(IdMode, 2f);
                eclipseMpb.SetFloat(IdIntensity, dread);
                eclipseMpb.SetFloat(IdAlpha, eclipseAlpha);
                eclipseMpb.SetFloat(IdTimeOffset, elapsed);
                eclipseMpb.SetColor(IdPrimaryColor, AbyssBlack);
                eclipseMpb.SetColor(IdAccentColor, HotCrimson);
                eclipseRenderer.SetPropertyBlock(eclipseMpb);
                if (!eclipseRenderer.gameObject.activeSelf) eclipseRenderer.gameObject.SetActive(true);
            }
            else if (eclipseRenderer.gameObject.activeSelf)
            {
                eclipseRenderer.gameObject.SetActive(false);
            }

            // 4) Low Drifting Dark Ink Mist (only behind the Grail so foreground Sakura & Grail base stay razor-crisp!)
            float mistAlpha = Mathf.Lerp(0.18f, 0.72f, dread);
            for (int i = 0; i < MistCardCount; i++)
            {
                var mr = mistRenderers[i];
                if (mr == null) continue;
                mistMpb.Clear();
                mistMpb.SetFloat(IdMode, 3f);
                mistMpb.SetFloat(IdIntensity, dread);
                mistMpb.SetFloat(IdAlpha, mistAlpha * (i < 2 ? 0.55f : 0.85f));
                mistMpb.SetFloat(IdTimeOffset, elapsed + i * 2.1f);
                mistMpb.SetColor(IdPrimaryColor, AbyssBlack);
                mistMpb.SetColor(IdAccentColor, StageCrimson);
                mr.SetPropertyBlock(mistMpb);
            }

            // 5) 4-Light Dramatic Anime Lighting Rig
            UpdateTheaterLights(elapsed, dread, blastFlash);

            // 6) Dark Sakura Actor (authentic FUC agony_kneel -> agony_hunch -> agony_burst, then consumed at 5.65 s!)
            UpdateSakuraActor(darkSakuraPrefab, elapsed);

            // 7) Colossal Black Grail Actor (hidden Shots 1-3 -> rises slowly directly behind Sakura in Shot 4 -> looms in Shot 5!)
            UpdateGrailActor(angraGrailPrefab, elapsed);

            // 8) Disciplined Background-Flank Shadow Tendrils (fade out cleanly on Shot 5 wide reveal so Grail claws own the silhouette!)
            float tendrilAlpha = ViewRuntimeUtils.SmoothRange01(2.85f, 3.60f, elapsed)
                * (1f - ViewRuntimeUtils.SmoothRange01(5.40f, 5.95f, elapsed));
            UpdateBackgroundTendrils(elapsed, tendrilAlpha, camPos);

            // 9) Rising Crimson Embers & Dark Flakes (with 1.6 m camera-clear tube so zero lens smear!)
            UpdateEmbers(elapsed, ViewRuntimeUtils.SmoothRange01(0.45f, 3.20f, elapsed), camPos, camRight, camUp);

            // 10) Shot 5 Shockwave Eruption Crater (5.65..6.80 s)
            if (blastT >= 0f && blastT < 1f)
            {
                float bAlpha = 1f - ViewRuntimeUtils.SmoothStep01(Mathf.Clamp01((blastT - 0.45f) / 0.55f));
                float bScale = Mathf.Lerp(4.2f, 11.2f, Mathf.Pow(blastT, 0.55f));
                blastRenderer.transform.localPosition = new Vector3(0f, 0.055f, GrailOffsetZ * 0.72f);
                blastRenderer.transform.localScale = new Vector3(bScale, 1f, bScale);
                blastMpb.Clear();
                blastMpb.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.MudObsidian);
                blastMpb.SetColor(IdAccentColor, HotCrimson);
                blastMpb.SetFloat(IdMode, 3f);
                blastMpb.SetFloat(IdProgress, blastT);
                blastMpb.SetFloat(IdAlpha, bAlpha);
                blastMpb.SetFloat(IdSeed, 14.3f);
                blastRenderer.SetPropertyBlock(blastMpb);
                if (!blastRenderer.gameObject.activeSelf) blastRenderer.gameObject.SetActive(true);
            }
            else if (blastRenderer.gameObject.activeSelf)
            {
                blastRenderer.gameObject.SetActive(false);
            }
        }

        static void UpdateTheaterLights(float elapsed, float dread, float blastFlash)
        {
            // Cold pale silver-moonlight key on Sakura's face (dims steadily as the Shadow takes her)
            float keyFade = 1f - ViewRuntimeUtils.SmoothRange01(2.80f, 5.20f, elapsed) * 0.82f;
            keyLight.color = Color.Lerp(new Color(0.88f, 0.90f, 1.00f), new Color(0.75f, 0.40f, 0.48f), dread);
            keyLight.intensity = 9.5f * keyFade;

            // Fierce blood-crimson rim carving Sakura's silver hair & Black Grail silhouette out of the dark
            rimLight.color = new Color(1.0f, 0.07f, 0.11f);
            rimLight.intensity = Mathf.Lerp(3.2f, 18.0f, dread) + blastFlash * 24.0f;

            // Controlled crimson upward under-glow from the boiling mud (eerie without blowing out Sakura's chin/dress)
            float underPulse = 0.90f + 0.10f * Mathf.Sin(elapsed * 8.5f);
            underLight.color = new Color(1.0f, 0.05f, 0.08f);
            underLight.intensity = Mathf.Lerp(1.0f, 5.8f, ViewRuntimeUtils.SmoothRange01(0.45f, 3.80f, elapsed))
                * underPulse * (elapsed < Shot4End ? 1f : 0.35f);

            // Sculptural crimson-amber grazing light in front/above the colossal Black Grail so its obsidian claws & fissures read cleanly
            float grailLit = ViewRuntimeUtils.SmoothRange01(3.85f, 5.20f, elapsed);
            grailLight.color = Color.Lerp(new Color(1.0f, 0.22f, 0.24f), new Color(1.0f, 0.48f, 0.40f), blastFlash);
            grailLight.intensity = 42.0f * grailLit + blastFlash * 44.0f;
        }

        static void UpdateSakuraActor(GameObject prefab, float elapsed)
        {
            // Sakura is completely consumed in the Shot 5 shockwave at 5.65 s!
            if (prefab == null || elapsed >= Shot4End)
            {
                if (sakuraGo != null && sakuraGo.activeSelf) sakuraGo.SetActive(false);
                return;
            }

            if (sakuraGo == null || sakuraSrcPrefab != prefab)
            {
                ViewRuntimeUtils.DestroySafe(sakuraGo);
                sakuraSrcPrefab = prefab;
                sakuraGo = UnityEngine.Object.Instantiate(prefab, theaterRoot.transform);
                sakuraGo.name = "AngraTheaterSakura";
                sakuraGo.hideFlags = HideFlags.HideAndDontSave;
                sakuraAnim = sakuraGo.GetComponent<Animation>();
                if (sakuraAnim != null)
                {
                    sakuraAnim.playAutomatically = false;
                    sakuraAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                sakuraRenderers = sakuraGo.GetComponentsInChildren<Renderer>(true);
                foreach (var smr in sakuraGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                }
                sakuraMpb ??= new MaterialPropertyBlock();
            }

            float tremorAmp = elapsed < Shot1End
                ? Mathf.Lerp(0.002f, 0.010f, elapsed / Shot1End)
                : elapsed < Shot3End
                    ? Mathf.Lerp(0.010f, 0.024f, (elapsed - Shot1End) / (Shot3End - Shot1End))
                    : 0.016f;
            Vector3 tremor = new Vector3(Mathf.Sin(elapsed * 46f) * tremorAmp, 0f, Mathf.Cos(elapsed * 39f) * tremorAmp);

            // Slight dramatic yaw turn per shot; in Shot 4 Sakura stands foreground-left so Grail rises unobstructed right-behind her!
            float yaw = elapsed < Shot2End ? 174f : elapsed < Shot3End ? 155f : 168f;
            Vector3 shotOffset = elapsed >= Shot3End ? new Vector3(-0.85f, 0f, -0.45f) : Vector3.zero;
            sakuraGo.transform.localPosition = shotOffset + tremor;
            sakuraGo.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            sakuraGo.transform.localScale = Vector3.one;
            if (!sakuraGo.activeSelf) sakuraGo.SetActive(true);

            // Progressive Grail blackening across her dress/limbs/hair ONLY — skip face/mouth/eye sub-materials so mouth00 NEVER shows a grey patch!
            float corr = ViewRuntimeUtils.SmoothRange01(0.55f, 5.15f, elapsed) * 0.88f;
            if (sakuraRenderers != null && sakuraMpb != null)
            {
                sakuraMpb.Clear();
                sakuraMpb.SetFloat(IdCorruption, corr);
                for (int r = 0; r < sakuraRenderers.Length; r++)
                {
                    var rend = sakuraRenderers[r];
                    if (rend == null) continue;
                    var mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    string rName = rend.name.ToLowerInvariant();
                    bool rIsFace = rName.Contains("mouth") || rName.Contains("face") || rName.Contains("eye");
                    for (int m = 0; m < mats.Length; m++)
                    {
                        string mName = mats[m] != null ? mats[m].name.ToLowerInvariant() : "";
                        bool mIsFace = rIsFace || mName.Contains("mouth") || mName.Contains("face") || mName.Contains("eye");
                        if (!mIsFace)
                            rend.SetPropertyBlock(sakuraMpb, m);
                    }
                }
            }

            if (sakuraAnim == null) return;

            string clip;
            float normT;
            if (elapsed < Shot2End)
            {
                // Shots 1 & 2 (0.00..3.00 s): authentic FUC sk2_132 — clutches chest (0..0.40) -> stumbles -> drops to both knees covering face (0.40..1.00)
                clip = PickClip(sakuraAnim, "agony_kneel", "spell_f", "stand");
                if (elapsed < Shot1End)
                    normT = Mathf.Lerp(0.04f, 0.36f, elapsed / Shot1End);
                else
                    normT = Mathf.Lerp(0.42f, 0.96f, ViewRuntimeUtils.SmoothStep01((elapsed - Shot1End) / (Shot2End - Shot1End)));
            }
            else if (elapsed < Shot3End)
            {
                // Shot 3 (3.00..4.15 s): authentic FUC sk2_195 — doubled over trembling with head completely hung down!
                clip = PickClip(sakuraAnim, "agony_hunch", "spell_f", "stand");
                float u = (elapsed - Shot2End) / (Shot3End - Shot2End);
                normT = Mathf.Lerp(0.24f, 0.72f, u) + Mathf.Sin(elapsed * 22f) * 0.025f;
            }
            else
            {
                // Shot 4 (4.15..5.65 s): authentic FUC sk2_129 — clutches heart then flings BOTH arms wide as the Black Grail erupts behind her!
                clip = PickClip(sakuraAnim, "agony_burst", "death", "stand");
                float u = ViewRuntimeUtils.SmoothStep01((elapsed - Shot3End) / (Shot4End - Shot3End));
                normT = Mathf.Lerp(0.46f, 0.98f, u);
            }

            var st = sakuraAnim[clip];
            if (st != null)
            {
                if (!sakuraAnim.IsPlaying(clip))
                    sakuraAnim.Play(clip, PlayMode.StopAll);
                st.enabled = true;
                st.weight = 1f;
                st.speed = 0f;
                st.time = Mathf.Clamp01(normT) * st.length;
                sakuraAnim.Sample();
            }
        }

        static void UpdateGrailActor(GameObject prefab, float elapsed)
        {
            // Keep the Black Grail hidden during Shots 1–3 so its emergence behind Sakura in Shot 4 hits like a thunderclap!
            if (prefab == null || elapsed < 3.80f)
            {
                if (grailGo != null && grailGo.activeSelf) grailGo.SetActive(false);
                return;
            }

            if (grailGo == null || grailSrcPrefab != prefab)
            {
                ViewRuntimeUtils.DestroySafe(grailGo);
                grailSrcPrefab = prefab;
                grailGo = UnityEngine.Object.Instantiate(prefab, theaterRoot.transform);
                grailGo.name = "AngraTheaterGrail";
                grailGo.hideFlags = HideFlags.HideAndDontSave;
                grailAnim = grailGo.GetComponent<Animation>();
                if (grailAnim != null)
                {
                    grailAnim.playAutomatically = false;
                    grailAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                foreach (var smr in grailGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                }
            }

            // Steady vertical emergence out of the boiling abyss during Shot 4 -> full towering monolith in Shot 5
            float riseT = ViewRuntimeUtils.SmoothRange01(3.85f, Shot4End, elapsed);
            float sinkY = Mathf.Lerp(-4.8f, 0f, riseT);
            float scale = Mathf.Lerp(0.68f, 1.05f, riseT);
            grailGo.transform.localPosition = new Vector3(0f, sinkY, GrailOffsetZ);
            grailGo.transform.localRotation = Quaternion.Euler(0f, elapsed * 5f, 0f);
            grailGo.transform.localScale = Vector3.one * scale;
            if (!grailGo.activeSelf) grailGo.SetActive(true);

            if (grailAnim == null) return;
            if (elapsed < Shot4End)
            {
                string clip = PickClip(grailAnim, "emerge", "idle", null);
                var st = clip != null ? grailAnim[clip] : null;
                if (st != null)
                {
                    if (!grailAnim.IsPlaying(clip))
                        grailAnim.Play(clip, PlayMode.StopAll);
                    st.enabled = true; st.weight = 1f; st.speed = 0f;
                    st.time = Mathf.Lerp(0.18f, 0.96f, riseT) * st.length;
                    grailAnim.Sample();
                }
            }
            else
            {
                string clip = PickClip(grailAnim, "phase2", "idle", null);
                var st = clip != null ? grailAnim[clip] : null;
                if (st != null)
                {
                    if (!grailAnim.IsPlaying(clip))
                        grailAnim.Play(clip, PlayMode.StopAll);
                    st.enabled = true; st.weight = 1f; st.speed = 0f;
                    float loopT = ((elapsed - Shot4End) * 1.15f) % Mathf.Max(0.1f, st.length);
                    st.time = loopT;
                    grailAnim.Sample();
                }
            }
        }

        static void UpdateBackgroundTendrils(float elapsed, float alpha, Vector3 camPos)
        {
            if (alpha <= 0.01f)
            {
                if (tendrilGo != null && tendrilGo.activeSelf) tendrilGo.SetActive(false);
                return;
            }

            float surge = ViewRuntimeUtils.SmoothRange01(2.85f, 5.20f, elapsed);
            Vector3 anchor = StageOrigin + new Vector3(0f, 0f, Mathf.Lerp(1.60f, GrailOffsetZ, surge));
            int vPer = (TendrilSegs + 1) * 2;
            for (int r = 0; r < TendrilCount; r++)
            {
                // Split cleanly into left/right background wings flanking Sakura & the Grail (never crossing the center!)
                bool leftWing = r < TendrilCount / 2;
                float wingIdx = (leftWing ? r : r - TendrilCount / 2) / Mathf.Max(1f, TendrilCount / 2f - 1f);
                float ang0 = leftWing
                    ? Mathf.Lerp(0.62f, 0.92f, wingIdx) * Mathf.PI
                    : Mathf.Lerp(0.08f, 0.38f, wingIdx) * Mathf.PI;
                float sideSign = leftWing ? -1f : 1f;
                float startR = Mathf.Lerp(1.85f, 3.60f, surge) + (r % 2) * 0.45f;
                float reachH = Mathf.Lerp(2.6f, 7.6f, surge) * (0.76f + 0.24f * Mathf.Sin(r * 1.9f));

                Vector3 prev = anchor + new Vector3(Mathf.Cos(ang0) * startR, 0.02f, Mathf.Sin(ang0) * startR);
                for (int s = 0; s <= TendrilSegs; s++)
                {
                    float vf = s / (float)TendrilSegs;
                    // Smooth cubic outward-and-inward S-curve whip (zero sharp V-kinks!)
                    float sway = Mathf.Sin(vf * Mathf.PI * 1.4f + elapsed * 2.2f + r * 1.3f) * 0.32f * vf;
                    float spread = startR + Mathf.Sin(vf * Mathf.PI * 0.85f) * Mathf.Lerp(0.75f, 2.35f, surge);
                    float ang = ang0 + sideSign * vf * 0.22f + sway * 0.12f;
                    float y = vf * reachH;
                    Vector3 cur = anchor + new Vector3(Mathf.Cos(ang) * spread, y, Mathf.Sin(ang) * spread + vf * 0.8f);

                    Vector3 tang = s == 0 ? Vector3.up : (cur - prev).normalized;
                    if (tang.sqrMagnitude < 1e-5f) tang = Vector3.up;
                    prev = cur;

                    Vector3 perp = Vector3.Cross(tang, (camPos - cur).normalized);
                    if (perp.sqrMagnitude < 1e-4f) perp = Vector3.right;
                    else perp.Normalize();

                    float halfW = Mathf.Lerp(0.18f, 0.025f, Mathf.Pow(vf, 0.85f));
                    int vi = r * vPer + s * 2;
                    tendrilVerts[vi] = cur - perp * halfW;
                    tendrilVerts[vi + 1] = cur + perp * halfW;
                    var col = new Color(1f, 1f, 1f, alpha);
                    tendrilColors[vi] = col;
                    tendrilColors[vi + 1] = col;
                }
            }

            tendrilMesh.vertices = tendrilVerts;
            tendrilMesh.colors = tendrilColors;
            tendrilMesh.RecalculateBounds();
            tendrilMpb.Clear();
            tendrilMpb.SetColor(IdPrimaryColor, DarkSakuraCorruptionView.RibbonObsidian);
            tendrilMpb.SetColor(IdAccentColor, HotCrimson);
            tendrilMpb.SetFloat(IdMode, 1f);
            tendrilMpb.SetFloat(IdProgress, surge);
            tendrilMpb.SetFloat(IdAlpha, alpha * 0.96f);
            tendrilMpb.SetFloat(IdSeed, 4.12f);
            tendrilRenderer.SetPropertyBlock(tendrilMpb);
            if (!tendrilGo.activeSelf) tendrilGo.SetActive(true);
        }

        static void UpdateEmbers(float elapsed, float alpha, Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            if (alpha <= 0.01f)
            {
                if (emberGo != null && emberGo.activeSelf) emberGo.SetActive(false);
                return;
            }

            Vector3 origin = StageOrigin + new Vector3(0f, 0f, GrailOffsetZ * 0.45f);
            for (int i = 0; i < EmberCount; i++)
            {
                float h1 = (i * 73 % 97) / 97f;
                float h2 = (i * 41 % 89) / 89f;
                float frac = (elapsed * (0.14f + 0.10f * h1) + h2) % 1f;
                float ang = h1 * Mathf.PI * 2f + elapsed * (0.10f + 0.06f * h2);
                float rad = Mathf.Lerp(1.6f, 9.2f, h2);
                float y = 0.25f + frac * 8.6f;
                Vector3 pos = origin + new Vector3(
                    Mathf.Cos(ang) * rad + Mathf.Sin(elapsed * 1.4f + i) * 0.35f,
                    y,
                    Mathf.Sin(ang) * rad + Mathf.Cos(elapsed * 1.1f + i) * 0.35f);

                // Keep a clean 1.85 m buffer around the camera so no ember ever smears across the lens!
                float camFade = Mathf.Clamp01((Vector3.Distance(pos, camPos) - 1.85f) / 1.00f);
                float env = Mathf.Sin(frac * Mathf.PI) * camFade;
                float sz = (i % 5 == 0 ? 0.20f : 0.11f) * (0.75f + 0.45f * env);
                Vector3 rx = camRight * (sz * 0.65f);
                Vector3 ry = camUp * sz;

                int vi = i * 4;
                emberVerts[vi + 0] = pos - rx - ry;
                emberVerts[vi + 1] = pos + rx - ry;
                emberVerts[vi + 2] = pos + rx + ry;
                emberVerts[vi + 3] = pos - rx + ry;
                var col = new Color(1f, 1f, 1f, alpha * env * 0.90f);
                emberColors[vi + 0] = col; emberColors[vi + 1] = col;
                emberColors[vi + 2] = col; emberColors[vi + 3] = col;
            }

            emberMesh.vertices = emberVerts;
            emberMesh.colors = emberColors;
            emberMesh.RecalculateBounds();
            emberMpb.Clear();
            emberMpb.SetColor(IdPrimaryColor, new Color(0.004f, 0.001f, 0.003f, 0.92f));
            emberMpb.SetColor(IdAccentColor, HotCrimson);
            emberMpb.SetFloat(IdMode, 2f);
            emberMpb.SetFloat(IdProgress, 0.45f);
            emberMpb.SetFloat(IdAlpha, alpha);
            emberMpb.SetFloat(IdSeed, 5.13f);
            emberRenderer.SetPropertyBlock(emberMpb);
            if (!emberGo.activeSelf) emberGo.SetActive(true);
        }

        static string PickClip(Animation anim, string primary, string fallback1, string fallback2)
        {
            if (primary != null && anim[primary] != null) return primary;
            if (fallback1 != null && anim[fallback1] != null) return fallback1;
            if (fallback2 != null && anim[fallback2] != null) return fallback2;
            return null;
        }

        static void EnsureSharedAssets()
        {
            if (sharedLoaded) return;
            sharedLoaded = true;
            EnsureReloadHook();

            var sh = ViewRuntimeUtils.ResolveShader("Vfx/AngraTheaterStage", "Fbt/AngraTheaterStage");
            if (sh == null) return;

            texEnkei = Resources.Load<Texture2D>("Vfx/Angra/angra_enkei");
            texCloud = Resources.Load<Texture2D>("Vfx/Angra/angra_cloud");
            texGround = Resources.Load<Texture2D>("Vfx/Angra/angra_ground");
            texFog = Resources.Load<Texture2D>("Vfx/Angra/angra_fog");

            domeMat = CreateStageMat(sh, 2950);
            floorMat = CreateStageMat(sh, 2954);
            eclipseMat = CreateStageMat(sh, 2962);
            mistMat = CreateStageMat(sh, 3018);

            domeMesh = BuildInvertedSkyDome(42f, 36, 18);
            floorMesh = BuildUnitQuadXZ(32f);
            eclipseMesh = BuildUnitQuadXY(1f);
            mistMesh = BuildUnitQuadXY(1f);
            lakeMesh = BuildPolarDisc(64, 10);
            blastMesh = BuildPolarDisc(64, 12);
        }

        static Material CreateStageMat(Shader sh, int renderQueue)
        {
            var m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, renderQueue = renderQueue };
            if (texEnkei != null) m.SetTexture(IdEnkeiTex, texEnkei);
            if (texCloud != null) m.SetTexture(IdCloudTex, texCloud);
            if (texGround != null) m.SetTexture(IdGroundTex, texGround);
            if (texFog != null) m.SetTexture(IdFogTex, texFog);
            return m;
        }

        static void EnsureTheaterHierarchy(Material auraMat, Material burstMat, Material aerialMat)
        {
            if (theaterRoot != null) return;

            theaterRoot = new GameObject("AngraIntroTheaterRoot") { hideFlags = HideFlags.HideAndDontSave };
            theaterRoot.transform.position = StageOrigin;

            domeRenderer = CreateChildMesh("CavernSkyDome", theaterRoot.transform, domeMesh, domeMat, Vector3.zero, Quaternion.identity);
            floorRenderer = CreateChildMesh("ObsidianFloor", theaterRoot.transform, floorMesh, floorMat, Vector3.zero, Quaternion.identity);
            eclipseRenderer = CreateChildMesh("BleedingEclipseRift", theaterRoot.transform, eclipseMesh, eclipseMat, new Vector3(0f, 7.2f, GrailOffsetZ + 10.5f), Quaternion.identity);
            lakeRenderer = CreateChildMesh("TheaterGrailLake", theaterRoot.transform, lakeMesh, auraMat, new Vector3(0f, 0.036f, 0f), Quaternion.identity);
            blastRenderer = CreateChildMesh("TheaterShockwaveCrater", theaterRoot.transform, blastMesh, burstMat, new Vector3(0f, 0.055f, GrailOffsetZ * 0.72f), Quaternion.identity);
            blastRenderer.gameObject.SetActive(false);

            // 4 low dark ink mist curtains strictly BEHIND the Grail (never washing out Sakura or the Grail's front claws!)
            Vector3[] mistPos =
            {
                new Vector3(-4.2f, 1.45f, 7.60f),
                new Vector3(4.2f, 1.65f, 8.20f),
                new Vector3(-6.4f, 2.30f, 11.40f),
                new Vector3(6.4f, 2.40f, 12.00f),
            };
            Vector3[] mistScales =
            {
                new Vector3(8.5f, 2.7f, 1f),
                new Vector3(9.2f, 3.1f, 1f),
                new Vector3(15.0f, 4.4f, 1f),
                new Vector3(16.0f, 4.8f, 1f),
            };
            for (int i = 0; i < MistCardCount; i++)
            {
                mistRenderers[i] = CreateChildMesh($"AbyssMist_{i}", theaterRoot.transform, mistMesh, mistMat, mistPos[i], Quaternion.identity);
                mistRenderers[i].transform.localScale = mistScales[i];
            }

            // Dynamic tendrils + embers
            int vPer = (TendrilSegs + 1) * 2;
            tendrilVerts = new Vector3[TendrilCount * vPer];
            tendrilColors = new Color[tendrilVerts.Length];
            var tUvs = new Vector2[tendrilVerts.Length];
            var tTris = new int[TendrilCount * TendrilSegs * 6];
            int ti = 0;
            for (int r = 0; r < TendrilCount; r++)
            {
                for (int s = 0; s <= TendrilSegs; s++)
                {
                    int vi = r * vPer + s * 2;
                    float v = s / (float)TendrilSegs;
                    tUvs[vi] = new Vector2(0f, v);
                    tUvs[vi + 1] = new Vector2(1f, v);
                    if (s < TendrilSegs)
                    {
                        tTris[ti++] = vi; tTris[ti++] = vi + 1; tTris[ti++] = vi + 2;
                        tTris[ti++] = vi + 1; tTris[ti++] = vi + 3; tTris[ti++] = vi + 2;
                    }
                }
            }
            tendrilGo = DarkSakuraCorruptionView.CreateVfxMeshObject("TheaterTendrils", aerialMat, out tendrilMesh, out tendrilRenderer);
            tendrilGo.transform.SetParent(theaterRoot.transform, true);
            tendrilMesh.MarkDynamic();
            tendrilMesh.vertices = tendrilVerts;
            tendrilMesh.uv = tUvs;
            tendrilMesh.colors = tendrilColors;
            tendrilMesh.triangles = tTris;

            emberVerts = new Vector3[EmberCount * 4];
            emberColors = new Color[EmberCount * 4];
            var eUvs = new Vector2[EmberCount * 4];
            var eTris = new int[EmberCount * 6];
            for (int i = 0; i < EmberCount; i++)
            {
                int vi = i * 4, eti = i * 6;
                eUvs[vi + 0] = new Vector2(0, 0); eUvs[vi + 1] = new Vector2(1, 0);
                eUvs[vi + 2] = new Vector2(1, 1); eUvs[vi + 3] = new Vector2(0, 1);
                eTris[eti + 0] = vi + 0; eTris[eti + 1] = vi + 2; eTris[eti + 2] = vi + 1;
                eTris[eti + 3] = vi + 0; eTris[eti + 4] = vi + 3; eTris[eti + 5] = vi + 2;
            }
            emberGo = DarkSakuraCorruptionView.CreateVfxMeshObject("TheaterEmbers", aerialMat, out emberMesh, out emberRenderer);
            emberGo.transform.SetParent(theaterRoot.transform, true);
            emberMesh.MarkDynamic();
            emberMesh.vertices = emberVerts;
            emberMesh.uv = eUvs;
            emberMesh.colors = emberColors;
            emberMesh.triangles = eTris;

            // 4 shadowless dramatic anime point lights
            keyLight = CreateTheaterLight("KeyMoonLight", theaterRoot.transform, new Vector3(-1.55f, 2.55f, -2.45f), 14f);
            rimLight = CreateTheaterLight("CrimsonRimLight", theaterRoot.transform, new Vector3(0.20f, 4.40f, 4.80f), 24f);
            underLight = CreateTheaterLight("MudUnderLight", theaterRoot.transform, new Vector3(0.0f, 0.32f, -0.58f), 8.0f);
            grailLight = CreateTheaterLight("GrailSculptLight", theaterRoot.transform, new Vector3(-1.60f, 5.40f, 0.60f), 28f);

            domeMpb = new MaterialPropertyBlock();
            floorMpb = new MaterialPropertyBlock();
            eclipseMpb = new MaterialPropertyBlock();
            mistMpb = new MaterialPropertyBlock();
            lakeMpb = new MaterialPropertyBlock();
            blastMpb = new MaterialPropertyBlock();
            tendrilMpb = new MaterialPropertyBlock();
            emberMpb = new MaterialPropertyBlock();
        }

        static Light CreateTheaterLight(string name, Transform parent, Vector3 localPos, float range)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        static MeshRenderer CreateChildMesh(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static Mesh BuildInvertedSkyDome(float radius, int lonSegs, int latSegs)
        {
            int cols = lonSegs + 1;
            int rows = latSegs + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var colors = new Color[cols * rows];
            var tris = new int[lonSegs * latSegs * 6];
            for (int y = 0; y < rows; y++)
            {
                float v = y / (float)latSegs;
                float elev = Mathf.Lerp(-0.18f, Mathf.PI * 0.495f, v);
                float py = Mathf.Sin(elev) * radius;
                float r = Mathf.Cos(elev) * radius;
                for (int x = 0; x < cols; x++)
                {
                    float u = x / (float)lonSegs;
                    float az = u * Mathf.PI * 2f;
                    int i = y * cols + x;
                    verts[i] = new Vector3(Mathf.Cos(az) * r, py, Mathf.Sin(az) * r);
                    uvs[i] = new Vector2(u, v);
                    colors[i] = Color.white;
                }
            }
            int ti = 0;
            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < lonSegs; x++)
                {
                    int i = y * cols + x;
                    tris[ti++] = i; tris[ti++] = i + 1; tris[ti++] = i + cols;
                    tris[ti++] = i + 1; tris[ti++] = i + cols + 1; tris[ti++] = i + cols;
                }
            }
            var m = new Mesh { name = "AngraTheaterDome", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.colors = colors; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildUnitQuadXZ(float halfSize)
        {
            var m = new Mesh { name = "AngraTheaterFloor", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-halfSize, 0f, -halfSize), new Vector3(halfSize, 0f, -halfSize),
                new Vector3(halfSize, 0f, halfSize), new Vector3(-halfSize, 0f, halfSize),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildUnitQuadXY(float halfSize)
        {
            var m = new Mesh { name = "AngraTheaterQuadXY", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-halfSize, -halfSize, 0f), new Vector3(halfSize, -halfSize, 0f),
                new Vector3(halfSize, halfSize, 0f), new Vector3(-halfSize, halfSize, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildPolarDisc(int segs, int rings)
        {
            int vertCount = 1 + segs * rings;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            verts[0] = Vector3.zero; uvs[0] = Vector2.zero; colors[0] = Color.white;
            for (int r = 1; r <= rings; r++)
            {
                float rf = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float sf = s / (float)segs;
                    float ang = sf * Mathf.PI * 2f;
                    int vi = 1 + (r - 1) * segs + s;
                    verts[vi] = new Vector3(Mathf.Cos(ang) * rf, 0f, Mathf.Sin(ang) * rf);
                    uvs[vi] = new Vector2(rf, sf);
                    colors[vi] = Color.white;
                }
            }
            var tris = new int[segs * 3 + (rings - 1) * segs * 6];
            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris[ti++] = 0; tris[ti++] = 1 + next; tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int inner = 1 + (r - 1) * segs;
                int outer = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    tris[ti++] = inner + s; tris[ti++] = outer + next; tris[ti++] = outer + s;
                    tris[ti++] = inner + s; tris[ti++] = inner + next; tris[ti++] = outer + next;
                }
            }
            var m = new Mesh { name = "AngraTheaterPolarDisc", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts; m.uv = uvs; m.colors = colors; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        internal static void Hide()
        {
            theaterVisible = false;
            if (theaterRoot != null && theaterRoot.activeSelf)
                theaterRoot.SetActive(false);
        }

        internal static void Dispose()
        {
            theaterVisible = false;
            lastShotId = -1;
            beatAudioMask = 0;
            ViewRuntimeUtils.DestroySafe(theaterRoot);
            theaterRoot = null;
            sakuraGo = null; sakuraSrcPrefab = null; sakuraAnim = null; sakuraRenderers = null;
            grailGo = null; grailSrcPrefab = null; grailAnim = null;
            domeRenderer = null; floorRenderer = null; eclipseRenderer = null; lakeRenderer = null; blastRenderer = null;
            for (int i = 0; i < MistCardCount; i++) mistRenderers[i] = null;
            keyLight = null; rimLight = null; underLight = null; grailLight = null;
            tendrilGo = null; tendrilRenderer = null;
            ViewRuntimeUtils.DestroySafe(tendrilMesh); tendrilMesh = null;
            emberGo = null; emberRenderer = null;
            ViewRuntimeUtils.DestroySafe(emberMesh); emberMesh = null;

            ViewRuntimeUtils.DestroySafe(domeMat); domeMat = null;
            ViewRuntimeUtils.DestroySafe(floorMat); floorMat = null;
            ViewRuntimeUtils.DestroySafe(eclipseMat); eclipseMat = null;
            ViewRuntimeUtils.DestroySafe(mistMat); mistMat = null;
            ViewRuntimeUtils.DestroySafe(domeMesh); domeMesh = null;
            ViewRuntimeUtils.DestroySafe(floorMesh); floorMesh = null;
            ViewRuntimeUtils.DestroySafe(eclipseMesh); eclipseMesh = null;
            ViewRuntimeUtils.DestroySafe(mistMesh); mistMesh = null;
            ViewRuntimeUtils.DestroySafe(lakeMesh); lakeMesh = null;
            ViewRuntimeUtils.DestroySafe(blastMesh); blastMesh = null;
            sharedLoaded = false;
        }

        static void EnsureReloadHook()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            }
#endif
        }
    }
}
