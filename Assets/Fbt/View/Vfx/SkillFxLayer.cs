using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>Cells of the 4x4 sprite atlas of <see cref="SkillFxLayer"/> (the wide impact cross takes the third row).</summary>
    enum SkillFxTile : byte { Star, Dot, Smoke, Flake0, Flake1, Flake2, Flake3, Cross }

    /// <summary>
    /// Effects of one caster, advanced by the caster's own clock: ribbons baked along blade paths, powder flashes,
    /// one batch of small sprites and one flash light. Holds no hero knowledge and allocates nothing while running.
    /// </summary>
    sealed class SkillFxLayer : IDisposable
    {
        /// <summary>Colour over life: a fixed five-stop ramp in linear HDR.</summary>
        public readonly struct Ramp
        {
            public readonly Vector4 C0, C1, C2, C3, C4;

            public Ramp(Color c0, Color c1, Color c2, Color c3, Color c4)
            {
                C0 = c0; C1 = c1; C2 = c2; C3 = c3; C4 = c4;
            }

            /// <summary>An sRGB colour as linear HDR of the given brightness.</summary>
            public static Color Hdr(int rgb, float brightness)
            {
                var c = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f).linear;
                return new Color(c.r * brightness, c.g * brightness, c.b * brightness, 1f);
            }
        }

        public enum Anchor : byte { Hero, World }

        /// <summary>A mesh or quad drawn for <see cref="Life"/> seconds; curves are keyed by seconds of its age.</summary>
        public sealed class Elem
        {
            internal MeshRenderer Renderer;
            internal MeshFilter Filter;
            internal float Age;
            internal bool Quad, Fading;

            public Anchor Anchor;
            public Vector3 Position;
            public Quaternion Rotation;
            /// <summary>Quads only: faces the camera, around <see cref="Axis"/> when it is not zero.</summary>
            public bool FaceCamera;
            public Vector3 Axis;
            public Vector2 SizeFrom, SizeTo;
            public float Life;

            /// <summary>The head of the ribbon follows this blade, runs at <see cref="HeadSpeed"/> m/s, or stands at the end.</summary>
            public BladePathSet.Sweep Sweep;
            public float HeadSpeed;
            /// <summary>World ribbons along +Z: the head runs with the caster, <see cref="HeadAhead"/> metres in front; the tail stays at the start.</summary>
            public bool HeadAtHero;
            /// <summary>A head running at <see cref="HeadSpeed"/> stops at the end of the path instead of dragging the tail out.</summary>
            public bool HeadStops;
            public float HeadAhead;
            internal float HeroHead;
            /// <summary>Sweeps only: the head follows <see cref="PoseClock"/>, not the age. For clips posed by stages that wait for the player.</summary>
            public bool Posed;
            internal float PosedAt;
            /// <summary>Seconds for which the first colour stays before the curves start; not counted in <see cref="Life"/>.</summary>
            public float Hold;
            public float PathLength, TrailLength, Tilt, GrowTo, Intensity, Cover, Seed, FadeIn;
            public Vector3 Pivot;
            public Vector4 ShapeRect, NoiseScale, Chev;
            public Texture Shape, Noise, ChevTex;
            public AnimationCurve AgeCurve, ErodeCurve, AlphaCurve;
            public Ramp Colors;
            public Color HotTint;
        }

        public struct Sprite
        {
            public Vector3 Position, Velocity;
            public Vector2 SizeFrom, SizeTo;
            public float Life, Delay, Drag, Gravity, Roll, Spin, Cover;
            public bool Stretch;
            /// <summary>Moves along with the caster until <see cref="Detach"/>.</summary>
            public bool Carried;
            public SkillFxTile Tile;
            public Color From, To;
            internal float Age;
            internal bool Once, Fading;
        }

        const int MaxSprites = 640;
        const float MaxFlashIntensity = 14f; // matches VfxLightPlayer.MaxUnityIntensity

        static readonly int IdShape = Shader.PropertyToID("_ShapeTex"), IdNoise = Shader.PropertyToID("_NoiseTex"),
            IdChevTex = Shader.PropertyToID("_ChevTex"), IdShapeRect = Shader.PropertyToID("_ShapeRect"),
            IdNoiseScale = Shader.PropertyToID("_NoiseScale"), IdChev = Shader.PropertyToID("_Chev"),
            IdPivot = Shader.PropertyToID("_Pivot"), IdHead = Shader.PropertyToID("_Head"), IdLen = Shader.PropertyToID("_Len"),
            IdAge = Shader.PropertyToID("_Age"), IdErode = Shader.PropertyToID("_Erode"), IdAlpha = Shader.PropertyToID("_Alpha"),
            IdIntensity = Shader.PropertyToID("_Intensity"), IdSeed = Shader.PropertyToID("_Seed"), IdTilt = Shader.PropertyToID("_Tilt"),
            IdGrow = Shader.PropertyToID("_Grow"), IdCover = Shader.PropertyToID("_Cover"), IdPhase = Shader.PropertyToID("_Phase"),
            IdRamp0 = Shader.PropertyToID("_Ramp0"), IdRamp1 = Shader.PropertyToID("_Ramp1"), IdRamp2 = Shader.PropertyToID("_Ramp2"),
            IdRamp3 = Shader.PropertyToID("_Ramp3"), IdRamp4 = Shader.PropertyToID("_Ramp4"), IdHotTint = Shader.PropertyToID("_HotTint");

        static readonly Color DefaultHotTint = new Color(1.0f, 0.88f, 0.58f, 1f);

        static Material ribbonMaterial, fireMaterial;
        static readonly Dictionary<string, Material> spriteMaterials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        readonly Transform root;
        readonly string spriteAtlas;
        readonly MeshRenderer spriteRenderer;
        readonly Mesh spriteMesh;
        Light light;
        MaterialPropertyBlock block;
        readonly List<Elem> elems = new List<Elem>(16);
        readonly Stack<Elem> pool = new Stack<Elem>(16);
        readonly Sprite[] sprites = new Sprite[MaxSprites];
        readonly List<Vector3> verts = new List<Vector3>(MaxSprites * 4);
        readonly List<Vector4> uvs = new List<Vector4>(MaxSprites * 4);
        readonly List<Color> colors = new List<Color>(MaxSprites * 4);
        readonly List<int> indices = new List<int>(MaxSprites * 6);
        int spriteCount;
        Vector3 casterAt;
        float lightAge, lightLife, lightPeak, fade = 1f, fadeSpeed;
        bool lightFading;

        public SkillFxLayer(string name, Transform parent, string spriteAtlas)
        {
            this.spriteAtlas = spriteAtlas;
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            root = go.transform;
            if (parent != null) root.SetParent(parent, false);

            spriteMesh = new Mesh { name = name + " sprites", hideFlags = HideFlags.HideAndDontSave };
            spriteMesh.MarkDynamic();
            spriteMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            spriteRenderer = NewRenderer("Sprites", out var filter);
            filter.sharedMesh = spriteMesh;
            spriteRenderer.sharedMaterial = GetSpriteMaterial(spriteAtlas);
        }

        internal static void PrewarmMaterials(string spriteAtlas = null)
        {
            if (ribbonMaterial == null) ribbonMaterial = NewMaterial("SkillRibbon", "Fbt/SkillRibbon");
            if (fireMaterial == null) fireMaterial = NewMaterial("SkillFire", "Fbt/SkillFire");
            VfxPlayer.EnqueueMaterialWarmup(ribbonMaterial);
            VfxPlayer.EnqueueMaterialWarmup(fireMaterial);
            if (!string.IsNullOrEmpty(spriteAtlas))
                VfxPlayer.EnqueueMaterialWarmup(GetSpriteMaterial(spriteAtlas));
            else
            {
                foreach (var mat in spriteMaterials.Values)
                    VfxPlayer.EnqueueMaterialWarmup(mat);
            }
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref ribbonMaterial);
            ViewRuntimeUtils.DestroySafe(ref fireMaterial);
            foreach (var mat in spriteMaterials.Values)
                ViewRuntimeUtils.DestroySafe(mat);
            spriteMaterials.Clear();
            textures.Clear();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif

        /// <summary>Clip time of a posed skill, set by the owner before <see cref="Step"/>.</summary>
        public float PoseClock;

        /// <summary>
        /// The caster is in a dash and takes her trails along. When false, a trail stays in the air where it was cut as soon as
        /// the blade has drawn it, so walking away or turning does not drag it. Set by the owner before <see cref="Step"/>.
        /// </summary>
        public bool Riding = true;

        public bool IsIdle => elems.Count == 0 && spriteCount == 0 && lightLife <= 0f
            && (spriteRenderer == null || !spriteRenderer.enabled)
            && (light == null || !light.enabled);
        public bool IsValid => root != null && spriteRenderer != null;
        public Transform Root => root;

        public static Texture2D Texture(string path)
        {
            if (!textures.TryGetValue(path, out var tex) || tex == null)
            {
                tex = Resources.Load<Texture2D>("Vfx/" + path);
                if (tex == null) { Debug.LogWarning("Missing skill effect texture: " + path); tex = Texture2D.whiteTexture; }
                textures[path] = tex;
            }
            return tex;
        }

        public Elem Ribbon(Mesh mesh, Anchor anchor, float life, Material customMaterial = null)
        {
            var mat = customMaterial;
            if (mat == null)
            {
                if (ribbonMaterial == null) ribbonMaterial = NewMaterial("SkillRibbon", "Fbt/SkillRibbon");
                mat = ribbonMaterial;
            }
            var e = Rent(mesh, mat, anchor, life);
            e.Quad = false;
            return e;
        }

        public Elem Fire(Anchor anchor, float life)
        {
            if (fireMaterial == null) fireMaterial = NewMaterial("SkillFire", "Fbt/SkillFire");
            var e = Rent(ViewRuntimeUtils.GetUnitQuadXY(), fireMaterial, anchor, life);
            e.Quad = e.FaceCamera = true;
            return e;
        }

        public void Emit(in Sprite sprite)
        {
            if (spriteCount >= MaxSprites) return;
            sprites[spriteCount] = sprite;
            sprites[spriteCount++].Age = -sprite.Delay;
        }

        /// <summary>Drawn by the next <see cref="Step"/> only: for a mark that follows a state of the game, not a clock of its own.</summary>
        public void EmitOnce(in Sprite sprite)
        {
            if (spriteCount >= MaxSprites) return;
            sprites[spriteCount] = sprite;
            sprites[spriteCount].Age = 0f;
            sprites[spriteCount].Life = 1f;
            sprites[spriteCount++].Once = true;
        }

        public void Flash(Vector3 position, Color color, float intensity, float range, float seconds)
        {
            if (root == null) return;
            if (light == null)
            {
                var lightGo = new GameObject("Flash") { hideFlags = HideFlags.HideAndDontSave };
                lightGo.transform.SetParent(root, false);
                light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
            }
            light.transform.position = position;
            light.color = color;
            light.range = range;
            lightPeak = Mathf.Clamp(intensity, 0f, MaxFlashIntensity);
            lightAge = 0f;
            lightLife = seconds;
            lightFading = false;
        }

        /// <summary>Everything drawn on the caster stays where it is: call before she turns, or old trails swing round with her.</summary>
        public void Detach(Vector3 heroPosition, Quaternion heroRotation)
        {
            for (int i = 0; i < spriteCount; i++) sprites[i].Carried = false;
            foreach (var e in elems) Detach(e, heroPosition, heroRotation);
        }

        static void Detach(Elem e, Vector3 heroPosition, Quaternion heroRotation)
        {
            if (e.Anchor != Anchor.Hero) return;
            e.Anchor = Anchor.World;
            e.Position = heroPosition + heroRotation * e.Position;
            e.Axis = heroRotation * e.Axis;
            if (!e.FaceCamera) e.Rotation = heroRotation * e.Rotation; // a quad keeps its roll on the screen
        }

        /// <summary>The blade (or the running head) has passed the whole path.</summary>
        static bool Drawn(Elem e) => e.Sweep != null ? (e.Posed ? e.PosedAt : e.Sweep.start + e.Age) >= e.Sweep.end : e.Quad || e.HeadSpeed <= 0f || e.Age * e.HeadSpeed >= e.PathLength;

        /// <summary>Interrupted cast: everything alive goes out within the given time; what is drawn after this call does not.</summary>
        public void FadeOut(float seconds)
        {
            fadeSpeed = 1f / Mathf.Max(0.01f, seconds);
            foreach (var e in elems) e.Fading = true;
            for (int i = 0; i < spriteCount; i++) sprites[i].Fading = !sprites[i].Once;
            lightFading = true;
        }

        void DropFaded()
        {
            for (int i = elems.Count - 1; i >= 0; i--) if (elems[i].Fading) Return(i);
            for (int i = spriteCount - 1; i >= 0; i--) if (sprites[i].Fading) sprites[i] = sprites[--spriteCount];
            if (lightFading) lightLife = 0f;
            fadeSpeed = 0f;
            fade = 1f;
        }

        /// <param name="dt">Seconds of the caster's clock (0 while the match is paused).</param>
        /// <param name="visible">False while the caster is hidden by fog: nothing is drawn, time still runs.</param>
        public void Step(float dt, Vector3 heroPosition, Quaternion heroRotation, Camera camera, bool visible)
        {
            if (!IsValid) return;
            if (fadeSpeed > 0f)
            {
                fade -= dt * fadeSpeed;
                if (fade <= 0f) DropFaded();
            }
            StepElems(dt, heroPosition, heroRotation, camera, visible);
            StepSprites(dt, Riding ? heroPosition - casterAt : Vector3.zero, camera, visible);
            casterAt = heroPosition;

            if (light != null)
            {
                if (lightLife > 0f)
                {
                    lightAge += dt;
                    float p = lightAge / lightLife;
                    if (p >= 1f) lightLife = 0f;
                    else light.intensity = lightPeak * (lightFading ? fade : 1f) * (1f - p) * (1f - p);
                }
                light.enabled = visible && lightLife > 0f;
            }
            else
            {
                lightLife = 0f;
            }
        }

        public void Clear()
        {
            for (int i = elems.Count - 1; i >= 0; i--) Return(i);
            spriteCount = 0;
            lightLife = fadeSpeed = 0f;
            fade = 1f;
            if (spriteMesh != null) spriteMesh.Clear();
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (light != null) light.enabled = false;
        }

        public void Dispose()
        {
            ViewRuntimeUtils.DestroySafe(spriteMesh);
            if (root != null) ViewRuntimeUtils.DestroySafe(root.gameObject);
        }

        static Shader ResolveSkillShader(string resourceName, string shaderName)
        {
            var sh = Resources.Load<Shader>("Vfx/" + resourceName);
            return sh != null ? sh : ViewRuntimeUtils.ResolveShader(null, shaderName);
        }

        static Material NewMaterial(string resourceName, string shaderName)
        {
            var sh = ResolveSkillShader(resourceName, shaderName);
            if (sh == null) return null;
            return new Material(sh) { name = resourceName, hideFlags = HideFlags.HideAndDontSave };
        }

        static Material GetSpriteMaterial(string atlasPath)
        {
            string key = atlasPath ?? string.Empty;
            if (spriteMaterials.TryGetValue(key, out var mat) && mat != null) return mat;
            var sh = ResolveSkillShader("SkillSprite", "Fbt/SkillSprite");
            if (sh == null) return null;
            mat = new Material(sh) { name = "SkillSprite:" + key, hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = Texture(key);
            spriteMaterials[key] = mat;
            return mat;
        }

        MeshRenderer NewRenderer(string name, out MeshFilter filter)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(root, false);
            filter = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        Elem Rent(Mesh mesh, Material material, Anchor anchor, float life)
        {
            Elem e;
            if (pool.Count > 0) e = pool.Pop();
            else
            {
                e = new Elem();
                e.Renderer = NewRenderer("Fx", out e.Filter);
            }
            e.Filter.sharedMesh = mesh;
            e.Renderer.sharedMaterial = material;
            e.Renderer.enabled = false;
            e.Anchor = anchor; e.Life = life; e.Age = 0f; e.Fading = false;
            e.Position = e.Axis = e.Pivot = Vector3.zero; e.Rotation = Quaternion.identity; e.FaceCamera = false;
            e.SizeFrom = e.SizeTo = Vector2.one;
            e.Sweep = null; e.HeadAtHero = e.HeadStops = false; e.HeroHead = 0f; e.Posed = false; e.PosedAt = e.Hold = 0f; e.HeadSpeed = 0f; e.PathLength = e.TrailLength = 1f; e.Tilt = e.GrowTo = e.FadeIn = 0f;
            e.Intensity = e.Cover = 1f; e.Seed = UnityEngine.Random.value;
            e.ShapeRect = new Vector4(0f, 1f, 0f, 1f); e.NoiseScale = Vector4.one; e.Chev = Vector4.zero;
            e.Shape = Texture2D.whiteTexture; e.Noise = Texture2D.grayTexture; e.ChevTex = Texture2D.blackTexture;
            e.AgeCurve = e.ErodeCurve = e.AlphaCurve = null;
            e.HotTint = DefaultHotTint;
            elems.Add(e);
            return e;
        }

        void Return(int index)
        {
            var e = elems[index];
            elems.RemoveAt(index);
            if (e.Renderer != null) e.Renderer.enabled = false;
            e.Sweep = null;
            if (e.Renderer != null) pool.Push(e);
        }

        void StepElems(float dt, Vector3 heroPosition, Quaternion heroRotation, Camera camera, bool visible)
        {
            for (int i = elems.Count - 1; i >= 0; i--)
            {
                var e = elems[i];
                if (e.Renderer == null) { elems.RemoveAt(i); continue; }
                e.Age += dt;
                if (e.Age >= e.Life + e.Hold) { Return(i); continue; }
                if (e.Posed) e.PosedAt = Mathf.Max(e.PosedAt, PoseClock);
                if (!Riding && Drawn(e)) Detach(e, heroPosition, heroRotation);
                bool canDraw = visible && e.Renderer.sharedMaterial != null;
                e.Renderer.enabled = canDraw;
                if (!canDraw) continue;

                bool onHero = e.Anchor == Anchor.Hero;
                var pos = onHero ? heroPosition + heroRotation * e.Position : e.Position;
                var rot = onHero ? heroRotation * e.Rotation : e.Rotation;
                var tr = e.Renderer.transform;
                if (e.Quad)
                {
                    float p = e.Age / e.Life;
                    var size = Vector2.Lerp(e.SizeFrom, e.SizeTo, 1f - (1f - p) * (1f - p));
                    if (e.FaceCamera && camera != null)
                    {
                        if (e.Axis == Vector3.zero) rot = camera.transform.rotation * e.Rotation;
                        else
                        {
                            var axis = onHero ? heroRotation * e.Axis : e.Axis;
                            var toCamera = camera.transform.position - pos;
                            var forward = Vector3.ProjectOnPlane(-toCamera, axis);
                            var up = Vector3.Cross(-toCamera, axis);
                            rot = forward.sqrMagnitude >= 1e-6f && up.sqrMagnitude >= 1e-6f
                                ? Quaternion.LookRotation(forward, up)
                                : camera.transform.rotation * e.Rotation;
                        }
                    }
                    tr.localScale = new Vector3(size.x, size.y, 1f);
                }
                else tr.localScale = Vector3.one;
                tr.SetPositionAndRotation(pos, rot);
                if (e.HeadAtHero)
                {
                    float ahead = Riding || e.HeroHead <= 0f ? Vector3.Dot(heroPosition - e.Position, e.Rotation * Vector3.forward) + e.HeadAhead : 0f; // walking on does not draw it out
                    e.HeroHead = Mathf.Clamp(Mathf.Max(e.HeroHead, ahead), 0f, e.PathLength);
                    e.TrailLength = Mathf.Max(0.05f, e.HeroHead);
                }
                Apply(e);
            }
        }

        void Apply(Elem e)
        {
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetTexture(IdShape, e.Shape);
            block.SetTexture(IdNoise, e.Noise);
            block.SetTexture(IdChevTex, e.ChevTex);
            block.SetVector(IdRamp0, e.Colors.C0); block.SetVector(IdRamp1, e.Colors.C1); block.SetVector(IdRamp2, e.Colors.C2);
            block.SetVector(IdRamp3, e.Colors.C3); block.SetVector(IdRamp4, e.Colors.C4);
            block.SetVector(IdHotTint, e.HotTint);
            block.SetVector(IdShapeRect, e.ShapeRect);
            block.SetVector(IdNoiseScale, e.NoiseScale);
            block.SetVector(IdChev, e.Chev);
            block.SetVector(IdPivot, new Vector4(e.Pivot.x, e.Pivot.y, e.Pivot.z, e.PathLength));
            block.SetFloat(IdHead, e.HeadAtHero ? e.HeroHead : e.Sweep != null ? e.Sweep.HeadAt(e.Posed ? e.PosedAt : e.Sweep.start + e.Age) : e.HeadSpeed <= 0f ? e.PathLength
                : e.HeadStops ? Mathf.Min(e.PathLength, e.Age * e.HeadSpeed) : e.Age * e.HeadSpeed);
            block.SetFloat(IdLen, e.TrailLength);
            block.SetFloat(IdTilt, e.Tilt);
            float age = Mathf.Max(0f, e.Age - e.Hold);
            block.SetFloat(IdGrow, e.GrowTo * age / e.Life);
            block.SetFloat(IdAge, e.AgeCurve != null ? e.AgeCurve.Evaluate(age) : age / e.Life);
            block.SetFloat(IdErode, e.ErodeCurve != null ? e.ErodeCurve.Evaluate(age) : 0f);
            float alpha = e.AlphaCurve != null ? e.AlphaCurve.Evaluate(age) : 1f;
            if (e.FadeIn > 0f) alpha *= Mathf.Clamp01(e.Age / e.FadeIn);
            block.SetFloat(IdAlpha, e.Fading ? alpha * fade : alpha);
            block.SetFloat(IdIntensity, e.Intensity);
            block.SetFloat(IdCover, e.Cover);
            block.SetFloat(IdSeed, e.Seed);
            block.SetFloat(IdPhase, e.Age);
            e.Renderer.SetPropertyBlock(block);
        }

        void StepSprites(float dt, Vector3 carry, Camera camera, bool visible)
        {
            for (int i = spriteCount - 1; i >= 0; i--)
            {
                ref var s = ref sprites[i];
                if (s.Once) continue;
                if (s.Carried && s.Age > -s.Delay) s.Position += carry; // a new one is already where she is
                s.Age += dt;
                if (s.Age >= s.Life) { sprites[i] = sprites[--spriteCount]; continue; }
                if (s.Age < 0f) continue;
                s.Velocity.y -= s.Gravity * dt;
                if (s.Drag > 0f) s.Velocity *= Mathf.Exp(-s.Drag * dt);
                s.Position += s.Velocity * dt;
                s.Roll += s.Spin * dt;
            }
            if (!visible || camera == null || spriteCount == 0)
            {
                spriteRenderer.enabled = false;
                DropOnce();
                return;
            }
            if (spriteRenderer.sharedMaterial == null)
            {
                spriteRenderer.sharedMaterial = GetSpriteMaterial(spriteAtlas);
                if (spriteRenderer.sharedMaterial == null)
                {
                    spriteRenderer.enabled = false;
                    DropOnce();
                    return;
                }
            }

            verts.Clear(); uvs.Clear(); colors.Clear(); indices.Clear();
            var camPos = camera.transform.position;
            Vector3 camRight = camera.transform.right, camUp = camera.transform.up;
            for (int i = 0; i < spriteCount; i++)
                if (sprites[i].Age >= 0f) AddSprite(ref sprites[i], camPos, camRight, camUp);

            if (verts.Count == 0)
            {
                spriteRenderer.enabled = false;
                DropOnce();
                return;
            }

            spriteMesh.Clear();
            spriteMesh.SetVertices(verts);
            spriteMesh.SetUVs(0, uvs);
            spriteMesh.SetColors(colors);
            spriteMesh.SetTriangles(indices, 0, false);
            spriteMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            spriteRenderer.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            spriteRenderer.enabled = true;
            DropOnce();
        }

        void DropOnce()
        {
            for (int i = spriteCount - 1; i >= 0; i--) if (sprites[i].Once) sprites[i] = sprites[--spriteCount];
        }

        void AddSprite(ref Sprite s, Vector3 camPos, Vector3 camRight, Vector3 camUp)
        {
            float p = s.Age / s.Life;
            var size = Vector2.Lerp(s.SizeFrom, s.SizeTo, p) * 0.5f;
            Vector3 x, y;
            if (s.Stretch && s.Velocity.sqrMagnitude > 0.01f)
            {
                y = s.Velocity.normalized;
                x = Vector3.Cross(camPos - s.Position, y).normalized;
            }
            else
            {
                float sn = Mathf.Sin(s.Roll * Mathf.Deg2Rad), cs = Mathf.Cos(s.Roll * Mathf.Deg2Rad);
                x = camRight * cs + camUp * sn;
                y = camUp * cs - camRight * sn;
            }
            x *= size.x; y *= size.y;

            Rect r = TileRect(s.Tile);
            var color = Color.Lerp(s.From, s.To, p);
            // Brightness travels in the uv: vertex colours may be stored as 8 bits.
            float peak = Mathf.Max(1f, Mathf.Max(color.r, Mathf.Max(color.g, color.b)));
            var packed = new Color(color.r / peak, color.g / peak, color.b / peak, color.a * (1f - p * p * p) * (s.Fading ? fade : 1f));
            int v = verts.Count;
            verts.Add(s.Position - x - y); verts.Add(s.Position + x - y); verts.Add(s.Position + x + y); verts.Add(s.Position - x + y);
            uvs.Add(new Vector4(r.xMin, r.yMin, peak, s.Cover)); uvs.Add(new Vector4(r.xMax, r.yMin, peak, s.Cover));
            uvs.Add(new Vector4(r.xMax, r.yMax, peak, s.Cover)); uvs.Add(new Vector4(r.xMin, r.yMax, peak, s.Cover));
            for (int k = 0; k < 4; k++) colors.Add(packed);
            indices.Add(v); indices.Add(v + 2); indices.Add(v + 1);
            indices.Add(v); indices.Add(v + 3); indices.Add(v + 2);
        }

        static Rect TileRect(SkillFxTile tile)
        {
            if (tile == SkillFxTile.Cross) return new Rect(0f, 0.25f, 1f, 0.25f);
            int i = tile >= SkillFxTile.Flake0 ? 4 + (tile - SkillFxTile.Flake0) : (int)tile;
            return new Rect((i & 3) * 0.25f, 0.75f - (i >> 2) * 0.25f, 0.25f, 0.25f);
        }

        /// <summary>
        /// Band between two edges given in hero space, evenly sampled along its length. Several bands may share one mesh:
        /// each one trails the same head by <paramref name="lag"/> metres.
        /// </summary>
        public static void AddBand(List<Vector3> v, List<Vector2> uv, List<Vector2> uv1, List<int> tris,
            Vector3[] inner, Vector3[] outer, float length, float lag = 0f, float lengthMul = 1f)
        {
            const int across = 4; // enough columns for a straight width on a tightly curved band
            int first = v.Count, n = inner.Length;
            for (int i = 0; i < n; i++)
                for (int c = 0; c <= across; c++)
                {
                    float w = c / (float)across;
                    v.Add(Vector3.Lerp(inner[i], outer[i], w));
                    uv.Add(new Vector2(i / (float)(n - 1) * length, w));
                    uv1.Add(new Vector2(lag, lengthMul));
                }
            for (int i = 0; i < n - 1; i++)
                for (int c = 0; c < across; c++)
                {
                    int a = first + i * (across + 1) + c, b = a + across + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(b);
                }
        }

        public static Mesh BuildMesh(string name, List<Vector3> v, List<Vector2> uv, List<Vector2> uv1, List<int> tris)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetTriangles(tris, 0);
            // The vertex shader tilts and grows the band: leave room for it.
            var b = m.bounds; b.Expand(3f); m.bounds = b;
            return m;
        }
    }
}
