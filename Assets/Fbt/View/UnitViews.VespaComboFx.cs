using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int RendSpaceShardCount = 8;
        const int MaxPooledRendSpaceRigs = 2;

        struct RendQuadSlot
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }

        sealed class RendSpaceWorldFx
        {
            public GameObject Root;
            public Transform LaserQuad;
            public RendQuadSlot LaserPlane;
            public RendQuadSlot LaserHalo;
            public Transform[] Shards;
            public RendQuadSlot[] ShardVoids;
            public RendQuadSlot[] ShardRims;
            public Vector3[] ShardBasePos;
            public Quaternion[] ShardBaseRot;
            public Vector3[] ShardBaseScale;
            public bool ShowWorldLaser;
            public float Elapsed;
            public float Duration;
            public int ClockUnitId;
        }

        static Mesh rendLaserMesh, rendShardFillMesh, rendShardRimMesh, rendGlintMesh;
        static Material rendGoldMat, rendHotMat, rendVoidMat;
        readonly List<RendSpaceWorldFx> rendSpaceWorldFx = new List<RendSpaceWorldFx>(4);
        readonly List<RendSpaceWorldFx> rendSpaceWorldFxPool = new List<RendSpaceWorldFx>(MaxPooledRendSpaceRigs);

        internal struct SideComboCamera
        {
            public bool Active;
            public Vector3 Position;
            public Vector3 LookTarget;
            public float SmoothRate;
            public bool SnapOnEnter;
            public bool SnapOnExit;
            public bool SnapImmediate;
            public float FieldOfView;
            public float DutchRollDegrees;
            public float Fov { get => FieldOfView; set => FieldOfView = value; }
            public float Roll { get => DutchRollDegrees; set => DutchRollDegrees = value; }
            public float ExitRevealZoom;
            public float ExitRevealFov;
            public float NearClipPlane;
            public float FarClipPlane;
            public bool BlackBackdrop;
            /// <summary>Optional solid clear color when <see cref="BlackBackdrop"/> is true (alpha &gt; 0 overrides default pitch black).</summary>
            public Color BackdropColor;
            public bool HideHud;
            /// <summary>When non-empty alongside <see cref="BlackBackdrop"/>, keeps <see cref="MapWorld"/> visible and activates this map zone (e.g. <c>mansion</c>) with dark sky clear instead of hiding the map.</summary>
            public string BackdropZone;
            /// <summary>When true alongside <see cref="BackdropZone"/>, dims baked interior lights and hides daytime sun patches.</summary>
            public bool NocturnalBackdrop;
            /// <summary>When true, temporarily disables Fog of War so off-arena cinematic zones render cleanly.</summary>
            public bool SuppressFogOfWar;
        }

        internal SideComboCamera ActiveSideCamera;
        internal SideComboCamera SideCamera => ActiveSideCamera;
        internal SideComboCamera VespaSideCamera => ActiveSideCamera;
        bool sideCameraPending;
        SideComboCamera pendingSideCamera;

        internal void QueueSideComboCamera(in SideComboCamera cam)
        {
            sideCameraPending = true;
            pendingSideCamera = cam;
        }

        internal static float MeasureSideCameraNavClearance(MapNavGrid nav, System.Numerics.Vector2 origin, Vector3 dir3, float maxDist) =>
            MeasureNavClearance(nav, origin, dir3, maxDist);

        bool rendScreenPending;
        Vector2 rendScreenCenter;
        Vector2 rendScreenDir;
        float rendScreenIntensity, rendScreenShear, rendScreenGap, rendScreenVignette, rendScreenFlash, rendScreenPhase;

        void UpdateVespaComboGlint(Entry e, VespaLoadoutView vv, VespaCombo vc, bool casterVisible)
        {
            bool wantGlint = casterVisible && vc.Stage == VespaComboStage.FinisherWindup;
            if (!wantGlint)
            {
                HideComboGlint(vv);
                return;
            }
            if (!EnsureRendSpaceAssets()) return;

            if (vv.ComboGlintObj == null)
            {
                var go = new GameObject("VespaRendSpaceGlint");
                go.transform.SetParent(e.Transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = rendGlintMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = rendHotMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                vv.ComboGlintObj = go;
            }

            if (!vv.ComboGlintObj.activeSelf) vv.ComboGlintObj.SetActive(true);
            var cam = Camera.main;
            Vector3 glintPos = e.Transform.position + e.Transform.rotation * new Vector3(0.35f, 1.05f, 0.75f);
            vv.ComboGlintObj.transform.position = glintPos;
            if (cam != null)
                vv.ComboGlintObj.transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, vc.StageProgress * 45f);
            float pulse = Mathf.Sin(Mathf.Clamp01(vc.StageProgress) * Mathf.PI);
            float s = Mathf.Lerp(0.35f, 1.55f, pulse);
            vv.ComboGlintObj.transform.localScale = new Vector3(s, s, s);
        }

        void QueueRendSpaceScreenFx(VespaCombo vc, Simulation drawnWorld)
        {
            float p = vc.StageProgress;
            float intensity, shear, gap, vignette, flash, phase;

            if (vc.Stage == VespaComboStage.RendSpaceFreeze)
            {
                // 0.55s violent spatial cleave while victim is frozen in time!
                phase = p * 0.55f;
                if (p < 0.16f)
                {
                    // Instant blinding anime impact frame + sharp razor slice across the whole viewport.
                    float k = p / 0.16f;
                    intensity = Mathf.SmoothStep(0.85f, 1.0f, k);
                    shear = Mathf.Lerp(0.025f, 0.115f, k * k);
                    gap = Mathf.Lerp(0.004f, 0.026f, k * k);
                    vignette = Mathf.Lerp(0.75f, 0.96f, k);
                    flash = Mathf.Lerp(1.0f, 0.25f, k);
                }
                else
                {
                    // Brutal sustained split: opposing halves dislocated 13.8% apart across a wide pitch-black void chasm!
                    float k = (p - 0.16f) / 0.84f;
                    float openEase = 1f - Mathf.Pow(1f - Mathf.Clamp01(k * 2.2f), 3f);
                    intensity = 1.0f;
                    shear = Mathf.Lerp(0.115f, 0.138f, openEase) + Mathf.Sin(k * Mathf.PI * 6f) * 0.003f;
                    gap = Mathf.Lerp(0.026f, 0.033f, openEase);
                    vignette = 0.97f;
                    flash = 0.25f * Mathf.Pow(1f - Mathf.Clamp01(k * 3f), 2f);
                }
            }
            else
            {
                // 0.50s RendSpaceHold: violent snapback + detonation flash right as the victim's head flies off!
                phase = 0.55f + p * 0.50f;
                if (p < 0.24f)
                {
                    float k = p / 0.24f;
                    float slam = Mathf.Pow(1f - k, 2.0f);
                    intensity = Mathf.Lerp(1.0f, 0.82f, k);
                    shear = 0.138f * slam;
                    gap = 0.033f * slam;
                    vignette = Mathf.Lerp(0.97f, 0.78f, k);
                    flash = Mathf.Pow(1f - k, 1.6f) * 0.78f;
                }
                else
                {
                    float k = (p - 0.24f) / 0.76f;
                    float fade = Mathf.Pow(1f - k, 2.2f);
                    intensity = 0.82f * fade;
                    shear = 0.008f * fade * Mathf.Sin(k * Mathf.PI * 3f);
                    gap = 0.002f * fade;
                    vignette = 0.78f * fade;
                    flash = 0f;
                }
            }

            Vector2 center = new Vector2(0.5f, 0.52f);
            Vector2 cutDir = new Vector2(0.985f, -0.174f);
            var cam = Camera.main;
            if (cam != null)
            {
                var worldCenter = WorldScale.ToWorld(vc.LastRendSpacePos) + Vector3.up * 1.35f;
                var vp = cam.WorldToViewportPoint(worldCenter);
                if (vp.z > 0.1f)
                {
                    center = new Vector2(Mathf.Clamp(vp.x, 0.20f, 0.80f), Mathf.Clamp(vp.y, 0.22f, 0.78f));
                    var dir3 = new Vector3(vc.LastRendSpaceDir.X, 0f, vc.LastRendSpaceDir.Y);
                    if (dir3.sqrMagnitude > 1e-4f)
                    {
                        var vp2 = cam.WorldToViewportPoint(worldCenter + dir3.normalized * 2.5f);
                        var d = new Vector2((vp2.x - vp.x) * cam.aspect, vp2.y - vp.y);
                        if (d.sqrMagnitude > 1e-4f)
                        {
                            d.Normalize();
                            if (d.x < 0f) d = -d;
                            // Exact projected slash direction on screen; if nearly flat in side-view, add a subtle -6 deg Limbus slant.
                            if (Mathf.Abs(d.y) < 0.07f)
                            {
                                d = new Vector2(0.9945f, -0.1045f);
                            }
                            cutDir = d;
                        }
                    }
                }
            }

            rendScreenPending = true;
            rendScreenCenter = center;
            rendScreenDir = cutDir;
            rendScreenIntensity = intensity;
            rendScreenShear = shear;
            rendScreenGap = gap;
            rendScreenVignette = vignette;
            rendScreenFlash = flash;
            rendScreenPhase = phase;
        }

        void QueueVespaSideCamera(Entry vespaEntry, VespaLoadoutView vv, VespaCombo vc, Simulation drawnWorld)
        {
            var victimPos = WorldScale.ToWorld(vc.VictimAnchor);
            var vespaPos = vespaEntry?.Transform != null ? vespaEntry.Transform.position : victimPos;
            var lineDir = new Vector3(vc.ThrowDirection.X, 0f, vc.ThrowDirection.Y);
            if (lineDir.sqrMagnitude < 1e-4f) lineDir = Vector3.right;
            else lineDir.Normalize();

            var rightSide = new Vector3(-lineDir.z, 0f, lineDir.x);

            // Pick the cleanest unobstructed side once when the combo locks in so the camera never flips mid-combo.
            if (vv.ComboCamSide == 0)
            {
                var cam = Camera.main;
                Vector3 camVec = cam != null ? (cam.transform.position - victimPos) : new Vector3(0f, 0f, -1f);
                camVec.y = 0f;
                int preferred = Vector3.Dot(rightSide, camVec) >= 0f ? 1 : -1;

                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                {
                    float prefClear = MeasureNavClearance(drawnWorld.Nav, vc.VictimAnchor, rightSide * preferred, 950f);
                    float altClear = MeasureNavClearance(drawnWorld.Nav, vc.VictimAnchor, rightSide * -preferred, 950f);
                    vv.ComboCamSide = (altClear > prefClear + 220f && prefClear < 650f) ? -preferred : preferred;
                }
                else
                {
                    vv.ComboCamSide = preferred;
                }
            }

            Vector3 sideDir = rightSide * vv.ComboCamSide;
            float maxClearMeters = 10.5f;
            if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
            {
                float navClear = MeasureNavClearance(drawnWorld.Nav, vc.VictimAnchor, sideDir, 1050f) * WorldScale.MetersPerUnit;
                maxClearMeters = Mathf.Clamp(navClear - 0.6f, 4.6f, 10.5f);
            }

            ComputeVespaSideCameraFrame(
                vc.Stage, vc.StageProgress, vespaPos, victimPos, lineDir, sideDir, maxClearMeters,
                out var camPos, out var lookTarget, out float smoothRate);

            QueueSideComboCamera(camPos, lookTarget, smoothRate);
        }

        internal void QueueSideComboCamera(Vector3 camPos, Vector3 lookTarget, float smoothRate) =>
            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
            });

        internal static void ComputeVespaSideCameraFrame(
            VespaComboStage stage,
            float progress,
            Vector3 vespaPos,
            Vector3 victimPos,
            Vector3 lineDir,
            Vector3 sideDir,
            float maxClearMeters,
            out Vector3 camPos,
            out Vector3 lookTarget,
            out float smoothRate)
        {
            Vector3 flatSide = new Vector3(sideDir.x, 0f, sideDir.z);
            flatSide = flatSide.sqrMagnitude > 1e-4f ? flatSide.normalized : Vector3.back;
            Vector3 flatLine = new Vector3(lineDir.x, 0f, lineDir.z);
            flatLine = flatLine.sqrMagnitude > 1e-4f ? flatLine.normalized : Vector3.right;

            float sideDist, height, alongOffset, vespaWeight, lookHeight;
            switch (stage)
            {
                case VespaComboStage.Pursuit:
                case VespaComboStage.CatchPause:
                    // Wide dynamic side profile watching Vespa rocket in behind the victim and catch the harpoon.
                    vespaWeight = 0.36f;
                    sideDist = Mathf.Min(9.4f, maxClearMeters);
                    height = 2.25f;
                    alongOffset = 0.8f;
                    lookHeight = 1.25f;
                    smoothRate = 13f;
                    break;

                case VespaComboStage.SlashDash:
                case VespaComboStage.SlashPause:
                    // Clean low side-profile framing the full ~10m back-and-forth slash corridor through the victim.
                    vespaWeight = 0.22f;
                    sideDist = Mathf.Min(9.6f, maxClearMeters);
                    height = 2.05f;
                    alongOffset = 0f;
                    lookHeight = 1.20f;
                    smoothRate = 14f;
                    break;

                case VespaComboStage.FinisherWindup:
                {
                    // Iconic Limbus Company Frame 3: dramatic low close-up on crouched Vespa with Shin aura & star glint!
                    float zoom = Mathf.SmoothStep(0f, 1f, progress);
                    vespaWeight = Mathf.Lerp(0.76f, 0.88f, zoom);
                    sideDist = Mathf.Min(Mathf.Lerp(5.8f, 4.6f, zoom), maxClearMeters);
                    height = Mathf.Lerp(1.55f, 1.32f, zoom);
                    // Angle slightly toward the victim side so we see Vespa's glaring face, coat, and blade in 3/4 profile.
                    var toVictim = victimPos - vespaPos;
                    toVictim.y = 0f;
                    float frontSign = Vector3.Dot(toVictim, flatLine) >= 0f ? 1f : -1f;
                    alongOffset = frontSign * 1.45f;
                    lookHeight = 1.12f;
                    smoothRate = 11f;
                    break;
                }

                case VespaComboStage.FinisherDash:
                case VespaComboStage.RendSpaceFreeze:
                case VespaComboStage.RendSpaceHold:
                default:
                    // Iconic Limbus Company Frames 1 & 2: wide low side shot framing BOTH Vespa's slash pose and the victim!
                    vespaWeight = 0.44f;
                    sideDist = Mathf.Min(10.0f, maxClearMeters);
                    height = 1.85f;
                    alongOffset = 0f;
                    lookHeight = 1.22f;
                    smoothRate = stage == VespaComboStage.FinisherDash ? 20f : 12f;
                    break;
            }

            Vector3 anchor = Vector3.Lerp(victimPos, vespaPos, vespaWeight);
            Vector3 desiredXZ = anchor + flatSide * sideDist + flatLine * alongOffset;
            float camGround = WorldScale.GroundY(desiredXZ.x, desiredXZ.z);
            float baseY = Mathf.Max(anchor.y, camGround);
            camPos = new Vector3(desiredXZ.x, baseY + height, desiredXZ.z);
            lookTarget = new Vector3(anchor.x, anchor.y + lookHeight, anchor.z);
        }

        static float MeasureNavClearance(MapNavGrid nav, System.Numerics.Vector2 origin, Vector3 dir3, float maxDist)
        {
            var d = new System.Numerics.Vector2(dir3.x, dir3.z);
            float len = d.Length();
            if (len < 1e-4f) return maxDist;
            d /= len;
            if (!nav.TraceSegment(origin, origin + d * maxDist, out var safeEnd))
                return System.Numerics.Vector2.Distance(origin, safeEnd);
            return maxDist;
        }

        void CommitSideCamera()
        {
            if (sideCameraPending)
            {
                ActiveSideCamera = pendingSideCamera;
                sideCameraPending = false;
            }
            else
            {
                ActiveSideCamera.Active = false;
            }
        }

        void CommitRendSpaceScreenFx()
        {
            if (rendScreenPending)
            {
                HoverOutlineRenderFeature.SetRendSpace(
                    rendScreenCenter, rendScreenDir, rendScreenIntensity,
                    rendScreenShear, rendScreenGap, rendScreenVignette,
                    rendScreenFlash, rendScreenPhase);
                rendScreenPending = false;
            }
            else if (HoverOutlineRenderFeature.HasRendSpace)
            {
                HoverOutlineRenderFeature.ClearRendSpace();
            }

            CommitSumiEScreenFx();
        }

        static bool IsRendSpaceRigValid(RendSpaceWorldFx fx)
        {
            if (fx == null || fx.Root == null || fx.LaserQuad == null) return false;
            if (fx.LaserPlane.Transform == null || fx.LaserPlane.Filter == null || fx.LaserPlane.Renderer == null) return false;
            if (fx.LaserHalo.Transform == null || fx.LaserHalo.Filter == null || fx.LaserHalo.Renderer == null) return false;
            if (fx.Shards == null || fx.Shards.Length != RendSpaceShardCount) return false;
            for (int i = 0; i < RendSpaceShardCount; i++)
            {
                if (fx.Shards[i] == null) return false;
                if (fx.ShardVoids[i].Transform == null || fx.ShardVoids[i].Filter == null || fx.ShardVoids[i].Renderer == null) return false;
                if (fx.ShardRims[i].Transform == null || fx.ShardRims[i].Filter == null || fx.ShardRims[i].Renderer == null) return false;
            }
            return true;
        }

        RendSpaceWorldFx AcquireRendSpaceWorldFx()
        {
            while (rendSpaceWorldFxPool.Count > 0)
            {
                int last = rendSpaceWorldFxPool.Count - 1;
                var fx = rendSpaceWorldFxPool[last];
                rendSpaceWorldFxPool.RemoveAt(last);
                if (fx == null || fx.Root == null) continue;
                if (!IsRendSpaceRigValid(fx))
                {
                    Destroy(fx.Root);
                    continue;
                }
                return fx;
            }

            var root = new GameObject("VespaRendSpaceWorldFx");
            root.transform.SetParent(transform, false);

            // Single clean horizontal razor ribbon strictly along cutDir for spectators (participants see the full-screen shader cut).
            var laser = new GameObject("LaserCut").transform;
            laser.SetParent(root.transform, false);
            var laserPlane = AddRendQuad(laser, "PlaneH", rendLaserMesh, rendHotMat, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.26f, 13.5f, 1f));
            var laserHalo = AddRendQuad(laser, "HaloH", rendLaserMesh, rendGoldMat, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.75f, 14.5f, 1f));

            // 8 floating black geometric spatial rift shards edged in blazing yellow-gold (matching Frame 1!).
            var shards = new Transform[RendSpaceShardCount];
            var shardVoids = new RendQuadSlot[RendSpaceShardCount];
            var shardRims = new RendQuadSlot[RendSpaceShardCount];
            var basePos = new Vector3[RendSpaceShardCount];
            var baseRot = new Quaternion[RendSpaceShardCount];
            var baseScale = new Vector3[RendSpaceShardCount];

            for (int i = 0; i < RendSpaceShardCount; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float along = ((i / 2) - 1.5f) * 1.65f;
                float lateral = side * (0.65f + (i % 3) * 0.45f);
                float lift = ((i % 3) - 1) * 0.50f + 0.15f;

                var shard = new GameObject($"Shard_{i}").transform;
                shard.SetParent(root.transform, false);
                basePos[i] = new Vector3(lateral, lift, along);
                baseRot[i] = Quaternion.Euler(14f * side, 12f * (i - 3.5f), -18f * side);
                float len = 1.35f + (i % 3) * 0.58f;
                float wid = 0.26f + (i % 2) * 0.14f;
                baseScale[i] = new Vector3(wid, 1f, len);

                shard.localPosition = basePos[i];
                shard.localRotation = baseRot[i];
                shard.localScale = baseScale[i];

                shardVoids[i] = AddRendQuad(shard, "VoidFill", rendShardFillMesh, rendVoidMat, Quaternion.identity, Vector3.one);
                shardRims[i] = AddRendQuad(shard, "GoldRim", rendShardRimMesh, rendGoldMat, Quaternion.identity, new Vector3(1.06f, 1f, 1.04f));
                shards[i] = shard;
            }

            return new RendSpaceWorldFx
            {
                Root = root,
                LaserQuad = laser,
                LaserPlane = laserPlane,
                LaserHalo = laserHalo,
                Shards = shards,
                ShardVoids = shardVoids,
                ShardRims = shardRims,
                ShardBasePos = basePos,
                ShardBaseRot = baseRot,
                ShardBaseScale = baseScale,
            };
        }

        void ReleaseRendSpaceWorldFx(RendSpaceWorldFx fx)
        {
            if (fx == null || fx.Root == null) return;
            if (rendSpaceWorldFxPool.Count < MaxPooledRendSpaceRigs)
            {
                fx.Root.SetActive(false);
                rendSpaceWorldFxPool.Add(fx);
            }
            else
            {
                Destroy(fx.Root);
            }
        }

        static void ResetRendQuad(in RendQuadSlot slot, Mesh mesh, Material mat, Quaternion localRot, Vector3 localScale)
        {
            slot.Transform.localPosition = Vector3.zero;
            slot.Transform.localRotation = localRot;
            slot.Transform.localScale = localScale;
            slot.Filter.sharedMesh = mesh;
            slot.Renderer.sharedMaterial = mat;
            slot.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            slot.Renderer.receiveShadows = false;
            slot.Renderer.SetPropertyBlock(null);
            slot.Renderer.enabled = true;
            if (!slot.Transform.gameObject.activeSelf) slot.Transform.gameObject.SetActive(true);
        }

        void SpawnRendSpaceWorldFx(int clockUnitId, Vector3 center, Vector3 cutDir, float duration, bool showWorldLaser)
        {
            if (!EnsureRendSpaceAssets()) return;

            var fx = AcquireRendSpaceWorldFx();
            var cutRot = cutDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(cutDir.normalized, Vector3.up) : Quaternion.identity;
            fx.Root.transform.SetPositionAndRotation(center, cutRot);
            fx.Root.transform.localScale = Vector3.one;

            fx.ShowWorldLaser = showWorldLaser;
            fx.LaserQuad.localPosition = Vector3.zero;
            fx.LaserQuad.localRotation = Quaternion.identity;
            fx.LaserQuad.localScale = Vector3.one;
            ResetRendQuad(fx.LaserPlane, rendLaserMesh, rendHotMat, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.26f, 13.5f, 1f));
            ResetRendQuad(fx.LaserHalo, rendLaserMesh, rendGoldMat, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.75f, 14.5f, 1f));
            if (fx.LaserQuad.gameObject.activeSelf != showWorldLaser)
                fx.LaserQuad.gameObject.SetActive(showWorldLaser);

            for (int i = 0; i < RendSpaceShardCount; i++)
            {
                var shard = fx.Shards[i];
                shard.localPosition = fx.ShardBasePos[i];
                shard.localRotation = fx.ShardBaseRot[i];
                shard.localScale = fx.ShardBaseScale[i];
                if (!shard.gameObject.activeSelf) shard.gameObject.SetActive(true);
                ResetRendQuad(fx.ShardVoids[i], rendShardFillMesh, rendVoidMat, Quaternion.identity, Vector3.one);
                ResetRendQuad(fx.ShardRims[i], rendShardRimMesh, rendGoldMat, Quaternion.identity, new Vector3(1.06f, 1f, 1.04f));
            }

            fx.Elapsed = 0f;
            fx.Duration = duration;
            fx.ClockUnitId = clockUnitId;
            if (!fx.Root.activeSelf) fx.Root.SetActive(true);
            rendSpaceWorldFx.Add(fx);
        }

        static RendQuadSlot AddRendQuad(Transform parent, string name, Mesh mesh, Material mat, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return new RendQuadSlot { Transform = go.transform, Filter = mf, Renderer = mr };
        }

        void StepRendSpaceWorldFx(bool worldPaused)
        {
            if (rendSpaceWorldFx.Count == 0) return;
            for (int i = rendSpaceWorldFx.Count - 1; i >= 0; i--)
            {
                var fx = rendSpaceWorldFx[i];
                if (fx.Root == null)
                {
                    rendSpaceWorldFx.RemoveAt(i);
                    continue;
                }
                if (!worldPaused && frameDt > 0f)
                    fx.Elapsed += frameDt * ResolveUnitClock(fx.ClockUnitId);

                float p = fx.Duration > 1e-4f ? Mathf.Clamp01(fx.Elapsed / fx.Duration) : 1f;
                if (p >= 1f)
                {
                    ReleaseRendSpaceWorldFx(fx);
                    rendSpaceWorldFx.RemoveAt(i);
                    continue;
                }

                float open = p < 0.12f ? Mathf.SmoothStep(0f, 1f, p / 0.12f)
                    : (p < 0.78f ? 1f : Mathf.Pow(1f - (p - 0.78f) / 0.22f, 2f));
                float laserWidth = open * (p < 0.10f ? 1.55f : 1.0f);
                if (fx.ShowWorldLaser && fx.LaserQuad != null)
                    fx.LaserQuad.localScale = new Vector3(laserWidth, laserWidth, 1f);

                float drift = p < 0.78f ? Mathf.Clamp01((p - 0.12f) / 0.66f) * 0.45f : 0.45f * open;
                for (int s = 0; s < fx.Shards.Length; s++)
                {
                    var sh = fx.Shards[s];
                    if (sh == null) continue;
                    float side = (s % 2 == 0) ? 1f : -1f;
                    sh.localPosition = fx.ShardBasePos[s] + new Vector3(0f, 0f, side * drift);
                    sh.localScale = new Vector3(fx.ShardBaseScale[s].x * open, 1f, fx.ShardBaseScale[s].z * Mathf.Max(0.05f, open));
                }
            }
        }

        void ClearRendSpaceWorldFx()
        {
            for (int i = 0; i < rendSpaceWorldFx.Count; i++)
                ReleaseRendSpaceWorldFx(rendSpaceWorldFx[i]);
            rendSpaceWorldFx.Clear();
            for (int i = rendSpaceWorldFxPool.Count - 1; i >= 0; i--)
                if (rendSpaceWorldFxPool[i]?.Root == null) rendSpaceWorldFxPool.RemoveAt(i);
            rendScreenPending = false;
            sideCameraPending = false;
            ActiveSideCamera.Active = false;
            ClearSumiEScreenFx();
        }

        static bool EnsureRendSpaceAssets()
        {
            if (rendGoldMat != null && rendHotMat != null && rendVoidMat != null && rendLaserMesh != null)
                return true;

            var partShader = ResolveShinParticleShader();
            if (partShader == null) return false;

            if (rendGoldMat == null)
                rendGoldMat = CreateRendAdditiveMat(partShader, new Color(1.0f, 0.86f, 0.14f, 0.92f));
            if (rendHotMat == null)
                rendHotMat = CreateRendAdditiveMat(partShader, new Color(1.0f, 0.98f, 0.72f, 1.0f));
            if (rendVoidMat == null)
            {
                rendVoidMat = new Material(partShader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 3010 };
                rendVoidMat.SetTexture("_MainTex", Texture2D.whiteTexture);
                rendVoidMat.SetColor("_Tint", new Color(0.015f, 0.015f, 0.02f, 0.96f));
                rendVoidMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                rendVoidMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }

            if (rendLaserMesh == null) rendLaserMesh = BuildUnitQuadMesh();
            if (rendShardFillMesh == null) rendShardFillMesh = BuildShardFillMesh();
            if (rendShardRimMesh == null) rendShardRimMesh = BuildShardRimMesh();
            if (rendGlintMesh == null) rendGlintMesh = BuildStarGlintMesh();
            return true;
        }

        static Material CreateRendAdditiveMat(Shader shader, Color color)
        {
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 3020 };
            mat.SetTexture("_MainTex", Texture2D.whiteTexture);
            mat.SetColor("_Tint", color);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            return mat;
        }

        static Mesh BuildUnitQuadMesh()
        {
            var m = new Mesh { name = "RendSpaceQuad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildShardFillMesh()
        {
            var m = new Mesh { name = "RendSpaceShardFill", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, -0.5f),
                new Vector3(0.5f, 0f, -0.05f),
                new Vector3(0f, 0f, 0.5f),
                new Vector3(-0.5f, 0f, 0.05f),
            };
            m.uv = new[] { new Vector2(0.5f, 0f), new Vector2(1f, 0.45f), new Vector2(0.5f, 1f), new Vector2(0f, 0.55f) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildShardRimMesh()
        {
            var m = new Mesh { name = "RendSpaceShardRim", hideFlags = HideFlags.HideAndDontSave };
            const float inner = 0.82f;
            var outer = new[]
            {
                new Vector3(0f, 0.004f, -0.5f),
                new Vector3(0.5f, 0.004f, -0.05f),
                new Vector3(0f, 0.004f, 0.5f),
                new Vector3(-0.5f, 0.004f, 0.05f),
            };
            var verts = new Vector3[8];
            var uvs = new Vector2[8];
            var cols = new Color[8];
            for (int i = 0; i < 4; i++)
            {
                verts[i] = outer[i];
                verts[i + 4] = new Vector3(outer[i].x * inner, outer[i].y, outer[i].z * inner);
                uvs[i] = uvs[i + 4] = new Vector2(0.5f, 0.5f);
                cols[i] = cols[i + 4] = Color.white;
            }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = new[]
            {
                0, 1, 5, 0, 5, 4,
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 0, 4, 3, 4, 7,
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildStarGlintMesh()
        {
            var m = new Mesh { name = "RendSpaceStarGlint", hideFlags = HideFlags.HideAndDontSave };
            var verts = new[]
            {
                Vector3.zero,
                new Vector3(0f, 0.95f, 0f),
                new Vector3(0.11f, 0.11f, 0f),
                new Vector3(1.15f, 0f, 0f),
                new Vector3(0.11f, -0.11f, 0f),
                new Vector3(0f, -0.95f, 0f),
                new Vector3(-0.11f, -0.11f, 0f),
                new Vector3(-1.15f, 0f, 0f),
                new Vector3(-0.11f, 0.11f, 0f),
            };
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            for (int i = 0; i < verts.Length; i++) { uvs[i] = new Vector2(0.5f, 0.5f); cols[i] = Color.white; }
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = new[]
            {
                0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5,
                0, 5, 6, 0, 6, 7, 0, 7, 8, 0, 8, 1,
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void DisposeSharedRendSpaceAssets()
        {
            if (rendLaserMesh != null) { Destroy(rendLaserMesh); rendLaserMesh = null; }
            if (rendShardFillMesh != null) { Destroy(rendShardFillMesh); rendShardFillMesh = null; }
            if (rendShardRimMesh != null) { Destroy(rendShardRimMesh); rendShardRimMesh = null; }
            if (rendGlintMesh != null) { Destroy(rendGlintMesh); rendGlintMesh = null; }
            if (rendGoldMat != null) { Destroy(rendGoldMat); rendGoldMat = null; }
            if (rendHotMat != null) { Destroy(rendHotMat); rendHotMat = null; }
            if (rendVoidMat != null) { Destroy(rendVoidMat); rendVoidMat = null; }
        }
    }
}
