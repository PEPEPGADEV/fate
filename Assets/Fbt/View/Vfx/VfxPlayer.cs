using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    /// <summary>
    /// Plays imported Source 2 effects: steps every playing <see cref="ParticleSystem"/> each frame and,
    /// per camera, turns their spritecard renderers into draws that <see cref="VfxRenderFeature"/> issues
    /// after the transparents. Effects simulate in Source space (game units, Z up); Unity (x, y, z) =
    /// Source (x, z, y) * <see cref="WorldScale.MetersPerUnit"/>, the same mapping as simulation XY → Unity XZ.
    /// </summary>
    public sealed class VfxPlayer : MonoBehaviour
    {
        /// <summary>A playing effect. Stop() starts its end cap; it is removed once finished.</summary>
        public sealed class Effect
        {
            /// <summary>The root system, for tools that inspect or toggle its children.</summary>
            public readonly ParticleSystem System;
            internal bool Destroyed;
            internal Num.Vector3 BoundsMin, BoundsMax;
            internal bool HasBounds;
            internal Effect(ParticleSystem system) { System = system; }

            public bool IsAlive => !Destroyed;

            /// <summary>Moves a control point; the model bound to it stays.</summary>
            public void SetControlPoint(int index, Vector3 position, Quaternion rotation)
            {
                var cp = ToControlPoint(position, rotation);
                var old = System.ControlPoint(index);
                cp.Model = old.Model;
                cp.ModelObject = old.ModelObject;
                System.SetControlPoint(index, cp);
            }

            /// <summary>
            /// Binds a model prefab to a control point, as Dota binds the entity there (C_OP_RenderModels
            /// model input). <paramref name="liveInstance"/>, a scene instance of that prefab, also feeds its
            /// scale and playing clip (C_INIT_RadiusFromCPObject, C_INIT_InitialSequenceFromModel).
            /// </summary>
            public void SetControlPointModel(int index, GameObject modelPrefab, GameObject liveInstance = null)
            {
                var cp = System.ControlPoint(index);
                var model = modelPrefab != null ? VfxLibrary.ModelOf(modelPrefab) : null;
                cp.Model = model;
                cp.ModelObject = model != null && liveInstance != null ? new SceneModelObject(model, liveInstance) : null;
                System.SetControlPoint(index, cp);
            }

            public void Stop() => System.EndCap();
            public void Destroy() => Destroyed = true;
        }

        /// <summary>One draw of one renderer, issued by the render feature in this order.</summary>
        public struct DrawCall
        {
            public Material Material;
            public MaterialPropertyBlock Properties;
            public int VertexCount;
        }

        [SerializeField] Shader spritecardShader;
        [SerializeField] Shader modelShader;

        static VfxPlayer instance;
        VfxModelDrawer modelDrawer;
        readonly RenderContext modelContext = new RenderContext();
        readonly List<Effect> effects = new List<Effect>();
        readonly RenderContext context = new RenderContext();
        readonly Dictionary<(Camera, ParticleSystem, SpriteCard), Slot> slots = new Dictionary<(Camera, ParticleSystem, SpriteCard), Slot>();
        readonly Dictionary<(int, int, int, int, int, int), Material> materials = new Dictionary<(int, int, int, int, int, int), Material>();
        readonly List<DrawCall> draws = new List<DrawCall>();
        readonly List<(float distance, Effect effect)> order = new List<(float, Effect)>();
        readonly List<CardInstance> cards = new List<CardInstance>();
        readonly List<TrailInstance> trails = new List<TrailInstance>();
        readonly List<RopeVertex> ropes = new List<RopeVertex>();
        Texture2D sheetTexture;
        int sheetVersion = -1;
        int seed = 1;

        /// <summary>Per camera, system and renderer: its records buffer, properties and uniforms.</summary>
        sealed class Slot
        {
            public GraphicsBuffer Buffer;
            public readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
            public readonly SpritecardUniforms Uniforms = new SpritecardUniforms();
        }

        /// <summary>Preview controls: effect time runs at this rate; paused effects stand still but draw.</summary>
        public static float TimeScale = 1f;
        public static bool Paused;
        static bool stepOnce;

        /// <summary>While paused, advances every effect by one 60 Hz frame.</summary>
        public static void StepFrame() => stepOnce = true;

        /// <summary>Whether a live effect feathers against the scene depth or refracts the scene colour (the feature then asks URP for them).</summary>
        public static bool WantsSceneDepth { get; private set; }
        public static bool WantsSceneColor { get; private set; }

        void Awake()
        {
            instance = this;
            if (spritecardShader == null) spritecardShader = Shader.Find("Fbt/ParticleSpritecard");
            if (modelShader == null) modelShader = Shader.Find("Fbt/ParticleModel");
            context.SheetOf = VfxLibrary.Sheet;
            modelDrawer = new VfxModelDrawer(transform, modelShader);
        }

        void OnDestroy()
        {
            foreach (var slot in slots.Values) slot.Buffer?.Release();
            slots.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>
        /// Starts an effect with CP0 at <paramref name="position"/>. Other control points stay at the
        /// world origin, as in Dota, until the caller sets them like the addon's Lua does.
        /// </summary>
        public static Effect Play(string path, Vector3 position, Quaternion rotation)
        {
            if (instance == null) { Debug.LogWarning("VFX: no VfxPlayer in the scene"); return null; }
            var def = VfxLibrary.Definition(path);
            if (def == null) return null;
            var effect = new Effect(new ParticleSystem(def, instance.seed++));
            effect.System.SetControlPoint(0, ToControlPoint(position, rotation));
            instance.effects.Add(effect);
            return effect;
        }

        /// <summary>A control point holding raw Source numbers (not a position), as Lua's SetParticleControl(i, Vector(a, b, c)).</summary>
        public static void SetControlPointValue(Effect effect, int index, Vector3 sourceValue) =>
            effect.System.SetControlPoint(index, ControlPoint.At(new Num.Vector3(sourceValue.x, sourceValue.y, sourceValue.z)));

        public static Num.Vector3 ToSource(Vector3 u) => new Num.Vector3(u.x, u.z, u.y) / WorldScale.MetersPerUnit;

        public static Vector3 ToUnity(Num.Vector3 s) => new Vector3(s.X, s.Z, s.Y) * WorldScale.MetersPerUnit;

        static Num.Vector3 Direction(Vector3 u) => new Num.Vector3(u.x, u.z, u.y);

        static ControlPoint ToControlPoint(Vector3 position, Quaternion rotation)
        {
            var forward = Direction(rotation * Vector3.forward);
            var up = Direction(rotation * Vector3.up);
            return new ControlPoint { Position = ToSource(position), Forward = forward, Up = up, Left = Num.Vector3.Cross(up, forward) };
        }

        void LateUpdate()
        {
            float dt = Paused ? (stepOnce ? 1f / 60f : 0f) : Mathf.Min(Time.deltaTime, 0.1f) * TimeScale;
            stepOnce = false;
            bool depth = false, color = false;
            for (int e = effects.Count - 1; e >= 0; e--)
            {
                var effect = effects[e];
                if (!effect.Destroyed && dt > 0f)
                {
                    effect.System.Step(dt);
                    if (effect.System.IsFinished) effect.Destroyed = true;
                }
                if (effect.Destroyed)
                {
                    Release(effect.System);
                    modelDrawer.Release(effect.System);
                    effects.RemoveAt(e);
                    continue;
                }
                UpdateBounds(effect);
                Wants(effect.System, ref depth, ref color);
                DrawModels(effect);
            }
            WantsSceneDepth = depth;
            WantsSceneColor = color;
        }

        /// <summary>Model renderers draw through scene objects (VRF model scene nodes), placed once a frame.</summary>
        void DrawModels(Effect effect)
        {
            var cam = Camera.main;
            float alpha = 1f;
            bool within = true;
            if (cam != null)
            {
                modelContext.Camera = CameraView(cam);
                alpha = DrawAlpha(effect, modelContext.Camera, out within);
            }
            modelContext.EffectAlpha = alpha;
            modelDrawer.Draw(effect.System, modelContext, within);
        }

        static void Wants(ParticleSystem s, ref bool depth, ref bool color)
        {
            foreach (var r in s.Definition.Renderers)
                if (r is SpriteCard card) { depth |= card.WantsSceneDepth; color |= card.WantsSceneColor; }
            foreach (var child in s.Children) Wants(child, ref depth, ref color);
        }

        /// <summary>The root's particle bounds (VRF CalculateBounds: positions grown by their radii); kept while it has none.</summary>
        // shortcut: only the root system's particles bound the effect, without trail lengths; VRF's world box spans the tree.
        static void UpdateBounds(Effect effect)
        {
            var b = effect.System.Particles;
            if (b.Count == 0) return;
            var pos = b.Vectors(Field.Position);
            var radius = b.Floats(Field.Radius);
            var min = new Num.Vector3(float.MaxValue);
            var max = new Num.Vector3(float.MinValue);
            for (int i = 0; i < b.Count; i++)
            {
                var r = new Num.Vector3(System.Math.Abs(radius[i]));
                min = Num.Vector3.Min(min, pos[i] - r);
                max = Num.Vector3.Max(max, pos[i] + r);
            }
            effect.BoundsMin = min;
            effect.BoundsMax = max;
            effect.HasBounds = true;
        }

        /// <summary>
        /// Builds this frame's draws for <paramref name="camera"/>: effects farthest first by their sort
        /// distance (VRF ParticleSceneNode.GetCameraDistance), each system before its children, renderers
        /// in definition order; screen-space effects last, over the scene.
        /// </summary>
        public static List<DrawCall> Collect(Camera camera)
        {
            if (instance == null) return null;
            return instance.CollectFor(camera);
        }

        List<DrawCall> CollectFor(Camera camera)
        {
            draws.Clear();
            if (spritecardShader == null) return draws;
            var view = CameraView(camera);
            context.Camera = view;
            order.Clear();
            foreach (var effect in effects)
            {
                if (effect.Destroyed || effect.System.Disabled) continue;
                var def = effect.System.Definition;
                var center = (effect.BoundsMin + effect.BoundsMax) * 0.5f;
                var sortPosition = def.SortOverridePositionControlPoint >= 0
                    ? effect.System.ControlPoint(def.SortOverridePositionControlPoint).Position : center;
                float distance = Mathf.Max(0f, Num.Vector3.Distance(sortPosition, view.Location) + def.DepthSortBias);
                // Screen-space effects draw after the scene (VRF's screen-space layer).
                order.Add((def.IsScreenSpaceEffect ? float.NegativeInfinity : distance, effect));
            }
            order.Sort((a, b) => b.distance.CompareTo(a.distance));
            foreach (var (_, effect) in order)
            {
                float alpha = DrawAlpha(effect, view, out bool within);
                if (!within) continue;
                context.EffectAlpha = alpha;
                DrawSystem(camera, effect.System);
            }
            return draws;
        }

        /// <summary>VRF ParticleSceneNode.IsWithinDrawDistance and GetDistanceFade, by the root's settings and bounds.</summary>
        static float DrawAlpha(Effect effect, in RenderView view, out bool within)
        {
            var def = effect.System.Definition;
            within = true;
            if (def.InfiniteBounds || !effect.HasBounds) return 1f;
            var nearest = Num.Vector3.Clamp(view.Location, effect.BoundsMin, effect.BoundsMax);
            float d2 = Num.Vector3.DistanceSquared(nearest, view.Location);
            if (def.MaxDrawDistanceSquared != float.MaxValue && d2 >= def.MaxDrawDistanceSquared) { within = false; return 0f; }
            if (def.StartFadeDistanceSquared == float.MaxValue || d2 <= def.StartFadeDistanceSquared) return 1f;
            return 1f - Mathf.Clamp01((d2 - def.StartFadeDistanceSquared) / (def.MaxDrawDistanceSquared - def.StartFadeDistanceSquared));
        }

        static RenderView CameraView(Camera camera) => new RenderView
        {
            Location = ToSource(camera.transform.position),
            Forward = Direction(camera.transform.forward),
            Right = Direction(camera.transform.right),
            Up = Direction(camera.transform.up),
            ProjectionM22 = camera.projectionMatrix.m11,
            WindowSize = new Num.Vector2(camera.pixelWidth, camera.pixelHeight),
        };

        void DrawSystem(Camera camera, ParticleSystem s)
        {
            if (s.Disabled) return;
            bool screenSpace = s.Definition.IsScreenSpaceEffect;
            context.ScreenSpaceView = screenSpace ? RenderView.ScreenSpace(context.Camera.WindowSize) : (RenderView?)null;
            foreach (var r in s.Definition.Renderers)
                if (r is SpriteCard card && card.Draws(s)) DrawRenderer(camera, s, card);
            foreach (var child in s.Children) DrawSystem(camera, child);
        }

        void DrawRenderer(Camera camera, ParticleSystem s, SpriteCard card)
        {
            if (!slots.TryGetValue((camera, s, card), out var slot)) slots[(camera, s, card)] = slot = new Slot();
            int vertices, variant;
            switch (card)
            {
                case RenderSprites sprites:
                    sprites.Fill(s, context, cards);
                    vertices = Upload(slot, cards) * 6; variant = 1;
                    break;
                case RenderTrails t:
                    t.Fill(s, context, trails);
                    vertices = Upload(slot, trails) * 6; variant = 2;
                    break;
                case RenderRopes r:
                    r.Fill(s, context, ropes);
                    vertices = Upload(slot, ropes) / 4 * 6; variant = 0;
                    break;
                default: return;
            }
            if (vertices == 0) return;
            var u = slot.Uniforms;
            card.Uniforms(s, context, u);
            if (!BindLayers(slot.Properties, card)) return;
            SetUniforms(slot.Properties, u);
            BindView(slot.Properties);
            UploadSheetCache();
            slot.Properties.SetTexture("uSheetCache", sheetTexture);
            slot.Properties.SetFloat("uSheetCacheHeight", sheetTexture.height);
            slot.Properties.SetBuffer("_Records", slot.Buffer);
            draws.Add(new DrawCall { Material = MaterialFor(u, variant), Properties = slot.Properties, VertexCount = vertices });
        }

        static int Upload<T>(Slot slot, List<T> records) where T : struct
        {
            if (records.Count == 0) return 0;
            int stride = Marshal.SizeOf<T>();
            if (slot.Buffer == null || slot.Buffer.count < records.Count || slot.Buffer.stride != stride)
            {
                slot.Buffer?.Release();
                slot.Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(records.Count), stride);
            }
            slot.Buffer.SetData(records);
            return records.Count;
        }

        static readonly string[] layerTextureNames = { "uTexture", "uTextureLayer1", "uTextureLayer2", "uTextureLayer3", "uTextureLayer4" };

        /// <summary>Binds each layer's texture; false when the base texture is missing (nothing to draw).</summary>
        static bool BindLayers(MaterialPropertyBlock p, SpriteCard card)
        {
            for (int l = 0; l < TextureLayer.MaxLayers; l++)
            {
                Texture t = Texture2D.whiteTexture;
                if (l < card.Layers.Length)
                {
                    var layer = card.Layers[l];
                    var found = layer.Gradient != null ? VfxLibrary.Gradient(layer) : VfxLibrary.Texture(layer.Texture).texture;
                    if (found == null && l == 0) return false;
                    if (found != null) t = found;
                }
                p.SetTexture(layerTextureNames[l], t);
            }
            return true;
        }

        void BindView(MaterialPropertyBlock p)
        {
            var view = context.ViewCamera;
            p.SetVector("_VfxCameraPosition", new Vector4(view.Location.X, view.Location.Y, view.Location.Z, 0f));
            p.SetVector("_VfxCameraForward", new Vector4(view.Forward.X, view.Forward.Y, view.Forward.Z, 0f));
            p.SetFloat("_VfxMetersPerUnit", WorldScale.MetersPerUnit);
            bool screenSpace = context.ScreenSpaceView.HasValue;
            p.SetFloat("_VfxScreenSpace", screenSpace ? 1f : 0f);
            if (screenSpace)
            {
                var size = RenderView.ScreenSpaceSize(view.WindowSize);
                // Source screen view: right = -X, up = -Y, looking down -Z (Unity view space looks down -Z too).
                var viewMatrix = new Matrix4x4(new Vector4(-1f, 0f, 0f, 0f), new Vector4(0f, -1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f), new Vector4(0f, 0f, 0f, 1f));
                var projection = Matrix4x4.Ortho(-size.X / 2f, size.X / 2f, -size.Y / 2f, size.Y / 2f, -100f, 100f);
                p.SetMatrix("_VfxScreenViewProj", GL.GetGPUProjectionMatrix(projection, false) * viewMatrix);
            }
        }

        static void SetUniforms(MaterialPropertyBlock p, SpritecardUniforms u)
        {
            static float B(bool b) => b ? 1f : 0f;
            static Vector4 V(Num.Vector2 v) => new Vector4(v.X, v.Y, 0f, 0f);
            static Vector4 V3(Num.Vector3 v) => new Vector4(v.X, v.Y, v.Z, 0f);
            static Vector4 V4(Num.Vector4 v) => new Vector4(v.X, v.Y, v.Z, v.W);
            p.SetFloat("uGammaCorrectVertexColors", B(u.uGammaCorrectVertexColors));
            p.SetFloat("uDepthBias", u.uDepthBias);
            p.SetFloat("uSizeClampAndFade", B(u.uSizeClampAndFade));
            p.SetVector("uSizeBounds", V4(u.uSizeBounds));
            p.SetFloat("uViewAngleFade", B(u.uViewAngleFade));
            p.SetVector("uViewAngleFadeDots", V(u.uViewAngleFadeDots));
            p.SetVector("uCenterOffset", V(u.uCenterOffset));
            p.SetVector("uRopeVMapping", V(u.uRopeVMapping));
            p.SetFloat("uClampV", B(u.uClampV));
            var v4 = new Vector4[TextureLayer.MaxLayers];
            var f = new float[TextureLayer.MaxLayers];
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerUvScaleOffset[l]);
            p.SetVectorArray("uLayerUvScaleOffset", v4);
            p.SetFloatArray("uLayerUvRotation", u.uLayerUvRotation);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesA[l]);
            p.SetVectorArray("uLayerModesA", v4);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesB[l]);
            p.SetVectorArray("uLayerModesB", v4);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerLookup[l]);
            p.SetFloatArray("uLayerLookup", (float[])f.Clone());
            p.SetFloat("uAnyLayerHasSheet", B(u.uAnyLayerHasSheet));
            p.SetFloat("uAlphaReferenceMode", u.uAlphaReferenceMode);
            p.SetFloat("uAlphaRefWindowMode", u.uAlphaRefWindowMode);
            p.SetFloat("uAlphaReference", B(u.uAlphaReference));
            for (int l = 0; l < v4.Length; l++) v4[l] = V(u.uLayerSheet[l]);
            p.SetVectorArray("uLayerSheet", v4);
            p.SetVector("uFrameZoom", V(u.uFrameZoom));
            p.SetFloat("uAnimationRate", u.uAnimationRate);
            p.SetFloat("uAnimateInFps", B(u.uAnimateInFps));
            p.SetFloat("uCropFrames", B(u.uCropFrames));
            p.SetVector("uTrailHeadColorScale", V3(u.uTrailHeadColorScale));
            p.SetVector("uTrailTailColorScale", V3(u.uTrailTailColorScale));

            p.SetFloat("uBlendMode", (int)u.BlendMode);
            p.SetFloat("uOverbrightFactor", u.uOverbrightFactor);
            p.SetFloat("uAddSelfAmount", u.uAddSelfAmount);
            p.SetFloat("uDiffuseAmount", u.uDiffuseAmount);
            p.SetFloat("uSelfIllumAmount", u.uSelfIllumAmount);
            p.SetFloat("uDesaturation", u.uDesaturation);
            p.SetFloat("uBlendFrames", B(u.uBlendFrames));
            p.SetFloat("uMaxLuminanceFrameBlend", B(u.uMaxLuminanceFrameBlend));
            p.SetFloat("uLightingMode", u.uLightingMode);
            p.SetVector("uHsvShift", V3(u.uHsvShift));
            p.SetVector("uAlphaRemap", V(u.uAlphaRemap));
            p.SetVector("uEdgeSoftness", V(u.uEdgeSoftness));
            p.SetFloat("uOutline", B(u.uOutline));
            p.SetVector("uOutlineColor", V4(u.uOutlineColor));
            p.SetVector("uOutlineRanges", V4(u.uOutlineRanges));
            p.SetFloat("uFeathering", B(u.uFeathering));
            p.SetVector("uFeatheringRange", V(u.uFeatheringRange));
            p.SetFloat("uFeatheringFilter", u.uFeatheringFilter);
            p.SetFloat("uFogParticles", B(u.uFogParticles));
            p.SetFloat("uSaturateColor", B(u.uSaturateColor));
            p.SetFloat("uUnsignedBlendAlpha", B(u.uUnsignedBlendAlpha));
            p.SetFloat("uClampLayers", B(u.uClampLayers));
            p.SetVector("uAlphaReferenceOpaque", V(u.uAlphaReferenceOpaque));
            p.SetVector("uAlphaReferenceSoftness", V(u.uAlphaReferenceSoftness));
            p.SetFloat("uRefract", B(u.uRefract));
            p.SetFloat("uRefractAmount", u.uRefractAmount);
            p.SetFloat("uRefractBlurRadius", u.uRefractBlurRadius);
            p.SetFloat("uRefractBlurBox", B(u.uRefractBlurBox));
            p.SetFloat("uRefractSolid", B(u.uRefractSolid));
            p.SetFloat("uLayerCount", u.uLayerCount);
            p.SetFloatArray("uLayerChannels", Floats(u.uLayerChannels));
            p.SetFloatArray("uLayerBlendMode", Floats(u.uLayerBlendMode));
            p.SetFloatArray("uLayerEffectMode", Floats(u.uLayerEffectMode));
            p.SetFloatArray("uLayerBlend", u.uLayerBlend);
            p.SetFloatArray("uLayerDistortion", u.uLayerDistortion);
            p.SetFloatArray("uLayerZoomScale", u.uLayerZoomScale);
            p.SetFloatArray("uLayerRaw", Floats(u.uLayerRaw));
            p.SetFloatArray("uLayerClamp", Floats(u.uLayerClamp));
        }

        static float[] Floats(int[] a) { var f = new float[a.Length]; for (int i = 0; i < a.Length; i++) f[i] = a[i]; return f; }
        static float[] Floats(bool[] a) { var f = new float[a.Length]; for (int i = 0; i < a.Length; i++) f[i] = a[i] ? 1f : 0f; return f; }

        void UploadSheetCache()
        {
            var cache = context.Sheets;
            int height = Mathf.Max(1, cache.Height);
            if (sheetTexture == null || sheetTexture.height != height)
            {
                if (sheetTexture != null) Destroy(sheetTexture);
                sheetTexture = new Texture2D(SheetCache.Columns, height, GraphicsFormat.R16G16B16A16_UNorm, TextureCreationFlags.None)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VFX sheet cache",
                };
                sheetVersion = -1;
            }
            if (sheetVersion == cache.Version || cache.Height == 0) return;
            sheetTexture.SetPixelData(cache.Texels, 0);
            sheetTexture.Apply(false);
            sheetVersion = cache.Version;
        }

        /// <summary>VRF SpritecardStateScope: blend by output mode, depth by the z buffering settings, both faces.</summary>
        Material MaterialFor(SpritecardUniforms u, int variant)
        {
            UnityEngine.Rendering.BlendMode src, dst;
            var op = UnityEngine.Rendering.BlendOp.Add;
            if (u.Opaque) { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.Zero; }
            else if (u.BlendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X) { src = UnityEngine.Rendering.BlendMode.DstColor; dst = UnityEngine.Rendering.BlendMode.SrcColor; }
            else if (u.BlendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN) { src = dst = UnityEngine.Rendering.BlendMode.One; op = UnityEngine.Rendering.BlendOp.Max; }
            else { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; }
            var ztest = !u.DepthTest ? UnityEngine.Rendering.CompareFunction.Always
                : u.ReverseDepthTest ? UnityEngine.Rendering.CompareFunction.Greater : UnityEngine.Rendering.CompareFunction.LessEqual;
            int zwrite = u.Opaque ? 1 : 0;
            var key = ((int)src, (int)dst, (int)op, (int)ztest, zwrite, variant);
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(spritecardShader) { name = "VFX spritecard" };
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_BlendOp", (float)op);
            m.SetFloat("_ZTest", (float)ztest);
            m.SetFloat("_ZWrite", zwrite);
            if (variant == 1) m.EnableKeyword("INSTANCED_CARD");
            else if (variant == 2) m.EnableKeyword("INSTANCED_TRAIL");
            return materials[key] = m;
        }

        void Release(ParticleSystem s)
        {
            var dead = new List<(Camera, ParticleSystem, SpriteCard)>();
            foreach (var kv in slots) if (kv.Key.Item2 == s) dead.Add(kv.Key);
            foreach (var key in dead) { slots[key].Buffer?.Release(); slots.Remove(key); }
            foreach (var child in s.Children) Release(child);
        }
    }
}
