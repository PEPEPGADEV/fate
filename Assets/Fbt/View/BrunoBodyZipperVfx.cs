using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Sticky Fingers 3D character-attached zipper VFX:
    ///   1) AttachBodySlash: live open/closed 3D zipper wound draped onto a hero's real front torso/chest surface.
    ///   2) SpawnBodySplit: reversible 2-piece 3D split along an arbitrary plane (self-split dodge, grab/hold, zip back shut).
    ///   3) SpawnArrivederciShatter: iconic JoJo Part 5 "Arrivederci" multi-piece zipper disassembly finisher —
    ///      recursively slices any hero into 6-7 real 3D zipper-edged body chunks with pocket-dimension cut caps,
    ///      plays a dramatic hairline tension-crack beat, then blasts every chunk into 3D ballistic flight with
    ///      tumbling rotation, spark trails, and exact support-hull bounces across Fuyuki ground!
    /// </summary>
    public sealed partial class BrunoBodyZipperVfx : IDisposable
    {
        public readonly struct BodyZipperHandle
        {
            internal readonly int Id;
            public bool IsValid => Id > 0;
            internal BodyZipperHandle(int id) => Id = id;
        }

        sealed class SlashSample
        {
            public Vector3 Pos;
            public Vector3 OutNormal;
            public Vector3 Tangent;
            public Vector3 SideAxis;
            public float ArcM;
            public float U;
            public float HalfWidth;
        }

        sealed class BodySlashInstance
        {
            public int Id;
            public GameObject Root;
            public Transform FollowTarget;
            public Vector3 LocalOffset;
            public Quaternion LocalRot;
            public readonly List<SlashSample> Spine = new List<SlashSample>(32);
            public Mesh VoidMesh, TapeMesh, TeethMesh;
            public MeshRenderer VoidRenderer, TapeRenderer, TeethRenderer;
            public MeshRenderer SliderRenderer, BottomStopRenderer, TopStopRenderer;
            public Transform SliderTr, BottomStopTr, TopStopTr;
            public float MaxHalfWidth, ToothScale, TapeWidth, OutClearance;
            public float OpenFrontU, Alpha, Phase;
            public bool MeshesInitialized;
            public List<Vector3> TeethPos;
            public List<Vector3> TeethNrm;
            public MaterialPropertyBlock VoidBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock TapeBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock MetalBlock = new MaterialPropertyBlock();
        }

        sealed class SplitSegment
        {
            public GameObject Root;
            public Vector3 BaseOrigin;
            public Quaternion BaseRot = Quaternion.identity;
            public Vector3 OffsetPos;
            public Quaternion OffsetRot = Quaternion.identity;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(10);
            public readonly List<MeshRenderer> CapRenderers = new List<MeshRenderer>(4);
            public readonly List<MeshRenderer> MetalRenderers = new List<MeshRenderer>(6);
            public readonly List<MeshRenderer> TapeRenderers = new List<MeshRenderer>(4);
        }

        sealed class SplitSeam
        {
            public Vector3 PlaneOrigin;
            public Vector3 PlaneNormal;
            public Vector3 LoopPlaneNormal;
            public Vector3 SplitSlideDir;
            public float MaxGapM;
            public float MaxSlideM;
            public float MaxTiltDeg;
            public float ToothScale;
            public List<Vector3> PrimaryLoop;
            public int NegSegIdx;
            public int PosSegIdx;
            public Transform SliderTr;
            public MeshRenderer SliderRenderer;
            public Mesh BridgeMesh;
            public MeshRenderer BridgeRenderer;
        }

        sealed class BodySplitInstance
        {
            public int Id;
            public GameObject Root;
            public Transform FollowTarget;
            public Vector3 SpawnRootPos;
            public bool IsLocalAnchored;
            public bool HasFollowRotation;
            public Quaternion FollowRotation = Quaternion.identity;
            public bool Active = true;
            public Renderer[] HiddenSourceRenderers;
            public bool[] SavedEnabledStates;
            public readonly List<SplitSegment> Segments = new List<SplitSegment>(2);
            public readonly List<SplitSeam> Seams = new List<SplitSeam>(1);
            public float ZipAroundDur = 0.30f;
            public float SplitOpenDur = 0.32f;
            public float HoldDur = 0.56f;
            public float CloseDur = 0.38f;
            public bool AutoRejoin = true;
            public bool ManualOverride;
            public float ZipProgress01;
            public float SplitGap01;
            public float Elapsed;
            public float Phase;
            public float SparkAccum;
            public MaterialPropertyBlock CapBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock MetalBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock TapeBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock BridgeBlock = new MaterialPropertyBlock();
        }

        // One cut-plane rim polyline attached to a BSP shatter chunk (survives subsequent plane clips cleanly!)
        struct ClippedSeamRim
        {
            public Vector3 PlaneNormal;
            public float SideSign; // -1 = Neg side (teeth point +PlaneNormal), +1 = Pos side (teeth point -PlaneNormal)
            public List<(Vector3 a, Vector3 b)> WorldSegments;
        }

        sealed class ShatterChunk
        {
            public GameObject Root;
            public Vector3 InitialWorldCenter;
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
            public Vector3 TensionDir;
            public Vector3 Vel;
            public Vector3 AngVel;
            public Vector3[] SupportPoints;
            public int Bounces;
            public bool Settled;
            public float SparkAccum;
            public readonly List<Mesh> OwnedMeshes = new List<Mesh>(8);
            public readonly List<MeshRenderer> CapRenderers = new List<MeshRenderer>(4);
            public readonly List<MeshRenderer> MetalRenderers = new List<MeshRenderer>(4);
            public readonly List<MeshRenderer> TapeRenderers = new List<MeshRenderer>(4);
        }

        sealed class ShatterInstance
        {
            public int Id;
            public GameObject Root;
            public Renderer[] HiddenSourceRenderers;
            public bool[] SavedEnabledStates;
            public readonly List<ShatterChunk> Chunks = new List<ShatterChunk>(8);
            public float TensionDur = 0.24f;
            public float Elapsed;
            public float Phase;
            public bool BurstTriggered;
            public Action OnBurst;
            public MaterialPropertyBlock CapBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock MetalBlock = new MaterialPropertyBlock();
            public MaterialPropertyBlock TapeBlock = new MaterialPropertyBlock();
        }

        sealed class BspPiece
        {
            public Vector3 Origin;
            public List<MeshBisector.BisectPart> Parts;
            public List<ClippedSeamRim> Seams;
        }

        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        static readonly int IdSliderU = Shader.PropertyToID("_SliderU");
        static readonly int IdFlashIntensity = Shader.PropertyToID("_FlashIntensity");
        static readonly int IdGlowIntensity = Shader.PropertyToID("_GlowIntensity");
        static readonly int IdSparkGoldColor = Shader.PropertyToID("_SparkGoldColor");

        static Material sharedCutCapMat;
        static Material sharedBridgeMat;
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
            ViewRuntimeUtils.DestroySafe(ref sharedCutCapMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBridgeMat);
            torsoBoneCache.Clear();
        }

        readonly Transform parentRoot;
        readonly BrunoZipperVfx sparkHost;
        readonly List<BodySlashInstance> slashes = new List<BodySlashInstance>(8);
        readonly List<BodySplitInstance> splits = new List<BodySplitInstance>(4);
        readonly List<ShatterInstance> shatters = new List<ShatterInstance>(4);
        readonly MeshBisector.BakedBodySurface reusableSurface = new MeshBisector.BakedBodySurface();
        static readonly Dictionary<int, Transform> torsoBoneCache = new Dictionary<int, Transform>(32);
        int nextId = 1;

        public BrunoBodyZipperVfx(Transform parent = null, BrunoZipperVfx sparkEmitter = null)
        {
            parentRoot = parent;
            sparkHost = sparkEmitter;
        }

        internal MeshBisector.BakedBodySurface CaptureBodySurface(Renderer[] renderers, Renderer skipRenderer)
        {
            return reusableSurface.Capture(renderers, skipRenderer) ? reusableSurface : null;
        }

        public static bool ComputeBodyBounds(Renderer[] renderers, Renderer skipRenderer, out Vector3 centroid, out float minY, out float maxY)
            => MeshBisector.ComputeBodyBounds(renderers, skipRenderer, out centroid, out minY, out maxY);

        public static void PrewarmAssets()
        {
            VfxPlayer.EnqueueMaterialWarmup(EnsureCutCapMaterial());
            VfxPlayer.EnqueueMaterialWarmup(EnsureBridgeMaterial());
        }

        public static Material EnsureCutCapMaterial()
        {
            if (sharedCutCapMat != null) return sharedCutCapMat;
            HookReload();
            var sh = ViewRuntimeUtils.ResolveShader("Vfx/BrunoZipperCutCapRef", "Fbt/BrunoZipperCutCap", fallbackShaderName: null);
            if (sh == null) return null;
            sharedCutCapMat = new Material(sh) { name = "BrunoZipperCutCapMat", hideFlags = HideFlags.HideAndDontSave };
            return sharedCutCapMat;
        }

        static Material EnsureBridgeMaterial()
        {
            if (sharedBridgeMat != null) return sharedBridgeMat;
            if (!BrunoZipperVfx.EnsureSharedAssets() || BrunoZipperVfx.SharedVoidMat == null) return null;
            HookReload();
            sharedBridgeMat = new Material(BrunoZipperVfx.SharedVoidMat.shader)
            {
                name = "BrunoSplitBridgeMat",
                hideFlags = HideFlags.HideAndDontSave,
            };
            sharedBridgeMat.SetFloat("_Mode", 2f);
            sharedBridgeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sharedBridgeMat.SetFloat("_DstBlend", (float)BlendMode.One);
            sharedBridgeMat.SetFloat("_ZOffset", -2f);
            sharedBridgeMat.renderQueue = 3028;
            return sharedBridgeMat;
        }

        static Vector3 ResolveTorsoAnchorXZ(Transform targetRoot, Vector3 fallbackCentroid)
        {
            if (targetRoot == null) return fallbackCentroid;
            int id = targetRoot.GetInstanceID();
            if (torsoBoneCache.TryGetValue(id, out var cached))
                return cached != null ? cached.position : targetRoot.position;

            var all = targetRoot.GetComponentsInChildren<Transform>(true);
            Transform fallbackSpine = null;
            Transform found = null;
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n.IndexOf("ref", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("attach", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.EndsWith("_end", StringComparison.OrdinalIgnoreCase)) continue;
                if (n.IndexOf("chest", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("spine2", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("spine_02", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("upperbody", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found = all[i];
                    break;
                }
                if (fallbackSpine == null && (n.IndexOf("spine", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("pelvis", StringComparison.OrdinalIgnoreCase) >= 0
                    || string.Equals(n, "hips", StringComparison.OrdinalIgnoreCase)))
                    fallbackSpine = all[i];
            }
            var chosen = found != null ? found : (fallbackSpine != null ? fallbackSpine : targetRoot);
            if (torsoBoneCache.Count > 128) torsoBoneCache.Clear();
            torsoBoneCache[id] = chosen;
            return chosen.position;
        }

        /// <summary>
        /// Attaches an openable 3D golden zipper slash draped directly onto a character's real outer front/torso mesh.
        /// </summary>
        public BodyZipperHandle AttachBodySlash(
            Transform targetRoot,
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 frontDir,
            float heightFrac = 0.68f,
            float tiltDeg = 30f,
            float arcFraction = 0.56f,
            float openFrontU = 0.84f,
            float maxHalfWidth = 0.088f,
            float toothScale = 0.36f)
            => AttachBodySlash(targetRoot, renderers, skipRenderer, frontDir, heightFrac, tiltDeg, arcFraction, openFrontU, maxHalfWidth, toothScale, null);

        /// <summary>
        /// Batch overload: pass a shared <paramref name="prebakedSurface"/> from <see cref="CaptureBodySurface"/>
        /// when attaching multiple slashes to the same character in one frame to bake their skinned mesh only once.
        /// </summary>
        internal BodyZipperHandle AttachBodySlash(
            Transform targetRoot,
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 frontDir,
            float heightFrac,
            float tiltDeg,
            float arcFraction,
            float openFrontU,
            float maxHalfWidth,
            float toothScale,
            MeshBisector.BakedBodySurface prebakedSurface)
        {
            if (!BrunoZipperVfx.EnsureSharedAssets() || targetRoot == null || renderers == null) return default;
            var surface = prebakedSurface != null && prebakedSurface.Valid
                ? prebakedSurface
                : CaptureBodySurface(renderers, skipRenderer);
            if (surface == null) return default;

            Vector3 centroid = surface.Centroid;
            float minY = surface.MinY;
            float maxY = surface.MaxY;

            Vector3 torsoXZ = ResolveTorsoAnchorXZ(targetRoot, centroid);
            Vector3 fwd = new Vector3(frontDir.x, 0f, frontDir.z);
            if (fwd.sqrMagnitude < 1e-5f) fwd = targetRoot.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            float bodyH = maxY - minY;
            float halfSpan = Mathf.Clamp(bodyH * 0.17f * (arcFraction / 0.56f), 0.18f, 0.34f);
            Vector3 centerPt = new Vector3(torsoXZ.x, Mathf.Lerp(minY, maxY, heightFrac), torsoXZ.z);
            Vector3 axisDir = (Quaternion.AngleAxis(tiltDeg, fwd) * right).normalized;

            var inst = CreateSurfaceDrapedZipper(targetRoot, surface,
                centerPt - axisDir * halfSpan, centerPt + axisDir * halfSpan, fwd,
                openFrontU, maxHalfWidth, toothScale, extraClearance: 0.015f);
            if (inst == null) return default;

            slashes.Add(inst);
            return new BodyZipperHandle(inst.Id);
        }

        /// <summary>
        /// Reversible 2-piece 3D zipper body split along an arbitrary plane (dodge, grab, hold, zip back together).
        /// When <paramref name="anchorPos"/> and <paramref name="anchorRot"/> are supplied, the split rig is built in
        /// anchor-local space so it can be cached and reused across casts at arbitrary world positions and yaw angles.
        /// </summary>
        public BodyZipperHandle SpawnBodySplit(
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 planeOrigin,
            Vector3 planeNormal,
            Vector3 frontDir,
            Vector3 slideDir,
            float maxGapM = 0.34f,
            float maxSlideM = 0.24f,
            float maxTiltDeg = 10f,
            float toothScale = 0.44f,
            float zipAroundDur = 0.32f,
            float splitOpenDur = 0.34f,
            float holdDur = 0.54f,
            float closeDur = 0.38f,
            bool autoRejoin = true,
            bool manageSourceRenderers = true,
            Vector3? anchorPos = null,
            Quaternion? anchorRot = null)
        {
            if (!BrunoZipperVfx.EnsureSharedAssets()) return default;
            var capMat = EnsureCutCapMaterial();
            if (capMat == null || renderers == null) return default;

            Vector3 nrm = planeNormal.sqrMagnitude > 1e-5f ? planeNormal.normalized : Vector3.up;
            Vector3 hint = frontDir.sqrMagnitude > 1e-5f ? frontDir.normalized : Vector3.forward;

            var negParts = new List<MeshBisector.BisectPart>(8);
            var posParts = new List<MeshBisector.BisectPart>(8);
            var rawLoops = new List<List<Vector3>>(4);
            if (!MeshBisector.ExtractPlaneHalves(renderers, skipRenderer, planeOrigin, nrm, hint, capMat, negParts, posParts, rawLoops))
                return default;

            var inst = CreateSplitInstance(renderers, skipRenderer, zipAroundDur, splitOpenDur, holdDur, closeDur, autoRejoin, manageSourceRenderers);
            Vector3 segLocalOrigin = planeOrigin;
            Quaternion segBaseRot = Quaternion.identity;
            Vector3 seamLocalNormal = nrm;
            Vector3 seamLocalSlide = slideDir;
            if (anchorPos.HasValue)
            {
                Vector3 aPos = anchorPos.Value;
                Quaternion aRot = anchorRot ?? Quaternion.identity;
                Quaternion invARot = Quaternion.Inverse(aRot);
                inst.IsLocalAnchored = true;
                inst.Root.transform.SetPositionAndRotation(aPos, aRot);
                segLocalOrigin = invARot * (planeOrigin - aPos);
                segBaseRot = invARot;
                seamLocalNormal = invARot * nrm;
                seamLocalSlide = invARot * slideDir;
            }

            var negSeg = AddSegmentFromParts(inst, "LowerHalf", segLocalOrigin, segBaseRot, negParts);
            var posSeg = AddSegmentFromParts(inst, "UpperHalf", segLocalOrigin, segBaseRot, posParts);

            AttachZipperSeamToSegments(inst, 0, 1, negSeg, posSeg, rawLoops,
                segLocalOrigin, seamLocalNormal, nrm, hint, seamLocalSlide,
                maxGapM, maxSlideM, maxTiltDeg, toothScale);

            ApplySplitState(inst, 0f, 0f, 0f);
            splits.Add(inst);
            return new BodyZipperHandle(inst.Id);
        }

        /// <summary>
        /// Iconic JoJo Part 5 "Arrivederci" finisher: recursively slices any playable hero into 6-7 real 3D
        /// zipper-edged body chunks (head, collar/chest, left &amp; right torso+arms, left &amp; right legs/shin),
        /// holds a dramatic hairline tension-crack beat covered in gleaming golden zippers, then blasts every
        /// piece apart with 3D tumbling physics, pocket-dimension cut caps, spark trails, and ground bounces!
        /// </summary>
        public BodyZipperHandle SpawnArrivederciShatter(
            Transform targetRoot,
            Renderer[] renderers,
            Renderer skipRenderer,
            Vector3 frontDir,
            Vector3 impactDir,
            float tensionDur = 0.24f,
            float burstForce = 3.2f,
            float toothScale = 0.38f,
            Action onBurst = null,
            bool manageSourceRenderers = true)
        {
            if (!BrunoZipperVfx.EnsureSharedAssets()) return default;
            var capMat = EnsureCutCapMaterial();
            if (capMat == null || renderers == null) return default;
            if (!MeshBisector.ComputeBodyBounds(renderers, skipRenderer, out var centroid, out float minY, out float maxY))
                return default;

            Vector3 anchorXZ = ResolveTorsoAnchorXZ(targetRoot, centroid);
            Vector3 fwd = new Vector3(frontDir.x, 0f, frontDir.z);
            if (fwd.sqrMagnitude < 1e-5f) fwd = targetRoot != null ? targetRoot.forward : Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 blow = new Vector3(impactDir.x, 0f, impactDir.z);
            if (blow.sqrMagnitude < 1e-5f) blow = -fwd;
            blow.Normalize();

            float bodyH = maxY - minY;
            Vector3 bodyMid = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.54f), anchorXZ.z);

            // 1) Cut 1: Oblique Waist Cut (47% height) -> Lower Body vs Upper Body
            Vector3 pWaist = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.47f), anchorXZ.z);
            Vector3 nWaist = (Quaternion.AngleAxis(11f, fwd) * Vector3.up).normalized;
            if (!SliceRenderersToBsp(renderers, skipRenderer, pWaist, nWaist, fwd, capMat, out var lowerPiece, out var upperPiece))
                return default;

            var finalPieces = new List<BspPiece>(8);

            // 2) Cut 2A: Split Lower Body cleanly between Left & Right Legs (oblique sagittal cut!)
            Vector3 pMidLeg = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.26f), anchorXZ.z);
            Vector3 nMidLeg = (Quaternion.AngleAxis(8f, fwd) * right).normalized;
            if (SliceBspPiece(lowerPiece, pMidLeg, nMidLeg, Vector3.up, capMat, out var leftLeg, out var rightLeg))
            {
                // Cut 2A2: Slice Right Leg once more across the shin/knee (24% height) for extra JoJo chunk variety!
                Vector3 pKnee = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.23f), anchorXZ.z);
                Vector3 nKnee = (Quaternion.AngleAxis(-16f, fwd) * Vector3.up).normalized;
                if (SliceBspPiece(rightLeg, pKnee, nKnee, fwd, capMat, out var rShin, out var rThigh))
                {
                    finalPieces.Add(rShin);
                    finalPieces.Add(rThigh);
                }
                else finalPieces.Add(rightLeg);
                finalPieces.Add(leftLeg);
            }
            else finalPieces.Add(lowerPiece);

            // 3) Cut 2B: Split Upper Body across Upper Chest / Collar (74% height, angled opposite waist!)
            Vector3 pChest = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.74f), anchorXZ.z);
            Vector3 nChest = (Quaternion.AngleAxis(-13f, fwd) * Vector3.up).normalized;
            if (SliceBspPiece(upperPiece, pChest, nChest, fwd, capMat, out var midTorso, out var headShoulder))
            {
                // Cut 3A: Split Mid Torso diagonally into Left Torso/Arm & Right Torso/Arm!
                Vector3 pMidSplit = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.61f), anchorXZ.z);
                Vector3 nMidSplit = (Quaternion.AngleAxis(-16f, fwd) * right).normalized;
                if (SliceBspPiece(midTorso, pMidSplit, nMidSplit, Vector3.up, capMat, out var leftTorso, out var rightTorso))
                {
                    finalPieces.Add(leftTorso);
                    finalPieces.Add(rightTorso);
                }
                else finalPieces.Add(midTorso);

                // Cut 3B: Separate Head cleanly at the Neck (84% height) -> Collar/Shoulders + Head!
                Vector3 pNeck = new Vector3(anchorXZ.x, Mathf.Lerp(minY, maxY, 0.84f), anchorXZ.z);
                Vector3 nNeck = (Quaternion.AngleAxis(10f, fwd) * Vector3.up).normalized;
                if (SliceBspPiece(headShoulder, pNeck, nNeck, fwd, capMat, out var collar, out var head))
                {
                    finalPieces.Add(collar);
                    finalPieces.Add(head);
                }
                else finalPieces.Add(headShoulder);
            }
            else finalPieces.Add(upperPiece);

            // Hide original source renderers cleanly (restored on Clear/Dispose)
            var root = new GameObject($"BrunoArrivederciShatter_{nextId}");
            if (parentRoot != null) root.transform.SetParent(parentRoot, false);

            var hidden = new List<Renderer>(manageSourceRenderers ? renderers.Length : 0);
            var saved = new List<bool>(manageSourceRenderers ? renderers.Length : 0);
            if (manageSourceRenderers)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || r == skipRenderer) continue;
                    hidden.Add(r);
                    saved.Add(r.enabled);
                    r.enabled = false;
                }
            }

            var inst = new ShatterInstance
            {
                Id = nextId++,
                Root = root,
                HiddenSourceRenderers = hidden.Count > 0 ? hidden.ToArray() : null,
                SavedEnabledStates = saved.Count > 0 ? saved.ToArray() : null,
                TensionDur = Mathf.Max(0.02f, tensionDur),
                OnBurst = onBurst,
            };

            // Materialize every BSP chunk recentered at its true geometric centroid with golden zipper rims & ballistic velocity!
            for (int ci = 0; ci < finalPieces.Count; ci++)
            {
                var piece = finalPieces[ci];
                if (piece.Parts == null || piece.Parts.Count == 0) continue;

                // Compute chunk's true world centroid so rotation pivots naturally around its center of mass!
                Vector3 chunkCenter = ComputePieceWorldCenter(piece);
                Vector3 recenterDelta = piece.Origin - chunkCenter;

                var chunkGo = new GameObject($"ArrivederciChunk_{ci}");
                chunkGo.transform.SetParent(root.transform, false);
                chunkGo.transform.SetPositionAndRotation(chunkCenter, Quaternion.identity);

                var chunk = new ShatterChunk
                {
                    Root = chunkGo,
                    InitialWorldCenter = chunkCenter,
                    Pos = chunkCenter,
                    Rot = Quaternion.identity,
                };

                for (int p = 0; p < piece.Parts.Count; p++)
                {
                    var part = piece.Parts[p];
                    if (part.Mesh == null) continue;
                    ShiftMeshVertices(part.Mesh, recenterDelta);

                    var child = new GameObject($"Part_{p}");
                    child.transform.SetParent(chunkGo.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                    var mr = child.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = part.Materials;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    chunk.OwnedMeshes.Add(part.Mesh);
                    if (part.UsesCutMaterial) chunk.CapRenderers.Add(mr);
                }

                // Stamp 3D golden zipper teeth + cream stitched cloth tape along EVERY surviving clipped cut seam on this chunk!
                var teethMesh = new Mesh { name = $"ChunkZipTeeth_{ci}", hideFlags = HideFlags.DontSave };
                var tapeMesh = new Mesh { name = $"ChunkZipTape_{ci}", hideFlags = HideFlags.DontSave };
                bool placedSlider = BuildClippedSeamsRim(piece.Seams, chunkCenter, toothScale, 0.068f * toothScale,
                    teethMesh, tapeMesh, out var sliderLocalPos, out var sliderLocalRot);

                chunk.OwnedMeshes.Add(teethMesh);
                chunk.OwnedMeshes.Add(tapeMesh);
                chunk.TapeRenderers.Add(CreateChildRenderer(chunkGo.transform, "ZipTape", tapeMesh, BrunoZipperVfx.SharedTapeMat));
                chunk.MetalRenderers.Add(CreateChildRenderer(chunkGo.transform, "ZipTeeth", teethMesh, BrunoZipperVfx.SharedMetalMat));

                // Place gleaming Sticky Fingers golden medallion pulls on hero chunks (every 2nd piece / upper chunks)
                if (placedSlider && (ci == finalPieces.Count - 1 || ci == 3 || ci == 0))
                {
                    var smr = CreateChildRenderer(chunkGo.transform, "ZipSlider", BrunoZipperVfx.SharedSliderMesh, BrunoZipperVfx.SharedMetalMat);
                    smr.transform.localScale = Vector3.one * (toothScale * 0.88f);
                    smr.transform.localPosition = sliderLocalPos;
                    smr.transform.localRotation = sliderLocalRot;
                    chunk.MetalRenderers.Add(smr);
                }

                chunk.SupportPoints = ComputeChunkSupportPoints(piece.Parts);

                // Compute dramatic anime radial + finisher knockback velocity & lively 3D tumble spin!
                Vector3 rad = chunkCenter - bodyMid;
                float hNorm = Mathf.Clamp01((chunkCenter.y - minY) / Mathf.Max(0.4f, bodyH));
                Vector3 flatRad = new Vector3(rad.x, 0f, rad.z);
                if (flatRad.sqrMagnitude < 0.01f)
                {
                    float ang = ci * 1.15f + 0.4f;
                    flatRad = right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang);
                }
                flatRad.Normalize();

                chunk.TensionDir = (flatRad * 0.85f + Vector3.up * ((hNorm - 0.45f) * 0.9f)).normalized;

                // Upper chunks soar higher and further; lower leg chunks get lively kick + tumble so they never land upright!
                float fwdBoost = Mathf.Lerp(0.68f, 1.28f, hNorm) * burstForce;
                float radBoost = Mathf.Lerp(0.85f, 1.10f, (ci % 3) * 0.5f) * burstForce * 0.78f;
                float upBoost = Mathf.Lerp(2.45f, 4.45f, hNorm) + (ci % 2 == 0 ? 0.45f : -0.10f);
                chunk.Vel = blow * fwdBoost + flatRad * radBoost + Vector3.up * upBoost;

                float sgn = (ci & 1) == 0 ? 1f : -1f;
                float lowTumbleBoost = hNorm < 0.45f ? 1.55f : 1.0f;
                chunk.AngVel = new Vector3(
                    sgn * (215f + (ci * 47f) % 160f) * lowTumbleBoost,
                    -sgn * (230f + (ci * 63f) % 190f),
                    sgn * (195f + (ci * 39f) % 140f) * lowTumbleBoost);

                inst.Chunks.Add(chunk);
            }

            UpdateShatterBlocks(inst, flashIntensity: 0.75f);
            shatters.Add(inst);
            return new BodyZipperHandle(inst.Id);
        }

        public void SetSplitProgress(BodyZipperHandle handle, float zipWrap01, float splitGap01, bool applyImmediately = true)
        {
            var sp = FindSplit(handle);
            if (sp == null) return;
            sp.ManualOverride = true;
            sp.ZipProgress01 = Mathf.Clamp01(zipWrap01);
            sp.SplitGap01 = Mathf.Clamp01(splitGap01);
            if (applyImmediately)
                ApplySplitState(sp, sp.ZipProgress01, sp.SplitGap01, 0f);
        }

        public bool TryGetPrimarySliderPose(BodyZipperHandle handle, out Vector3 worldPos, out Vector3 outward)
        {
            var sp = FindSplit(handle);
            if (sp != null && sp.Seams.Count > 0 && sp.Seams[0].SliderTr != null)
            {
                worldPos = sp.Seams[0].SliderTr.position;
                outward = sp.Seams[0].SliderTr.up;
                return true;
            }
            worldPos = default;
            outward = Vector3.up;
            return false;
        }

        public void Step(float dt)
        {
            if (dt < 0f) dt = 0f;

            for (int i = 0; i < slashes.Count; i++)
            {
                var sl = slashes[i];
                sl.Phase += dt;
                if (sl.FollowTarget != null)
                {
                    sl.Root.transform.SetPositionAndRotation(
                        sl.FollowTarget.TransformPoint(sl.LocalOffset),
                        sl.FollowTarget.rotation * sl.LocalRot);
                }
                UpdateSlashBlocks(sl);
            }

            for (int i = splits.Count - 1; i >= 0; i--)
            {
                var sp = splits[i];
                if (!sp.Active) continue;
                sp.Phase += dt;
                SyncSplitFollowRoot(sp);

                if (!sp.ManualOverride)
                {
                    sp.Elapsed += dt;
                    float t1 = sp.ZipAroundDur;
                    float t2 = t1 + sp.SplitOpenDur;
                    float t3 = t2 + sp.HoldDur;
                    float t4 = t3 + sp.CloseDur;

                    if (sp.Elapsed <= t1)
                    {
                        float p = Mathf.Clamp01(sp.Elapsed / Mathf.Max(0.01f, sp.ZipAroundDur));
                        sp.ZipProgress01 = 1f - (1f - p) * (1f - p);
                        sp.SplitGap01 = 0f;
                    }
                    else if (sp.Elapsed <= t2)
                    {
                        float p = Mathf.Clamp01((sp.Elapsed - t1) / Mathf.Max(0.01f, sp.SplitOpenDur));
                        sp.ZipProgress01 = 1f;
                        sp.SplitGap01 = 1f - Mathf.Pow(1f - p, 2.6f);
                    }
                    else if (sp.Elapsed <= t3 || !sp.AutoRejoin)
                    {
                        sp.ZipProgress01 = 1f;
                        sp.SplitGap01 = 1f;
                    }
                    else if (sp.Elapsed <= t4)
                    {
                        float p = Mathf.Clamp01((sp.Elapsed - t3) / Mathf.Max(0.01f, sp.CloseDur));
                        float closeGapT = Mathf.Clamp01(p / 0.62f);
                        float zipBackT = Mathf.Clamp01((p - 0.50f) / 0.50f);
                        sp.SplitGap01 = 1f - (closeGapT * closeGapT * (3f - 2f * closeGapT));
                        sp.ZipProgress01 = 1f - (zipBackT * zipBackT * (3f - 2f * zipBackT));
                    }
                    else
                    {
                        DisposeSplit(sp);
                        splits.RemoveAt(i);
                        continue;
                    }
                }

                ApplySplitState(sp, sp.ZipProgress01, sp.SplitGap01, dt);
            }

            for (int i = 0; i < shatters.Count; i++)
                StepShatterInstance(shatters[i], dt);
        }

        void StepShatterInstance(ShatterInstance sh, float dt)
        {
            sh.Phase += dt;
            sh.Elapsed += dt;

            if (sh.Elapsed < sh.TensionDur)
            {
                // Phase 1: Hairline JoJo tension crack beat! Pieces shiver and separate 2..7 cm while sparks erupt!
                float p = Mathf.Clamp01(sh.Elapsed / sh.TensionDur);
                float crack = Mathf.Lerp(0.008f, 0.068f, p * p);
                for (int i = 0; i < sh.Chunks.Count; i++)
                {
                    var c = sh.Chunks[i];
                    float jitter = Mathf.Sin(sh.Phase * 62f + i * 2.1f) * 0.006f * p;
                    c.Pos = c.InitialWorldCenter + c.TensionDir * (crack + jitter);
                    c.Rot = Quaternion.AngleAxis(p * 4.5f * ((i & 1) == 0 ? 1f : -1f), Vector3.Cross(c.TensionDir, Vector3.up).normalized);
                    c.Root.transform.SetPositionAndRotation(c.Pos, c.Rot);
                }
                if (dt > 0f && sparkHost != null && sh.Chunks.Count > 0)
                {
                    var mid = sh.Chunks[sh.Chunks.Count / 2];
                    mid.SparkAccum += dt * 45f;
                    while (mid.SparkAccum >= 1f)
                    {
                        mid.SparkAccum -= 1f;
                        sparkHost.SpawnBurstSparks(mid.Pos, Vector3.up, mid.TensionDir, 1, 0.65f);
                    }
                }
                UpdateShatterBlocks(sh, flashIntensity: 0.45f + p * 0.55f);
                return;
            }

            // Transition burst sparks the exact instant ARRIVEDERCI detonates!
            if (!sh.BurstTriggered)
            {
                sh.BurstTriggered = true;
                sh.OnBurst?.Invoke();
                if (sparkHost != null)
                {
                    for (int i = 0; i < sh.Chunks.Count; i++)
                        sparkHost.SpawnBurstSparks(sh.Chunks[i].Pos, Vector3.up, sh.Chunks[i].TensionDir, 2, 0.72f);
                }
            }

            // Phase 2: Full 3D ballistic flight, tumbling rotation, and exact support-point bounces on Fuyuki ground!
            const float gravity = 14.5f;
            for (int i = 0; i < sh.Chunks.Count; i++)
            {
                var c = sh.Chunks[i];
                if (c.Settled) continue;

                c.Vel.y -= gravity * dt;
                c.Pos += c.Vel * dt;
                c.Rot = Quaternion.Euler(c.AngVel * dt) * c.Rot;

                // Exact rotated lowest point from 26-direction convex support hull (zero sinking into stone tiles!)
                float minLocalY = -0.10f;
                if (c.SupportPoints != null && c.SupportPoints.Length > 0)
                {
                    minLocalY = float.MaxValue;
                    for (int k = 0; k < c.SupportPoints.Length; k++)
                    {
                        float py = (c.Rot * c.SupportPoints[k]).y;
                        if (py < minLocalY) minLocalY = py;
                    }
                }

                float groundY = WorldScale.GroundY(c.Pos.x, c.Pos.z) + 0.015f;
                float minCenterY = groundY - minLocalY;
                if (c.Pos.y <= minCenterY)
                {
                    c.Pos.y = minCenterY;
                    if (c.Bounces < 2 && Mathf.Abs(c.Vel.y) > 1.15f)
                    {
                        c.Vel.y = -c.Vel.y * 0.34f;
                        c.Vel.x *= 0.58f;
                        c.Vel.z *= 0.58f;
                        c.AngVel *= 0.52f;
                        c.Bounces++;
                        if (sparkHost != null && c.Bounces == 1)
                            sparkHost.SpawnBurstSparks(new Vector3(c.Pos.x, groundY + 0.04f, c.Pos.z), Vector3.up, c.Vel.normalized, 2, 0.52f);
                    }
                    else
                    {
                        c.Vel.y = 0f;
                        float damp = Mathf.Exp(-9.5f * dt);
                        c.Vel.x *= damp;
                        c.Vel.z *= damp;
                        c.AngVel *= damp;
                        if (c.Vel.sqrMagnitude < 0.015f && c.AngVel.sqrMagnitude < 25f)
                            c.Settled = true;
                    }
                }
                else if (sparkHost != null && sh.Elapsed < sh.TensionDur + 0.45f)
                {
                    c.SparkAccum += dt * 14f;
                    if (c.SparkAccum >= 1f)
                    {
                        c.SparkAccum -= 1f;
                        sparkHost.SpawnBurstSparks(c.Pos, Vector3.up, -c.Vel.normalized, 1, 0.44f);
                    }
                }

                c.Root.transform.SetPositionAndRotation(c.Pos, c.Rot);
            }

            float postBurstFade = Mathf.Clamp01(1f - (sh.Elapsed - sh.TensionDur) * 1.4f);
            UpdateShatterBlocks(sh, flashIntensity: 0.22f + postBurstFade * 0.55f);
        }

        void UpdateShatterBlocks(ShatterInstance sh, float flashIntensity)
        {
            sh.CapBlock.SetFloat(IdPhase, sh.Phase);
            sh.CapBlock.SetFloat(IdGlowIntensity, 0.72f + flashIntensity * 0.45f);
            sh.MetalBlock.SetFloat(IdSliderU, 0.5f);
            sh.MetalBlock.SetFloat(IdFlashIntensity, flashIntensity * 0.45f);
            sh.MetalBlock.SetFloat(IdAlpha, 1f);
            sh.TapeBlock.SetFloat(IdAlpha, 1f);
            sh.TapeBlock.SetFloat(IdPhase, sh.Phase);

            for (int i = 0; i < sh.Chunks.Count; i++)
            {
                var c = sh.Chunks[i];
                for (int k = 0; k < c.CapRenderers.Count; k++) c.CapRenderers[k].SetPropertyBlock(sh.CapBlock);
                for (int k = 0; k < c.MetalRenderers.Count; k++) c.MetalRenderers[k].SetPropertyBlock(sh.MetalBlock);
                for (int k = 0; k < c.TapeRenderers.Count; k++) c.TapeRenderers[k].SetPropertyBlock(sh.TapeBlock);
            }
        }

        public void SetShatterVisible(BodyZipperHandle handle, bool visible)
        {
            if (!handle.IsValid) return;
            for (int i = 0; i < shatters.Count; i++)
            {
                if (shatters[i].Id == handle.Id)
                {
                    if (shatters[i].Root != null && shatters[i].Root.activeSelf != visible)
                        shatters[i].Root.SetActive(visible);
                    return;
                }
            }
        }

        public void RemoveShatter(BodyZipperHandle handle)
        {
            if (!handle.IsValid) return;
            for (int i = shatters.Count - 1; i >= 0; i--)
            {
                if (shatters[i].Id == handle.Id)
                {
                    DisposeShatter(shatters[i]);
                    shatters.RemoveAt(i);
                    return;
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < slashes.Count; i++) DisposeSlash(slashes[i]);
            slashes.Clear();
            for (int i = 0; i < splits.Count; i++) DisposeSplit(splits[i]);
            splits.Clear();
            for (int i = 0; i < shatters.Count; i++) DisposeShatter(shatters[i]);
            shatters.Clear();
        }

        public void Dispose() => Clear();

        BodySplitInstance FindSplit(BodyZipperHandle h)
        {
            if (!h.IsValid) return null;
            for (int i = 0; i < splits.Count; i++)
                if (splits[i].Id == h.Id) return splits[i];
            return null;
        }

        BodySlashInstance CreateSurfaceDrapedZipper(
            Transform targetRoot,
            MeshBisector.BakedBodySurface surface,
            Vector3 worldStart,
            Vector3 worldEnd,
            Vector3 frontDir,
            float openFrontU,
            float maxHalfWidth,
            float toothScale,
            float extraClearance)
        {
            const int sampleCount = 24;
            var guide = new Vector3[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                guide[i] = Vector3.Lerp(worldStart, worldEnd, i / (float)(sampleCount - 1));

            var hitPos = new List<Vector3>(sampleCount);
            var hitNrm = new List<Vector3>(sampleCount);
            if (!MeshBisector.ProjectCurveOntoSurface(surface, guide, -frontDir, hitPos, hitNrm))
                return null;

            int cnt = hitPos.Count;
            var depths = new float[cnt];
            for (int i = 0; i < cnt; i++) depths[i] = Vector3.Dot(hitPos[i], frontDir);

            var hullIdx = new List<int>(cnt);
            for (int i = 0; i < cnt; i++)
            {
                while (hullIdx.Count >= 2)
                {
                    int i0 = hullIdx[hullIdx.Count - 2], i1 = hullIdx[hullIdx.Count - 1];
                    float slopePrev = (depths[i1] - depths[i0]) / (i1 - i0);
                    float slopeNew = (depths[i] - depths[i1]) / (i - i1);
                    if (slopeNew >= slopePrev) hullIdx.RemoveAt(hullIdx.Count - 1);
                    else break;
                }
                hullIdx.Add(i);
            }
            for (int h = 0; h + 1 < hullIdx.Count; h++)
            {
                int a = hullIdx[h], b = hullIdx[h + 1];
                for (int i = a + 1; i < b; i++)
                {
                    float lift = Mathf.Lerp(depths[a], depths[b], (i - a) / (float)(b - a)) - depths[i];
                    if (lift > 0f) hitPos[i] += frontDir * lift;
                }
            }

            var smoothPos = new Vector3[cnt];
            for (int pass = 0; pass < 2; pass++)
            {
                smoothPos[0] = hitPos[0];
                smoothPos[cnt - 1] = hitPos[cnt - 1];
                for (int i = 1; i < cnt - 1; i++)
                {
                    Vector3 avg = hitPos[i - 1] * 0.25f + hitPos[i] * 0.50f + hitPos[i + 1] * 0.25f;
                    float sink = Vector3.Dot(avg - hitPos[i], frontDir);
                    if (sink < 0f) avg -= frontDir * sink;
                    smoothPos[i] = avg;
                }
                for (int i = 0; i < cnt; i++) hitPos[i] = smoothPos[i];
            }

            Vector3 anchor = hitPos[cnt / 2];
            var go = new GameObject($"BrunoBodyZipper_{nextId}");
            if (parentRoot != null) go.transform.SetParent(parentRoot, false);
            go.transform.SetPositionAndRotation(anchor, Quaternion.identity);

            var inst = new BodySlashInstance
            {
                Id = nextId++,
                Root = go,
                FollowTarget = targetRoot,
                LocalOffset = targetRoot.InverseTransformPoint(anchor),
                LocalRot = Quaternion.Inverse(targetRoot.rotation),
                MaxHalfWidth = maxHalfWidth,
                ToothScale = toothScale,
                TapeWidth = 0.082f,
                OpenFrontU = Mathf.Clamp(openFrontU, 0.08f, 0.94f),
                Alpha = 1f,
                OutClearance = extraClearance,
            };

            float arc = 0f;
            for (int i = 0; i < cnt; i++)
            {
                Vector3 p = hitPos[i] - anchor;
                if (i > 0) arc += Vector3.Distance(hitPos[i - 1], hitPos[i]);
                Vector3 tan = i == 0 ? (hitPos[1] - hitPos[0])
                    : i == cnt - 1 ? (hitPos[cnt - 1] - hitPos[cnt - 2])
                    : (hitPos[i + 1] - hitPos[i - 1]);
                tan = tan.sqrMagnitude > 1e-6f ? tan.normalized : Vector3.right;
                Vector3 outN = (hitNrm[i] - tan * Vector3.Dot(hitNrm[i], tan)).normalized;
                if (outN.sqrMagnitude < 1e-5f) outN = frontDir;
                inst.Spine.Add(new SlashSample { Pos = p, OutNormal = outN, Tangent = tan, SideAxis = Vector3.Cross(outN, tan).normalized, ArcM = arc });
            }
            float invArc = 1f / Mathf.Max(0.05f, arc);
            for (int i = 0; i < cnt; i++) inst.Spine[i].U = inst.Spine[i].ArcM * invArc;

            inst.VoidMesh = new Mesh { name = "BrunoBodySlashVoid", hideFlags = HideFlags.DontSave };
            inst.TapeMesh = new Mesh { name = "BrunoBodySlashTape", hideFlags = HideFlags.DontSave };
            inst.TeethMesh = new Mesh { name = "BrunoBodySlashTeeth", hideFlags = HideFlags.DontSave };
            inst.VoidMesh.MarkDynamic();
            inst.TapeMesh.MarkDynamic();
            inst.TeethMesh.MarkDynamic();

            inst.VoidRenderer = CreateChildRenderer(go.transform, "Void", inst.VoidMesh, BrunoZipperVfx.SharedVoidMat);
            inst.TapeRenderer = CreateChildRenderer(go.transform, "Tape", inst.TapeMesh, BrunoZipperVfx.SharedTapeMat);
            inst.TeethRenderer = CreateChildRenderer(go.transform, "Teeth", inst.TeethMesh, BrunoZipperVfx.SharedMetalMat);
            inst.SliderRenderer = CreateChildRenderer(go.transform, "Slider", BrunoZipperVfx.SharedSliderMesh, BrunoZipperVfx.SharedMetalMat);
            inst.SliderTr = inst.SliderRenderer.transform;
            inst.BottomStopRenderer = CreateChildRenderer(go.transform, "BottomStop", BrunoZipperVfx.SharedBottomStopMesh, BrunoZipperVfx.SharedMetalMat);
            inst.BottomStopTr = inst.BottomStopRenderer.transform;
            inst.TopStopRenderer = CreateChildRenderer(go.transform, "TopStop", BrunoZipperVfx.SharedTopStopMesh, BrunoZipperVfx.SharedMetalMat);
            inst.TopStopTr = inst.TopStopRenderer.transform;

            RebuildSlashMeshes(inst);
            return inst;
        }

        BodySplitInstance CreateSplitInstance(
            Renderer[] renderers, Renderer skipRenderer,
            float zipAroundDur, float splitOpenDur, float holdDur, float closeDur, bool autoRejoin, bool manageSourceRenderers = true)
        {
            var root = new GameObject($"BrunoBodySplit_{nextId}");
            if (parentRoot != null) root.transform.SetParent(parentRoot, false);

            var hidden = new List<Renderer>(manageSourceRenderers ? renderers.Length : 0);
            var saved = new List<bool>(manageSourceRenderers ? renderers.Length : 0);
            if (manageSourceRenderers) for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r == skipRenderer) continue;
                hidden.Add(r);
                saved.Add(r.enabled);
                r.enabled = false;
            }

            return new BodySplitInstance
            {
                Id = nextId++,
                Root = root,
                HiddenSourceRenderers = hidden.Count > 0 ? hidden.ToArray() : null,
                SavedEnabledStates = saved.Count > 0 ? saved.ToArray() : null,
                ZipAroundDur = zipAroundDur,
                SplitOpenDur = splitOpenDur,
                HoldDur = holdDur,
                CloseDur = closeDur,
                AutoRejoin = autoRejoin,
            };
        }

        static SplitSegment AddSegmentFromParts(BodySplitInstance inst, string name, Vector3 origin, Quaternion baseRot, List<MeshBisector.BisectPart> parts)
        {
            var go = new GameObject(name);
            go.transform.SetParent(inst.Root.transform, false);
            go.transform.localPosition = origin;
            go.transform.localRotation = baseRot;
            var seg = new SplitSegment { Root = go, BaseOrigin = origin, BaseRot = baseRot };

            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.Mesh == null) continue;
                var child = new GameObject($"Part_{i}");
                child.transform.SetParent(go.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Materials;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                seg.OwnedMeshes.Add(p.Mesh);
                if (p.UsesCutMaterial) seg.CapRenderers.Add(mr);
            }
            inst.Segments.Add(seg);
            return seg;
        }

        void AttachZipperSeamToSegments(
            BodySplitInstance inst,
            int negSegIdx, int posSegIdx,
            SplitSegment negSeg, SplitSegment posSeg,
            List<List<Vector3>> rawLoops,
            Vector3 planeOrigin, Vector3 planeNormal, Vector3 loopPlaneNormal, Vector3 frontDir, Vector3 slideDir,
            float maxGapM, float maxSlideM, float maxTiltDeg, float toothScale)
        {
            var resampledLoops = new List<List<Vector3>>(rawLoops.Count);
            for (int i = 0; i < rawLoops.Count; i++)
            {
                float perim = LoopPerimeter(rawLoops[i]);
                if (i > 0 && perim < 0.24f) continue;
                if (perim < 0.14f) continue;
                int targetPts = Mathf.Clamp(Mathf.RoundToInt(perim / 0.026f), 20, 68);
                var clean = ResampleClosedLoop(rawLoops[i], targetPts, smoothPasses: 2);
                if (clean.Count >= 8) resampledLoops.Add(clean);
            }
            if (resampledLoops.Count == 0) return;

            var mainLoop = resampledLoops[0];
            int startIdx = FindFrontLoopIndex(mainLoop, loopPlaneNormal, Quaternion.AngleAxis(-45f, Vector3.up) * frontDir);
            if (startIdx > 0)
            {
                var rotated = new List<Vector3>(mainLoop.Count);
                for (int k = 0; k < mainLoop.Count; k++) rotated.Add(mainLoop[(startIdx + k) % mainLoop.Count]);
                resampledLoops[0] = rotated;
                mainLoop = rotated;
            }

            Vector3 negLocalShift = Quaternion.Inverse(negSeg.BaseRot) * (planeOrigin - negSeg.BaseOrigin);
            Vector3 posLocalShift = Quaternion.Inverse(posSeg.BaseRot) * (planeOrigin - posSeg.BaseOrigin);

            var negTeeth = new Mesh { name = $"SplitZipTeethNeg_{negSegIdx}", hideFlags = HideFlags.DontSave };
            var negTape = new Mesh { name = $"SplitZipTapeNeg_{negSegIdx}", hideFlags = HideFlags.DontSave };
            BuildSplitHalfRim(resampledLoops, negLocalShift, loopPlaneNormal, sideSign: -1f, toothScale, 0.072f * toothScale, negTeeth, negTape);
            negSeg.OwnedMeshes.Add(negTeeth);
            negSeg.OwnedMeshes.Add(negTape);
            negSeg.TapeRenderers.Add(CreateChildRenderer(negSeg.Root.transform, $"ZipTape_{posSegIdx}", negTape, BrunoZipperVfx.SharedTapeMat));
            negSeg.MetalRenderers.Add(CreateChildRenderer(negSeg.Root.transform, $"ZipTeeth_{posSegIdx}", negTeeth, BrunoZipperVfx.SharedMetalMat));

            var posTeeth = new Mesh { name = $"SplitZipTeethPos_{posSegIdx}", hideFlags = HideFlags.DontSave };
            var posTape = new Mesh { name = $"SplitZipTapePos_{posSegIdx}", hideFlags = HideFlags.DontSave };
            BuildSplitHalfRim(resampledLoops, posLocalShift, loopPlaneNormal, sideSign: +1f, toothScale, 0.072f * toothScale, posTeeth, posTape);
            posSeg.OwnedMeshes.Add(posTeeth);
            posSeg.OwnedMeshes.Add(posTape);
            posSeg.TapeRenderers.Add(CreateChildRenderer(posSeg.Root.transform, $"ZipTape_{negSegIdx}", posTape, BrunoZipperVfx.SharedTapeMat));
            posSeg.MetalRenderers.Add(CreateChildRenderer(posSeg.Root.transform, $"ZipTeeth_{negSegIdx}", posTeeth, BrunoZipperVfx.SharedMetalMat));

            var sliderMr = CreateChildRenderer(posSeg.Root.transform, $"SplitSlider_{negSegIdx}", BrunoZipperVfx.SharedSliderMesh, BrunoZipperVfx.SharedMetalMat);
            sliderMr.transform.localScale = Vector3.one * (toothScale * 0.90f);
            posSeg.MetalRenderers.Add(sliderMr);

            var bridgeMesh = new Mesh { name = $"SplitBridge_{negSegIdx}_{posSegIdx}", hideFlags = HideFlags.DontSave };
            bridgeMesh.MarkDynamic();
            var bridgeMr = CreateChildRenderer(inst.Root.transform, $"SplitBridge_{negSegIdx}_{posSegIdx}", bridgeMesh, EnsureBridgeMaterial());

            Vector3 flatSlide = Vector3.ProjectOnPlane(slideDir, planeNormal);
            if (flatSlide.sqrMagnitude < 1e-4f) flatSlide = Vector3.Cross(planeNormal, Vector3.forward);
            flatSlide.Normalize();

            inst.Seams.Add(new SplitSeam
            {
                PlaneOrigin = planeOrigin,
                PlaneNormal = planeNormal,
                LoopPlaneNormal = loopPlaneNormal,
                SplitSlideDir = flatSlide,
                MaxGapM = maxGapM,
                MaxSlideM = maxSlideM,
                MaxTiltDeg = maxTiltDeg,
                ToothScale = toothScale,
                PrimaryLoop = mainLoop,
                NegSegIdx = negSegIdx,
                PosSegIdx = posSegIdx,
                SliderTr = sliderMr.transform,
                SliderRenderer = sliderMr,
                BridgeMesh = bridgeMesh,
                BridgeRenderer = bridgeMr,
            });
        }

        void ApplySplitState(BodySplitInstance sp, float zip01, float gap01, float dt)
        {
            for (int i = 0; i < sp.Segments.Count; i++)
            {
                sp.Segments[i].OffsetPos = Vector3.zero;
                sp.Segments[i].OffsetRot = Quaternion.identity;
            }

            float hoverBob = gap01 > 0.05f ? Mathf.Sin(sp.Phase * 4.2f) * 0.018f * gap01 : 0f;
            for (int s = 0; s < sp.Seams.Count; s++)
            {
                var seam = sp.Seams[s];
                Vector3 deltaPos = seam.PlaneNormal * (seam.MaxGapM * gap01 + hoverBob)
                    + seam.SplitSlideDir * (seam.MaxSlideM * gap01);
                Vector3 tiltAxis = Vector3.Cross(seam.PlaneNormal, seam.SplitSlideDir);
                if (tiltAxis.sqrMagnitude < 1e-4f) tiltAxis = Vector3.forward;
                Quaternion deltaRot = Quaternion.AngleAxis(seam.MaxTiltDeg * gap01, tiltAxis.normalized);

                for (int segIdx = seam.PosSegIdx; segIdx < sp.Segments.Count; segIdx++)
                {
                    var seg = sp.Segments[segIdx];
                    seg.OffsetPos += deltaPos;
                    seg.OffsetRot = deltaRot * seg.OffsetRot;
                }
            }

            for (int i = 0; i < sp.Segments.Count; i++)
            {
                var segTr = sp.Segments[i].Root.transform;
                segTr.localPosition = sp.Segments[i].BaseOrigin + sp.Segments[i].OffsetPos;
                segTr.localRotation = sp.Segments[i].OffsetRot * sp.Segments[i].BaseRot;
            }

            float activeMotion = (zip01 > 0.02f && zip01 < 0.98f) || (gap01 > 0.02f && gap01 < 0.98f) ? 1f : 0.2f;
            for (int s = 0; s < sp.Seams.Count; s++)
            {
                var seam = sp.Seams[s];
                if (seam.PrimaryLoop == null || seam.PrimaryLoop.Count < 4) continue;

                float sliderU = Mathf.Lerp(0.02f, 0.86f, zip01);
                SampleClosedLoop(seam.PrimaryLoop, sliderU, seam.LoopPlaneNormal, out var lPos, out var lTan, out var lOut);
                var posSeg = sp.Segments[seam.PosSegIdx];
                Vector3 posLocalShift = Quaternion.Inverse(posSeg.BaseRot) * (seam.PlaneOrigin - posSeg.BaseOrigin);
                seam.SliderTr.localPosition = posLocalShift + lPos + lOut * (0.015f * seam.ToothScale);
                seam.SliderTr.localRotation = Quaternion.LookRotation(lTan, lOut) * Quaternion.Euler(14f + activeMotion * 8f, 0f, 0f);

                if (dt > 0f && sparkHost != null && activeMotion > 0.5f)
                {
                    sp.SparkAccum += dt * 32f;
                    while (sp.SparkAccum >= 1f)
                    {
                        sp.SparkAccum -= 1f;
                        sparkHost.SpawnBurstSparks(seam.SliderTr.position, seam.SliderTr.up, seam.SliderTr.forward, 1, seam.ToothScale * 1.05f);
                    }
                }

                RebuildSplitBridgeMesh(sp, seam, gap01);
            }

            sp.CapBlock.SetFloat(IdPhase, sp.Phase);
            sp.CapBlock.SetFloat(IdGlowIntensity, 0.65f + gap01 * 0.50f);
            sp.MetalBlock.SetFloat(IdSliderU, Mathf.Lerp(0.02f, 0.86f, zip01));
            sp.MetalBlock.SetFloat(IdFlashIntensity, 0.20f + activeMotion * 0.30f);
            sp.MetalBlock.SetFloat(IdAlpha, 1f);
            sp.TapeBlock.SetFloat(IdAlpha, 1f);
            sp.TapeBlock.SetFloat(IdPhase, sp.Phase);
            sp.BridgeBlock.SetFloat(IdAlpha, Mathf.Clamp01(gap01 * 1.15f));
            sp.BridgeBlock.SetFloat(IdFlashIntensity, 0.55f + 0.25f * Mathf.Sin(sp.Phase * 12f));
            sp.BridgeBlock.SetColor(IdSparkGoldColor, new Color(0.28f, 0.92f, 2.65f, 1f));

            for (int i = 0; i < sp.Segments.Count; i++)
            {
                var seg = sp.Segments[i];
                for (int k = 0; k < seg.CapRenderers.Count; k++) seg.CapRenderers[k].SetPropertyBlock(sp.CapBlock);
                for (int k = 0; k < seg.MetalRenderers.Count; k++) seg.MetalRenderers[k].SetPropertyBlock(sp.MetalBlock);
                for (int k = 0; k < seg.TapeRenderers.Count; k++) seg.TapeRenderers[k].SetPropertyBlock(sp.TapeBlock);
            }
            for (int s = 0; s < sp.Seams.Count; s++)
                sp.Seams[s].BridgeRenderer.SetPropertyBlock(sp.BridgeBlock);
        }

        static MeshRenderer CreateChildRenderer(Transform parent, string name, Mesh mesh, Material mat)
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

        static void DestroySafe(UnityEngine.Object obj) => ViewRuntimeUtils.DestroySafe(obj);

        static void DisposeSlash(BodySlashInstance sl)
        {
            DestroySafe(sl.VoidMesh);
            DestroySafe(sl.TapeMesh);
            DestroySafe(sl.TeethMesh);
            DestroySafe(sl.Root);
        }

        static void DisposeSplit(BodySplitInstance sp)
        {
            if (sp.HiddenSourceRenderers != null)
            {
                for (int i = 0; i < sp.HiddenSourceRenderers.Length; i++)
                    if (sp.HiddenSourceRenderers[i] != null)
                        sp.HiddenSourceRenderers[i].enabled = sp.SavedEnabledStates[i];
            }
            for (int i = 0; i < sp.Segments.Count; i++)
                for (int m = 0; m < sp.Segments[i].OwnedMeshes.Count; m++) DestroySafe(sp.Segments[i].OwnedMeshes[m]);
            for (int s = 0; s < sp.Seams.Count; s++) DestroySafe(sp.Seams[s].BridgeMesh);
            DestroySafe(sp.Root);
        }

        static void DisposeShatter(ShatterInstance sh)
        {
            if (sh.HiddenSourceRenderers != null)
            {
                for (int i = 0; i < sh.HiddenSourceRenderers.Length; i++)
                    if (sh.HiddenSourceRenderers[i] != null)
                        sh.HiddenSourceRenderers[i].enabled = sh.SavedEnabledStates[i];
            }
            for (int i = 0; i < sh.Chunks.Count; i++)
                for (int m = 0; m < sh.Chunks[i].OwnedMeshes.Count; m++) DestroySafe(sh.Chunks[i].OwnedMeshes[m]);
            DestroySafe(sh.Root);
        }
    }
}
