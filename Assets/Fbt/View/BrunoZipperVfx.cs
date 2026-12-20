using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Reusable 3D + shader VFX controller for Bruno Bucciarati / Sticky Fingers zippers:
    /// ground portals, building/wall/object zippers, circular hatch portals, teleport pairs,
    /// live dash polyline tracks, and slider-throat sparks.
    /// </summary>
    public sealed partial class BrunoZipperVfx : IDisposable
    {
        public readonly struct ZipperHandle
        {
            internal readonly int Id;
            internal ZipperHandle(int id) => Id = id;
            public bool IsValid => Id > 0;
        }

        enum ZipperShape : byte
        {
            Linear,
            Circular,
            DashTrack,
        }

        const int CircularSegs = 48;
        const int MaxPooledZippers = 16;

        sealed class ZipperInstance
        {
            public int Id;
            public ZipperShape Shape;
            public GameObject Root;
            public Mesh VoidMesh, TapeMesh, TeethMesh;
            public MeshRenderer VoidRenderer, TapeRenderer, TeethRenderer, SliderRenderer, TailSliderRenderer;
            public MeshRenderer BottomStopRenderer, TopStopRenderer;
            public Transform SliderTr, TailSliderTr, BottomStopTr, TopStopTr;
            public MaterialPropertyBlock VoidBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock TapeBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock MetalBlock = new MaterialPropertyBlock();

            // Static linear/surface or circular params
            public Vector3 Center, Normal, Forward;
            public float Length, MaxHalfWidth, CurveBend, Radius, ToothScale, TapeWidth;
            public bool SampleGround, OpenBothEnds, IgnoreFow;

            // Cached static ground conformance heights for circular portals (sampled once per portal)
            public bool CircularGroundCacheValid;
            public float CircularCenterY;
            public float BuiltCircularRimVis = -1f;
            public readonly float[] CircularRingInY = new float[CircularSegs];
            public readonly float[] CircularRingOutY = new float[CircularSegs];

            // Cached lateral ground conformance profile for linear / dash spines (sampled once per spine sample)
            public float SpineInnerProbeW = 0.20f;
            public float SpineOuterProbeW = 0.50f;
            public float TailExtY0, TailExtY1, HeadExtY0, HeadExtY1;
            public Bounds SpineWorldBounds;

            // Live dash track polyline points
            public readonly List<Vector3> DashPoints = new List<Vector3>(32);
            public bool DashFinished;

            // Timing & animation state (stepped on unit clock dt, never Time.time!)
            public float OpenDur, HoldDur, CloseDur;
            public float Elapsed, Phase, SparkAccum;
            public float OpenFrontU, CloseTailU, Alpha = 1f;
            public float AlphaMultiplier = 1f;
            public float WidthScale = 1f;
            public float CloseStartU = 0.94f;
            public float PrevOpenFrontU, PrevCloseTailU;
            public float BuiltOpenFrontU = float.NaN;
            public float BuiltCloseTailU = float.NaN;
            public float BuiltWidthScale = float.NaN;
            public bool TeethTopologyValid;
            public int BuiltVoidVertCount;
            public int BuiltTapeVertCount;
            public bool ManualProgress;
            public bool GeometryDirty = true;

            public Vector3 SliderWorldPos;
            public Quaternion SliderWorldRot = Quaternion.identity;

            public readonly List<SpineSample> Spine = new List<SpineSample>(64);
            public readonly List<Vector3> TeethPos = new List<Vector3>(2048);
            public readonly List<Vector3> TeethNrm = new List<Vector3>(2048);
            public readonly List<float> ToothCachedCurHw = new List<float>(440);
            public readonly List<float> ToothCachedPrevHw = new List<float>(440);
            public readonly List<float> ToothCachedNextHw = new List<float>(440);
            public readonly List<Vector3> ScratchPos = new List<Vector3>(2048);
            public readonly List<Vector3> ScratchNrm = new List<Vector3>(2048);
            public readonly List<Vector4> ScratchTan = new List<Vector4>(512);
            public readonly List<Vector2> ScratchUv0 = new List<Vector2>(2048);
            public readonly List<Vector2> ScratchUv1 = new List<Vector2>(512);
            public readonly List<Color> ScratchCol = new List<Color>(2048);
            public readonly List<int> ScratchTri = new List<int>(4096);
        }

        sealed class ZipSpark
        {
            public GameObject Obj;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Vector3 Pos, Vel;
            public float Size, Roll, Elapsed, Duration, GoldMix;
            public bool Active;
        }

        static readonly int IdSliderU = Shader.PropertyToID("_SliderU");
        static readonly int IdFlashIntensity = Shader.PropertyToID("_FlashIntensity");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdSparkGoldColor = Shader.PropertyToID("_SparkGoldColor");
        static readonly int IdIgnoreFow = Shader.PropertyToID("_IgnoreFow");
        static readonly int IdFowOffset = Shader.PropertyToID("_FowOffset");

        static readonly Color SparkGoldHdr = new Color(3.6f, 2.45f, 0.55f, 1f);
        static readonly Color SparkCobaltHdr = new Color(0.45f, 1.45f, 3.40f, 1f);

        static Material sharedVoidMat;
        static Material sharedTapeMat;
        static Material sharedSparkMat;
        static Material sharedMetalMat;
        static bool reloadHooked;

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedVoidMat);
            ViewRuntimeUtils.DestroySafe(ref sharedTapeMat);
            ViewRuntimeUtils.DestroySafe(ref sharedSparkMat);
            ViewRuntimeUtils.DestroySafe(ref sharedMetalMat);
            DisposeSharedGeometryAssets();
        }

        readonly Transform parentRoot;
        readonly List<ZipperInstance> zippers = new List<ZipperInstance>(12);
        readonly Stack<ZipperInstance> zipperPool = new Stack<ZipperInstance>(MaxPooledZippers);
        readonly List<ZipSpark> sparks = new List<ZipSpark>(48);
        readonly float[] linearRawY = new float[85];
        readonly float[] linearSmoothY = new float[85];
        readonly float[] linearTmpY = new float[85];
        int nextId = 1;
        uint rngState = 0x571C4F1Du;

        public BrunoZipperVfx(Transform parent = null)
        {
            parentRoot = parent;
        }

        public int ActiveCount => zippers.Count;

        static Shader ResolveShader(string refMatResource, string shaderName) =>
            ViewRuntimeUtils.ResolveShader(refMatResource, shaderName, fallbackShaderName: null);

        internal static Material SharedVoidMat => sharedVoidMat;
        internal static Material SharedTapeMat => sharedTapeMat;
        internal static Material SharedSparkMat => sharedSparkMat;
        internal static Material SharedMetalMat => sharedMetalMat;

        internal static bool EnsureSharedAssets()
        {
            HookReload();
            EnsureGeometryTemplates();
            if (sharedVoidMat != null && sharedTapeMat != null && sharedSparkMat != null && sharedMetalMat != null)
                return true;

            var voidSh = ResolveShader("Vfx/BrunoZipperVoidRef", "Fbt/BrunoZipperVoid");
            var metalSh = ResolveShader("Vfx/BrunoZipperMetalRef", "Fbt/BrunoZipperMetal");
            if (voidSh == null || metalSh == null) return false;

            if (sharedVoidMat == null)
            {
                sharedVoidMat = new Material(voidSh) { name = "BrunoZipperVoidMat", hideFlags = HideFlags.DontSave };
                sharedVoidMat.SetFloat("_Mode", 0f);
                sharedVoidMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                sharedVoidMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                sharedVoidMat.SetFloat("_ZOffset", -4f);
                sharedVoidMat.renderQueue = 3015;
            }
            if (sharedTapeMat == null)
            {
                sharedTapeMat = new Material(voidSh) { name = "BrunoZipperTapeMat", hideFlags = HideFlags.DontSave };
                sharedTapeMat.SetFloat("_Mode", 1f);
                sharedTapeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                sharedTapeMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                sharedTapeMat.SetFloat("_ZOffset", -5f);
                sharedTapeMat.renderQueue = 3017;
            }
            if (sharedSparkMat == null)
            {
                sharedSparkMat = new Material(voidSh) { name = "BrunoZipperSparkMat", hideFlags = HideFlags.DontSave };
                sharedSparkMat.SetFloat("_Mode", 2f);
                sharedSparkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                sharedSparkMat.SetFloat("_DstBlend", (float)BlendMode.One);
                sharedSparkMat.SetFloat("_ZOffset", -3f);
                sharedSparkMat.renderQueue = 3032;
            }
            if (sharedMetalMat == null)
            {
                sharedMetalMat = new Material(metalSh) { name = "BrunoZipperMetalMat", hideFlags = HideFlags.DontSave };
                sharedMetalMat.renderQueue = 3022;
            }
            VfxPlayer.EnqueueMaterialWarmup(sharedVoidMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedTapeMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedSparkMat);
            VfxPlayer.EnqueueMaterialWarmup(sharedMetalMat);
            return true;
        }

        /// <summary>Spawns a terrain-conforming zipper across Fuyuki ground (portals, ambush, emerge, traps).</summary>
        public ZipperHandle SpawnGroundZipper(
            Vector3 center, Vector3 forward,
            float length = 2.6f, float maxHalfWidth = 0.52f,
            float openDur = 0.28f, float holdDur = 1.10f, float closeDur = 0.28f,
            float toothScale = 1.0f, float curveBend = 0f, bool sampleGround = true)
        {
            Vector3 fwd = new Vector3(forward.x, 0f, forward.z);
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
            fwd.Normalize();
            return SpawnSurfaceZipper(center, Vector3.up, fwd, length, maxHalfWidth, curveBend,
                openDur, holdDur, closeDur, toothScale, sampleGround);
        }

        /// <summary>Spawns a zipper on any 3D surface (building wall, concrete pillar, prop, or vertical air tear).</summary>
        public ZipperHandle SpawnSurfaceZipper(
            Vector3 center, Vector3 surfaceNormal, Vector3 seamDirection,
            float length = 2.4f, float maxHalfWidth = 0.48f, float curveBend = 0f,
            float openDur = 0.28f, float holdDur = 1.10f, float closeDur = 0.28f,
            float toothScale = 1.0f, bool sampleGround = false)
        {
            if (!EnsureSharedAssets()) return default;
            var z = AcquireInstance(ZipperShape.Linear);
            z.Center = center;
            z.Normal = surfaceNormal.sqrMagnitude > 1e-5f ? surfaceNormal.normalized : Vector3.up;
            Vector3 proj = Vector3.ProjectOnPlane(seamDirection, z.Normal);
            if (proj.sqrMagnitude < 1e-5f) proj = Vector3.ProjectOnPlane(Vector3.forward, z.Normal);
            if (proj.sqrMagnitude < 1e-5f) proj = Vector3.right;
            z.Forward = proj.normalized;
            z.Length = Mathf.Max(0.4f, length);
            z.MaxHalfWidth = Mathf.Max(0.10f, maxHalfWidth);
            z.CurveBend = curveBend;
            z.ToothScale = Mathf.Clamp(toothScale, 0.45f, 2.2f);
            z.TapeWidth = 0.115f;
            z.SampleGround = sampleGround;
            z.OpenDur = Mathf.Max(0.04f, openDur);
            z.HoldDur = Mathf.Max(0f, holdDur);
            z.CloseDur = Mathf.Max(0.04f, closeDur);
            z.OpenFrontU = 0.02f;
            z.CloseTailU = 0f;
            z.SliderTr.localScale = Vector3.one * z.ToothScale;
            z.TailSliderTr.gameObject.SetActive(false);

            BuildLinearSpine(z);
            UpdateZipperVisuals(z, 0f);
            zippers.Add(z);
            return new ZipperHandle(z.Id);
        }

        /// <summary>Spawns a circular/oval floor or wall zipper hatch whose golden pull orbits 360 degrees.</summary>
        public ZipperHandle SpawnCircularZipper(
            Vector3 center, Vector3 surfaceNormal, Vector3 forward,
            float radius = 0.85f,
            float openDur = 0.34f, float holdDur = 1.25f, float closeDur = 0.32f,
            float toothScale = 1.0f, bool sampleGround = true)
        {
            if (!EnsureSharedAssets()) return default;
            var z = AcquireInstance(ZipperShape.Circular);
            z.Center = center;
            z.Normal = surfaceNormal.sqrMagnitude > 1e-5f ? surfaceNormal.normalized : Vector3.up;
            z.Forward = forward.sqrMagnitude > 1e-5f ? forward.normalized : Vector3.forward;
            z.Radius = Mathf.Max(0.28f, radius);
            z.ToothScale = Mathf.Clamp(toothScale, 0.45f, 2.2f);
            z.TapeWidth = 0.115f;
            z.SampleGround = sampleGround;
            z.OpenDur = Mathf.Max(0.05f, openDur);
            z.HoldDur = Mathf.Max(0f, holdDur);
            z.CloseDur = Mathf.Max(0.05f, closeDur);
            z.OpenFrontU = 0.02f;
            z.SliderTr.localScale = Vector3.one * z.ToothScale;
            z.TailSliderTr.gameObject.SetActive(false);

            UpdateZipperVisuals(z, 0f);
            zippers.Add(z);
            return new ZipperHandle(z.Id);
        }

        /// <summary>Spawns a synchronized Entry + Exit teleport zipper pair (entry closes as exit rips open).</summary>
        public (ZipperHandle entry, ZipperHandle exit) SpawnTeleportPair(
            Vector3 entryPos, Vector3 entryFwd,
            Vector3 exitPos, Vector3 exitFwd,
            float length = 2.4f, float maxHalfWidth = 0.56f, float toothScale = 1.0f, bool sampleGround = true)
        {
            var entry = SpawnGroundZipper(entryPos, entryFwd, length, maxHalfWidth,
                openDur: 0.16f, holdDur: 0.32f, closeDur: 0.24f, toothScale: toothScale, sampleGround: sampleGround);
            var exit = SpawnGroundZipper(exitPos, exitFwd, length, maxHalfWidth,
                openDur: 0.20f, holdDur: 0.52f, closeDur: 0.28f, toothScale: toothScale, sampleGround: sampleGround);
            return (entry, exit);
        }

        /// <summary>Starts a continuous live zipper track that rips open along a dash trajectory.</summary>
        public ZipperHandle BeginDashTrack(
            Vector3 startPos, Vector3 initialDir,
            float maxHalfWidth = 0.44f, float toothScale = 0.95f, bool sampleGround = true)
        {
            if (!EnsureSharedAssets()) return default;
            var z = AcquireInstance(ZipperShape.DashTrack);
            z.Normal = Vector3.up;
            Vector3 fwd = new Vector3(initialDir.x, 0f, initialDir.z);
            z.Forward = fwd.sqrMagnitude > 1e-5f ? fwd.normalized : Vector3.forward;
            z.MaxHalfWidth = Mathf.Max(0.12f, maxHalfWidth);
            z.ToothScale = Mathf.Clamp(toothScale, 0.45f, 2.0f);
            z.TapeWidth = 0.11f;
            z.SampleGround = sampleGround;
            z.OpenBothEnds = true;
            z.OpenDur = 0.01f;
            z.HoldDur = 0.35f;
            z.CloseDur = 0.42f;
            z.OpenFrontU = 0.96f;
            z.CloseTailU = 0f;
            z.SliderTr.localScale = Vector3.one * z.ToothScale;
            z.TailSliderTr.localScale = Vector3.one * (z.ToothScale * 0.92f);
            z.TailSliderTr.gameObject.SetActive(false);

            z.DashPoints.Add(startPos);
            z.DashPoints.Add(startPos + z.Forward * 0.25f);
            BuildDashSpine(z);
            UpdateZipperVisuals(z, 0f);
            zippers.Add(z);
            return new ZipperHandle(z.Id);
        }

        /// <summary>Extends an active dash track to a new world point (smoothly appends segments).</summary>
        public void AppendDashPoint(ZipperHandle handle, Vector3 worldPos)
        {
            var z = Find(handle);
            if (z == null || z.Shape != ZipperShape.DashTrack) return;
            int cnt = z.DashPoints.Count;
            if (cnt >= 2 && (worldPos - z.DashPoints[cnt - 1]).sqrMagnitude < 0.04f) return;
            if (cnt == 2 && (z.DashPoints[1] - z.DashPoints[0]).sqrMagnitude < 0.08f)
            {
                z.DashPoints[1] = worldPos;
                BuildDashSpine(z);
            }
            else
            {
                Vector3 prevPt = z.DashPoints[cnt - 1];
                z.DashPoints.Add(worldPos);
                AppendDashSpineSegment(z, prevPt, worldPos);
            }
            z.GeometryDirty = true;
        }

        /// <summary>Marks a dash track finished so it holds briefly and smoothly zips closed from tail to head.</summary>
        public void FinishDashTrack(ZipperHandle handle, float holdDur = 0.22f, float closeDur = 0.42f)
        {
            var z = Find(handle);
            if (z == null || z.Shape != ZipperShape.DashTrack) return;
            z.DashFinished = true;
            z.Elapsed = 0f;
            z.HoldDur = Mathf.Max(0f, holdDur);
            z.CloseDur = Mathf.Max(0.06f, closeDur);
        }

        /// <summary>Manually overrides zipper open/close state (useful for animation-synced portals & showcase shots).</summary>
        public void SetProgress(ZipperHandle handle, float openFrontU, float closeTailU = 0f, float alpha = 1f)
        {
            var z = Find(handle);
            if (z == null) return;
            z.ManualProgress = true;
            z.OpenFrontU = Mathf.Clamp01(openFrontU);
            z.CloseTailU = Mathf.Clamp(closeTailU, 0f, z.OpenFrontU);
            z.Alpha = Mathf.Clamp01(alpha);
            if (IsGeometryChanged(z))
                z.GeometryDirty = true;
            UpdateZipperVisuals(z, 0f);
        }

        static bool IsGeometryChanged(ZipperInstance z)
        {
            if (float.IsNaN(z.BuiltOpenFrontU)) return true;
            return Mathf.Abs(z.OpenFrontU - z.BuiltOpenFrontU) > 0.0004f
                || Mathf.Abs(z.CloseTailU - z.BuiltCloseTailU) > 0.0004f
                || Mathf.Abs(z.WidthScale - z.BuiltWidthScale) > 0.001f;
        }

        public bool TryGetSliderPose(ZipperHandle handle, out Vector3 worldPos, out Quaternion worldRot)
        {
            var z = Find(handle);
            if (z == null)
            {
                worldPos = default;
                worldRot = Quaternion.identity;
                return false;
            }
            worldPos = z.SliderWorldPos;
            worldRot = z.SliderWorldRot;
            return true;
        }

        public bool IsAlive(ZipperHandle handle) => Find(handle) != null;

        public void SetVisible(ZipperHandle handle, bool visible)
        {
            var z = Find(handle);
            if (z?.Root != null && z.Root.activeSelf != visible)
            {
                z.Root.SetActive(visible);
                if (visible && z.GeometryDirty)
                    UpdateZipperVisuals(z, 0f);
            }
        }

        public void SetIgnoreFow(ZipperHandle handle, bool ignoreFow)
        {
            var z = Find(handle);
            if (z != null) z.IgnoreFow = ignoreFow;
        }

        public void SetAlphaMultiplier(ZipperHandle handle, float multiplier)
        {
            var z = Find(handle);
            if (z != null) z.AlphaMultiplier = Mathf.Clamp01(multiplier);
        }

        public void SetWidthScale(ZipperHandle handle, float widthScale)
        {
            var z = Find(handle);
            if (z == null) return;
            float clamped = Mathf.Clamp(widthScale, 0.18f, 1.8f);
            if (Mathf.Abs(z.WidthScale - clamped) > 0.01f)
            {
                z.WidthScale = clamped;
                z.GeometryDirty = true;
            }
        }

        /// <summary>Seamlessly hands a manually-opened zipper over to its fully open hold state without replaying the open animation.</summary>
        public void SetOpenHold(ZipperHandle handle)
        {
            var z = Find(handle);
            if (z == null) return;
            z.ManualProgress = false;
            z.OpenFrontU = 0.94f;
            z.CloseTailU = 0f;
            z.Alpha = 1f;
            z.WidthScale = 1f;
            z.Elapsed = z.OpenDur;
            if (IsGeometryChanged(z))
                z.GeometryDirty = true;
            UpdateZipperVisuals(z, 0f);
        }

        public void BeginClose(ZipperHandle handle, float closeDur = 0.26f)
        {
            var z = Find(handle);
            if (z == null) return;
            z.ManualProgress = false;
            z.CloseStartU = z.OpenFrontU;
            z.CloseDur = Mathf.Max(0.06f, closeDur);
            float tHoldEnd = z.OpenDur + z.HoldDur;
            if (z.Elapsed < tHoldEnd)
            {
                z.HoldDur = Mathf.Max(0f, z.Elapsed - z.OpenDur);
                z.Elapsed = z.OpenDur + z.HoldDur;
            }
        }

        public void Destroy(ZipperHandle handle)
        {
            if (!handle.IsValid) return;
            for (int i = 0; i < zippers.Count; i++)
            {
                if (zippers[i].Id == handle.Id)
                {
                    RecycleInstance(zippers[i]);
                    zippers.RemoveAt(i);
                    return;
                }
            }
        }

        public void Step(float dt, Camera cameraForBillboards = null)
        {
            if (dt < 0f) dt = 0f;

            for (int i = zippers.Count - 1; i >= 0; i--)
            {
                var z = zippers[i];
                z.Phase += dt;

                if (!z.ManualProgress)
                {
                    if (z.Shape == ZipperShape.DashTrack)
                    {
                        if (z.DashFinished)
                        {
                            z.Elapsed += dt;
                            if (z.Elapsed > z.HoldDur)
                            {
                                float ct = Mathf.Clamp01((z.Elapsed - z.HoldDur) / z.CloseDur);
                                float eased = ct * ct * (3f - 2f * ct);
                                z.CloseTailU = eased * 0.96f;
                                z.Alpha = ct > 0.82f ? Mathf.Clamp01(1f - (ct - 0.82f) / 0.18f) : 1f;
                                if (IsGeometryChanged(z)) z.GeometryDirty = true;
                                if (ct >= 1f)
                                {
                                    RecycleInstance(z);
                                    zippers.RemoveAt(i);
                                    continue;
                                }
                            }
                        }
                    }
                    else
                    {
                        z.Elapsed += dt;
                        float tOpenEnd = z.OpenDur;
                        float tHoldEnd = tOpenEnd + z.HoldDur;
                        float tCloseEnd = tHoldEnd + z.CloseDur;

                        if (z.Elapsed <= tOpenEnd)
                        {
                            float p = Mathf.Clamp01(z.Elapsed / z.OpenDur);
                            // Brief closed snap-on (first 8% of open) -> decisive JoJo rip open!
                            float ripT = Mathf.Clamp01((p - 0.08f) / 0.92f);
                            z.OpenFrontU = 0.08f + 0.86f * (1f - (1f - ripT) * (1f - ripT));
                            z.Alpha = Mathf.Clamp01(p * 18f + 0.35f);
                            if (IsGeometryChanged(z)) z.GeometryDirty = true;
                        }
                        else if (z.Elapsed <= tHoldEnd)
                        {
                            if (z.OpenFrontU < 0.935f) { z.OpenFrontU = 0.94f; if (IsGeometryChanged(z)) z.GeometryDirty = true; }
                            z.Alpha = 1f;
                        }
                        else if (z.Elapsed <= tCloseEnd)
                        {
                            float p = Mathf.Clamp01((z.Elapsed - tHoldEnd) / z.CloseDur);
                            // Finish physically closing by p=0.84 so solid closed seam reads cleanly before fade-out;
                            // if already closed, stay sealed and fade out cleanly without popping open.
                            float totalArc = z.Spine.Count >= 2 ? Mathf.Max(0.25f, z.Spine[z.Spine.Count - 1].ArcM) : Mathf.Max(0.25f, z.Length);
                            float closeEndU = Mathf.Min(0.08f, 0.19f / totalArc);
                            if (z.CloseStartU > closeEndU + 0.01f)
                            {
                                float closeT = Mathf.Clamp01(p / 0.84f);
                                float eased = closeT * closeT * (3f - 2f * closeT);
                                z.OpenFrontU = Mathf.Lerp(z.CloseStartU, closeEndU, eased);
                                z.Alpha = p > 0.91f ? Mathf.Clamp01(1f - (p - 0.91f) / 0.09f) : 1f;
                            }
                            else
                            {
                                z.OpenFrontU = z.CloseStartU;
                                z.Alpha = Mathf.Clamp01(1f - p);
                            }
                            if (IsGeometryChanged(z)) z.GeometryDirty = true;
                        }
                        else
                        {
                            RecycleInstance(z);
                            zippers.RemoveAt(i);
                            continue;
                        }
                    }
                }

                UpdateZipperVisuals(z, dt);
            }

            StepSparks(dt, cameraForBillboards);
        }

        public void SpawnBurstSparks(Vector3 worldPos, Vector3 normal, Vector3 tangent, int count, float scale = 1f)
        {
            if (!EnsureSharedAssets()) return;
            for (int i = 0; i < count; i++)
            {
                var sp = AcquireSpark();
                Vector3 right = Vector3.Cross(normal, tangent).normalized;
                float a = (NextRand01() - 0.5f) * 2.2f;
                float up = 0.55f + NextRand01() * 1.45f;
                float back = -0.35f - NextRand01() * 1.1f;
                sp.Pos = worldPos + normal * (0.04f * scale) + right * ((NextRand01() - 0.5f) * 0.14f * scale);
                sp.Vel = (right * a + normal * up + tangent * back) * (1.5f + NextRand01() * 1.8f) * scale;
                sp.Size = (0.14f + NextRand01() * 0.20f) * scale;
                sp.Roll = NextRand01() * 360f;
                sp.Elapsed = 0f;
                sp.Duration = 0.18f + NextRand01() * 0.18f;
                sp.GoldMix = NextRand01() > 0.30f ? 1f : 0f;
                sp.Active = true;
                sp.Obj.SetActive(true);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < zippers.Count; i++) RecycleInstance(zippers[i]);
            zippers.Clear();
            for (int i = 0; i < sparks.Count; i++)
            {
                var sp = sparks[i];
                sp.Active = false;
                if (sp.Obj != null && sp.Obj.activeSelf) sp.Obj.SetActive(false);
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < zippers.Count; i++) DestroyInstance(zippers[i]);
            zippers.Clear();
            while (zipperPool.Count > 0) DestroyInstance(zipperPool.Pop());
            for (int i = 0; i < sparks.Count; i++)
            {
                if (sparks[i].Obj != null) UnityEngine.Object.DestroyImmediate(sparks[i].Obj);
            }
            sparks.Clear();
        }

        ZipperInstance Find(ZipperHandle h)
        {
            if (!h.IsValid) return null;
            for (int i = 0; i < zippers.Count; i++)
                if (zippers[i].Id == h.Id) return zippers[i];
            return null;
        }

        ZipperInstance AcquireInstance(ZipperShape shape)
        {
            while (zipperPool.Count > 0)
            {
                var pooled = zipperPool.Pop();
                if (pooled.Root == null || pooled.VoidMesh == null || pooled.TapeMesh == null || pooled.TeethMesh == null)
                {
                    DestroyInstance(pooled);
                    continue;
                }
                ResetInstance(pooled, shape);
                if (!pooled.Root.activeSelf) pooled.Root.SetActive(true);
                return pooled;
            }
            return CreateInstance(shape);
        }

        void ResetInstance(ZipperInstance z, ZipperShape shape)
        {
            z.Id = nextId++;
            z.Shape = shape;
            z.Center = Vector3.zero;
            z.Normal = Vector3.up;
            z.Forward = Vector3.forward;
            z.Length = 0f;
            z.MaxHalfWidth = 0f;
            z.CurveBend = 0f;
            z.Radius = 0f;
            z.ToothScale = 1f;
            z.TapeWidth = 0.115f;
            z.SampleGround = false;
            z.OpenBothEnds = false;
            z.IgnoreFow = false;
            z.CircularGroundCacheValid = false;
            z.CircularCenterY = 0f;
            z.BuiltCircularRimVis = -1f;
            z.SpineInnerProbeW = 0.20f;
            z.SpineOuterProbeW = 0.50f;
            z.TailExtY0 = z.TailExtY1 = z.HeadExtY0 = z.HeadExtY1 = 0f;
            z.SpineWorldBounds = default;
            z.DashPoints.Clear();
            z.DashFinished = false;
            z.OpenDur = 0f;
            z.HoldDur = 0f;
            z.CloseDur = 0f;
            z.Elapsed = 0f;
            z.Phase = 0f;
            z.SparkAccum = 0f;
            z.OpenFrontU = 0f;
            z.CloseTailU = 0f;
            z.Alpha = 1f;
            z.AlphaMultiplier = 1f;
            z.WidthScale = 1f;
            z.CloseStartU = 0.94f;
            z.PrevOpenFrontU = 0f;
            z.PrevCloseTailU = 0f;
            z.BuiltOpenFrontU = float.NaN;
            z.BuiltCloseTailU = float.NaN;
            z.BuiltWidthScale = float.NaN;
            z.TeethTopologyValid = false;
            z.BuiltVoidVertCount = 0;
            z.BuiltTapeVertCount = 0;
            z.ManualProgress = false;
            z.GeometryDirty = true;
            z.SliderWorldPos = Vector3.zero;
            z.SliderWorldRot = Quaternion.identity;
            z.Spine.Clear();
            z.TeethPos.Clear();
            z.TeethNrm.Clear();
            z.ToothCachedCurHw.Clear();
            z.ToothCachedPrevHw.Clear();
            z.ToothCachedNextHw.Clear();
            if (!z.SliderTr.gameObject.activeSelf) z.SliderTr.gameObject.SetActive(true);
            if (z.TailSliderTr.gameObject.activeSelf) z.TailSliderTr.gameObject.SetActive(false);
            if (z.BottomStopTr.gameObject.activeSelf) z.BottomStopTr.gameObject.SetActive(false);
            if (z.TopStopTr.gameObject.activeSelf) z.TopStopTr.gameObject.SetActive(false);
        }

        void RecycleInstance(ZipperInstance z)
        {
            if (z == null) return;
            if (z.Root != null && z.VoidMesh != null && z.TapeMesh != null && z.TeethMesh != null && zipperPool.Count < MaxPooledZippers)
            {
                z.Id = 0;
                z.DashPoints.Clear();
                z.Spine.Clear();
                z.TeethPos.Clear();
                z.TeethNrm.Clear();
                z.ToothCachedCurHw.Clear();
                z.ToothCachedPrevHw.Clear();
                z.ToothCachedNextHw.Clear();
                z.TeethTopologyValid = false;
                z.BuiltVoidVertCount = 0;
                z.BuiltTapeVertCount = 0;
                z.BuiltOpenFrontU = float.NaN;
                z.BuiltCircularRimVis = -1f;
                z.CircularGroundCacheValid = false;
                if (z.Root.activeSelf) z.Root.SetActive(false);
                zipperPool.Push(z);
                return;
            }
            DestroyInstance(z);
        }

        ZipperInstance CreateInstance(ZipperShape shape)
        {
            var root = new GameObject($"BrunoZipper_{nextId}");
            if (parentRoot != null) root.transform.SetParent(parentRoot, false);

            var z = new ZipperInstance { Id = nextId++, Shape = shape, Root = root };
            z.VoidMesh = new Mesh { name = "BrunoZipperVoid", hideFlags = HideFlags.DontSave };
            z.TapeMesh = new Mesh { name = "BrunoZipperTape", hideFlags = HideFlags.DontSave };
            z.TeethMesh = new Mesh { name = "BrunoZipperTeeth", hideFlags = HideFlags.DontSave };
            z.VoidMesh.MarkDynamic();
            z.TapeMesh.MarkDynamic();
            z.TeethMesh.MarkDynamic();

            z.VoidRenderer = CreateChildMesh(root.transform, "Void", z.VoidMesh, sharedVoidMat);
            z.TapeRenderer = CreateChildMesh(root.transform, "Tape", z.TapeMesh, sharedTapeMat);
            z.TeethRenderer = CreateChildMesh(root.transform, "Teeth", z.TeethMesh, sharedMetalMat);

            z.SliderRenderer = CreateChildMesh(root.transform, "Slider", sharedSliderMesh, sharedMetalMat);
            z.SliderTr = z.SliderRenderer.transform;

            z.TailSliderRenderer = CreateChildMesh(root.transform, "TailSlider", sharedSliderMesh, sharedMetalMat);
            z.TailSliderTr = z.TailSliderRenderer.transform;

            z.BottomStopRenderer = CreateChildMesh(root.transform, "BottomStop", sharedBottomStopMesh, sharedMetalMat);
            z.BottomStopTr = z.BottomStopRenderer.transform;

            z.TopStopRenderer = CreateChildMesh(root.transform, "TopStop", sharedTopStopMesh, sharedMetalMat);
            z.TopStopTr = z.TopStopRenderer.transform;
            return z;
        }

        static MeshRenderer CreateChildMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        static void DestroyInstance(ZipperInstance z)
        {
            if (z.VoidMesh != null) UnityEngine.Object.DestroyImmediate(z.VoidMesh);
            if (z.TapeMesh != null) UnityEngine.Object.DestroyImmediate(z.TapeMesh);
            if (z.TeethMesh != null) UnityEngine.Object.DestroyImmediate(z.TeethMesh);
            if (z.Root != null) UnityEngine.Object.DestroyImmediate(z.Root);
        }

        void BuildLinearSpine(ZipperInstance z)
        {
            z.Spine.Clear();
            int segs = z.SampleGround ? Mathf.Clamp(Mathf.CeilToInt(z.Length / 0.16f), 36, 84) : 36;
            Vector3 right = Vector3.Cross(z.Normal, z.Forward).normalized;

            float[] rawY = z.SampleGround ? linearRawY : null;
            float[] smoothY = z.SampleGround ? linearSmoothY : null;
            float innerProbeW = Mathf.Clamp(z.MaxHalfWidth * 0.52f, 0.16f, 0.30f);
            float outerProbeW = Mathf.Clamp(z.MaxHalfWidth + z.TapeWidth * z.ToothScale, innerProbeW + 0.10f, 0.68f);
            z.SpineInnerProbeW = innerProbeW;
            z.SpineOuterProbeW = outerProbeW;

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float along = (u - 0.5f) * z.Length;
                // Optional sweeping JoJo curve bend across walls/objects!
                float bend = Mathf.Sin(u * Mathf.PI) * z.CurveBend;
                Vector3 p = z.Center + z.Forward * along + right * bend;
                float gM2 = p.y, gM1 = p.y, g0 = p.y, gP1 = p.y, gP2 = p.y;
                if (z.SampleGround)
                {
                    float yc = SampleGroundConformed(p.x, p.z);
                    float y = yc;
                    float yil = SampleGroundConformed(p.x - right.x * innerProbeW, p.z - right.z * innerProbeW);
                    float yir = SampleGroundConformed(p.x + right.x * innerProbeW, p.z + right.z * innerProbeW);
                    float yol = SampleGroundConformed(p.x - right.x * outerProbeW, p.z - right.z * outerProbeW);
                    float yor = SampleGroundConformed(p.x + right.x * outerProbeW, p.z + right.z * outerProbeW);
                    // Take highest nearby sidewalk/stair/slope surface across the full zipper+tape width while ignoring vertical wall spikes (> +0.55 m).
                    if (yil > y && yil <= yc + 0.55f) y = yil;
                    if (yir > y && yir <= yc + 0.55f) y = yir;
                    if (yol > y && yol <= yc + 0.55f) y = yol;
                    if (yor > y && yor <= yc + 0.55f) y = yor;
                    rawY[i] = y;
                    smoothY[i] = y;
                    p.y = y;
                    gM2 = yol; gM1 = yil; g0 = yc; gP1 = yir; gP2 = yor;
                }
                z.Spine.Add(new SpineSample
                {
                    Pos = p,
                    Normal = z.Normal,
                    ArcM = 0f,
                    U = u,
                    GroundM2 = gM2,
                    GroundM1 = gM1,
                    Ground0 = g0,
                    GroundP1 = gP1,
                    GroundP2 = gP2,
                });
            }

            // Smooth ground-height envelope across stairs/curbs without ever dipping below sampled floor peaks.
            if (z.SampleGround)
            {
                float[] tmp = linearTmpY;
                for (int pass = 0; pass < 3; pass++)
                {
                    tmp[0] = smoothY[0];
                    tmp[segs] = smoothY[segs];
                    for (int i = 1; i < segs; i++)
                        tmp[i] = smoothY[i - 1] * 0.25f + smoothY[i] * 0.50f + smoothY[i + 1] * 0.25f;
                    for (int i = 0; i <= segs; i++)
                        smoothY[i] = Mathf.Max(tmp[i], rawY[i]);
                }
                for (int i = 0; i <= segs; i++)
                {
                    var s = z.Spine[i];
                    s.Pos.y = smoothY[i];
                    z.Spine[i] = s;
                }
            }

            float arc = 0f;
            for (int i = 0; i <= segs; i++)
            {
                var s = z.Spine[i];
                if (i > 0)
                {
                    Vector3 d = s.Pos - z.Spine[i - 1].Pos;
                    arc += z.SampleGround ? Mathf.Sqrt(d.x * d.x + d.z * d.z) : d.magnitude;
                }
                s.ArcM = arc;
                z.Spine[i] = s;
            }
            FinalizeSpineFrames(z.Spine, z.Normal, horizontalFrame: z.SampleGround);
            CacheSpineEndTabsAndBounds(z, fullBounds: true, startIndex: 0);
            InvalidateSpineMeshes(z);
        }

        void BuildDashSpine(ZipperInstance z)
        {
            z.Spine.Clear();
            var pts = z.DashPoints;
            if (pts.Count < 2) return;

            // Subdivide polyline smoothly to ~0.18m spacing for crisp terrain-draped teeth
            float arc = 0f;
            Vector3 prev = pts[0];
            if (z.SampleGround) prev.y = SampleGroundConformed(prev.x, prev.z);
            z.Spine.Add(new SpineSample { Pos = prev, Normal = Vector3.up, ArcM = 0f, Ground0 = prev.y });

            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i];
                float segLen = Vector3.Distance(a, b);
                int sub = Mathf.Clamp(Mathf.CeilToInt(segLen / 0.18f), 1, 16);
                for (int k = 1; k <= sub; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / (float)sub);
                    if (z.SampleGround) p.y = SampleGroundConformed(p.x, p.z);
                    arc += Vector3.Distance(prev, p);
                    prev = p;
                    z.Spine.Add(new SpineSample { Pos = p, Normal = Vector3.up, ArcM = arc, Ground0 = p.y });
                }
            }
            float invTotal = 1f / Mathf.Max(0.05f, arc);
            for (int i = 0; i < z.Spine.Count; i++)
            {
                var s = z.Spine[i];
                s.U = s.ArcM * invTotal;
                z.Spine[i] = s;
            }
            FinalizeSpineFrames(z.Spine, Vector3.up, horizontalFrame: z.SampleGround);
            PopulateDashLateralGround(z, startIndex: 0);
            CacheSpineEndTabsAndBounds(z, fullBounds: true, startIndex: 0);
            InvalidateSpineMeshes(z);
        }

        void AppendDashSpineSegment(ZipperInstance z, Vector3 a, Vector3 b)
        {
            int prevCount = z.Spine.Count;
            if (prevCount == 0)
            {
                BuildDashSpine(z);
                return;
            }
            Vector3 prev = z.Spine[prevCount - 1].Pos;
            float arc = z.Spine[prevCount - 1].ArcM;
            float segLen = Vector3.Distance(a, b);
            int sub = Mathf.Clamp(Mathf.CeilToInt(segLen / 0.18f), 1, 16);
            for (int k = 1; k <= sub; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)sub);
                if (z.SampleGround) p.y = SampleGroundConformed(p.x, p.z);
                arc += Vector3.Distance(prev, p);
                prev = p;
                z.Spine.Add(new SpineSample { Pos = p, Normal = Vector3.up, ArcM = arc, Ground0 = p.y });
            }
            float invTotal = 1f / Mathf.Max(0.05f, arc);
            for (int i = 0; i < z.Spine.Count; i++)
            {
                var s = z.Spine[i];
                s.U = s.ArcM * invTotal;
                z.Spine[i] = s;
            }
            int frameStart = Mathf.Max(0, prevCount - 1);
            FinalizeSpineFramesRange(z.Spine, Vector3.up, horizontalFrame: z.SampleGround, startIndex: frameStart);
            PopulateDashLateralGround(z, startIndex: frameStart);
            CacheSpineEndTabsAndBounds(z, fullBounds: false, startIndex: frameStart);
            InvalidateSpineMeshes(z);
        }

        static void PopulateDashLateralGround(ZipperInstance z, int startIndex)
        {
            float innerProbeW = Mathf.Clamp(z.MaxHalfWidth * 0.52f, 0.16f, 0.30f);
            float outerProbeW = Mathf.Clamp(z.MaxHalfWidth + z.TapeWidth * z.ToothScale, innerProbeW + 0.10f, 0.68f);
            z.SpineInnerProbeW = innerProbeW;
            z.SpineOuterProbeW = outerProbeW;
            if (!z.SampleGround) return;

            for (int i = startIndex; i < z.Spine.Count; i++)
            {
                var s = z.Spine[i];
                Vector3 p = s.Pos;
                Vector3 right = s.Right;
                s.Ground0 = p.y;
                s.GroundM1 = SampleVisualGroundPoint(p.x - right.x * innerProbeW, p.z - right.z * innerProbeW);
                s.GroundP1 = SampleVisualGroundPoint(p.x + right.x * innerProbeW, p.z + right.z * innerProbeW);
                s.GroundM2 = SampleVisualGroundPoint(p.x - right.x * outerProbeW, p.z - right.z * outerProbeW);
                s.GroundP2 = SampleVisualGroundPoint(p.x + right.x * outerProbeW, p.z + right.z * outerProbeW);
                z.Spine[i] = s;
            }
        }

        static void CacheSpineEndTabsAndBounds(ZipperInstance z, bool fullBounds, int startIndex)
        {
            int n = z.Spine.Count;
            if (n == 0) return;

            if (fullBounds || startIndex == 0)
            {
                Vector3 min = z.Spine[0].Pos;
                Vector3 max = min;
                for (int i = 1; i < n; i++)
                {
                    Vector3 p = z.Spine[i].Pos;
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                z.SpineWorldBounds = new Bounds((min + max) * 0.5f, max - min);
            }
            else
            {
                Bounds b = z.SpineWorldBounds;
                for (int i = startIndex; i < n; i++)
                    b.Encapsulate(z.Spine[i].Pos);
                z.SpineWorldBounds = b;
            }

            if (!z.SampleGround) return;
            float tailPadM = 0.19f * z.ToothScale;
            float headPadM = 0.13f * z.ToothScale;
            if (fullBounds || startIndex == 0)
            {
                var s0 = z.Spine[0];
                Vector3 t0 = s0.Pos - s0.Tangent * tailPadM;
                Vector3 t1 = s0.Pos - s0.Tangent * (tailPadM * 0.45f);
                z.TailExtY0 = SampleGroundConformed(t0.x, t0.z);
                z.TailExtY1 = SampleGroundConformed(t1.x, t1.z);
            }
            var sLast = z.Spine[n - 1];
            Vector3 h0 = sLast.Pos + sLast.Tangent * (headPadM * 0.45f);
            Vector3 h1 = sLast.Pos + sLast.Tangent * headPadM;
            z.HeadExtY0 = SampleGroundConformed(h0.x, h0.z);
            z.HeadExtY1 = SampleGroundConformed(h1.x, h1.z);
        }

        static void InvalidateSpineMeshes(ZipperInstance z)
        {
            z.TeethTopologyValid = false;
            z.BuiltVoidVertCount = 0;
            z.BuiltTapeVertCount = 0;
            z.BuiltOpenFrontU = float.NaN;
            z.GeometryDirty = true;
        }

        static void FinalizeSpineFrames(List<SpineSample> spine, Vector3 fallbackNormal, bool horizontalFrame = false) =>
            FinalizeSpineFramesRange(spine, fallbackNormal, horizontalFrame, 0);

        static void FinalizeSpineFramesRange(List<SpineSample> spine, Vector3 fallbackNormal, bool horizontalFrame, int startIndex)
        {
            int n = spine.Count;
            if (n < 2) return;
            for (int i = startIndex; i < n; i++)
            {
                var s = spine[i];
                Vector3 tan = i == 0 ? (spine[1].Pos - spine[0].Pos)
                    : i == n - 1 ? (spine[n - 1].Pos - spine[n - 2].Pos)
                    : (spine[i + 1].Pos - spine[i - 1].Pos);
                if (horizontalFrame) tan.y = 0f;
                tan = tan.sqrMagnitude > 1e-6f ? tan.normalized : Vector3.forward;
                Vector3 nrm = horizontalFrame ? Vector3.up : fallbackNormal;
                if (Mathf.Abs(Vector3.Dot(tan, nrm)) > 0.96f)
                    nrm = Vector3.Cross(tan, Vector3.right).normalized;
                Vector3 right = Vector3.Cross(nrm, tan).normalized;
                if (!horizontalFrame)
                    nrm = Vector3.Cross(tan, right).normalized;
                s.Tangent = tan;
                s.Right = right;
                s.Normal = nrm;
                spine[i] = s;
            }
        }

        void UpdateZipperVisuals(ZipperInstance z, float dt)
        {
            float sliderVel = dt > 1e-4f ? Mathf.Abs(z.OpenFrontU - z.PrevOpenFrontU) / dt : 0f;
            float tailVel = dt > 1e-4f ? Mathf.Abs(z.CloseTailU - z.PrevCloseTailU) / dt : 0f;
            z.PrevOpenFrontU = z.OpenFrontU;
            z.PrevCloseTailU = z.CloseTailU;

            // Skip mesh rebuilds while hidden in Fog of War; GeometryDirty stays armed and flushes in SetVisible(true).
            bool rootVisible = z.Root == null || z.Root.activeSelf;
            if (z.GeometryDirty && rootVisible)
            {
                z.GeometryDirty = false;
                z.BuiltOpenFrontU = z.OpenFrontU;
                z.BuiltCloseTailU = z.CloseTailU;
                z.BuiltWidthScale = z.WidthScale;
                if (z.Shape == ZipperShape.Circular)
                {
                    RebuildCircularZipperMeshes(z, z.Center, z.Normal, z.Forward, z.Radius,
                        z.OpenFrontU, z.ToothScale, z.TapeWidth, z.SampleGround);
                    z.BottomStopTr.gameObject.SetActive(false);
                    z.TopStopTr.gameObject.SetActive(false);
                }
                else if (z.Spine.Count >= 2)
                {
                    RebuildLinearZipperMeshes(z, z.Spine, z.OpenFrontU, z.CloseTailU,
                        z.MaxHalfWidth * z.WidthScale, z.ToothScale, z.TapeWidth, z.OpenBothEnds);

                    float totalArc = z.Spine[z.Spine.Count - 1].ArcM;
                    float stopLift = (z.SampleGround ? 0.046f : 0.015f) * z.ToothScale;
                    SampleSpineAtArc(z.Spine, z.OpenFrontU * totalArc, out var sHead);
                    z.SliderWorldPos = sHead.Pos + sHead.Normal * stopLift;
                    z.SliderWorldRot = Quaternion.LookRotation(sHead.Tangent, sHead.Normal);

                    // Sculpted golden bottom-stop retainer clasp at u = 0 (opposite end from slider!)
                    var sBot = z.Spine[0];
                    Vector3 botPos = sBot.Pos + sBot.Normal * stopLift;
                    z.BottomStopTr.gameObject.SetActive(true);
                    z.BottomStopTr.localScale = Vector3.one * z.ToothScale;
                    z.BottomStopTr.SetPositionAndRotation(botPos, Quaternion.LookRotation(sBot.Tangent, sBot.Normal));

                    // Sculpted golden top-stop end cleats at u = 1
                    var sTop = z.Spine[z.Spine.Count - 1];
                    Vector3 topPos = sTop.Pos + sTop.Normal * stopLift;
                    z.TopStopTr.gameObject.SetActive(true);
                    z.TopStopTr.localScale = Vector3.one * z.ToothScale;
                    z.TopStopTr.SetPositionAndRotation(topPos, Quaternion.LookRotation(sTop.Tangent, sTop.Normal));

                    bool showTailSlider = z.Shape == ZipperShape.DashTrack && z.CloseTailU > 0.01f && z.CloseTailU < z.OpenFrontU - 0.03f;
                    z.TailSliderTr.gameObject.SetActive(showTailSlider);
                    if (showTailSlider)
                    {
                        SampleSpineAtArc(z.Spine, z.CloseTailU * totalArc, out var sTail);
                        Vector3 tailPos = sTail.Pos + sTail.Normal * stopLift;
                        z.TailSliderTr.position = tailPos;
                        z.TailSliderTr.rotation = Quaternion.LookRotation(sTail.Tangent, sTail.Normal);
                    }
                }
            }

            // Dynamic slider pull kick UPWARD off the surface when actively zipping (positive X pitch lifts -Z medallion!)
            float activeMotion = Mathf.Clamp01(sliderVel * 0.45f);
            float liftDeg = activeMotion * 7.5f + Mathf.Sin(z.Phase * 22f) * activeMotion * 2.5f;
            Vector3 sliderUp = z.SliderWorldRot * Vector3.up;
            z.SliderTr.position = z.SliderWorldPos + sliderUp * (activeMotion * 0.016f * z.ToothScale);
            z.SliderTr.rotation = z.SliderWorldRot * Quaternion.Euler(liftDeg, 0f, 0f);

            // Emit zipper-throat sparks while slider is actively tearing!
            if (dt > 0f && (sliderVel > 0.35f || tailVel > 0.35f))
            {
                z.SparkAccum += dt * 36f;
                while (z.SparkAccum >= 1f)
                {
                    z.SparkAccum -= 1f;
                    Vector3 up = z.SliderWorldRot * Vector3.up;
                    Vector3 fwd = z.SliderWorldRot * Vector3.forward;
                    SpawnBurstSparks(z.SliderWorldPos, up, fwd, 1, z.ToothScale);
                }
            }

            float flash = Mathf.Clamp01(0.35f + activeMotion * 1.4f);
            float metalFlash = Mathf.Clamp01(0.18f + activeMotion * 0.48f);
            float ignoreFowVal = z.IgnoreFow ? 1f : 0f;
            Vector4 fowOffset = z.SampleGround
                ? Vector4.zero
                : new Vector4(z.Normal.x * 0.72f, 0f, z.Normal.z * 0.72f, 0f);

            float finalAlpha = Mathf.Clamp01(z.Alpha * z.AlphaMultiplier);
            z.VoidBlock.SetFloat(IdSliderU, z.OpenFrontU);
            z.VoidBlock.SetFloat(IdFlashIntensity, flash);
            z.VoidBlock.SetFloat(IdAlpha, finalAlpha);
            z.VoidBlock.SetFloat(IdPhase, z.Phase);
            z.VoidBlock.SetFloat(IdIgnoreFow, ignoreFowVal);
            z.VoidRenderer.SetPropertyBlock(z.VoidBlock);

            z.TapeBlock.SetFloat(IdAlpha, finalAlpha);
            z.TapeBlock.SetFloat(IdPhase, z.Phase);
            z.TapeBlock.SetFloat(IdIgnoreFow, ignoreFowVal);
            z.TapeRenderer.SetPropertyBlock(z.TapeBlock);

            z.MetalBlock.SetFloat(IdSliderU, z.OpenFrontU);
            z.MetalBlock.SetFloat(IdFlashIntensity, metalFlash);
            z.MetalBlock.SetFloat(IdAlpha, finalAlpha);
            z.MetalBlock.SetFloat(IdIgnoreFow, ignoreFowVal);
            z.MetalBlock.SetVector(IdFowOffset, fowOffset);
            z.TeethRenderer.SetPropertyBlock(z.MetalBlock);
            z.SliderRenderer.SetPropertyBlock(z.MetalBlock);
            if (z.BottomStopTr.gameObject.activeSelf)
                z.BottomStopRenderer.SetPropertyBlock(z.MetalBlock);
            if (z.TopStopTr.gameObject.activeSelf)
                z.TopStopRenderer.SetPropertyBlock(z.MetalBlock);
            if (z.TailSliderTr.gameObject.activeSelf)
                z.TailSliderRenderer.SetPropertyBlock(z.MetalBlock);
        }

        ZipSpark AcquireSpark()
        {
            for (int i = 0; i < sparks.Count; i++)
                if (!sparks[i].Active) return sparks[i];
            var go = new GameObject("BrunoZipSpark");
            if (parentRoot != null) go.transform.SetParent(parentRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = sharedSparkQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedSparkMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var sp = new ZipSpark { Obj = go, Renderer = mr };
            sparks.Add(sp);
            return sp;
        }

        void StepSparks(float dt, Camera cam)
        {
            Camera activeCam = cam != null ? cam : HudChrome.MainCamera;
            Quaternion camRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;

            for (int i = 0; i < sparks.Count; i++)
            {
                var sp = sparks[i];
                if (!sp.Active) continue;
                sp.Elapsed += dt;
                if (sp.Elapsed >= sp.Duration)
                {
                    sp.Active = false;
                    sp.Obj.SetActive(false);
                    continue;
                }
                float t = sp.Elapsed / sp.Duration;
                sp.Pos += sp.Vel * dt;
                sp.Vel *= Mathf.Exp(-dt * 4.5f);
                sp.Vel.y -= 2.2f * dt;
                float scale = sp.Size * (1f - t * 0.65f);
                sp.Obj.transform.SetPositionAndRotation(sp.Pos, camRot * Quaternion.Euler(0f, 0f, sp.Roll));
                sp.Obj.transform.localScale = new Vector3(scale, scale, 1f);
                float alpha = (1f - t) * (1f - t);
                sp.Block.SetFloat(IdAlpha, alpha);
                sp.Block.SetFloat(IdFlashIntensity, 1.4f);
                sp.Block.SetColor(IdSparkGoldColor, sp.GoldMix > 0.5f ? SparkGoldHdr : SparkCobaltHdr);
                sp.Renderer.SetPropertyBlock(sp.Block);
            }
        }

        float NextRand01()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0x00FFFFFFu) / 16777216f;
        }
    }
}
