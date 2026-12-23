using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Shared rest-pose-safe <see cref="Animation"/> clone helper for Tohno/Nanaya G cutscenes
    /// (<see cref="TrueTohnoGComboView"/> and <see cref="PureNanayaGComboView"/>).
    /// Restores bind/rest bone transforms on clip transitions so unkeyed bones never leak or detach,
    /// enforces <c>updateWhenOffscreen</c> + <c>forceMatrixRecalculationPerRender</c>, and lazily swaps
    /// to <c>Fbt/ParticleModel</c> when fading out cleanly.
    /// </summary>
    internal sealed class TohnoComboCloneRig
    {
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static MaterialPropertyBlock fadePropBlock;

        public GameObject Root;
        public Animation Anim;
        public Bodygroups Bodygroups;
        public Transform[] Bones;
        public Vector3[] RestPos;
        public Quaternion[] RestRot;
        public Vector3[] RestScale;
        public string CurrentClip;
        public Transform RightHandBone;
        public Transform LeftHandBone;
        public bool IsSatsujinki;
        public Renderer GlassesOn;
        public Renderer GlassesOff;
        public Renderer GlassesProp;
        public Renderer SajuBlindfold;
        public Renderer[] Renderers;
        public Material[][] OpaqueMats;
        public Material[][] FadeMats;
        public bool UsingFade;
        public float AppliedAlpha = 1f;

        public static TohnoComboCloneRig Spawn(GameObject prefab, string name, bool isTohnoCaster)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab);
            go.name = name;
            go.hideFlags = HideFlags.DontSave;

            var anim = go.GetComponentInChildren<Animation>();
            if (anim != null)
            {
                anim.playAutomatically = false;
                anim.Stop();
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
            }
            var animHost = anim != null ? anim.gameObject : go;
            var bodygroups = animHost.GetComponent<Bodygroups>() ?? animHost.AddComponent<Bodygroups>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bodygroups.Init(renderers);
            if (anim != null && anim.clip != null) bodygroups.ApplyAt(anim.clip, 0f);

            var allTr = go.GetComponentsInChildren<Transform>(true);
            int count = allTr.Length > 1 ? allTr.Length - 1 : 0;
            var bones = new Transform[count];
            var rPos = new Vector3[count];
            var rRot = new Quaternion[count];
            var rScale = new Vector3[count];
            Transform rightHand = null;
            Transform leftHand = null;
            for (int i = 0; i < count; i++)
            {
                var tr = allTr[i + 1];
                bones[i] = tr;
                rPos[i] = tr.localPosition;
                rRot[i] = tr.localRotation;
                rScale[i] = tr.localScale;
                if (rightHand == null && (tr.name == "right hand ref" || tr.name == "Hand Right Ref"))
                    rightHand = tr;
                else if (leftHand == null && (tr.name == "left hand ref" || tr.name == "Hand Left Ref"))
                    leftHand = tr;
            }

            bool isSaju = anim != null && anim["spell_zhaiyanzhao"] != null;
            var opaque = new Material[renderers.Length][];
            Renderer gOn = null, gOff = null, gProp = null, sBlindfold = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                opaque[i] = r.sharedMaterials;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                }
                if (isSaju)
                {
                    if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                    if (r.name == "Geoset_5") sBlindfold = r;
                }
                else if (isTohnoCaster)
                {
                    if (r.name == "Geoset_2") gOn = r;
                    else if (r.name == "Geoset_4") gOff = r;
                    else if (r.name == "Geoset_5") gProp = r;
                }
            }

            return new TohnoComboCloneRig
            {
                Root = go,
                Anim = anim,
                Bodygroups = bodygroups,
                Bones = bones,
                RestPos = rPos,
                RestRot = rRot,
                RestScale = rScale,
                RightHandBone = rightHand,
                LeftHandBone = leftHand,
                IsSatsujinki = isSaju,
                GlassesOn = gOn,
                GlassesOff = gOff,
                GlassesProp = gProp,
                SajuBlindfold = sBlindfold,
                Renderers = renderers,
                OpaqueMats = opaque,
            };
        }

        public void Sample(string clip, float time, bool forceGlassesOff = false)
        {
            if (Anim == null || string.IsNullOrEmpty(clip)) return;
            var st = Anim[clip];
            if (st == null) return;
            if (CurrentClip != clip)
            {
                CurrentClip = clip;
                Bodygroups?.ResetToDefaults(Renderers);
                if (Bones != null)
                {
                    for (int i = 0; i < Bones.Length; i++)
                    {
                        var b = Bones[i];
                        if (b == null) continue;
                        b.localPosition = RestPos[i];
                        b.localRotation = RestRot[i];
                        b.localScale = RestScale[i];
                    }
                }
            }
            st.wrapMode = WrapMode.ClampForever;
            Anim.Play(clip, PlayMode.StopAll);
            float t = Mathf.Clamp(time, 0f, Mathf.Max(0f, st.length - 0.002f));
            st.time = t;
            st.speed = 0f;
            Anim.Sample();
            Bodygroups?.ApplyAt(st.clip, t);
            if (IsSatsujinki)
            {
                if (SajuBlindfold != null) SajuBlindfold.enabled = !forceGlassesOff;
            }
            else if (forceGlassesOff)
            {
                if (GlassesOn != null) GlassesOn.enabled = false;
                if (GlassesOff != null) GlassesOff.enabled = true;
                if (GlassesProp != null) GlassesProp.enabled = false;
            }
        }

        public void SetOpaqueSolid(bool visible)
        {
            if (Root == null || Renderers == null) return;
            if (Root.activeSelf != visible) Root.SetActive(visible);
            if (!visible) return;
            AppliedAlpha = 1f;
            if (UsingFade)
            {
                UsingFade = false;
                for (int i = 0; i < Renderers.Length; i++)
                {
                    if (Renderers[i] == null || OpaqueMats[i] == null) continue;
                    Renderers[i].SetPropertyBlock(null);
                    Renderers[i].sharedMaterials = OpaqueMats[i];
                    Renderers[i].shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        public void SetAlpha(float alpha, bool depthPrepass = true) =>
            SetTintedAlpha(alpha, Color.white, Color.clear, depthPrepass, forceFadeMaterial: false);

        public void SetTintedAlpha(float alpha, Color tint, Color glow, bool depthPrepass = true, bool forceFadeMaterial = true)
        {
            alpha = Mathf.Clamp01(alpha);
            if (Root == null || Renderers == null) return;
            bool needFade = forceFadeMaterial || alpha < 0.985f;
            if (!forceFadeMaterial && Mathf.Abs(alpha - AppliedAlpha) < 0.004f) return;
            AppliedAlpha = alpha;

            bool show = alpha > 0.01f;
            if (Root.activeSelf != show) Root.SetActive(show);
            if (!show) return;

            if (needFade)
            {
                EnsureFadeMaterials(depthPrepass);
                if (FadeMats == null) return;
                if (!UsingFade)
                {
                    UsingFade = true;
                    for (int i = 0; i < Renderers.Length; i++)
                    {
                        if (Renderers[i] == null || FadeMats[i] == null) continue;
                        Renderers[i].sharedMaterials = FadeMats[i];
                        Renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                if (fadePropBlock == null) fadePropBlock = new MaterialPropertyBlock();
                fadePropBlock.Clear();
                fadePropBlock.SetColor(TintId, tint);
                fadePropBlock.SetColor(GlowColorId, glow);
                fadePropBlock.SetFloat(AlphaId, alpha);
                for (int i = 0; i < Renderers.Length; i++)
                {
                    if (Renderers[i] == null || FadeMats[i] == null) continue;
                    Renderers[i].SetPropertyBlock(fadePropBlock);
                }
            }
            else if (UsingFade)
            {
                UsingFade = false;
                for (int i = 0; i < Renderers.Length; i++)
                {
                    if (Renderers[i] == null || OpaqueMats[i] == null) continue;
                    Renderers[i].SetPropertyBlock(null);
                    Renderers[i].sharedMaterials = OpaqueMats[i];
                    Renderers[i].shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        void EnsureFadeMaterials(bool depthPrepass)
        {
            if (FadeMats != null || Renderers == null) return;
            var shader = ViewRuntimeUtils.ResolveShader(null, "Fbt/ParticleModel");
            if (shader == null) return;
            FadeMats = new Material[Renderers.Length][];
            for (int i = 0; i < Renderers.Length; i++)
            {
                var src = OpaqueMats[i];
                if (src == null) continue;
                var dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    if (src[m] == null) continue;
                    var mat = VfxModelDrawer.CreateParticleModelMaterial(shader, src[m], "TohnoComboFade ");
                    if (mat != null)
                    {
                        mat.hideFlags = HideFlags.DontSave;
                        if (!depthPrepass) mat.SetShaderPassEnabled("SRPDefaultUnlit", false);
                    }
                    dst[m] = mat;
                }
                FadeMats[i] = dst;
            }
        }

        public static string PickClip(Animation anim, params string[] candidates)
        {
            if (anim == null) return null;
            for (int i = 0; i < candidates.Length; i++)
            {
                string c = candidates[i];
                if (!string.IsNullOrEmpty(c) && anim[c] != null)
                    return c;
            }
            foreach (AnimationState st in anim)
                if (st != null && !string.IsNullOrEmpty(st.name))
                    return st.name;
            return null;
        }

        public void DestroyRig()
        {
            if (FadeMats != null)
            {
                for (int i = 0; i < FadeMats.Length; i++)
                {
                    var arr = FadeMats[i];
                    if (arr == null) continue;
                    for (int m = 0; m < arr.Length; m++)
                        ViewRuntimeUtils.DestroySafe(ref arr[m]);
                }
                FadeMats = null;
            }
            ViewRuntimeUtils.DestroySafe(ref Root);
            Anim = null;
            Bodygroups = null;
            Bones = null;
            Renderers = null;
            OpaqueMats = null;
            CurrentClip = null;
            RightHandBone = null;
            LeftHandBone = null;
            UsingFade = false;
            AppliedAlpha = 1f;
        }
    }
}
