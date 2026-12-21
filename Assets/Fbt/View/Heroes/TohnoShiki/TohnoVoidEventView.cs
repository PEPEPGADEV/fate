using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only presentation for Tohno Shiki's Round 8 Void Trial:
    /// renders a subtle grounding mist under Tohno's feet in the pitch-black void,
    /// an alternating left/right glowing footprint trail and Exit Rift that are completely
    /// invisible until Mystic Eyes of Death Perception (<see cref="TohnoShikiCombo"/>) are active,
    /// plus local void audio muffling and transition cues.
    /// </summary>
    internal sealed class TohnoVoidEventView
    {
        const string SfxEnter = "TohnoShiki/Nanaya_Guse";
        const string SfxEscape = "TohnoShiki/QY-ClaHit2";
        const string SfxFail = "TohnoShiki/QY-ClaHit";

        const int MaxFootprints = 72;
        const float FootprintStrideMeters = 0.92f;
        const float FootprintLateralOffsetMeters = 0.19f;
        const float FootprintWidthMeters = 0.42f;
        const float FootprintLengthMeters = 0.78f;

        static readonly int ColorId = Shader.PropertyToID("_Color");

        static Mesh sharedQuadMesh;
        static Texture2D sharedFootprintTex;
        static Texture2D sharedHaloTex;
        static Texture2D sharedRingTex;
        static Texture2D sharedRiftTex;
        static Material sharedFootprintMat;
        static Material sharedHaloMat;
        static Material sharedRingMat;
        static Material sharedRiftMat;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        readonly Num.Vector2[] waypointBuf = new Num.Vector2[TohnoVoidTrial.MaxWaypoints];
        readonly Vector3[] printPositions = new Vector3[MaxFootprints];
        readonly float[] printYaws = new float[MaxFootprints];
        readonly bool[] printIsRight = new bool[MaxFootprints];
        readonly float[] printFracs = new float[MaxFootprints];

        GameObject rootGo;
        GameObject groundHaloGo;
        MeshRenderer groundHaloRenderer;
        GameObject trailRootGo;
        MeshRenderer[] printRenderers;
        GameObject exitRingGo;
        MeshRenderer exitRingRenderer;
        GameObject exitRiftGoA;
        MeshRenderer exitRiftRendererA;
        GameObject exitRiftGoB;
        MeshRenderer exitRiftRendererB;

        GameObject audioHost;
        AudioSource audioSource;
        MaterialPropertyBlock propBlock;

        int builtPrintCount;
        int cachedWaypointCount;
        Num.Vector2 cachedStart;
        Num.Vector2 cachedExit;
        float revealAlpha;
        float pulseClock;
        bool ownsMuffle;
        bool paused;

        public void OnPauseChanged(bool isPaused)
        {
            paused = isPaused;
            if (audioSource != null)
            {
                if (isPaused && audioSource.isPlaying) audioSource.Pause();
                else if (!isPaused) audioSource.UnPause();
            }
        }

        public void Step(Unit unit, bool ownHeroUnit)
        {
            float udt = paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!ownHeroUnit || unit == null || !unit.IsAlive)
            {
                ReleaseMuffleIfOwned(udt, immediate: !ownHeroUnit);
                HideVisuals();
                return;
            }

            VoidTrialViewState state = default;
            IVoidTrialAbility provider = null;
            var abs = unit.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(unit, out state) && state.Active)
                {
                    provider = vt;
                    break;
                }
            }

            if (provider == null || !state.Active)
            {
                ReleaseMuffleIfOwned(udt, immediate: false);
                HideVisuals();
                return;
            }

            // Softly muffle outside Fuyuki battle sounds while isolated in the black void.
            ViewClock.SetMentalMuffle(0.84f, udt);
            ownsMuffle = true;

            EnsureVisuals();
            if (rootGo == null) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            pulseClock += udt;

            // 1. Subtle dark grounding mist under Tohno's feet so walking in pitch blackness feels tactile.
            var heroWorld = WorldScale.ToWorld(unit.Position);
            if (groundHaloGo != null)
            {
                groundHaloGo.transform.position = new Vector3(heroWorld.x, heroWorld.y + 0.015f, heroWorld.z);
                float haloBreath = 0.24f + 0.05f * Mathf.Sin(pulseClock * 2.1f);
                var haloCol = state.RevealTrail
                    ? new Color(0.14f, 0.30f, 0.44f, haloBreath * 1.15f)
                    : new Color(0.16f, 0.17f, 0.22f, haloBreath);
                ApplyColor(groundHaloRenderer, haloCol);
            }

            // 2. Rebuild procedural footprint curve when trail waypoints change.
            int wpCount = provider.CopyVoidTrailPoints(unit, waypointBuf);
            if (wpCount >= 2 && (wpCount != cachedWaypointCount || waypointBuf[0] != cachedStart || waypointBuf[wpCount - 1] != cachedExit))
            {
                RebuildFootprintCurve(wpCount);
            }

            // 3. Strictly gate footprints & Exit Rift on Mystic Eyes activation (state.RevealTrail).
            float targetReveal = state.RevealTrail ? 1f : 0f;
            float fadeRate = targetReveal > revealAlpha ? 3.8f : 4.8f;
            revealAlpha = Mathf.MoveTowards(revealAlpha, targetReveal, udt * fadeRate);

            bool showTrail = revealAlpha > 0.002f && builtPrintCount > 0;
            if (trailRootGo != null && trailRootGo.activeSelf != showTrail)
                trailRootGo.SetActive(showTrail);

            if (!showTrail) return;

            // Update glowing alternating footprints with forward traveling pulse wave toward Exit.
            float exitGlowBoost = state.Escaped ? 1.35f : 1f;
            for (int i = 0; i < builtPrintCount; i++)
            {
                var mr = printRenderers[i];
                if (mr == null) continue;
                float frac = printFracs[i];
                float wave = 0.5f + 0.5f * Mathf.Sin(pulseClock * 2.8f - frac * 14.5f);
                wave = wave * wave; // luminous crest flowing Start -> Exit

                float distMeters = Vector3.Distance(heroWorld, printPositions[i]);
                float prox = Mathf.Lerp(1.0f, 0.52f, Mathf.Clamp01((distMeters - 5.0f) / 18f));
                float alpha = Mathf.Clamp01(revealAlpha * (0.68f + 0.32f * wave) * prox * exitGlowBoost);

                // Ethereal Mystic Eyes cyan-blue along path, shifting to vivid Death-Line crimson near Exit.
                float nearExit = SmoothEdge(0.76f, 1.0f, frac);
                var baseCol = Color.Lerp(
                    new Color(0.24f, 0.88f, 1.00f, 1f),
                    new Color(1.00f, 0.24f, 0.40f, 1f),
                    nearExit);
                baseCol = Color.Lerp(baseCol, Color.white, wave * 0.45f);
                baseCol.a = alpha;
                ApplyColor(mr, baseCol);
            }

            // Update glowing Exit Ring + vertical Exit Rift doorway at ExitPosition.
            var exitWorld = WorldScale.ToWorld(state.ExitPosition);
            float exitDiam = Mathf.Max(2.8f, state.ExitRadius * 2f * WorldScale.MetersPerUnit);
            float exitPulse = 0.86f + 0.14f * Mathf.Sin(pulseClock * 3.8f);

            if (exitRingGo != null)
            {
                exitRingGo.transform.position = new Vector3(exitWorld.x, exitWorld.y + 0.04f, exitWorld.z);
                exitRingGo.transform.localScale = new Vector3(exitDiam, exitDiam, 1f);
                ApplyColor(exitRingRenderer, new Color(0.45f, 0.92f, 1.00f, revealAlpha * 0.95f * exitPulse));
            }
            if (exitRiftGoA != null && exitRiftGoB != null)
            {
                float h = state.Escaped ? 4.4f : 3.6f;
                float w = state.Escaped ? 2.6f : 2.1f;
                var riftPos = new Vector3(exitWorld.x, exitWorld.y + h * 0.48f, exitWorld.z);
                exitRiftGoA.transform.SetPositionAndRotation(riftPos, Quaternion.Euler(0f, pulseClock * 16f, 0f));
                exitRiftGoA.transform.localScale = new Vector3(w, h, 1f);
                exitRiftGoB.transform.SetPositionAndRotation(riftPos, Quaternion.Euler(0f, pulseClock * 16f + 90f, 0f));
                exitRiftGoB.transform.localScale = new Vector3(w, h, 1f);

                var riftCol = state.Escaped
                    ? new Color(1.0f, 0.98f, 1.0f, revealAlpha)
                    : new Color(0.72f, 0.96f, 1.00f, revealAlpha * 0.98f * exitPulse);
                ApplyColor(exitRiftRendererA, riftCol);
                ApplyColor(exitRiftRendererB, riftCol);
            }
        }

        public bool OnAbilityCue(Unit unit, in SimEvent ev, bool own)
        {
            if (ev.SecondaryId < TohnoShikiD.CueVoidEnter || ev.SecondaryId > TohnoShikiD.CueVoidFail)
                return false;
            if (!own || unit == null)
                return true;

            switch (ev.SecondaryId)
            {
                case TohnoShikiD.CueVoidEnter:
                    PlayLocal2D(SfxEnter, 0.72f, pitch: 0.86f);
                    FollowCamera.Shake(0.45f, 0.08f);
                    break;
                case TohnoShikiD.CueVoidEscape:
                    PlayLocal2D(SfxEscape, 0.75f, pitch: 1.12f);
                    FollowCamera.Shake(0.60f, 0.10f);
                    break;
                case TohnoShikiD.CueVoidFail:
                    PlayLocal2D(SfxFail, 0.78f, pitch: 0.82f);
                    FollowCamera.Shake(0.85f, 0.11f);
                    break;
            }
            return true;
        }

        void RebuildFootprintCurve(int wpCount)
        {
            cachedWaypointCount = wpCount;
            cachedStart = waypointBuf[0];
            cachedExit = waypointBuf[wpCount - 1];
            builtPrintCount = 0;

            // Dense Catmull-Rom polyline sampling, then place alternating L/R prints at constant world stride.
            const int subStepsPerSeg = 14;
            int segs = wpCount - 1;
            Vector3 prevPt = WorldScale.ToWorld(waypointBuf[0]);
            float accum = FootprintStrideMeters * 0.45f; // first step shortly ahead of start
            bool rightFoot = false;

            for (int seg = 0; seg < segs && builtPrintCount < MaxFootprints; seg++)
            {
                var p0 = waypointBuf[Math.Max(0, seg - 1)];
                var p1 = waypointBuf[seg];
                var p2 = waypointBuf[seg + 1];
                var p3 = waypointBuf[Math.Min(wpCount - 1, seg + 2)];

                for (int s = 1; s <= subStepsPerSeg && builtPrintCount < MaxFootprints; s++)
                {
                    float u = s / (float)subStepsPerSeg;
                    var simPt = EvalCatmullRom(p0, p1, p2, p3, u);
                    var curPt = WorldScale.ToWorld(simPt);
                    var delta = curPt - prevPt;
                    delta.y = 0f;
                    float segLen = delta.magnitude;
                    if (segLen < 1e-4f) continue;

                    var dir = delta / segLen;
                    var right = new Vector3(dir.z, 0f, -dir.x);
                    float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

                    accum += segLen;
                    while (accum >= FootprintStrideMeters && builtPrintCount < MaxFootprints)
                    {
                        accum -= FootprintStrideMeters;
                        float back = accum;
                        var centerPt = curPt - dir * back;
                        float lat = rightFoot ? FootprintLateralOffsetMeters : -FootprintLateralOffsetMeters;
                        var footPt = centerPt + right * lat;
                        footPt.y = WorldScale.GroundY(footPt.x, footPt.z) + 0.035f;

                        printPositions[builtPrintCount] = footPt;
                        printYaws[builtPrintCount] = yaw;
                        printIsRight[builtPrintCount] = rightFoot;
                        builtPrintCount++;
                        rightFoot = !rightFoot;
                    }
                    prevPt = curPt;
                }
            }

            // Apply transforms onto pooled footprint quads.
            for (int i = 0; i < MaxFootprints; i++)
            {
                var mr = printRenderers[i];
                if (mr == null) continue;
                bool active = i < builtPrintCount;
                if (mr.gameObject.activeSelf != active)
                    mr.gameObject.SetActive(active);
                if (!active) continue;

                printFracs[i] = builtPrintCount > 1 ? i / (float)(builtPrintCount - 1) : 1f;
                mr.transform.SetPositionAndRotation(
                    printPositions[i],
                    Quaternion.Euler(90f, printYaws[i], 0f));
                float sx = printIsRight[i] ? FootprintWidthMeters : -FootprintWidthMeters;
                mr.transform.localScale = new Vector3(sx, FootprintLengthMeters, 1f);
            }
        }

        static Num.Vector2 EvalCatmullRom(Num.Vector2 p0, Num.Vector2 p1, Num.Vector2 p2, Num.Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1)
                + (-p0 + p2) * t
                + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        void EnsureVisuals()
        {
            if (rootGo != null) return;
            EnsureSharedAssets();
            if (sharedQuadMesh == null || sharedFootprintMat == null) return;

            rootGo = new GameObject("TohnoVoidEventRoot") { hideFlags = HideFlags.DontSave };

            groundHaloGo = CreateQuadObject("VoidGroundHalo", rootGo.transform, sharedHaloMat, out groundHaloRenderer);
            groundHaloGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            groundHaloGo.transform.localScale = new Vector3(5.4f, 5.4f, 1f);

            trailRootGo = new GameObject("VoidFootprintTrail") { hideFlags = HideFlags.DontSave };
            trailRootGo.transform.SetParent(rootGo.transform, false);
            trailRootGo.SetActive(false);

            printRenderers = new MeshRenderer[MaxFootprints];
            for (int i = 0; i < MaxFootprints; i++)
            {
                var fp = CreateQuadObject($"VoidPrint_{i}", trailRootGo.transform, sharedFootprintMat, out printRenderers[i]);
                fp.SetActive(false);
            }

            exitRingGo = CreateQuadObject("VoidExitRing", trailRootGo.transform, sharedRingMat, out exitRingRenderer);
            exitRingGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            exitRiftGoA = CreateQuadObject("VoidExitRiftA", trailRootGo.transform, sharedRiftMat, out exitRiftRendererA);
            exitRiftGoB = CreateQuadObject("VoidExitRiftB", trailRootGo.transform, sharedRiftMat, out exitRiftRendererB);
        }

        static GameObject CreateQuadObject(string name, Transform parent, Material mat, out MeshRenderer mr)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedQuadMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void ApplyColor(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            propBlock ??= new MaterialPropertyBlock();
            propBlock.SetColor(ColorId, c);
            mr.SetPropertyBlock(propBlock);
        }

        void PlayLocal2D(string clipPath, float volumeScale, float pitch)
        {
            if (audioHost == null)
            {
                audioHost = new GameObject("TohnoVoidAudio") { hideFlags = HideFlags.DontSave };
                audioSource = audioHost.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.bypassListenerEffects = true;
                audioSource.priority = 24;
            }
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null || audioSource == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void ReleaseMuffleIfOwned(float udt, bool immediate)
        {
            if (!ownsMuffle) return;
            if (immediate)
            {
                ViewClock.SetMentalMuffle(0f, -1f);
                ownsMuffle = false;
                return;
            }
            ViewClock.SetMentalMuffle(0f, udt);
            if (ViewClock.EnvironmentMuffle <= 0.002f)
                ownsMuffle = false;
        }

        void HideVisuals()
        {
            revealAlpha = 0f;
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        public void Reset(bool destroyImmediate)
        {
            ReleaseMuffleIfOwned(0f, immediate: true);
            revealAlpha = 0f;
            pulseClock = 0f;
            cachedWaypointCount = 0;
            builtPrintCount = 0;
            if (destroyImmediate)
            {
                ViewRuntimeUtils.DestroySafe(ref rootGo);
                groundHaloGo = null;
                groundHaloRenderer = null;
                trailRootGo = null;
                printRenderers = null;
                exitRingGo = null;
                exitRingRenderer = null;
                exitRiftGoA = null;
                exitRiftRendererA = null;
                exitRiftGoB = null;
                exitRiftRendererB = null;
                ViewRuntimeUtils.DestroySafe(ref audioHost);
                audioSource = null;
            }
            else
            {
                HideVisuals();
            }
        }

        static void EnsureSharedAssets()
        {
            if (sharedQuadMesh != null && sharedFootprintMat != null) return;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
            sharedQuadMesh = BuildUnitQuadMesh();
            sharedFootprintTex = BuildFootprintTexture();
            sharedHaloTex = BuildRadialGlowTexture(softPower: 2.2f);
            sharedRingTex = BuildRingTexture();
            sharedRiftTex = BuildRiftTexture();

            var shader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default");
            if (shader == null) return;
            sharedFootprintMat = MakeMat(shader, sharedFootprintTex);
            sharedHaloMat = MakeMat(shader, sharedHaloTex);
            sharedRingMat = MakeMat(shader, sharedRingTex);
            sharedRiftMat = MakeMat(shader, sharedRiftTex);
        }

        static Material MakeMat(Shader shader, Texture2D tex)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.mainTexture = tex;
            m.renderQueue = 3020;
            return m;
        }

        static Mesh BuildUnitQuadMesh()
        {
            var mesh = new Mesh { name = "TohnoVoidQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        // Procedural crisp shoe-sole silhouette (forefoot + narrowed arch + heel pad) facing +Y.
        static Texture2D BuildFootprintTexture()
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 = heel bottom, 1 = toe tip
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f; // -1..1

                    // Forefoot oval (v in 0.44..0.94), slightly curved inward for natural left/right asymmetry.
                    float toeShift = 0.08f * Mathf.Sin((v - 0.5f) * Mathf.PI);
                    float fx = (u - toeShift) / 0.56f;
                    float fy = (v - 0.70f) / 0.25f;
                    float foreDist = Mathf.Sqrt(fx * fx + fy * fy);

                    // Heel oval (v in 0.06..0.34).
                    float hx = (u + 0.04f) / 0.40f;
                    float hy = (v - 0.21f) / 0.14f;
                    float heelDist = Mathf.Sqrt(hx * hx + hy * hy);

                    float foreAlpha = 1f - SmoothEdge(0.76f, 1.02f, foreDist);
                    float heelAlpha = 1f - SmoothEdge(0.74f, 1.02f, heelDist);
                    // Clean arch gap separating sole & heel like a real shoe print.
                    float gapMask = SmoothEdge(0.025f, 0.065f, Mathf.Abs(v - 0.40f));
                    float body = Mathf.Clamp01(Mathf.Max(foreAlpha, heelAlpha) * Mathf.Lerp(0.08f, 1f, gapMask));

                    // Soft outer glow halo around sole so prints read clearly against pure black.
                    float outerGlow = Mathf.Max(
                        1f - SmoothEdge(0.92f, 1.38f, foreDist),
                        1f - SmoothEdge(0.90f, 1.38f, heelDist)) * 0.34f;
                    float intensity = Mathf.Clamp01(Mathf.Max(body, outerGlow));
                    px[y * w + x] = new Color(1f, 1f, 1f, intensity);
                }
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static Texture2D BuildRadialGlowTexture(float softPower)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Pow(r, softPower));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildRingTexture()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                float dy = (y + 0.5f) / s * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerRing = 1f - SmoothEdge(0.025f, 0.11f, Mathf.Abs(r - 0.82f));
                    float innerRing = (1f - SmoothEdge(0.015f, 0.055f, Mathf.Abs(r - 0.52f))) * 0.65f;
                    float coreGlow = Mathf.Pow(Mathf.Clamp01(1f - r / 0.85f), 2.2f) * 0.52f;
                    float edgeClip = 1f - SmoothEdge(0.92f, 0.99f, r);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((outerRing + innerRing + coreGlow) * edgeClip));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildRiftTexture()
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 bottom .. 1 top
                float vertFade = SmoothEdge(0.02f, 0.16f, v) * (1f - SmoothEdge(0.76f, 0.98f, v));
                float taper = 1f - Mathf.Clamp01(Mathf.Abs(v - 0.46f) * 1.85f);
                float widthProfile = Mathf.Lerp(0.08f, 0.42f, taper);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float core = 1f - SmoothEdge(0.0f, Math.Max(0.04f, widthProfile * 0.42f), u);
                    float aura = 1f - SmoothEdge(0.0f, Math.Max(0.16f, widthProfile * 1.95f), u);
                    float sideClip = 1f - SmoothEdge(0.84f, 0.98f, u);
                    float a = Mathf.Clamp01((core * 1.0f + aura * 0.52f) * vertFade * sideClip);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedFootprintTex);
            ViewRuntimeUtils.DestroySafe(ref sharedHaloTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRingTex);
            ViewRuntimeUtils.DestroySafe(ref sharedRiftTex);
            ViewRuntimeUtils.DestroySafe(ref sharedFootprintMat);
            ViewRuntimeUtils.DestroySafe(ref sharedHaloMat);
            ViewRuntimeUtils.DestroySafe(ref sharedRingMat);
            ViewRuntimeUtils.DestroySafe(ref sharedRiftMat);
        }
    }
}
